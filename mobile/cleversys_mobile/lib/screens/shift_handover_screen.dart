import 'package:flutter/material.dart';

import '../data/app_state.dart';
import '../data/models.dart';
import '../theme/clever_theme.dart';
import '../widgets/ui.dart';

/// مستند تسليم الوردية: كل أرقام الدرج اللي الموظف بيسلّم عليها في شاشة واحدة،
/// عشان التسليم يبقى مكتوب مش كلام.
class ShiftHandoverScreen extends StatefulWidget {
  const ShiftHandoverScreen({super.key, required this.state, required this.shiftId});

  final AppState state;
  final String shiftId;

  @override
  State<ShiftHandoverScreen> createState() => _ShiftHandoverScreenState();
}

class _ShiftHandoverScreenState extends State<ShiftHandoverScreen> {
  ShiftHandover? _handover;
  String? _error;
  bool _loading = true;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) => _load());
  }

  Future<void> _load() async {
    setState(() {
      _loading = true;
      _error = null;
    });

    try {
      final handover = await widget.state.repository.shiftHandover(widget.shiftId);
      if (!mounted) return;
      setState(() {
        _handover = handover;
        _loading = false;
      });
    } catch (error) {
      if (!mounted) return;
      setState(() {
        _error = '$error';
        _loading = false;
      });
    }
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(title: const Text('مستند تسليم الوردية')),
      body: _buildBody(),
    );
  }

  Widget _buildBody() {
    if (_loading && _handover == null) {
      return const LoadingBox();
    }

    final handover = _handover;
    if (handover == null) {
      return StateMessage(
        message: _error ?? 'مفيش بيانات.',
        icon: Icons.receipt_long_outlined,
        onRetry: _load,
      );
    }

    final difference = handover.difference ?? 0;

    return RefreshIndicator(
      color: CleverColors.brandGreen,
      onRefresh: _load,
      child: ListView(
        padding: const EdgeInsets.all(14),
        children: [
          CleverCard(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(
                  handover.cashierName.isEmpty ? 'الوردية' : handover.cashierName,
                  style: const TextStyle(fontSize: 16, fontWeight: FontWeight.w800, color: CleverColors.ink),
                ),
                const SizedBox(height: 6),
                Text(
                  handover.isClosed ? 'مقفولة' : 'مفتوحة',
                  style: TextStyle(
                    fontSize: 12,
                    color: handover.isClosed ? CleverColors.textMuted : CleverColors.brandGreen,
                  ),
                ),
                if (handover.openedAt != null)
                  Text(
                    'فتحت: ${_format(handover.openedAt!)}',
                    style: const TextStyle(fontSize: 12, color: CleverColors.textMuted),
                  ),
                if (handover.closedAt != null)
                  Text(
                    'قفلت: ${_format(handover.closedAt!)}',
                    style: const TextStyle(fontSize: 12, color: CleverColors.textMuted),
                  ),
                if (handover.forceClosedBy != null)
                  Text(
                    'إقفال إجباري بواسطة ${handover.forceClosedBy}',
                    style: const TextStyle(fontSize: 12, color: CleverColors.danger),
                  ),
              ],
            ),
          ),
          const SizedBox(height: 12),
          MetricCard(
            title: 'المتوقع في الدرج',
            value: formatMoney(handover.expectedCash),
            subtitle: 'بداية ${formatMoney(handover.openingBalance)}',
            icon: Icons.account_balance_wallet,
            accent: CleverColors.brandGreenDeep,
          ),
          const SizedBox(height: 12),
          CleverCard(
            child: Column(
              children: [
                _row('فواتير البيع', '${handover.salesCount} فاتورة', formatMoney(handover.salesTotal)),
                const Divider(height: 18),
                _row('المرتجعات', '', formatMoney(handover.returnsTotal)),
                const Divider(height: 18),
                _row('المصاريف', '', formatMoney(handover.expensesTotal)),
                const Divider(height: 18),
                _row('تحصيلات العملاء', '', formatMoney(handover.customerPaymentsTotal)),
              ],
            ),
          ),
          if (handover.countedCash != null) ...[
            const SizedBox(height: 12),
            CleverCard(
              child: Column(
                children: [
                  _row('المعدود', '', formatMoney(handover.countedCash!)),
                  const Divider(height: 18),
                  _row(
                    'الفرق',
                    '',
                    formatMoney(difference),
                    color: difference == 0 ? CleverColors.brandGreen : CleverColors.danger,
                  ),
                  if (handover.differenceReason != null) ...[
                    const Divider(height: 18),
                    Align(
                      alignment: AlignmentDirectional.centerStart,
                      child: Text(
                        'السبب: ${handover.differenceReason}',
                        style: const TextStyle(fontSize: 12, color: CleverColors.textMuted),
                      ),
                    ),
                  ],
                ],
              ),
            ),
          ],
          const SizedBox(height: 20),
        ],
      ),
    );
  }

  static Widget _row(String title, String note, String value, {Color? color}) => Row(
        children: [
          Expanded(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(title, style: const TextStyle(fontSize: 13, fontWeight: FontWeight.w600)),
                if (note.isNotEmpty)
                  Text(note, style: const TextStyle(fontSize: 11, color: CleverColors.textMuted)),
              ],
            ),
          ),
          Text(
            value,
            style: TextStyle(fontSize: 14, fontWeight: FontWeight.w800, color: color ?? CleverColors.ink),
          ),
        ],
      );

  static String _format(DateTime value) {
    final local = value.toLocal();
    return '${local.year}/${local.month.toString().padLeft(2, '0')}/${local.day.toString().padLeft(2, '0')} '
        '${local.hour.toString().padLeft(2, '0')}:${local.minute.toString().padLeft(2, '0')}';
  }
}
