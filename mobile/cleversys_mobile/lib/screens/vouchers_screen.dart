import 'package:flutter/material.dart';

import '../data/app_state.dart';
import '../data/models.dart';
import '../theme/clever_theme.dart';
import '../widgets/ui.dart';
import 'voucher_form_screen.dart';

class VouchersScreen extends StatefulWidget {
  const VouchersScreen({super.key, required this.state});

  final AppState state;

  @override
  State<VouchersScreen> createState() => _VouchersScreenState();
}

class _VouchersScreenState extends State<VouchersScreen> {
  List<QueuedVoucher> _vouchers = const [];
  bool _loading = true;
  bool _syncing = false;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) => _load());
  }

  Future<void> _load() async {
    final rows = await widget.state.repository.vouchers();
    if (!mounted) return;
    setState(() {
      _vouchers = rows;
      _loading = false;
    });
  }

  Future<void> _sync() async {
    setState(() => _syncing = true);

    final summary = await widget.state.repository.syncVouchers(
      deviceTag: widget.state.deviceTag,
      device: widget.state.device,
    );
    await _load();

    if (!mounted) return;
    setState(() => _syncing = false);

    final message = summary.error != null && summary.sent == 0
        ? summary.error!
        : 'تم ترحيل ${summary.sent} سند'
            '${summary.failed > 0 ? ' · ${summary.failed} مرفوض' : ''}'
            '${summary.stillPending > 0 ? ' · ${summary.stillPending} مستني المزامنة' : ''}';

    ScaffoldMessenger.of(context).showSnackBar(SnackBar(content: Text(message)));
  }

  Future<void> _openForm(String kind) async {
    final created = await Navigator.of(context).push<bool>(
      MaterialPageRoute(
        builder: (_) => VoucherFormScreen(state: widget.state, kind: kind),
      ),
    );

    if (created == true) {
      await _load();
      if (!mounted) return;
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(content: Text('السند اتسجل على الموبايل — مستني المزامنة.')),
      );
    }
  }

  Future<void> _retry(QueuedVoucher voucher) async {
    await widget.state.repository.retryVoucher(voucher.clientRequestId);
    await _load();
  }

  @override
  Widget build(BuildContext context) {
    if (_loading) {
      return const LoadingBox();
    }

    final pending = _vouchers.where((v) => v.isPending).length;
    final failed = _vouchers.where((v) => v.isFailed).length;

    return RefreshIndicator(
      color: CleverColors.brandGreen,
      onRefresh: _load,
      child: ListView(
        physics: const AlwaysScrollableScrollPhysics(),
        padding: const EdgeInsets.all(14),
        children: [
          Row(
            children: [
              Expanded(
                child: MetricCard(
                  title: 'مستنية المزامنة',
                  value: '$pending',
                  icon: Icons.cloud_upload_outlined,
                  accent: pending > 0 ? CleverColors.brandOrangeHover : CleverColors.brandGreen,
                ),
              ),
              const SizedBox(width: 12),
              Expanded(
                child: MetricCard(
                  title: 'مرفوضة',
                  value: '$failed',
                  icon: Icons.error_outline,
                  accent: failed > 0 ? CleverColors.danger : CleverColors.brandGreen,
                ),
              ),
            ],
          ),
          const SizedBox(height: 12),
          Row(
            children: [
              Expanded(
                child: FilledButton.icon(
                  onPressed: () => _openForm('receipt'),
                  icon: const Icon(Icons.call_received, size: 18),
                  label: const Text('سند قبض'),
                ),
              ),
              const SizedBox(width: 10),
              Expanded(
                child: FilledButton.icon(
                  onPressed: () => _openForm('payment'),
                  style: FilledButton.styleFrom(backgroundColor: CleverColors.brandOrangeHover),
                  icon: const Icon(Icons.call_made, size: 18),
                  label: const Text('سند صرف'),
                ),
              ),
            ],
          ),
          const SizedBox(height: 10),
          OutlinedButton.icon(
            onPressed: _syncing ? null : _sync,
            icon: _syncing
                ? const SizedBox(
                    height: 16,
                    width: 16,
                    child: CircularProgressIndicator(strokeWidth: 2, color: CleverColors.brandGreen),
                  )
                : const Icon(Icons.sync, size: 18),
            label: Text(_syncing ? 'بيزامن...' : 'مزامنة السندات دلوقتي'),
            style: OutlinedButton.styleFrom(minimumSize: const Size.fromHeight(46)),
          ),
          const SizedBox(height: 18),
          const Text(
            'السندات',
            style: TextStyle(fontSize: 15, fontWeight: FontWeight.w800, color: CleverColors.ink),
          ),
          const SizedBox(height: 8),
          if (_vouchers.isEmpty)
            const CleverCard(
              child: Text(
                'مفيش سندات لسه. اعمل سند قبض أو صرف من فوق.',
                style: TextStyle(color: CleverColors.textMuted),
              ),
            )
          else
            for (final voucher in _vouchers) ...[
              _VoucherTile(voucher: voucher, onRetry: () => _retry(voucher)),
              const SizedBox(height: 10),
            ],
          const SizedBox(height: 20),
        ],
      ),
    );
  }
}

