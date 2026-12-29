import 'package:flutter/material.dart';

import '../data/app_state.dart';
import '../data/models.dart';
import '../data/repository.dart';
import '../theme/clever_theme.dart';
import '../widgets/ui.dart';

/// حركة المخزون: إيه اللي دخل وإيه اللي طلع، وملخص سريع فوق.
/// قراءة بس — التسويات والتحويلات بتتعمل من مستنداتها.
class StockMovementsScreen extends StatefulWidget {
  const StockMovementsScreen({super.key, required this.state});

  final AppState state;

  @override
  State<StockMovementsScreen> createState() => _StockMovementsScreenState();
}

class _StockMovementsScreenState extends State<StockMovementsScreen> {
  LoadResult<StockMovements>? _result;
  bool _loading = true;
  String? _type;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) => _load());
  }

  Future<void> _load() async {
    setState(() => _loading = true);
    final result = await widget.state.repository.stockMovements(type: _type);
    if (!mounted) return;
    setState(() {
      _result = result;
      _loading = false;
    });
  }

  @override
  Widget build(BuildContext context) {
    if (_loading && _result == null) {
      return const LoadingBox();
    }

    final result = _result;
    if (result == null || !result.hasData) {
      return StateMessage(
        message: result?.error ?? 'مفيش حركة مخزون.',
        icon: Icons.cloud_off,
        onRetry: _load,
      );
    }

    final movements = result.data!;

    return RefreshIndicator(
      onRefresh: _load,
      child: ListView(
        padding: const EdgeInsets.all(12),
        children: [
          Container(
            padding: const EdgeInsets.all(12),
            decoration: BoxDecoration(
              color: Colors.white,
              borderRadius: BorderRadius.circular(12),
              border: Border.all(color: const Color(0xFFE5E7EB)),
            ),
            child: Row(
              children: [
                Expanded(child: _figure('داخل', formatQty(movements.inTotal), CleverColors.brandGreen)),
                Expanded(child: _figure('خارج', formatQty(movements.outTotal), CleverColors.danger)),
                Expanded(child: _figure('الصافي', formatQty(movements.netDelta), CleverColors.text)),
              ],
            ),
          ),
          const SizedBox(height: 12),
          Wrap(
            spacing: 8,
            children: [
              for (final option in const [
                ('', 'الكل'),
                ('PurchaseReceipt', 'شراء'),
                ('SalesIssue', 'بيع'),
                ('SalesReturn', 'مرتجع بيع'),
                ('PositiveAdjustment', 'تسوية زيادة'),
                ('NegativeAdjustment', 'تسوية عجز'),
                ('Wastage', 'تالف'),
                ('TransferIn', 'تحويل داخل'),
                ('TransferOut', 'تحويل خارج'),
              ])
                ChoiceChip(
                  label: Text(option.$2),
                  selected: (_type ?? '') == option.$1,
                  onSelected: (_) {
                    setState(() => _type = option.$1.isEmpty ? null : option.$1);
                    _load();
                  },
                ),
            ],
          ),
          const SizedBox(height: 12),
          if (movements.rows.isEmpty)
            const Padding(
              padding: EdgeInsets.symmetric(vertical: 32),
              child: Center(
                child: Text('مفيش حركة بالفلاتر دي.', style: TextStyle(color: CleverColors.textMuted)),
              ),
            )
          else
            ...movements.rows.take(200).map(_row),
        ],
      ),
    );
  }

  Widget _figure(String title, String value, Color color) => Column(
        children: [
          Text(title, style: const TextStyle(fontSize: 11, color: CleverColors.textMuted)),
          const SizedBox(height: 4),
          Text(value, style: TextStyle(fontSize: 15, fontWeight: FontWeight.bold, color: color)),
        ],
      );

  Widget _row(StockMovementRow row) => Container(
        margin: const EdgeInsets.only(bottom: 8),
        padding: const EdgeInsets.all(10),
        decoration: BoxDecoration(
          color: Colors.white,
          borderRadius: BorderRadius.circular(10),
          border: Border.all(color: const Color(0xFFE5E7EB)),
        ),
        child: Row(
          children: [
            Icon(
              row.isIn ? Icons.south_west : Icons.north_east,
              size: 18,
              color: row.isIn ? CleverColors.brandGreen : CleverColors.danger,
            ),
            const SizedBox(width: 8),
            Expanded(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text(row.itemName, style: const TextStyle(fontSize: 13, fontWeight: FontWeight.bold)),
                  const SizedBox(height: 2),
                  Text(
                    [
                      row.typeLabel,
                      if (row.warehouseName.isNotEmpty) row.warehouseName,
                      if ((row.reference ?? '').isNotEmpty) row.reference!,
                      _when(row.occurredAt),
                    ].join(' · '),
                    style: const TextStyle(fontSize: 11, color: CleverColors.textMuted),
                  ),
                ],
              ),
            ),
            Text(
              '${row.isIn ? '+' : ''}${formatQty(row.quantityDelta)}',
              style: TextStyle(
                fontSize: 14,
                fontWeight: FontWeight.bold,
                color: row.isIn ? CleverColors.brandGreen : CleverColors.danger,
              ),
            ),
          ],
        ),
      );

  static String _when(DateTime value) =>
      '${value.day}/${value.month} ${value.hour.toString().padLeft(2, '0')}:${value.minute.toString().padLeft(2, '0')}';
}
