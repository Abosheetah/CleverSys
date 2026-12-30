import 'package:flutter/material.dart';
import 'package:share_plus/share_plus.dart';

import '../api/api_client.dart';
import '../services/share_image_service.dart';
import '../data/app_state.dart';
import '../data/models.dart';
import '../theme/clever_theme.dart';
import '../widgets/share_card.dart';
import '../widgets/ui.dart';

/// إيصال البيع بعد الحفظ: الأرقام اللي اتسجلت في البرنامج، مع مشاركة وطباعة.
/// لو الفاتورة لسه في طابور الأوفلاين (receipt == null) بنعرض التذكرة
/// وبنقول للكاشير إنها هتترحل أول ما النت يرجع.
class ReceiptScreen extends StatefulWidget {
  const ReceiptScreen({
    super.key,
    required this.state,
    required this.receipt,
    this.pendingDraft,
  });

  final AppState state;

  /// null يعني التذكرة محفوظة على الموبايل ومستنية المزامنة.
  final SaleReceipt? receipt;
  final SaleDraft? pendingDraft;

  @override
  State<ReceiptScreen> createState() => _ReceiptScreenState();
}

class _ReceiptScreenState extends State<ReceiptScreen> {
  bool _printing = false;
  bool _sharingImage = false;
  String? _printError;
  String? _printNotice;

  static const ShareImageService _imageShare = ShareImageService();

  bool get _isPending => widget.receipt == null;

  String get _number => _isPending ? 'قيد الانتظار' : widget.receipt!.number;

  String get _shareText {
    final buffer = StringBuffer()
      ..writeln('كليفر — إيصال بيع')
      ..writeln('فاتورة رقم: $_number');

    final receipt = widget.receipt;
    if (receipt != null) {
      buffer.writeln('التاريخ: ${formatDate(receipt.invoiceDate)} ${formatTime(receipt.invoiceDate)}');
      if ((receipt.customerName ?? '').isNotEmpty) {
        buffer.writeln('العميل: ${receipt.customerName}');
      }
      buffer.writeln('المخزن: ${receipt.warehouseName}');
      buffer.writeln('—');
      for (final line in receipt.lines) {
        buffer.writeln(
            '${line.itemName} — ${formatQty(line.quantity)} ${line.unitName} × ${formatMoney(line.unitPrice)} = ${formatMoney(line.lineTotal)}');
      }
      buffer
        ..writeln('—')
        ..writeln('الإجمالي: ${formatMoney(receipt.total)} ج.م.');
      if (receipt.discountGiven > 0) {
        buffer.writeln('الخصم: ${formatMoney(receipt.discountGiven)} ج.م.');
      }
      buffer
        ..writeln('المدفوع: ${formatMoney(receipt.paidAmount)} ج.م.')
        ..writeln('المتبقي: ${formatMoney(receipt.remainingAmount)} ج.م.');
    } else {
      final draft = widget.pendingDraft;
      if (draft != null) {
        for (final line in draft.lines) {
          buffer.writeln(
              '${line.itemName} — ${formatQty(line.quantity)} ${line.unitName} × ${formatMoney(line.unitPrice)} = ${formatMoney(line.lineTotal)}');
        }
        buffer
          ..writeln('—')
          ..writeln('الإجمالي: ${formatMoney(draft.subTotal)} ج.م.')
          ..writeln('(التذكرة محفوظة على الموبايل وهتترحل أول ما النت يرجع)');
      }
    }

    buffer.writeln('شكرًا لتعاملكم مع كليفر');
    return buffer.toString();
  }

  Future<void> _share() async {
    await SharePlus.instance.share(ShareParams(text: _shareText, subject: 'إيصال بيع $_number'));
  }

  /// المشاركة الافتراضية: صورة الإيصال كاملة (ترويسة المحل، التاريخ، الأصناف، الإجمالي)
  /// بترسم بره الشاشة عشان تطلع كاملة مهما كان حجم شاشة الموبايل، وبعدين تتبعت
  /// كملف PNG عبر share sheet.
  Future<void> _shareAsImage() async {
    if (_sharingImage) return;

    setState(() => _sharingImage = true);
    try {
      final card = _buildShareCard();
      await _imageShare.sharePages(
        context,
        <Widget>[card],
        fileNamePrefix: 'receipt_${_number.replaceAll(' ', '_')}',
        subject: 'إيصال بيع $_number',
      );
    } catch (e) {
      if (mounted) {
        ScaffoldMessenger.of(context).showSnackBar(
          SnackBar(content: Text('تعذر تجهيز صورة الإيصال: $e')),
        );
      }
    } finally {
      if (mounted) setState(() => _sharingImage = false);
    }
  }

