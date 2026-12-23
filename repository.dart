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

  /// حالة الوردية الحالية — بتتقرأ من السيرفر كل مرة، مش من الكاش.
  Future<Map<String, dynamic>> currentShift() => api.getJson('/api/shifts/current');

  /// سند قبض من داخل صفحة العميل. التحقق والصلاحيات والقيد كلهم على السيرفر.
  Future<Map<String, dynamic>> createCustomerPayment(
    String customerId, {
    required double amount,
    String method = 'Cash',
    String? notes,
  }) =>
      api.postJson('/api/customers/$customerId/payments', {
        'amount': amount,
        'method': method,
        if (notes != null && notes.trim().isNotEmpty) 'notes': notes.trim(),
      });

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

  /// تحديث كل الشاشات مرة واحدة — بيتنادى من زر «مزامنة الآن».
  /// بيرمي ApiException لو مفيش بيانات خالص (لا من السيرفر ولا من الكاش).
  Future<DateTime?> refreshAll() async {
    final dashboardResult = await dashboard();
    final lowStockResult = await lowStock();
    final debtsResult = await debts();

    final errors = <String?>[
      if (!dashboardResult.hasData) dashboardResult.error,
      if (!lowStockResult.hasData) lowStockResult.error,
      if (!debtsResult.hasData) debtsResult.error,
    ].whereType<String>().toList();

    if (errors.isNotEmpty) {
      throw ApiException(errors.first);
    }

    final now = DateTime.now();
    await store.putCache('lastRefresh', now.toIso8601String());
    return now;
  }
}
