import 'package:cleversys_mobile/services/report_pager.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  test('يقسّم القايمة لصفحات بحجم ثابت', () {
    final pages = paginate<int>(List<int>.generate(25, (i) => i), 10);

    expect(pages.length, 3);
    expect(pages.first.length, 10);
    expect(pages.last.length, 5);
    expect(pages.expand((p) => p).length, 25);
  });

  test('قايمة فاضية = صفر صفحات', () {
    expect(paginate<String>(const <String>[], 5), isEmpty);
    expect(pageCount(0, 5), 0);
  });

  test('حجم صفحة غير صالح بيرمي خطأ واضح', () {
    expect(() => paginate<int>(const <int>[1], 0), throwsArgumentError);
    expect(() => pageCount(10, -1), throwsArgumentError);
  });

  test('عدد الصفحات بيغطي الباقي', () {
    expect(pageCount(1, 10), 1);
    expect(pageCount(10, 10), 1);
    expect(pageCount(11, 10), 2);
    expect(pageCount(25, 10), 3);
  });

  test('عنوان الصفحة بيظهر لما يبقى فيه أكتر من صفحة', () {
    expect(pageLabel(0, 1), '');
    expect(pageLabel(0, 3), 'صفحة 1 من 3');
    expect(pageLabel(2, 3), 'صفحة 3 من 3');
  });
}
