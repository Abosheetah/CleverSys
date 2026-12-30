import 'package:flutter/material.dart';

import '../api/api_client.dart';
import '../data/app_state.dart';
import '../data/models.dart';
import '../theme/clever_theme.dart';
import '../widgets/ui.dart';

/// إشعارات التطبيق: قايمة التنبيهات (أقساط مستحقة، سندات عدّت الحد)
/// وإعدادات كل نوع إشعار على حدة — كل نوع يتوقف لوحده.
class NotificationsScreen extends StatefulWidget {
  const NotificationsScreen({super.key, required this.state});

  final AppState state;

  @override
  State<NotificationsScreen> createState() => _NotificationsScreenState();
}

class _NotificationsScreenState extends State<NotificationsScreen> {
  NotificationsFeed? _feed;
  NotificationSettingsView? _settings;
  bool _loading = true;
  bool _busy = false;
  String? _error;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) => _load());
  }

  Future<void> _load() async {
    setState(() => _loading = true);
    try {
      final feed = await widget.state.repository.notifications();
      final settings = await widget.state.repository.notificationSettings();
      if (!mounted) return;
      setState(() {
        _feed = feed;
        _settings = settings;
        _loading = false;
        _error = null;
      });
    } catch (e) {
      if (!mounted) return;
      setState(() {
        _loading = false;
        _error = e is ApiException ? e.message : 'تعذر تحميل الإشعارات.';
      });
    }
  }

  Future<void> _markRead(AppNotification notification) async {
    if (notification.isRead) return;

    setState(() => _busy = true);
    try {
      await widget.state.repository.markNotificationRead(notification.id);
      await _load();
    } catch (e) {
      if (!mounted) return;
      setState(() => _error = e is ApiException ? e.message : 'تعذر تعليم الإشعار كمقروء.');
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  Future<void> _delete(AppNotification notification) async {
    setState(() => _busy = true);
    try {
      await widget.state.repository.deleteNotification(notification.id);
      await _load();
    } catch (e) {
      if (!mounted) return;
      setState(() => _error = e is ApiException ? e.message : 'تعذر حذف الإشعار.');
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  Future<void> _toggleKind({bool? installment, bool? voucher}) async {
    setState(() => _busy = true);
    try {
      await widget.state.repository.updateNotificationSettings(
        installmentDueEnabled: installment,
        voucherOverReferenceEnabled: voucher,
      );
      await _load();
    } catch (e) {
      if (!mounted) return;
      setState(() => _error = e is ApiException ? e.message : 'تعذر حفظ الإعدادات.');
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    if (_loading && _feed == null) {
      return const LoadingBox();
    }

    final feed = _feed;
    final settings = _settings;

    return RefreshIndicator(
      onRefresh: _load,
      child: ListView(
        padding: const EdgeInsets.all(12),
        children: [
          if (_error != null)
            Container(
              margin: const EdgeInsets.only(bottom: 10),
              padding: const EdgeInsets.all(10),
              decoration: BoxDecoration(
                color: CleverColors.dangerSoft,
                borderRadius: BorderRadius.circular(10),
              ),
              child: Text(_error!, style: const TextStyle(fontSize: 12, color: CleverColors.danger)),
            ),
          if (settings != null)
            Container(
              padding: const EdgeInsets.all(12),
              decoration: BoxDecoration(
                color: Colors.white,
                borderRadius: BorderRadius.circular(12),
                border: Border.all(color: const Color(0xFFE5E7EB)),
              ),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  const Text('إعدادات الإشعارات',
                      style: TextStyle(fontSize: 14, fontWeight: FontWeight.bold)),
                  SwitchListTile(
                    contentPadding: EdgeInsets.zero,
                    title: const Text('تنبيهات الأقساط', style: TextStyle(fontSize: 13)),
                    subtitle: Text('قبل الاستحقاق بـ ${settings.installmentLeadDays} يوم',
                        style: const TextStyle(fontSize: 11)),
                    value: settings.installmentDueEnabled,
                    onChanged: _busy ? null : (value) => _toggleKind(installment: value),
                  ),
                  SwitchListTile(
                    contentPadding: EdgeInsets.zero,
                    title: const Text('تنبيهات السندات فوق الحد المرجعي', style: TextStyle(fontSize: 13)),
                    subtitle: const Text('إشعار للمالك والمدير — مش منع للسند',
                        style: TextStyle(fontSize: 11)),
                    value: settings.voucherOverReferenceEnabled,
                    onChanged: _busy ? null : (value) => _toggleKind(voucher: value),
                  ),
                ],
              ),
            ),
          const SizedBox(height: 16),
          Row(
            children: [
              const Expanded(
                child: Text('الإشعارات', style: TextStyle(fontSize: 14, fontWeight: FontWeight.bold)),
              ),
              if ((feed?.unreadCount ?? 0) > 0)
                Text('${feed!.unreadCount} غير مقروء',
                    style: const TextStyle(fontSize: 11, color: CleverColors.brandOrangeHover)),
            ],
          ),
          const SizedBox(height: 6),
          if (feed == null || feed.items.isEmpty)
            const Padding(
              padding: EdgeInsets.symmetric(vertical: 24),
              child: Center(
                child: Text('مفيش إشعارات.', style: TextStyle(color: CleverColors.textMuted)),
              ),
            )
          else
            ...feed.items.map((notification) => Container(
                  margin: const EdgeInsets.only(bottom: 8),
                  padding: const EdgeInsets.all(10),
                  decoration: BoxDecoration(
                    color: notification.isRead ? Colors.white : CleverColors.brandOrangeSoft,
                    borderRadius: BorderRadius.circular(10),
                    border: Border.all(color: const Color(0xFFE5E7EB)),
                  ),
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Row(
                        children: [
                          Expanded(
                            child: Text(
                              notification.kindLabel,
                              style: const TextStyle(fontSize: 12, fontWeight: FontWeight.bold),
                            ),
                          ),
                          IconButton(
                            visualDensity: VisualDensity.compact,
                            icon: const Icon(Icons.close, size: 16),
                            onPressed: _busy ? null : () => _delete(notification),
                          ),
                        ],
                      ),
                      Text(notification.message,
                          style: const TextStyle(fontSize: 12, height: 1.5)),
                      if (!notification.isRead)
                        Align(
                          alignment: AlignmentDirectional.centerEnd,
                          child: TextButton(
                            onPressed: _busy ? null : () => _markRead(notification),
                            child: const Text('تم الاطلاع'),
                          ),
                        ),
                    ],
                  ),
                )),
        ],
      ),
    );
  }
}
