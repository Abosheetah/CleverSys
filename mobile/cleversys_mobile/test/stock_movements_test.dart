import 'package:cleversys_mobile/data/models.dart';
import 'package:flutter_test/flutter_test.dart';

/// حركة المخزون: السطور والملخص بيتقرأوا من رد السيرفر.
void main() {
  test('ملخص الحركة والسطور', () {
    final movements = StockMovements.fromJson({
      'inTotal': 120,
      'outTotal': 45.5,
      'netDelta': 74.5,
      'rows': [
        {
          'id': 'm1',
          'occurredAt': '2026-12-29T20:10:00',
          'itemId': 'i1',
          'itemCode': 'A-1',
          'itemName': 'سكر',
          'warehouseName': 'المخزن الرئيسي',
          'movementType': 'PurchaseReceipt',
          'typeName': 'شراء',
          'quantityDelta': 100,
          'reference': 'P-00007',
          'createdBy': 'أحمد',
        },
        {
          'id': 'm2',
          'occurredAt': '2026-12-29T21:00:00',
          'itemId': 'i1',
          'itemCode': 'A-1',
          'itemName': 'سكر',
          'warehouseName': 'المخزن الرئيسي',
          'movementType': 'SalesIssue',
          'typeName': '',
          'quantityDelta': -20,
          'reference': null,
          'createdBy': null,
        },
      ],
    });

    expect(movements.inTotal, 120);
    expect(movements.outTotal, 45.5);
    expect(movements.netDelta, 74.5);
    expect(movements.rows.length, 2);
    expect(movements.rows.first.isIn, isTrue);
    expect(movements.rows.first.typeLabel, 'شراء');
    expect(movements.rows.first.reference, 'P-00007');
    expect(movements.rows.last.isIn, isFalse);
    expect(movements.rows.last.typeLabel, 'SalesIssue');
    expect(movements.rows.last.reference, isNull);
  });

  test('حركة فاضية', () {
    final movements = StockMovements.fromJson({
      'inTotal': 0,
      'outTotal': 0,
      'netDelta': 0,
      'rows': const [],
    });

    expect(movements.rows, isEmpty);
    expect(movements.netDelta, 0);
  });
}
