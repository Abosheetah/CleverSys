import 'dart:convert';

import '../api/api_client.dart';
import 'local_store.dart';
import 'models.dart';

/// نتيجة تحميل: بيانات من السيرفر أو من الكاش، ووقت آخر تحديث، ورسالة الخطأ لو فشل.
class LoadResult<T> {
  LoadResult({this.data, this.fromCache = false, this.cachedAt, this.error});

  final T? data;
  final bool fromCache;
  final DateTime? cachedAt;
  final String? error;

  bool get hasData => data != null;
}

class Repository {
  Repository({required this.api, required this.store, this.onUnauthorized});

  final ApiClient api;
  final LocalStore store;
  final void Function()? onUnauthorized;

  Future<LoadResult<T>> _load<T>(
    String key,
    String path,
    T Function(dynamic json) parse, {
    Map<String, String>? query,
  }) async {
    try {
      final json = await api.getRaw(path, query: query);
      await store.putCache(key, json);
      return LoadResult(data: parse(json), cachedAt: DateTime.now());
    } on ApiException catch (e) {
      if (e.isUnauthorized) onUnauthorized?.call();
      return _fromCache<T>(key, parse, e.message);
    } catch (e) {
      return _fromCache<T>(key, parse, '$e');
    }
  }

  Future<LoadResult<T>> _fromCache<T>(String key, T Function(dynamic) parse, String error) async {
    final cached = await store.getCache(key);
    if (cached == null) {
      return LoadResult<T>(error: error);
    }

    try {
      final parsed = parse(jsonDecode(cached));
      return LoadResult<T>(
        data: parsed,
        fromCache: true,
        cachedAt: await store.getCacheTime(key),
        error: error,
      );
    } catch (_) {
      return LoadResult<T>(error: error);
    }
  }

  Future<LoadResult<Dashboard>> dashboard() =>
      _load('dashboard', '/api/dashboard', (j) => Dashboard.fromJson(j as Map<String, dynamic>));

  Future<LoadResult<List<LowStockItem>>> lowStock({int limit = 100}) => _load(
        'lowStock',
        '/api/items/low-stock',
        (j) => (j as List)
            .map((e) => LowStockItem.fromJson(e as Map<String, dynamic>))
            .toList(),
        query: {'limit': '$limit'},
      );

  Future<LoadResult<List<CustomerDebt>>> debts({int limit = 200}) => _load(
        'debts',
        '/api/customers/debts',
        (j) => (j as List)
            .map((e) => CustomerDebt.fromJson(e as Map<String, dynamic>))
            .toList(),
        query: {'limit': '$limit'},
      );

  Future<LoadResult<CustomerSummary>> customer(String id) => _load(
        'customer_$id',
        '/api/customers/$id',
        (j) => CustomerSummary.fromJson(j as Map<String, dynamic>),
      );

  Future<LoadResult<ItemDetails>> item(String id) => _load(
        'item_$id',
        '/api/items/$id',
        (j) => ItemDetails.fromJson(j as Map<String, dynamic>),
      );

  /// مزامنة السحب: بنبعت آخر وقت عنده، والسيرفر يرجّع اللي اتغير بعده.
  Future<SyncSnapshot> pullChanges(DateTime? since) async {
    final query = <String, String>{'limit': '500'};
    if (since != null) {
      query['since'] = since.toUtc().toIso8601String();
    }

    final json = await api.getJson('/api/sync/pull', query: query);
    final snapshot = SyncSnapshot.fromJson(json);

    await store.upsertItems(snapshot.items
        .map((i) => <String, Object?>{
              'id': i.id,
              'code': i.code,
              'name': i.name,
              'unit_name': i.unitName,
              'selling_price': i.sellingPrice,
              'quantity': i.quantity,
              'danger_quantity': i.dangerQuantity,
              'is_active': i.isActive ? 1 : 0,
              'is_deleted': i.isDeleted ? 1 : 0,
              'updated_at': i.updatedAt,
            })
        .toList());

    await store.upsertCustomers(snapshot.customers
        .map((c) => <String, Object?>{
              'id': c.id,
              'code': c.code,
              'name': c.name,
              'mobile': c.mobile,
              'credit_limit': c.creditLimit,
              'is_active': c.isActive ? 1 : 0,
              'is_deleted': c.isDeleted ? 1 : 0,
              'updated_at': c.updatedAt,
            })
        .toList());

    return snapshot;
  }

  // ── الوردية: قراءة حقيقية من السيرفر، بدون كاش — الكاشير لازم يشوف ورديته الحالية. ──

  /// الوردية المفتوحة للمستخدم الحالي، أو null لو مفيش.
  Future<ShiftInfo?> currentShift() async {
    final json = await api.getRaw('/api/shifts/current');
    if (json is Map) {
      return ShiftInfo.fromJson(json.cast<String, dynamic>());
    }
    return null;
  }

