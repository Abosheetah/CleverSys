import 'dart:async';
import 'dart:convert';

import 'package:flutter/foundation.dart';
import 'package:http/http.dart' as http;
import 'package:http_parser/http_parser.dart';

import '../data/models.dart';

class ApiException implements Exception {
  ApiException(this.message, {this.statusCode, this.detail, this.isNetwork = false});

  final String message;
  final int? statusCode;

  /// كود إضافي من السيرفر بيفرّق الحالة عن رسالة الخطأ نفسها
  /// (مثلاً expired_lots: بضاعة من دفعة منتهية محتاجة تأكيد).
  final String? detail;

  /// الشبكة قطعت أو السيرفر مش بيرد — التذكرة تتخزن وتترحل بعدين.
  final bool isNetwork;

  bool get isUnauthorized => statusCode == 401;

  /// بضاعة من دفعة منتهية: التطبيق بيعرض تأكيد ويعيد الإرسال.
  bool get needsExpiredLotsConfirmation => statusCode == 409 && detail == 'expired_lots';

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
    this.permissions = 0,
    this.userId,
  });

  final String token;
  final DateTime expiresAtUtc;
  final String username;
  final String displayName;
  final String role;

  /// الصلاحيات الفعلية جاية من نفس سياسة البرنامج (bitmask) — منها بنعرف شاشات الموبايل.
  final int permissions;

  /// معرّف المستخدم من الخدمة — بنستخدمه نتأكد إن الوردية المفتوحة بتاعته.
  final String? userId;
}

/// عميل خدمة CleverSys.Api — بيتكلم HTTP مع جهاز المحل على Tailscale.
class ApiClient {
  /// معرّف الجهاز واسمه — بيتحفظوا على التليفون وبيتبعتوا مع الدخول
  /// عشان السيرفر يفتح جلسة للجهاز ويقدر يقفلها من بعيد.
  String deviceId = '';
  String deviceName = '';

