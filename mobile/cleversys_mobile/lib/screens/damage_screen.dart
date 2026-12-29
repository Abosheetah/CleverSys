import 'package:flutter/material.dart';

import '../api/api_client.dart';
import '../data/app_state.dart';
import '../data/models.dart';
import '../theme/clever_theme.dart';
import '../widgets/ui.dart';

/// مستند تالف: تسجيل البضاعة اللي اتلفت من الموبايل.
/// السبب إلزامي — التالف خسارة، والسيرفر بيرفض أي مستند من غير سبب واضح.
class DamageScreen extends StatefulWidget {
  const DamageScreen({super.key, required this.state});

  final AppState state;

  @override
  State<DamageScreen> createState() => _DamageScreenState();
}

class _DamageScreenState extends State<DamageScreen> {
  final _reasonController = TextEditingController();
  final _notesController = TextEditingController();
  final _searchController = TextEditingController();

  List<DamageDocument> _documents = [];
  List<SaleItemHit> _hits = [];
  final List<DamageLine> _lines = [];
  String? _warehouseId;
  bool _loading = true;
  bool _saving = false;
  String? _error;
  String? _notice;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) => _load());
  }

  @override
  void dispose() {
    _reasonController.dispose();
    _notesController.dispose();
    _searchController.dispose();
    super.dispose();
  }

  Future<void> _load() async {
    setState(() => _loading = true);
    try {
      final documents = await widget.state.repository.damageDocuments();
      final context = await widget.state.repository.saleContext();
      if (!mounted) return;
      setState(() {
        _documents = documents;
        _warehouseId ??= context.defaultWarehouseId ??
            (context.warehouses.isNotEmpty ? context.warehouses.first.id : null);
        _loading = false;
      });
    } catch (e) {
      if (!mounted) return;
      setState(() {
        _error = e is ApiException ? e.message : 'تعذر تحميل مستندات التالف.';
        _loading = false;
      });
    }
  }

  Future<void> _search(String term) async {
    if (term.trim().isEmpty) {
      setState(() => _hits = []);
      return;
    }
    try {
      final hits = await widget.state.repository.searchSaleItems(term, limit: 15);
      if (!mounted) return;
      setState(() => _hits = hits);
    } catch (_) {
      if (!mounted) return;
      setState(() => _hits = []);
    }
  }

  void _addItem(SaleItemHit hit) {
    setState(() {
      _hits = [];
      _searchController.clear();
      _lines.add(DamageLine(itemId: hit.id, itemName: hit.name, quantity: 1));
    });
  }

  Future<void> _save() async {
    final reason = _reasonController.text.trim();
    if (reason.length < 5) {
      setState(() => _error = 'سبب التلف إلزامي (٥ حروف على الأقل).');
      return;
    }
    if (_lines.isEmpty) {
      setState(() => _error = 'أضف صنف واحد على الأقل للتالف.');
      return;
    }
    if (_warehouseId == null) {
      setState(() => _error = 'اختر المخزن أول.');
      return;
    }

    setState(() {
      _saving = true;
      _error = null;
    });

    try {
      final document = await widget.state.repository.createDamage(
        warehouseId: _warehouseId!,
        reason: reason,
        notes: _notesController.text,
        lines: _lines,
      );

      if (!mounted) return;
      setState(() {
        _saving = false;
        _notice = 'اتسجل مستند تالف ${document.number} بقيمة ${formatMoney(document.totalValue)}.';
        _lines.clear();
        _reasonController.clear();
        _notesController.clear();
      });
      await _load();
    } catch (e) {
      if (!mounted) return;
      setState(() {
        _saving = false;
        _error = e is ApiException ? e.message : 'تعذر حفظ مستند التالف.';
      });
    }
  }

  @override
  Widget build(BuildContext context) {
    if (_loading) {
      return const LoadingBox();
    }

    return ListView(
      padding: const EdgeInsets.all(12),
      children: [
        if (_error != null) _banner(_error!, CleverColors.dangerSoft, CleverColors.danger),
        if (_notice != null) _banner(_notice!, CleverColors.brandGreenSoft, CleverColors.brandGreen),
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
              const Text('مستند تالف جديد', style: TextStyle(fontSize: 14, fontWeight: FontWeight.bold)),
              const SizedBox(height: 10),
              TextField(
                controller: _reasonController,
                decoration: const InputDecoration(
                  labelText: 'سبب التلف *',
                  helperText: 'مثال: كسر أثناء الترتيب / انتهاء صلاحية',
                ),
              ),
              const SizedBox(height: 10),
              TextField(
                controller: _searchController,
                decoration: const InputDecoration(
                  labelText: 'ابحث عن الصنف',
                  prefixIcon: Icon(Icons.search),
                ),
                onChanged: _search,
              ),
              if (_hits.isNotEmpty)
                Container(
                  constraints: const BoxConstraints(maxHeight: 180),
                  child: ListView(
                    shrinkWrap: true,
                    children: _hits
                        .map((hit) => ListTile(
                              dense: true,
                              title: Text(hit.name),
                              subtitle: Text('${hit.code} · متاح ${formatQty(hit.availableQuantity)}'),
                              onTap: () => _addItem(hit),
                            ))
                        .toList(),
                  ),
                ),
              if (_lines.isNotEmpty) ...[
                const SizedBox(height: 8),
                ..._lines.map((line) => ListTile(
                      dense: true,
                      contentPadding: EdgeInsets.zero,
                      title: Text(line.itemName),
                      subtitle: Text('الكمية ${formatQty(line.quantity)}'),
                      trailing: IconButton(
                        icon: const Icon(Icons.close, size: 18),
                        onPressed: () => setState(() => _lines.remove(line)),
                      ),
                    )),
              ],
              const SizedBox(height: 8),
              TextField(
                controller: _notesController,
                decoration: const InputDecoration(labelText: 'ملاحظات (اختياري)'),
              ),
              const SizedBox(height: 12),
              SizedBox(
                width: double.infinity,
                child: FilledButton(
                  onPressed: _saving ? null : _save,
                  child: Text(_saving ? 'جاري الحفظ…' : 'حفظ المستند'),
                ),
              ),
            ],
          ),
        ),
        const SizedBox(height: 16),
        const Text('آخر مستندات التالف', style: TextStyle(fontSize: 14, fontWeight: FontWeight.bold)),
        const SizedBox(height: 6),
        if (_documents.isEmpty)
          const Padding(
            padding: EdgeInsets.symmetric(vertical: 24),
            child: Center(
              child: Text('مفيش مستندات تالف مسجلة.', style: TextStyle(color: CleverColors.textMuted)),
            ),
          )
        else
          ..._documents.map((doc) => Container(
                margin: const EdgeInsets.only(bottom: 8),
                padding: const EdgeInsets.all(10),
                decoration: BoxDecoration(
                  color: Colors.white,
                  borderRadius: BorderRadius.circular(10),
                  border: Border.all(color: const Color(0xFFE5E7EB)),
                ),
                child: Row(
                  children: [
                    Expanded(
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Text(doc.number, style: const TextStyle(fontSize: 13, fontWeight: FontWeight.bold)),
                          const SizedBox(height: 2),
                          Text(
                            [
                              doc.warehouseName,
                              if ((doc.reason ?? '').isNotEmpty) doc.reason!,
                              '${doc.lineCount} صنف',
                            ].join(' · '),
                            style: const TextStyle(fontSize: 11, color: CleverColors.textMuted),
                          ),
                        ],
                      ),
                    ),
                    Text(
                      formatMoney(doc.totalValue),
                      style: const TextStyle(fontSize: 13, fontWeight: FontWeight.bold, color: CleverColors.danger),
                    ),
                  ],
                ),
              )),
      ],
    );
  }

  Widget _banner(String message, Color background, Color foreground) => Container(
        margin: const EdgeInsets.only(bottom: 10),
        padding: const EdgeInsets.all(10),
        decoration: BoxDecoration(color: background, borderRadius: BorderRadius.circular(10)),
        child: Text(message, style: TextStyle(fontSize: 12, color: foreground)),
      );
}
