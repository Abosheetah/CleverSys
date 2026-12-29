import 'package:flutter/material.dart';

import '../api/api_client.dart';
import '../data/app_state.dart';
import '../data/models.dart';
import '../theme/clever_theme.dart';
import '../widgets/ui.dart';

/// خطة تقسيط واحدة: أقساطها، المدفوع والمتبقي، وتسجيل دفعة قسط.
class InstallmentPlanScreen extends StatefulWidget {
  const InstallmentPlanScreen({super.key, required this.state, required this.planId});

  final AppState state;
  final String planId;

  @override
  State<InstallmentPlanScreen> createState() => _InstallmentPlanScreenState();
}

class _InstallmentPlanScreenState extends State<InstallmentPlanScreen> {
  InstallmentPlanDetail? _plan;
  String? _error;
  String? _success;
  bool _loading = true;
  bool _saving = false;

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
      final plan = await widget.state.repository.installmentPlan(widget.planId);
      if (!mounted) return;
      setState(() {
        _plan = plan;
        _loading = false;
      });
    } on ApiException catch (e) {
      if (!mounted) return;
      setState(() {
        _error = e.message;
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

  Future<void> _pay(InstallmentRow row) async {
    final controller = TextEditingController(text: row.remaining.toStringAsFixed(2));

    final amount = await showDialog<double>(
      context: context,
      builder: (context) => AlertDialog(
        title: Text('دفعة القسط ${row.sequence}'),
        content: TextField(
          controller: controller,
          keyboardType: const TextInputType.numberWithOptions(decimal: true),
          decoration: const InputDecoration(
            labelText: 'المبلغ',
            suffixText: 'ج.م',
            border: OutlineInputBorder(),
          ),
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.of(context).pop(),
            child: const Text('إلغاء'),
          ),
          FilledButton(
            onPressed: () {
              final value = double.tryParse(controller.text.trim().replaceAll(',', '.'));
              Navigator.of(context).pop(value);
            },
            child: const Text('تسجيل'),
          ),
        ],
      ),
    );

    if (amount == null || amount <= 0) return;

    setState(() {
      _saving = true;
      _error = null;
      _success = null;
    });

    try {
      final updated = await widget.state.repository.recordInstallmentPayment(
        planId: widget.planId,
        sequence: row.sequence,
        amount: amount,
      );
      if (!mounted) return;
      setState(() {
        _plan = updated;
        _saving = false;
        _success = 'اتسجلت دفعة ${formatMoney(amount)} على القسط ${row.sequence}.';
      });
    } on ApiException catch (e) {
      if (!mounted) return;
      setState(() {
        _saving = false;
        _error = e.message;
      });
    } catch (e) {
      if (!mounted) return;
      setState(() {
        _saving = false;
        _error = '$e';
      });
    }
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(title: const Text('خطة تقسيط')),
      body: _loading
          ? const LoadingBox()
          : _plan == null
              ? StateMessage(message: _error ?? 'الخطة مش موجودة.', onRetry: _load)
              : _buildBody(_plan!),
    );
  }

  Widget _buildBody(InstallmentPlanDetail plan) {
    return RefreshIndicator(
      color: CleverColors.brandGreen,
      onRefresh: _load,
      child: ListView(
        padding: const EdgeInsets.all(14),
        children: [
          if (_error != null) ...[
            _banner(_error!, CleverColors.dangerSoft, CleverColors.danger),
            const SizedBox(height: 10),
          ],
          if (_success != null) ...[
            _banner(_success!, CleverColors.brandGreenSoft, CleverColors.brandGreen),
            const SizedBox(height: 10),
          ],
          CleverCard(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(
                  plan.customerName.isEmpty ? plan.invoiceNumber : plan.customerName,
                  style: const TextStyle(fontSize: 16, fontWeight: FontWeight.w800, color: CleverColors.ink),
                ),
                const SizedBox(height: 4),
                Text(
                  'فاتورة ${plan.invoiceNumber}${plan.isCompleted ? ' — مكتملة' : ''}',
                  style: const TextStyle(fontSize: 12, color: CleverColors.textMuted),
                ),
              ],
            ),
          ),
          const SizedBox(height: 12),
          Row(
            children: [
              Expanded(
                child: MetricCard(
                  title: 'الممول',
                  value: formatMoney(plan.financedAmount),
                  icon: Icons.request_quote_outlined,
                ),
              ),
              const SizedBox(width: 10),
              Expanded(
                child: MetricCard(
                  title: 'المتبقي',
                  value: formatMoney(plan.remaining),
                  icon: Icons.account_balance_wallet_outlined,
                  accent: CleverColors.brandGreenDeep,
                ),
              ),
            ],
          ),
          const SizedBox(height: 14),
          const Text(
            'الأقساط',
            style: TextStyle(fontSize: 14, fontWeight: FontWeight.w800, color: CleverColors.ink),
          ),
          const SizedBox(height: 8),
          ...plan.installments.map((row) => Padding(
                padding: const EdgeInsets.only(bottom: 8),
                child: CleverCard(
                  padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 8),
                  child: Row(
                    children: [
                      Expanded(
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            Text(
                              'قسط ${row.sequence} — ${formatMoney(row.amount)}',
                              style: const TextStyle(fontSize: 13, fontWeight: FontWeight.w700),
                            ),
                            Text(
                              row.isPaid
                                  ? 'مدفوع'
                                  : 'مستحق ${formatDate(row.dueDate)}',
                              style: TextStyle(
                                fontSize: 11,
                                color: row.isPaid
                                    ? CleverColors.brandGreen
                                    : CleverColors.textMuted,
                              ),
                            ),
                          ],
                        ),
                      ),
                      if (!row.isPaid)
                        FilledButton(
                          onPressed: _saving ? null : () => _pay(row),
                          style: FilledButton.styleFrom(
                            backgroundColor: CleverColors.brandGreen,
                            visualDensity: VisualDensity.compact,
                          ),
                          child: const Text('دفعة'),
                        )
                      else
                        const Icon(Icons.check_circle, color: CleverColors.brandGreen, size: 20),
                    ],
                  ),
                ),
              )),
          const SizedBox(height: 20),
        ],
      ),
    );
  }

  static Widget _banner(String text, Color background, Color foreground) => Container(
        padding: const EdgeInsets.all(12),
        decoration: BoxDecoration(
          color: background,
          borderRadius: BorderRadius.circular(12),
          border: Border.all(color: CleverColors.line),
        ),
        child: Text(text, style: TextStyle(color: foreground, fontSize: 13, height: 1.6)),
      );
}