  Widget _buildShareCard() {
    final receipt = widget.receipt;
    final draft = widget.pendingDraft;

    final rows = <List<String>>[];
    final meta = <String>[];
    final totals = <MapEntry<String, String>>[];

    if (receipt != null) {
      final dateText = '${formatDate(receipt.invoiceDate)} ${formatTime(receipt.invoiceDate)}';
      meta.add('التاريخ: ${ShareCard.isolate(dateText)}');
      if ((receipt.customerName ?? '').isNotEmpty) {
        meta.add('العميل: ${receipt.customerName}');
      }
      meta.add('المخزن: ${receipt.warehouseName}');
      for (final line in receipt.lines) {
        rows.add(<String>[
          line.itemName,
          '${formatQty(line.quantity)} ${line.unitName}',
          formatMoney(line.unitPrice),
          formatMoney(line.lineTotal),
        ]);
      }
      totals.add(MapEntry<String, String>('الإجمالي', '${formatMoney(receipt.total)} ج.م.'));
      if (receipt.discountGiven > 0) {
        totals.add(MapEntry<String, String>('الخصم', '${formatMoney(receipt.discountGiven)} ج.م.'));
      }
      totals.add(MapEntry<String, String>('المدفوع', '${formatMoney(receipt.paidAmount)} ج.م.'));
      totals.add(MapEntry<String, String>('المتبقي', '${formatMoney(receipt.remainingAmount)} ج.م.'));
    } else if (draft != null) {
      meta.add('تذكرة محفوظة على الموبايل — هتترحل أول ما النت يرجع');
      for (final line in draft.lines) {
        rows.add(<String>[
          line.itemName,
          '${formatQty(line.quantity)} ${line.unitName}',
          formatMoney(line.unitPrice),
          formatMoney(line.lineTotal),
        ]);
      }
      totals.add(MapEntry<String, String>('الإجمالي', '${formatMoney(draft.subTotal)} ج.م.'));
    }

    return ShareCard(
      title: 'إيصال بيع',
      subtitle: 'فاتورة رقم: $_number',
      meta: meta,
      columns: const <String>['الصنف', 'الكمية', 'السعر', 'الإجمالي'],
      rowFlex: const <int>[4, 2, 2, 2],
      rows: rows,
      totals: totals,
      footer: 'شكرًا لتعاملكم مع كليفر',
    );
  }

