import 'package:cleversys_mobile/data/models.dart';
import 'package:flutter_test/flutter_test.dart';

/// إشعارات التطبيق: النوع والنص وحالة القراءة، وإعدادات كل نوع.
void main() {
  test('قايمة الإشعارات وعدد غير المقروء', () {
    final feed = NotificationsFeed.fromJson({
      'unreadCount': 1,
      'items': [
        {
          'id': 'n1',
          'kind': 'InstallmentDue',
          'message': 'العميل أحمد — غدًا تاريخ سداد قسط رقم 1',
          'dueDate': '2026-12-31T00:00:00',
          'isRead': false,
          'createdAt': '2026-12-30T01:00:00',
          'customerName': 'أحمد',
          'invoiceNumber': 'S-00012',
        },
        {
          'id': 'n2',
          'kind': 'VoucherOverReference',
          'message': 'سند قبض تعدّى الحد المرجعي',
          'dueDate': '2026-12-30T00:00:00',
          'isRead': true,
          'createdAt': '2026-12-30T02:00:00',
          'customerName': null,
          'invoiceNumber': null,
        },
      ],
    });

    expect(feed.unreadCount, 1);
    expect(feed.items.length, 2);
    expect(feed.items.first.isRead, isFalse);
    expect(feed.items.first.kindLabel, 'قسط مستحق');
    expect(feed.items.last.kindLabel, 'سند تعدّى الحد');
    expect(feed.items.last.customerName, isNull);
  });

  test('إعدادات الإشعارات: كل نوع لوحده', () {
    final settings = NotificationSettingsView.fromJson({
      'installmentLeadDays': 7,
      'installmentDueEnabled': true,
      'voucherOverReferenceEnabled': false,
    });

    expect(settings.installmentLeadDays, 7);
    expect(settings.installmentDueEnabled, isTrue);
    expect(settings.voucherOverReferenceEnabled, isFalse);
  });

  test('إعدادات ناقصة بتاخد القيم الافتراضية', () {
    final settings = NotificationSettingsView.fromJson(const {});

    expect(settings.installmentLeadDays, 1);
    expect(settings.installmentDueEnabled, isTrue);
    expect(settings.voucherOverReferenceEnabled, isTrue);
  });
}