  /// ملخص الإقفال: المتوقع في الخزنة، الوارد، والصادر.
  Future<ShiftSummary> shiftSummary() async {
    final json = await api.getJson('/api/shifts/current/summary');
    return ShiftSummary.fromJson(json);
  }

  /// فتح وردية برصيد البداية — نفس أمر البرنامج، فوردية واحدة بس لكل مستخدم.
  Future<ShiftInfo> openShift(double openingBalance) async {
    final json = await api.postJson('/api/shifts/open', {'openingBalance': openingBalance});
    return ShiftInfo.fromJson((json as Map).cast<String, dynamic>());
  }

  /// إقفال الوردية المفتوحة بالنقدية المعدودة.
  Future<ShiftInfo> closeShift(double countedCash, String? notes) async {
    final json = await api.postJson('/api/shifts/close', {
      'countedCash': countedCash,
      'notes': (notes == null || notes.trim().isEmpty) ? null : notes.trim(),
    });
    return ShiftInfo.fromJson((json as Map).cast<String, dynamic>());
  }

  /// تحديث كل الشاشات مرة واحدة — بيتنادى من زر «مزامنة الآن».
  /// بيرمي ApiException لو مفيش بيانات خالص (لا من السيرفر ولا من الكاش).
  Future<DateTime?> refreshAll({
    bool includeDashboard = true,
    bool includeLowStock = true,
    bool includeDebts = true,
  }) async {
    final errors = <String?>[];

    if (includeDashboard) {
      final result = await dashboard();
      if (!result.hasData) errors.add(result.error);
    }

    if (includeLowStock) {
      final result = await lowStock();
      if (!result.hasData) errors.add(result.error);
    }

    if (includeDebts) {
      final result = await debts();
      if (!result.hasData) errors.add(result.error);
    }

    if (errors.isNotEmpty) {
      throw ApiException(errors.first ?? 'تعذر تحديث البيانات.');
    }

    final now = DateTime.now();
    await store.putCache('lastRefresh', now.toIso8601String());
    return now;
  }

  // ── البيع من الموبايل (نقطة البيع) ────────────────────────────────────
  // كلها بتروح على /api/sale اللي بينادي أوامر البرنامج نفسها.

  /// سياق شاشة البيع: المخازن ونسبة الخصم المسموحة.
  Future<SaleContext> saleContext() async {
    final json = await api.getJson('/api/sale/context');
    return SaleContext.fromJson(json);
  }

  /// بحث بالاسم أو الكود أو الباركود.
  Future<List<SaleItemHit>> searchSaleItems(String term, {int limit = 30}) async {
    final json = await api.getRaw('/api/sale/items', query: {'q': term.trim(), 'limit': '$limit'});
    return (json as List)
        .map((e) => SaleItemHit.fromJson((e as Map).cast<String, dynamic>()))
        .toList();
  }

  /// تفاصيل صنف بالسعر والوحدات والمتاح.
  Future<SaleItemDetails> saleItem(String id) async {
    final json = await api.getJson('/api/sale/items/$id');
    return SaleItemDetails.fromJson(json);
  }

  /// باركود: بيرجع الصنف والوحدة، وبيرفض الصنف الموقوف برسالة واضحة.
  Future<SaleBarcodeHit> itemByBarcode(String code) async {
    final json = await api.getJson('/api/sale/items/by-barcode', query: {'code': code.trim()});
    return SaleBarcodeHit.fromJson(json);
  }

  /// عملاء البيع الآجل بالرصيد وحد الائتمان.
  Future<List<SaleCustomer>> searchSaleCustomers(String term, {int limit = 30}) async {
    final json = await api.getRaw('/api/sale/customers', query: {'q': term.trim(), 'limit': '$limit'});
    return (json as List)
        .map((e) => SaleCustomer.fromJson((e as Map).cast<String, dynamic>()))
        .toList();
  }

  /// إصدار الفاتورة — نفس أمر البيع بتاع البرنامج.
  /// managerUsername/managerPassword بيتبعتوا بس لو الخصم عدّى المسموح للكاشير.
  Future<SaleReceipt> createSale(
    SaleDraft draft, {
    String? managerUsername,
    String? managerPassword,
    bool allowExpiredLots = false,
  }) async {
    final json = await api.postJson(
      '/api/sale/invoices',
      draft.toApiJson(
        managerUsername: managerUsername,
        managerPassword: managerPassword,
        allowExpiredLots: allowExpiredLots,
      ),
    );
    return SaleReceipt.fromJson((json as Map).cast<String, dynamic>());
  }

  /// طباعة الإيصال على طابعة جهاز المحل — نفس أمر الطباعة بتاع البرنامج.
  Future<String> printReceipt(String invoiceId) async {
    final json = await api.postJson('/api/sale/invoices/$invoiceId/print', const {});
    final map = (json as Map).cast<String, dynamic>();
    return '${map['documentNumber'] ?? ''}';
  }
}
