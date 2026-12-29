import 'package:cleversys_mobile/data/models.dart';
import 'package:flutter_test/flutter_test.dart';

/// فتح ملف عميل آجل من الموبايل: التطبيق لازم يقرأ رد السيرفر
/// ويفرّق بين عميل جديد وعميل موجود بنفس الموبايل.
void main() {
  Map<String, dynamic> customerJson({String id = 'c1'}) => {
        'id': id,
        'code': 'C-00012',
        'name': 'أحمد',
        'companyName': 'بقالة النور',
        'mobile': '01060322378',
        'balance': 0,
        'creditLimit': 1500,
        'isActive': true,
        'customerType': 'Retail',
      };

  test('عميل جديد: existing = false والبيانات بتتقرأ صح', () {
    final created = CreatedSaleCustomer.fromJson({
      'customer': customerJson(),
      'existing': false,
    });

    expect(created.existing, isFalse);
    expect(created.customer.code, 'C-00012');
    expect(created.customer.creditLimit, 1500);
    expect(created.customer.displayName, 'بقالة النور — أحمد');
    expect(created.customer.isWholesale, isFalse);
  });

  test('رقم مسجّل قبل كده: existing = true ونفس الملف بيترجع', () {
    final created = CreatedSaleCustomer.fromJson({
      'customer': customerJson(id: 'c9'),
      'existing': true,
    });

    expect(created.existing, isTrue);
    expect(created.customer.id, 'c9');
  });

  test('عميل جملة بياخد سعر الجملة', () {
    final created = CreatedSaleCustomer.fromJson({
      'customer': {...customerJson(), 'customerType': 'Wholesale'},
      'existing': false,
    });

    expect(created.customer.isWholesale, isTrue);
  });

  test('حد الائتمان صفر معناه مفيش حد', () {
    final created = CreatedSaleCustomer.fromJson({
      'customer': {...customerJson(), 'creditLimit': 0},
      'existing': false,
    });

    expect(created.customer.exceedsLimit(99999), isFalse);
  });
}
