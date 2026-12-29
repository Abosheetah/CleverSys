import 'package:cleversys_mobile/data/models.dart';
import 'package:flutter_test/flutter_test.dart';

/// الوردية المنسية — قراءة بيانات التنبيه اللي جاية من /api/shifts/stale.
void main() {
  test('بيقرا بيانات الوردية المنسية', () {
    final shift = StaleShift.fromJson(<String, dynamic>{
      'shiftId': 'shift-9',
      'userId': 'user-3',
      'cashierName': 'أحمد',
      'openedAt': '2026-12-28T08:00:00Z',
      'hoursOpen': 20.5,
    });

    expect(shift.shiftId, 'shift-9');
    expect(shift.userId, 'user-3');
    expect(shift.cashierName, 'أحمد');
    expect(shift.openedAt, isNotNull);
    expect(shift.hoursOpen, 20.5);
  });

  test('الحقول الناقصة مبتكسرش الشاشة', () {
    final shift = StaleShift.fromJson(<String, dynamic>{});

    expect(shift.shiftId, '');
    expect(shift.cashierName, '');
    expect(shift.hoursOpen, 0);
    expect(shift.openedAt, isNull);
  });
}
