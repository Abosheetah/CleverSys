import 'dart:math';

/// مفتاح منع التكرار لكل سند — ثابت مع السند من لحظة إنشائه على الموبايل،
/// فإعادة المحاولة أو تكرار المزامنة بيرجعوا نفس السند مش سند جديد.
String newClientRequestId() {
  final random = Random.secure();
  final bytes = List<int>.generate(16, (_) => random.nextInt(256));
  return bytes.map((b) => b.toRadixString(16).padLeft(2, '0')).join();
}
