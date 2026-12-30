import 'package:cleversys_mobile/data/models.dart';
import 'package:flutter_test/flutter_test.dart';

/// الجرد الأعمى: طول العد مفيش رصيد نظام ولا فرق في الرد، وبعد التسليم بيظهروا.
void main() {
  Map<String, dynamic> session({required String status, bool withSystem = false}) => {
        'id': 'st1',
        'number': 'STK-00001',
        'warehouseId': 'w1',
        'warehouseName': 'المخزن الرئيسي',
        'status': status,
        'statusName': status == 'Counting' ? 'جاري العد' : 'مستني اعتماد المالك',
        'startedAt': '2026-12-30T01:00:00',
        'submittedAt': status == 'Counting' ? null : '2026-12-30T02:00:00',
        'approvedAt': null,
        'approvalReason': null,
        'hasVariance': withSystem,
        'lines': [
          {
            'id': 'l1',
            'itemId': 'i1',
            'itemCode': 'A-1',
            'itemName': 'سكر',
            'countedQuantity': 8,
            'systemQuantity': withSystem ? 10 : null,
            'variance': withSystem ? -2 : null,
          },
        ],
      };

  test('أثناء العد: مفيش رصيد نظام ولا فرق (جرد أعمى)', () {
    final row = StocktakeSummary.fromJson(session(status: 'Counting'));

    expect(row.isCounting, isTrue);
    expect(row.lines.single.systemQuantity, isNull);
    expect(row.lines.single.variance, isNull);
    expect(row.lines.single.countedQuantity, 8);
    expect(row.hasVariance, isFalse);
  });

  test('بعد التسليم: الفرق بيظهر للمالك', () {
    final row = StocktakeSummary.fromJson(session(status: 'PendingApproval', withSystem: true));

    expect(row.isPendingApproval, isTrue);
    expect(row.lines.single.systemQuantity, 10);
    expect(row.lines.single.variance, -2);
    expect(row.lines.single.hasVariance, isTrue);
    expect(row.hasVariance, isTrue);
  });
}
