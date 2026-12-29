import 'package:cleversys_mobile/data/models.dart';
import 'package:cleversys_mobile/data/shift_ownership.dart';
import 'package:flutter_test/flutter_test.dart';

ShiftInfo _shift({String? userId, String cashierName = 'أحمد', String status = 'open'}) => ShiftInfo(
      id: 's1',
      userId: userId,
      cashierName: cashierName,
      openedAt: null,
      openingBalance: 0,
      closedAt: null,
      expectedCash: 0,
      countedCash: null,
      difference: null,
      status: status,
      statusLabel: '',
      notes: null,
    );

void main() {
  group('shiftBelongsToUser', () {
    test('وردية بنفس معرّف المستخدم تبقى بتاعته', () {
      expect(
        shiftBelongsToUser(shift: _shift(userId: 'u-1'), userId: 'u-1', displayName: 'أحمد'),
        isTrue,
      );
    });

    test('وردية على معرّف تاني مش بتاعته حتى لو نفس الاسم', () {
      expect(
        shiftBelongsToUser(shift: _shift(userId: 'u-2'), userId: 'u-1', displayName: 'أحمد'),
        isFalse,
      );
    });

    test('من غير معرّف: بنقارن اسم الكاشير', () {
      expect(
        shiftBelongsToUser(shift: _shift(cashierName: 'أحمد'), userId: 'u-1', displayName: 'أحمد'),
        isTrue,
      );
      expect(
        shiftBelongsToUser(shift: _shift(cashierName: 'أحمد'), userId: 'u-1', displayName: 'محمد'),
        isFalse,
      );
    });

    test('مفيش وردية أو وردية مقفولة مش بتفتح التطبيق', () {
      expect(shiftBelongsToUser(shift: null, userId: 'u-1', displayName: 'أحمد'), isFalse);
      expect(
        shiftBelongsToUser(
          shift: _shift(userId: 'u-1', status: 'closed'),
          userId: 'u-1',
          displayName: 'أحمد',
        ),
        isFalse,
      );
    });
  });
}
