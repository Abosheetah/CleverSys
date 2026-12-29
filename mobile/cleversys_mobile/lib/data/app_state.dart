import 'dart:math';

import 'package:flutter/foundation.dart';
import 'package:shared_preferences/shared_preferences.dart';

import '../api/api_client.dart';
import 'device_info.dart';
import 'models.dart';
import 'shift_ownership.dart';
import 'local_store.dart';
import 'permissions.dart';
import 'repository.dart';

/// حالة التطبيق المشتركة: الجلسة، الدور، الصلاحيات، السيرفر، آخر مزامنة.
class AppState extends ChangeNotifier {
  AppState({
    required this.api,
    required this.store,
    required this.prefs,
    required this.repository,
    required this.device,
  });

  final ApiClient api;
  final LocalStore store;
  final SharedPreferences prefs;
  final Repository repository;

  /// نوع الجهاز وموديله — بيتسجل على كل سند بيتسجل من التطبيق.
  final DeviceIdentity device;

  static const _kBaseUrl = 'baseUrl';
  static const _kToken = 'token';
  static const _kTokenExpiry = 'tokenExpiry';
  static const _kDisplayName = 'displayName';
  static const _kUsername = 'username';
  static const _kRole = 'role';
  static const _kPermissions = 'permissions';
  static const _kLastSync = 'lastSyncUtc';
  static const _kDeviceTag = 'deviceTag';
  static const _kUserId = 'userId';

  String get baseUrl => api.baseUrl;

  /// معرّف المستخدم اللي داخل — بيتحفظ مع الجلسة.
  String get userId => prefs.getString(_kUserId) ?? '';
  String get displayName => prefs.getString(_kDisplayName) ?? prefs.getString(_kUsername) ?? '';
  String get role => prefs.getString(_kRole) ?? '';

  /// الصلاحيات الفعلية اللي راجعة من السيرفر (نفس سياسة البرنامج).
  int get permissions => prefs.getInt(_kPermissions) ?? 0;

  bool get isLoggedIn {
    final token = prefs.getString(_kToken);
    if (token == null || token.isEmpty) return false;
    final expiry = DateTime.tryParse(prefs.getString(_kTokenExpiry) ?? '');
    if (expiry != null && expiry.isBefore(DateTime.now().toUtc())) return false;
    return true;
  }

  bool get isCashier => role == 'Cashier';

  /// الوردية المفتوحة دي بتاعة اللي داخل؟ (بالمعرّف، وبالاسم كاحتياطي)
  bool ownsShift(ShiftInfo? shift) => shiftBelongsToUser(
        shift: shift,
        userId: userId,
        displayName: displayName,
      );

  /// السندات لصاحب المحل والمدير بس — الكاشير مالوش سندات في النسخة دي.
  bool get canUseVouchers => isManagerOrAdmin;

  /// معرّف قصير للجهاز بيتحفظ أول مرة — بيتبعت مع كل سند عشان البرنامج يعرف
  /// الحركة جت من أنهي جهاز (مش سر ولا معرّف شخصي).
  String get deviceTag {
    final existing = prefs.getString(_kDeviceTag);
    if (existing != null && existing.isNotEmpty) {
      return existing;
    }

    final random = Random.secure();
    final suffix = List<int>.generate(3, (_) => random.nextInt(256))
        .map((b) => b.toRadixString(16).padLeft(2, '0'))
        .join();
    final platform = kIsWeb ? 'web' : defaultTargetPlatform.name;
    final tag = '$platform-$suffix';
    prefs.setString(_kDeviceTag, tag);
    return tag;
  }

  /// اسم الدور اللي يظهر في الشاشة.
  String get roleLabel => switch (role) {
        'Admin' => 'صاحب المحل',
        'Manager' => 'مدير',
        'Cashier' => 'كاشير',
        'Viewer' => 'مشاهدة',
        _ => '',
      };

  bool get canUseShifts => Permissions.has(permissions, Permissions.shifts);

  /// التقسيط: صلاحية الأقساط زي البرنامج (الكاشير عنده أقساط).
  bool get canUseInstallments =>
      isManagerOrAdmin || Permissions.has(permissions, Permissions.installments);

  /// مصروف من الموبايل: الكاشير بحد ٥٠٠ جنيه، وصاحب المحل والمدير بصلاحية المصاريف.
  bool get canUseExpenses =>
      isManagerOrAdmin ||
      Permissions.has(permissions, Permissions.expenses) ||
      canSell;

  /// البيع من الموبايل: صلاحية نقطة البيع أو المبيعات — زي البرنامج.
  bool get canSell =>
      Permissions.has(permissions, Permissions.quickSale) ||
      Permissions.has(permissions, Permissions.sales);

  /// المدير وصاحب المحل بس اللي يقدروا يوافقوا على خصم أعلى من المسموح للكاشير.
  bool get canApproveDiscount => role == 'Admin' || role == 'Manager';
  bool get canSeeItems => Permissions.has(permissions, Permissions.items);
  /// صاحب المحل أو المدير — الاتنين زي بعض في كل الصلاحيات.
  bool get isManagerOrAdmin => role == 'Admin' || role == 'Manager';

  /// المديونيات وكشف العميل لصاحب المحل والمدير بس — الكاشير مالوش فيها حاجة.
  bool get canSeeDebts => isManagerOrAdmin;

  /// الموردون وكشف حسابهم: صلاحية الموردين زي البرنامج (صاحب المحل/المدير عندهم كل الصلاحيات).
  bool get canSeeSuppliers => Permissions.has(permissions, Permissions.suppliers);

  /// الخزنة وحركة النقدية: تقارير.
  bool get canSeeTreasury => Permissions.has(permissions, Permissions.reports);
  bool get canSeeReports => Permissions.has(permissions, Permissions.reports);

  DateTime? get lastSync {
    final value = prefs.getString(_kLastSync);
    return value == null ? null : DateTime.tryParse(value)?.toLocal();
  }

  Future<void> setServer(String url) async {
    api.baseUrl = url;
    await prefs.setString(_kBaseUrl, api.baseUrl);
    notifyListeners();
  }

  Future<void> saveSession(LoginResult result) async {
    api.token = result.token;
    await prefs.setString(_kToken, result.token);
    await prefs.setString(_kTokenExpiry, result.expiresAtUtc.toIso8601String());
    await prefs.setString(_kUsername, result.username);
    await prefs.setString(_kDisplayName, result.displayName);
    await prefs.setString(_kRole, result.role);
    await prefs.setInt(_kPermissions, result.permissions);
    await prefs.setString(_kUserId, result.userId ?? '');
    notifyListeners();
  }

  Future<void> logout() async {
    api.token = null;
    await prefs.remove(_kToken);
    await prefs.remove(_kTokenExpiry);
    await prefs.remove(_kRole);
    await prefs.remove(_kPermissions);
    await prefs.remove(_kUserId);
    notifyListeners();
  }

  Future<void> markSynced(DateTime when) async {
    await prefs.setString(_kLastSync, when.toUtc().toIso8601String());
    notifyListeners();
  }
}


