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
import 'package:cleversys_mobile/widgets/share_card.dart';
import 'package:cleversys_mobile/widgets/ui.dart';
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
    // الأزرار بتاخد ستايلها من الثيم مباشرة، فمحتاجة الخط بالاسم وإلا تطلع مربعات.
    filledButtonTheme: FilledButtonThemeData(
      style: FilledButton.styleFrom(
        textStyle: const TextStyle(fontFamily: 'Cairo', fontSize: 15, fontWeight: FontWeight.w700),
      ),
    ),
    outlinedButtonTheme: OutlinedButtonThemeData(
      style: OutlinedButton.styleFrom(
        textStyle: const TextStyle(fontFamily: 'Cairo', fontSize: 14, fontWeight: FontWeight.w600),
      ),
    ),
    inputDecorationTheme: base.inputDecorationTheme.copyWith(
      labelStyle: const TextStyle(fontFamily: 'Cairo', fontSize: 13, color: CleverColors.textMuted),
      hintStyle: const TextStyle(fontFamily: 'Cairo', fontSize: 13, color: CleverColors.textMuted),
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

Widget _metricsScenario() => ListView(
      padding: const EdgeInsets.all(kSpace16),
      children: [
        Row(
          children: [
            Expanded(child: MetricCard(title: 'مبيعات النهاردة', value: '12,450.75', icon: Icons.point_of_sale_outlined)),
            const SizedBox(width: kSpace12),
            Expanded(child: MetricCard(title: 'مصاريف النهاردة', value: '1,230.00', icon: Icons.payments_outlined, accent: CleverColors.brandOrange)),
          ],
        ),
        const SizedBox(height: kSpace12),
        Row(
          children: [
            Expanded(child: MetricCard(title: 'مديونيات العملاء', value: '84,300.00', icon: Icons.account_balance_wallet_outlined)),
            const SizedBox(width: kSpace12),
            Expanded(child: MetricCard(title: 'الخزنة', value: '5,890.25', icon: Icons.savings_outlined)),
          ],
        ),
        const SizedBox(height: kSpace16),
        CleverCard(
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              const Text('أرصدة وكشف حساب', style: TextStyle(fontSize: 14, fontWeight: FontWeight.w700, color: CleverColors.ink)),
              const SizedBox(height: kSpace8),
              for (final name in const [
                'شركة النور لتجارة المواد الغذائية بالجملة',
                'مؤسسة الأمانة للتوريدات العمومية',
                'مورد الألبان والأجبان — فرع العريش',
              ])
                Padding(
                  padding: const EdgeInsets.symmetric(vertical: kSpace8),
                  child: Row(
                    children: [
                      Container(
                        height: kTouchMin,
                        width: kTouchMin,
                        decoration: BoxDecoration(
                          color: CleverColors.brandGreenSoft,
                          borderRadius: BorderRadius.circular(kRadiusSm),
                        ),
                        child: const Icon(Icons.storefront_outlined, color: CleverColors.brandGreen, size: 22),
                      ),
                      const SizedBox(width: kSpace12),
                      Expanded(
                        child: Text(
                          name,
                          maxLines: 1,
                          overflow: TextOverflow.ellipsis,
                          style: const TextStyle(fontSize: 13, color: CleverColors.text),
                        ),
                      ),
                      const SizedBox(width: kSpace8),
                      const Text('12,400.00', style: TextStyle(fontSize: 13, fontWeight: FontWeight.w700, color: CleverColors.ink)),
                    ],
                  ),
                ),
            ],
          ),
        ),
      ],
    );

