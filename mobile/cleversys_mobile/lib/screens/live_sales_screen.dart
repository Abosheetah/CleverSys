import 'dart:async';

import 'package:flutter/material.dart';

import '../data/app_state.dart';
import '../data/models.dart';
import '../data/repository.dart';
import '../theme/clever_theme.dart';
import '../widgets/ui.dart';

/// المبيعات المباشرة: صاحب المحل يشوف بيعة النهاردة وهي بتحصل.
/// الشاشة بتسأل السيرفر كل ٢٠ ثانية — قراءة بس، مفيش أي تعديل من هنا.
class LiveSalesScreen extends StatefulWidget {
  const LiveSalesScreen({super.key, required this.state});

  final AppState state;

  @override
  State<LiveSalesScreen> createState() => _LiveSalesScreenState();
}

class _LiveSalesScreenState extends State<LiveSalesScreen> {
  static const _refreshEvery = Duration(seconds: 20);

  Timer? _timer;
  LoadResult<LiveSales>? _result;
  bool _loading = true;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) => _load());
    _timer = Timer.periodic(_refreshEvery, (_) => _load(silent: true));
  }

  @override
  void dispose() {
    _timer?.cancel();
    super.dispose();
  }

  Future<void> _load({bool silent = false}) async {
    if (!silent) setState(() => _loading = true);
    final result = await widget.state.repository.liveSales();
    if (!mounted) return;
    setState(() {
      _result = result;
      _loading = false;
    });
  }

  @override
  Widget build(BuildContext context) {
    if (_loading && _result == null) {
      return const LoadingBox();
    }

    final result = _result;
    if (result == null || !result.hasData) {
      return StateMessage(
        message: result?.error ?? 'مفيش بيانات مبيعات.',
        icon: Icons.cloud_off,
        onRetry: _load,
      );
    }

    final live = result.data!;

    return RefreshIndicator(
      onRefresh: _load,
      child: ListView(
        padding: const EdgeInsets.all(12),
        children: [
          Row(
            children: [
              const Icon(Icons.bolt, color: CleverColors.brandOrangeHover),
              const SizedBox(width: 6),
              const Expanded(
                child: Text('مبيعات النهاردة', style: TextStyle(fontSize: 16, fontWeight: FontWeight.bold)),
              ),
              Text(
                'آخر تحديث ${_time(live.generatedAt)}',
                style: const TextStyle(fontSize: 11, color: CleverColors.textMuted),
              ),
            ],
          ),
          const SizedBox(height: 10),
          _statCard(
            title: 'إجمالي المبيعات',
            value: formatMoney(live.totalSales),
            note: '${live.invoiceCount} فاتورة · متوسط ${formatMoney(live.averageInvoice)}',
            highlight: true,
          ),
          const SizedBox(height: 8),
          Row(
            children: [
              Expanded(
                child: _statCard(title: 'كاش', value: formatMoney(live.cashSales)),
              ),
              const SizedBox(width: 8),
              Expanded(
                child: _statCard(title: 'آجل', value: formatMoney(live.creditSales)),
              ),
            ],
          ),
          if (live.returnedAmount > 0) ...[
            const SizedBox(height: 8),
            _statCard(
              title: 'مرتجعات النهاردة',
              value: formatMoney(live.returnedAmount),
              note: 'المرتجع مخصوم من صافي المحل',
            ),
          ],
          const SizedBox(height: 16),
          const Text('آخر الفواتير', style: TextStyle(fontSize: 14, fontWeight: FontWeight.bold)),
          const SizedBox(height: 6),
          if (live.recent.isEmpty)
            const Padding(
              padding: EdgeInsets.symmetric(vertical: 24),
              child: Center(
                child: Text('مفيش فواتير مسجلة النهاردة لسه.', style: TextStyle(color: CleverColors.textMuted)),
              ),
            )
          else
            ...live.recent.map(_invoiceTile),
        ],
      ),
    );
  }

  Widget _statCard({
    required String title,
    required String value,
    String? note,
    bool highlight = false,
  }) =>
      Container(
        padding: const EdgeInsets.all(12),
        decoration: BoxDecoration(
          color: highlight ? CleverColors.brandOrangeHover.withValues(alpha: 0.08) : Colors.white,
          borderRadius: BorderRadius.circular(12),
          border: Border.all(
            color: highlight ? CleverColors.brandOrangeHover : const Color(0xFFE5E7EB),
          ),
        ),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text(title, style: const TextStyle(fontSize: 12, color: CleverColors.textMuted)),
            const SizedBox(height: 4),
            Text(
              value,
              style: TextStyle(
                fontSize: highlight ? 22 : 16,
                fontWeight: FontWeight.bold,
                color: highlight ? CleverColors.brandOrangeHover : CleverColors.text,
              ),
            ),
            if (note != null) ...[
              const SizedBox(height: 2),
              Text(note, style: const TextStyle(fontSize: 11, color: CleverColors.textMuted)),
            ],
          ],
        ),
      );

  Widget _invoiceTile(LiveSaleInvoice invoice) => Container(
        margin: const EdgeInsets.only(bottom: 8),
        padding: const EdgeInsets.all(10),
        decoration: BoxDecoration(
          color: Colors.white,
          borderRadius: BorderRadius.circular(10),
          border: Border.all(color: const Color(0xFFE5E7EB)),
        ),
        child: Row(
          children: [
            Expanded(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text(
                    '${invoice.number} · ${_time(invoice.invoiceDate)}',
                    style: const TextStyle(fontSize: 13, fontWeight: FontWeight.bold),
                  ),
                  const SizedBox(height: 2),
                  Text(
                    [
                      if ((invoice.customerName ?? '').isNotEmpty) invoice.customerName!,
                      if (invoice.cashierName.isNotEmpty) 'الكاشير ${invoice.cashierName}',
                      invoice.paymentLabel,
                      if (invoice.returnedAmount > 0) 'مرتجع ${formatMoney(invoice.returnedAmount)}',
                    ].join(' · '),
                    style: const TextStyle(fontSize: 11, color: CleverColors.textMuted),
                  ),
                ],
              ),
            ),
            Text(
              formatMoney(invoice.total),
              style: const TextStyle(fontSize: 14, fontWeight: FontWeight.bold),
            ),
          ],
        ),
      );

  static String _time(DateTime value) =>
      '${value.hour.toString().padLeft(2, '0')}:${value.minute.toString().padLeft(2, '0')}';
}
