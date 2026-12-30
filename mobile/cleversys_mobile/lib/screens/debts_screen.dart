import 'package:flutter/material.dart';

import '../data/app_state.dart';
import '../data/models.dart';
import '../data/repository.dart';
import '../services/report_pager.dart';
import '../services/share_image_service.dart';
import '../theme/clever_theme.dart';
import '../widgets/share_card.dart';
import '../widgets/ui.dart';
import 'customer_screen.dart';

class DebtsScreen extends StatefulWidget {
  const DebtsScreen({super.key, required this.state});

  final AppState state;

  @override
  State<DebtsScreen> createState() => _DebtsScreenState();
}

class _DebtsScreenState extends State<DebtsScreen> {
  LoadResult<List<CustomerDebt>>? _result;
  bool _loading = true;
  bool _sharing = false;
  String _search = '';

  static const ShareImageService _imageShare = ShareImageService();
  static const int _rowsPerPage = 25;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) => _load());
  }

  Future<void> _load() async {
    setState(() => _loading = true);
    final result = await widget.state.repository.debts();
    if (!mounted) return;
    setState(() {
      _result = result;
      _loading = false;
    });
  }

  /// المديونيات كصور: صفحة لكل ٢٥ عميل، مع الإجمالي في كل صفحة.
  Future<void> _shareDebtsImage(List<CustomerDebt> rows, double total) async {
    if (_sharing) return;

    setState(() => _sharing = true);
    try {
      final pages = paginate<CustomerDebt>(rows, _rowsPerPage);
      final widgets = <Widget>[];

      if (pages.isEmpty) {
        widgets.add(ShareCard(
          title: 'مديونيات العملاء',
          meta: <String>['إجمالي المديونيات: ${ShareCard.isolate(formatMoney(total))} ج.م.'],
          totals: const <MapEntry<String, String>>[
            MapEntry<String, String>('مفيش عملاء عليهم فلوس', ''),
          ],
          footer: 'كليفر — تقرير من تطبيق الموبايل',
        ));
      } else {
        for (var index = 0; index < pages.length; index++) {
          final tableRows = pages[index]
              .map((customer) => <String>[
                    customer.name,
                    customer.mobile.isEmpty ? '—' : ShareCard.isolate(customer.mobile),
                    formatMoney(customer.balance),
                    customer.overCreditLimit ? 'تجاوز الحد' : '—',
                  ])
              .toList();

          widgets.add(ShareCard(
            title: 'مديونيات العملاء',
            meta: <String>[
              'إجمالي المديونيات: ${ShareCard.isolate(formatMoney(total))} ج.م.',
              'عدد العملاء: ${rows.length}',
            ],
            columns: const <String>['العميل', 'الموبايل', 'المديونية', 'حد الائتمان'],
            rowFlex: const <int>[4, 3, 2, 2],
            rows: tableRows,
            totals: <MapEntry<String, String>>[
              MapEntry<String, String>('الإجمالي', '${formatMoney(total)} ج.م.'),
            ],
            footer: 'كليفر — تقرير من تطبيق الموبايل',
            pageInfo: pageLabel(index, pages.length),
          ));
        }
      }

      await _imageShare.sharePages(
        context,
        widgets,
        fileNamePrefix: 'debts_report',
        subject: 'مديونيات العملاء',
      );
    } catch (e) {
      if (mounted) {
        ScaffoldMessenger.of(context).showSnackBar(
          SnackBar(content: Text('تعذر تجهيز صورة المديونيات: $e')),
        );
      }
    } finally {
      if (mounted) setState(() => _sharing = false);
    }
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
        icon: Icons.account_balance_wallet_outlined,
        onRetry: _load,
      );
    }

    final term = _search.trim();
    final all = result.data!;
    final rows = term.isEmpty
        ? all
        : all.where((c) => c.name.contains(term) || c.mobile.contains(term) || c.code.contains(term)).toList();

    final total = all.fold<double>(0, (sum, c) => sum + c.balance);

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
            title: 'إجمالي المديونيات',
            value: formatMoney(total),
            subtitle: '${all.length} عميل عليه فلوس',
            icon: Icons.summarize,
            accent: CleverColors.brandOrangeHover,
          ),
          const SizedBox(height: 14),
          TextField(
            onChanged: (value) => setState(() => _search = value),
            decoration: const InputDecoration(
              hintText: 'دوّر باسم العميل أو الموبايل',
              prefixIcon: Icon(Icons.search),
            ),
          ),
          const SizedBox(height: 12),
          Align(
            alignment: AlignmentDirectional.centerStart,
            child: FilledButton.icon(
              onPressed: _sharing ? null : () => _shareDebtsImage(rows, total),
              icon: _sharing
                  ? const SizedBox(width: 16, height: 16, child: CircularProgressIndicator(strokeWidth: 2))
                  : const Icon(Icons.image_outlined, size: 18),
              label: Text(_sharing ? 'جارٍ التجهيز…' : 'مشاركة المديونيات كصورة'),
            ),
          ),
          const SizedBox(height: 12),
          if (rows.isEmpty)
            const CleverCard(
              child: Text('مفيش عملاء مطابقين.', style: TextStyle(color: CleverColors.textMuted)),
            )
          else
            for (final customer in rows) ...[
              _DebtTile(customer: customer, state: widget.state),
              const SizedBox(height: 10),
            ],
          const SizedBox(height: 20),
        ],
      ),
    );
  }
}

class _DebtTile extends StatelessWidget {
  const _DebtTile({required this.customer, required this.state});

  final CustomerDebt customer;
  final AppState state;

  @override
  Widget build(BuildContext context) {
    return InkWell(
      borderRadius: BorderRadius.circular(kRadius),
      onTap: () => Navigator.of(context).push(
        MaterialPageRoute(
          builder: (_) => CustomerScreen(state: state, customerId: customer.customerId, title: customer.name),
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
                    customer.name,
                    style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 15, color: CleverColors.ink),
                  ),
                ),
                Text(
                  formatMoney(customer.balance),
                  style: const TextStyle(
                    fontWeight: FontWeight.w800,
                    fontSize: 16,
                    color: CleverColors.brandOrangeHover,
                  ),
                ),
              ],
            ),
            const SizedBox(height: 6),
            Row(
              children: [
                Expanded(
                  child: Text(
                    customer.mobile.isEmpty ? customer.code : '${customer.code} · ${customer.mobile}',
                    style: const TextStyle(fontSize: 12, color: CleverColors.textMuted),
                  ),
                ),
                if (customer.overCreditLimit)
                  Container(
                    padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 3),
                    decoration: BoxDecoration(
                      color: CleverColors.dangerSoft,
                      borderRadius: BorderRadius.circular(20),
                    ),
                    child: const Text(
                      'تجاوز حد الائتمان',
                      style: TextStyle(fontSize: 11, fontWeight: FontWeight.w700, color: CleverColors.danger),
                    ),
                  )
                else if (customer.lastInvoiceDate != null)
                  Text(
                    'آخر فاتورة ${formatDate(customer.lastInvoiceDate)}',
                    style: const TextStyle(fontSize: 11, color: CleverColors.textMuted),
                  ),
              ],
            ),
          ],
        ),
      ),
    );
  }
}
