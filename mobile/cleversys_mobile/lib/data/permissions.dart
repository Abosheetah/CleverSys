/// صلاحيات البرنامج زي ما هي في النظام (SystemPermission) — نفس الأرقام بالحرف،
/// عشان الموبايل ميعملش نسخة تانية من قواعد الصلاحيات.
class Permissions {
  static const int quickSale = 1 << 0;
  static const int sales = 1 << 1;
  static const int installments = 1 << 2;
  static const int items = 1 << 5;
  static const int customerLedger = 1 << 9;
  static const int suppliers = 1 << 13;
  static const int expenses = 1 << 15;
  static const int shifts = 1 << 19;
  static const int reports = 1 << 20;

  static bool has(int flags, int permission) => (flags & permission) == permission;
}
