import 'package:cleversys_mobile/data/models.dart';
import 'package:flutter_test/flutter_test.dart';

/// قراءة بيانات المرتجع: بنود الفاتورة، المتاح للرد، وهل الفاتورة قديمة.
void main() {
  test('بيقرا فاتورة قابلة للرد ببنودها', () {
    final invoice = ReturnableInvoice.fromJson(<String, dynamic>{
      'id': 'inv-1',
      'number': 'SALE-5',
      'customerName': 'أحمد',
      'invoiceDate': '2026-12-28T10:00:00',
      'isOld': false,
      'items': [
        {
          'salesInvoiceItemId': 'line-1',
          'itemName': 'شاي',
          'unitName': 'قطعة',
          'quantity': 5,
          'alreadyReturned': 2,
          'returnable': 3,
          'unitPrice': 20,
        },
      ],
    });

    expect(invoice.number, 'SALE-5');
    expect(invoice.isOld, isFalse);
    expect(invoice.items.single.returnable, 3);
    expect(invoice.items.single.unitPrice, 20);
  });

  test('فاتورة قديمة بتتعلم isOld', () {
    final invoice = ReturnableInvoice.fromJson(<String, dynamic>{'id': 'inv-2', 'isOld': true});

    expect(invoice.isOld, isTrue);
    expect(invoice.items, isEmpty);
  });

  test('بيقرا نتيجة تسجيل المرتجع', () {
    final created = CreatedReturn.fromJson(<String, dynamic>{
      'id': 'ret-1',
      'number': 'SR-9',
      'total': 60,
    });

    expect(created.number, 'SR-9');
    expect(created.total, 60);
  });
}
