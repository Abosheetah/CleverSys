import 'package:cleversys_mobile/data/models.dart';
import 'package:flutter_test/flutter_test.dart';

/// الصلاحية: الحالة والأيام المتبقية بتتعرض زي ما السيرفر بيحسبها.
void main() {
  ExpiringItem item({String status = 'soon', int? daysLeft = 5, String? expiry = '2027-01-04'}) =>
      ExpiringItem.fromJson({
        'itemId': 'i1',
        'code': 'A-1',
        'name': 'لبن',
        'productionDate': '2026-12-01',
        'expiryDate': expiry,
        'daysLeft': daysLeft,
        'status': status,
        'availableQuantity': 12,
        'isActive': true,
      });

  test('صنف قرب ينتهي: باقي أيام', () {
    final row = item();
    expect(row.isExpired, isFalse);
    expect(row.daysLeftLabel, 'باقي 5 يوم');
    expect(row.availableQuantity, 12);
  });

  test('صنف انتهى: فات كام يوم', () {
    final row = item(status: 'expired', daysLeft: -3, expiry: '2026-12-27');
    expect(row.isExpired, isTrue);
    expect(row.daysLeftLabel, 'فات من 3 يوم');
  });

  test('بينتهي النهاردة', () {
    expect(item(daysLeft: 0).daysLeftLabel, 'بينتهي النهاردة');
  });

  test('من غير تاريخ صلاحية', () {
    final row = item(status: 'none', daysLeft: null, expiry: null);
    expect(row.expiryDate, isNull);
    expect(row.daysLeftLabel, 'من غير تاريخ');
  });
}
