import 'dart:typed_data';

import 'package:flutter/material.dart';
import 'package:image_picker/image_picker.dart';

import '../api/api_client.dart';
import '../data/app_state.dart';
import '../data/models.dart';
import '../theme/clever_theme.dart';
import '../widgets/ui.dart';

/// مصروف من الموبايل: الكاشير بحد ٥٠٠ جنيه للسجل الواحد وصورة إيصال اختيارية.
/// الحد بيتفرض على السيرفر كمان، مش هنا بس.
class ExpenseScreen extends StatefulWidget {
  const ExpenseScreen({super.key, required this.state});

  final AppState state;

  @override
  State<ExpenseScreen> createState() => _ExpenseScreenState();
}

class _ExpenseScreenState extends State<ExpenseScreen> {
  static const double cashierLimit = 500;

  final _amount = TextEditingController();
  final _description = TextEditingController();

  List<ExpenseTypeOption> _types = const [];
  String? _typeId;
  Uint8List? _receiptBytes;
  String _receiptContentType = 'image/jpeg';
  String? _error;
  String? _success;
  bool _loading = true;
  bool _saving = false;

  bool get _isCashier => widget.state.role == 'Cashier';

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) => _load());
  }

  @override
  void dispose() {
    _amount.dispose();
    _description.dispose();
    super.dispose();
  }

  Future<void> _load() async {
    setState(() {
      _loading = true;
      _error = null;
    });

    try {
      final types = await widget.state.repository.expenseTypes();
      if (!mounted) return;
      setState(() {
        _types = types;
        _typeId = types.isEmpty ? null : types.first.id;
        _loading = false;
      });
    } catch (e) {
      if (!mounted) return;
      setState(() {
        _error = '$e';
        _loading = false;
      });
    }
  }

  Future<void> _pickReceipt() async {
    try {
      final picker = ImagePicker();
      final file = await picker.pickImage(
        source: ImageSource.camera,
        imageQuality: 70,
        maxWidth: 1600,
      );
      if (file == null) return;
      final bytes = await file.readAsBytes();
      if (!mounted) return;
      setState(() {
        _receiptBytes = bytes;
        _receiptContentType =
            file.name.toLowerCase().endsWith('.png') ? 'image/png' : 'image/jpeg';
      });
    } catch (e) {
      if (!mounted) return;
      setState(() => _error = 'مش قادر أفتح الكاميرا: $e');
    }
  }

  Future<void> _save() async {
    final amount = double.tryParse(_amount.text.trim().replaceAll(',', '.'));
    if (_typeId == null) {
      setState(() => _error = 'اختار نوع المصروف.');
      return;
    }
    if (amount == null || amount <= 0) {
      setState(() => _error = 'اكتب مبلغ صحيح.');
      return;
    }
    if (_isCashier && amount > cashierLimit) {
      setState(() => _error = 'حد مصروف الكاشير ٥٠٠ جنيه للسجل الواحد.');
      return;
    }

    setState(() {
      _saving = true;
      _error = null;
      _success = null;
    });

    try {
      final created = await widget.state.repository.createExpense(
        expenseTypeId: _typeId!,
        amount: amount,
        description: _description.text.trim().isEmpty ? null : _description.text.trim(),
      );

      if (_receiptBytes != null) {
        await widget.state.repository
            .uploadExpenseReceipt(created.id, _receiptBytes!, _receiptContentType);
      }

      if (!mounted) return;
      setState(() {
        _saving = false;
        _success = 'اتسجل مصروف ${created.expenseTypeName} بمبلغ ${formatMoney(created.amount)}'
            '${_receiptBytes != null ? ' مع صورة الإيصال' : ''}.';
        _amount.clear();
        _description.clear();
        _receiptBytes = null;
      });
    } on ApiException catch (e) {
      if (!mounted) return;
      setState(() {
        _saving = false;
        _error = e.message;
      });
    } catch (e) {
      if (!mounted) return;
      setState(() {
        _saving = false;
        _error = '$e';
      });
    }
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(title: const Text('مصروف جديد')),
      body: _loading
          ? const LoadingBox()
          : ListView(
              padding: const EdgeInsets.all(14),
              children: [
                if (_error != null) ...[
                  _banner(_error!, CleverColors.dangerSoft, CleverColors.danger),
                  const SizedBox(height: 10),
                ],
                if (_success != null) ...[
                  _banner(_success!, CleverColors.brandGreenSoft, CleverColors.brandGreen),
                  const SizedBox(height: 10),
                ],
                CleverCard(
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.stretch,
                    children: [
                      const Text('نوع المصروف',
                          style: TextStyle(fontSize: 13, fontWeight: FontWeight.w700)),
                      const SizedBox(height: 6),
                      DropdownButtonFormField<String>(
                        value: _typeId,
                        items: _types
                            .map((t) => DropdownMenuItem<String>(value: t.id, child: Text(t.name)))
                            .toList(),
                        onChanged: (v) => setState(() => _typeId = v),
                        decoration: const InputDecoration(border: OutlineInputBorder()),
                      ),
                      const SizedBox(height: 14),
                      const Text('المبلغ',
                          style: TextStyle(fontSize: 13, fontWeight: FontWeight.w700)),
                      const SizedBox(height: 6),
                      TextField(
                        controller: _amount,
                        keyboardType: const TextInputType.numberWithOptions(decimal: true),
                        decoration: InputDecoration(
                          border: const OutlineInputBorder(),
                          suffixText: 'ج.م',
                          helperText: _isCashier ? 'حد الكاشير ٥٠٠ جنيه للسجل الواحد' : null,
                        ),
                      ),
                      const SizedBox(height: 14),
                      const Text('البيان (اختياري)',
                          style: TextStyle(fontSize: 13, fontWeight: FontWeight.w700)),
                      const SizedBox(height: 6),
                      TextField(
                        controller: _description,
                        maxLength: 200,
                        decoration: const InputDecoration(border: OutlineInputBorder()),
                      ),
                      const SizedBox(height: 6),
                      Row(
                        children: [
                          Expanded(
                            child: OutlinedButton.icon(
                              onPressed: _saving ? null : _pickReceipt,
                              icon: const Icon(Icons.photo_camera_outlined, size: 18),
                              label: Text(_receiptBytes == null
                                  ? 'صوّر الإيصال'
                                  : 'صورة مرفقة (${(_receiptBytes!.length / 1024).round()} ك.ب)'),
                            ),
                          ),
                          if (_receiptBytes != null)
                            IconButton(
                              onPressed: () => setState(() => _receiptBytes = null),
                              icon: const Icon(Icons.close, color: CleverColors.danger),
                              tooltip: 'شيل الصورة',
                            ),
                        ],
                      ),
                      const SizedBox(height: 16),
                      FilledButton.icon(
                        onPressed: _saving ? null : _save,
                        icon: _saving
                            ? const SizedBox(
                                width: 16,
                                height: 16,
                                child: CircularProgressIndicator(strokeWidth: 2))
                            : const Icon(Icons.save_outlined, size: 18),
                        label: Text(_saving ? 'بيتسجل...' : 'سجّل المصروف'),
                      ),
                    ],
                  ),
                ),
                const SizedBox(height: 12),
                const Text(
                  'المصروف بيتسجل على ورديتك المفتوحة، وبيترحّل على حسابات البرنامج زي أي مصروف من الكمبيوتر.',
                  style: TextStyle(fontSize: 12, color: CleverColors.textMuted, height: 1.6),
                ),
              ],
            ),
    );
  }

  static Widget _banner(String text, Color background, Color foreground) => Container(
        padding: const EdgeInsets.all(12),
        decoration: BoxDecoration(
          color: background,
          borderRadius: BorderRadius.circular(12),
          border: Border.all(color: CleverColors.line),
        ),
        child: Text(text, style: TextStyle(color: foreground, fontSize: 13, height: 1.6)),
      );
}