  Future<void> _print() async {
    final receipt = widget.receipt;
    if (receipt == null) return;

    setState(() {
      _printing = true;
      _printError = null;
      _printNotice = null;
    });

    try {
      final number = await widget.state.repository.printReceipt(receipt.id);
      if (!mounted) return;
      setState(() {
        _printNotice = number.isEmpty
            ? 'اتضافت مهمة طباعة على جهاز المحل.'
            : 'اتضافت مهمة طباعة للفاتورة $number على جهاز المحل.';
      });
    } on ApiException catch (e) {
      if (mounted) setState(() => _printError = e.message);
    } catch (e) {
      if (mounted) setState(() => _printError = '$e');
    } finally {
      if (mounted) setState(() => _printing = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final receipt = widget.receipt;

    return Scaffold(
      appBar: AppBar(
        title: Text(_isPending ? 'تذكرة محفوظة' : 'إيصال بيع'),
      ),
      body: ListView(
        padding: const EdgeInsets.all(16),
        children: [
          CleverCard(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Row(
                  children: [
                    Icon(
                      _isPending ? Icons.cloud_off : Icons.check_circle,
                      color: _isPending ? CleverColors.brandOrangeHover : CleverColors.brandGreen,
                    ),
                    const SizedBox(width: 8),
                    Expanded(
                      child: Text(
                        _isPending ? 'التذكرة محفوظة على الموبايل' : 'تم حفظ الفاتورة $_number',
                        style: const TextStyle(fontSize: 16, fontWeight: FontWeight.w800),
                      ),
                    ),
                  ],
                ),
                if (_isPending) ...[
                  const SizedBox(height: 8),
                  const Text(
                    'النت مقطوع دلوقتي، فالتذكرة اتخزنت على الموبايل. هتترحل لوحدها أول ما الاتصال يرجع، '
                    'ومش هتتكرر لأن ليها رقم طلب ثابت.',
                    style: TextStyle(fontSize: 12, color: CleverColors.textMuted, height: 1.7),
                  ),
                ] else ...[
                  const SizedBox(height: 6),
                  Text(
                    '${formatDate(receipt!.invoiceDate)} ${formatTime(receipt.invoiceDate)} · ${receipt.warehouseName}',
                    style: const TextStyle(fontSize: 12, color: CleverColors.textMuted),
                  ),
                  if ((receipt.customerName ?? '').isNotEmpty)
                    Text(
                      'العميل: ${receipt.customerName}',
                      style: const TextStyle(fontSize: 12, color: CleverColors.textMuted),
                    ),
                ],
              ],
            ),
          ),
          const SizedBox(height: 12),
          CleverCard(
            child: Column(
              children: [
                for (final line in receipt?.lines ?? const <SaleReceiptLine>[])
                  Padding(
                    padding: const EdgeInsets.symmetric(vertical: 6),
                    child: Row(
                      children: [
                        Expanded(
                          child: Text(line.itemName, style: const TextStyle(fontWeight: FontWeight.w600)),
                        ),
                        Text(
                          '${formatQty(line.quantity)} × ${formatMoney(line.unitPrice)}',
                          style: const TextStyle(fontSize: 12, color: CleverColors.textMuted),
                        ),
                        const SizedBox(width: 10),
                        SizedBox(
                          width: 90,
                          child: Text(
                            formatMoney(line.lineTotal),
                            textAlign: TextAlign.left,
                            style: const TextStyle(fontWeight: FontWeight.w700),
                          ),
                        ),
                      ],
                    ),
                  ),
                if (_isPending && widget.pendingDraft != null)
                  for (final line in widget.pendingDraft!.lines)
                    Padding(
                      padding: const EdgeInsets.symmetric(vertical: 6),
                      child: Row(
                        children: [
                          Expanded(
                            child: Text(line.itemName, style: const TextStyle(fontWeight: FontWeight.w600)),
                          ),
                          Text(
                            '${formatQty(line.quantity)} × ${formatMoney(line.unitPrice)}',
                            style: const TextStyle(fontSize: 12, color: CleverColors.textMuted),
                          ),
                          const SizedBox(width: 10),
                          SizedBox(
                            width: 90,
                            child: Text(
                              formatMoney(line.lineTotal),
                              textAlign: TextAlign.left,
                              style: const TextStyle(fontWeight: FontWeight.w700),
                            ),
                          ),
                        ],
                      ),
                    ),
                const Divider(height: 20),
                _totalRow('الإجمالي', receipt?.total ?? widget.pendingDraft?.subTotal ?? 0),
                if ((receipt?.discountGiven ?? widget.pendingDraft?.discountGiven ?? 0) > 0)
                  _totalRow(
                    'الخصم',
                    receipt?.discountGiven ?? widget.pendingDraft?.discountGiven ?? 0,
                    muted: true,
                  ),
                _totalRow('المدفوع', receipt?.paidAmount ?? widget.pendingDraft?.paidNow ?? 0),
                _totalRow(
                  'المتبقي',
                  receipt?.remainingAmount ?? widget.pendingDraft?.remaining ?? 0,
                  strong: true,
                ),
              ],
            ),
          ),
          if (_printNotice != null) ...[
            const SizedBox(height: 12),
            Container(
              padding: const EdgeInsets.all(12),
              decoration: BoxDecoration(
                color: CleverColors.brandGreenSoft,
                borderRadius: BorderRadius.circular(kRadiusXs),
              ),
              child: Text(_printNotice!, style: const TextStyle(fontSize: 12, color: CleverColors.brandGreen)),
            ),
          ],
          if (_printError != null) ...[
            const SizedBox(height: 12),
            Container(
              padding: const EdgeInsets.all(12),
              decoration: BoxDecoration(
                color: CleverColors.dangerSoft,
                borderRadius: BorderRadius.circular(kRadiusXs),
              ),
              child: Text(_printError!, style: const TextStyle(fontSize: 12, color: CleverColors.danger)),
            ),
          ],
          const SizedBox(height: 16),
          Row(
            children: [
              Expanded(
                child: FilledButton.icon(
                  onPressed: _sharingImage ? null : _shareAsImage,
                  icon: _sharingImage
                      ? const SizedBox(
                          width: 16, height: 16, child: CircularProgressIndicator(strokeWidth: 2))
                      : const Icon(Icons.image_outlined, size: 18),
                  label: Text(_sharingImage ? 'جارٍ التجهيز…' : 'مشاركة صورة'),
                ),
              ),
              const SizedBox(width: 10),
              Expanded(
                child: OutlinedButton.icon(
                  onPressed: (_isPending || _printing) ? null : _print,
                  icon: _printing
                      ? const SizedBox(
                          width: 16, height: 16, child: CircularProgressIndicator(strokeWidth: 2))
                      : const Icon(Icons.print_outlined, size: 18),
                  label: const Text('طباعة'),
                ),
              ),
            ],
          ),
          const SizedBox(height: 4),
          TextButton.icon(
            onPressed: _sharingImage ? null : _share,
            icon: const Icon(Icons.notes_outlined, size: 16),
            label: const Text('مشاركة كنص'),
          ),
          const SizedBox(height: 6),
          FilledButton(onPressed: () => Navigator.of(context).pop(), child: const Text('تم')),
        ],
      ),
    );
  }

  Widget _totalRow(String label, double value, {bool strong = false, bool muted = false}) {
    return Padding(
      padding: const EdgeInsets.symmetric(vertical: 3),
      child: Row(
        children: [
          Expanded(
            child: Text(
              label,
              style: TextStyle(
                fontWeight: strong ? FontWeight.w800 : FontWeight.w500,
                color: muted ? CleverColors.textMuted : CleverColors.text,
              ),
            ),
          ),
          Text(
            '${formatMoney(value)} ج.م.',
            style: TextStyle(
              fontWeight: strong ? FontWeight.w800 : FontWeight.w600,
              fontSize: strong ? 16 : 13,
              color: strong ? CleverColors.brandGreen : CleverColors.text,
            ),
          ),
        ],
      ),
    );
  }
}
