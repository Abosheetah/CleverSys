import 'dart:async';

import 'package:flutter/material.dart';
import 'package:flutter/services.dart';

import '../data/app_state.dart';
import '../data/ids.dart';
import '../data/models.dart';
import '../theme/clever_theme.dart';
import '../widgets/ui.dart';

/// شاشة إنشاء سند قبض (تحصيل من عميل) أو سند صرف (دفع لمورد).
/// السند بيتحفظ على الموبايل فورًا في طابور، ويترحّل على جهاز المحل أول ما النت يرجع.
class VoucherFormScreen extends StatefulWidget {
  const VoucherFormScreen({
    super.key,
    required this.state,
    required this.kind,
    this.presetPartyId,
    this.presetPartyName,
  });

  final AppState state;

  /// receipt | payment
  final String kind;
  final String? presetPartyId;
  final String? presetPartyName;

  @override
  State<VoucherFormScreen> createState() => _VoucherFormScreenState();
}

class _VoucherFormScreenState extends State<VoucherFormScreen> {
  final _searchController = TextEditingController();
  final _amountController = TextEditingController();
  final _notesController = TextEditingController();

  Timer? _debounce;
  List<PartyPickerItem> _results = const [];
  bool _searching = false;
  String _method = 'Cash';
  String? _partyId;
  String? _partyName;
  String? _error;
  bool _saving = false;

  bool get _isReceipt => widget.kind == 'receipt';

  @override
  void initState() {
    super.initState();
    _partyId = widget.presetPartyId;
    _partyName = widget.presetPartyName;

    if (_partyId == null) {
      WidgetsBinding.instance.addPostFrameCallback((_) => _search(''));
    }
  }

  @override
  void dispose() {
    _debounce?.cancel();
    _searchController.dispose();
    _amountController.dispose();
    _notesController.dispose();
    super.dispose();
  }

  void _onSearchChanged(String value) {
    _debounce?.cancel();
    _debounce = Timer(const Duration(milliseconds: 350), () => _search(value));
  }

  Future<void> _search(String term) async {
    setState(() => _searching = true);
    final rows = await widget.state.repository.searchParties(
      _isReceipt ? 'customer' : 'supplier',
      term,
    );
    if (!mounted) return;
    setState(() {
      _results = rows;
      _searching = false;
    });
  }

  Future<void> _save() async {
    FocusScope.of(context).unfocus();

    final amount = double.tryParse(_amountController.text.trim().replaceAll(',', '.'));
    if (_partyId == null || _partyName == null) {
      setState(() => _error = _isReceipt ? 'اختر العميل الأول.' : 'اختر المورد الأول.');
      return;
    }

    if (amount == null || amount <= 0) {
      setState(() => _error = 'اكتب مبلغ صحيح أكبر من صفر.');
      return;
    }

    setState(() {
      _saving = true;
      _error = null;
    });

    final voucher = QueuedVoucher(
      clientRequestId: newClientRequestId(),
      kind: widget.kind,
      partyId: _partyId!,
      partyName: _partyName!,
      amount: amount,
      method: _method,
      notes: _notesController.text.trim(),
      createdAt: DateTime.now(),
      status: 'pending',
      serverNumber: '',
      error: '',
      postedAtUtc: '',
      createdBy: '',
    );

    await widget.state.repository.enqueueVoucher(voucher);

    if (!mounted) return;
    Navigator.of(context).pop(true);
  }

