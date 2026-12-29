import 'package:cleversys_mobile/data/models.dart';
import 'package:flutter_test/flutter_test.dart';

/// مستند التالف: قراءة المستند من السيرفر وبناء بند التالف للإرسال.
void main() {
  test('مستند تالف بيتقرأ كامل', () {
    final doc = DamageDocument.fromJson({
      'id': 'd1',
      'number': 'ADJ-00007',
      'adjustmentDate': '2026-12-29T19:30:00',
      'warehouseName': 'المخزن الرئيسي',
      'totalValue': 240.5,
      'reason': 'كسر أثناء الترتيب',
      'lineCount': 2,
    });

    expect(doc.number, 'ADJ-00007');
    expect(doc.warehouseName, 'المخزن الرئيسي');
    expect(doc.totalValue, 240.5);
    expect(doc.reason, 'كسر أثناء الترتيب');
    expect(doc.lineCount, 2);
  });

  test('بند تالف بيتبعت بالحقول المطلوبة', () {
    final line = DamageLine(itemId: 'i1', itemName: 'سكر', quantity: 2.5, unitCost: 18);

    expect(line.toJson(), {'itemId': 'i1', 'quantity': 2.5, 'unitCost': 18});
  });

  test('مستند من غير سبب بيرجع null', () {
    final doc = DamageDocument.fromJson({
      'id': 'd2',
      'number': 'ADJ-00008',
      'adjustmentDate': '2026-12-29T20:00:00',
      'warehouseName': 'المخزن',
      'totalValue': 0,
      'reason': null,
      'lineCount': 0,
    });

    expect(doc.reason, isNull);
    expect(doc.lineCount, 0);
  });
}
