// معاينة بصرية للتصميم: بترسم شريط التنقل وشاشة «المزيد» على مقاس تليفون
// صغير (360×640dp) وتصدّرها صور PNG عشان تتراجع بالعين قبل أي تسليم.
//
// التشغيل (بيولّد الصور، مش بيتحقق منها):
//   flutter test preview --update-goldens
//
// الملف مش تحت test/ عشان مايتشغّلش مع اختبارات التطبيق العادية.
import 'dart:io';

import 'package:cleversys_mobile/theme/clever_theme.dart';
import 'package:cleversys_mobile/widgets/app_nav.dart';
import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_test/flutter_test.dart';

Future<void> _loadFont(String family, String path) async {
  final file = File(path);
  if (!file.existsSync()) return;
  final loader = FontLoader(family);
  loader.addFont(Future<ByteData>.value(ByteData.sublistView(file.readAsBytesSync())));
  await loader.load();
}

Future<void> _loadFonts() async {
  await _loadFont('Cairo', 'preview/fonts/Cairo.ttf');
  // خط أيقونات Material من الـSDK — من غيره الأيقونات بتطلع مربعات فاضية
  // في الصور، والمراجعة البصرية تبقى بلا قيمة.
  final root = Platform.environment['FLUTTER_ROOT'];
  if (root != null && root.isNotEmpty) {
    await _loadFont('MaterialIcons', '$root/bin/cache/artifacts/material_fonts/MaterialIcons-Regular.otf');
  }
}

ThemeData _previewTheme() {
  final base = cleverTheme();
  return base.copyWith(
    textTheme: base.textTheme.apply(fontFamily: 'Cairo'),
    primaryTextTheme: base.primaryTextTheme.apply(fontFamily: 'Cairo'),
    appBarTheme: base.appBarTheme.copyWith(
      titleTextStyle: base.appBarTheme.titleTextStyle?.copyWith(fontFamily: 'Cairo'),
    ),
    navigationBarTheme: base.navigationBarTheme.copyWith(
      labelTextStyle: WidgetStateProperty.resolveWith((states) {
        final selected = states.contains(WidgetState.selected);
        return TextStyle(
          fontFamily: 'Cairo',
          fontSize: 11,
          height: 1.3,
          fontWeight: selected ? FontWeight.w700 : FontWeight.w500,
          color: selected ? CleverColors.brandGreen : CleverColors.textMuted,
        );
      }),
    ),
  );
}

const _ownerItems = <AppNavItem>[
  AppNavItem(key: 'sale', label: 'بيع', title: 'بيع', icon: Icons.point_of_sale_outlined, selectedIcon: Icons.point_of_sale),
  AppNavItem(key: 'today', label: 'النهاردة', title: 'النهاردة', icon: Icons.today_outlined, selectedIcon: Icons.today),
  AppNavItem(key: 'shift', label: 'الوردية', title: 'تقرير الوردية', icon: Icons.receipt_long_outlined, selectedIcon: Icons.receipt_long),
  AppNavItem(key: 'stock', label: 'المخزون', title: 'حركة المخزون', icon: Icons.swap_vert_outlined, selectedIcon: Icons.swap_vert),
];

const _hiddenItems = <AppNavItem>[
  AppNavItem(key: 'expense', label: 'مصروف', title: 'مصروف', icon: Icons.payments_outlined, selectedIcon: Icons.payments),
  AppNavItem(key: 'vouchers', label: 'السندات', title: 'السندات', icon: Icons.receipt_outlined, selectedIcon: Icons.receipt),
  AppNavItem(key: 'purchase', label: 'استلام', title: 'استلام مشتريات', icon: Icons.add_business_outlined, selectedIcon: Icons.add_business),
  AppNavItem(key: 'stocktake', label: 'الجرد', title: 'الجرد', icon: Icons.fact_check_outlined, selectedIcon: Icons.fact_check),
  AppNavItem(key: 'transfers', label: 'تحويل', title: 'استلام تحويل', icon: Icons.local_shipping_outlined, selectedIcon: Icons.local_shipping),
  AppNavItem(key: 'expiry', label: 'الصلاحية', title: 'الصلاحية', icon: Icons.event_busy_outlined, selectedIcon: Icons.event_busy),
  AppNavItem(key: 'damage', label: 'تالف', title: 'تالف', icon: Icons.delete_outline, selectedIcon: Icons.delete),
  AppNavItem(key: 'lowstock', label: 'قرب يخلص', title: 'قرب يخلص', icon: Icons.inventory_2_outlined, selectedIcon: Icons.inventory_2),
  AppNavItem(key: 'debts', label: 'المديونيات', title: 'المديونيات', icon: Icons.account_balance_wallet_outlined, selectedIcon: Icons.account_balance_wallet),
  AppNavItem(key: 'installments', label: 'التقسيط', title: 'التقسيط', icon: Icons.event_repeat_outlined, selectedIcon: Icons.event_repeat),
  AppNavItem(key: 'live', label: 'مباشرة', title: 'مبيعات مباشرة', icon: Icons.bolt_outlined, selectedIcon: Icons.bolt),
  AppNavItem(key: 'notifications', label: 'الإشعارات', title: 'الإشعارات', icon: Icons.notifications_none, selectedIcon: Icons.notifications),
];

