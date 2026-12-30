import 'package:cleversys_mobile/data/models.dart';
import 'package:flutter_test/flutter_test.dart';

/// استلام مشتريات: البند بيحمل الكمية والسعر اللي وصلوا، والفاتورة بتتعرض بالمدفوع والمتبقي.
void main() {
  test('بند استلام: الإجمالي والتحويل للسيرفر', () {
    final line = PurchaseReceiveLine(
      itemId: 'i1',
      itemName: 'سكر',
      itemUnitId: 'u1',
      unitName: 'كرتونة',
      quantity: 3,
      unitCost: 250.5,
    );

    expect(line.lineTotal, 751.5);
    expect(line.toJson(), {
      'itemId': 'i1',
      'itemUnitId': 'u1',
      'quantity': 3.0,
      'unitCost': 250.5,
    });
  });

  test('تعديل الكمية والسعر بيفضل على نفس الصنف', () {
    final line = PurchaseReceiveLine(
      itemId: 'i1',
      itemName: 'سكر',
      itemUnitId: 'u1',
      unitName: 'كرتونة',
      quantity: 3,
      unitCost: 250,
    );

    final edited = line.copyWith(quantity: 2, unitCost: 240);

    expect(edited.itemId, 'i1');
    expect(edited.unitName, 'كرتونة');
    expect(edited.lineTotal, 480);
  });

  test('فاتورة شراء: المدفوع والمتبقي', () {
    final invoice = PurchaseInvoiceRow.fromJson({
      'id': 'p1',
      'number': 'P-00021',
      'invoiceDate': '2026-12-30T03:00:00',
      'supplierName': 'شركة النور',
      'warehouseName': 'المخزن الرئيسي',
      'paymentType': 'Credit',
      'total': 1500,
      'paidAmount': 500,
      'remainingAmount': 1000,
    });

    expect(invoice.isPaid, isFalse);
    expect(invoice.paymentLabel, 'آجل');
    expect(invoice.remainingAmount, 1000);
  });
}
