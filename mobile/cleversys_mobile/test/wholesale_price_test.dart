import 'package:cleversys_mobile/data/models.dart';
import 'package:flutter_test/flutter_test.dart';

/// سعر الجملة: الوحدة بترجع سعر الجملة للعميل الجملة، والتجزئة للقطاعي،
/// ولو مفيش سعر جملة بترجع سعر الرف.
void main() {
  SaleUnit unit({double? wholesale}) => SaleUnit.fromJson(<String, dynamic>{
        'id': 'u1',
        'name': 'كرتونة',
        'conversionFactor': 12,
        'sellingPrice': 120,
        if (wholesale != null) 'wholesalePrice': wholesale,
      });

  test('عميل جملة بياخد سعر الجملة', () {
    expect(unit(wholesale: 100).priceFor(wholesale: true), 100);
  });

  test('القطاعي بياخد سعر التجزئة', () {
    expect(unit(wholesale: 100).priceFor(wholesale: false), 120);
  });

  test('مفيش سعر جملة — الجملة بترجع للتجزئة', () {
    expect(unit().priceFor(wholesale: true), 120);
  });

  test('نوع العميل هو اللي بيحدد الجملة', () {
    final retail = SaleCustomer.fromJson(<String, dynamic>{
      'id': 'c1',
      'name': 'عميل قطاعي',
      'customerType': 'Retail',
    });
    final wholesale = SaleCustomer.fromJson(<String, dynamic>{
      'id': 'c2',
      'name': 'تاجر',
      'customerType': 'Wholesale',
    });

    expect(retail.isWholesale, isFalse);
    expect(wholesale.isWholesale, isTrue);
  });

  test('عميل من غير نوع متسجل بيتعامل كقطاعي', () {
    final customer = SaleCustomer.fromJson(<String, dynamic>{'id': 'c3', 'name': 'بدون نوع'});

    expect(customer.isWholesale, isFalse);
  });
}
