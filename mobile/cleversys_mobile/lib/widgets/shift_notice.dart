import 'package:flutter/material.dart';

import '../theme/clever_theme.dart';

/// رسالة منع/تنبيه بخصوص الوردية.
///
/// التطبيق مبقاش فيه أي أمر فتح أو قفل وردية: الوردية بتتفتح وتتقفل من برنامج
/// كليفر على الكمبيوتر بس. الشاشة دي بتعرض الحالة وبس، مع «تحديث» لإعادة الفحص
/// وتسجيل الخروج — مفيش أي إجراء على الوردية من الموبايل.
class ShiftNotice extends StatelessWidget {
  const ShiftNotice({
    super.key,
    required this.title,
    required this.message,
    this.icon = Icons.lock_outline,
    this.onRefresh,
    this.onLogout,
  });

  final String title;
  final String message;
  final IconData icon;
  final Future<void> Function()? onRefresh;
  final Future<void> Function()? onLogout;

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      body: SafeArea(
        child: Center(
          child: SingleChildScrollView(
            padding: const EdgeInsets.all(24),
            child: Column(
              mainAxisSize: MainAxisSize.min,
              children: [
                Icon(icon, size: 48, color: CleverColors.textMuted),
                const SizedBox(height: 16),
                Text(
                  title,
                  textAlign: TextAlign.center,
                  style: const TextStyle(
                    fontSize: 16,
                    fontWeight: FontWeight.w800,
                    color: CleverColors.ink,
                  ),
                ),
                const SizedBox(height: 10),
                Text(
                  message,
                  textAlign: TextAlign.center,
                  style: const TextStyle(fontSize: 13, color: CleverColors.textMuted, height: 1.8),
                ),
                if (onRefresh != null) ...[
                  const SizedBox(height: 20),
                  FilledButton.icon(
                    onPressed: () => onRefresh!(),
                    icon: const Icon(Icons.refresh),
                    label: const Text('تحديث'),
                  ),
                ],
                if (onLogout != null) ...[
                  const SizedBox(height: 8),
                  OutlinedButton(
                    onPressed: () => onLogout!(),
                    child: const Text('تسجيل الخروج'),
                  ),
                ],
              ],
            ),
          ),
        ),
      ),
    );
  }
}