Widget _formScenario() => ListView(
      padding: const EdgeInsets.all(kSpace16),
      children: [
        CleverCard(
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              const Text('استلام مشتريات', style: TextStyle(fontSize: 15, fontWeight: FontWeight.w700, color: CleverColors.ink)),
              const SizedBox(height: kSpace12),
              Container(
                height: kTouchMin,
                padding: const EdgeInsets.symmetric(horizontal: kSpace12),
                decoration: BoxDecoration(
                  color: CleverColors.sand2,
                  borderRadius: BorderRadius.circular(kRadiusXs),
                  border: Border.all(color: CleverColors.line),
                ),
                child: const Row(
                  children: [
                    Icon(Icons.local_shipping_outlined, size: 20, color: CleverColors.brandGreen),
                    SizedBox(width: kSpace8),
                    Expanded(child: Text('شركة النور لتجارة المواد الغذائية', maxLines: 1, overflow: TextOverflow.ellipsis, style: TextStyle(fontSize: 13))),
                    Icon(Icons.chevron_left, size: 20, color: CleverColors.textMuted),
                  ],
                ),
              ),
              const SizedBox(height: kSpace12),
              const TextField(
                decoration: InputDecoration(
                  labelText: 'ابحث عن الصنف الواصل',
                  prefixIcon: Icon(Icons.search),
                ),
              ),
              const SizedBox(height: kSpace12),
              Row(
                children: [
                  Expanded(
                    child: Container(
                      height: kTouchMin,
                      alignment: Alignment.center,
                      decoration: BoxDecoration(
                        color: CleverColors.brandGreen,
                        borderRadius: BorderRadius.circular(kRadiusXs),
                      ),
                      child: const Text('كاش', style: TextStyle(color: Colors.white, fontWeight: FontWeight.w700)),
                    ),
                  ),
                  const SizedBox(width: kSpace8),
                  Expanded(
                    child: Container(
                      height: kTouchMin,
                      alignment: Alignment.center,
                      decoration: BoxDecoration(
                        color: CleverColors.card,
                        borderRadius: BorderRadius.circular(kRadiusXs),
                        border: Border.all(color: CleverColors.line),
                      ),
                      child: const Text('آجل', style: TextStyle(color: CleverColors.text)),
                    ),
                  ),
                ],
              ),
              const SizedBox(height: kSpace12),
              const TextField(
                decoration: InputDecoration(labelText: 'المدفوع للمورد'),
                keyboardType: TextInputType.number,
              ),
              const SizedBox(height: kSpace12),
              const TextField(
                decoration: InputDecoration(labelText: 'ملاحظات (اختياري)'),
              ),
              const SizedBox(height: kSpace16),
              Row(
                children: [
                  const Expanded(
                    child: Text('الإجمالي', style: TextStyle(fontSize: 14, fontWeight: FontWeight.w700, color: CleverColors.ink)),
                  ),
                  const Text('2,340.00 ج.م.', style: TextStyle(fontSize: 16, fontWeight: FontWeight.w800, color: CleverColors.brandGreen)),
                ],
              ),
              const SizedBox(height: kSpace12),
              SizedBox(
                height: kTouchMin,
                width: double.infinity,
                child: FilledButton(
                  onPressed: () {},
                  child: const Text('حفظ الاستلام'),
                ),
              ),
            ],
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

  testWidgets('بطاقات الأرقام والقوايم', (tester) async {
    await pumpAt(
      tester,
      _shell(
        title: 'النهاردة',
        subtitle: 'محمد ماهر — صاحب المحل',
        body: _metricsScenario(),
        bottom: CleverNavBar(primary: _ownerItems, selectedIndex: 1, onSelected: (_) {}, showMore: true),
      ),
    );
    await expectLater(find.byType(MaterialApp), matchesGoldenFile('goldens/today_metrics_360.png'));
  });

  testWidgets('نموذج إدخال (استلام مشتريات)', (tester) async {
    await pumpAt(
      tester,
      _shell(
        title: 'استلام مشتريات',
        subtitle: 'محمد ماهر — صاحب المحل',
        body: _formScenario(),
        bottom: CleverNavBar(primary: _ownerItems, selectedIndex: 0, onSelected: (_) {}, showMore: true),
      ),
    );
    await expectLater(find.byType(MaterialApp), matchesGoldenFile('goldens/form_purchase_360.png'));
  });

  Future<void> pumpCard(WidgetTester tester, Widget card) async {
    tester.view.physicalSize = const Size(1640, 2600); // 820×1300dp على شاشة 2x
    tester.view.devicePixelRatio = 2.0;
    addTearDown(tester.view.reset);
    await tester.pumpWidget(
      MaterialApp(
        debugShowCheckedModeBanner: false,
        theme: _previewTheme(),
        home: Scaffold(
          backgroundColor: Colors.white,
          body: SingleChildScrollView(child: card),
        ),
      ),
    );
    await tester.pumpAndSettle();
  }

  testWidgets('كارت مشاركة الإيصال كصورة', (tester) async {
    await pumpCard(
      tester,
      ShareCard(
        title: 'إيصال بيع',
        subtitle: 'فاتورة رقم: SAL-10244',
        // نفس اللي شاشة الإيصال بتعمله: التاريخ معزول عن اتجاه النص العربي
        meta: <String>[
          'التاريخ: ${ShareCard.isolate('2026-12-30 18:42')}',
          'العميل: سوبر ماركت الأمانة',
          'المخزن: المخزن الرئيسي',
        ],
        columns: const <String>['الصنف', 'الكمية', 'السعر', 'الإجمالي'],
        rowFlex: const <int>[4, 2, 2, 2],
        rows: const <List<String>>[
          <String>['لبن جهينة كامل الدسم ١ لتر', '4 علبة', '24.50', '98.00'],
          <String>['أرز مصري فاخر ٥ كيلو', '1 كيس', '185.00', '185.00'],
          <String>['سكر ناعم ١ كيلو', '1 كيس', '29.50', '29.50'],
        ],
        totals: const <MapEntry<String, String>>[
          MapEntry<String, String>('الإجمالي', '312.50 ج.م.'),
          MapEntry<String, String>('الخصم', '10.00 ج.م.'),
          MapEntry<String, String>('المدفوع', '302.50 ج.م.'),
          MapEntry<String, String>('المتبقي', '0.00 ج.م.'),
        ],
        footer: 'شكرًا لتعاملكم مع كليفر',
      ),
    );
    await expectLater(find.byType(ShareCard), matchesGoldenFile('goldens/share_receipt.png'));
  });

  testWidgets('كارت مشاركة تقرير الوردية كصورة', (tester) async {
    await pumpCard(
      tester,
      ShareCard(
        title: 'تقرير وردية',
        subtitle: 'الكاشير: أحمد سعيد',
        meta: <String>[
          'فتح الوردية: ${ShareCard.isolate('2026-12-30 09:00')}',
          'عدد الحركات: 42',
        ],
        totals: const <MapEntry<String, String>>[
          MapEntry<String, String>('الرصيد الافتتاحي', '1,500.00 ج.م.'),
          MapEntry<String, String>('وارد', '18,320.50 ج.م.'),
          MapEntry<String, String>('صادر', '9,780.25 ج.م.'),
          MapEntry<String, String>('النقد المتوقع', '10,040.25 ج.م.'),
        ],
        footer: 'كليفر — تقرير من تطبيق الموبايل',
      ),
    );
    await expectLater(find.byType(ShareCard), matchesGoldenFile('goldens/share_shift.png'));
  });

  testWidgets('كارت مشاركة كشف حساب مورد', (tester) async {
    await pumpCard(
      tester,
      ShareCard(
        title: 'كشف حساب مورد',
        subtitle: 'شركة النور للتوريدات',
        meta: <String>[
          'رصيد افتتاحي: ${ShareCard.isolate('12,450.00')} ج.م.',
          'الرصيد الحالي: ${ShareCard.isolate('20,990.25')} ج.م.',
          'عدد الحركات: 7',
        ],
        columns: const <String>['الحركة', 'مدين', 'دائن', 'الرصيد'],
        rowFlex: const <int>[6, 2, 2, 2],
        rows: <List<String>>[
          <String>['${ShareCard.isolate('2026-12-01')} · PUR-4410\nشراء أصناف — دفعة كاش', '3,150.00', '—', '10,540.00'],
          <String>['${ShareCard.isolate('2026-12-03')} · PAY-118\nسداد نقدي للمورد', '—', '2,000.00', '12,540.00'],
        ],
        totals: <MapEntry<String, String>>[
          MapEntry<String, String>('الرصيد الافتتاحي', '12,450.00 ج.م.'),
          MapEntry<String, String>('الرصيد الحالي', '20,990.25 ج.م.'),
        ],
        footer: 'كليفر — كشف حساب من تطبيق الموبايل',
        pageInfo: 'صفحة 1 من 2',
      ),
    );
    await expectLater(find.byType(ShareCard), matchesGoldenFile('goldens/share_supplier_statement.png'));
  });

  testWidgets('كارت مشاركة تقرير الخزنة', (tester) async {
    await pumpCard(
      tester,
      ShareCard(
        title: 'تقرير الخزنة',
        meta: <String>[
          'رصيد افتتاحي: ${ShareCard.isolate('12,450.00')} ج.م.',
          'وارد: ${ShareCard.isolate('18,320.50')} ج.م.',
          'صادر: ${ShareCard.isolate('9,780.25')} ج.م.',
          'الرصيد الحالي: ${ShareCard.isolate('20,990.25')} ج.م.',
        ],
        columns: const <String>['الحركة', 'وارد', 'صادر', 'الرصيد'],
        rowFlex: const <int>[6, 2, 2, 2],
        rows: <List<String>>[
          <String>['${ShareCard.isolate('2026-12-01')} · SAL-10231\nفاتورة بيع كاش', '1,240.00', '—', '13,690.00'],
          <String>['${ShareCard.isolate('2026-12-01')} · PUR-4410\nشراء أصناف — دفعة كاش', '—', '3,150.00', '10,540.00'],
        ],
        totals: <MapEntry<String, String>>[
          MapEntry<String, String>('إجمالي الوارد', '18,320.50 ج.م.'),
          MapEntry<String, String>('إجمالي الصادر', '9,780.25 ج.م.'),
          MapEntry<String, String>('الرصيد الختامي', '20,990.25 ج.م.'),
        ],
        footer: 'كليفر — تقرير من تطبيق الموبايل',
      ),
    );
    await expectLater(find.byType(ShareCard), matchesGoldenFile('goldens/share_treasury.png'));
  });

  testWidgets('كارت مشاركة ملخص اليوم', (tester) async {
    await pumpCard(
      tester,
      ShareCard(
        title: 'ملخص اليوم',
        meta: const <String>['كليفر — ملخص من تطبيق الموبايل'],
        totals: const <MapEntry<String, String>>[
          MapEntry<String, String>('مبيعات النهاردة (12 فاتورة)', '4,820.50 ج.م.'),
          MapEntry<String, String>('مبيعات الشهر (208 فاتورة)', '96,410.00 ج.م.'),
          MapEntry<String, String>('مصاريف النهاردة', '640.25 ج.م.'),
          MapEntry<String, String>('مديونيات العملاء', '58,120.00 ج.م.'),
          MapEntry<String, String>('أصناف ناقصة', '7'),
        ],
        footer: 'شكرًا لتعاملكم مع كليفر',
      ),
    );
    await expectLater(find.byType(ShareCard), matchesGoldenFile('goldens/share_today.png'));
  });

  testWidgets('كارت مشاركة المديونيات', (tester) async {
    await pumpCard(
      tester,
      ShareCard(
        title: 'مديونيات العملاء',
        meta: <String>[
          'إجمالي المديونيات: ${ShareCard.isolate('58,120.00')} ج.م.',
          'عدد العملاء: 3',
        ],
        columns: const <String>['العميل', 'الموبايل', 'المديونية', 'حد الائتمان'],
        rowFlex: const <int>[4, 3, 2, 2],
        rows: <List<String>>[
          <String>['مؤسسة النور التجارية', '${ShareCard.isolate('0100 123 4567')}', '17,000.00', 'تجاوز الحد'],
          <String>['أحمد سعيد محمد', '${ShareCard.isolate('0111 987 6543')}', '2,150.00', '—'],
          <String>['سوبر ماركت الأمانة', '${ShareCard.isolate('0100 777 8899')}', '38,970.00', 'تجاوز الحد'],
        ],
        totals: const <MapEntry<String, String>>[
          MapEntry<String, String>('الإجمالي', '58,120.00 ج.م.'),
        ],
        footer: 'كليفر — تقرير من تطبيق الموبايل',
      ),
    );
    await expectLater(find.byType(ShareCard), matchesGoldenFile('goldens/share_debts.png'));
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
