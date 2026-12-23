import 'package:flutter/material.dart';

import '../data/app_state.dart';
import '../theme/clever_theme.dart';
import '../widgets/ui.dart';
import 'home_screen.dart';

/// بوابة الوردية: بعد تسجيل الدخول بنسأل السيرفر عن الوردية الحالية.
///
/// القاعدة: غير الأدمن مايفتحش التطبيق غير لو عنده وردية مفتوحة في النظام.
/// الأدمن مستثنى. الحماية الحقيقية على السيرفر كمان (نقاط الكتابة بترفض غير المصرح لهم)،
/// والباب ده بيمنع المستخدم من إنه يتوه في شاشات مش من حقه.
class ShiftGate extends StatefulWidget {
  const ShiftGate({super.key, required this.state});

  final AppState state;

  @override
  State<ShiftGate> createState() => _ShiftGateState();
}

class _ShiftGateState extends State<ShiftGate> {
  bool _loading = true;
  String? _error;
  bool _allowed = false;
  bool _isAdmin = false;
  String _ownerHint = '';

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) => _check());
  }

  Future<void> _check() async {
    setState(() {
      _loading = true;
      _error = null;
    });

    try {
      final data = await widget.state.repository.currentShift();
      if (!mounted) return;
      final isAdmin = data['isAdmin'] == true;
      final canUse = data['canUseApp'] == true;
      final openShifts = data['openShifts'];
      var hint = '';
      if (!canUse && openShifts is List && openShifts.isNotEmpty) {
        final first = openShifts.first;
        if (first is Map && first['cashierName'] != null) {
          hint = 'الوردية المفتوحة حاليًا باسم ${first['cashierName']}.';
        }
      }
      setState(() {
        _isAdmin = isAdmin;
        _allowed = canUse;
        _ownerHint = hint;
        _loading = false;
      });
    } catch (e) {
      if (!mounted) return;
      setState(() {
        _error = '$e';
        _loading = false;
      });
    }
  }

  @override
  Widget build(BuildContext context) {
    if (_loading) {
      return const Scaffold(body: LoadingBox());
    }

    if (_error != null) {
      return Scaffold(
        body: StateMessage(
          message: _error!,
          icon: Icons.wifi_off,
          onRetry: _check,
        ),
      );
    }

    if (_allowed) {
      return HomeScreen(state: widget.state, isAdmin: _isAdmin);
    }

    return Scaffold(
      body: SafeArea(
        child: Center(
          child: Padding(
            padding: const EdgeInsets.all(22),
            child: Column(
              mainAxisSize: MainAxisSize.min,
              children: [
                const Icon(Icons.lock_clock, size: 56, color: CleverColors.brandOrangeHover),
                const SizedBox(height: 14),
                const Text(
                  'مفيش وردية مفتوحة باسمك',
                  style: TextStyle(fontSize: 18, fontWeight: FontWeight.w800, color: CleverColors.ink),
                  textAlign: TextAlign.center,
                ),
                const SizedBox(height: 8),
                Text(
                  _ownerHint.isEmpty
                      ? 'افتح وردية من البرنامج على جهاز المحل، وبعدين جرّب تاني.'
                      : '$_ownerHint افتح ورديتك من البرنامج على جهاز المحل، وبعدين جرّب تاني.',
                  style: const TextStyle(fontSize: 13, color: CleverColors.textMuted),
                  textAlign: TextAlign.center,
                ),
                const SizedBox(height: 18),
                FilledButton.icon(
                  onPressed: _check,
                  icon: const Icon(Icons.refresh),
                  label: const Text('جرّب تاني'),
                ),
                const SizedBox(height: 8),
                TextButton(
                  onPressed: () async {
                    await widget.state.logout();
                  },
                  child: const Text('تسجيل الخروج'),
                ),
                if (_isAdmin)
                  const Padding(
                    padding: EdgeInsets.only(top: 8),
                    child: Text(
                      'حسابك أدمن — المفروض ما تشوفش الشاشة دي. جرّب تحديث.',
                      style: TextStyle(fontSize: 11, color: CleverColors.textMuted),
                    ),
                  ),
              ],
            ),
          ),
        ),
      ),
    );
  }
}