class _VoucherTile extends StatelessWidget {
  const _VoucherTile({required this.voucher, required this.onRetry});

  final QueuedVoucher voucher;
  final VoidCallback onRetry;

  @override
  Widget build(BuildContext context) {
    final (statusLabel, statusColor, statusBackground) = switch (voucher.status) {
      'sent' => ('تم الترحيل', CleverColors.brandGreen, CleverColors.brandGreenSoft),
      'failed' => ('مرفوض', CleverColors.danger, CleverColors.dangerSoft),
      _ => ('مستني المزامنة', CleverColors.brandOrangeHover, CleverColors.brandOrangeSoft),
    };

    final methodLabel = switch (voucher.method) {
      'Cash' => 'نقدي',
      'Card' => 'كارت',
      'BankTransfer' => 'تحويل بنكي',
      'Cheque' => 'شيك',
      _ => voucher.method,
    };

    return CleverCard(
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            children: [
              Icon(
                voucher.isReceipt ? Icons.call_received : Icons.call_made,
                size: 18,
                color: voucher.isReceipt ? CleverColors.brandGreen : CleverColors.brandOrangeHover,
              ),
              const SizedBox(width: 6),
              Expanded(
                child: Text(
                  '${voucher.isReceipt ? 'سند قبض' : 'سند صرف'} · ${voucher.partyName}',
                  style: const TextStyle(fontSize: 14, fontWeight: FontWeight.w700, color: CleverColors.ink),
                ),
              ),
              Text(
                formatMoney(voucher.amount),
                style: const TextStyle(fontSize: 15, fontWeight: FontWeight.w800, color: CleverColors.brandGreen),
              ),
            ],
          ),
          const SizedBox(height: 8),
          Row(
            children: [
              Container(
                padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 3),
                decoration: BoxDecoration(
                  color: statusBackground,
                  borderRadius: BorderRadius.circular(20),
                ),
                child: Text(
                  statusLabel,
                  style: TextStyle(fontSize: 11, fontWeight: FontWeight.w700, color: statusColor),
                ),
              ),
              const SizedBox(width: 8),
              Text(
                '$methodLabel · ${formatDate(voucher.createdAt)} ${formatTime(voucher.createdAt)}',
                style: const TextStyle(fontSize: 11, color: CleverColors.textMuted),
              ),
            ],
          ),
          if (voucher.isSent && voucher.serverNumber.isNotEmpty) ...[
            const SizedBox(height: 6),
            Text(
              'رقم السند في البرنامج: ${voucher.serverNumber}'
              '${voucher.createdBy.isEmpty ? '' : ' · سجّله: ${voucher.createdBy}'}',
              style: const TextStyle(fontSize: 11, color: CleverColors.textMuted),
            ),
          ],
          if (voucher.isFailed && voucher.error.isNotEmpty) ...[
            const SizedBox(height: 8),
            Text(
              voucher.error,
              style: const TextStyle(fontSize: 12, color: CleverColors.danger, height: 1.5),
            ),
            const SizedBox(height: 6),
            OutlinedButton.icon(
              onPressed: onRetry,
              icon: const Icon(Icons.refresh, size: 16),
              label: const Text('إعادة المحاولة'),
              style: OutlinedButton.styleFrom(
                foregroundColor: CleverColors.brandGreen,
                minimumSize: const Size.fromHeight(40),
              ),
            ),
          ],
        ],
      ),
    );
  }
}
