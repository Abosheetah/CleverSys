import 'dart:convert';

import '../api/api_client.dart';
import 'device_info.dart';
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

  /// إشعارات التطبيق.
  Future<NotificationsFeed> notifications() async {
    final json = await api.getJson('/api/notifications');
    return NotificationsFeed.fromJson(json);
  }

  Future<void> markNotificationRead(String id) async {
    await api.postJson('/api/notifications/$id/read', const {});
  }

  Future<void> deleteNotification(String id) async {
    await api.deleteJson('/api/notifications/$id');
  }

  /// إعدادات الإشعارات لكل نوع.
  Future<NotificationSettingsView> notificationSettings() async {
    final json = await api.getJson('/api/notifications/settings');
    return NotificationSettingsView.fromJson(json);
  }

  Future<void> updateNotificationSettings({
    int? installmentLeadDays,
    bool? installmentDueEnabled,
    bool? voucherOverReferenceEnabled,
  }) async {
    await api.postJson('/api/notifications/settings', {
      'installmentLeadDays': installmentLeadDays,
      'installmentDueEnabled': installmentDueEnabled,
      'voucherOverReferenceEnabled': voucherOverReferenceEnabled,
    });
  }

  /// آخر فواتير الشراء — للمتابعة ومراجعة اللي وصل.
  Future<List<PurchaseInvoiceRow>> purchaseInvoices({String? supplierId, int take = 20}) async {
    final json = await api.getRaw('/api/purchases', query: {
      if (supplierId != null && supplierId.isNotEmpty) 'supplierId': supplierId,
      'take': '$take',
    });
    return (json as List)
        .map((e) => PurchaseInvoiceRow.fromJson((e as Map).cast<String, dynamic>()))
        .toList();
  }

  /// استلام مشتريات: الكميات والأسعار اللي وصلت فعلاً.
  Future<PurchaseInvoiceRow> receivePurchase({
    required String supplierId,
    required String warehouseId,
    required String paymentType,
    required double paidAmount,
    required List<PurchaseReceiveLine> lines,
    String? notes,
  }) async {
    final json = await api.postJson('/api/purchases/receive', {
      'supplierId': supplierId,
      'warehouseId': warehouseId,
      'paymentType': paymentType,
      'paidAmount': paidAmount,
      'notes': notes?.trim(),
      'items': lines.map((l) => l.toJson()).toList(),
    });
    return PurchaseInvoiceRow.fromJson((json as Map).cast<String, dynamic>());
  }

  /// جلسات الجرد الأخيرة.
  Future<List<StocktakeSummary>> stocktakes({int take = 30}) async {
    final json = await api.getRaw('/api/stock/stocktakes', query: {'take': '$take'});
    return (json as List)
        .map((e) => StocktakeSummary.fromJson((e as Map).cast<String, dynamic>()))
        .toList();
  }

  /// بدء جلسة جرد على مخزن.
  Future<StocktakeSummary> startStocktake({required String warehouseId}) async {
    final json = await api.postJson('/api/stock/stocktakes', {'warehouseId': warehouseId});
    return StocktakeSummary.fromJson((json as Map).cast<String, dynamic>());
  }

  /// عدّ صنف في الجلسة — بالمعرف أو بالباركود.
  Future<StocktakeSummary> countStocktake({
    required String stocktakeId,
    String? itemId,
    String? barcode,
    required double countedQuantity,
  }) async {
    final json = await api.postJson(
      '/api/stock/stocktakes/$stocktakeId/count${barcode == null ? '' : '?barcode=${Uri.encodeQueryComponent(barcode)}'}',
      {
        'itemId': itemId ?? '00000000-0000-0000-0000-000000000000',
        'countedQuantity': countedQuantity,
      },
    );
    return StocktakeSummary.fromJson((json as Map).cast<String, dynamic>());
  }

  /// تسليم الجلسة للمالك.
  Future<StocktakeSummary> submitStocktake(String stocktakeId) async {
    final json = await api.postJson('/api/stock/stocktakes/$stocktakeId/submit', const {});
    return StocktakeSummary.fromJson((json as Map).cast<String, dynamic>());
  }

  /// اعتماد المالك — السبب إلزامي لو فيه فرق.
  Future<StocktakeSummary> approveStocktake(String stocktakeId, {String? reason}) async {
    final json = await api.postJson('/api/stock/stocktakes/$stocktakeId/approve', {'reason': reason});
    return StocktakeSummary.fromJson((json as Map).cast<String, dynamic>());
  }

  /// التحويلات المرسلة اللي مستنية استلام في المخزن.
  Future<List<StockTransferSummary>> stockTransfers({String? status}) async {
    final json = await api.getRaw('/api/stock/transfers', query: {
      if (status != null && status.isNotEmpty) 'status': status,
      'take': '50',
    });
    return (json as List)
        .map((e) => StockTransferSummary.fromJson((e as Map).cast<String, dynamic>()))
        .toList();
  }

  /// استلام تحويل — كامل (من غير بنود) أو جزئي ببنود محددة.
  Future<StockTransferSummary> receiveTransfer({
    required String transferId,
    Map<String, double>? lines,
  }) async {
    final json = await api.postJson('/api/stock/transfers/$transferId/receive', {
      'lines': lines == null
          ? null
          : lines.entries
              .map((e) => {'lineId': e.key, 'quantity': e.value})
              .toList(),
    });
    return StockTransferSummary.fromJson((json as Map).cast<String, dynamic>());
  }

  /// الأصناف اللي قربت تنتهي أو انتهت (افتراضيًا ٣٠ يوم).
  Future<List<ExpiringItem>> expiringItems({int days = 30, bool includeOk = false}) async {
    final json = await api.getRaw('/api/stock/expiring', query: {
      'days': '$days',
      'includeOk': '$includeOk',
    });
    return (json as List)
        .map((e) => ExpiringItem.fromJson((e as Map).cast<String, dynamic>()))
        .toList();
  }

  /// تعديل تواريخ الصلاحية لصنف من الموبايل.
  Future<ExpiringItem> setItemExpiry({
    required String itemId,
    DateTime? productionDate,
    DateTime? expiryDate,
  }) async {
    final json = await api.postJson('/api/items/$itemId/expiry', {
      'productionDate': productionDate == null ? null : _dateOnly(productionDate),
      'expiryDate': expiryDate == null ? null : _dateOnly(expiryDate),
    });
    return ExpiringItem.fromJson((json as Map).cast<String, dynamic>());
  }

  /// مستندات التالف الأخيرة — التالف ليه قايمته لوحده.
  Future<List<DamageDocument>> damageDocuments({int take = 50}) async {
    final json = await api.getRaw('/api/stock/damage', query: {'take': '$take'});
    return (json as List)
        .map((e) => DamageDocument.fromJson((e as Map).cast<String, dynamic>()))
        .toList();
  }

  /// تسجيل مستند تالف — السبب إلزامي على السيرفر كمان.
  Future<DamageDocument> createDamage({
    required String warehouseId,
    required String reason,
    required List<DamageLine> lines,
    String? notes,
  }) async {
    final json = await api.postJson('/api/stock/damage', {
      'warehouseId': warehouseId,
      'reason': reason.trim(),
      'notes': notes?.trim(),
      'items': lines.map((l) => l.toJson()).toList(),
    });
    return DamageDocument.fromJson((json as Map).cast<String, dynamic>());
  }

  /// حركة المخزون للقراءة — بفلتر نوع الحركة اختياريًا.
  Future<LoadResult<StockMovements>> stockMovements({String? type}) => _load(
        'stock-movements',
        '/api/stock/movements${type == null || type.isEmpty ? '' : '?type=$type'}',
        (j) => StockMovements.fromJson(j as Map<String, dynamic>),
      );

  /// المبيعات المباشرة لصاحب المحل — قراءة بس، الشاشة بتناديها كل شوية.
  Future<LoadResult<LiveSales>> liveSales({int limit = 20}) => _load(
        'live-sales',
        '/api/sale/live?limit=$limit',
        (j) => LiveSales.fromJson(j as Map<String, dynamic>),
      );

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

  /// مديونيات العملاء: الفلترة بتحصل في الداتابيز على الكمبيوتر (رصيد كل عميل
  /// من دفتر الحسابات)، والتطبيق بيعرض اللي رصيده أكبر من صفر.
  ///
  /// ولو نقطة المديونيات مش موجودة على نسخة الكمبيوتر (404) أو رجّعت فاضية،
  /// بنجيب نفس الأرصدة من نقطة عملاء البيع ونفلترها هنا — عشان الشاشة تفضل شغالة
  /// حتى لو نسخة البرنامج على الكمبيوتر قديمة.
  /// أجهزة الموبايل الداخلة على حسابي (صاحب المحل بيشوف كل الأجهزة).
  Future<LoadResult<List<DeviceSession>>> sessions({bool all = false}) => _load(
        all ? 'sessions:all' : 'sessions:mine',
        all ? '/api/sessions/' : '/api/sessions/mine',
        (j) => ((j as List?) ?? const [])
            .map((e) => DeviceSession.fromJson((e as Map).cast<String, dynamic>()))
            .toList(),
      );

  /// إقفال جهاز: التوكن بتاعه بيبقى مرفوض من الطلب اللي بعده.
  Future<void> revokeSession(String sessionId) async {
    await api.deleteJson('/api/sessions/$sessionId');
    await store.clearCache('sessions:mine');
    await store.clearCache('sessions:all');
  }

  /// الموردون وأرصدتهم — «أنا دافع للمورد ده كام».
  Future<LoadResult<List<SupplierBalance>>> suppliers({String search = '', int limit = 100}) => _load(
        'suppliers',
        '/api/suppliers/balances',
        (j) => (((j as Map<String, dynamic>)['items'] as List?) ?? const [])
            .map((e) => SupplierBalance.fromJson(e as Map<String, dynamic>))
            .toList(),
        query: {'q': search, 'pageSize': '$limit'},
      );

  /// كشف حساب مورد: الحركات والرصيد الجاري.
  Future<LoadResult<SupplierStatement>> supplierStatement(String supplierId) => _load(
        'supplierStatement:$supplierId',
        '/api/suppliers/$supplierId/statement',
        (j) => SupplierStatement.fromJson(j as Map<String, dynamic>),
      );

  /// الخزنة وحركة النقدية — «معايا كام في الدرج دلوقتي».
  Future<LoadResult<TreasuryReport>> treasury() => _load(
        'treasury',
        '/api/treasury',
        (j) => TreasuryReport.fromJson(j as Map<String, dynamic>),
      );

  Future<LoadResult<List<CustomerDebt>>> debts({int limit = 200}) async {
    final result = await _load(
      'debts',
      '/api/customers/debts',
      (j) => (j as List)
          .map((e) => CustomerDebt.fromJson((e as Map<String, dynamic>)))
          .toList(),
      query: {'limit': '$limit', 'minBalance': '0.01'},
    );

    if (result.hasData && result.data!.isNotEmpty) {
      return result;
    }

    final fallback = await _debtsFromSaleCustomers();
    if (fallback != null && fallback.isNotEmpty) {
      return LoadResult<List<CustomerDebt>>(data: fallback, cachedAt: DateTime.now());
    }

    return result;
  }

  /// احتياطي المديونيات: عملاء البيع برصيدهم، واللي عليه فلوس بس، الأعلى أول.
  Future<List<CustomerDebt>?> _debtsFromSaleCustomers({int limit = 100}) async {
    try {
      final json = await api.getRaw('/api/sale/customers', query: {'q': '', 'limit': '$limit'});
      final rows = (json as List)
          .map((e) => SaleCustomer.fromJson((e as Map).cast<String, dynamic>()))
          .where((c) => c.balance >= 0.01)
          .map((c) => CustomerDebt(
                customerId: c.id,
                code: c.code,
                name: c.name,
                mobile: c.mobile,
                balance: c.balance,
                creditLimit: c.creditLimit,
                overCreditLimit: c.creditLimit > 0 && c.balance > c.creditLimit,
                lastInvoiceDate: null,
              ))
          .toList();
      rows.sort((a, b) => b.balance.compareTo(a.balance));
      return rows;
    } catch (_) {
      return null;
    }
  }

  /// قائمة أصناف للتصفح اليدوي في شاشة البيع (من غير ما يكتب حاجة في البحث).
  Future<List<SaleItemHit>> browseSaleItems({int limit = 60}) => searchSaleItems('', limit: limit);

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

    // الموردين محتاجين في شاشة سند الصرف أوفلاين.
    await store.upsertSuppliers(snapshot.suppliers
        .map((s) => <String, Object?>{
              'id': s.id,
              'code': s.code,
              'name': s.name,
              'mobile': s.mobile,
              'credit_limit': s.creditLimit,
              'is_active': s.isActive ? 1 : 0,
              'is_deleted': s.isDeleted ? 1 : 0,
              'updated_at': s.updatedAt,
            })
        .toList());

    return snapshot;
  }

  // ── السندات: طابور محلي بيترحّل على جهاز المحل أول ما النت يرجع. ──

  /// بحث في العملاء أو الموردين: من السيرفر لو متاح، وإلا من البيانات المحفوظة.
  Future<List<PartyPickerItem>> searchParties(String kind, String term) async {
    try {
      return kind == 'supplier'
          ? await api.suppliers(search: term)
          : await api.customers(search: term);
    } on ApiException {
      final rows = await store.searchParties(kind, term);
      return rows
          .map((row) => PartyPickerItem(
                id: '${row['id']}',
                code: '${row['code'] ?? ''}',
                name: '${row['name'] ?? ''}',
                companyName: '',
                mobile: '${row['mobile'] ?? ''}',
                balance: 0,
              ))
          .toList();
    }
  }

  Future<void> enqueueVoucher(QueuedVoucher voucher) => store.saveVoucher(voucher.toRow());

  Future<List<QueuedVoucher>> vouchers() async =>
      (await store.vouchers()).map(QueuedVoucher.fromRow).toList();

  Future<int> pendingCount() async => (await store.pendingVouchers()).length;

  Future<void> retryVoucher(String clientRequestId) =>
      store.updateVoucher(clientRequestId, status: 'pending', error: '');

  /// ترحيل طابور السندات على جهاز المحل.
  /// - نجاح: sent مع رقم السند ووقت الترحيل واسم المستخدم من السيرفر.
  /// - رفض منطقي (4xx): failed مع رسالة السيرفر، والسند بيفضل ظاهر للمستخدم.
  /// - انقطاع شبكة: الباقي بيفضل pending وبنقف — عشان الترتيب ميتلخبطش.
  Future<VoucherSyncSummary> syncVouchers({
    required String deviceTag,
    required DeviceIdentity device,
  }) async {
    final pending = await store.pendingVouchers();
    var sent = 0;
    var failed = 0;
    String? lastError;

    for (final row in pending) {
      final voucher = QueuedVoucher.fromRow(row);

      try {
        final result = voucher.isReceipt
            ? await api.createReceiptVoucher(
                clientRequestId: voucher.clientRequestId,
                customerId: voucher.partyId,
                amount: voucher.amount,
                method: voucher.method,
                device: deviceTag,
                deviceModel: device.model,
                osVersion: device.osVersion,
                notes: voucher.notes.isEmpty ? null : voucher.notes,
              )
            : await api.createPaymentVoucher(
                clientRequestId: voucher.clientRequestId,
                supplierId: voucher.partyId,
                amount: voucher.amount,
                method: voucher.method,
                device: deviceTag,
                deviceModel: device.model,
                osVersion: device.osVersion,
                notes: voucher.notes.isEmpty ? null : voucher.notes,
              );

        await store.updateVoucher(
          voucher.clientRequestId,
          status: 'sent',
          number: result.number,
          postedAtUtc: result.postedAtUtc,
          createdBy: result.createdBy,
          error: '',
        );
        sent++;
      } on ApiException catch (e) {
        if (e.statusCode == null) {
          lastError = e.message;
          break;
        }

        await store.updateVoucher(
          voucher.clientRequestId,
          status: 'failed',
          error: e.message,
        );
        failed++;
        lastError = e.message;
      }
    }

    return VoucherSyncSummary(
      sent: sent,
      failed: failed,
      stillPending: (await store.pendingVouchers()).length,
      error: lastError,
    );
  }

  // ── الوردية: قراءة حقيقية من السيرفر، بدون كاش — الكاشير لازم يشوف ورديته الحالية. ──

  /// الوردية المفتوحة للمستخدم الحالي، أو null لو مفيش.
  /// زي currentShift، بس لو الخدمة على الكمبيوتر نسخة قديمة مفيهاش النقطة (404)
  /// بنرجّع null بدل ما نرمي استثناء — البوابة بتعتبرها «مفيش وردية».
  Future<ShiftInfo?> currentShiftSafe() async {
    try {
      return await currentShift();
    } on ApiException catch (e) {
      if (e.statusCode == 404) return null;
      rethrow;
    }
  }

  /// الوردية المفتوحة على النظام (أي مستخدم داخل يقدر يسأل عنها).
  /// المرجع بتاع بوابة الدخول: لازم تكون وردية اللي داخل نفسه.
  Future<ShiftInfo?> activeShift() async {
    final json = await api.getRaw('/api/shifts/active');
    if (json is Map) {
      return ShiftInfo.fromJson(json.cast<String, dynamic>());
    }
    return null;
  }

  /// زي activeShift، بس لو الخدمة على الكمبيوتر نسخة قديمة مفيهاش النقطة (404)
  /// بنرجع لوردية اللي داخل نفسه — أنسب من إن البوابة تقفل على الكل.
  Future<ShiftInfo?> activeShiftSafe() async {
    try {
      return await activeShift();
    } on ApiException catch (e) {
      if (e.statusCode == 404) return currentShiftSafe();
      rethrow;
    }
  }

  Future<ShiftInfo?> currentShift() async {
    final json = await api.getRaw('/api/shifts/current');
    if (json is Map) {
      return ShiftInfo.fromJson(json.cast<String, dynamic>());
    }
    return null;
  }

  /// خطط التقسيط غير المكتملة (أو الكل مع includeCompleted).
  Future<List<InstallmentPlanSummary>> installmentPlans({
    bool includeCompleted = false,
    String? search,
  }) async {
    final json = await api.getJson('/api/installments/plans', query: {
      'includeCompleted': '$includeCompleted',
      if (search != null && search.trim().isNotEmpty) 'q': search.trim(),
    });
    final items = (json['items'] as List?) ?? const [];
    return items
        .map((e) => InstallmentPlanSummary.fromJson((e as Map).cast<String, dynamic>()))
        .toList();
  }

  /// خطة تقسيط بكل أقساطها.
  Future<InstallmentPlanDetail> installmentPlan(String planId) async {
    final json = await api.getJson('/api/installments/plans/$planId');
    return InstallmentPlanDetail.fromJson(json);
  }

  /// تسجيل دفعة قسط.
  Future<InstallmentPlanDetail> recordInstallmentPayment({
    required String planId,
    required int sequence,
    required double amount,
    String? notes,
  }) async {
    final json = await api.postJson('/api/installments/plans/$planId/payments', {
      'sequence': sequence,
      'amount': amount,
      'notes': notes,
    });
    return InstallmentPlanDetail.fromJson((json as Map).cast<String, dynamic>());
  }

  /// الأقساط المستحقة في مدى تاريخي.
  Future<List<DueInstallment>> dueInstallments({DateTime? from, DateTime? to}) async {
    final start = from ?? DateTime.now();
    final end = to ?? start.add(const Duration(days: 30));
    final json = await api.getJson('/api/installments/due', query: {
      'from': start.toIso8601String().split('T').first,
      'to': end.toIso8601String().split('T').first,
    });
    final items = (json['items'] as List?) ?? const [];
    return items
        .map((e) => DueInstallment.fromJson((e as Map).cast<String, dynamic>()))
        .toList();
  }

  /// تغيير سعر البيع من الموبايل (بلا سقف) — بيرجع سطر السجل الجديد.
  Future<PriceChangeRow> changeItemPrice({
    required String itemId,
    required double newPrice,
    String? reason,
  }) async {
    final json = await api.postJson('/api/items/$itemId/price', {
      'newPrice': newPrice,
      'reason': reason,
    });
    return PriceChangeRow.fromJson((json as Map).cast<String, dynamic>());
  }

  /// سجل تغييرات أسعار الصنف — الأحدث الأول.
  Future<List<PriceChangeRow>> itemPriceHistory(String itemId) async {
    final json = await api.getRaw('/api/items/$itemId/price-history');
    return (json as List)
        .map((e) => PriceChangeRow.fromJson((e as Map).cast<String, dynamic>()))
        .toList();
  }

  /// إيقاف/تفعيل صنف.
  Future<bool> setItemActive(String itemId, bool isActive) async {
    final json = await api.postJson('/api/items/$itemId/active', {'isActive': isActive});
    return (json as Map)['isActive'] == true;
  }

  /// إضافة باركود لصنف موجود.
  Future<void> addItemBarcode(String itemId, String barcode, {String? description}) =>
      api.postJson('/api/items/$itemId/barcodes', {
        'barcode': barcode,
        'description': description,
      });

  /// فاتورة ببنودها وكمياتها القابلة للرد.
  Future<ReturnableInvoice> returnableInvoice(String invoiceId) async {
    final json = await api.getJson('/api/sale/invoices/$invoiceId');
    return ReturnableInvoice.fromJson(json);
  }

  /// تسجيل مرتجع — السبب إلزامي، والرد كاش أو رصيد على حساب العميل.
  Future<CreatedReturn> createSaleReturn({
    required String invoiceId,
    required String reason,
    required String refundMode,
    required List<Map<String, dynamic>> lines,
  }) async {
    final json = await api.postJson('/api/sale/returns', {
      'salesInvoiceId': invoiceId,
      'reason': reason,
      'refundMode': refundMode,
      'items': lines,
    });
    return CreatedReturn.fromJson((json as Map).cast<String, dynamic>());
  }

  /// أنواع المصروفات لشاشة المصروف.
  Future<List<ExpenseTypeOption>> expenseTypes() async {
    final json = await api.getRaw('/api/expenses/types');
    return (json as List)
        .map((e) => ExpenseTypeOption.fromJson((e as Map).cast<String, dynamic>()))
        .toList();
  }

  /// تسجيل مصروف من الموبايل — السيرفر بيرفض الكاشير فوق ٥٠٠ جنيه.
  Future<CreatedExpense> createExpense({
    required String expenseTypeId,
    required double amount,
    String? description,
  }) async {
    final json = await api.postJson('/api/expenses', {
      'expenseTypeId': expenseTypeId,
      'amount': amount,
      'description': description,
    });
    return CreatedExpense.fromJson((json as Map).cast<String, dynamic>());
  }

  /// رفع صورة إيصال على مصروف.
  Future<void> uploadExpenseReceipt(String expenseId, List<int> bytes, String contentType) =>
      api.postMultipartBytes('/api/expenses/$expenseId/receipt', bytes, contentType);

  /// الورديات المنسية — اللي عدّت حد الساعات ولسه مفتوحة (صاحب المحل والمدير بس).
  Future<List<StaleShift>> staleShifts({double hours = 14}) async {
    final json = await api.getRaw('/api/shifts/stale', query: {'hours': '$hours'});
    return (json as List)
        .map((e) => StaleShift.fromJson((e as Map).cast<String, dynamic>()))
        .toList();
  }

  /// الورديات المفتوحة — لصاحب المحل والمدير بس (السيرفر بيرفض غيرهم).
  Future<List<ShiftInfo>> openShifts() async {
    final json = await api.getRaw('/api/shifts/open');
    return (json as List)
        .map((e) => ShiftInfo.fromJson((e as Map).cast<String, dynamic>()))
        .toList();
  }

  /// ملخص الإقفال: المتوقع في الخزنة، الوارد، والصادر.
  /// مستند تسليم الوردية — أرقام الدرج اللي الموظف بيسلّم عليها.
  Future<ShiftHandover> shiftHandover(String shiftId) async {
    final json = await api.getJson('/api/shifts/$shiftId/handover');
    return ShiftHandover.fromJson(json);
  }

  Future<ShiftSummary> shiftSummary() async {
    final json = await api.getJson('/api/shifts/current/summary');
    return ShiftSummary.fromJson(json);
  }

  /// فتح وردية جديدة من الموبايل (الموجة الرابعة). بيرجع الوردية المفتوحة.
  /// أي خطأ من السيرفر (وردية مفتوحة بالفعل، صلاحية…) بيرجع كـ ApiException برسالة عربية.
  Future<ShiftInfo> openShift(double openingBalance) async {
    final json = await api.postJson('/api/shifts/open', <String, dynamic>{
      'openingBalance': openingBalance,
    });
    return ShiftInfo.fromJson((json as Map).cast<String, dynamic>());
  }

  /// قفل الوردية المفتوحة بالنقدية المعدودة. الفرق (عجز/زيادة) بيتحسب في السيرفر
  /// من النقد المتوقع، وسبب الفرق مطلوب لو فيه فرق.
  Future<ShiftInfo> closeShift({
    required double countedCash,
    String? notes,
    String? differenceReason,
  }) async {
    final trimmedNotes = notes?.trim();
    final trimmedReason = differenceReason?.trim();

    final json = await api.postJson('/api/shifts/close', <String, dynamic>{
      'countedCash': countedCash,
      if (trimmedNotes != null && trimmedNotes.isNotEmpty) 'notes': trimmedNotes,
      if (trimmedReason != null && trimmedReason.isNotEmpty) 'differenceReason': trimmedReason,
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
  /// فتح ملف عميل آجل من شاشة البيع — الكود بيتولّد على السيرفر.
  /// لو الموبايل مسجّل قبل كده، السيرفر بيرجّع الملف الموجود و existing = true.
  Future<CreatedSaleCustomer> createSaleCustomer({
    required String name,
    String? companyName,
    String? mobile,
    String? address,
    String? city,
    double creditLimit = 0,
    String customerType = 'Retail',
  }) async {
    final json = await api.postJson('/api/sale/customers', {
      'name': name.trim(),
      'companyName': companyName?.trim(),
      'mobile': mobile?.trim(),
      'address': address?.trim(),
      'city': city?.trim(),
      'creditLimit': creditLimit,
      'customerType': customerType,
    });
    return CreatedSaleCustomer.fromJson((json as Map).cast<String, dynamic>());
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

class VoucherSyncSummary {
  VoucherSyncSummary({
    required this.sent,
    required this.failed,
    required this.stillPending,
    this.error,
  });

  final int sent;
  final int failed;
  final int stillPending;
  final String? error;

  bool get isEmpty => sent == 0 && failed == 0;
}

/// تاريخ بصيغة yyyy-MM-dd — السيرفر بيستقبل DateOnly كده.
String _dateOnly(DateTime value) =>
    '${value.year.toString().padLeft(4, '0')}-${value.month.toString().padLeft(2, '0')}-${value.day.toString().padLeft(2, '0')}';
