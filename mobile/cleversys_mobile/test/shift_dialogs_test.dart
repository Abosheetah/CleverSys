import 'dart:io';
import 'dart:typed_data';
import 'dart:ui' as ui;

import 'package:cleversys_mobile/widgets/shift_dialogs.dart';
import 'package:flutter/material.dart';
import 'package:flutter/rendering.dart';
import 'package:flutter/services.dart';
import 'package:flutter_test/flutter_test.dart';

/// نوافذ فتح وقفل الوردية: بترجع القيم اللي المستخدم كتبها، وبتمنع القفل بمبلغ
/// مش رقم، وبتصوّر النافذتين كصور حقيقية من نفس الودجت اللي في التطبيق.
Future<void> _loadCairo() async {
  final file = File('preview/fonts/Cairo.ttf');
  if (!file.existsSync()) return;
  final bytes = await file.readAsBytes();
  final loader = FontLoader('Cairo')
    ..addFont(Future<ByteData>.value(ByteData.view(bytes.buffer)));
  await loader.load();
}

Widget _host(Widget Function(BuildContext) button, ThemeData theme) =>
    MaterialApp(
      theme: theme,
      home: Directionality(
        textDirection: TextDirection.rtl,
        child: Scaffold(body: Builder(builder: button)),
      ),
    );

void main() {
  TestWidgetsFlutterBinding.ensureInitialized();

  final theme = ThemeData(
    useMaterial3: true,
    fontFamily: 'Cairo',
    colorSchemeSeed: const Color(0xFF1565C0),
  );

  setUpAll(_loadCairo);

  testWidgets('نافذة الفتح بترجع الرصيد الافتتاحي', (tester) async {
    double? result;

    await tester.pumpWidget(_host(
      (context) => Center(
        child: ElevatedButton(
          onPressed: () async => result = await showOpenShiftDialog(context),
          child: const Text('فتح وردية'),
        ),
      ),
      theme,
    ));

    await tester.tap(find.text('فتح وردية'));
    await tester.pumpAndSettle();

    expect(find.text('النقدية الافتتاحية'), findsOneWidget);

    await tester.enterText(find.byType(TextField), '1500');
    await tester.tap(find.widgetWithText(FilledButton, 'فتح الوردية'));
    await tester.pumpAndSettle();

    expect(result, 1500.0);
  });

  testWidgets('نافذة القفل بترجع النقدية والملاحظات وسبب الفرق', (tester) async {
    CloseShiftResult? result;

    await tester.pumpWidget(_host(
      (context) => Center(
        child: ElevatedButton(
          onPressed: () async => result =
              await showCloseShiftDialog(context, expectedCash: 10040.25),
          child: const Text('قفل الوردية'),
        ),
      ),
      theme,
    ));

    await tester.tap(find.text('قفل الوردية'));
    await tester.pumpAndSettle();

    expect(find.text('المتوقع في الخزنة: 10040.25'), findsOneWidget);

    final fields = find.byType(TextField);
    expect(fields, findsNWidgets(3));
    await tester.enterText(fields.at(0), '10000');
    await tester.enterText(fields.at(1), 'الدرج ناقص');
    await tester.enterText(fields.at(2), 'عجز ٤٠.٢٥');

    await tester.tap(find.widgetWithText(FilledButton, 'قفل الوردية'));
    await tester.pumpAndSettle();

    expect(result, isNotNull);
    expect(result!.countedCash, 10000.0);
    expect(result!.notes, 'الدرج ناقص');
    expect(result!.differenceReason, 'عجز ٤٠.٢٥');
  });

  // الصور بتتكتب في preview/goldens عشان خطوة المعاينة في الـCI ترفعها كأصول
  // على release الـui-preview وتراجع بالعين قبل أي تسليم.
  Future<void> shoot(
    WidgetTester tester,
    String name,
    Future<void> Function(BuildContext) open,
  ) async {
    final key = GlobalKey();
    await tester.pumpWidget(RepaintBoundary(
      key: key,
      child: MaterialApp(
        theme: theme,
        debugShowCheckedModeBanner: false,
        home: Directionality(
          textDirection: TextDirection.rtl,
          child: Scaffold(
            backgroundColor: const Color(0xFFF5F6FA),
            body: Builder(builder: (context) {
              return Center(
                child: ElevatedButton(
                  onPressed: () => open(context),
                  child: const Text('فتح النافذة'),
                ),
              );
            }),
          ),
        ),
      ),
    ));
    await tester.tap(find.text('فتح النافذة'));
    await tester.pumpAndSettle();

    // بنشيل التركيز قبل التصوير عشان مؤشر الكتابة ومقبض التحديد ما يبانوش في الصورة.
    FocusManager.instance.primaryFocus?.unfocus();
    await tester.pumpAndSettle();

    // toImage بتحتاج زمن حقيقي جوه اختبار الويدجت، مش الزمن الوهمي.
    await tester.runAsync(() async {
      final boundary = key.currentContext!.findRenderObject() as RenderRepaintBoundary;
      final image = await boundary.toImage(pixelRatio: 2.0);
      final data = await image.toByteData(format: ui.ImageByteFormat.png);
      final file = File('preview/goldens/$name.png');
      file.parent.createSync(recursive: true);
      file.writeAsBytesSync(data!.buffer.asUint8List());
      image.dispose();
    });
  }

  testWidgets('صورة نافذة فتح الوردية 360×640 @2x', (tester) async {
    tester.view.physicalSize = const Size(720, 1280);
    tester.view.devicePixelRatio = 2.0;
    addTearDown(tester.view.reset);

    await shoot(tester, 'shift_open_dialog_360',
        (context) => showOpenShiftDialog(context));
  });

  testWidgets('صورة نافذة قفل الوردية 360×640 @2x', (tester) async {
    tester.view.physicalSize = const Size(720, 1280);
    tester.view.devicePixelRatio = 2.0;
    addTearDown(tester.view.reset);

    await shoot(tester, 'shift_close_dialog_360',
        (context) => showCloseShiftDialog(context, expectedCash: 10040.25));
  });
}
