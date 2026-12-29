import 'package:flutter/material.dart';

import '../api/api_client.dart';
import '../data/app_state.dart';
import '../data/models.dart';
import '../theme/clever_theme.dart';
import '../widgets/ui.dart';

/// الصلاحية: الأصناف اللي قربت تنتهي أو انتهت، وتعديل تاريخ الصلاحية من الموبايل.
class ExpiryScreen extends StatefulWidget {
  const ExpiryScreen({super.key, required this.state});

  final AppState state;

  @override
  State<ExpiryScreen> createState() => _ExpiryScreenState();
}

class _ExpiryScreenState extends State<ExpiryScreen> {
  static const _windows = [7, 30, 90];

  List<ExpiringItem> _items = [];
  int _window = 30;
  bool _loading = true;
  String? _error;
  String? _notice;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) => _load());
  }

  Future<void> _load() async {
    setState(() => _loading = true);
    try {
      final items = await widget.state.repository.expiringItems(days: _window);
      if (!mounted) return;
      setState(() {
        _items = items;
        _loading = false;
        _error = null;
      });
    } catch (e) {
      if (!mounted) return;
      setState(() {
        _loading = false;
        _error = e is ApiException ? e.message : 'تعذر تحميل الأصناف.';
      });
    }
  }

  Future<void> _editExpiry(ExpiringItem item) async {
    final now = DateTime.now();
    var expiry = item.expiryDate ?? now;

    final picked = await showDatePicker(
      context: context,
      initialDate: expiry.isBefore(now) ? now : expiry,
      firstDate: DateTime(now.year - 5),
      lastDate: DateTime(now.year + 10),
      helpText: 'تاريخ انتهاء الصلاحية',
    );

    if (picked == null) return;

    try {
      final updated = await widget.state.repository.setItemExpiry(
        itemId: item.itemId,
        productionDate: item.productionDate,
        expiryDate: picked,
      );
      if (!mounted) return;
      setState(() {
        _notice = 'اتحفظ تاريخ الصلاحية لـ${updated.name}: ${_date(updated.expiryDate)}';
        _error = null;
      });
      await _load();
    } catch (e) {
      if (!mounted) return;
      setState(() => _error = e is ApiException ? e.message : 'تعذر حفظ التاريخ.');
    }
  }

  @override
  Widget build(BuildContext context) {
    if (_loading && _items.isEmpty) {
      return const LoadingBox();
    }

    return RefreshIndicator(
      onRefresh: _load,
      child: ListView(
        padding: const EdgeInsets.all(12),
        children: [
          if (_error != null)
            _banner(_error!, CleverColors.dangerSoft, CleverColors.danger),
          if (_notice != null)
            _banner(_notice!, CleverColors.brandGreenSoft, CleverColors.brandGreen),
          Wrap(
            spacing: 8,
            children: [
              for (final days in _windows)
                ChoiceChip(
                  label: Text('$days يوم'),
                  selected: _window == days,
                  onSelected: (_) {
                    setState(() => _window = days);
                    _load();
                  },
                ),
            ],
          ),
          const SizedBox(height: 12),
          if (_items.isEmpty)
            const Padding(
              padding: EdgeInsets.symmetric(vertical: 32),
              child: Center(
                child: Text(
                  'مفيش أصناف قربت تنتهي في الفترة دي.',
                  style: TextStyle(color: CleverColors.textMuted),
                ),
              ),
            )
          else
            ..._items.map((item) => Container(
                  margin: const EdgeInsets.only(bottom: 8),
                  padding: const EdgeInsets.all(10),
                  decoration: BoxDecoration(
                    color: Colors.white,
                    borderRadius: BorderRadius.circular(10),
                    border: Border.all(
                      color: item.isExpired ? CleverColors.danger : const Color(0xFFE5E7EB),
                    ),
                  ),
                  child: Row(
                    children: [
                      Expanded(
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            Text(item.name,
                                style: const TextStyle(fontSize: 13, fontWeight: FontWeight.bold)),
                            const SizedBox(height: 2),
                            Text(
                              '${item.code} · ${item.daysLeftLabel} · متاح ${formatQty(item.availableQuantity)}',
                              style: TextStyle(
                                fontSize: 11,
                                color: item.isExpired ? CleverColors.danger : CleverColors.textMuted,
                              ),
                            ),
                          ],
                        ),
                      ),
                      TextButton(
                        onPressed: () => _editExpiry(item),
                        child: const Text('تعديل'),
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

  static String _date(DateTime? value) =>
      value == null ? '—' : '${value.day}/${value.month}/${value.year}';
}
