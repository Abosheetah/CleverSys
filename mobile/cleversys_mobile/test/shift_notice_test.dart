import 'package:cleversys_mobile/data/models.dart';
import 'package:cleversys_mobile/data/shift_ownership.dart';
import 'package:cleversys_mobile/widgets/shift_notice.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';

ShiftInfo shift({
  String? userId,
  String cashierName = 'محمد',
  String status = 'open',
}) =>
    ShiftInfo(
      id: 'shift-1',
      userId: userId,
      cashierName: cashierName,
      openedAt: DateTime(2026, 12, 24, 9, 15),
      openingBalance: 500,
      closedAt: null,
      expectedCash: 1200,
      countedCash: null,
      difference: null,
      status: status,
      statusLabel: status == 'open' ? 'مفتوحة' : 'مقفولة',
      notes: null,
    );

void main() {
  group('مين صاحب الوردية', () {
    test('بالمعرّف لما الخدمة بتبعته', () {
      expect(
        shiftBelongsToUser(
          shift: shift(userId: 'u-1', cashierName: 'اسم تاني'),
          userId: 'u-1',
          displayName: 'محمد',
        ),
        isTrue,
      );
      expect(
        shiftBelongsToUser(
          shift: shift(userId: 'u-2'),
          userId: 'u-1',
          displayName: 'محمد',
        ),
        isFalse,
      );
    });

    test('بالاسم كاحتياطي لو مفيش معرّف', () {
      expect(
        shiftBelongsToUser(
          shift: shift(cashierName: 'محمد'),
          userId: '',
          displayName: 'محمد',
        ),
        isTrue,
      );
      expect(
        shiftBelongsToUser(
          shift: shift(cashierName: 'حد تاني'),
          userId: '',
          displayName: 'محمد',
        ),
        isFalse,
      );
    });

    test('الوردية المقفولة مش بتاعة حد', () {
      expect(
        shiftBelongsToUser(
          shift: shift(userId: 'u-1', status: 'closed'),
          userId: 'u-1',
          displayName: 'محمد',
        ),
        isFalse,
      );
      expect(
        shiftBelongsToUser(shift: null, userId: 'u-1', displayName: 'محمد'),
        isFalse,
      );
    });
  });

  group('رسالة الوردية في التطبيق', () {
    testWidgets('بتقول إن الفتح والقفل من البرنامج على الكمبيوتر، ومفيش زرار فتح', (tester) async {
      await tester.pumpWidget(
        MaterialApp(
          home: ShiftNotice(
            title: 'مفيش وردية مفتوحة باسمك',
            message: 'فتح الوردية وقفلها بيحصل من برنامج كليفر على الكمبيوتر بس.',
            onRefresh: () async {},
            onLogout: () async {},
          ),
        ),
      );

      expect(find.text('مفيش وردية مفتوحة باسمك'), findsOneWidget);
      expect(find.textContaining('من برنامج كليفر على الكمبيوتر'), findsOneWidget);
      expect(find.text('تحديث'), findsOneWidget);
      expect(find.text('تسجيل الخروج'), findsOneWidget);

      // مفيش أي إجراء على الوردية من الموبايل: لا زرار فتح ولا إقفال ولا خانة رصيد.
      expect(find.byType(TextField), findsNothing);
      expect(find.widgetWithText(FilledButton, 'فتح الوردية'), findsNothing);
      expect(find.widgetWithText(OutlinedButton, 'إقفال الوردية'), findsNothing);
    });

    testWidgets('زرار تحديث بينادى إعادة الفحص', (tester) async {
      var refreshed = 0;
      await tester.pumpWidget(
        MaterialApp(
          home: ShiftNotice(
            title: 'الوردية مفتوحة على اسم حد تاني',
            message: 'التطبيق مش هيفتح لحد ما الوردية دي تتقفل.',
            onRefresh: () async => refreshed++,
          ),
        ),
      );

      await tester.tap(find.text('تحديث'));
      await tester.pump();

      expect(refreshed, 1);
      expect(find.text('تسجيل الخروج'), findsNothing);
    });
  });
}
