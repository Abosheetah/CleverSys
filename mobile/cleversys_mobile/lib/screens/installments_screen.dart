import 'package:flutter/material.dart';

import '../api/api_client.dart';
import '../data/app_state.dart';
import '../data/models.dart';
import '../theme/clever_theme.dart';
import '../widgets/ui.dart';
import 'installment_plan_screen.dart';

/// التقسيط من الموبايل: قايمة الخطط غير المكتملة، والأقساط المستحقة في الشهر الجاي.
class InstallmentsScreen extends StatefulWidget {
  const InstallmentsScreen({super.key, required this.state});

  final AppState state;

  @override
  State<InstallmentsScreen> createState() => _InstallmentsScreenState();
}

class _InstallmentsScreenState extends State<InstallmentsScreen> {
  List<InstallmentPlanSummary> _plans = const [];
  List<DueInstallment> _due = const [];
  String? _error;
  bool _loading = true;
  bool _includeCompleted = false;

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
      final plans = await widget.state.repository
          .installmentPlans(includeCompleted: _includeCompleted);
      var due = const <DueInstallment>[];
      try {
        due = await widget.state.repository.dueInstallments();
      } on ApiException {
        due = const <DueInstallment>[];
      }

      if (!mounted) return;
      setState(() {
        _plans = plans;
        _due = due;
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

  Future<void> _openPlan(String planId) async {
    await Navigator.of(context).push(MaterialPageRoute(
      builder: (_) => InstallmentPlanScreen(state: widget.state, planId: planId),
    ));
    await _load();
  }

  @override
  Widget build(BuildContext context) {
    if (_loading) return const LoadingBox();

    return RefreshIndicator(
      color: CleverColors.brandGreen,
      onRefresh: _load,
      child: ListView(
        physics: const AlwaysScrollableScrollPhysics(),
        padding: const EdgeInsets.all(14),
        children: [
          const Text(
            'التقسيط',
            style: TextStyle(fontSize: 16, fontWeight: FontWeight.w800, color: CleverColors.ink),
          ),
          const SizedBox(height: 4),
          const Text(
            'خطط الأقساط اللي لسه مفتوحة، وتسجيل دفعة القسط من غير رجوع للكمبيوتر.',
            style: TextStyle(fontSize: 12, color: CleverColors.textMuted, height: 1.7),
          ),
          const SizedBox(height: 12),
          if (_error != null) ...[
            Container(
              padding: const EdgeInsets.all(12),
              decoration: BoxDecoration(
                color: CleverColors.dangerSoft,
                borderRadius: BorderRadius.circular(12),
                border: Border.all(color: CleverColors.line),
              ),
              child: Text(_error!,
                  style: const TextStyle(color: CleverColors.danger, fontSize: 13, height: 1.6)),
            ),
            const SizedBox(height: 12),
          ],
          Row(
            children: [
              Expanded(
                child: MetricCard(
                  title: 'خطط مفتوحة',
                  value: '${_plans.where((p) => !p.isCompleted).length}',
                  icon: Icons.event_repeat_outlined,
                ),
              ),
              const SizedBox(width: 10),
              Expanded(
                child: MetricCard(
                  title: 'أقساط الشهر الجاي',
                  value: formatMoney(_due.fold<double>(0, (sum, d) => sum + d.remaining)),
                  subtitle: '${_due.length} قسط',
                  icon: Icons.schedule_outlined,
                  accent: CleverColors.brandGreenDeep,
                ),
              ),
            ],
          ),
          const SizedBox(height: 14),
          Row(
            children: [
              const Expanded(
                child: Text(
                  'خطط التقسيط',
                  style: TextStyle(fontSize: 14, fontWeight: FontWeight.w800, color: CleverColors.ink),
                ),
              ),
              Switch(
                value: _includeCompleted,
                activeColor: CleverColors.brandGreen,
                onChanged: (value) {
                  setState(() => _includeCompleted = value);
                  _load();
                },
              ),
              const Text('المكتملة', style: TextStyle(fontSize: 12, color: CleverColors.textMuted)),
            ],
          ),
          const SizedBox(height: 6),
          if (_plans.isEmpty)
            const CleverCard(
              child: Text(
                'مفيش خطط تقسيط مفتوحة دلوقتي.',
                style: TextStyle(fontSize: 13, color: CleverColors.textMuted, height: 1.6),
              ),
            )
          else
            ..._plans.map((plan) => Padding(
                  padding: const EdgeInsets.only(bottom: 10),
                  child: _planTile(plan),
                )),
          const SizedBox(height: 10),
          if (_due.isNotEmpty) ...[
            const Text(
              'أقساط مستحقة',
              style: TextStyle(fontSize: 14, fontWeight: FontWeight.w800, color: CleverColors.ink),
            ),
            const SizedBox(height: 8),
            ..._due.map((due) => Padding(
                  padding: const EdgeInsets.only(bottom: 8),
                  child: CleverCard(
                    padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 10),
                    child: Row(
                      children: [
                        Expanded(
                          child: Column(
                            crossAxisAlignment: CrossAxisAlignment.start,
                            children: [
                              Text(
                                due.customerName.isEmpty ? due.invoiceNumber : due.customerName,
                                style: const TextStyle(fontSize: 13, fontWeight: FontWeight.w700),
                              ),
                              Text(
                                'قسط ${due.sequence} — ${formatDate(due.dueDate)}',
                                style: const TextStyle(fontSize: 11, color: CleverColors.textMuted),
                              ),
                            ],
                          ),
                        ),
                        Text(
                          formatMoney(due.remaining),
                          style: const TextStyle(
                              fontSize: 13, fontWeight: FontWeight.w800, color: CleverColors.ink),
                        ),
                      ],
                    ),
                  ),
                )),
          ],
          const SizedBox(height: 20),
        ],
      ),
    );
  }

  Widget _planTile(InstallmentPlanSummary plan) {
    final overdue = plan.overdueCount > 0;
    return CleverCard(
      padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 6),
      child: ListTile(
        contentPadding: EdgeInsets.zero,
        leading: Icon(
          overdue ? Icons.warning_amber_rounded : Icons.event_repeat_outlined,
          color: overdue ? CleverColors.danger : CleverColors.brandGreen,
        ),
        title: Text(
          plan.customerName.isEmpty ? plan.invoiceNumber : plan.customerName,
          style: const TextStyle(fontSize: 14, fontWeight: FontWeight.w700),
        ),
        subtitle: Text(
          '${plan.paidCount} مدفوع / ${plan.pendingCount} متبقي'
          '${overdue ? ' — ${plan.overdueCount} متأخر' : ''}',
          style: TextStyle(
            fontSize: 11,
            color: overdue ? CleverColors.danger : CleverColors.textMuted,
          ),
        ),
        trailing: Column(
          mainAxisAlignment: MainAxisAlignment.center,
          crossAxisAlignment: CrossAxisAlignment.end,
          children: [
            Text(
              formatMoney(plan.remaining),
              style: const TextStyle(fontSize: 13, fontWeight: FontWeight.w800, color: CleverColors.ink),
            ),
            const Text('متبقي', style: TextStyle(fontSize: 10, color: CleverColors.textMuted)),
          ],
        ),
        onTap: () => _openPlan(plan.id),
      ),
    );
  }
}
