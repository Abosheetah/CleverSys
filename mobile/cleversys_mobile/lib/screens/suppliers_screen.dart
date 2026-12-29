import 'package:flutter/material.dart';

import '../data/app_state.dart';
import '../data/models.dart';
import '../data/repository.dart';
import '../theme/clever_theme.dart';
import '../widgets/ui.dart';
import 'supplier_statement_screen.dart';

/// الموردون وأرصدتهم: إجمالي اللي علينا، ولكل مورد كشف حساب بالضغط.
class SuppliersScreen extends StatefulWidget {
  const SuppliersScreen({super.key, required this.state});

  final AppState state;

  @override
  State<SuppliersScreen> createState() => _SuppliersScreenState();
}

class _SuppliersScreenState extends State<SuppliersScreen> {
  LoadResult<List<SupplierBalance>>? _result;
  bool _loading = true;
  String _search = '';

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) => _load());
  }

  Future<void> _load() async {
    setState(() => _loading = true);
    final result = await widget.state.repository.suppliers();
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
        icon: Icons.local_shipping_outlined,
        onRetry: _load,
      );
    }

    final term = _search.trim();
    final all = result.data!;
    final rows = term.isEmpty
        ? all
        : all
            .where((s) =>
                s.name.contains(term) || s.companyName.contains(term) || s.code.contains(term) || s.mobile.contains(term))
            .toList();

    // الرصيد الموجب = علينا للمورد. بنجمع الموجب بس عشان الرقم يبقى «مستحق للموردين».
    final payable = all.fold<double>(0, (sum, s) => sum + (s.balance > 0 ? s.balance : 0));

    return RefreshIndicator(
      color: CleverColors.brandGreen,
      onRefresh: _load,
      child: ListView(
        physics: const AlwaysScrollableScrollPhysics(),
        padding: const EdgeInsets.all(14),
        children: [
          CacheBanner(fromCache: result.fromCache, cachedAt: result.cachedAt),
          const SizedBox(height: 14),
          MetricCard(
            title: 'مستحق للموردين',
            value: formatMoney(payable),
            subtitle: '${all.length} مورد',
            icon: Icons.local_shipping,
            accent: CleverColors.brandOrangeHover,
          ),
          const SizedBox(height: 14),
          TextField(
            onChanged: (value) => setState(() => _search = value),
            decoration: const InputDecoration(
              hintText: 'دوّر باسم المورد أو الكود',
              prefixIcon: Icon(Icons.search),
            ),
          ),
          const SizedBox(height: 12),
          if (rows.isEmpty)
            const CleverCard(
              child: Text('مفيش موردين مطابقين.', style: TextStyle(color: CleverColors.textMuted)),
            )
          else
            for (final supplier in rows) ...[
              _SupplierTile(supplier: supplier, state: widget.state),
              const SizedBox(height: 10),
            ],
          const SizedBox(height: 20),
        ],
      ),
    );
  }
}

class _SupplierTile extends StatelessWidget {
  const _SupplierTile({required this.supplier, required this.state});

  final SupplierBalance supplier;
  final AppState state;

  @override
  Widget build(BuildContext context) {
    final label = supplier.companyName.isEmpty ? supplier.name : supplier.companyName;

    return InkWell(
      borderRadius: BorderRadius.circular(kRadius),
      onTap: () => Navigator.of(context).push(
        MaterialPageRoute(
          builder: (_) => SupplierStatementScreen(
            state: state,
            supplierId: supplier.supplierId,
            title: label,
          ),
        ),
      ),
      child: CleverCard(
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Row(
              children: [
                Expanded(
                  child: Text(
                    label,
                    style: const TextStyle(fontSize: 15, fontWeight: FontWeight.w700, color: CleverColors.ink),
                    maxLines: 1,
                    overflow: TextOverflow.ellipsis,
                  ),
                ),
                Text(
                  formatMoney(supplier.balance),
                  style: TextStyle(
                    fontSize: 15,
                    fontWeight: FontWeight.w800,
                    color: supplier.balance > 0 ? CleverColors.danger : CleverColors.brandGreen,
                  ),
                ),
              ],
            ),
            const SizedBox(height: 6),
            Text(
              [
                if (supplier.code.isNotEmpty) supplier.code,
                if (supplier.mobile.isNotEmpty) supplier.mobile,
                if (!supplier.isActive) 'موقوف',
              ].join(' · '),
              style: const TextStyle(fontSize: 12, color: CleverColors.textMuted),
            ),
          ],
        ),
      ),
    );
  }
}
