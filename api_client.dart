import 'dart:async';
import 'dart:convert';
import 'dart:io';

import 'package:http/http.dart' as http;

class ApiException implements Exception {
  ApiException(this.message, {this.statusCode});

  final String message;
  final int? statusCode;

  bool get isUnauthorized => statusCode == 401;

  @override
  String toString() => message;
}

class LoginResult {
  LoginResult({
    required this.token,
    required this.expiresAtUtc,
    required this.username,
    required this.displayName,
    required this.role,
  });

  final String token;
  final DateTime expiresAtUtc;
  final String username;
  final String displayName;
  final String role;
}

/// عميل خدمة CleverSys.Api — بيتكلم HTTP مع جهاز المحل على Tailscale.
class ApiClient {
  ApiClient({required String baseUrl, String? token, http.Client? client})
      : _baseUrl = _normalize(baseUrl),
        _token = token,
        _client = client ?? http.Client();

  static const Duration _timeout = Duration(seconds: 15);

  String _baseUrl;
  String? _token;
  final http.Client _client;

  String get baseUrl => _baseUrl;
  String? get token => _token;

  set token(String? value) => _token = value;

  set baseUrl(String value) => _baseUrl = _normalize(value);

  static String _normalize(String value) {
    var v = value.trim();
    if (v.isEmpty) return v;
    if (!v.startsWith('http://') && !v.startsWith('https://')) {
      v = 'http://$v';
    }
    while (v.endsWith('/')) {
      v = v.substring(0, v.length - 1);
    }
    return v;
  }

  Map<String, String> get _headers => {
        'Content-Type': 'application/json; charset=utf-8',
        'Accept': 'application/json',
        if (_token != null && _token!.isNotEmpty) 'Authorization': 'Bearer $_token',
      };

  /// فحص الاتصال — بيستخدم قبل الدخول عشان رسالة الخطأ تكون واضحة.
  Future<bool> health() async {
    final json = await _send('GET', '/api/health', requireAuth: false, allowStatus: const {200, 503});
    return json is Map && json['status'] == 'ok';
  }

  Future<LoginResult> login(String username, String password) async {
    final json = await _send(
      'POST',
      '/api/auth/login',
      body: {'username': username, 'password': password},
      requireAuth: false,
    );

    final map = json as Map<String, dynamic>;
    final user = (map['user'] as Map?)?.cast<String, dynamic>() ?? const {};
    _token = map['token'] as String?;

    return LoginResult(
      token: _token ?? '',
      expiresAtUtc: DateTime.tryParse('${map['expiresAtUtc']}')?.toUtc() ?? DateTime.now().toUtc(),
      username: '${user['username'] ?? username}',
      displayName: '${user['displayName'] ?? username}',
      role: '${user['role'] ?? ''}',
    );
  }

  Future<Map<String, dynamic>> getJson(String path, {Map<String, String>? query}) async {
    final json = await getRaw(path, query: query);
    return json as Map<String, dynamic>;
  }

  /// بيرجع JSON زي ما هو — للردود اللي بتبقى قائمة مش كائن.
  Future<dynamic> getRaw(String path, {Map<String, String>? query}) =>
      _send('GET', path, query: query);

  /// POST بيرجّع كائن JSON — مستخدم في سند القبض وباقي عمليات الكتابة.
  Future<Map<String, dynamic>> postJson(String path, Map<String, dynamic> body) async {
    final json = await _send('POST', path, body: body);
    return json is Map<String, dynamic> ? json : <String, dynamic>{};
  }

  Future<List<dynamic>> getList(String path, {Map<String, String>? query}) async {
    final json = await _send('GET', path, query: query);
    return json as List<dynamic>;
  }

  Future<dynamic> _send(
    String method,
    String path, {
    Map<String, dynamic>? body,
    Map<String, String>? query,
    bool requireAuth = true,
    Set<int> allowStatus = const {200},
  }) async {
    if (_baseUrl.isEmpty) {
      throw ApiException('عنوان السيرفر مش متظبط. افتح الإعدادات واكتب عنوان جهاز المحل.');
    }

    var uri = Uri.parse('$_baseUrl$path');
    if (query != null && query.isNotEmpty) {
      uri = uri.replace(queryParameters: {...uri.queryParameters, ...query});
    }

    http.Response response;
    try {
      final request = http.Request(method, uri)..headers.addAll(_headers);
      if (body != null) {
        request.body = jsonEncode(body);
      }

      final streamed = await _client.send(request).timeout(_timeout);
      response = await http.Response.fromStream(streamed);
    } on TimeoutException {
      throw ApiException('السيرفر مش بيرد. اتأكد إن جهاز المحل مفتوح والتطبيق شغال على Tailscale.');
    } on SocketException {
      throw ApiException('مش قادر أوصل للسيرفر. اتأكد إن Tailscale شغال على الموبايل وجهاز المحل.');
    } on http.ClientException catch (e) {
      throw ApiException('خطأ اتصال: ${e.message}');
    }

    final text = utf8.decode(response.bodyBytes);

    if (!allowStatus.contains(response.statusCode)) {
      String message = 'خطأ من السيرفر (${response.statusCode}).';
      try {
        final decoded = jsonDecode(text);
        if (decoded is Map && decoded['error'] != null) {
          message = '${decoded['error']}';
        }
      } catch (_) {
        // الرد مش JSON — نسيب الرسالة العامة
      }

      if (response.statusCode == 401) {
        message = 'الجلسة انتهت — سجّل الدخول من جديد.';
      }

      throw ApiException(message, statusCode: response.statusCode);
    }

    if (text.trim().isEmpty) {
      return <String, dynamic>{};
    }

    return jsonDecode(text);
  }
}
