import 'package:flutter/material.dart';

import '../api/api_client.dart';
import '../data/app_state.dart';
import '../theme/clever_theme.dart';
import '../widgets/ui.dart';
import 'sessions_screen.dart';

class SettingsScreen extends StatefulWidget {
  const SettingsScreen({super.key, required this.state});

  final AppState state;

  @override
  State<SettingsScreen> createState() => _SettingsScreenState();
}

class _SettingsScreenState extends State<SettingsScreen> {
  late final TextEditingController _serverController;
  bool _busy = false;
  String? _message;
  bool _isError = false;

  @override
  void initState() {
    super.initState();
    _serverController = TextEditingController(text: widget.state.baseUrl);
  }

  @override
  void dispose() {
    _serverController.dispose();
    super.dispose();
  }

  void _setMessage(String message, {bool isError = false}) {
    setState(() {
      _message = message;
      _isError = isError;
    });
  }

  Future<void> _saveServer() async {
    FocusScope.of(context).unfocus();
    await widget.state.setServer(_serverController.text.trim());
    _setMessage('تم حفظ عنوان السيرفر.');
  }

  Future<void> _syncNow() async {
    FocusScope.of(context).unfocus();
    setState(() {
      _busy = true;
      _message = null;
    });

    try {
      final snapshot = await widget.state.repository.pullChanges(widget.state.lastSync);
      // بنحدّث بس الشاشات اللي حساب الموظف عنده صلاحيتها —
      // الكاشير مبيشوفش تقارير، فمش هنديه 403 على شاشة النهاردة.
      await widget.state.repository.refreshAll(
        includeDashboard: widget.state.canSeeReports,
        includeLowStock: widget.state.canSeeItems,
        includeDebts: widget.state.canSeeDebts,
      );

      // بنخزّن وقت السيرفر مش وقت الموبايل — عشان فرق الساعة ميبوّظش المزامنة.
      final serverTime = DateTime.tryParse(snapshot.serverTimeUtc) ?? DateTime.now().toUtc();
      await widget.state.markSynced(serverTime);

      if (!mounted) return;
      _setMessage(
        'تمت المزامنة: ${snapshot.items.length} صنف و ${snapshot.customers.length} عميل اتحدّثوا.',
      );
    } on ApiException catch (e) {
      if (!mounted) return;
      _setMessage(e.message, isError: true);
    } catch (e) {
      if (!mounted) return;
      _setMessage('$e', isError: true);
    } finally {
      if (mounted) {
        setState(() => _busy = false);
      }
    }
  }

  Future<void> _logout() async {
    final confirmed = await showDialog<bool>(
      context: context,
      builder: (context) => AlertDialog(
        title: const Text('تسجيل الخروج'),
        content: const Text('البيانات المحفوظة على الموبايل هتفضل موجودة. تحب تخرج؟'),
        actions: [
          TextButton(onPressed: () => Navigator.of(context).pop(false), child: const Text('إلغاء')),
          FilledButton(onPressed: () => Navigator.of(context).pop(true), child: const Text('خروج')),
        ],
      ),
    );

    if (confirmed != true) return;

    await widget.state.logout();
    if (!mounted) return;
    Navigator.of(context).popUntil((route) => route.isFirst);
  }