Widget _shell({
  required String title,
  required String subtitle,
  required Widget body,
  required Widget bottom,
}) {
  return MaterialApp(
    debugShowCheckedModeBanner: false,
    theme: _previewTheme(),
    home: Directionality(
      textDirection: TextDirection.rtl,
      child: Scaffold(
        appBar: AppBar(
          title: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            mainAxisSize: MainAxisSize.min,
            children: [
              Text(title, maxLines: 1, overflow: TextOverflow.ellipsis),
              Text(
                subtitle,
                maxLines: 1,
                overflow: TextOverflow.ellipsis,
                style: const TextStyle(fontSize: 11, fontWeight: FontWeight.w400, color: Colors.white70),
              ),
            ],
          ),
          actions: const [
            Padding(
              padding: EdgeInsets.symmetric(horizontal: kSpace8),
              child: Icon(Icons.settings_outlined),
            ),
          ],
        ),
        body: body,
        bottomNavigationBar: bottom,
      ),
    ),
  );
}

Widget _placeholderBody(String label) => ListView(
      padding: const EdgeInsets.all(kSpace16),
      children: [
        Container(
          padding: const EdgeInsets.all(kSpace16),
          decoration: BoxDecoration(
            color: CleverColors.card,
            borderRadius: BorderRadius.circular(kRadius),
          ),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text(label, style: const TextStyle(fontSize: 15, fontWeight: FontWeight.w700, color: CleverColors.ink)),
              const SizedBox(height: kSpace8),
              const Text(
                'ده شكل الشريط والعنوان على مقاس تليفون ٣٦٠ نقطة — النص سطر واحد والأيقونة فوقه بمحاذاة واحدة.',
                style: TextStyle(fontSize: 12, color: CleverColors.textMuted, height: 1.7),
              ),
            ],
          ),
        ),
        const SizedBox(height: kSpace12),
        for (var i = 0; i < 4; i++)
          Padding(
            padding: const EdgeInsets.only(bottom: kSpace12),
            child: Container(
              height: 56,
              padding: const EdgeInsets.symmetric(horizontal: kSpace16),
              decoration: BoxDecoration(
                color: CleverColors.card,
                borderRadius: BorderRadius.circular(kRadius),
                border: Border.all(color: CleverColors.line),
              ),
              child: Row(
                children: [
                  Container(
                    height: kTouchMin,
                    width: kTouchMin,
                    decoration: BoxDecoration(
                      color: CleverColors.brandGreenSoft,
                      borderRadius: BorderRadius.circular(kRadiusSm),
                    ),
                    child: const Icon(Icons.receipt_long_outlined, color: CleverColors.brandGreen, size: 22),
                  ),
                  const SizedBox(width: kSpace12),
                  const Expanded(
                    child: Text(
                      'فاتورة بيع رقم ١٠٢٤ — ٢٤٥٫٥٠ ج.م',
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                      style: TextStyle(fontSize: 13, color: CleverColors.text),
                    ),
                  ),
                ],
              ),
            ),
          ),
      ],
    );

void main() {
  setUpAll(_loadFonts);

  Future<void> pumpAt(WidgetTester tester, Widget widget) async {
    tester.view.physicalSize = const Size(720, 1280); // 360×640dp على شاشة 2x
    tester.view.devicePixelRatio = 2.0;
    addTearDown(tester.view.reset);
    await tester.pumpWidget(widget);
    await tester.pumpAndSettle();
  }

  testWidgets('شريط التنقل — صاحب المحل (٤ + المزيد)', (tester) async {
    await pumpAt(
      tester,
      _shell(
        title: 'بيع',
        subtitle: 'محمد ماهر — صاحب المحل',
        body: _placeholderBody('نقطة البيع'),
        bottom: CleverNavBar(
          primary: _ownerItems,
          selectedIndex: 0,
          onSelected: (_) {},
          showMore: true,
        ),
      ),
    );
    await expectLater(
      find.byType(MaterialApp),
      matchesGoldenFile('goldens/home_nav_owner_360.png'),
    );
  });

  testWidgets('شريط التنقل — الكاشير (٢ + المزيد)', (tester) async {
    await pumpAt(
      tester,
      _shell(
        title: 'بيع',
        subtitle: 'أحمد — كاشير',
        body: _placeholderBody('نقطة البيع'),
        bottom: CleverNavBar(
          primary: const [
            AppNavItem(key: 'sale', label: 'بيع', title: 'بيع', icon: Icons.point_of_sale_outlined, selectedIcon: Icons.point_of_sale),
            AppNavItem(key: 'expense', label: 'مصروف', title: 'مصروف', icon: Icons.payments_outlined, selectedIcon: Icons.payments),
          ],
          selectedIndex: 0,
          onSelected: (_) {},
          showMore: true,
        ),
      ),
    );
    await expectLater(
      find.byType(MaterialApp),
      matchesGoldenFile('goldens/home_nav_cashier_360.png'),
    );
  });

  testWidgets('شاشة المزيد', (tester) async {
    await pumpAt(
      tester,
      _shell(
        title: 'المزيد',
        subtitle: 'محمد ماهر — صاحب المحل',
        body: CleverMoreGrid(items: _hiddenItems, onPick: (_) {}),
        bottom: CleverNavBar(
          primary: _ownerItems,
          selectedIndex: 0,
          onSelected: (_) {},
          showMore: true,
          moreSelected: true,
        ),
      ),
    );
    await expectLater(
      find.byType(MaterialApp),
      matchesGoldenFile('goldens/more_grid_360.png'),
    );
  });
}
