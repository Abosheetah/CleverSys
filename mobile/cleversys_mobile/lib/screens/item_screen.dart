import 'package:flutter/material.dart';

import '../data/app_state.dart';
import '../data/models.dart';
import '../data/repository.dart';
import '../theme/clever_theme.dart';
import '../widgets/ui.dart';

class ItemScreen extends StatefulWidget {
  const ItemScreen({
    super.key,
    required this.state,
    required this.itemId,
    required this.title,
  });

  final AppState state;
  final String itemId;
  final String title;

  @override
  State<ItemScreen> createState() => _ItemScreenState();
}

class _ItemScreenState extends State<ItemScreen> {
  LoadResult<ItemDetails>? _result;
  bool _loading = true;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) => _load());
  }

  Future<void> _load() async {
    setState(() => _loading = true);
    final result = await widget.state.repository.item(widget.itemId);
    if (!mounted) return;
    setState(() {
      _result = result;
      _loading = false;
    });
  }

  /// إدارة الصنف من الموبايل: السعر بسجل تغييرات، إيقاف/تفعيل، وباركود إضافي.
  Widget _editActions(ItemDetails item) {
    return CleverCard(
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          const Text(
            'إدارة الصنف',
            style: TextStyle(fontSize: 14, fontWeight: FontWeight.w800, color: CleverColors.ink),
          ),
          const SizedBox(height: 8),
          Wrap(
            spacing: 8,
            runSpacing: 8,
            children: [
              OutlinedButton.icon(
                onPressed: () => _changePrice(item),
                icon: const Icon(Icons.sell_outlined, size: 18),
                label: const Text('تغيير السعر'),
              ),
              OutlinedButton.icon(
                onPressed: () => _toggleActive(item),
                icon: Icon(item.isActive ? Icons.block : Icons.check_circle_outline, size: 18),
                label: Text(item.isActive ? 'إيقاف الصنف' : 'تفعيل الصنف'),
              ),
              OutlinedButton.icon(
                onPressed: () => _addBarcode(item),
                icon: const Icon(Icons.qr_code_2, size: 18),
                label: const Text('إضافة باركود'),
              ),
              OutlinedButton.icon(
                onPressed: () => _showPriceHistory(item),
                icon: const Icon(Icons.history, size: 18),
                label: const Text('سجل الأسعار'),
              ),
            ],
          ),
        ],
      ),
    );
  }

  Future<void> _changePrice(ItemDetails item) async {
    final priceController = TextEditingController(
      text: (item.finalSellingPrice ?? item.sellingPrice).toStringAsFixed(2),
    );
    final reasonController = TextEditingController();

    final confirmed = await showDialog<bool>(
      context: context,
      builder: (context) => AlertDialog(
        title: const Text('تغيير سعر البيع'),
        content: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            TextField(
              controller: priceController,
              keyboardType: const TextInputType.numberWithOptions(decimal: true),
              decoration: const InputDecoration(labelText: 'السعر الجديد', suffixText: 'ج.م'),
            ),
            const SizedBox(height: 8),
            TextField(
              controller: reasonController,
              decoration: const InputDecoration(labelText: 'سبب التغيير (اختياري)'),
            ),
          ],
        ),
        actions: [
          TextButton(onPressed: () => Navigator.of(context).pop(false), child: const Text('إلغاء')),
          FilledButton(onPressed: () => Navigator.of(context).pop(true), child: const Text('احفظ')),
        ],
      ),
    );

    if (confirmed != true) return;

    final price = double.tryParse(priceController.text.trim().replaceAll(',', '.'));
    if (price == null || price < 0) {
      _toast('اكتب سعر صحيح.');
      return;
    }

    try {
      await widget.state.repository.changeItemPrice(
        itemId: item.itemId,
        newPrice: price,
        reason: reasonController.text.trim().isEmpty ? null : reasonController.text.trim(),
      );
      _toast('اتغير السعر واتسجل في سجل الأسعار.');
      await _load();
    } catch (e) {
      _toast('$e');
    }
  }

  Future<void> _toggleActive(ItemDetails item) async {
    try {
      final nowActive = await widget.state.repository.setItemActive(item.itemId, !item.isActive);
      _toast(nowActive ? 'الصنف اتفعّل.' : 'الصنف اتوقف.');
      await _load();
    } catch (e) {
      _toast('$e');
    }
  }

  Future<void> _addBarcode(ItemDetails item) async {
    final controller = TextEditingController();
    final confirmed = await showDialog<bool>(
      context: context,
      builder: (context) => AlertDialog(
        title: const Text('إضافة باركود'),
        content: TextField(
          controller: controller,
          keyboardType: TextInputType.number,
          decoration: const InputDecoration(labelText: 'الباركود'),
        ),
        actions: [
          TextButton(onPressed: () => Navigator.of(context).pop(false), child: const Text('إلغاء')),
          FilledButton(onPressed: () => Navigator.of(context).pop(true), child: const Text('أضف')),
        ],
      ),
    );

    if (confirmed != true) return;
    final code = controller.text.trim();
    if (code.isEmpty) {
      _toast('اكتب الباركود.');
      return;
    }

    try {
      await widget.state.repository.addItemBarcode(item.itemId, code);
      _toast('الباركود اتضاف.');
    } catch (e) {
      _toast('$e');
    }
  }

  Future<void> _showPriceHistory(ItemDetails item) async {
    List<PriceChangeRow> rows;
    try {
      rows = await widget.state.repository.itemPriceHistory(item.itemId);
    } catch (e) {
      _toast('$e');
      return;
    }

    if (!mounted) return;
    await showDialog<void>(
      context: context,
      builder: (context) => AlertDialog(
        title: const Text('سجل تغييرات السعر'),
        content: SizedBox(
          width: double.maxFinite,
          child: rows.isEmpty
              ? const Text('مفيش تغييرات مسجلة.')
              : ListView(
                  shrinkWrap: true,
                  children: rows
                      .map((row) => ListTile(
                            dense: true,
                            title: Text('${formatMoney(row.oldPrice)} ← ${formatMoney(row.newPrice)}'),
                            subtitle: Text(
                              '${formatDate(row.changedAt)}${row.changedBy.isEmpty ? '' : ' — ${row.changedBy}'}'
                              '${row.reason == null ? '' : ' — ${row.reason}'}',
                            ),
                          ))
                      .toList(),
                ),
        ),
        actions: [
          TextButton(onPressed: () => Navigator.of(context).pop(), child: const Text('تم')),
        ],
      ),
    );
  }

  void _toast(String message) {
    if (!mounted) return;
    ScaffoldMessenger.of(context).showSnackBar(SnackBar(content: Text(message)));
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(title: Text(widget.title)),
      body: Builder(
        builder: (context) {
          if (_loading && _result == null) {
            return const LoadingBox();
          }

          final result = _result;
          if (result == null || !result.hasData) {
            return StateMessage(
              message: result?.error ?? 'مفيش بيانات.',
              icon: Icons.inventory_2_outlined,
              onRetry: _load,
            );
          }

          final item = result.data!;

          return RefreshIndicator(
            color: CleverColors.brandGreen,
            onRefresh: _load,
            child: ListView(
              physics: const AlwaysScrollableScrollPhysics(),
              padding: const EdgeInsets.all(14),
              children: [
                CacheBanner(fromCache: result.fromCache, cachedAt: result.cachedAt),
                const SizedBox(height: 14),
                _editActions(item),
                const SizedBox(height: 12),
                CleverCard(
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(
                        item.name,
                        style: const TextStyle(fontSize: 17, fontWeight: FontWeight.w800, color: CleverColors.ink),
                      ),
                      const SizedBox(height: 4),
                      Text(
                        '${item.code} · ${item.unitName.isEmpty ? 'وحدة' : item.unitName}',
                        style: const TextStyle(fontSize: 12, color: CleverColors.textMuted),
                      ),
                      const SizedBox(height: 14),
                      Row(
                        children: [
                          Expanded(
                            child: MetricCard(
                              title: 'الرصيد الحالي',
                              value: formatQty(item.quantity),
                              accent: item.quantity <= 0 ? CleverColors.danger : CleverColors.brandGreen,
                            ),
                          ),
                          const SizedBox(width: 12),
                          Expanded(
                            child: MetricCard(
                              title: 'سعر البيع',
                              value: formatMoney(item.finalSellingPrice ?? item.sellingPrice),
                              accent: CleverColors.brandGreenDeep,
                            ),
                          ),
                        ],
                      ),
                      if (!item.isActive) ...[
                        const SizedBox(height: 12),
                        Container(
                          padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 6),
                          decoration: BoxDecoration(
                            color: CleverColors.brandOrangeSoft,
                            borderRadius: BorderRadius.circular(kRadiusXs),
                          ),
                          child: const Text(
                            'الصنف موقوف — مش متاح للبيع',
                            style: TextStyle(fontSize: 12, fontWeight: FontWeight.w700, color: CleverColors.brandOrangeHover),
                          ),
                        ),
                      ],
                      if (item.expiryDate != null) ...[
                        const SizedBox(height: 10),
                        Text(
                          'تاريخ الانتهاء: ${formatDate(item.expiryDate)}',
                          style: const TextStyle(fontSize: 12, color: CleverColors.textMuted),
                        ),
                      ],
                    ],
                  ),
                ),
                const SizedBox(height: 18),
                const Text(
                  'الرصيد في المخازن',
                  style: TextStyle(fontSize: 15, fontWeight: FontWeight.w800, color: CleverColors.ink),
                ),
                const SizedBox(height: 8),
                if (item.stocks.isEmpty)
                  const CleverCard(child: Text('مفيش أرصدة في مخازن.', style: TextStyle(color: CleverColors.textMuted)))
                else
                  CleverCard(
                    padding: EdgeInsets.zero,
                    child: Column(
                      children: [
                        for (var i = 0; i < item.stocks.length; i++) ...[
                          if (i > 0) const Divider(height: 1),
                          ListTile(
                            dense: true,
                            title: Text(
                              item.stocks[i].warehouseName.isEmpty ? 'مخزن' : item.stocks[i].warehouseName,
                              style: const TextStyle(fontSize: 13, fontWeight: FontWeight.w600),
                            ),
                            subtitle: Text(
                              'متاح ${formatQty(item.stocks[i].availableQuantity)} · حد الخطر ${formatQty(item.stocks[i].dangerQuantity)}',
                              style: const TextStyle(fontSize: 11, color: CleverColors.textMuted),
                            ),
                            trailing: Text(
                              formatQty(item.stocks[i].quantity),
                              style: const TextStyle(fontWeight: FontWeight.w800, color: CleverColors.brandGreen),
                            ),
                          ),
                        ],
                      ],
                    ),
                  ),
                const SizedBox(height: 24),
              ],
            ),
          );
        },
      ),
    );
  }
}
