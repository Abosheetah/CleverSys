import 'package:flutter/material.dart';

import '../data/app_state.dart';
import '../data/models.dart';
import '../data/repository.dart';
import '../services/report_pager.dart';
import '../services/share_image_service.dart';
import '../theme/clever_theme.dart';
import '../widgets/share_card.dart';
import '../widgets/ui.dart';

/// الخزنة وحركة النقدية: رصيد افتتاحي، داخل، خارج، والرصيد الحالي مع الحركات.
class TreasuryScreen extends StatefulWidget {
  const TreasuryScreen({super.key, required this.state});

  final AppState state;

  @override
  State<TreasuryScreen> createState() => _TreasuryScreenState();
}

class _TreasuryScreenState extends State<TreasuryScreen> {
  LoadResult<TreasuryReport>? _result;
  bool _loading = true;
  bool _sharing = false;

  static const ShareImageService _imageShare = ShareImageService();
  static const int _rowsPerPage = 25;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) => _load());
  }

  Future<void> _load() async {
    setState(() => _loading = true);
    final result = await widget.state.repository.treasury();
    if (!mounted) return;
    setState(() {
      _result = result;
      _loading = false;
    });
  }

  @override
  Widget build(BuildContext context) {
    final report = _result?.data;

    return Scaffold(
      appBar: AppBar(
        title: const Text('الخزنة'),
        actions: [
          if (report != null)
            IconButton(
              tooltip: 'مشاركة تقرير الخزنة كصورة',
              onPressed: _sharing ? null : _shareTreasuryImage,
              icon: _sharing
                  ? const SizedBox(width: 18, height: 18, child: CircularProgressIndicator(strokeWidth: 2))
                  : const Icon(Icons.image_outlined),
            ),
        ],
      ),
      body: _buildBody(),
    );
  }

  /// تقرير الخزنة كصور: صفحة لكل ٢٥ حركة، مع الرصيد الافتتاحي والختامي في كل صفحة.
  Future<void> _shareTreasuryImage() async {
    final report = _result?.data;
    if (report == null || _sharing) return;

    setState(() => _sharing = true);
    try {
      final meta = <String>[
        'رصيد افتتاحي: ${ShareCard.isolate(formatMoney(report.openingBalance))} ج.م.',
        'وارد: ${ShareCard.isolate(formatMoney(report.inTotal))} ج.م.',
        'صادر: ${ShareCard.isolate(formatMoney(report.outTotal))} ج.م.',
        'الرصيد الحالي: ${ShareCard.isolate(formatMoney(report.closingBalance))} ج.م.',
      ];

      final pages = paginate<TreasuryRow>(report.rows, _rowsPerPage);
      final widgets = <Widget>[];

      if (pages.isEmpty) {
        widgets.add(ShareCard(
          title: 'تقرير الخزنة',
          meta: meta,
          totals: const <MapEntry<String, String>>[
            MapEntry<String, String>('مفيش حركات نقد في الفترة دي', ''),
          ],
          footer: 'كليفر — تقرير من تطبيق الموبايل',
        ));
      } else {
        for (var index = 0; index < pages.length; index++) {
          final rows = pages[index]
              .map((row) => <String>[
                    '${ShareCard.isolate(formatDate(row.postingDate))} · ${row.reference}\n${row.description}',
                    row.inAmount > 0 ? formatMoney(row.inAmount) : '—',
                    row.outAmount > 0 ? formatMoney(row.outAmount) : '—',
                    formatMoney(row.runningBalance),
                  ])
              .toList();

          widgets.add(ShareCard(
            title: 'تقرير الخزنة',
            meta: meta,
            columns: const <String>['الحركة', 'وارد', 'صادر', 'الرصيد'],
            rowFlex: const <int>[6, 2, 2, 2],
            rows: rows,
            totals: <MapEntry<String, String>>[
              MapEntry<String, String>('إجمالي الوارد', '${formatMoney(report.inTotal)} ج.م.'),
              MapEntry<String, String>('إجمالي الصادر', '${formatMoney(report.outTotal)} ج.م.'),
              MapEntry<String, String>('الرصيد الختامي', '${formatMoney(report.closingBalance)} ج.م.'),
            ],
            footer: 'كليفر — تقرير من تطبيق الموبايل',
            pageInfo: pageLabel(index, pages.length),
          ));
        }
      }

      await _imageShare.sharePages(
        context,
        widgets,
        fileNamePrefix: 'treasury_report',
        subject: 'تقرير الخزنة',
      );
    } catch (e) {
      if (mounted) {
        ScaffoldMessenger.of(context).showSnackBar(
          SnackBar(content: Text('تعذر تجهيز صورة التقرير: $e')),
        );
      }
    } finally {
      if (mounted) setState(() => _sharing = false);
    }
  }

  Widget _buildBody() {
    if (_loading && _result == null) {
      return const LoadingBox();
    }

    final result = _result;
    if (result == null || !result.hasData) {
      return StateMessage(
        message: result?.error ?? 'مفيش بيانات.',
        icon: Icons.savings_outlined,
        onRetry: _load,
      );
    }

    final report = result.data!;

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
            title: 'الرصيد الحالي',
            value: formatMoney(report.closingBalance),
            subtitle: 'افتتاحي ${formatMoney(report.openingBalance)}',
            icon: Icons.account_balance_wallet,
            accent: CleverColors.brandGreenDeep,
          ),
          const SizedBox(height: 12),
          Row(
            children: [
              Expanded(
                child: MetricCard(
                  title: 'داخل',
                  value: formatMoney(report.inTotal),
                  icon: Icons.south_west,
                  accent: CleverColors.brandGreen,
                ),
              ),
              const SizedBox(width: 12),
              Expanded(
                child: MetricCard(
                  title: 'خارج',
                  value: formatMoney(report.outTotal),
                  icon: Icons.north_east,
                  accent: CleverColors.danger,
                ),
              ),
            ],
          ),
          const SizedBox(height: 18),
          const Text(
            'حركة النقدية',
            style: TextStyle(fontSize: 15, fontWeight: FontWeight.w800, color: CleverColors.ink),
          ),
          const SizedBox(height: 10),
          if (report.rows.isEmpty)
            const CleverCard(
              child: Text('مفيش حركات نقدية.', style: TextStyle(color: CleverColors.textMuted)),
            )
          else
            CleverCard(
              padding: EdgeInsets.zero,
              child: Column(
                children: [
                  for (var i = 0; i < report.rows.length; i++) ...[
                    if (i > 0) const Divider(height: 1),
                    _MovementTile(row: report.rows[i]),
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

class _MovementTile extends StatelessWidget {
  const _MovementTile({required this.row});

  final TreasuryRow row;

  @override
  Widget build(BuildContext context) {
    final date = row.postingDate;
    final dateLabel = date == null
        ? ''
        : '${date.year}/${date.month.toString().padLeft(2, '0')}/${date.day.toString().padLeft(2, '0')}';

    final isIn = row.inAmount > 0;

    return ListTile(
      title: Text(
        row.description.isEmpty ? row.reference : row.description,
        style: const TextStyle(fontSize: 14, fontWeight: FontWeight.w600),
        maxLines: 1,
        overflow: TextOverflow.ellipsis,
      ),
      subtitle: Text(
        [dateLabel, if (row.reference.isNotEmpty) row.reference].where((e) => e.isNotEmpty).join(' · '),
        style: const TextStyle(fontSize: 12, color: CleverColors.textMuted),
      ),
      trailing: Column(
        mainAxisAlignment: MainAxisAlignment.center,
        crossAxisAlignment: CrossAxisAlignment.end,
        children: [
          Text(
            '${isIn ? '+' : '−'}${formatMoney(isIn ? row.inAmount : row.outAmount)}',
            style: TextStyle(
              fontSize: 14,
              fontWeight: FontWeight.w700,
              color: isIn ? CleverColors.brandGreen : CleverColors.danger,
            ),
          ),
          Text(
            'الرصيد ${formatMoney(row.runningBalance)}',
            style: const TextStyle(fontSize: 11, color: CleverColors.textMuted),
          ),
        ],
      ),
    );
  }
}
