import 'package:flutter/material.dart';

import '../data/app_state.dart';
import '../data/models.dart';
import '../data/repository.dart';
import '../theme/clever_theme.dart';
import '../widgets/ui.dart';

/// كشف حساب مورد: رصيد افتتاحي، الحركات (فاتورة مشتريات/سند صرف/مرتجع)، والرصيد الحالي.
class SupplierStatementScreen extends StatefulWidget {
  const SupplierStatementScreen({
    super.key,
    required this.state,
    required this.supplierId,
    required this.title,
  });

  final AppState state;
  final String supplierId;
  final String title;

  @override
  State<SupplierStatementScreen> createState() => _SupplierStatementScreenState();
}

class _SupplierStatementScreenState extends State<SupplierStatementScreen> {
  LoadResult<SupplierStatement>? _result;
  bool _loading = true;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) => _load());
  }

  Future<void> _load() async {
    setState(() => _loading = true);
    final result = await widget.state.repository.supplierStatement(widget.supplierId);
    if (!mounted) return;
    setState(() {
      _result = result;
      _loading = false;
    });
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(title: Text(widget.title)),
      body: _buildBody(),
    );
  }

  Widget _buildBody() {
    if (_loading && _result == null) {
      return const LoadingBox();
    }

    final result = _result;
    if (result == null || !result.hasData) {
      return StateMessage(
        message: result?.error ?? 'مفيش بيانات.',
        icon: Icons.receipt_long_outlined,
        onRetry: _load,
      );
    }

    final statement = result.data!;

    return RefreshIndicator(
      color: CleverColors.brandGreen,
      onRefresh: _load,
      child: ListView(
        physics: const AlwaysScrollableScrollPhysics(),
        padding: const EdgeInsets.all(14),
        children: [
          CacheBanner(fromCache: result.fromCache, cachedAt: result.cachedAt),
          const SizedBox(height: 14),
          Row(
            children: [
              Expanded(
                child: MetricCard(
                  title: 'رصيد افتتاحي',
                  value: formatMoney(statement.openingBalance),
                  icon: Icons.history,
                  accent: CleverColors.textMuted,
                ),
              ),
              const SizedBox(width: 12),
              Expanded(
                child: MetricCard(
                  title: 'الرصيد الحالي',
                  value: formatMoney(statement.closingBalance),
                  icon: Icons.account_balance,
                  accent: statement.closingBalance > 0 ? CleverColors.danger : CleverColors.brandGreen,
                ),
              ),
            ],
          ),
          const SizedBox(height: 16),
          if (statement.lines.isEmpty)
            const CleverCard(
              child: Text('مفيش حركات على المورد ده.', style: TextStyle(color: CleverColors.textMuted)),
            )
          else
            CleverCard(
              padding: EdgeInsets.zero,
              child: Column(
                children: [
                  for (var i = 0; i < statement.lines.length; i++) ...[
                    if (i > 0) const Divider(height: 1),
                    _StatementTile(line: statement.lines[i]),
                  ],
                ],
              ),
            ),
          const SizedBox(height: 20),
        ],
      ),
    );
  }
}

class _StatementTile extends StatelessWidget {
  const _StatementTile({required this.line});

  final SupplierStatementLine line;

  @override
  Widget build(BuildContext context) {
    final date = line.date;
    final dateLabel = date == null
        ? ''
        : '${date.year}/${date.month.toString().padLeft(2, '0')}/${date.day.toString().padLeft(2, '0')}';

    return ListTile(
      title: Text(
        line.description.isEmpty ? line.reference : line.description,
        style: const TextStyle(fontSize: 14, fontWeight: FontWeight.w600),
      ),
      subtitle: Text(
        [dateLabel, if (line.reference.isNotEmpty) line.reference].where((e) => e.isNotEmpty).join(' · '),
        style: const TextStyle(fontSize: 12, color: CleverColors.textMuted),
      ),
      trailing: Column(
        mainAxisAlignment: MainAxisAlignment.center,
        crossAxisAlignment: CrossAxisAlignment.end,
        children: [
          Text(
            formatMoney(line.debit > 0 ? line.debit : line.credit),
            style: TextStyle(
              fontSize: 14,
              fontWeight: FontWeight.w700,
              color: line.debit > 0 ? CleverColors.brandGreen : CleverColors.danger,
            ),
          ),
          Text(
            'الرصيد ${formatMoney(line.runningBalance)}',
            style: const TextStyle(fontSize: 11, color: CleverColors.textMuted),
          ),
        ],
      ),
    );
  }
}
