import 'package:flutter/material.dart';

import '../api/api_client.dart';
import '../data/app_state.dart';
import '../data/models.dart';
import '../theme/clever_theme.dart';
import '../widgets/ui.dart';

/// مرتجع من الموبايل: بنود الفاتورة وكمياتها المتاحة، سبب إلزامي،
/// والرد كاش أو رصيد على حساب العميل. الفاتورة القديمة (أكثر من أسبوع)
/// بترفض إلا بموافقة صاحب المحل — السيرفر بيفرض القاعدة، والشاشة بتنبّه.
class SaleReturnScreen extends StatefulWidget {
  const SaleReturnScreen({super.key, required this.state, required this.invoiceId});

  final AppState state;
  final String invoiceId;

  @override
  State<SaleReturnScreen> createState() => _SaleReturnScreenState();
}

class _SaleReturnScreenState extends State<SaleReturnScreen> {
  ReturnableInvoice? _invoice;
  final Map<String, TextEditingController> _quantities = {};
  final _reason = TextEditingController();
  String _refundMode = 'auto';
  String? _error;
  String? _success;
  bool _loading = true;
  bool _saving = false;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) => _load());
  }

  @override
  void dispose() {
    _reason.dispose();
    for (final controller in _quantities.values) {
      controller.dispose();
    }
    super.dispose();
  }

  Future<void> _load() async {
    setState(() {
      _loading = true;
      _error = null;
    });

    try {
      final invoice = await widget.state.repository.returnableInvoice(widget.invoiceId);
      if (!mounted) return;
      setState(() {
        _invoice = invoice;
        for (final line in invoice.items) {
          _quantities[line.salesInvoiceItemId] = TextEditingController();
        }
        _loading = false;
      });
    } on ApiException catch (e) {
      if (!mounted) return;
      setState(() {
        _error = e.message;
        _loading = false;
      });
    } catch (e) {
      if (!mounted) return;
      setState(() {
        _error = '$e';
        _loading = false;
      });
    }
  }

  Future<void> _save() async {
    final invoice = _invoice;
    if (invoice == null) return;

    if (_reason.text.trim().isEmpty) {
      setState(() => _error = 'سبب المرتجع إلزامي — اكتب سبب واضح.');
      return;
    }

    final lines = <Map<String, dynamic>>[];
    for (final line in invoice.items) {
      final raw = _quantities[line.salesInvoiceItemId]?.text.trim() ?? '';
      if (raw.isEmpty) continue;
      final qty = double.tryParse(raw.replaceAll(',', '.'));
      if (qty == null || qty <= 0) continue;
      if (qty > line.returnable) {
        setState(() => _error = 'كمية «${line.itemName}» أكبر من المتاح للرد (${formatQty(line.returnable)}).');
        return;
      }
      lines.add({'salesInvoiceItemId': line.salesInvoiceItemId, 'quantity': qty});
    }

    if (lines.isEmpty) {
      setState(() => _error = 'اكتب كمية مرتجعة لبند واحد على الأقل.');
      return;
    }

    setState(() {
      _saving = true;
      _error = null;
      _success = null;
    });

    try {
      final created = await widget.state.repository.createSaleReturn(
        invoiceId: invoice.id,
        reason: _reason.text.trim(),
        refundMode: _refundMode,
        lines: lines,
      );
      if (!mounted) return;
      setState(() {
        _saving = false;
        _success = 'اتسجل مرتجع ${created.number} بقيمة ${formatMoney(created.total)}.';
        for (final controller in _quantities.values) {
          controller.clear();
        }
        _reason.clear();
      });
      await _load();
    } on ApiException catch (e) {
      if (!mounted) return;
      setState(() {
        _saving = false;
        _error = e.message;
      });
    } catch (e) {
      if (!mounted) return;
      setState(() {
        _saving = false;
        _error = '$e';
      });
    }
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(title: const Text('مرتجع')),
      body: _loading
          ? const LoadingBox()
          : _invoice == null
              ? StateMessage(message: _error ?? 'الفاتورة مش موجودة.', onRetry: _load)
              : _buildBody(_invoice!),
    );
  }

  Widget _buildBody(ReturnableInvoice invoice) {
    return ListView(
      padding: const EdgeInsets.all(14),
      children: [
        if (_error != null) ...[
          _banner(_error!, CleverColors.dangerSoft, CleverColors.danger),
          const SizedBox(height: 10),
        ],
        if (_success != null) ...[
          _banner(_success!, CleverColors.brandGreenSoft, CleverColors.brandGreen),
          const SizedBox(height: 10),
        ],
        if (invoice.isOld) ...[
          _banner(
            'فاتورة أقدم من أسبوع — المرتجع محتاج موافقة صاحب المحل.',
            CleverColors.brandOrangeSoft,
            CleverColors.brandOrangeHover,
          ),
          const SizedBox(height: 10),
        ],
        CleverCard(
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text(
                invoice.number,
                style: const TextStyle(fontSize: 16, fontWeight: FontWeight.w800, color: CleverColors.ink),
              ),
              const SizedBox(height: 4),
              Text(
                '${invoice.customerName.isEmpty ? 'عميل نقدي' : invoice.customerName} · ${formatDate(invoice.invoiceDate)}',
                style: const TextStyle(fontSize: 12, color: CleverColors.textMuted),
              ),
            ],
          ),
        ),
        const SizedBox(height: 12),
        const Text(
          'البنود',
          style: TextStyle(fontSize: 14, fontWeight: FontWeight.w800, color: CleverColors.ink),
        ),
        const SizedBox(height: 8),
        ...invoice.items.map((line) => Padding(
              padding: const EdgeInsets.only(bottom: 8),
              child: CleverCard(
                padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 10),
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(
                      '${line.itemName} · ${line.unitName}',
                      style: const TextStyle(fontSize: 13, fontWeight: FontWeight.w700),
                    ),
                    const SizedBox(height: 2),
                    Text(
                      'متباع ${formatQty(line.quantity)} · مرتجع قبل كده ${formatQty(line.alreadyReturned)} · '
                      'متاح للرد ${formatQty(line.returnable)} · ${formatMoney(line.unitPrice)} ج.م',
                      style: const TextStyle(fontSize: 11, color: CleverColors.textMuted),
                    ),
                    const SizedBox(height: 8),
                    TextField(
                      controller: _quantities[line.salesInvoiceItemId],
                      enabled: line.returnable > 0,
                      keyboardType: const TextInputType.numberWithOptions(decimal: true),
                      decoration: InputDecoration(
                        isDense: true,
                        border: const OutlineInputBorder(),
                        labelText: 'الكمية المرتجعة',
                        suffixText: line.unitName,
                      ),
                    ),
                  ],
                ),
              ),
            )),
        const SizedBox(height: 8),
        CleverCard(
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              const Text('سبب المرتجع (إلزامي)',
                  style: TextStyle(fontSize: 13, fontWeight: FontWeight.w700)),
              const SizedBox(height: 6),
              TextField(
                controller: _reason,
                maxLength: 200,
                decoration: const InputDecoration(
                  border: OutlineInputBorder(),
                  hintText: 'مثال: بضاعة تالفة، العميل رجع المقاس…',
                ),
              ),
              const SizedBox(height: 6),
              const Text('طريقة الرد', style: TextStyle(fontSize: 13, fontWeight: FontWeight.w700)),
              const SizedBox(height: 6),
              SegmentedButton<String>(
                segments: const [
                  ButtonSegment<String>(value: 'auto', label: Text('تلقائي')),
                  ButtonSegment<String>(value: 'cash', label: Text('كاش')),
                  ButtonSegment<String>(value: 'credit', label: Text('رصيد على الحساب')),
                ],
                selected: {_refundMode},
                onSelectionChanged: (value) => setState(() => _refundMode = value.first),
              ),
              const SizedBox(height: 14),
              FilledButton.icon(
                onPressed: _saving ? null : _save,
                icon: _saving
                    ? const SizedBox(width: 16, height: 16, child: CircularProgressIndicator(strokeWidth: 2))
                    : const Icon(Icons.assignment_return_outlined, size: 18),
                label: Text(_saving ? 'بيتسجل...' : 'سجّل المرتجع'),
              ),
            ],
          ),
        ),
        const SizedBox(height: 20),
      ],
    );
  }

  static Widget _banner(String text, Color background, Color foreground) => Container(
        padding: const EdgeInsets.all(12),
        decoration: BoxDecoration(
          color: background,
          borderRadius: BorderRadius.circular(12),
          border: Border.all(color: CleverColors.line),
        ),
        child: Text(text, style: TextStyle(color: foreground, fontSize: 13, height: 1.6)),
      );
}
