import 'package:flutter/material.dart';

import '../theme/clever_theme.dart';

/// عنصر واحد في شريط التنقل السفلي.
class AppNavItem {
  const AppNavItem({
    required this.key,
    required this.label,
    required this.title,
    required this.icon,
    required this.selectedIcon,
  });

  /// معرّف الشاشة (بيستخدم في التنقل).
  final String key;

  /// النص القصير اللي يظهر تحت الأيقونة — سطر واحد دايمًا.
  final String label;

  /// الاسم الكامل — للـtooltip وفي شاشة «المزيد».
  final String title;

  final IconData icon;
  final IconData selectedIcon;
}

/// شريط تنقل سفلي بأربع عناصر أساسية كحد أقصى + «المزيد» للباقي.
///
/// الشريط القديم كان بيحط كل شاشات الدور في NavigationBar واحد (١٤ شاشة
/// لصاحب المحل)، فالنصوص كانت راكبة على بعضها ومقطوعة. القاعدة هنا:
/// ٤ عناصر + المزيد، وكل نص سطر واحد، والأيقونة فوق النص بمحاذاة واحدة.
class CleverNavBar extends StatelessWidget {
  const CleverNavBar({
    super.key,
    required this.primary,
    required this.selectedIndex,
    required this.onSelected,
    this.showMore = false,
    this.moreSelected = false,
  });

  final List<AppNavItem> primary;
  final int selectedIndex;
  final ValueChanged<int> onSelected;
  final bool showMore;
  final bool moreSelected;

  @override
  Widget build(BuildContext context) {
    final items = primary.take(4).toList();
    final moreIndex = items.length;

    return NavigationBar(
      height: kNavBarHeight,
      selectedIndex: moreSelected ? moreIndex : (selectedIndex < 0 ? 0 : selectedIndex),
      onDestinationSelected: onSelected,
      destinations: [
        for (final item in items)
          NavigationDestination(
            icon: Icon(item.icon),
            selectedIcon: Icon(item.selectedIcon),
            label: item.label,
            tooltip: item.title,
          ),
        if (showMore)
          const NavigationDestination(
            icon: Icon(Icons.grid_view_outlined),
            selectedIcon: Icon(Icons.grid_view),
            label: 'المزيد',
            tooltip: 'باقي الشاشات',
          ),
      ],
    );
  }
}

/// «المزيد»: شبكة كروت لباقي شاشات التطبيق.
///
/// كل كارت: أيقونة في مربع بلون الهوية + اسم الشاشة في سطر واحد،
/// ومساحة اللمس أكبر من ٤٨dp.
class CleverMoreGrid extends StatelessWidget {
  const CleverMoreGrid({super.key, required this.items, required this.onPick});

  final List<AppNavItem> items;
  final ValueChanged<String> onPick;

  @override
  Widget build(BuildContext context) {
    if (items.isEmpty) {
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
      itemCount: items.length,
      itemBuilder: (context, i) {
        final item = items[i];
        return Material(
          color: CleverColors.card,
          borderRadius: BorderRadius.circular(kRadius),
          child: InkWell(
            borderRadius: BorderRadius.circular(kRadius),
            onTap: () => onPick(item.key),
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
                    child: Icon(item.icon, color: CleverColors.brandGreen, size: 24),
                  ),
                  const Spacer(),
                  Text(
                    item.title,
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
