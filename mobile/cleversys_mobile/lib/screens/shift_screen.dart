import 'package:flutter/material.dart';

import '../api/api_client.dart';
import '../data/app_state.dart';
import '../data/models.dart';
import '../theme/clever_theme.dart';
import '../widgets/ui.dart';

/// الوردية من الموبايل: فتح برصيد البداية، ومتابعة المتوقع في الخزنة،
/// وإقفال بالنقدية المعدودة مع الفرق (زيادة / عجز).
/// كل ده على نفس أوامر الوردية اللي في البرنامج — مفيش منطق جديد هنا.
class ShiftScreen extends StatefulWidget {
  const ShiftScreen({super.key, required this.state, this.onChanged});

  final AppState state;

  /// بينادى بعد فتح أو إقفال الوردية — بوابة الدخول بتعيد الفحص بيه.
  final VoidCallback? onChanged;

  @override
  State<ShiftScreen> createState() => _ShiftScreenState();
}

class _ShiftScreenState extends State<ShiftScreen> {
  final _openingController = TextEditingController();
  final _countedController = TextEditingController();
  final _notesController = TextEditingController();

  ShiftInfo? _shift;
  ShiftSummary? _summary;
  ShiftInfo? _closed;
  bool _loading = true;
  bool _busy = false;
  String? _error;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) => _load());
  }

  @override
  void dispose() {
    _openingController.dispose();
    _countedController.dispose();
    _notesController.dispose();
    super.dispose();
  }

  Future<void> _load() async {
    setState(() {
      _loading = true;
      _error = null;
    });

    try {
      final shift = await widget.state.repository.currentShift();
      ShiftSummary? summary;
      if (shift != null && shift.isOpen) {
        summary = await widget.state.repository.shiftSummary();
      }

      if (!mounted) return;
      setState(() {
        _shift = shift;
        _summary = summary;
        _loading = false;
      });
    } on ApiException catch (e) {
      if (!mounted) return;
      setState(() {
        _error = e.message;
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

  Future<void> _openShift() async {
    FocusScope.of(context).unfocus();
    final amount = double.tryParse(_openingController.text.trim());

    if (amount == null || amount < 0) {
      setState(() => _error = 'اكتب رصيد البداية بالأرقام (مثال: 500).');
      return;
    }

    setState(() {
      _busy = true;
      _error = null;
    });

    try {
      final shift = await widget.state.repository.openShift(amount);
      if (!mounted) return;
      setState(() {
        _shift = shift;
        _closed = null;
        _openingController.clear();
      });
      await _load();
      widget.onChanged?.call();
    } on ApiException catch (e) {
      if (mounted) setState(() => _error = e.message);
    } catch (e) {
      if (mounted) setState(() => _error = '$e');
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  Future<void> _closeShift() async {
    FocusScope.of(context).unfocus();
    final counted = double.tryParse(_countedController.text.trim());

    if (counted == null || counted < 0) {
      setState(() => _error = 'اكتب النقدية المعدودة بالأرقام (مثال: 1250.50).');
      return;
    }

    setState(() {
      _busy = true;
      _error = null;
    });

    try {
      final closed = await widget.state.repository.closeShift(counted, _notesController.text);
      if (!mounted) return;
      setState(() {
        _closed = closed;
        _shift = null;
        _summary = null;
        _countedController.clear();
        _notesController.clear();
      });
      widget.onChanged?.call();
    } on ApiException catch (e) {
      if (mounted) setState(() => _error = e.message);
    } catch (e) {
      if (mounted) setState(() => _error = '$e');
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  double? get _liveDifference {
    final counted = double.tryParse(_countedController.text.trim());
    final expected = _summary?.expectedCash ?? _shift?.expectedCash;
    if (counted == null || expected == null) return null;
    return counted - expected;
  }

  @override
  Widget build(BuildContext context) {
    if (_loading) {
      return const LoadingBox();
    }

    return RefreshIndicator(
      color: CleverColors.brandGreen,
      onRefresh: _load,
      child: ListView(
        physics: const AlwaysScrollableScrollPhysics(),
        padding: const EdgeInsets.all(14),
        children: [
          if (_error != null) ...[
            Container(
              padding: const EdgeInsets.all(12),
              decoration: BoxDecoration(
                color: CleverColors.dangerSoft,
                borderRadius: BorderRadius.circular(12),
                border: Border.all(color: CleverColors.line),
              ),
              child: Text(
                _error!,
                style: const TextStyle(color: CleverColors.danger, fontSize: 13, height: 1.6),
              ),
            ),
            const SizedBox(height: 12),
          ],
          if (_closed != null) _buildClosedResult(_closed!),
          if (_closed == null && (_shift == null || !_shift!.isOpen)) _buildOpenForm(),
          if (_closed == null && _shift != null && _shift!.isOpen) _buildActiveShift(_shift!),
        ],
      ),
    );
  }

  Widget _buildOpenForm() {
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        CleverCard(
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              Row(
                children: [
                  const Icon(Icons.lock_outline, color: CleverColors.danger, size: 20),
                  const SizedBox(width: 8),
                  const Expanded(
                    child: Text(
                      'مفيش وردية مفتوحة',
                      style: TextStyle(fontSize: 15, fontWeight: FontWeight.w800, color: CleverColors.ink),
                    ),
                  ),
                  Container(
                    padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 3),
                    decoration: BoxDecoration(
                      color: CleverColors.dangerSoft,
                      borderRadius: BorderRadius.circular(20),
                    ),
                    child: const Text(
                      'البيع مقفول',
                      style: TextStyle(fontSize: 11, color: CleverColors.danger, fontWeight: FontWeight.w700),
                    ),
                  ),
                ],
              ),
              const SizedBox(height: 8),
              const Text(
                'مينفعش تبيع من غير وردية مفتوحة. افتح وردية برصيد الدرج اللي معاك.',
                style: TextStyle(fontSize: 13, color: CleverColors.textMuted, height: 1.6),
              ),
            ],
          ),
        ),
        const SizedBox(height: 12),
        CleverCard(
          padding: const EdgeInsets.all(16),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              const Text(
                'فتح وردية جديدة',
                style: TextStyle(fontSize: 15, fontWeight: FontWeight.w800, color: CleverColors.ink),
              ),
              const SizedBox(height: 12),
              TextField(
                controller: _openingController,
                keyboardType: const TextInputType.numberWithOptions(decimal: true),
                textDirection: TextDirection.ltr,
                decoration: const InputDecoration(labelText: 'رصيد البداية في الدرج (ج.م.)'),
              ),
              const SizedBox(height: 16),
              FilledButton(
                onPressed: _busy ? null : _openShift,
                child: _busy
                    ? const SizedBox(
                        height: 20,
                        width: 20,
                        child: CircularProgressIndicator(color: Colors.white, strokeWidth: 2),
                      )
                    : const Text('فتح الوردية'),
              ),
            ],
          ),
        ),
      ],
    );
  }

  Widget _buildActiveShift(ShiftInfo shift) {
    final summary = _summary;
    final difference = _liveDifference;

    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        CleverCard(
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              Row(
                children: [
                  const Icon(Icons.lock_open, color: CleverColors.brandGreen, size: 20),
                  const SizedBox(width: 8),
                  const Expanded(
                    child: Text(
                      'ورديتك مفتوحة',
                      style: TextStyle(fontSize: 15, fontWeight: FontWeight.w800, color: CleverColors.ink),
                    ),
                  ),
                  Container(
                    padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 3),
                    decoration: BoxDecoration(
                      color: CleverColors.brandGreenSoft,
                      borderRadius: BorderRadius.circular(20),
                    ),
                    child: Text(
                      'من ${formatTime(shift.openedAt)}',
                      style: const TextStyle(
                        fontSize: 11,
                        color: CleverColors.brandGreen,
                        fontWeight: FontWeight.w700,
                      ),
                    ),
                  ),
                ],
              ),
              const SizedBox(height: 12),
              Row(
                children: [
                  Expanded(
                    child: MetricCard(
                      title: 'رصيد البداية',
                      value: formatMoney(shift.openingBalance),
                      icon: Icons.savings_outlined,
                    ),
                  ),
                  const SizedBox(width: 10),
                  Expanded(
                    child: MetricCard(
                      title: 'المتوقع في الخزنة',
                      value: formatMoney(summary?.expectedCash ?? shift.expectedCash),
                      icon: Icons.account_balance_wallet_outlined,
                      accent: CleverColors.brandGreenDeep,
                    ),
                  ),
                ],
              ),
              const SizedBox(height: 10),
              Row(
                children: [
                  Expanded(
                    child: MetricCard(
                      title: 'وارد الخزنة',
                      value: formatMoney(summary?.inTotal ?? 0),
                      icon: Icons.south_west,
                    ),
                  ),
                  const SizedBox(width: 10),
                  Expanded(
                    child: MetricCard(
                      title: 'صادر الخزنة',
                      value: formatMoney(summary?.outTotal ?? 0),
                      icon: Icons.north_east,
                      accent: CleverColors.brandOrangeHover,
                    ),
                  ),
                ],
              ),
              if (summary != null) ...[
                const SizedBox(height: 10),
                Text(
                  'حركات الخزنة على الوردية: ${summary.movementCount}',
                  style: const TextStyle(fontSize: 12, color: CleverColors.textMuted),
                ),
              ],
            ],
          ),
        ),
        const SizedBox(height: 12),
        CleverCard(
          padding: const EdgeInsets.all(16),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              const Text(
                'إقفال الوردية',
                style: TextStyle(fontSize: 15, fontWeight: FontWeight.w800, color: CleverColors.ink),
              ),
              const SizedBox(height: 6),
              const Text(
                'عُدّ النقود اللي في الدرج واكتبها — البرنامج هيقارنها بالمتوقع.',
                style: TextStyle(fontSize: 13, color: CleverColors.textMuted, height: 1.6),
              ),
              const SizedBox(height: 12),
              TextField(
                controller: _countedController,
                keyboardType: const TextInputType.numberWithOptions(decimal: true),
                textDirection: TextDirection.ltr,
                onChanged: (_) => setState(() {}),
                decoration: const InputDecoration(labelText: 'النقدية المعدودة (ج.م.)'),
              ),
              const SizedBox(height: 12),
              TextField(
                controller: _notesController,
                decoration: const InputDecoration(labelText: 'ملاحظات الإقفال (اختياري)'),
              ),
              if (difference != null) ...[
                const SizedBox(height: 12),
                Container(
                  padding: const EdgeInsets.all(12),
                  decoration: BoxDecoration(
                    color: difference == 0
                        ? CleverColors.brandGreenSoft
                        : (difference > 0 ? CleverColors.brandOrangeSoft : CleverColors.dangerSoft),
                    borderRadius: BorderRadius.circular(10),
                  ),
                  child: Text(
                    difference == 0
                        ? 'الفرق: 0.00 — مطابق'
                        : (difference > 0
                            ? 'الفرق: +${formatMoney(difference)} (زيادة)'
                            : 'الفرق: ${formatMoney(difference)} (عجز)'),
                    style: TextStyle(
                      fontSize: 14,
                      fontWeight: FontWeight.w800,
                      color: difference == 0
                          ? CleverColors.brandGreen
                          : (difference > 0 ? CleverColors.brandOrangeHover : CleverColors.danger),
                    ),
                  ),
                ),
              ],
              const SizedBox(height: 16),
              FilledButton(
                style: FilledButton.styleFrom(backgroundColor: CleverColors.danger),
                onPressed: _busy ? null : _closeShift,
                child: _busy
                    ? const SizedBox(
                        height: 20,
                        width: 20,
                        child: CircularProgressIndicator(color: Colors.white, strokeWidth: 2),
                      )
                    : const Text('إقفال الوردية'),
              ),
            ],
          ),
        ),
      ],
    );
  }

  Widget _buildClosedResult(ShiftInfo closed) {
    final difference = closed.difference;
    final matched = difference != null && difference == 0;

    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        CleverCard(
          padding: const EdgeInsets.all(16),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              Row(
                children: [
                  Icon(
                    matched ? Icons.check_circle : Icons.info_outline,
                    color: matched ? CleverColors.brandGreen : CleverColors.brandOrangeHover,
                    size: 22,
                  ),
                  const SizedBox(width: 8),
                  const Expanded(
                    child: Text(
                      'اتقفلت الوردية',
                      style: TextStyle(fontSize: 16, fontWeight: FontWeight.w800, color: CleverColors.ink),
                    ),
                  ),
                ],
              ),
              const SizedBox(height: 14),
              _resultRow('المتوقع', formatMoney(closed.expectedCash)),
              const SizedBox(height: 8),
              _resultRow('المعدود', formatMoney(closed.countedCash ?? 0)),
              const SizedBox(height: 8),
              _resultRow(
                'الفرق',
                difference == null
                    ? '—'
                    : (difference == 0
                        ? '0.00 — مطابق'
                        : (difference > 0
                            ? '+${formatMoney(difference)} (زيادة)'
                            : '${formatMoney(difference)} (عجز)')),
                color: difference == null || difference == 0
                    ? CleverColors.brandGreen
                    : (difference > 0 ? CleverColors.brandOrangeHover : CleverColors.danger),
              ),
              if (closed.notes != null && closed.notes!.trim().isNotEmpty) ...[
                const SizedBox(height: 10),
                Text(
                  'ملاحظات: ${closed.notes}',
                  style: const TextStyle(fontSize: 13, color: CleverColors.textMuted, height: 1.6),
                ),
              ],
            ],
          ),
        ),
        const SizedBox(height: 12),
        OutlinedButton(
          onPressed: _busy
              ? null
              : () {
                  setState(() => _closed = null);
                  _load();
                },
          child: const Text('فتح وردية جديدة'),
        ),
      ],
    );
  }

  Widget _resultRow(String label, String value, {Color? color}) => Row(
        children: [
          Expanded(
            child: Text(label, style: const TextStyle(fontSize: 14, color: CleverColors.text)),
          ),
          Text(
            value,
            style: TextStyle(
              fontSize: 15,
              fontWeight: FontWeight.w800,
              color: color ?? CleverColors.ink,
            ),
          ),
        ],
      );
}