  Map<String, dynamic> _deviceFields() => {
        if (deviceId.isNotEmpty) 'deviceId': deviceId,
        if (deviceName.isNotEmpty) 'deviceName': deviceName,
        // من غير dart:io عشان يشتغل على الويب كمان؛ defaultTargetPlatform من foundation.
        'platform': kIsWeb ? 'web' : defaultTargetPlatform.name,
      };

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
      body: {'username': username, 'password': password, ..._deviceFields()},
      requireAuth: false,
    );

    return _loginResult(json, username);
  }

  /// دخول الموظف المختار من القائمة: الكاشير برقمه السري، وصاحب المحل/المدير بكلمة مروره.
  Future<LoginResult> loginSelected(String userId, String secret) async {
    final json = await _send(
      'POST',
      '/api/auth/login',
      body: {'userId': userId, 'pin': secret, ..._deviceFields()},
      requireAuth: false,
    );

    return _loginResult(json, '');
  }

  /// طلب حذف بيرجع JSON — بيستخدم في إقفال جلسات الأجهزة.
  Future<dynamic> deleteJson(String path) => _send('DELETE', path);

  /// موظفو المحل لعرضهم في شاشة الدخول (أسماء وأدوار بس — بدون توكن).
  Future<List<LoginUser>> loginUsers() async {
    final json = await _send('GET', '/api/auth/users', requireAuth: false);
    final map = (json is Map) ? json.cast<String, dynamic>() : const <String, dynamic>{};
    final list = (map['users'] as List?) ?? const [];
    return list.map((e) => LoginUser.fromJson((e as Map).cast<String, dynamic>())).toList();
  }

  LoginResult _loginResult(dynamic json, String fallbackUsername) {
    final map = (json is Map) ? json.cast<String, dynamic>() : const <String, dynamic>{};
    final user = (map['user'] as Map?)?.cast<String, dynamic>() ?? const {};
    _token = map['token'] as String?;

    return LoginResult(
      token: _token ?? '',
      expiresAtUtc: DateTime.tryParse('${map['expiresAtUtc']}')?.toUtc() ?? DateTime.now().toUtc(),
      username: '${user['username'] ?? fallbackUsername}',
      displayName: '${user['displayName'] ?? fallbackUsername}',
      role: '${user['role'] ?? ''}',
      permissions: (user['effectivePermissions'] as num?)?.toInt() ?? 0,
      userId: user['id'] == null ? null : '${user['id']}',
    );
  }

  Future<Map<String, dynamic>> getJson(String path, {Map<String, String>? query}) async {
    final json = await getRaw(path, query: query);
    return json as Map<String, dynamic>;
  }

  /// إرسال أمر كتابة (فتح وردية / إقفالها) — بيرجع JSON زي ما هو.
  Future<dynamic> postJson(String path, Map<String, dynamic> body) =>
      _send('POST', path, body: body);

  /// بيرجع JSON زي ما هو — للردود اللي بتبقى قائمة مش كائن.
  Future<dynamic> getRaw(String path, {Map<String, String>? query}) =>
      _send('GET', path, query: query);

  Future<List<dynamic>> getList(String path, {Map<String, String>? query}) async {
    final json = await _send('GET', path, query: query);
    return json as List<dynamic>;
  }

  /// قائمة عملاء للاختيار في شاشة سند القبض.
  Future<List<PartyPickerItem>> customers({String? search, int limit = 50}) async {
    final query = <String, String>{'limit': '$limit'};
    if (search != null && search.trim().isNotEmpty) {
      query['search'] = search.trim();
    }

    final json = await getRaw('/api/customers', query: query);
    return (json as List)
        .map((e) => PartyPickerItem.fromJson(e as Map<String, dynamic>))
        .toList();
  }

  /// قائمة موردين للاختيار في شاشة سند الصرف.
  Future<List<PartyPickerItem>> suppliers({String? search, int limit = 50}) async {
    final query = <String, String>{'limit': '$limit'};
    if (search != null && search.trim().isNotEmpty) {
      query['search'] = search.trim();
    }

    final json = await getRaw('/api/suppliers', query: query);
    return (json as List)
        .map((e) => PartyPickerItem.fromJson(e as Map<String, dynamic>))
        .toList();
  }

  Future<VoucherResult> createReceiptVoucher({
    required String clientRequestId,
    required String customerId,
    required double amount,
    required String method,
    required String device,
    String? deviceModel,
    String? osVersion,
    String? notes,
  }) async {
    final json = await _send(
      'POST',
      '/api/vouchers/receipt',
      body: {
        'clientRequestId': clientRequestId,
        'customerId': customerId,
        'amount': amount,
        'paymentMethod': method,
        'notes': notes,
        'deviceModel': deviceModel,
        'osVersion': osVersion,
      },
      extraHeaders: {
        'Idempotency-Key': clientRequestId,
        'X-Client-Device': device,
      },
    );

    return VoucherResult.fromJson(json as Map<String, dynamic>);
  }

  Future<VoucherResult> createPaymentVoucher({
    required String clientRequestId,
    required String supplierId,
    required double amount,
    required String method,
    required String device,
    String? deviceModel,
    String? osVersion,
    String? notes,
  }) async {
    final json = await _send(
      'POST',
      '/api/vouchers/payment',
      body: {
        'clientRequestId': clientRequestId,
        'supplierId': supplierId,
        'amount': amount,
        'paymentMethod': method,
        'notes': notes,
        'deviceModel': deviceModel,
        'osVersion': osVersion,
      },
      extraHeaders: {
        'Idempotency-Key': clientRequestId,
        'X-Client-Device': device,
      },
    );

    return VoucherResult.fromJson(json as Map<String, dynamic>);
  }

  static String _connectionMessage(String detail) {
    final text = detail.toLowerCase();
    if (text.contains('tailscale') || text.contains('failed host lookup') || text.contains('socket')) {
      return 'مش قادر أوصل للسيرفر. اتأكد إن Tailscale شغال على الموبايل وجهاز المحل.';
    }
    return 'مش قادر أوصل للسيرفر. اتأكد إن جهاز المحل مفتوح والخدمة شغالة. ($detail)';
  }

  /// رفع صورة (إيصال) كـ multipart/form-data — بيرجع الرد زي أي POST عادي.
  Future<dynamic> postMultipartBytes(
    String path,
    List<int> bytes,
    String contentType, {
    String field = 'file',
    String fileName = 'receipt.jpg',
  }) async {
    if (_baseUrl.isEmpty) {
      throw ApiException('عنوان السيرفر مش متظبط. افتح الإعدادات واكتب عنوان جهاز المحل.');
    }

    final uri = Uri.parse('$_baseUrl$path');
    final request = http.MultipartRequest('POST', uri)
      ..headers.addAll(_headers)
      ..files.add(http.MultipartFile.fromBytes(
        field,
        bytes,
        filename: fileName,
        contentType: MediaType.parse(contentType),
      ));

    http.Response response;
    try {
      final streamed = await _client.send(request).timeout(_timeout);
      response = await http.Response.fromStream(streamed);
    } on TimeoutException {
      throw ApiException('السيرفر مش بيرد. اتأكد إن جهاز المحل مفتوح.', isNetwork: true);
    } catch (e) {
      throw ApiException(_connectionMessage('$e'), isNetwork: true);
    }

    final text = utf8.decode(response.bodyBytes);
    if (response.statusCode != 200) {
      String message = 'خطأ من السيرفر (${response.statusCode}).';
      try {
        final decoded = jsonDecode(text);
        if (decoded is Map && decoded['error'] != null) {
          message = '${decoded['error']}';
        }
      } catch (_) {
        // مش JSON
      }
      throw ApiException(message, statusCode: response.statusCode);
    }

    if (text.trim().isEmpty) {
      return <String, dynamic>{};
    }
    return jsonDecode(text);
  }

  Future<dynamic> _send(
    String method,
    String path, {
    Map<String, dynamic>? body,
    Map<String, String>? query,
    Map<String, String>? extraHeaders,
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
      final request = http.Request(method, uri)
        ..headers.addAll(_headers)
        ..headers.addAll(extraHeaders ?? const {});
      if (body != null) {
        request.body = jsonEncode(body);
      }

      final streamed = await _client.send(request).timeout(_timeout);
      response = await http.Response.fromStream(streamed);
    } on TimeoutException {
      throw ApiException(
        'السيرفر مش بيرد. اتأكد إن جهاز المحل مفتوح والتطبيق شغال على Tailscale.',
        isNetwork: true,
      );
    } on http.ClientException catch (e) {
      // نفس النوع بيطلع على الموبايل (بعد ما بيغلّف SocketException) وعلى الويب.
      throw ApiException(_connectionMessage(e.message), isNetwork: true);
    } catch (e) {
      debugPrint('api-connection-error: $e');
      throw ApiException(_connectionMessage('$e'), isNetwork: true);
    }

    final text = utf8.decode(response.bodyBytes);

    if (!allowStatus.contains(response.statusCode)) {
      String message = 'خطأ من السيرفر (${response.statusCode}).';
      String? detail;
      try {
        final decoded = jsonDecode(text);
        if (decoded is Map && decoded['error'] != null) {
          message = '${decoded['error']}';
        }
        if (decoded is Map && decoded['detail'] != null) {
          detail = '${decoded['detail']}';
        }
      } catch (_) {
        // الرد مش JSON — نسيب الرسالة العامة
      }

      if (response.statusCode == 401) {
        message = 'الجلسة انتهت — سجّل الدخول من جديد.';
      }

      throw ApiException(message, statusCode: response.statusCode, detail: detail);
    }

    if (text.trim().isEmpty) {
      return <String, dynamic>{};
    }

    return jsonDecode(text);
  }
}


