import 'package:flutter/material.dart';

import '../api/api_client.dart';
import '../data/app_state.dart';
import '../data/models.dart';
import '../theme/clever_theme.dart';
import '../services/share_image_service.dart';
import '../widgets/share_card.dart';
import '../widgets/ui.dart';
import 'shift_handover_screen.dart';

/// تقرير الوردية: عرض بيانات الوردية المفتوحة ورصيدها، وفتحها وقفلها من الموبايل.
///
/// لصاحب المحل والمدير بس. الإلغاء وفرض الإقفال لسه من برنامج الكمبيوتر.
class ShiftReportScreen extends StatefulWidget {
  const ShiftReportScreen({super.key, required this.state});

  final AppState state;

  @override
  State<ShiftReportScreen> createState() => _ShiftReportScreenState();
}

class _ShiftReportScreenState extends State<ShiftReportScreen> {
  ShiftInfo? _shift;
  ShiftSummary? _summary;
  List<ShiftInfo> _openShifts = const [];
  List<StaleShift> _staleShifts = const [];
  bool _loading = true;
  bool _sharing = false;
  bool _shiftBusy = false;
  String? _error;

  static const ShareImageService _imageShare = ShareImageService();

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) => _load());
  }

  Future<void> _load() async {
    if (!mounted) return;
    setState(() {
      _loading = true;
      _error = null;
    });

    try {
      final shift = await widget.state.repository.currentShiftSafe();

      ShiftSummary? summary;
      if (shift != null && shift.isOpen) {
        try {
          summary = await widget.state.repository.shiftSummary();
        } on ApiException {
          summary = null;
        }
      }

      var openShifts = const <ShiftInfo>[];
      try {
        openShifts = await widget.state.repository.openShifts();
      } on ApiException {
        openShifts = const <ShiftInfo>[];
      }

      var staleShifts = const <StaleShift>[];
      try {
        staleShifts = await widget.state.repository.staleShifts();
      } on ApiException {
        // الكاشير مش مسموح له بالنقطة دي — مفيش تنبيه يخصه.
        staleShifts = const <StaleShift>[];
      }

      if (!mounted) return;
      setState(() {
        _shift = shift;
        _summary = summary;
        _openShifts = openShifts;
        _staleShifts = staleShifts;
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

  /// تنبيه الوردية المنسية: بتفضل مفتوحة (مفيش إقفال تلقائي) والبينات دي للمالك والمدير.
  Widget _staleBanner() {
    final lines = _staleShifts
        .map((s) => '${s.cashierName.isEmpty ? 'موظف' : s.cashierName} — ${formatQty(s.hoursOpen)} ساعة')
        .join('\n');

    return Container(
      padding: const EdgeInsets.all(12),
      decoration: BoxDecoration(
        color: CleverColors.brandOrangeSoft,
        borderRadius: BorderRadius.circular(12),
        border: Border.all(color: CleverColors.brandOrange),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            children: [
              const Icon(Icons.warning_amber_rounded, color: CleverColors.brandOrange, size: 20),
              const SizedBox(width: 8),
              Expanded(
                child: Text(
                  _staleShifts.length == 1
                      ? 'وردية منسية لسه مفتوحة'
                      : '${_staleShifts.length} ورديات منسية لسه مفتوحة',
                  style: const TextStyle(
                    fontSize: 14,
                    fontWeight: FontWeight.w800,
                    color: CleverColors.ink,
                  ),
                ),
              ),
            ],
          ),
          const SizedBox(height: 6),
          Text(
            lines,
            style: const TextStyle(fontSize: 12, color: CleverColors.text, height: 1.6),
          ),
          const SizedBox(height: 4),
          const Text(
            'الوردية مش بتتقفل لوحدها — راجعها من برنامج كليفر على الكمبيوتر.',
            style: TextStyle(fontSize: 11, color: CleverColors.textMuted, height: 1.5),
          ),
        ],
      ),
    );
  }

  /// فتح وردية جديدة من الموبايل — النقدية الافتتاحية بتتكتب في نافذة صغيرة.
  Future<void> _openShiftDialog() async {
    final controller = TextEditingController();

    final amount = await showDialog<double>(
      context: context,
      builder: (dialogContext) => AlertDialog(
        title: const Text('فتح وردية'),
        content: TextField(
          controller: controller,
          autofocus: true,
          keyboardType: const TextInputType.numberWithOptions(decimal: true),
          decoration: const InputDecoration(
            labelText: 'النقدية الافتتاحية',
            hintText: '0.00',
          ),
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.of(dialogContext).pop(),
            child: const Text('إلغاء'),
          ),
          FilledButton(
            onPressed: () {
              final value = double.tryParse(controller.text.trim().replaceAll(',', ''));
              Navigator.of(dialogContext).pop(value ?? 0);
            },
            child: const Text('فتح الوردية'),
          ),
        ],
      ),
    );

    if (amount == null) return;
    await _runShiftCommand(
      () => widget.state.repository.openShift(amount),
      'اتفتحت الوردية.',
    );
  }

  /// قفل الوردية بالنقدية المعدودة — الفرق وسببه بيتسجلوا في البرنامج.
  Future<void> _closeShiftDialog() async {
    final cashController = TextEditingController(
      text: (_summary?.expectedCash ?? 0).toStringAsFixed(2),
    );
    final notesController = TextEditingController();
    final reasonController = TextEditingController();

    final confirmed = await showDialog<bool>(
      context: context,
      builder: (dialogContext) => AlertDialog(
        title: const Text('قفل الوردية'),
        content: SingleChildScrollView(
          child: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              TextField(
                controller: cashController,
                autofocus: true,
                keyboardType: const TextInputType.numberWithOptions(decimal: true),
                decoration: const InputDecoration(
                  labelText: 'النقدية المعدودة في الدرج',
                ),
              ),
              const SizedBox(height: 10),
              TextField(
                controller: notesController,
                decoration: const InputDecoration(labelText: 'ملاحظات (اختياري)'),
              ),
              const SizedBox(height: 10),
              TextField(
                controller: reasonController,
                decoration: const InputDecoration(labelText: 'سبب الفرق (لو فيه عجز أو زيادة)'),
              ),
            ],
          ),
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.of(dialogContext).pop(false),
            child: const Text('إلغاء'),
          ),
          FilledButton(
            onPressed: () => Navigator.of(dialogContext).pop(true),
            child: const Text('قفل الوردية'),
          ),
        ],
      ),
    );

    if (confirmed != true) return;

    final counted = double.tryParse(cashController.text.trim().replaceAll(',', ''));
    if (counted == null) {
      if (mounted) {
        ScaffoldMessenger.of(context).showSnackBar(
          const SnackBar(content: Text('اكتب مبلغ النقدية المعدودة صح.')),
        );
      }
      return;
    }

    await _runShiftCommand(
      () => widget.state.repository.closeShift(
        countedCash: counted,
        notes: notesController.text,
        differenceReason: reasonController.text,
      ),
      'اتقفلت الوردية.',
    );
  }

  /// تنفيذ أمر فتح/قفل: بيقفل الزراير وقت التنفيذ، بيعرض رسالة السيرفر العربي
  /// لو رفض، وبيرجع يحمّل الشاشة بعد النجاح.
  Future<void> _runShiftCommand(
    Future<ShiftInfo> Function() action,
    String successMessage,
  ) async {
    if (_shiftBusy) return;

    setState(() => _shiftBusy = true);
    try {
      await action();
      if (!mounted) return;
      ScaffoldMessenger.of(context).showSnackBar(SnackBar(content: Text(successMessage)));
      await _load();
    } on ApiException catch (e) {
      if (mounted) {
        ScaffoldMessenger.of(context).showSnackBar(SnackBar(content: Text(e.message)));
      }
    } catch (e) {
      if (mounted) {
        ScaffoldMessenger.of(context).showSnackBar(SnackBar(content: Text('$e')));
      }
    } finally {
      if (mounted) setState(() => _shiftBusy = false);
    }
  }

  /// تقرير الوردية كصورة — نفس أرقام الشاشة (افتتاحي، وارد، صادر، النقد المتوقع).
  Future<void> _shareSummaryImage() async {
    final summary = _summary;
    if (summary == null || _sharing) return;

    setState(() => _sharing = true);
    try {
      final openedAt = summary.openedAt;
      final openedText = openedAt == null
          ? null
          : ShareCard.isolate('${formatDate(openedAt)} ${formatTime(openedAt)}');

      final meta = <String>[
        'الكاشير: ${summary.cashierName}',
        if (openedText != null) 'فتح الوردية: $openedText',
        'عدد الحركات: ${summary.movementCount}',
      ];

      final totals = <MapEntry<String, String>>[
        MapEntry<String, String>('الرصيد الافتتاحي', '${formatMoney(summary.openingBalance)} ج.م.'),
        MapEntry<String, String>('وارد', '${formatMoney(summary.inTotal)} ج.م.'),
        MapEntry<String, String>('صادر', '${formatMoney(summary.outTotal)} ج.م.'),
        MapEntry<String, String>('النقد المتوقع', '${formatMoney(summary.expectedCash)} ج.م.'),
      ];

      await _imageShare.sharePages(
        context,
        <Widget>[
          ShareCard(
            title: 'تقرير وردية',
            subtitle: 'الكاشير: ${summary.cashierName}',
            meta: meta,
            totals: totals,
            footer: 'كليفر — تقرير من تطبيق الموبايل',
          ),
        ],
        fileNamePrefix: 'shift_report',
        subject: 'تقرير وردية — ${summary.cashierName}',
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

  @override
  Widget build(BuildContext context) {
    if (_loading) return const LoadingBox();

    return RefreshIndicator(
      color: CleverColors.brandGreen,
      onRefresh: _load,
      child: ListView(
        physics: const AlwaysScrollableScrollPhysics(),
        padding: const EdgeInsets.all(14),
        children: [
          if (_staleShifts.isNotEmpty) ...[
            _staleBanner(),
            const SizedBox(height: 12),
          ],
          const Text(
            'تقرير الوردية',
            style: TextStyle(fontSize: 16, fontWeight: FontWeight.w800, color: CleverColors.ink),
          ),
          const SizedBox(height: 4),
          const Text(
            'افتح الوردية في أول اليوم واقفلها بآخر اليوم بالنقدية اللي في الدرج.',
            style: TextStyle(fontSize: 12, color: CleverColors.textMuted, height: 1.7),
          ),
          const SizedBox(height: 12),
          Wrap(
            spacing: 8,
            runSpacing: 8,
            children: [
              if (_summary != null)
                FilledButton.icon(
                  onPressed: _sharing ? null : _shareSummaryImage,
                  icon: _sharing
                      ? const SizedBox(
                          width: 16, height: 16, child: CircularProgressIndicator(strokeWidth: 2))
                      : const Icon(Icons.image_outlined, size: 18),
                  label: Text(_sharing ? 'جارٍ التجهيز…' : 'مشاركة التقرير كصورة'),
                ),
              if (_shift?.isOpen == true)
                OutlinedButton.icon(
                  onPressed: _shiftBusy ? null : _closeShiftDialog,
                  icon: _shiftBusy
                      ? const SizedBox(width: 16, height: 16, child: CircularProgressIndicator(strokeWidth: 2))
                      : const Icon(Icons.lock_outline, size: 18),
                  label: const Text('قفل الوردية'),
                )
              else
                FilledButton.icon(
                  onPressed: _shiftBusy ? null : _openShiftDialog,
                  icon: _shiftBusy
                      ? const SizedBox(width: 16, height: 16, child: CircularProgressIndicator(strokeWidth: 2))
                      : const Icon(Icons.lock_open_outlined, size: 18),
                  label: const Text('فتح وردية'),
                ),
            ],
          ),
          const SizedBox(height: 12),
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
          ..._buildBody(),
        ],
      ),
    );
  }

  List<Widget> _buildBody() {
    final shift = _shift;
    if (shift == null || !shift.isOpen) {
      return [
        CleverCard(
          padding: const EdgeInsets.all(16),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              Row(
                children: [
                  const Icon(Icons.info_outline, color: CleverColors.textMuted, size: 20),
                  const SizedBox(width: 8),
                  Expanded(
                    child: Text(
                      'مفيش وردية مفتوحة دلوقتي',
                      style: const TextStyle(
                        fontSize: 15,
                        fontWeight: FontWeight.w800,
                        color: CleverColors.ink,
                      ),
                    ),
                  ),
                ],
              ),
              const SizedBox(height: 8),
              const Text(
                'الوردية بتتفتح وتتقفل من برنامج كليفر على الكمبيوتر. '
                'أول ما تفتح من هناك، بياناتها ورصيدها هتظهر هنا.',
                style: TextStyle(fontSize: 13, color: CleverColors.textMuted, height: 1.7),
              ),
            ],
          ),
        ),
      ];
    }

    final summary = _summary;
    final widgets = <Widget>[
      _shiftCard(shift),
      const SizedBox(height: 10),
      CleverCard(
        padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 4),
        child: ListTile(
          contentPadding: EdgeInsets.zero,
          leading: const Icon(Icons.assignment_turned_in_outlined, color: CleverColors.brandGreen),
          title: const Text(
            'مستند تسليم الوردية',
            style: TextStyle(fontSize: 14, fontWeight: FontWeight.w800, color: CleverColors.ink),
          ),
          subtitle: const Text(
            'أرقام الدرج كاملة اللي بتتسلّم عليها',
            style: TextStyle(fontSize: 12, color: CleverColors.textMuted),
          ),
          trailing: const Icon(Icons.chevron_left, color: CleverColors.textMuted),
          onTap: () => Navigator.of(context).push(
            MaterialPageRoute(
              builder: (_) => ShiftHandoverScreen(state: widget.state, shiftId: shift.id),
            ),
          ),
        ),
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
    ];

    final others = _openShifts.where((s) => s.id != shift.id).toList();
    if (others.isNotEmpty) {
      widgets
        ..add(const SizedBox(height: 14))
        ..add(const Text(
          'ورديات مفتوحة تانية',
          style: TextStyle(fontSize: 14, fontWeight: FontWeight.w800, color: CleverColors.ink),
        ))
        ..add(const SizedBox(height: 8));
      for (final other in others) {
        widgets
          ..add(_otherShiftRow(other))
          ..add(const SizedBox(height: 8));
      }
    }

    return widgets;
  }

  Widget _shiftCard(ShiftInfo shift) => CleverCard(
        padding: const EdgeInsets.all(16),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            Row(
              children: [
                const Icon(Icons.lock_open, color: CleverColors.brandGreen, size: 20),
                const SizedBox(width: 8),
                Expanded(
                  child: Text(
                    'الوردية المفتوحة — ${shift.cashierName}',
                    style: const TextStyle(
                      fontSize: 15,
                      fontWeight: FontWeight.w800,
                      color: CleverColors.ink,
                    ),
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
            _row('التاريخ', formatDate(shift.openedAt)),
            const SizedBox(height: 8),
            _row('الحالة', shift.statusLabel.isEmpty ? 'مفتوحة' : shift.statusLabel),
            if (shift.notes != null && shift.notes!.trim().isNotEmpty) ...[
              const SizedBox(height: 8),
              _row('ملاحظات', shift.notes!),
            ],
          ],
        ),
      );

  Widget _otherShiftRow(ShiftInfo shift) => CleverCard(
        child: Row(
          children: [
            const Icon(Icons.person_outline, size: 18, color: CleverColors.textMuted),
            const SizedBox(width: 8),
            Expanded(
              child: Text(
                '${shift.cashierName} — من ${formatTime(shift.openedAt)}',
                style: const TextStyle(fontSize: 13, color: CleverColors.text),
              ),
            ),
            Text(
              formatMoney(shift.expectedCash),
              style: const TextStyle(
                fontSize: 14,
                fontWeight: FontWeight.w800,
                color: CleverColors.ink,
              ),
            ),
          ],
        ),
      );

  Widget _row(String label, String value) => Row(
        children: [
          Expanded(
            child: Text(label, style: const TextStyle(fontSize: 14, color: CleverColors.text)),
          ),
          Text(
            value,
            style: const TextStyle(
              fontSize: 15,
              fontWeight: FontWeight.w800,
              color: CleverColors.ink,
            ),
          ),
        ],
      );
}
