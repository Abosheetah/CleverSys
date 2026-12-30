import 'dart:io';
import 'dart:typed_data';
import 'dart:ui' as ui;

import 'package:flutter/material.dart';
import 'package:flutter/rendering.dart';
import 'package:path/path.dart' as p;
import 'package:path_provider/path_provider.dart';
import 'package:share_plus/share_plus.dart';

/// تحويل أي محتوى (إيصال أو تقرير) لصور PNG ومشاركتها عبر share sheet الموبايل —
/// واتساب أو أي تطبيق تاني بيستقبل صور.
///
/// ليه بنرسم بره الشاشة؟ عشان الصورة تطلع كاملة (كل الأصناف والإجمالي) حتى لو
/// الشاشة نفسها بتسكرول، والكواليتي ثابتة مهما كان حجم شاشة الموبايل.
class ShareImageService {
  const ShareImageService();

  /// عرض الصفحة بالوحدات المنطقية — عرض ثابت عشان الصورة تبقى واحدة على أي موبايل.
  static const double pageWidth = 820;

  /// دقة الرسم: ٢.٥ بتخلي الخط العربي واضح لما تتحفظ الصورة على الموبايل.
  static const double pixelRatio = 2.5;

  /// يرسم [content] ويحوّله PNG من غير ما يظهر على الشاشة.
  Future<Uint8List> capture(BuildContext context, Widget content) async {
    final overlay = Overlay.of(context, rootOverlay: true);
    final boundaryKey = GlobalKey();

    final entry = OverlayEntry(
      builder: (_) => Positioned(
        left: -10000,
        top: 0,
        child: Material(
          color: Colors.white,
          child: Directionality(
            textDirection: TextDirection.rtl,
            child: RepaintBoundary(
              key: boundaryKey,
              child: SizedBox(width: pageWidth, child: content),
            ),
          ),
        ),
      ),
    );

    overlay.insert(entry);
    try {
      // إطارين: واحد يبني الشجرة والتاني يضمن إن الرسم خلص قبل التصوير.
      await Future<void>.delayed(const Duration(milliseconds: 60));
      await WidgetsBinding.instance.endOfFrame;

      final boundary = boundaryKey.currentContext?.findRenderObject() as RenderRepaintBoundary?;
      if (boundary == null) {
        throw StateError('تعذر تجهيز صورة المشاركة.');
      }

      final image = await boundary.toImage(pixelRatio: pixelRatio);
      try {
        final data = await image.toByteData(format: ui.ImageByteFormat.png);
        if (data == null) {
          throw StateError('تعذر تحويل المشاركة لصورة.');
        }

        return data.buffer.asUint8List();
      } finally {
        image.dispose();
      }
    } finally {
      entry.remove();
    }
  }

  /// يرسم صفحات التقرير كلها ويشاركها كملفات صور.
  Future<void> sharePages(
    BuildContext context,
    List<Widget> pages, {
    required String fileNamePrefix,
    String? subject,
  }) async {
    if (pages.isEmpty) {
      return;
    }

    final directory = await getTemporaryDirectory();
    final files = <XFile>[];

    for (var index = 0; index < pages.length; index++) {
      final bytes = await capture(context, pages[index]);
      final path = p.join(directory.path, '${fileNamePrefix}_${index + 1}.png');
      final file = File(path);
      await file.writeAsBytes(bytes, flush: true);
      files.add(XFile(path, mimeType: 'image/png'));
    }

    await SharePlus.instance.share(
      ShareParams(
        files: files,
        subject: subject,
        text: subject,
      ),
    );
  }
}
