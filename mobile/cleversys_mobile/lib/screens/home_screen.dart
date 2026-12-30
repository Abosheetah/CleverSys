import 'dart:async';

import 'package:flutter/material.dart';

import '../data/app_state.dart';
import '../theme/clever_theme.dart';
import '../widgets/shift_notice.dart';
import 'debts_screen.dart';
import 'low_stock_screen.dart';
import 'sale_screen.dart';
import 'settings_screen.dart';
import 'shift_report_screen.dart';
import 'today_screen.dart';
import 'vouchers_screen.dart';
import 'expense_screen.dart';
import 'installments_screen.dart';
import 'live_sales_screen.dart';
import 'stock_movements_screen.dart';
import 'damage_screen.dart';
import 'expiry_screen.dart';
import 'transfers_screen.dart';
import 'stocktake_screen.dart';
import 'purchase_receive_screen.dart';
import 'notifications_screen.dart';

/// الشاشة الرئيسية: التابات بتتحدد بصلاحيات اللي داخل.
/// الكاشير بيشوف البيع وورديته، وصاحب المحل بيشوف النهاردة كمان.
///
/// تاب الوردية بقى «تقرير الوردية» للقراءة بس، ولصاحب المحل والمدير فقط.
/// الكاشير مالوش أي شاشة ولا بيانات عن الوردية — غير رسالة المنع لما الوردية
/// المفتوحة مش بتاعته أو لما مفيش وردية مفتوحة باسمه.
class HomeScreen extends StatefulWidget {
  const HomeScreen({super.key, required this.state});

  final AppState state;

  @override
  State<HomeScreen> createState() => _HomeScreenState();
}

class _HomeScreenState extends State<HomeScreen> {
  int _index = 0;
  bool _resolved = false;

