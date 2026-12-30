import 'package:flutter/material.dart';

import '../api/api_client.dart';
import '../data/app_state.dart';
import '../data/models.dart';
import '../theme/clever_theme.dart';
import '../widgets/ui.dart';

/// الجرد الأعمى: العامل بيبدأ جلسة، بيمسح الباركود ويكتب اللي عدّه على الرف،
/// وبيسلّم الجلسة للمالك. المالك بس هو اللي بيشوف الفروق ويعتمدها بسبب مكتوب.
class StocktakeScreen extends StatefulWidget {
  const StocktakeScreen({super.key, required this.state});

  final AppState state;

  @override
  State<StocktakeScreen> createState() => _StocktakeScreenState();
}

class _StocktakeScreenState extends State<StocktakeScreen> {
  final _barcodeController = TextEditingController();
  final _qtyController = TextEditingController(text: '1');
  final _reasonController = TextEditingController();

  List<StocktakeSummary> _sessions = [];
  StocktakeSummary? _active;
  String? _warehouseId;
  bool _loading = true;
  bool _busy = false;
  String? _error;
  String? _notice;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) => _load());
  }

  @override
  void dispose() {
    _barcodeController.dispose();
    _qtyController.dispose();
    _reasonController.dispose();
    super.dispose();
  }

  Future<void> _load() async {
    setState(() => _loading = true);
    try {
      final sessions = await widget.state.repository.stocktakes();
      final context = await widget.state.repository.saleContext();
      if (!mounted) return;
      setState(() {
        _sessions = sessions;
        _warehouseId ??= context.defaultWarehouseId ??
            (context.warehouses.isNotEmpty ? context.warehouses.first.id : null);
        _active = _firstCounting(sessions);
        _loading = false;
        _error = null;
      });
    } catch (e) {
      if (!mounted) return;
      setState(() {
        _loading = false;
        _error = e is ApiException ? e.message : 'تعذر تحميل جلسات الجرد.';
      });
    }
  }

  static StocktakeSummary? _firstCounting(List<StocktakeSummary> sessions) {
    for (final session in sessions) {
      if (session.isCounting) return session;
    }
    return null;
  }

  Future<void> _start() async {
    if (_warehouseId == null) {
      setState(() => _error = 'مفيش مخزن متاح للجرد.');
      return;
    }

    setState(() => _busy = true);
    try {
      final session = await widget.state.repository.startStocktake(warehouseId: _warehouseId!);
      if (!mounted) return;
      setState(() {
        _active = session;
        _busy = false;
        _notice = 'بدأت جلسة جرد ${session.number}.';
        _error = null;
      });
      await _load();
    } catch (e) {
      if (!mounted) return;
      setState(() {
        _busy = false;
        _error = e is ApiException ? e.message : 'تعذر بدء الجلسة.';
      });
    }
  }

  Future<void> _count() async {
    final active = _active;
    if (active == null) return;

    final barcode = _barcodeController.text.trim();
    if (barcode.isEmpty) {
      setState(() => _error = 'امسح باركود الصنف أو اكتب كوده.');
      return;
    }

    final qty = double.tryParse(_qtyController.text.trim());
    if (qty == null || qty < 0) {
      setState(() => _error = 'الكمية المعدودة لازم تكون صفر أو أكبر.');
      return;
    }

    setState(() => _busy = true);
    try {
      final session = await widget.state.repository.countStocktake(
        stocktakeId: active.id,
        barcode: barcode,
        countedQuantity: qty,
      );
      if (!mounted) return;
      setState(() {
        _active = session;
        _busy = false;
        _error = null;
        _barcodeController.clear();
        _qtyController.text = '1';
      });
    } catch (e) {
      if (!mounted) return;
      setState(() {
        _busy = false;
        _error = e is ApiException ? e.message : 'تعذر تسجيل العد.';
      });
    }
  }

  Future<void> _submit() async {
    final active = _active;
    if (active == null) return;

    setState(() => _busy = true);
    try {
      final session = await widget.state.repository.submitStocktake(active.id);
      if (!mounted) return;
      setState(() {
        _active = null;
        _busy = false;
        _notice = 'اتسلّمت جلسة ${session.number} للمالك للاعتماد.';
      });
      await _load();
    } catch (e) {
      if (!mounted) return;
      setState(() {
        _busy = false;
        _error = e is ApiException ? e.message : 'تعذر تسليم الجلسة.';
      });
    }
  }

  Future<void> _approve(StocktakeSummary session) async {
    final confirmed = await showDialog<bool>(
      context: context,
      builder: (dialogContext) => AlertDialog(
        title: Text('اعتماد جرد ${session.number}'),
        content: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            Text(
              session.hasVariance
                  ? 'فيه فرق بين العد ورصيد النظام — السبب إلزامي والفرق هيتسجل في المخزون.'
                  : 'مفيش فروق — الاعتماد هيسجل الجلسة من غير تسويات.',
              style: const TextStyle(fontSize: 12, height: 1.6),
            ),
            const SizedBox(height: 10),
            TextField(
              controller: _reasonController,
              decoration: InputDecoration(
                labelText: session.hasVariance ? 'سبب الفرق *' : 'ملاحظة (اختياري)',
              ),
            ),
          ],
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.of(dialogContext).pop(false),
            child: const Text('إلغاء'),
          ),
          TextButton(
            onPressed: () => Navigator.of(dialogContext).pop(true),
            child: const Text('اعتماد'),
          ),
        ],
      ),
    );

    if (confirmed != true) return;

    final reason = _reasonController.text.trim();
    if (session.hasVariance && reason.length < 3) {
      setState(() => _error = 'سبب الفرق إلزامي.');
      return;
    }

    setState(() => _busy = true);
    try {
      final approved = await widget.state.repository.approveStocktake(
        session.id,
        reason: reason.isEmpty ? null : reason,
      );
      if (!mounted) return;
      setState(() {
        _busy = false;
        _notice = 'اتعتمد جرد ${approved.number}.';
        _reasonController.clear();
      });
      await _load();
    } catch (e) {
      if (!mounted) return;
      setState(() {
        _busy = false;
        _error = e is ApiException ? e.message : 'تعذر اعتماد الجلسة.';
      });
    }
  }

  @override
  Widget build(BuildContext context) {
    if (_loading && _sessions.isEmpty && _active == null) {
      return const LoadingBox();
    }

    final active = _active;

    return RefreshIndicator(
      onRefresh: _load,
      child: ListView(
        padding: const EdgeInsets.all(12),
        children: [
          if (_error != null) _banner(_error!, CleverColors.dangerSoft, CleverColors.danger),
          if (_notice != null) _banner(_notice!, CleverColors.brandGreenSoft, CleverColors.brandGreen),
          if (active == null)
            Container(
              padding: const EdgeInsets.all(12),
              decoration: BoxDecoration(
                color: Colors.white,
                borderRadius: BorderRadius.circular(12),
                border: Border.all(color: const Color(0xFFE5E7EB)),
              ),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  const Text('ابدأ جلسة جرد', style: TextStyle(fontSize: 14, fontWeight: FontWeight.bold)),
                  const SizedBox(height: 6),
                  const Text(
                    'العدّ أعمى: الشاشة مش بتوريك رصيد النظام، بتكتب اللي عدّيته بس.',
                    style: TextStyle(fontSize: 11, color: CleverColors.textMuted),
                  ),
                  const SizedBox(height: 10),
                  SizedBox(
                    width: double.infinity,
                    child: FilledButton(
                      onPressed: _busy ? null : _start,
                      child: const Text('بدء جرد جديد'),
                    ),
                  ),
                ],
              ),
            )
          else
            Container(
              padding: const EdgeInsets.all(12),
              decoration: BoxDecoration(
                color: Colors.white,
                borderRadius: BorderRadius.circular(12),
                border: Border.all(color: CleverColors.brandOrangeHover),
              ),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text('جلسة ${active.number} · ${active.statusName}',
                      style: const TextStyle(fontSize: 14, fontWeight: FontWeight.bold)),
                  const SizedBox(height: 10),
                  TextField(
                    controller: _barcodeController,
                    decoration: const InputDecoration(
                      labelText: 'باركود الصنف',
                      prefixIcon: Icon(Icons.qr_code_scanner),
                    ),
                    onSubmitted: (_) => _count(),
                  ),
                  const SizedBox(height: 8),
                  TextField(
                    controller: _qtyController,
                    keyboardType: const TextInputType.numberWithOptions(decimal: true),
                    decoration: const InputDecoration(labelText: 'الكمية المعدودة'),
                  ),
                  const SizedBox(height: 10),
                  Row(
                    children: [
                      Expanded(
                        child: OutlinedButton(
                          onPressed: _busy ? null : _count,
                          child: const Text('تسجيل العد'),
                        ),
                      ),
                      const SizedBox(width: 8),
                      Expanded(
                        child: FilledButton(
                          onPressed: _busy || active.lines.isEmpty ? null : _submit,
                          child: const Text('تسليم للمالك'),
                        ),
                      ),
                    ],
                  ),
                  const SizedBox(height: 10),
                  Text('اتعدّ ${active.lines.length} صنف',
                      style: const TextStyle(fontSize: 11, color: CleverColors.textMuted)),
                  ...active.lines.map((line) => Padding(
                        padding: const EdgeInsets.only(top: 4),
                        child: Row(
                          children: [
                            Expanded(
                              child: Text(line.itemName, style: const TextStyle(fontSize: 12)),
                            ),
                            Text('${formatQty(line.countedQuantity)}',
                                style: const TextStyle(fontSize: 12, fontWeight: FontWeight.bold)),
                          ],
                        ),
                      )),
                ],
              ),
            ),
          const SizedBox(height: 16),
          const Text('جلسات الجرد', style: TextStyle(fontSize: 14, fontWeight: FontWeight.bold)),
          const SizedBox(height: 6),
          if (_sessions.isEmpty)
            const Padding(
              padding: EdgeInsets.symmetric(vertical: 24),
              child: Center(
                child: Text('مفيش جلسات جرد لسه.', style: TextStyle(color: CleverColors.textMuted)),
              ),
            )
          else
            ..._sessions.map((session) => Container(
                  margin: const EdgeInsets.only(bottom: 8),
                  padding: const EdgeInsets.all(10),
                  decoration: BoxDecoration(
                    color: Colors.white,
                    borderRadius: BorderRadius.circular(10),
                    border: Border.all(color: const Color(0xFFE5E7EB)),
                  ),
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Row(
                        children: [
                          Expanded(
                            child: Text('${session.number} · ${session.statusName}',
                                style: const TextStyle(fontSize: 13, fontWeight: FontWeight.bold)),
                          ),
                          if (session.hasVariance)
                            const Icon(Icons.warning_amber_rounded,
                                size: 18, color: CleverColors.danger),
                        ],
                      ),
                      const SizedBox(height: 2),
                      Text(
                        '${session.warehouseName} · ${session.lines.length} صنف'
                        '${session.approvalReason == null ? '' : ' · ${session.approvalReason}'}',
                        style: const TextStyle(fontSize: 11, color: CleverColors.textMuted),
                      ),
                      if (session.isPendingApproval)
                        Align(
                          alignment: AlignmentDirectional.centerEnd,
                          child: TextButton(
                            onPressed: _busy ? null : () => _approve(session),
                            child: const Text('اعتماد المالك'),
                          ),
                        ),
                    ],
                  ),
                )),
        ],
      ),
    );
  }

  Widget _banner(String message, Color background, Color foreground) => Container(
        margin: const EdgeInsets.only(bottom: 10),
        padding: const EdgeInsets.all(10),
        decoration: BoxDecoration(color: background, borderRadius: BorderRadius.circular(10)),
        child: Text(message, style: TextStyle(fontSize: 12, color: foreground)),
      );
}
