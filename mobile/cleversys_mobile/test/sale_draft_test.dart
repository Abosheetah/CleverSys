import 'package:cleversys_mobile/data/models.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  SaleDraftLine line({
    double quantity = 2,
    double unitPrice = 45,
    double cataloguePrice = 50,
    String itemId = 'item-1',
  }) =>
      SaleDraftLine(
        itemId: itemId,
        itemUnitId: 'unit-1',
        itemName: 'سكر',
        unitName: 'كيس',
        quantity: quantity,
        unitPrice: unitPrice,
        cataloguePrice: cataloguePrice,
      );

  group('حساب التذكرة', () {
    test('الإجمالي والخصم بيتحسبوا من السعر المسجّل في السيرفر', () {
      final draft = SaleDraft(
        clientRequestId: 'req-1',
        warehouseId: 'w-1',
        warehouseName: 'المخزن الرئيسي',
        paymentType: 'cash',
        lines: [line(), line(quantity: 1, unitPrice: 50, cataloguePrice: 50, itemId: 'item-2')],
      );

      expect(draft.subTotal, 140);
      expect(draft.catalogueTotal, 150);
      expect(draft.discountGiven, 10);
      expect(draft.paidNow, 140);
      expect(draft.remaining, 0);
    });

    test('البيع الآجل بيسجّل المقدَّم والمتبقي', () {
      final draft = SaleDraft(
        clientRequestId: 'req-2',
        warehouseId: 'w-1',
        warehouseName: 'المخزن الرئيسي',
        paymentType: 'credit',
        customerId: 'c-1',
        paidAmount: 40,
        lines: [line()],
      );

      expect(draft.subTotal, 90);
      expect(draft.paidNow, 40);
      expect(draft.remaining, 50);
    });

    test('السعر الأعلى من الأصلي مش بيتحسب خصم سالب', () {
      final draft = SaleDraft(
        clientRequestId: 'req-3',
        warehouseId: 'w-1',
        warehouseName: 'المخزن الرئيسي',
        paymentType: 'cash',
        lines: [line(unitPrice: 60, cataloguePrice: 50)],
      );

      expect(draft.discountGiven, 0);
      expect(draft.subTotal, 120);
    });
  });

  group('جسم الطلب للسيرفر', () {
    test('بيشيل clientRequestId ونوع الدفع والسطور', () {
      final draft = SaleDraft(
        clientRequestId: 'req-abc',
        warehouseId: 'w-1',
        warehouseName: 'المخزن الرئيسي',
        paymentType: 'cash',
        notes: '  ',
        lines: [line()],
      );

      final json = draft.toApiJson();

      expect(json['clientRequestId'], 'req-abc');
      expect(json['warehouseId'], 'w-1');
      expect(json['paymentType'], 'cash');
      expect(json['customerId'], isNull);
      expect(json['paidAmount'], 90);
      expect(json['notes'], isNull, reason: 'الملاحظات الفاضية تتبعت null');
      expect(json['allowExpiredLots'], false);
      expect((json['lines'] as List).length, 1);
      expect((json['lines'] as List).first['unitPrice'], 45);
    });

    test('موافقة المدير بتتبعت لما تكون موجودة', () {
      final draft = SaleDraft(
        clientRequestId: 'req-abc',
        warehouseId: 'w-1',
        warehouseName: 'المخزن الرئيسي',
        paymentType: 'cash',
        lines: [line()],
      );

      final withApproval = draft.toApiJson(
        managerUsername: 'manager',
        managerPassword: '1234',
        allowExpiredLots: true,
      );

      expect(withApproval['managerUsername'], 'manager');
      expect(withApproval['managerPassword'], '1234');
      expect(withApproval['allowExpiredLots'], true);
    });
  });

  group('التخزين والمزامنة', () {
    test('التذكرة بترجع زي ما هي بعد الحفظ على الموبايل', () {
      final draft = SaleDraft(
        clientRequestId: 'req-9',
        warehouseId: 'w-1',
        warehouseName: 'المخزن الرئيسي',
        paymentType: 'credit',
        customerId: 'c-9',
        customerName: 'شركة النور',
        paidAmount: 10,
        notes: 'باقي بكرة',
        lines: [line(), line(itemId: 'item-3', quantity: 1)],
      );

      final restored = SaleDraft.fromJson(draft.toJson());

      expect(restored.clientRequestId, 'req-9');
      expect(restored.paymentType, 'credit');
      expect(restored.customerId, 'c-9');
      expect(restored.customerName, 'شركة النور');
      expect(restored.paidAmount, 10);
      expect(restored.notes, 'باقي بكرة');
      expect(restored.lines.length, 2);
      expect(restored.lines.first.itemName, 'سكر');
      expect(restored.subTotal, draft.subTotal);
    });

    test('الإيصال الراجع من السيرفر بيتقرأ بأرقامه', () {
      final receipt = SaleReceipt.fromJson({
        'id': 'inv-1',
        'number': 'INV-2026-0001',
        'invoiceDate': '2026-12-21T13:30:00Z',
        'paymentType': 'cash',
        'customerName': null,
        'warehouseName': 'المخزن الرئيسي',
        'subTotal': 90,
        'discountAmount': 0,
        'total': 90,
        'paidAmount': 90,
        'remainingAmount': 0,
        'discountGiven': 10,
        'discountCeiling': 7.5,
        'discountApprovedBy': 'أحمد',
        'alreadyProcessed': false,
        'lines': [
          {'itemName': 'سكر', 'unitName': 'كيس', 'quantity': 2, 'unitPrice': 45, 'lineTotal': 90}
        ],
      });

      expect(receipt.number, 'INV-2026-0001');
      expect(receipt.total, 90);
      expect(receipt.discountGiven, 10);
      expect(receipt.discountApprovedBy, 'أحمد');
      expect(receipt.isCredit, false);
      expect(receipt.lines.single.unitName, 'كيس');
      expect(receipt.alreadyProcessed, false);
    });
  });

  group('تنبيه حد الائتمان', () {
    test('بيتجاهل حد الائتمان لو مش متسجل (صفر)', () {
      final customer = SaleCustomer.fromJson({
        'id': 'c-1',
        'code': 'C1',
        'name': 'عميل',
        'companyName': '',
        'mobile': '',
        'balance': 5000,
        'creditLimit': 0,
        'isActive': true,
      });

      expect(customer.exceedsLimit(1000), false);
      expect(customer.displayName, 'عميل');
    });

    test('بينبّه لو الرصيد + الفاتورة عدّى الحد', () {
      final customer = SaleCustomer.fromJson({
        'id': 'c-1',
        'code': 'C1',
        'name': 'عميل',
        'companyName': 'شركة',
        'mobile': '0100',
        'balance': 900,
        'creditLimit': 1000,
        'isActive': true,
      });

      expect(customer.exceedsLimit(50), false);
      expect(customer.exceedsLimit(150), true);
      expect(customer.displayName, 'شركة — عميل');
    });
  });

  group('خصم الفاتورة', () {
    test('بيتخصم من الصافي وبيتحسب على سقف الخصم', () {
      final draft = SaleDraft(
        clientRequestId: 'req-d1',
        warehouseId: 'w-1',
        warehouseName: 'المخزن الرئيسي',
        paymentType: 'cash',
        invoiceDiscount: 15,
        lines: [line()],
      );

      expect(draft.subTotal, 90);
      expect(draft.discountGiven, 10);
      expect(draft.invoiceDiscount, 15);
      expect(draft.totalDiscount, 25);
      expect(draft.netTotal, 75);
      expect(draft.paidNow, 75);
      expect(draft.remaining, 0);
      expect(draft.toApiJson()['invoiceDiscount'], 15);
    });

    test('مش بينزّل إجمالي الفاتورة تحت الصفر', () {
      final draft = SaleDraft(
        clientRequestId: 'req-d2',
        warehouseId: 'w-1',
        warehouseName: 'المخزن الرئيسي',
        paymentType: 'cash',
        invoiceDiscount: 500,
        lines: [line()],
      );

      expect(draft.netTotal, 0);
      expect(draft.paidNow, 0);
    });

    test('البيع الآجل بيسجّل المقدَّم والمتبقي على الصافي', () {
      final draft = SaleDraft(
        clientRequestId: 'req-d3',
        warehouseId: 'w-1',
        warehouseName: 'المخزن الرئيسي',
        paymentType: 'credit',
        customerId: 'c-1',
        invoiceDiscount: 10,
        paidAmount: 30,
        lines: [line()],
      );

      expect(draft.netTotal, 80);
      expect(draft.paidNow, 30);
      expect(draft.remaining, 50);
    });

    test('خصم الفاتورة بيتحفظ مع التذكرة على الموبايل (أوفلاين)', () {
      final draft = SaleDraft(
        clientRequestId: 'req-d4',
        warehouseId: 'w-1',
        warehouseName: 'المخزن الرئيسي',
        paymentType: 'cash',
        invoiceDiscount: 12.5,
        lines: [line()],
      );

      final back = SaleDraft.fromJson(draft.toJson());

      expect(back.invoiceDiscount, 12.5);
      expect(back.netTotal, draft.netTotal);
      expect(back.toApiJson()['invoiceDiscount'], 12.5);
    });
  });
}
