import 'package:cleversys_mobile/data/models.dart';
import 'package:flutter_test/flutter_test.dart';

/// قراءة بيانات المصروف ونوعه من ردود /api/expenses.
void main() {
  test('بيقرا نوع المصروف', () {
    final type = ExpenseTypeOption.fromJson(<String, dynamic>{
      'id': 'type-1',
      'name': 'كهربا',
    });

    expect(type.id, 'type-1');
    expect(type.name, 'كهربا');
  });

  test('بيقرا المصروف اللي اتسجل', () {
    final created = CreatedExpense.fromJson(<String, dynamic>{
      'id': 'exp-1',
      'expenseTypeName': 'كهربا',
      'amount': 120.5,
      'hasReceipt': true,
    });

    expect(created.id, 'exp-1');
    expect(created.expenseTypeName, 'كهربا');
    expect(created.amount, 120.5);
    expect(created.hasReceipt, isTrue);
  });

  test('مصروف من غير صورة بيبقى hasReceipt=false', () {
    final created = CreatedExpense.fromJson(<String, dynamic>{
      'id': 'exp-2',
      'expenseTypeName': 'نقل',
      'amount': 40,
    });

    expect(created.hasReceipt, isFalse);
    expect(created.amount, 40);
  });
}
