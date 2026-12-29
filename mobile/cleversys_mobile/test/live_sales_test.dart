import 'package:cleversys_mobile/data/models.dart';
import 'package:flutter_test/flutter_test.dart';

/// شاشة المبيعات المباشرة: الأرقام وآخر الفواتير بتتقرأ من رد السيرفر.
void main() {
  test('ملخص المبيعات المباشرة بيتقرأ كامل', () {
    final live = LiveSales.fromJson({
      'generatedAt': '2026-12-29T21:40:00',
      'dayStart': '2026-12-29T00:00:00',
      'invoiceCount': 12,
      'totalSales': 4820.5,
      'cashSales': 3200,
      'creditSales': 1620.5,
      'returnedAmount': 150,
      'averageInvoice': 401.71,
      'recent': [
        {
          'id': 's1',
          'number': 'S-00012',
          'invoiceDate': '2026-12-29T21:38:00',
          'customerName': 'بقالة النور',
          'cashierName': 'أحمد',
          'warehouseName': 'المخزن الرئيسي',
          'paymentType': 'Credit',
          'total': 620.5,
          'returnedAmount': 0,
        },
      ],
    });

    expect(live.invoiceCount, 12);
    expect(live.totalSales, 4820.5);
    expect(live.cashSales, 3200);
    expect(live.creditSales, 1620.5);
    expect(live.returnedAmount, 150);
    expect(live.recent.single.number, 'S-00012');
    expect(live.recent.single.customerName, 'بقالة النور');
    expect(live.recent.single.isCash, isFalse);
    expect(live.recent.single.paymentLabel, 'آجل');
  });

  test('فاتورة كاش وطريقة الدفع بالعربي', () {
    final invoice = LiveSaleInvoice.fromJson({
      'id': 's2',
      'number': 'S-00013',
      'invoiceDate': '2026-12-29T21:45:00',
      'customerName': null,
      'cashierName': 'منى',
      'warehouseName': 'المخزن الرئيسي',
      'paymentType': 'Cash',
      'total': 90,
      'returnedAmount': 20,
    });

    expect(invoice.isCash, isTrue);
    expect(invoice.paymentLabel, 'كاش');
    expect(invoice.customerName, isNull);
    expect(invoice.returnedAmount, 20);
  });

  test('يوم فاضي: صفر فواتير وقايمة فاضية', () {
    final live = LiveSales.fromJson({
      'generatedAt': '2026-12-29T09:00:00',
      'invoiceCount': 0,
      'totalSales': 0,
      'cashSales': 0,
      'creditSales': 0,
      'returnedAmount': 0,
      'averageInvoice': 0,
      'recent': const [],
    });

    expect(live.invoiceCount, 0);
    expect(live.recent, isEmpty);
  });
}