  /// لما المستخدم يفتح «المزيد» بنعرض شاشة التابات الباقية بدل تاب عادي.
  bool _more = false;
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
            primary: true,
            icon: Icons.point_of_sale_outlined,
            selectedIcon: Icons.point_of_sale,
            builder: _saleTab,
          ),
        // تقرير الوردية: عرض ورصيد للقراءة بس — لصاحب المحل والمدير.
        // مفيش أي أمر فتح أو قفل وردية جوه التطبيق.
        if (state.isManagerOrAdmin)
          const _HomeTab(
            key: 'shift',
            title: 'تقرير الوردية',
            shortTitle: 'الوردية',
            primary: true,
            icon: Icons.receipt_long_outlined,
            selectedIcon: Icons.receipt_long,
            builder: _shiftReportTab,
          ),
        if (state.canSeeReports)
          const _HomeTab(
            key: 'today',
            title: 'النهاردة',
            primary: true,
            icon: Icons.today_outlined,
            selectedIcon: Icons.today,
            builder: _todayTab,
          ),
        // مبيعات مباشرة: صاحب المحل يشوف البيعة وهي بتحصل.
        if (state.canSeeReports)
          const _HomeTab(
            key: 'live',
            title: 'مبيعات مباشرة',
            icon: Icons.bolt_outlined,
            selectedIcon: Icons.bolt,
            builder: _liveTab,
          ),
        // الإشعارات: قايمة التنبيهات وإعدادات كل نوع.
        if (state.canSeeReports)
          const _HomeTab(
            key: 'notifications',
            title: 'الإشعارات',
            icon: Icons.notifications_none,
            selectedIcon: Icons.notifications,
            builder: _notificationsTab,
          ),
        // استلام مشتريات: اللي وصل غير اللي اتطلب — تعديل الكميات والأسعار.
        if (state.canSeeItems)
          const _HomeTab(
            key: 'purchase',
            title: 'استلام مشتريات',
            icon: Icons.add_business_outlined,
            selectedIcon: Icons.add_business,
            builder: _purchaseTab,
          ),
        // الجرد الأعمى: عدّ بالباركود واعتماد المالك.
        if (state.canSeeItems)
          const _HomeTab(
            key: 'stocktake',
            title: 'الجرد',
            icon: Icons.fact_check_outlined,
            selectedIcon: Icons.fact_check,
            builder: _stocktakeTab,
          ),
        // استلام تحويل مخزن: الأصناف اللي وصلت من فرع تاني.
        if (state.canSeeItems)
          const _HomeTab(
            key: 'transfers',
            title: 'استلام تحويل',
            icon: Icons.local_shipping_outlined,
            selectedIcon: Icons.local_shipping,
            builder: _transfersTab,
          ),
        // الصلاحية: الأصناف اللي قربت تنتهي وتعديل تواريخها.
        if (state.canSeeItems)
          const _HomeTab(
            key: 'expiry',
            title: 'الصلاحية',
            icon: Icons.event_busy_outlined,
            selectedIcon: Icons.event_busy,
            builder: _expiryTab,
          ),
        // تالف: تسجيل البضاعة التالفة بسببها من الموبايل.
        if (state.canSeeItems)
          const _HomeTab(
            key: 'damage',
            title: 'تالف',
            icon: Icons.delete_outline,
            selectedIcon: Icons.delete,
            builder: _damageTab,
          ),
        // حركة المخزون: قراءة بس — إيه اللي دخل وطلع.
        if (state.canSeeItems)
          const _HomeTab(
            key: 'stock',
            title: 'حركة المخزون',
            shortTitle: 'المخزون',
            primary: true,
            icon: Icons.swap_vert_outlined,
            selectedIcon: Icons.swap_vert,
            builder: _stockTab,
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
        // التقسيط: خطط الأقساط وتسجيل دفعة قسط من الموبايل.
        if (state.canUseInstallments)
          const _HomeTab(
            key: 'installments',
            title: 'التقسيط',
            icon: Icons.event_repeat_outlined,
            selectedIcon: Icons.event_repeat,
            builder: _installmentsTab,
          ),
        // مصروف: الكاشير بحد ٥٠٠ جنيه، وصاحب المحل والمدير من غير حد.
        if (state.canUseExpenses)
          const _HomeTab(
            key: 'expense',
            title: 'مصروف',
            primary: true,
            icon: Icons.payments_outlined,
            selectedIcon: Icons.payments,
            builder: _expenseTab,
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
      final shift = await widget.state.repository.activeShiftSafe();
      // لازم الوردية تكون بتاعة اللي داخل — وردية حد تاني مش بتفتح له الشاشة.
      return widget.state.ownsShift(shift);
    } catch (_) {
      return false;
    }
  }

  /// أول شاشة بعد الدخول: أول تاب متاح. الوردية بتتفتح من البرنامج على
  /// الكمبيوتر، فمفيش تاب وردية يتفتح عليه.
  Future<void> _resolveStartTab() async {
    final open = await _hasOpenShift();

    if (!mounted) return;

    setState(() {
      _shiftOpen = open;
      _index = 0;
      _resolved = true;
    });
  }

  /// إعادة فحص الوردية بعد ما تتفتح أو تتقفل من البرنامج على الكمبيوتر.
  Future<void> _recheckShift() async {
    final open = await _hasOpenShift();
    if (!mounted) return;
    setState(() {
      _shiftOpen = open;
      _saleKey = UniqueKey();
    });
  }

  /// التابات اللي بتنزل الشريط السفلي: ٤ أساسية كحد أقصى.
  List<_HomeTab> _primaryTabs(List<_HomeTab> tabs) {
    final primary = tabs.where((t) => t.primary).take(4).toList();
    return primary.isNotEmpty ? primary : tabs.take(4).toList();
  }

  /// الباقي اللي بيتجمع تحت «المزيد».
  List<_HomeTab> _hiddenTabs(List<_HomeTab> tabs) {
    final primary = _primaryTabs(tabs);
    return tabs.where((t) => !primary.contains(t)).toList();
  }

  void _openTab(String key) {
    final tabs = _tabsFor(widget.state);
    final i = tabs.indexWhere((t) => t.key == key);
    if (i < 0) return;
    setState(() {
      _more = false;
      _index = i;
    });
    unawaited(_refreshShiftAfterTabChange(tabs[i]));
  }

  Future<void> _refreshShiftAfterTabChange(_HomeTab tab) async {
    if (tab.key == 'shift') return;
    final open = await _hasOpenShift();
    if (!mounted || open == _shiftOpen) return;
    setState(() {
      _shiftOpen = open;
      _saleKey = UniqueKey();
    });
  }

  Future<void> _onDestinationSelected(int value) async {
    final tabs = _tabsFor(widget.state);
    final primary = _primaryTabs(tabs);
    final hidden = _hiddenTabs(tabs);

    // آخر عنصر في الشريط = «المزيد» لما يبقى فيه تابات مخفية.
    if (hidden.isNotEmpty && value == primary.length) {
      setState(() => _more = true);
      return;
    }

    if (value < 0 || value >= primary.length) return;
    setState(() {
      _more = false;
      _index = tabs.indexOf(primary[value]);
    });
    await _refreshShiftAfterTabChange(primary[value]);
  }

  @override
  Widget build(BuildContext context) {
    final state = widget.state;

    final tabs = _tabsFor(state);

    if (!_resolved) {
      return Scaffold(
        appBar: AppBar(title: const Text('كليفر')),
        body: const Center(child: CircularProgressIndicator(color: CleverColors.brandGreen)),
      );
    }

    // غير الأدمن/المدير مالوش شغل غير في ورديته: لو مفيش وردية مفتوحة باسمه،
    // التطبيق يقفل برسالة إن الوردية بتتفتح من البرنامج على الكمبيوتر.
    if (!state.isManagerOrAdmin && !_shiftOpen) {
      return Scaffold(
        body: ShiftNotice(
          title: 'مفيش وردية مفتوحة باسمك',
          message: 'فتح الوردية وقفلها بيحصل من برنامج كليفر على الكمبيوتر بس.\n'
              'اطلب من صاحب المحل يفتح ورديتك من هناك، وبعدها اضغط «تحديث».',
          onRefresh: _recheckShift,
          onLogout: state.logout,
        ),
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

    final primary = _primaryTabs(tabs);
    final hidden = _hiddenTabs(tabs);
    final safeIndex = _index < tabs.length ? _index : tabs.length - 1;
    final currentTab = tabs[safeIndex];
    final selectedPrimary = _more ? primary.length : primary.indexWhere((t) => t.key == currentTab.key);

    return Scaffold(
      appBar: AppBar(
        title: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          mainAxisSize: MainAxisSize.min,
          children: [
            Text(
              _more ? 'المزيد' : currentTab.title,
              maxLines: 1,
              overflow: TextOverflow.ellipsis,
            ),
            Text(
              state.roleLabel.isEmpty ? state.displayName : '${state.displayName} — ${state.roleLabel}',
              maxLines: 1,
              overflow: TextOverflow.ellipsis,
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
      body: _more
          ? _MoreScreen(tabs: hidden, onPick: _openTab)
          : IndexedStack(
              index: safeIndex,
              children: [
                for (final tab in tabs)
                  switch (tab.key) {
                    'sale' => KeyedSubtree(key: _saleKey, child: tab.builder(state)),
                    _ => tab.builder(state),
                  },
              ],
            ),
      // شريط التنقل: ٤ تابات أساسية كحد أقصى + «المزيد» للباقي.
      // كل نص سطر واحد وأيقونة فوقه، ومساحة اللمس ٤٨dp على الأقل.
      bottomNavigationBar: NavigationBar(
        selectedIndex: selectedPrimary < 0 ? 0 : selectedPrimary,
        onDestinationSelected: _onDestinationSelected,
        destinations: [
          for (final tab in primary)
            NavigationDestination(
              icon: Icon(tab.icon),
              selectedIcon: Icon(tab.selectedIcon),
              label: tab.barLabel,
              tooltip: tab.title,
            ),
          if (hidden.isNotEmpty)
            const NavigationDestination(
              icon: Icon(Icons.grid_view_outlined),
              selectedIcon: Icon(Icons.grid_view),
              label: 'المزيد',
              tooltip: 'باقي الشاشات',
            ),
        ],
      ),
    );
  }

  static Widget _saleTab(AppState state) => SaleScreen(state: state);
  static Widget _shiftReportTab(AppState state) => ShiftReportScreen(state: state);
  static Widget _todayTab(AppState state) => TodayScreen(state: state);
  static Widget _liveTab(AppState state) => LiveSalesScreen(state: state);
  static Widget _stockTab(AppState state) => StockMovementsScreen(state: state);
  static Widget _damageTab(AppState state) => DamageScreen(state: state);
  static Widget _expiryTab(AppState state) => ExpiryScreen(state: state);
  static Widget _transfersTab(AppState state) => TransfersScreen(state: state);
  static Widget _stocktakeTab(AppState state) => StocktakeScreen(state: state);
  static Widget _purchaseTab(AppState state) => PurchaseReceiveScreen(state: state);
  static Widget _notificationsTab(AppState state) => NotificationsScreen(state: state);
  static Widget _lowStockTab(AppState state) => LowStockScreen(state: state);
  static Widget _debtsTab(AppState state) => DebtsScreen(state: state);
  static Widget _vouchersTab(AppState state) => VouchersScreen(state: state);

  static Widget _expenseTab(AppState state) => ExpenseScreen(state: state);

  static Widget _installmentsTab(AppState state) => InstallmentsScreen(state: state);
}

class _HomeTab {
  const _HomeTab({
    required this.key,
    required this.title,
    required this.icon,
    required this.selectedIcon,
    required this.builder,
    this.shortTitle,
    this.primary = false,
  });

  final String key;
  final String title;

  /// النص اللي يظهر في شريط التنقل السفلي — قصير وبسطر واحد.
  final String? shortTitle;

  /// التابات الأساسية بس هي اللي بتنزل الشريط السفلي (٤ كحد أقصى)،
  /// والباقي بيتجمع تحت «المزيد».
  final bool primary;

  final IconData icon;
  final IconData selectedIcon;
  final Widget Function(AppState state) builder;

  String get barLabel => shortTitle ?? title;
}

/// «المزيد»: باقي شاشات التطبيق اللي مش في الشريط السفلي — كروت واضحة،
/// اسم الشاشة سطر واحد، ومساحة لمس مريحة.
class _MoreScreen extends StatelessWidget {
  const _MoreScreen({required this.tabs, required this.onPick});

  final List<_HomeTab> tabs;
  final void Function(String key) onPick;

  @override
  Widget build(BuildContext context) {
    if (tabs.isEmpty) {
      return const Center(
        child: Padding(
          padding: EdgeInsets.all(kSpace24),
          child: Text(
            'مفيش شاشات تانية متاحة لحسابك.',
            textAlign: TextAlign.center,
            style: TextStyle(fontSize: 14, color: CleverColors.textMuted, height: 1.7),
          ),
        ),
      );
    }

    return GridView.builder(
      padding: const EdgeInsets.all(kSpace16),
      gridDelegate: const SliverGridDelegateWithFixedCrossAxisCount(
        crossAxisCount: 2,
        mainAxisSpacing: kSpace12,
        crossAxisSpacing: kSpace12,
        mainAxisExtent: 108,
      ),
      itemCount: tabs.length,
      itemBuilder: (context, i) {
        final tab = tabs[i];
        return Material(
          color: CleverColors.card,
          borderRadius: BorderRadius.circular(kRadius),
          child: InkWell(
            borderRadius: BorderRadius.circular(kRadius),
            onTap: () => onPick(tab.key),
            child: Padding(
              padding: const EdgeInsets.all(kSpace12),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Container(
                    height: kTouchMin,
                    width: kTouchMin,
                    decoration: BoxDecoration(
                      color: CleverColors.brandGreenSoft,
                      borderRadius: BorderRadius.circular(kRadiusSm),
                    ),
                    child: Icon(tab.icon, color: CleverColors.brandGreen, size: 24),
                  ),
                  const Spacer(),
                  Text(
                    tab.title,
                    maxLines: 1,
                    overflow: TextOverflow.ellipsis,
                    style: const TextStyle(
                      fontSize: 13,
                      fontWeight: FontWeight.w600,
                      color: CleverColors.ink,
                    ),
                  ),
                ],
              ),
            ),
          ),
        );
      },
    );
  }
}
