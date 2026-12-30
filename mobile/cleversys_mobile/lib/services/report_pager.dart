/// تقطيع القوايم الطويلة لصفحات متساوية — عشان التقرير الطويل يتشارك كأكتر من صورة
/// بدل صورة واحدة طويلة مشوّهة. منطق بسيط بلا واجهة، عشان يتختبر لوحده.
library;

/// يقسّم [items] لمجموعات كل واحدة فيها [perPage] عنصر كحد أقصى.
List<List<T>> paginate<T>(List<T> items, int perPage) {
  if (perPage <= 0) {
    throw ArgumentError.value(perPage, 'perPage', 'لازم يكون أكبر من صفر');
  }

  final pages = <List<T>>[];
  for (var start = 0; start < items.length; start += perPage) {
    final end = start + perPage > items.length ? items.length : start + perPage;
    pages.add(items.sublist(start, end));
  }

  return pages;
}

/// عدد الصفحات المتوقّع من غير ما نبني القوايم.
int pageCount(int totalItems, int perPage) {
  if (perPage <= 0) {
    throw ArgumentError.value(perPage, 'perPage', 'لازم يكون أكبر من صفر');
  }

  if (totalItems <= 0) {
    return 0;
  }

  return (totalItems + perPage - 1) ~/ perPage;
}

/// وصف الصفحة اللي بيتكتب تحت كل صورة: «صفحة ٢ من ٣».
String pageLabel(int index, int total) {
  if (total <= 1) {
    return '';
  }

  return 'صفحة ${index + 1} من $total';
}
