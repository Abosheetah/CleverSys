import 'package:flutter/foundation.dart';
import 'package:shared_preferences/shared_preferences.dart';

import '../api/api_client.dart';
import 'local_store.dart';
import 'repository.dart';

/// حالة التطبيق المشتركة: الجلسة، السيرفر، آخر مزامنة.
class AppState extends ChangeNotifier {
  AppState({required this.api, required this.store, required this.prefs, required this.repository});

  final ApiClient api;
  final LocalStore store;
  final SharedPreferences prefs;
  final Repository repository;

  static const _kBaseUrl = 'baseUrl';
  static const _kToken = 'token';
  static const _kTokenExpiry = 'tokenExpiry';
  static const _kDisplayName = 'displayName';
  static const _kUsername = 'username';
  static const _kLastSync = 'lastSyncUtc';

  String get baseUrl => api.baseUrl;
  String get displayName => prefs.getString(_kDisplayName) ?? prefs.getString(_kUsername) ?? '';

  bool get isLoggedIn {
    final token = prefs.getString(_kToken);
    if (token == null || token.isEmpty) return false;
    final expiry = DateTime.tryParse(prefs.getString(_kTokenExpiry) ?? '');
    if (expiry != null && expiry.isBefore(DateTime.now().toUtc())) return false;
    return true;
  }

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
    notifyListeners();
  }

  Future<void> logout() async {
    api.token = null;
    await prefs.remove(_kToken);
    await prefs.remove(_kTokenExpiry);
    notifyListeners();
  }

  Future<void> markSynced(DateTime when) async {
    await prefs.setString(_kLastSync, when.toUtc().toIso8601String());
    notifyListeners();
  }
}
