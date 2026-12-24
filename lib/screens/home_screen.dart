import 'package:flutter/material.dart';

import '../data/app_state.dart';
import '../theme/clever_theme.dart';
import 'debts_screen.dart';
import 'low_stock_screen.dart';
import 'sale_screen.dart';
import 'settings_screen.dart';
import 'shift_screen.dart';
import 'today_screen.dart';
import 'vouchers_screen.dart';

/// الشاشة الرئيسية: التابات بتتحدد بصلاحيات اللي داخل.
/// الكاشير بيشوف البيع وورديته، وصاحب المحل بيشوف النهاردة كمان.
///
/// لو الكاشير داخل وعنده وردية مفتوحة، التطبيق بيفتح على تاب الوردية
/// وبيلاقي فيها بياناته — مش شاشة فاضية ومش على النهاردة.
class HomeScreen extends StatefulWidget {
  const HomeScreen({super.key, required this.state});

  final AppState state;

  @override
  State<HomeScreen> createState() => _HomeScreenState();
}

class _HomeScreenState extends State<HomeScreen> {
  int _index = 0;
  bool _resolved = false;
  bool _shiftOpen = false;
  Key _saleKey = UniqueKey();

  @override
  void initState() {
    super.initState();
    _resolveStartTab();
  }

  List<_HomeTab> _tabsFor(AppState state) => [
        if (state.canSell)
          const _HomeTab(
            key: 'sale',
            title: 'بيع',
            icon: Icons.point_of_sale_outlined,
            selectedIcon: Icons.point_of_sale,
            builder: _saleTab,
          ),
        if (state.canUseShifts)
          const _HomeTab(
            key: 'shift',
            title: 'الوردية',
            icon: Icons.lock_outline,
            selectedIcon: Icons.lock_open,
            builder: _shiftTab,
          ),
        if (state.canSeeReports)
          const _HomeTab(
            key: 'today',
            title: 'النهاردة',
            icon: Icons.today_outlined,
            selectedIcon: Icons.today,
            builder: _todayTab,
          ),
        if (state.canSeeItems)
          const _HomeTab(
            key: 'lowstock',
            title: 'قرب يخلص',
            icon: Icons.inventory_2_outlined,
            selectedIcon: Icons.inventory_2,
            builder: _lowStockTab,
          ),
        if (state.canSeeDebts)
          const _HomeTab(
            key: 'debts',
            title: 'المديونيات',
            icon: Icons.account_balance_wallet_outlined,
            selectedIcon: Icons.account_balance_wallet,
            builder: _debtsTab,
          ),
        // السندات لصاحب المحل والمدير بس — الكاشير مبيشوفهاش.
        if (state.canUseVouchers)
          const _HomeTab(
            key: 'vouchers',
            title: 'السندات',
            icon: Icons.receipt_long_outlined,
            selectedIcon: Icons.receipt_long,
            builder: _vouchersTab,
          ),
      ];

  Future<bool> _hasOpenShift() async {
    if (!widget.state.canUseShifts) return false;
    try {
      final shift = await widget.state.repository.currentShiftSafe();
      // لازم الوردية تكون بتاعة اللي داخل — وردية حد تاني مش بتفتح له الشاشة.
      return widget.state.ownsShift(shift);
    } catch (_) {
      return false;
    }
  }

  /// أول شاشة بعد الدخول: لو فيه وردية مفتوحة نفتح عليها، وإلا أول تاب متاح.
  Future<void> _resolveStartTab() async {
    final open = await _hasOpenShift();
    final tabs = _tabsFor(widget.state);
    final shiftIndex = tabs.indexWhere((t) => t.key == 'shift');

    if (!mounted) return;

    setState(() {
      _shiftOpen = open;
      _index = (open && shiftIndex >= 0) ? shiftIndex : 0;
      _resolved = true;
    });
  }

  Future<void> _onDestinationSelected(int value) async {
    final tabs = _tabsFor(widget.state);
    if (value < 0 || value >= tabs.length) return;

    setState(() => _index = value);

    // رجع من تاب الوردية: لو الوردية اتفتحت أو اتقفلت، شاشة البيع تتبني من جديد
    // (السلة اللي في النص مش بتضيع لأنها بتتبني من جديد بس لما الوردية تتغير).
    if (tabs[value].key == 'shift') return;

    final open = await _hasOpenShift();
    if (!mounted || open == _shiftOpen) return;

    setState(() {
      _shiftOpen = open;
      _saleKey = UniqueKey();
    });
  }

  @override
  Widget build(BuildContext context) {
    final state = widget.state;

    // غير الأدمن/المدير مالوش شغل غير في ورديته: لو مفيش وردية مفتوحة باسمه،
    // التطبيق يفتح على شاشة الوردية بس لحد ما يفتحها. باقي التبويبات ترجع بعد كده.
    final lockedToShift = !state.isManagerOrAdmin && !_shiftOpen;
    final tabs = lockedToShift
        ? _tabsFor(state).where((t) => t.key == 'shift').toList()
        : _tabsFor(state);

    if (!_resolved) {
      return Scaffold(
        appBar: AppBar(title: const Text('كليفر')),
        body: const Center(child: CircularProgressIndicator(color: CleverColors.brandGreen)),
      );
    }

    if (tabs.isEmpty) {
      return Scaffold(
        appBar: AppBar(title: const Text('كليفر')),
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
        title: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text(tabs[safeIndex].title),
            Text(
              state.roleLabel.isEmpty ? state.displayName : '${state.displayName} — ${state.roleLabel}',
              style: const TextStyle(fontSize: 11, fontWeight: FontWeight.w400, color: Colors.white70),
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
          for (final tab in tabs)
            switch (tab.key) {
              'sale' => KeyedSubtree(key: _saleKey, child: tab.builder(state)),
              _ => tab.builder(state),
            },
        ],
      ),
      bottomNavigationBar: NavigationBar(
        selectedIndex: safeIndex,
        onDestinationSelected: _onDestinationSelected,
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

  static Widget _saleTab(AppState state) => SaleScreen(state: state);
  static Widget _shiftTab(AppState state) => ShiftScreen(state: state);
  static Widget _todayTab(AppState state) => TodayScreen(state: state);
  static Widget _lowStockTab(AppState state) => LowStockScreen(state: state);
  static Widget _debtsTab(AppState state) => DebtsScreen(state: state);
  static Widget _vouchersTab(AppState state) => VouchersScreen(state: state);
}

class _HomeTab {
  const _HomeTab({
    required this.key,
    required this.title,
    required this.icon,
    required this.selectedIcon,
    required this.builder,
  });

  final String key;
  final String title;
  final IconData icon;
  final IconData selectedIcon;
  final Widget Function(AppState state) builder;
}

