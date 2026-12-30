import 'package:cleversys_mobile/data/models.dart';
import 'package:flutter_test/flutter_test.dart';

/// فتح وقفل الوردية من الموبايل: التطبيق لازم يقرأ رد السيرفر بعد الفتح
/// (وردية مفتوحة برصيد افتتاحي) وبعد القفل (نقدية معدودة وفرق محسوب).
void main() {
  test('رد فتح الوردية: مفتوحة بالرصيد الافتتاحي', () {
    final shift = ShiftInfo.fromJson(<String, dynamic>{
      'id': '11111111-1111-1111-1111-111111111111',
      'userId': '22222222-2222-2222-2222-222222222222',
      'cashierName': 'أحمد سعيد',
      'openedAt': '2026-12-30T09:00:00',
      'openingBalance': 1500.0,
      'closedAt': null,
      'expectedCash': 1500.0,
      'countedCash': null,
      'difference': null,
      'status': 'open',
      'statusLabel': 'مفتوحة',
      'notes': null,
    });

    expect(shift.isOpen, isTrue);
    expect(shift.openingBalance, 1500.0);
    expect(shift.countedCash, isNull);
  });

  test('رد قفل الوردية: النقدية المعدودة والفرق', () {
    final shift = ShiftInfo.fromJson(<String, dynamic>{
      'id': '11111111-1111-1111-1111-111111111111',
      'userId': '22222222-2222-2222-2222-222222222222',
      'cashierName': 'أحمد سعيد',
      'openedAt': '2026-12-30T09:00:00',
      'openingBalance': 1500.0,
      'closedAt': '2026-12-30T22:00:00',
      'expectedCash': 10040.25,
      'countedCash': 10000.0,
      'difference': -40.25,
      'status': 'closed',
      'statusLabel': 'مقفولة',
      'notes': 'عجز ٤٠.٢٥',
    });

    expect(shift.isOpen, isFalse);
    expect(shift.countedCash, 10000.0);
    expect(shift.difference, -40.25);
    expect(shift.notes, 'عجز ٤٠.٢٥');
  });
}