  @override
  Widget build(BuildContext context) {
    final state = widget.state;
    final lastSync = state.lastSync;

    return Scaffold(
      appBar: AppBar(title: const Text('الإعدادات')),
      body: ListView(
        padding: const EdgeInsets.all(14),
        children: [
          CleverCard(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                const Text(
                  'جهاز المحل',
                  style: TextStyle(fontSize: 15, fontWeight: FontWeight.w800, color: CleverColors.ink),
                ),
                const SizedBox(height: 6),
                const Text(
                  'العنوان لازم يكون IP التيلسكيل بتاع جهاز المحل، والمنفذ 5080.',
                  style: TextStyle(fontSize: 12, color: CleverColors.textMuted, height: 1.6),
                ),
                const SizedBox(height: 12),
                TextField(
                  controller: _serverController,
                  textDirection: TextDirection.ltr,
                  keyboardType: TextInputType.url,
                  decoration: const InputDecoration(
                    labelText: 'عنوان السيرفر',
                    hintText: 'http://100.101.102.103:5080',
                  ),
                ),
                const SizedBox(height: 10),
                Row(
                  children: [
                    Expanded(
                      child: OutlinedButton(
                        onPressed: _busy ? null : _saveServer,
                        child: const Text('حفظ'),
                      ),
                    ),
                    const SizedBox(width: 10),
                    Expanded(
                      child: FilledButton(
                        onPressed: _busy ? null : _syncNow,
                        child: _busy
                            ? const SizedBox(
                                height: 18,
                                width: 18,
                                child: CircularProgressIndicator(color: Colors.white, strokeWidth: 2),
                              )
                            : const Text('مزامنة الآن'),
                      ),
                    ),
                  ],
                ),
                if (_message != null) ...[
                  const SizedBox(height: 10),
                  Text(
                    _message!,
                    style: TextStyle(
                      fontSize: 12,
                      height: 1.6,
                      color: _isError ? CleverColors.danger : CleverColors.brandGreen,
                    ),
                  ),
                ],
              ],
            ),
          ),
          const SizedBox(height: 14),
          CleverCard(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                const Text(
                  'الحساب',
                  style: TextStyle(fontSize: 15, fontWeight: FontWeight.w800, color: CleverColors.ink),
                ),
                const SizedBox(height: 10),
                Text(
                  state.roleLabel.isEmpty ? (state.displayName.isEmpty ? '—' : state.displayName) : '${state.displayName} — ${state.roleLabel}',
                  style: const TextStyle(fontSize: 14, fontWeight: FontWeight.w600),
                ),
                const SizedBox(height: 6),
                Text(
                  lastSync == null
                      ? 'لسه معملتش مزامنة كاملة'
                      : 'آخر مزامنة: ${formatDate(lastSync)} ${formatTime(lastSync)}',
                  style: const TextStyle(fontSize: 12, color: CleverColors.textMuted),
                ),
                const SizedBox(height: 14),
                OutlinedButton.icon(
                  onPressed: _busy ? null : _logout,
                  icon: const Icon(Icons.logout, size: 18),
                  label: const Text('تسجيل الخروج'),
                  style: OutlinedButton.styleFrom(
                    foregroundColor: CleverColors.danger,
                    side: const BorderSide(color: CleverColors.danger),
                    minimumSize: const Size.fromHeight(46),
                  ),
                ),
              ],
            ),
          ),
          const SizedBox(height: 14),
          CleverCard(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                const Text(
                  'الأجهزة الداخلة',
                  style: TextStyle(fontSize: 15, fontWeight: FontWeight.w800, color: CleverColors.ink),
                ),
                const SizedBox(height: 6),
                const Text(
                  'شوف الأجهزة اللي داخلة على النظام واقفل أي جهاز مش عايزه — الإقفال بيسري فورًا.',
                  style: TextStyle(fontSize: 12, color: CleverColors.textMuted, height: 1.6),
                ),
                const SizedBox(height: 12),
                OutlinedButton.icon(
                  onPressed: () => Navigator.of(context).push(
                    MaterialPageRoute(builder: (_) => SessionsScreen(state: state)),
                  ),
                  icon: const Icon(Icons.devices_other, size: 18),
                  label: const Text('عرض الأجهزة'),
                  style: OutlinedButton.styleFrom(minimumSize: const Size.fromHeight(46)),
                ),
              ],
            ),
          ),
          const SizedBox(height: 14),
          const Center(
            child: Text(
              'كليفر — تطبيق صاحب المحل · الإصدار 0.1.0',
              style: TextStyle(fontSize: 11, color: CleverColors.textMuted),
            ),
          ),
          const SizedBox(height: 20),
        ],
      ),
    );
  }
}
