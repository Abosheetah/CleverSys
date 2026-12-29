import 'package:flutter/material.dart';

import '../data/app_state.dart';
import '../data/models.dart';
import '../data/repository.dart';
import '../theme/clever_theme.dart';
import '../widgets/ui.dart';
import 'sale_return_screen.dart';
import 'voucher_form_screen.dart';

class CustomerScreen extends StatefulWidget {
  const CustomerScreen({
    super.key,
    required this.state,
    required this.customerId,
    required this.title,
  });

  final AppState state;
  final String customerId;
  final String title;

  @override
  State<CustomerScreen> createState() => _CustomerScreenState();
}

class _CustomerScreenState extends State<CustomerScreen> {
  LoadResult<CustomerSummary>? _result;
  bool _loading = true;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) => _load());
  }

  Future<void> _load() async {
    setState(() => _loading = true);
    final result = await widget.state.repository.customer(widget.customerId);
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
      body: Builder(
        builder: (context) {
          if (_loading && _result == null) {
            return const LoadingBox();
          }

          final result = _result;
          if (result == null || !result.hasData) {
            return StateMessage(
              message: result?.error ?? 'مفيش بيانات.',
              icon: Icons.person_outline,
              onRetry: _load,
            );
          }

          final c = result.data!;

          return RefreshIndicator(
            color: CleverColors.brandGreen,
            onRefresh: _load,
            child: ListView(
              physics: const AlwaysScrollableScrollPhysics(),
              padding: const EdgeInsets.all(14),
              children: [
                CacheBanner(fromCache: result.fromCache, cachedAt: result.cachedAt),
                const SizedBox(height: 14),
                CleverCard(
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(
                        c.companyName.isEmpty ? c.name : c.companyName,
                        style: const TextStyle(fontSize: 17, fontWeight: FontWeight.w800, color: CleverColors.ink),
                      ),
                      if (c.companyName.isNotEmpty && c.name.isNotEmpty) ...[
                        const SizedBox(height: 4),
                        Text(c.name, style: const TextStyle(fontSize: 13, color: CleverColors.textMuted)),
                      ],
                      const SizedBox(height: 12),
                      Row(
                        children: [
                          Expanded(
                            child: _Field(label: 'الرصيد', value: formatMoney(c.balance), highlight: true),
                          ),
                          Expanded(
                            child: _Field(label: 'حد الائتمان', value: formatMoney(c.creditLimit)),
                          ),
                        ],
                      ),
                      const SizedBox(height: 10),
                      Row(
                        children: [
                          Expanded(child: _Field(label: 'الموبايل', value: c.mobile.isEmpty ? '—' : c.mobile)),
                          Expanded(child: _Field(label: 'النوع', value: _typeLabel(c.customerType))),
                        ],
                      ),
                      if (c.address.isNotEmpty || c.city.isNotEmpty) ...[
                        const SizedBox(height: 10),
                        _Field(
                          label: 'العنوان',
                          value: [c.address, c.city].where((e) => e.isNotEmpty).join(' - '),
                        ),
                      ],
                      if (c.overCreditLimit) ...[
                        const SizedBox(height: 10),
                        Container(
                          padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 6),
                          decoration: BoxDecoration(
                            color: CleverColors.dangerSoft,
                            borderRadius: BorderRadius.circular(kRadiusXs),
                          ),
                          child: const Text(
                            'الرصيد تعدّى حد الائتمان',
                            style: TextStyle(fontSize: 12, color: CleverColors.danger, fontWeight: FontWeight.w700),
                          ),
                        ),
                      ],
                    ],
                  ),
                ),
                const SizedBox(height: 12),
                FilledButton.icon(
                  onPressed: () async {
                    final created = await Navigator.of(context).push<bool>(
                      MaterialPageRoute(
                        builder: (_) => VoucherFormScreen(
                          state: widget.state,
                          kind: 'receipt',
                          presetPartyId: c.customerId,
                          presetPartyName: c.companyName.isEmpty ? c.name : c.companyName,
                        ),
                      ),
                    );

                    if (created == true && mounted) {
                      ScaffoldMessenger.of(context).showSnackBar(
                        const SnackBar(content: Text('سند القبض اتسجل — مستني المزامنة.')),
                      );
                    }
                  },
                  icon: const Icon(Icons.call_received, size: 18),
                  label: const Text('تحصيل من العميل'),
                ),
                const SizedBox(height: 18),
                const Text(
                  'آخر الفواتير',
                  style: TextStyle(fontSize: 15, fontWeight: FontWeight.w800, color: CleverColors.ink),
                ),
                const SizedBox(height: 8),
                if (c.recentInvoices.isEmpty)
                  const CleverCard(child: Text('مفيش فواتير.', style: TextStyle(color: CleverColors.textMuted)))
                else
                  CleverCard(
                    padding: EdgeInsets.zero,
                    child: Column(
                      children: [
                        for (var i = 0; i < c.recentInvoices.length; i++) ...[
                          if (i > 0) const Divider(height: 1),
                          _InvoiceTile(
                            invoice: c.recentInvoices[i],
                            onReturn: () => Navigator.of(context).push(MaterialPageRoute(
                              builder: (_) => SaleReturnScreen(
                                state: widget.state,
                                invoiceId: c.recentInvoices[i].invoiceId,
                              ),
                            )),
                          ),
                        ],
                      ],
                    ),
                  ),
                const SizedBox(height: 18),
                const Text(
                  'آخر سندات القبض',
                  style: TextStyle(fontSize: 15, fontWeight: FontWeight.w800, color: CleverColors.ink),
                ),
                const SizedBox(height: 8),
                if (c.recentPayments.isEmpty)
                  const CleverCard(child: Text('مفيش سندات.', style: TextStyle(color: CleverColors.textMuted)))
                else
                  CleverCard(
                    padding: EdgeInsets.zero,
                    child: Column(
                      children: [
                        for (var i = 0; i < c.recentPayments.length; i++) ...[
                          if (i > 0) const Divider(height: 1),
                          ListTile(
                            dense: true,
                            title: Text(
                              '${c.recentPayments[i].number} · ${_methodLabel(c.recentPayments[i].method)}',
                              style: const TextStyle(fontSize: 13, fontWeight: FontWeight.w600),
                            ),
                            subtitle: Text(
                              formatDate(c.recentPayments[i].paymentDate),
                              style: const TextStyle(fontSize: 11, color: CleverColors.textMuted),
                            ),
                            trailing: Text(
                              formatMoney(c.recentPayments[i].amount),
                              style: const TextStyle(fontWeight: FontWeight.w700, color: CleverColors.brandGreen),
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

  static String _typeLabel(String value) {
    switch (value) {
      case 'Retail':
        return 'تجزئة';
      case 'Wholesale':
        return 'جملة';
      case 'Vip':
        return 'VIP';
      default:
        return value.isEmpty ? '—' : value;
    }
  }

  static String _methodLabel(String value) {
    switch (value) {
      case 'Cash':
        return 'نقدي';
      case 'Card':
        return 'كارت';
      case 'BankTransfer':
        return 'تحويل بنكي';
      case 'Cheque':
        return 'شيك';
      default:
        return value.isEmpty ? '—' : value;
    }
  }
}

class _InvoiceTile extends StatelessWidget {
  const _InvoiceTile({required this.invoice, this.onReturn});

  final CustomerInvoiceRow invoice;
  final VoidCallback? onReturn;

  @override
  Widget build(BuildContext context) {
    final remaining = invoice.remainingAmount;

    return ListTile(
      dense: true,
      title: Text(
        invoice.number,
        style: const TextStyle(fontSize: 13, fontWeight: FontWeight.w700),
      ),
      subtitle: Text(
        '${formatDate(invoice.invoiceDate)} · ${formatMoney(invoice.total)}',
        style: const TextStyle(fontSize: 11, color: CleverColors.textMuted),
      ),
      trailing: Row(
        mainAxisSize: MainAxisSize.min,
        children: [
          remaining > 0
              ? Text(
                  'متبقي ${formatMoney(remaining)}',
                  style: const TextStyle(fontSize: 12, fontWeight: FontWeight.w700, color: CleverColors.brandOrangeHover),
                )
              : const Text(
                  'مسددة',
                  style: TextStyle(fontSize: 12, fontWeight: FontWeight.w700, color: CleverColors.brandGreen),
                ),
          if (onReturn != null)
            IconButton(
              onPressed: onReturn,
              icon: const Icon(Icons.assignment_return_outlined, size: 18),
              tooltip: 'مرتجع',
              color: CleverColors.brandGreen,
            ),
        ],
      ),
    );
  }
}

class _Field extends StatelessWidget {
  const _Field({required this.label, required this.value, this.highlight = false});

  final String label;
  final String value;
  final bool highlight;

  @override
  Widget build(BuildContext context) {
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Text(label, style: const TextStyle(fontSize: 11, color: CleverColors.textMuted)),
        const SizedBox(height: 2),
        Text(
          value,
          style: TextStyle(
            fontSize: highlight ? 18 : 14,
            fontWeight: highlight ? FontWeight.w800 : FontWeight.w600,
            color: highlight ? CleverColors.brandOrangeHover : CleverColors.ink,
          ),
        ),
      ],
    );
  }
}

