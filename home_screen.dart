import 'package:flutter/material.dart';

import '../data/app_state.dart';
import '../theme/clever_theme.dart';
import 'debts_screen.dart';
import 'low_stock_screen.dart';
import 'settings_screen.dart';
import 'today_screen.dart';

class HomeScreen extends StatefulWidget {
  const HomeScreen({super.key, required this.state, this.isAdmin = false});

  final AppState state;

  /// الأدمن بس هو اللي بيشوف المديونيات. غير الأدمن بيع بس في ورديته.
  final bool isAdmin;

  @override
  State<HomeScreen> createState() => _HomeScreenState();
}

class _HomeScreenState extends State<HomeScreen> {
  int _index = 0;

  @override
  Widget build(BuildContext context) {
    final tabs = [
      TodayScreen(state: widget.state),
      LowStockScreen(state: widget.state),
      if (widget.isAdmin) DebtsScreen(state: widget.state),
    ];

    return Scaffold(
      appBar: AppBar(
        title: Text(
          switch (_index) {
            0 => 'النهاردة',
            1 => 'قرب يخلص',
            _ => 'المديونيات',
          },
        ),
        actions: [
          IconButton(
            tooltip: 'الإعدادات',
            icon: const Icon(Icons.settings_outlined),
            onPressed: () async {
              await Navigator.of(context).push(
                MaterialPageRoute(builder: (_) => SettingsScreen(state: widget.state)),
              );
              if (mounted) setState(() {});
            },
          ),
        ],
      ),
      body: IndexedStack(index: _index, children: tabs),
      bottomNavigationBar: NavigationBar(
        selectedIndex: _index,
        onDestinationSelected: (value) => setState(() => _index = value),
        backgroundColor: Colors.white,
        indicatorColor: CleverColors.brandGreenSoft,
        destinations: [
          const NavigationDestination(
            icon: Icon(Icons.today_outlined),
            selectedIcon: Icon(Icons.today, color: CleverColors.brandGreen),
            label: 'النهاردة',
          ),
          const NavigationDestination(
            icon: Icon(Icons.inventory_2_outlined),
            selectedIcon: Icon(Icons.inventory_2, color: CleverColors.brandGreen),
            label: 'قرب يخلص',
          ),
          if (widget.isAdmin)
            const NavigationDestination(
              icon: Icon(Icons.account_balance_wallet_outlined),
              selectedIcon: Icon(Icons.account_balance_wallet, color: CleverColors.brandGreen),
              label: 'المديونيات',
            ),
        ],
      ),
    );
  }
}
