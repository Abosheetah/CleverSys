import 'dart:convert';

import '../api/api_client.dart';
import 'local_store.dart';
import 'models.dart';
import 'repository.dart';

/// نتيجة محاولة مزامنة طابور البيع.
class SaleSyncResult {
  SaleSyncResult({required this.synced, required this.remaining, required this.errors});

  final int synced;
  final int remaining;
  final List<String> errors;

  bool get allDone => remaining == 0;
}

/// طابور تذاكر البيع اللي اتحفظت على الموبايل وقت انقطاع الشبكة.
///
/// كل تذكرة ليها clientRequestId ثابت، والسيرفر بيرجّع نفس الفاتورة لو استلم
/// نفس المعرّف تاني — يعني إعادة المحاولة عمرها ما بتعمل فاتورة مكررة.
class SaleQueue {
  SaleQueue({required this.store, required this.repository});

  final LocalStore store;
  final Repository repository;

  Future<int> pendingCount() => store.pendingSaleCount();

  Future<List<PendingSale>> pending() => store.pendingSales();

  /// حفظ تذكرة في الطابور (وقت ما الشبكة تكون مقطوعة).
  Future<void> enqueue(SaleDraft draft) =>
      store.enqueueSale(draft.clientRequestId, jsonEncode(draft.toJson()));

  Future<void> discard(String clientRequestId) => store.completePendingSale(clientRequestId);

  /// محاولة إرسال كل التذاكر المستنية بالترتيب.
  Future<SaleSyncResult> sync() async {
    final pending = await store.pendingSales();
    var synced = 0;
    final errors = <String>[];

    for (final item in pending) {
      try {
        await repository.createSale(item.draft);
        await store.completePendingSale(item.clientRequestId);
        synced++;
      } on ApiException catch (e) {
        await store.failPendingSale(item.clientRequestId, e.message);
        errors.add('فاتورة ${item.draft.subTotal.toStringAsFixed(2)}: ${e.message}');

        // الشبكة لسه مقطوعة أو الجلسة انتهت — مفيش فايدة نكمل باقي الطابور دلوقتي.
        if (e.isNetwork || e.isUnauthorized) break;

        // رفض من السيرفر (صنف موقوف، كمية مش متاحة…): التذكرة بتفضل مستنية
        // وبتظهر للكاشير بخطئها عشان يتصرف — مش بنرميها.
        continue;
      } catch (e) {
        await store.failPendingSale(item.clientRequestId, '$e');
        errors.add('$e');
      }
    }

    return SaleSyncResult(
      synced: synced,
      remaining: await store.pendingSaleCount(),
      errors: errors,
    );
  }
}
