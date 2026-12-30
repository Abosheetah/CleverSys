import 'package:flutter/material.dart';

/// كارت التقرير اللي بيتصوّر ويتشارك كصورة (إيصال، تقرير وردية، كشف حساب…).
/// كل النصوص عربية واتجاه RTL، والخط Cairo مضمّن في التطبيق عشان الصورة تطلع
/// واضحة على أي موبايل مهما كان الخط الافتراضي بتاعه.
class ShareCard extends StatelessWidget {
  const ShareCard({
    super.key,
    required this.title,
    this.subtitle,
    this.shopName = 'كليفر',
    this.meta = const <String>[],
    this.columns = const <String>[],
    this.rowFlex = const <int>[],
    this.rows = const <List<String>>[],
    this.totals = const <MapEntry<String, String>>[],
    this.footer,
    this.pageInfo,
  });

  /// عنوان التقرير — «إيصال بيع»، «تقرير وردية»…
  final String title;

  /// سطر تحت العنوان — رقم الفاتورة أو اسم الفرع.
  final String? subtitle;

  /// اسم المحل في الترويسة.
  final String shopName;

  /// بينات مختصرة تحت الترويسة (التاريخ، العميل، المخزن…).
  final List<String> meta;

  /// عناوين أعمدة الجدول. فاضية يعني مفيش جدول.
  final List<String> columns;

  /// أوزان عرض الأعمدة. فاضية يعني العمود الأول ٣ أضعاف الباقي.
  final List<int> rowFlex;

  /// صفوف الجدول — كل صف نفس عدد الأعمدة.
  final List<List<String>> rows;

  /// الإجماليات في آخر الكارت (اسم القيمة ثم قيمتها).
  final List<MapEntry<String, String>> totals;

  /// سطر الخاتمة — «شكرًا لتعاملكم مع كليفر».
  final String? footer;

  /// «صفحة ٢ من ٣» لما التقرير يتقسم على أكتر من صورة.
  final String? pageInfo;

  static const Color _ink = Color(0xFF1F2937);
  static const Color _muted = Color(0xFF6B7280);
  static const Color _line = Color(0xFFD9E6DF);
  static const Color _brand = Color(0xFF02623D);
  static const String _font = 'Cairo';

  /// بيعزل التاريخ والأرقام عن اتجاه الجملة العربي، عشان «2026-12-30 18:42»
  /// ما تتقلبش لـ«18:42 2026-12-30» جوه نص عربي.
  static String isolate(String value) => '\u2066$value\u2069';

  List<int> get _flex {
    if (rowFlex.isNotEmpty && rowFlex.length == columns.length) {
      return rowFlex;
    }

    return List<int>.generate(columns.length, (index) => index == 0 ? 3 : 1);
  }

  @override
  Widget build(BuildContext context) {
    return Directionality(
      textDirection: TextDirection.rtl,
      child: Container(
        color: Colors.white,
        padding: const EdgeInsets.all(28),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          mainAxisSize: MainAxisSize.min,
          children: [
            Row(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Expanded(
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    mainAxisSize: MainAxisSize.min,
                    children: [
                      Text(
                        shopName,
                        style: const TextStyle(
                          fontFamily: _font,
                          fontSize: 22,
                          fontWeight: FontWeight.w800,
                          color: _brand,
                        ),
                      ),
                      const SizedBox(height: 2),
                      Text(
                        title,
                        style: const TextStyle(
                          fontFamily: _font,
                          fontSize: 18,
                          fontWeight: FontWeight.w700,
                          color: _ink,
                        ),
                      ),
                      if (subtitle != null)
                        Text(
                          subtitle!,
                          style: const TextStyle(
                            fontFamily: _font,
                            fontSize: 13,
                            color: _muted,
                          ),
                        ),
                    ],
                  ),
                ),
                if (pageInfo != null && pageInfo!.isNotEmpty)
                  Text(
                    pageInfo!,
                    style: const TextStyle(fontFamily: _font, fontSize: 12, color: _muted),
                  ),
              ],
            ),
            const SizedBox(height: 14),
            const Divider(color: _line, height: 1),
            if (meta.isNotEmpty) ...[
              const SizedBox(height: 10),
              ...meta.map(
                (line) => Padding(
                  padding: const EdgeInsets.only(bottom: 4),
                  child: Text(
                    line,
                    style: const TextStyle(fontFamily: _font, fontSize: 13, color: _ink, height: 1.6),
                  ),
                ),
              ),
            ],
            if (columns.isNotEmpty) ...[
              const SizedBox(height: 12),
              _rowWidget(columns, header: true),
              const Divider(color: _line, height: 12),
              ...rows.map((row) => _rowWidget(row, header: false)),
            ],
            const SizedBox(height: 12),
            const Divider(color: _line, height: 1),
            const SizedBox(height: 10),
            ...totals.map(
              (total) => Padding(
                padding: const EdgeInsets.only(bottom: 6),
                child: Row(
                  children: [
                    Expanded(
                      child: Text(
                        total.key,
                        textAlign: TextAlign.right,
                        style: const TextStyle(
                          fontFamily: _font,
                          fontSize: 14,
                          fontWeight: FontWeight.w700,
                          color: _ink,
                        ),
                      ),
                    ),
                    const SizedBox(width: 12),
                    Text(
                      total.value,
                      style: const TextStyle(
                        fontFamily: _font,
                        fontSize: 15,
                        fontWeight: FontWeight.w800,
                        color: _brand,
                      ),
                    ),
                  ],
                ),
              ),
            ),
            if (footer != null) ...[
              const SizedBox(height: 14),
              Text(
                footer!,
                textAlign: TextAlign.center,
                style: const TextStyle(fontFamily: _font, fontSize: 12, color: _muted),
              ),
            ],
          ],
        ),
      ),
    );
  }

  Widget _rowWidget(List<String> cells, {required bool header}) {
    final flex = _flex;
    return Padding(
      padding: const EdgeInsets.symmetric(vertical: 5),
      child: Row(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: List<Widget>.generate(cells.length, (index) {
          final isLast = index == cells.length - 1;
          return Expanded(
            flex: index < flex.length ? flex[index] : 1,
            child: Padding(
              padding: EdgeInsets.only(left: isLast ? 0 : 6),
              child: Text(
                cells[index],
                textAlign: index == 0 ? TextAlign.right : TextAlign.center,
                style: TextStyle(
                  fontFamily: _font,
                  fontSize: header ? 12 : 13,
                  fontWeight: header ? FontWeight.w800 : FontWeight.w500,
                  color: header ? _muted : _ink,
                  height: 1.5,
                ),
              ),
            ),
          );
        }),
      ),
    );
  }
}
