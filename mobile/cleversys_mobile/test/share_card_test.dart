import 'package:cleversys_mobile/widgets/share_card.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  testWidgets('كارت المشاركة بيعرض الترويسة والأصناف والإجمالي', (tester) async {
    await tester.pumpWidget(
      MaterialApp(
        home: Scaffold(
          body: SingleChildScrollView(
            child: ShareCard(
              title: 'إيصال بيع',
              subtitle: 'فاتورة رقم: SAL-10244',
              meta: const <String>['التاريخ: 2026-12-30 18:42', 'المخزن: المخزن الرئيسي'],
              columns: const <String>['الصنف', 'الكمية', 'السعر', 'الإجمالي'],
              rowFlex: const <int>[4, 2, 2, 2],
              rows: const <List<String>>[
                <String>['لبن جهينة ١ لتر', '4 علبة', '24.50', '98.00'],
                <String>['أرز مصري ٥ كيلو', '1 كيس', '185.00', '185.00'],
              ],
              totals: const <MapEntry<String, String>>[
                MapEntry<String, String>('الإجمالي', '283.00 ج.م.'),
                MapEntry<String, String>('المدفوع', '283.00 ج.م.'),
              ],
              footer: 'شكرًا لتعاملكم مع كليفر',
              pageInfo: 'صفحة 1 من 2',
            ),
          ),
        ),
      ),
    );

    expect(find.text('كليفر'), findsOneWidget);
    expect(find.text('إيصال بيع'), findsOneWidget);
    expect(find.text('فاتورة رقم: SAL-10244'), findsOneWidget);
    expect(find.text('لبن جهينة ١ لتر'), findsOneWidget);
    expect(find.text('283.00 ج.م.'), findsNWidgets(2));
    expect(find.text('صفحة 1 من 2'), findsOneWidget);
    expect(find.text('شكرًا لتعاملكم مع كليفر'), findsOneWidget);
  });
}
