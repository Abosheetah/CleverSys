import 'package:cleversys_mobile/data/models.dart';
import 'package:flutter_test/flutter_test.dart';

/// قراءة سجل تغييرات الأسعار من /api/items/{id}/price-history.
void main() {
  test('بيقرا سطر تغيير سعر', () {
    final row = PriceChangeRow.fromJson(<String, dynamic>{
      'oldPrice': 100,
      'newPrice': 140,
      'difference': 40,
      'changedByUsername': 'ali',
      'changedAt': '2026-12-29T18:00:00',
      'reason': 'غلاوة المورد',
    });

    expect(row.oldPrice, 100);
    expect(row.newPrice, 140);
    expect(row.difference, 40);
    expect(row.changedBy, 'ali');
    expect(row.reason, 'غلاوة المورد');
    expect(row.changedAt, isNotNull);
  });

  test('سطر من غير سبب مبتكسرش', () {
    final row = PriceChangeRow.fromJson(<String, dynamic>{
      'oldPrice': 50,
      'newPrice': 60,
      'difference': 10,
    });

    expect(row.reason, isNull);
    expect(row.changedBy, '');
  });
}
