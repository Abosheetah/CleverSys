import 'package:cleversys_mobile/data/models.dart';
import 'package:flutter_test/flutter_test.dart';

/// قراءة بيانات التقسيط من ردود /api/installments.
void main() {
  test('بيقرا خطة تقسيط في القايمة', () {
    final plan = InstallmentPlanSummary.fromJson(<String, dynamic>{
      'id': 'plan-1',
      'invoiceNumber': 'SALE-10',
      'customerName': 'أحمد',
      'financedAmount': 1200,
      'totalPaid': 300,
      'paidCount': 1,
      'overdueCount': 2,
      'pendingCount': 5,
      'isCompleted': false,
    });

    expect(plan.id, 'plan-1');
    expect(plan.customerName, 'أحمد');
    expect(plan.remaining, 900);
    expect(plan.overdueCount, 2);
    expect(plan.isCompleted, isFalse);
  });

  test('بيقرا خطة بكل أقساطها', () {
    final plan = InstallmentPlanDetail.fromJson(<String, dynamic>{
      'id': 'plan-2',
      'invoiceNumber': 'SALE-11',
      'customerName': 'سارة',
      'financedAmount': 600,
      'totalPaid': 200,
      'isCompleted': false,
      'installments': [
        {
          'sequence': 1,
          'dueDate': '2026-12-30T00:00:00',
          'amount': 200,
          'paidAmount': 200,
          'isPaid': true,
        },
        {
          'sequence': 2,
          'dueDate': '2027-01-30T00:00:00',
          'amount': 200,
          'paidAmount': 0,
          'isPaid': false,
        },
      ],
    });

    expect(plan.installments.length, 2);
    expect(plan.installments.first.isPaid, isTrue);
    expect(plan.installments.last.remaining, 200);
    expect(plan.remaining, 400);
  });

  test('بيقرا القسط المستحق', () {
    final due = DueInstallment.fromJson(<String, dynamic>{
      'planId': 'plan-3',
      'invoiceNumber': 'SALE-12',
      'customerName': 'منى',
      'sequence': 3,
      'dueDate': '2026-12-31T00:00:00',
      'remaining': 150.5,
      'status': 'متأخر',
    });

    expect(due.planId, 'plan-3');
    expect(due.sequence, 3);
    expect(due.remaining, 150.5);
    expect(due.status, 'متأخر');
  });

  test('خطة من غير أقساط مبتكسرش', () {
    final plan = InstallmentPlanDetail.fromJson(<String, dynamic>{'id': 'plan-4'});

    expect(plan.installments, isEmpty);
    expect(plan.remaining, 0);
  });
}
