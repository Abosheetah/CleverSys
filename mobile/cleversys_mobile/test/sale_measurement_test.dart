import 'package:cleversys_mobile/data/models.dart';
import 'package:flutter_test/flutter_test.dart';

/// بيع بالكيلو والمتر: الشاشة لازم تفرّق بين الوزن والطول والعدد،
/// وتقرّب الكمية بنفس قواعد السيرفر قبل ما تبعتها.
void main() {
  test('نوع القياس من اسم الوحدة', () {
    expect(saleMeasurementKind('كجم'), saleMeasurementWeight);
    expect(saleMeasurementKind('كيلو'), saleMeasurementWeight);
    expect(saleMeasurementKind('Kg'), saleMeasurementWeight);
    expect(saleMeasurementKind('متر'), saleMeasurementLength);
    expect(saleMeasurementKind('سم'), saleMeasurementLength);
    expect(saleMeasurementKind('قطعة'), saleMeasurementCount);
    expect(saleMeasurementKind('كرتونة'), saleMeasurementCount);
    expect(saleMeasurementKind(''), saleMeasurementCount);
    expect(saleMeasurementKind(null), saleMeasurementCount);
  });

  test('الصنف الموزون بيتعامل وزن حتى لو اسم وحدته قطعة', () {
    expect(saleMeasurementKind('قطعة', isWeighed: true), saleMeasurementWeight);
  });

  test('التقريب: وزن ٣ خانات، طول خانتين، عدد بدون كسور', () {
    expect(roundSaleQuantity(1.23456, saleMeasurementWeight), 1.235);
    expect(roundSaleQuantity(2.3456, saleMeasurementLength), 2.35);
    expect(roundSaleQuantity(3.4, saleMeasurementCount), 3);
  });

  test('كمية أقل من جرام بتتقرب لصفر والسيرفر بيرفضها', () {
    expect(roundSaleQuantity(0.0004, saleMeasurementWeight), 0);
    expect(roundSaleQuantity(0.0006, saleMeasurementWeight), 0.001);
  });

  test('أسماء الخانات اللي الكاشير بيشوفها', () {
    expect(saleMeasurementLabel(saleMeasurementWeight), 'الوزن');
    expect(saleMeasurementLabel(saleMeasurementLength), 'الطول');
    expect(saleMeasurementLabel(saleMeasurementCount), 'الكمية');
  });

  test('خطوة زر الزيادة نص كيلو للوزن ووحدة للباقي', () {
    expect(saleMeasurementStep('كجم'), 0.5);
    expect(saleMeasurementStep('متر'), 1.0);
    expect(saleMeasurementStep('قطعة'), 1.0);
  });

  test('تفاصيل الصنف بتحمل نوع القياس من السيرفر', () {
    final details = SaleItemDetails.fromJson({
      'id': 'i1',
      'code': 'A-1',
      'name': 'فراخ',
      'isActive': true,
      'unitName': 'كجم',
      'sellingPrice': 120,
      'availableQuantity': 40.5,
      'isWeighed': true,
      'measurementKind': 'weight',
      'units': [
        {'id': 'u1', 'name': 'كجم', 'conversionFactor': 1, 'sellingPrice': 120, 'measurementKind': 'weight'},
      ],
      'expiryDate': null,
    });

    expect(details.isWeighed, isTrue);
    expect(details.measurementKind, saleMeasurementWeight);
    expect(details.units.single.measurementKind, saleMeasurementWeight);
  });
}
