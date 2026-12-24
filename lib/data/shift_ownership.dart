import 'models.dart';

/// الوردية دي بتاعة اللي داخل؟
///
/// بنقارن بمعرّف المستخدم الأول (لو الخدمة على الكمبيوتر بتبعته)، وباسم العرض
/// كاحتياطي — عشان الفحص يفضل صح حتى لو نسخة البرنامج على الكمبيوتر قديمة.
bool shiftBelongsToUser({
  required ShiftInfo? shift,
  required String userId,
  required String displayName,
}) {
  if (shift == null || !shift.isOpen) return false;

  final me = userId.trim();
  final owner = (shift.userId ?? '').trim();
  if (me.isNotEmpty && owner.isNotEmpty) {
    return me == owner;
  }

  final name = displayName.trim();
  return name.isNotEmpty && shift.cashierName.trim() == name;
}
