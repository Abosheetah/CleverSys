import 'package:flutter/material.dart';

import '../data/app_state.dart';
import '../data/models.dart';
import '../data/repository.dart';
import '../theme/clever_theme.dart';
import '../widgets/ui.dart';
import 'suppliers_screen.dart';
import 'treasury_screen.dart';

class TodayScreen extends StatefulWidget {
  const TodayScreen({super.key, required this.state});

  final AppState state;

  @override
  State<TodayScreen> createState() => _TodayScreenState();
}

class _TodayScreenState extends State<TodayScreen> {
  LoadResult<Dashboard>? _result;
  bool _loading = true;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) => _load());
  }

  Future<void> _load() async {
    setState(() => _loading = true);
    final result = await widget.state.repository.dashboard();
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
        message: result?.error ?? 'مفيش بيانات.',
        icon: Icons.cloud_off,
        onRetry: _load,
      );
    }

    final data = result.data!;

    return RefreshIndicator(
      color: CleverColors.brandGreen,
      onRefresh: _load,
      child: ListView(
        physics: const AlwaysScrollableScrollPhysics(),
        padding: const EdgeInsets.all(14),
        children: [
          CacheBanner(fromCache: result.fromCache, cachedAt: result.cachedAt),
          const SizedBox(height: 14),
          MetricCard(
            title: 'مبيعات النهاردة',
            value: formatMoney(data.salesTotalToday),
            subtitle: '${data.salesCountToday} فاتورة',
            icon: Icons.point_of_sale,
          ),
          const SizedBox(height: 12),
          Row(
            children: [
              Expanded(
                child: MetricCard(
                  title: 'مبيعات الشهر',
                  value: formatMoney(data.salesTotalMonth),
                  subtitle: '${data.salesCountMonth} فاتورة',
                  icon: Icons.calendar_month,
                  accent: CleverColors.brandGreenDeep,
                ),
              ),
              const SizedBox(width: 12),
              Expanded(
                child: MetricCard(
                  title: 'مديونيات العملاء',
                  value: formatMoney(data.outstandingReceivables),
                  icon: Icons.account_balance_wallet,
                  accent: CleverColors.brandOrangeHover,
                ),
              ),
            ],
          ),
          const SizedBox(height: 12),
          Row(
            children: [
              Expanded(
                child: MetricCard(
                  title: 'أصناف ناقصة',
                  value: '${data.lowStockItemCount}',
                  icon: Icons.inventory_2,
                  accent: data.lowStockItemCount > 0 ? CleverColors.danger : CleverColors.brandGreen,
                ),
              ),
              const SizedBox(width: 12),
              Expanded(
                child: MetricCard(
                  title: 'مصاريف النهاردة',
                  value: formatMoney(data.expensesToday),
                  icon: Icons.receipt_long,
                  accent: CleverColors.text,
                ),
              ),
            ],
          ),
          const SizedBox(height: 16),
          Row(
            children: [
              if (widget.state.canSeeSuppliers)
                Expanded(
                  child: _ShortcutCard(
                    title: 'الموردون',
                    subtitle: 'أرصدة وكشف حساب',
                    icon: Icons.local_shipping_outlined,
                    onTap: () => Navigator.of(context).push(
                      MaterialPageRoute(builder: (_) => SuppliersScreen(state: widget.state)),
                    ),
                  ),
                ),
              if (widget.state.canSeeSuppliers && widget.state.canSeeTreasury) const SizedBox(width: 12),
              if (widget.state.canSeeTreasury)
                Expanded(
                  child: _ShortcutCard(
                    title: 'الخزنة',
                    subtitle: 'حركة النقدية',
                    icon: Icons.savings_outlined,
                    onTap: () => Navigator.of(context).push(
                      MaterialPageRoute(builder: (_) => TreasuryScreen(state: widget.state)),
                    ),
                  ),
                ),
            ],
          ),
          const SizedBox(height: 20),
          const Text(
            'الأكثر رواجًا (الشهر)',
            style: TextStyle(fontSize: 15, fontWeight: FontWeight.w800, color: CleverColors.ink),
          ),
          const SizedBox(height: 10),
          if (data.topSellers.isEmpty)
            const CleverCard(child: Text('مفيش مبيعات الشهر ده لسه.', style: TextStyle(color: CleverColors.textMuted)))
          else
            CleverCard(
              padding: EdgeInsets.zero,
              child: Column(
                children: [
                  for (var i = 0; i < data.topSellers.length; i++) ...[
                    if (i > 0) const Divider(height: 1),
                    ListTile(
                      leading: CircleAvatar(
                        radius: 14,
                        backgroundColor: CleverColors.brandGreenSoft,
                        child: Text(
                          '${i + 1}',
                          style: const TextStyle(fontSize: 12, color: CleverColors.brandGreen, fontWeight: FontWeight.w700),
                        ),
                      ),
                      title: Text(
                        data.topSellers[i].itemName,
                        style: const TextStyle(fontSize: 14, fontWeight: FontWeight.w600),
                      ),
                      subtitle: Text('${formatQty(data.topSellers[i].quantity)} وحدة'),
                      trailing: Text(
                        formatMoney(data.topSellers[i].revenue),
                        style: const TextStyle(fontWeight: FontWeight.w700, color: CleverColors.brandGreen),
                      ),
                    ),
                  ],
                ],
              ),
            ),
          const SizedBox(height: 24),
        ],
      ),
    );
  }
}

/// اختصار لشاشة تانية من شاشة النهاردة — نفس شكل الكروت عشان الصفحة تفضل متسقة.
class _ShortcutCard extends StatelessWidget {
  const _ShortcutCard({
    required this.title,
    required this.subtitle,
    required this.icon,
    required this.onTap,
  });

  final String title;
  final String subtitle;
  final IconData icon;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    return InkWell(
      borderRadius: BorderRadius.circular(kRadius),
      onTap: onTap,
      child: CleverCard(
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Icon(icon, color: CleverColors.brandGreen, size: 22),
            const SizedBox(height: 10),
            Text(title, style: const TextStyle(fontSize: 14, fontWeight: FontWeight.w800, color: CleverColors.ink)),
            const SizedBox(height: 4),
            Text(subtitle, style: const TextStyle(fontSize: 11, color: CleverColors.textMuted)),
          ],
        ),
      ),
    );
  }
}
