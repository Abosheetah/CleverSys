import 'package:flutter/material.dart';

import '../api/api_client.dart';
import '../data/app_state.dart';
import '../data/models.dart';
import '../data/repository.dart';
import '../theme/clever_theme.dart';
import '../widgets/ui.dart';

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
      appBar: AppBar(
        title: Text(widget.title),
        actions: [
          IconButton(
            tooltip: 'سند قبض',
            icon: const Icon(Icons.receipt_long),
            onPressed: _openPaymentSheet,
          ),
        ],
      ),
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
                          _InvoiceTile(invoice: c.recentInvoices[i]),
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

  /// سند قبض من داخل صفحة العميل — السيرفر هو اللي بيتحقق ويقيّد، والشاشة بتقرأ تاني بعده.
  Future<void> _openPaymentSheet() async {
    final amountController = TextEditingController();
    final notesController = TextEditingController();
    var method = 'Cash';
    var busy = false;
    String? error;

    await showDialog<void>(
      context: context,
      builder: (dialogContext) => StatefulBuilder(
        builder: (dialogContext, setDialogState) => AlertDialog(
          title: const Text('سند قبض'),
          content: SingleChildScrollView(
            child: Column(
              mainAxisSize: MainAxisSize.min,
              children: [
                TextField(
                  controller: amountController,
                  autofocus: true,
                  keyboardType: const TextInputType.numberWithOptions(decimal: true),
                  decoration: const InputDecoration(labelText: 'المبلغ'),
                ),
                const SizedBox(height: 10),
                DropdownButtonFormField<String>(
                  value: method,
                  decoration: const InputDecoration(labelText: 'طريقة الدفع'),
                  items: const [
                    DropdownMenuItem(value: 'Cash', child: Text('نقدي')),
                    DropdownMenuItem(value: 'Card', child: Text('كارت')),
                    DropdownMenuItem(value: 'BankTransfer', child: Text('تحويل بنكي')),
                    DropdownMenuItem(value: 'Cheque', child: Text('شيك')),
                  ],
                  onChanged: (value) => setDialogState(() => method = value ?? 'Cash'),
                ),
                const SizedBox(height: 10),
                TextField(
                  controller: notesController,
                  decoration: const InputDecoration(labelText: 'ملاحظات (اختياري)'),
                ),
                if (error != null) ...[
                  const SizedBox(height: 10),
                  Text(
                    error!,
                    style: const TextStyle(fontSize: 12, color: CleverColors.danger),
                  ),
                ],
              ],
            ),
          ),
          actions: [
            TextButton(
              onPressed: busy ? null : () => Navigator.of(dialogContext).pop(),
              child: const Text('إلغاء'),
            ),
            FilledButton(
              onPressed: busy
                  ? null
                  : () async {
                      final amount = double.tryParse(amountController.text.trim());
                      if (amount == null || amount <= 0) {
                        setDialogState(() => error = 'اكتب مبلغ صحيح أكبر من صفر.');
                        return;
                      }

                      setDialogState(() {
                        busy = true;
                        error = null;
                      });

                      try {
                        await widget.state.repository.createCustomerPayment(
                          widget.customerId,
                          amount: amount,
                          method: method,
                          notes: notesController.text,
                        );
                        if (!dialogContext.mounted) return;
                        Navigator.of(dialogContext).pop();
                        await _load();
                      } on ApiException catch (e) {
                        setDialogState(() {
                          busy = false;
                          error = e.message;
                        });
                      } catch (e) {
                        setDialogState(() {
                          busy = false;
                          error = '$e';
                        });
                      }
                    },
              child: busy ? const Text('جارٍ الحفظ…') : const Text('حفظ السند'),
            ),
          ],
        ),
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
  const _InvoiceTile({required this.invoice});

  final CustomerInvoiceRow invoice;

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
      trailing: remaining > 0
          ? Text(
              'متبقي ${formatMoney(remaining)}',
              style: const TextStyle(fontSize: 12, fontWeight: FontWeight.w700, color: CleverColors.brandOrangeHover),
            )
          : const Text(
              'مسددة',
              style: TextStyle(fontSize: 12, fontWeight: FontWeight.w700, color: CleverColors.brandGreen),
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
