import 'package:flutter/material.dart';

import '../data/app_state.dart';
import '../data/models.dart';
import '../data/repository.dart';
import '../theme/clever_theme.dart';
import '../widgets/ui.dart';
import 'item_screen.dart';

class LowStockScreen extends StatefulWidget {
  const LowStockScreen({super.key, required this.state});

  final AppState state;

  @override
  State<LowStockScreen> createState() => _LowStockScreenState();
}

class _LowStockScreenState extends State<LowStockScreen> {
  LoadResult<List<LowStockItem>>? _result;
  bool _loading = true;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) => _load());
  }

  Future<void> _load() async {
    setState(() => _loading = true);
    final result = await widget.state.repository.lowStock();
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
        message: result?.error ?? 'مفيش بيانات.',
        icon: Icons.inventory_2_outlined,
        onRetry: _load,
      );
    }

    final items = result.data!;

    return RefreshIndicator(
      color: CleverColors.brandGreen,
      onRefresh: _load,
      child: ListView(
        physics: const AlwaysScrollableScrollPhysics(),
        padding: const EdgeInsets.all(14),
        children: [
          CacheBanner(fromCache: result.fromCache, cachedAt: result.cachedAt),
          const SizedBox(height: 14),
          if (items.isEmpty)
            const CleverCard(
              child: Text(
                'مفيش أصناف ناقصة دلوقتي 👌',
                style: TextStyle(color: CleverColors.textMuted),
              ),
            )
          else
            for (final item in items) ...[
              _LowStockTile(item: item, state: widget.state),
              const SizedBox(height: 10),
            ],
          const SizedBox(height: 20),
        ],
      ),
    );
  }
}

class _LowStockTile extends StatelessWidget {
  const _LowStockTile({required this.item, required this.state});

  final LowStockItem item;
  final AppState state;

  @override
  Widget build(BuildContext context) {
    final color = item.isOut ? CleverColors.danger : CleverColors.brandOrangeHover;

    return InkWell(
      borderRadius: BorderRadius.circular(kRadius),
      onTap: () => Navigator.of(context).push(
        MaterialPageRoute(
          builder: (_) => ItemScreen(state: state, itemId: item.itemId, title: item.name),
        ),
      ),
      child: CleverCard(
        child: Row(
          children: [
            Container(
              width: 46,
              height: 46,
              alignment: Alignment.center,
              decoration: BoxDecoration(
                color: item.isOut ? CleverColors.dangerSoft : CleverColors.brandOrangeSoft,
                borderRadius: BorderRadius.circular(kRadiusXs),
              ),
              child: Text(
                formatQty(item.quantity),
                style: TextStyle(fontWeight: FontWeight.w800, color: color, fontSize: 14),
              ),
            ),
            const SizedBox(width: 12),
            Expanded(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text(
                    item.name,
                    style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 14, color: CleverColors.ink),
                  ),
                  const SizedBox(height: 3),
                  Text(
                    '${item.code} · ${item.unitName.isEmpty ? 'وحدة' : item.unitName}',
                    style: const TextStyle(fontSize: 12, color: CleverColors.textMuted),
                  ),
                ],
              ),
            ),
            Column(
              crossAxisAlignment: CrossAxisAlignment.end,
              children: [
                Container(
                  padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 3),
                  decoration: BoxDecoration(
                    color: item.isOut ? CleverColors.dangerSoft : CleverColors.brandOrangeSoft,
                    borderRadius: BorderRadius.circular(20),
                  ),
                  child: Text(
                    item.isOut ? 'خلص' : 'قرب يخلص',
                    style: TextStyle(fontSize: 11, fontWeight: FontWeight.w700, color: color),
                  ),
                ),
                const SizedBox(height: 4),
                Text(
                  formatMoney(item.sellingPrice),
                  style: const TextStyle(fontSize: 12, color: CleverColors.textMuted),
                ),
              ],
            ),
          ],
        ),
      ),
    );
  }
}
