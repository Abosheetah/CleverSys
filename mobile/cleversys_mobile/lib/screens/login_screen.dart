import 'package:flutter/material.dart';

import '../api/api_client.dart';
import '../data/app_state.dart';
import '../data/models.dart';
import '../theme/clever_theme.dart';
import '../widgets/ui.dart';

/// شاشة الدخول: الموظف بيختار اسمه من قائمة موظفي المحل،
/// الكاشير بيدخل رقمه السري (PIN) على لوحة أرقام، وصاحب المحل/المدير بكلمة مروره.
/// وفيه طريق قديم باسم المستخدم وكلمة المرور لو القائمة مش متاحة.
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
  final _secretController = TextEditingController();

  List<LoginUser>? _users;
  LoginUser? _selected;
  String _pin = '';
  bool _showOwnerForm = false;
  bool _busy = false;
  String? _error;

  @override
  void initState() {
    super.initState();
    _serverController.text = widget.state.baseUrl;
    _userController.text = 'admin';
    if (widget.state.baseUrl.isNotEmpty) {
      WidgetsBinding.instance.addPostFrameCallback((_) => _loadUsers());
    }
  }

  @override
  void dispose() {
    _serverController.dispose();
    _userController.dispose();
    _passwordController.dispose();
    _secretController.dispose();
    super.dispose();
  }

  bool get _hasServer => _serverController.text.trim().isNotEmpty;

  Future<void> _loadUsers() async {
    FocusScope.of(context).unfocus();
    if (!_hasServer) {
      setState(() => _error = 'اكتب عنوان جهاز المحل الأول (مثال: http://100.101.102.103:5080)');
      return;
    }

    setState(() {
      _busy = true;
      _error = null;
    });

    try {
      await widget.state.setServer(_serverController.text.trim());
      final users = await widget.state.api.loginUsers();
      if (!mounted) return;
      setState(() {
        _users = users;
        _selected = null;
        _pin = '';
      });
    } on ApiException catch (e) {
      if (mounted) setState(() => _error = e.message);
    } catch (e) {
      if (mounted) setState(() => _error = '$e');
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  Future<void> _loginWithSelected(String secret) async {
    final selected = _selected;
    if (selected == null) return;

    if (secret.isEmpty) {
      setState(() => _error = selected.isCashier ? 'اكتب رقمك السري.' : 'اكتب كلمة المرور.');
      return;
    }

    setState(() {
      _busy = true;
      _error = null;
    });

    try {
      final result = await widget.state.api.loginSelected(selected.id, secret);
      await widget.state.saveSession(result);
    } on ApiException catch (e) {
      if (mounted) setState(() => _error = e.message);
    } catch (e) {
      if (mounted) setState(() => _error = '$e');
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  Future<void> _loginWithPassword() async {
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
      if (mounted) setState(() => _error = e.message);
    } catch (e) {
      if (mounted) setState(() => _error = '$e');
    } finally {
      if (mounted) setState(() => _busy = false);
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
      if (mounted) setState(() => _busy = false);
    }
  }

  void _addDigit(String digit) {
    if (_pin.length >= 6) return;
    setState(() {
      _pin += digit;
      _error = null;
    });
  }

  void _removeDigit() {
    if (_pin.isEmpty) return;
    setState(() => _pin = _pin.substring(0, _pin.length - 1));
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
                  'تطبيق كليفر للمحل',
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
                      const SizedBox(height: 8),
                      Row(
                        children: [
                          Expanded(
                            child: TextButton(
                              onPressed: _busy ? null : _testConnection,
                              child: const Text('اختبار الاتصال'),
                            ),
                          ),
                          Expanded(
                            child: TextButton(
                              onPressed: _busy ? null : _loadUsers,
                              child: const Text('عرض الموظفين'),
                            ),
                          ),
                        ],
                      ),
                      if (_error != null) ...[
                        const SizedBox(height: 8),
                        Text(
                          _error!,
                          style: const TextStyle(color: CleverColors.danger, fontSize: 13, height: 1.5),
                        ),
                      ],
                    ],
                  ),
                ),
                const SizedBox(height: 16),
                if (_users == null)
                  const SizedBox.shrink()
                else if (_users!.isEmpty)
                  CleverCard(
                    child: const Text(
                      'مفيش موظفين نشطين في البرنامج. سجّل دخول باسم المستخدم.',
                      style: TextStyle(fontSize: 13, color: CleverColors.textMuted, height: 1.6),
                    ),
                  )
                else if (_selected == null)
                  CleverCard(
                    padding: const EdgeInsets.all(16),
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.stretch,
                      children: [
                        const Text(
                          'اختار اسمك',
                          style: TextStyle(fontSize: 15, fontWeight: FontWeight.w800, color: CleverColors.ink),
                        ),
                        const SizedBox(height: 12),
                        ..._users!.map(
                          (user) => Padding(
                            padding: const EdgeInsets.only(bottom: 8),
                            child: InkWell(
                              borderRadius: BorderRadius.circular(10),
                              onTap: () => setState(() {
                                _selected = user;
                                _pin = '';
                                _secretController.clear();
                                _error = null;
                              }),
                              child: Container(
                                padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 12),
                                decoration: BoxDecoration(
                                  color: CleverColors.sand2,
                                  borderRadius: BorderRadius.circular(10),
                                  border: Border.all(color: CleverColors.line),
                                ),
                                child: Row(
                                  children: [
                                    Icon(
                                      user.isCashier ? Icons.point_of_sale : Icons.admin_panel_settings,
                                      size: 20,
                                      color: CleverColors.brandGreen,
                                    ),
                                    const SizedBox(width: 10),
                                    Expanded(
                                      child: Text(
                                        user.displayName,
                                        style: const TextStyle(
                                          fontSize: 15,
                                          fontWeight: FontWeight.w700,
                                          color: CleverColors.ink,
                                        ),
                                      ),
                                    ),
                                    Text(
                                      user.roleLabel,
                                      style: const TextStyle(fontSize: 12, color: CleverColors.textMuted),
                                    ),
                                  ],
                                ),
                              ),
                            ),
                          ),
                        ),
                      ],
                    ),
                  )
                else if (_selected!.isCashier)
                  _buildPinPad()
                else
                  _buildPasswordForSelected(),
                const SizedBox(height: 12),
                TextButton(
                  onPressed: _busy
                      ? null
                      : () => setState(() {
                            _showOwnerForm = !_showOwnerForm;
                            _error = null;
                          }),
                  child: Text(_showOwnerForm ? 'إخفاء الدخول باسم المستخدم' : 'الدخول باسم المستخدم وكلمة المرور'),
                ),
                if (_showOwnerForm)
                  CleverCard(
                    padding: const EdgeInsets.all(16),
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.stretch,
                      children: [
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
                          onSubmitted: (_) => _busy ? null : _loginWithPassword(),
                          decoration: const InputDecoration(labelText: 'كلمة المرور'),
                        ),
                        const SizedBox(height: 16),
                        FilledButton(
                          onPressed: _busy ? null : _loginWithPassword,
                          child: _busy
                              ? const SizedBox(
                                  height: 20,
                                  width: 20,
                                  child: CircularProgressIndicator(color: Colors.white, strokeWidth: 2),
                                )
                              : const Text('دخول'),
                        ),
                      ],
                    ),
                  ),
              ],
            ),
          ),
        ),
      ),
    );
  }

  Widget _buildPinPad() {
    final selected = _selected!;
    return CleverCard(
      padding: const EdgeInsets.all(16),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Row(
            children: [
              IconButton(
                tooltip: 'رجوع',
                onPressed: _busy ? null : () => setState(() => _selected = null),
                icon: const Icon(Icons.arrow_forward, size: 20),
              ),
              Expanded(
                child: Text(
                  selected.displayName,
                  style: const TextStyle(fontSize: 16, fontWeight: FontWeight.w800, color: CleverColors.ink),
                ),
              ),
              Text(selected.roleLabel, style: const TextStyle(fontSize: 12, color: CleverColors.textMuted)),
            ],
          ),
          const SizedBox(height: 8),
          const Text(
            'اكتب رقمك السري',
            textAlign: TextAlign.center,
            style: TextStyle(fontSize: 13, color: CleverColors.textMuted),
          ),
          const SizedBox(height: 10),
          Row(
            mainAxisAlignment: MainAxisAlignment.center,
            children: List.generate(
              6,
              (index) => Container(
                margin: const EdgeInsets.symmetric(horizontal: 4),
                width: 14,
                height: 14,
                decoration: BoxDecoration(
                  shape: BoxShape.circle,
                  color: index < _pin.length ? CleverColors.brandGreen : CleverColors.line,
                ),
              ),
            ),
          ),
          const SizedBox(height: 14),
          ..._buildKeyRows(),
          const SizedBox(height: 6),
          FilledButton(
            onPressed: (_busy || _pin.length < 4) ? null : () => _loginWithSelected(_pin),
            child: _busy
                ? const SizedBox(
                    height: 20,
                    width: 20,
                    child: CircularProgressIndicator(color: Colors.white, strokeWidth: 2),
                  )
                : const Text('دخول'),
          ),
        ],
      ),
    );
  }

  List<Widget> _buildKeyRows() {
    Widget key(String label, {VoidCallback? onTap, IconData? icon}) => Expanded(
          child: Padding(
            padding: const EdgeInsets.all(4),
            child: SizedBox(
              height: 52,
              child: OutlinedButton(
                onPressed: _busy ? null : onTap,
                style: OutlinedButton.styleFrom(
                  backgroundColor: CleverColors.sand2,
                  side: const BorderSide(color: CleverColors.line),
                  shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(10)),
                ),
                child: icon != null
                    ? Icon(icon, size: 20, color: CleverColors.ink)
                    : Text(
                        label,
                        style: const TextStyle(fontSize: 20, fontWeight: FontWeight.w700, color: CleverColors.ink),
                      ),
              ),
            ),
          ),
        );

    return [
      Row(children: [key('1', onTap: () => _addDigit('1')), key('2', onTap: () => _addDigit('2')), key('3', onTap: () => _addDigit('3'))]),
      Row(children: [key('4', onTap: () => _addDigit('4')), key('5', onTap: () => _addDigit('5')), key('6', onTap: () => _addDigit('6'))]),
      Row(children: [key('7', onTap: () => _addDigit('7')), key('8', onTap: () => _addDigit('8')), key('9', onTap: () => _addDigit('9'))]),
      Row(children: [
        key('', icon: Icons.backspace_outlined, onTap: _removeDigit),
        key('0', onTap: () => _addDigit('0')),
        key('', icon: Icons.close, onTap: () => setState(() => _pin = '')),
      ]),
    ];
  }

  Widget _buildPasswordForSelected() {
    final selected = _selected!;
    return CleverCard(
      padding: const EdgeInsets.all(16),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Row(
            children: [
              IconButton(
                tooltip: 'رجوع',
                onPressed: _busy ? null : () => setState(() => _selected = null),
                icon: const Icon(Icons.arrow_forward, size: 20),
              ),
              Expanded(
                child: Text(
                  selected.displayName,
                  style: const TextStyle(fontSize: 16, fontWeight: FontWeight.w800, color: CleverColors.ink),
                ),
              ),
              Text(selected.roleLabel, style: const TextStyle(fontSize: 12, color: CleverColors.textMuted)),
            ],
          ),
          const SizedBox(height: 8),
          TextField(
            controller: _secretController,
            obscureText: true,
            textDirection: TextDirection.ltr,
            onSubmitted: (_) => _busy ? null : _loginWithSelected(_secretController.text),
            decoration: const InputDecoration(labelText: 'كلمة المرور'),
          ),
          const SizedBox(height: 14),
          FilledButton(
            onPressed: _busy ? null : () => _loginWithSelected(_secretController.text),
            child: _busy
                ? const SizedBox(
                    height: 20,
                    width: 20,
                    child: CircularProgressIndicator(color: Colors.white, strokeWidth: 2),
                  )
                : const Text('دخول'),
          ),
        ],
      ),
    );
  }
}
