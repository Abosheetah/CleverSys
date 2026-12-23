import 'package:device_info_plus/device_info_plus.dart';
import 'package:flutter/foundation.dart';

/// وصف الجهاز اللي بيتسجل على السند: نظام التشغيل + الموديل.
class DeviceIdentity {
  const DeviceIdentity({required this.model, required this.osVersion});

  final String model;
  final String osVersion;

  String get label {
    if (osVersion.isEmpty) return model;
    if (model.isEmpty) return osVersion;
    return '$osVersion · $model';
  }
}

/// بيقرأ نوع الجهاز وموديله مرة واحدة عند التشغيل (بدون صلاحيات إضافية).
/// لو أي حاجة فشلت بيرجع وصف عام بدل ما يوقف التطبيق.
Future<DeviceIdentity> resolveDeviceIdentity() async {
  try {
    final plugin = DeviceInfoPlugin();

    if (kIsWeb) {
      final web = await plugin.webBrowserInfo;
      return DeviceIdentity(model: web.browserName.name, osVersion: 'Web');
    }

    switch (defaultTargetPlatform) {
      case TargetPlatform.android:
        final info = await plugin.androidInfo;
        return DeviceIdentity(
          model: '${info.manufacturer} ${info.model}'.trim(),
          osVersion: 'Android ${info.version.release}',
        );
      case TargetPlatform.iOS:
        final info = await plugin.iosInfo;
        return DeviceIdentity(
          model: info.utsname.machine,
          osVersion: 'iOS ${info.systemVersion}',
        );
      default:
        return DeviceIdentity(model: defaultTargetPlatform.name, osVersion: '');
    }
  } catch (_) {
    return DeviceIdentity(model: kIsWeb ? 'Web' : defaultTargetPlatform.name, osVersion: '');
  }
}
