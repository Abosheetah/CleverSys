import 'package:cleversys_mobile/data/models.dart';
import 'package:flutter_test/flutter_test.dart';

/// استلام التحويل: المتبقي والحالة بيتحسبوا من البنود اللي رجعت من السيرفر.
void main() {
  StockTransferSummary transfer({double received = 4, String status = 'Sent'}) =>
      StockTransferSummary.fromJson({
        'id': 't1',
        'number': 'TR-00003',
        'transferDate': '2026-12-29T18:00:00',
        'fromWarehouseName': 'الفرع',
        'toWarehouseName': 'المخزن الرئيسي',
        'status': status,
        'statusName': status == 'Sent' ? 'مُرسل' : 'مستلم',
        'notes': null,
        'lines': [
          {
            'lineId': 'l1',
            'itemId': 'i1',
            'itemName': 'سكر',
            'quantity': 10,
            'receivedQuantity': received,
            'remainingQuantity': 10 - received,
          },
          {
            'lineId': 'l2',
            'itemId': 'i2',
            'itemName': 'شاي',
            'quantity': 5,
            'receivedQuantity': 5,
            'remainingQuantity': 0,
          },
        ],
      });

  test('استلام جزئي: التحويل لسه مرسل والمتبقي ظاهر', () {
    final row = transfer();
    expect(row.isSent, isTrue);
    expect(row.isReceived, isFalse);
    expect(row.remainingTotal, 6);
    expect(row.lines.first.isDone, isFalse);
    expect(row.lines.last.isDone, isTrue);
  });

  test('استلام كامل: مفيش متبقي', () {
    final row = transfer(received: 10, status: 'Received');
    expect(row.isReceived, isTrue);
    expect(row.remainingTotal, 0);
    expect(row.lines.every((l) => l.isDone), isTrue);
  });
}
