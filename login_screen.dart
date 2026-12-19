import 'package:flutter/material.dart';

import '../api/api_client.dart';
import '../data/app_state.dart';
import '../theme/clever_theme.dart';
import '../widgets/ui.dart';

class LoginScreen extends StatefulWidget {
  const LoginScreen({super.key, required this.state});

  final AppState state;

  @override
  State<LoginScreen> createState() => _LoginScreenState();
}

class _LoginScreenState extends State<LoginScreen> {
  final _serverController = TextEditingController();
  final _userController = TextEditingController();
  final _passwordController = TextEditingController();

  bool _busy = false;
  String? _error;

  @override
  void initState() {
    super.initState();
    _serverController.text = widget.state.baseUrl;
    _userController.text = 'admin';
  }

  @override
  void dispose() {
    _serverController.dispose();
    _userController.dispose();
    _passwordController.dispose();
    super.dispose();
  }

  Future<void> _login() async {
    FocusScope.of(context).unfocus();

    final server = _serverController.text.trim();
    final username = _userController.text.trim();
    final password = _passwordController.text;

    if (server.isEmpty) {
      setState(() => _error = 'اكتب عنوان جهاز المحل (مثال: http://100.101.102.103:5080)');
      return;
    }

    if (username.isEmpty || password.isEmpty) {
      setState(() => _error = 'اكتب اسم المستخدم وكلمة المرور.');
      return;
    }

    setState(() {
      _busy = true;
      _error = null;
    });

    try {
      await widget.state.setServer(server);
      final result = await widget.state.api.login(username, password);
      await widget.state.saveSession(result);
    } on ApiException catch (e) {
      setState(() => _error = e.message);
    } catch (e) {
      setState(() => _error = '$e');
    } finally {
      if (mounted) {
        setState(() => _busy = false);
      }
    }
  }

  Future<void> _testConnection() async {
    FocusScope.of(context).unfocus();
    setState(() {
      _busy = true;
      _error = null;
    });

    try {
      await widget.state.setServer(_serverController.text.trim());
      final ok = await widget.state.api.health();
      setState(() => _error = ok ? null : 'السيرفر شغال بس قاعدة البيانات مش متاحة.');
      if (ok && mounted) {
        ScaffoldMessenger.of(context).showSnackBar(
          const SnackBar(content: Text('الاتصال بالسيرفر تمام ✅')),
        );
      }
    } on ApiException catch (e) {
      setState(() => _error = e.message);
    } catch (e) {
      setState(() => _error = '$e');
    } finally {
      if (mounted) {
        setState(() => _busy = false);
      }
    }
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      backgroundColor: CleverColors.sand,
      body: SafeArea(
        child: Center(
          child: SingleChildScrollView(
            padding: const EdgeInsets.all(20),
            child: Column(
              mainAxisSize: MainAxisSize.min,
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                Container(
                  height: 74,
                  width: 74,
                  alignment: Alignment.center,
                  decoration: BoxDecoration(
                    color: CleverColors.brandGreen,
                    borderRadius: BorderRadius.circular(20),
                  ),
                  child: const Text(
                    'كليفر',
                    style: TextStyle(color: Colors.white, fontSize: 20, fontWeight: FontWeight.w800),
                  ),
                ),
                const SizedBox(height: 14),
                const Text(
                  'تطبيق صاحب المحل',
                  textAlign: TextAlign.center,
                  style: TextStyle(fontSize: 20, fontWeight: FontWeight.w800, color: CleverColors.ink),
                ),
                const SizedBox(height: 6),
                const Text(
                  'بيانات المحل من جهازك — على Tailscale بس',
                  textAlign: TextAlign.center,
                  style: TextStyle(fontSize: 13, color: CleverColors.textMuted),
                ),
                const SizedBox(height: 24),
                CleverCard(
                  padding: const EdgeInsets.all(16),
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.stretch,
                    children: [
                      TextField(
                        controller: _serverController,
                        keyboardType: TextInputType.url,
                        textDirection: TextDirection.ltr,
                        decoration: const InputDecoration(
                          labelText: 'عنوان جهاز المحل',
                          hintText: 'http://100.101.102.103:5080',
                        ),
                      ),
                      const SizedBox(height: 12),
                      TextField(
                        controller: _userController,
                        textDirection: TextDirection.ltr,
                        decoration: const InputDecoration(labelText: 'اسم المستخدم'),
                      ),
                      const SizedBox(height: 12),
                      TextField(
                        controller: _passwordController,
                        obscureText: true,
                        textDirection: TextDirection.ltr,
                        onSubmitted: (_) => _busy ? null : _login(),
                        decoration: const InputDecoration(labelText: 'كلمة المرور'),
                      ),
                      if (_error != null) ...[
                        const SizedBox(height: 12),
                        Text(
                          _error!,
                          style: const TextStyle(color: CleverColors.danger, fontSize: 13, height: 1.5),
                        ),
                      ],
                      const SizedBox(height: 16),
                      FilledButton(
                        onPressed: _busy ? null : _login,
                        child: _busy
                            ? const SizedBox(
                                height: 20,
                                width: 20,
                                child: CircularProgressIndicator(color: Colors.white, strokeWidth: 2),
                              )
                            : const Text('دخول'),
                      ),
                      const SizedBox(height: 6),
                      TextButton(
                        onPressed: _busy ? null : _testConnection,
                        child: const Text('اختبار الاتصال بالسيرفر'),
                      ),
                    ],
                  ),
                ),
                const SizedBox(height: 16),
                const Text(
                  'الدخول بنفس مستخدم برنامج كليفر (أدمن أو مدير).',
                  textAlign: TextAlign.center,
                  style: TextStyle(fontSize: 12, color: CleverColors.textMuted),
                ),
              ],
            ),
          ),
        ),
      ),
    );
  }
}
