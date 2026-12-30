import 'package:flutter/material.dart';

import '../api/api_client.dart';
import '../data/app_state.dart';
import '../data/models.dart';
import '../theme/clever_theme.dart';
import '../widgets/ui.dart';

/// استلام مشتريات: البضاعة اللي وصلت من المورد.
/// الكميات والأسعار بتتعدل هنا قبل الحفظ — اللي وصل مش دايمًا اللي اتطلب.
class PurchaseReceiveScreen extends StatefulWidget {
  const PurchaseReceiveScreen({super.key, required this.state});

  final AppState state;

  @override
  State<PurchaseReceiveScreen> createState() => _PurchaseReceiveScreenState();
}

class _PurchaseReceiveScreenState extends State<PurchaseReceiveScreen> {
  final _searchController = TextEditingController();
  final _paidController = TextEditingController(text: '0');
  final _notesController = TextEditingController();

  List<SupplierBalance> _suppliers = [];
  List<PurchaseInvoiceRow> _invoices = [];
  List<SaleItemHit> _hits = [];
  final List<PurchaseReceiveLine> _lines = [];
  SupplierBalance? _supplier;
  String? _warehouseId;
  String _paymentType = 'cash';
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
    _searchController.dispose();
    _paidController.dispose();
    _notesController.dispose();
    super.dispose();
  }

  Future<void> _load() async {
    setState(() => _loading = true);
    try {
      final invoices = await widget.state.repository.purchaseInvoices();
      final suppliers = await widget.state.repository.suppliers();
      final context = await widget.state.repository.saleContext();
      if (!mounted) return;
      setState(() {
        _invoices = invoices;
        _suppliers = suppliers.data ?? const [];
        _warehouseId ??= context.defaultWarehouseId ??
            (context.warehouses.isNotEmpty ? context.warehouses.first.id : null);
        _loading = false;
        _error = null;
      });
    } catch (e) {
      if (!mounted) return;
      setState(() {
        _loading = false;
        _error = e is ApiException ? e.message : 'تعذر تحميل بيانات المشتريات.';
      });
    }
  }

  double get _total => _lines.fold(0, (sum, line) => sum + line.lineTotal);

  Future<void> _pickSupplier() async {
    final selected = await showModalBottomSheet<SupplierBalance>(
      context: context,
      isScrollControlled: true,
      builder: (sheetContext) => SizedBox(
        height: 420,
        child: ListView.separated(
          itemCount: _suppliers.length,
          separatorBuilder: (_, __) => const Divider(height: 1),
          itemBuilder: (_, index) {
            final supplier = _suppliers[index];
            return ListTile(
              title: Text(supplier.companyName.isEmpty ? supplier.name : supplier.companyName),
              subtitle: Text('عليه ${formatMoney(supplier.balance)}',
                  style: const TextStyle(fontSize: 11)),
              onTap: () => Navigator.of(sheetContext).pop(supplier),
            );
          },
        ),
      ),
    );

    if (selected != null) {
      setState(() => _supplier = selected);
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

  Future<void> _addItem(SaleItemHit hit) async {
    try {
      final details = await widget.state.repository.saleItem(hit.id);
      final unit = details.baseUnit ?? (details.units.isNotEmpty ? details.units.first : null);
      if (unit == null) {
        setState(() => _error = 'الصنف ${hit.name} من غير وحدة بيع.');
        return;
      }

      if (!mounted) return;
      setState(() {
        _hits = [];
        _searchController.clear();
        _lines.add(PurchaseReceiveLine(
          itemId: hit.id,
          itemName: hit.name,
          itemUnitId: unit.id,
          unitName: unit.name,
          quantity: 1,
          unitCost: 0,
        ));
      });
    } catch (e) {
      if (!mounted) return;
      setState(() => _error = e is ApiException ? e.message : 'تعذر قراءة الصنف.');
    }
  }

  Future<void> _editLine(int index) async {
    final line = _lines[index];
    final qtyController = TextEditingController(text: formatQty(line.quantity));
    final costController = TextEditingController(text: line.unitCost.toStringAsFixed(2));

    final saved = await showDialog<bool>(
      context: context,
      builder: (dialogContext) => AlertDialog(
        title: Text(line.itemName),
        content: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            TextField(
              controller: qtyController,
              keyboardType: const TextInputType.numberWithOptions(decimal: true),
              decoration: InputDecoration(labelText: 'الكمية الواصلة (${line.unitName})'),
            ),
            const SizedBox(height: 10),
            TextField(
              controller: costController,
              keyboardType: const TextInputType.numberWithOptions(decimal: true),
              decoration: const InputDecoration(labelText: 'سعر الشراء للوحدة'),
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
            child: const Text('حفظ'),
          ),
        ],
      ),
    );

    if (saved != true) return;

    final qty = double.tryParse(qtyController.text.trim());
    final cost = double.tryParse(costController.text.trim());

    if (qty == null || qty <= 0) {
      setState(() => _error = 'الكمية الواصلة لازم تكون أكبر من صفر.');
      return;
    }

    if (cost == null || cost < 0) {
      setState(() => _error = 'سعر الشراء لا يمكن يكون بالسالب.');
      return;
    }

    setState(() {
      _lines[index] = line.copyWith(quantity: qty, unitCost: cost);
      _error = null;
    });
  }

  Future<void> _save() async {
    if (_supplier == null) {
      setState(() => _error = 'اختر المورد الأول.');
      return;
    }
    if (_lines.isEmpty) {
      setState(() => _error = 'أضف صنف واحد على الأقل وصل من المورد.');
      return;
    }
    if (_warehouseId == null) {
      setState(() => _error = 'مفيش مخزن متاح للاستلام.');
      return;
    }

    final paid = double.tryParse(_paidController.text.trim()) ?? 0;
    if (paid < 0) {
      setState(() => _error = 'المدفوع لا يكون بالسالب.');
      return;
    }

    setState(() {
      _busy = true;
      _error = null;
    });

    try {
      final invoice = await widget.state.repository.receivePurchase(
        supplierId: _supplier!.supplierId,
        warehouseId: _warehouseId!,
        paymentType: _paymentType,
        paidAmount: paid,
        notes: _notesController.text,
        lines: _lines,
      );

      if (!mounted) return;
      setState(() {
        _busy = false;
        _notice = 'اتسجلت فاتورة شراء ${invoice.number} بإجمالي ${formatMoney(invoice.total)}.';
        _lines.clear();
        _paidController.text = '0';
        _notesController.clear();
      });
      await _load();
    } catch (e) {
      if (!mounted) return;
      setState(() {
        _busy = false;
        _error = e is ApiException ? e.message : 'تعذر حفظ استلام المشتريات.';
      });
    }
  }

  @override
  Widget build(BuildContext context) {
    if (_loading && _invoices.isEmpty) {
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
              const Text('استلام مشتريات', style: TextStyle(fontSize: 14, fontWeight: FontWeight.bold)),
              const SizedBox(height: 8),
              ListTile(
                contentPadding: EdgeInsets.zero,
                leading: const Icon(Icons.local_shipping_outlined),
                title: Text(_supplier == null
                    ? 'اختر المورد'
                    : (_supplier!.companyName.isEmpty ? _supplier!.name : _supplier!.companyName)),
                trailing: const Icon(Icons.chevron_left),
                onTap: _pickSupplier,
              ),
              TextField(
                controller: _searchController,
                decoration: const InputDecoration(
                  labelText: 'ابحث عن الصنف الواصل',
                  prefixIcon: Icon(Icons.search),
                ),
                onChanged: _search,
              ),
              if (_hits.isNotEmpty)
                Container(
                  constraints: const BoxConstraints(maxHeight: 170),
                  child: ListView(
                    shrinkWrap: true,
                    children: _hits
                        .map((hit) => ListTile(
                              dense: true,
                              title: Text(hit.name),
                              subtitle: Text(hit.code),
                              onTap: () => _addItem(hit),
                            ))
                        .toList(),
                  ),
                ),
              if (_lines.isNotEmpty) ...[
                const SizedBox(height: 8),
                ..._lines.asMap().entries.map((entry) => ListTile(
                      dense: true,
                      contentPadding: EdgeInsets.zero,
                      title: Text(entry.value.itemName),
                      subtitle: Text(
                        '${formatQty(entry.value.quantity)} ${entry.value.unitName} × ${formatMoney(entry.value.unitCost)} = ${formatMoney(entry.value.lineTotal)}',
                        style: const TextStyle(fontSize: 11),
                      ),
                      trailing: IconButton(
                        icon: const Icon(Icons.edit_outlined, size: 18),
                        onPressed: () => _editLine(entry.key),
                      ),
                    )),
              ],
              const SizedBox(height: 8),
              Wrap(
                spacing: 8,
                children: [
                  ChoiceChip(
                    label: const Text('كاش'),
                    selected: _paymentType == 'cash',
                    onSelected: (_) => setState(() => _paymentType = 'cash'),
                  ),
                  ChoiceChip(
                    label: const Text('آجل'),
                    selected: _paymentType == 'credit',
                    onSelected: (_) => setState(() => _paymentType = 'credit'),
                  ),
                ],
              ),
              const SizedBox(height: 8),
              TextField(
                controller: _paidController,
                keyboardType: const TextInputType.numberWithOptions(decimal: true),
                decoration: const InputDecoration(labelText: 'المدفوع للمورد'),
              ),
              const SizedBox(height: 8),
              TextField(
                controller: _notesController,
                decoration: const InputDecoration(labelText: 'ملاحظات (اختياري)'),
              ),
              const SizedBox(height: 10),
              Row(
                children: [
                  const Expanded(
                    child: Text('الإجمالي', style: TextStyle(fontSize: 12, color: CleverColors.textMuted)),
                  ),
                  Text(formatMoney(_total),
                      style: const TextStyle(fontSize: 15, fontWeight: FontWeight.bold)),
                ],
              ),
              const SizedBox(height: 10),
              SizedBox(
                width: double.infinity,
                child: FilledButton(
                  onPressed: _busy ? null : _save,
                  child: Text(_busy ? 'جاري الحفظ…' : 'حفظ الاستلام'),
                ),
              ),
            ],
          ),
        ),
        const SizedBox(height: 16),
        const Text('آخر فواتير الشراء', style: TextStyle(fontSize: 14, fontWeight: FontWeight.bold)),
        const SizedBox(height: 6),
        if (_invoices.isEmpty)
          const Padding(
            padding: EdgeInsets.symmetric(vertical: 24),
            child: Center(
              child: Text('مفيش فواتير شراء مسجلة.', style: TextStyle(color: CleverColors.textMuted)),
            ),
          )
        else
          ..._invoices.map((invoice) => Container(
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
                          Text(invoice.number, style: const TextStyle(fontSize: 13, fontWeight: FontWeight.bold)),
                          const SizedBox(height: 2),
                          Text(
                            [invoice.supplierName, invoice.paymentLabel, invoice.isPaid ? 'مسددة' : 'باقي عليها']
                                .where((v) => v.isNotEmpty)
                                .join(' · '),
                            style: const TextStyle(fontSize: 11, color: CleverColors.textMuted),
                          ),
                        ],
                      ),
                    ),
                    Text(formatMoney(invoice.total),
                        style: const TextStyle(fontSize: 13, fontWeight: FontWeight.bold)),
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
