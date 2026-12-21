import 'package:flutter/material.dart';

import '../data/app_state.dart';
import '../theme/clever_theme.dart';
import '../widgets/ui.dart';
import 'debts_screen.dart';
import 'low_stock_screen.dart';
import 'settings_screen.dart';
import 'shift_screen.dart';
import 'today_screen.dart';
import 'vouchers_screen.dart';

/// الشاشة الرئيسية: التابات بتتحدد بصلاحيات اللي داخل.
/// الكاشير بيشوف ورديته والأصناف والمديونيات، وصاحب المحل بيشوف النهاردة كمان.
class HomeScreen extends StatefulWidget {
  const HomeScreen({super.key, required this.state});

  final AppState state;

  @override
  State<HomeScreen> createState() => _HomeScreenState();
}

class _HomeScreenState extends State<HomeScreen> {
  int _index = 0;

  @override
  Widget build(BuildContext context) {
    final state = widget.state;

    final tabs = <_HomeTab>[
      if (state.canSeeReports)
        const _HomeTab(
          title: 'النهاردة',
          icon: Icons.today_outlined,
          selectedIcon: Icons.today,
          builder: _todayTab,
        ),
      if (state.canUseShifts)
        const _HomeTab(
          title: 'الوردية',
          icon: Icons.lock_outline,
          selectedIcon: Icons.lock_open,
          builder: _shiftTab,
        ),
      if (state.canSeeItems)
        const _HomeTab(
          title: 'قرب يخلص',
          icon: Icons.inventory_2_outlined,
          selectedIcon: Icons.inventory_2,
          builder: _lowStockTab,
        ),
      if (state.canSeeDebts)
        const _HomeTab(
          title: 'المديونيات',
          icon: Icons.account_balance_wallet_outlined,
          selectedIcon: Icons.account_balance_wallet,
          builder: _debtsTab,
        ),
      // السندات لصاحب المحل والمدير بس — الكاشير مبيشوفهاش.
      if (state.canUseVouchers)
        const _HomeTab(
          title: 'السندات',
          icon: Icons.receipt_long_outlined,
          selectedIcon: Icons.receipt_long,
          builder: _vouchersTab,
        ),
    ];

    if (tabs.isEmpty) {
      return Scaffold(
        appBar: AppBar(
          leading: const _HeaderLogo(),
          title: const Text('كليفر'),
        ),
        body: Center(
          child: Padding(
            padding: const EdgeInsets.all(24),
            child: Column(
              mainAxisSize: MainAxisSize.min,
              children: [
                const Icon(Icons.lock_outline, size: 42, color: CleverColors.textMuted),
                const SizedBox(height: 12),
                const Text(
                  'مفيش صلاحيات مفتوحة لحسابك. اطلب من صاحب المحل يفتحهالك من شاشة الصلاحيات.',
                  textAlign: TextAlign.center,
                  style: TextStyle(fontSize: 14, color: CleverColors.textMuted, height: 1.7),
                ),
                const SizedBox(height: 16),
                OutlinedButton(
                  onPressed: () async {
                    await state.logout();
                  },
                  child: const Text('تسجيل الخروج'),
                ),
              ],
            ),
          ),
        ),
      );
    }

    final safeIndex = _index < tabs.length ? _index : tabs.length - 1;

    return Scaffold(
      appBar: AppBar(
        leading: const _HeaderLogo(),
        title: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text(tabs[safeIndex].title),
            Text(
              state.roleLabel.isEmpty ? state.displayName : '${state.displayName} — ${state.roleLabel}',
              style: const TextStyle(fontSize: 11, fontWeight: FontWeight.w400, color: CleverColors.textMuted),
            ),
          ],
        ),
        actions: [
          IconButton(
            tooltip: 'الإعدادات',
            icon: const Icon(Icons.settings_outlined),
            onPressed: () async {
              await Navigator.of(context).push(
                MaterialPageRoute(builder: (_) => SettingsScreen(state: state)),
              );
              if (mounted) setState(() {});
            },
          ),
        ],
      ),
      body: IndexedStack(
        index: safeIndex,
        children: [
          for (final tab in tabs) tab.builder(state),
        ],
      ),
      bottomNavigationBar: NavigationBar(
        selectedIndex: safeIndex,
        onDestinationSelected: (value) => setState(() => _index = value),
        backgroundColor: Colors.white,
        indicatorColor: CleverColors.brandGreenSoft,
        destinations: [
          for (final tab in tabs)
            NavigationDestination(
              icon: Icon(tab.icon),
              selectedIcon: Icon(tab.selectedIcon, color: CleverColors.brandGreen),
              label: tab.title,
            ),
        ],
      ),
    );
  }

  static Widget _todayTab(AppState state) => TodayScreen(state: state);
  static Widget _shiftTab(AppState state) => ShiftScreen(state: state);
  static Widget _lowStockTab(AppState state) => LowStockScreen(state: state);
  static Widget _debtsTab(AppState state) => DebtsScreen(state: state);
  static Widget _vouchersTab(AppState state) => VouchersScreen(state: state);
}

/// شعار كليفر في هيدر الشاشة — على مربع أبيض عشان يبان على الأخضر.
class _HeaderLogo extends StatelessWidget {
  const _HeaderLogo();

  @override
  Widget build(BuildContext context) {
    return const Padding(
      padding: EdgeInsets.symmetric(horizontal: 6, vertical: 9),
      child: CleverLogo(size: 26, onLightTile: true),
    );
  }
}

class _HomeTab {
  const _HomeTab({
    required this.title,
    required this.icon,
    required this.selectedIcon,
    required this.builder,
  });

  final String title;
  final IconData icon;
  final IconData selectedIcon;
  final Widget Function(AppState state) builder;
}


