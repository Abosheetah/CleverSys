import 'package:cleversys_mobile/data/models.dart';
import 'package:flutter_test/flutter_test.dart';

/// مستند تسليم الوردية — قراءة أرقام الدرج اللي جاية من السيرفر.
void main() {
  Map<String, dynamic> payload({Object? status = 1}) => <String, dynamic>{
        'shiftId': 'shift-1',
        'userId': 'user-1',
        'cashierName': 'أحمد',
        'openedAt': '2026-12-29T08:00:00Z',
        'closedAt': null,
        'status': status,
        'openingBalance': 1000,
        'salesCount': 7,
        'salesTotal': 2450.5,
        'returnsTotal': 100,
        'expensesTotal': 50,
        'customerPaymentsTotal': 300,
        'expectedCash': 3600.5,
        'countedCash': null,
        'difference': null,
        'differenceReason': null,
        'forceClosedBy': null,
      };

  test('بيقرا كل أرقام الوردية المفتوحة', () {
    final handover = ShiftHandover.fromJson(payload());

    expect(handover.shiftId, 'shift-1');
    expect(handover.cashierName, 'أحمد');
    expect(handover.openedAt, isNotNull);
    expect(handover.closedAt, isNull);
    expect(handover.salesCount, 7);
    expect(handover.salesTotal, 2450.5);
    expect(handover.returnsTotal, 100);
    expect(handover.expensesTotal, 50);
    expect(handover.customerPaymentsTotal, 300);
    expect(handover.expectedCash, 3600.5);
    expect(handover.countedCash, isNull);
    expect(handover.difference, isNull);
    expect(handover.isClosed, isFalse);
  });

  test('الوردية المقفولة بتيجي بالحالة 2 وبفرق معدود', () {
    final handover = ShiftHandover.fromJson({
      ...payload(status: 2),
      'closedAt': '2026-12-29T20:00:00Z',
      'countedCash': 3580.5,
      'difference': -20,
      'differenceReason': 'باقي فكة',
      'forceClosedBy': 'المدير',
    });

    expect(handover.isClosed, isTrue);
    expect(handover.closedAt, isNotNull);
    expect(handover.countedCash, 3580.5);
    expect(handover.difference, -20);
    expect(handover.differenceReason, 'باقي فكة');
    expect(handover.forceClosedBy, 'المدير');
  });

  test('الحالة كنص مقفولة بتتقرا برضه', () {
    expect(ShiftHandover.fromJson(payload(status: 'Closed')).isClosed, isTrue);
    expect(ShiftHandover.fromJson(payload(status: 'open')).isClosed, isFalse);
  });

  test('الحقول الناقصة مبتكسرش الشاشة', () {
    final handover = ShiftHandover.fromJson(<String, dynamic>{});

    expect(handover.shiftId, '');
    expect(handover.salesCount, 0);
    expect(handover.expectedCash, 0);
    expect(handover.countedCash, isNull);
  });
}
