import 'package:firebase_core/firebase_core.dart';
import 'package:firebase_messaging/firebase_messaging.dart';

import '../api/api_client.dart';

/// تسجيل جهاز الموبايل عند سيرفر المحل لاستقبال إشعارات Push.
///
/// الإشعارات اختيارية: أي فشل في تهيئة Firebase أو في قراءة التوكن
/// مابيوقفش التطبيق ولا بيمنع الدخول — بيتخطّى بهدوء.
class PushService {
  PushService._();

  static bool _listening = false;

  /// بيتنادى بعد نجاح الدخول (فيه توكن جلسة صالح للسيرفر).
  static Future<void> register(ApiClient api) async {
    try {
      await Firebase.initializeApp();
      final messaging = FirebaseMessaging.instance;
      await messaging.requestPermission();

      final token = await messaging.getToken();
      if (token != null && token.isNotEmpty) {
        await _send(api, token);
      }

      if (!_listening) {
        _listening = true;
        messaging.onTokenRefresh.listen((fresh) => _send(api, fresh));
      }
    } catch (_) {
      // مفيش إعدادات إشعارات على الجهاز — التطبيق يكمل عادي.
    }
  }

  /// إلغاء تسجيل الجهاز عند الخروج من الحساب.
  static Future<void> unregister(ApiClient api) async {
    try {
      final token = await FirebaseMessaging.instance.getToken();
      if (token == null || token.isEmpty) return;
      await api.deleteJson('/api/devices/token?token=$token');
    } catch (_) {
      // تجاهل: أسوأ حالة التوكن يفضل مسجل لحد ما يتحدث في الدخول الجاي.
    }
  }

  static Future<void> _send(ApiClient api, String token) async {
    try {
      await api.postJson('/api/devices/token', {
        'token': token,
        'platform': 'android',
      });
    } catch (_) {
      // السيرفر مش متاح دلوقتي — التوكن هيتسجل في المرة الجاية.
    }
  }
}