  @override
  Widget build(BuildContext context) {
    final title = _isReceipt ? 'سند قبض' : 'سند صرف';
    final partyLabel = _isReceipt ? 'العميل' : 'المورد';

    return Scaffold(
      appBar: AppBar(title: Text(title)),
      body: ListView(
        padding: const EdgeInsets.all(14),
        children: [
          CleverCard(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(
                  partyLabel,
                  style: const TextStyle(fontSize: 13, color: CleverColors.textMuted),
                ),
                const SizedBox(height: 8),
                if (_partyId != null)
                  Row(
                    children: [
                      Expanded(
                        child: Text(
                          _partyName ?? '',
                          style: const TextStyle(fontSize: 16, fontWeight: FontWeight.w800, color: CleverColors.ink),
                        ),
                      ),
                      TextButton(
                        onPressed: () => setState(() {
                          _partyId = null;
                          _partyName = null;
                          _results = const [];
                          _searchController.clear();
                          _search('');
                        }),
                        child: const Text('تغيير'),
                      ),
                    ],
                  )
                else ...[
                  TextField(
                    controller: _searchController,
                    onChanged: _onSearchChanged,
                    decoration: InputDecoration(
                      hintText: _isReceipt ? 'دوّر باسم العميل أو الموبايل' : 'دوّر باسم المورد',
                      prefixIcon: const Icon(Icons.search),
                    ),
                  ),
                  const SizedBox(height: 8),
                  if (_searching)
                    const Padding(
                      padding: EdgeInsets.symmetric(vertical: 12),
                      child: Center(
                        child: SizedBox(
                          height: 20,
                          width: 20,
                          child: CircularProgressIndicator(strokeWidth: 2, color: CleverColors.brandGreen),
                        ),
                      ),
                    )
                  else if (_results.isEmpty)
                    const Padding(
                      padding: EdgeInsets.symmetric(vertical: 10),
                      child: Text(
                        'مفيش نتايج. جرّب اسم تاني، أو اعمل مزامنة الأول عشان الأسماء تكون محفوظة على الموبايل.',
                        style: TextStyle(fontSize: 12, color: CleverColors.textMuted, height: 1.6),
                      ),
                    )
                  else
                    ConstrainedBox(
                      constraints: const BoxConstraints(maxHeight: 260),
                      child: ListView.separated(
                        shrinkWrap: true,
                        itemCount: _results.length,
                        separatorBuilder: (_, __) => const Divider(height: 1),
                        itemBuilder: (context, index) {
                          final party = _results[index];
                          return ListTile(
                            dense: true,
                            contentPadding: EdgeInsets.zero,
                            title: Text(
                              party.displayName,
                              style: const TextStyle(fontSize: 14, fontWeight: FontWeight.w600),
                            ),
                            subtitle: Text(
                              party.mobile.isEmpty ? party.code : '${party.code} · ${party.mobile}',
                              style: const TextStyle(fontSize: 11, color: CleverColors.textMuted),
                            ),
                            trailing: party.balance == 0
                                ? null
                                : Text(
                                    formatMoney(party.balance),
                                    style: const TextStyle(fontSize: 12, color: CleverColors.brandOrangeHover),
                                  ),
                            onTap: () => setState(() {
                              _partyId = party.id;
                              _partyName = party.displayName;
                            }),
                          );
                        },
                      ),
                    ),
                ],
              ],
            ),
          ),
          const SizedBox(height: 12),
          CleverCard(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                const Text('المبلغ', style: TextStyle(fontSize: 13, color: CleverColors.textMuted)),
                const SizedBox(height: 8),
                TextField(
                  controller: _amountController,
                  keyboardType: const TextInputType.numberWithOptions(decimal: true),
                  inputFormatters: [FilteringTextInputFormatter.allow(RegExp(r'[0-9.,]'))],
                  style: const TextStyle(fontSize: 22, fontWeight: FontWeight.w800),
                  decoration: const InputDecoration(hintText: '0.00'),
                ),
                const SizedBox(height: 14),
                const Text('طريقة الدفع', style: TextStyle(fontSize: 13, color: CleverColors.textMuted)),
                const SizedBox(height: 8),
                Wrap(
                  spacing: 8,
                  children: [
                    _methodChip('Cash', 'نقدي'),
                    _methodChip('Card', 'كارت'),
                    _methodChip('BankTransfer', 'تحويل بنكي'),
                    _methodChip('Cheque', 'شيك'),
                  ],
                ),
                const SizedBox(height: 14),
                TextField(
                  controller: _notesController,
                  maxLines: 2,
                  decoration: const InputDecoration(hintText: 'ملاحظات (اختياري)'),
                ),
              ],
            ),
          ),
          if (_error != null) ...[
            const SizedBox(height: 12),
            Text(
              _error!,
              style: const TextStyle(color: CleverColors.danger, fontSize: 13, height: 1.5),
            ),
          ],
          const SizedBox(height: 16),
          FilledButton(
            onPressed: _saving ? null : _save,
            child: _saving
                ? const SizedBox(
                    height: 20,
                    width: 20,
                    child: CircularProgressIndicator(color: Colors.white, strokeWidth: 2),
                  )
                : Text(_isReceipt ? 'حفظ سند القبض' : 'حفظ سند الصرف'),
          ),
          const SizedBox(height: 10),
          const Text(
            'السند بيتحفظ على الموبايل فورًا وبيفضل «مستني المزامنة» لحد ما يوصل لجهاز المحل. '
            'لو النت قطع، مفيش حاجة بتضيع — هيزامن أول ما يرجع.',
            style: TextStyle(fontSize: 12, color: CleverColors.textMuted, height: 1.7),
          ),
          const SizedBox(height: 20),
        ],
      ),
    );
  }

  Widget _methodChip(String value, String label) {
    final selected = _method == value;
    return ChoiceChip(
      label: Text(label),
      selected: selected,
      onSelected: (_) => setState(() => _method = value),
      selectedColor: CleverColors.brandGreenSoft,
      labelStyle: TextStyle(
        fontSize: 12,
        fontWeight: FontWeight.w700,
        color: selected ? CleverColors.brandGreen : CleverColors.text,
      ),
    );
  }
}
