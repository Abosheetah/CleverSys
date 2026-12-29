import 'package:flutter/material.dart';

import '../data/app_state.dart';
import '../data/models.dart';
import '../data/repository.dart';
import '../theme/clever_theme.dart';
import '../widgets/ui.dart';

/// الأجهزة الداخلة على النظام: صاحب المحل بيشوف كل الأجهزة ويقفل أي جهاز،
/// وأي موظف بيشوف أجهزته ويقفل جهاز مش بتاعه.
class SessionsScreen extends StatefulWidget {
  const SessionsScreen({super.key, required this.state});

  final AppState state;

  @override
  State<SessionsScreen> createState() => _SessionsScreenState();
}

class _SessionsScreenState extends State<SessionsScreen> {
  LoadResult<List<DeviceSession>>? _result;
  bool _loading = true;
  String? _busyId;

  bool get _showAll => widget.state.isManagerOrAdmin;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) => _load());
  }

  Future<void> _load() async {
    setState(() => _loading = true);
    final result = await widget.state.repository.sessions(all: _showAll);
    if (!mounted) return;
    setState(() {
      _result = result;
      _loading = false;
    });
  }

  Future<void> _revoke(DeviceSession session) async {
    final confirmed = await showDialog<bool>(
      context: context,
      builder: (context) => AlertDialog(
        title: const Text('إقفال الجهاز؟'),
        content: Text(
          'الجهاز «${session.deviceName}» هيطلع من النظام فورًا، وصاحبه هيسجّل الدخول من جديد.',
        ),
        actions: [
          TextButton(onPressed: () => Navigator.of(context).pop(false), child: const Text('إلغاء')),
          FilledButton(onPressed: () => Navigator.of(context).pop(true), child: const Text('اقفل')),
        ],
      ),
    );

    if (confirmed != true) return;

    setState(() => _busyId = session.id);
    try {
      await widget.state.repository.revokeSession(session.id);
      await _load();
    } catch (error) {
      if (!mounted) return;
      ScaffoldMessenger.of(context).showSnackBar(SnackBar(content: Text('تعذّر إقفال الجهاز: $error')));
    } finally {
      if (mounted) setState(() => _busyId = null);
    }
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(title: const Text('الأجهزة الداخلة')),
      body: _buildBody(),
    );
  }

  Widget _buildBody() {
    if (_loading && _result == null) {
      return const LoadingBox();
    }

    final result = _result;
    if (result == null || !result.hasData) {
      return StateMessage(
        message: result?.error ?? 'مفيش بيانات.',
        icon: Icons.devices_other,
        onRetry: _load,
      );
    }

    final sessions = result.data!;

    return RefreshIndicator(
      color: CleverColors.brandGreen,
      onRefresh: _load,
      child: ListView(
        physics: const AlwaysScrollableScrollPhysics(),
        padding: const EdgeInsets.all(14),
        children: [
          CacheBanner(fromCache: result.fromCache, cachedAt: result.cachedAt),
          const SizedBox(height: 14),
          if (sessions.isEmpty)
            const CleverCard(
              child: Text('مفيش أجهزة داخلة.', style: TextStyle(color: CleverColors.textMuted)),
            )
          else
            for (final session in sessions) ...[
              CleverCard(
                child: Row(
                  children: [
                    const Icon(Icons.smartphone, color: CleverColors.brandGreen),
                    const SizedBox(width: 12),
                    Expanded(
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Text(
                            session.deviceName,
                            style: const TextStyle(fontSize: 14, fontWeight: FontWeight.w700),
                          ),
                          const SizedBox(height: 4),
                          Text(
                            [
                              if (_showAll && session.userName.isNotEmpty) session.userName,
                              session.platform,
                              if (session.lastSeenAt != null) 'آخر ظهور ${_formatDate(session.lastSeenAt!)}',
                            ].where((e) => e.isNotEmpty).join(' · '),
                            style: const TextStyle(fontSize: 11, color: CleverColors.textMuted),
                          ),
                        ],
                      ),
                    ),
                    if (session.isCurrent)
                      const Padding(
                        padding: EdgeInsets.symmetric(horizontal: 6),
                        child: Text('الجهاز ده', style: TextStyle(fontSize: 11, color: CleverColors.brandGreen)),
                      ),
                    IconButton(
                      tooltip: 'إقفال الجهاز',
                      onPressed: _busyId == session.id ? null : () => _revoke(session),
                      icon: _busyId == session.id
                          ? const SizedBox(
                              width: 16,
                              height: 16,
                              child: CircularProgressIndicator(strokeWidth: 2),
                            )
                          : const Icon(Icons.logout, color: CleverColors.danger),
                    ),
                  ],
                ),
              ),
              const SizedBox(height: 10),
            ],
          const SizedBox(height: 20),
        ],
      ),
    );
  }

  static String _formatDate(DateTime value) {
    final local = value.toLocal();
    return '${local.year}/${local.month.toString().padLeft(2, '0')}/${local.day.toString().padLeft(2, '0')} '
        '${local.hour.toString().padLeft(2, '0')}:${local.minute.toString().padLeft(2, '0')}';
  }
}
