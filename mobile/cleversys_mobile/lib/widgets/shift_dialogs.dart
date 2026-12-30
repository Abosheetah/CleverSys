import 'package:flutter/material.dart';

/// نتيجة نافذة قفل الوردية: النقدية المعدودة والملاحظات وسبب الفرق.
class CloseShiftResult {
  const CloseShiftResult({
    required this.countedCash,
    required this.notes,
    required this.differenceReason,
  });

  final double countedCash;
  final String notes;
  final String differenceReason;
}

/// نافذة فتح وردية: بترجع الرصيد الافتتاحي، أو null لو المستخدم لغى.
Future<double?> showOpenShiftDialog(BuildContext context) {
  final controller = TextEditingController();

  return showDialog<double>(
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
}

/// نافذة قفل وردية: النقدية المعدودة (ابتداءً من المتوقع في الخزنة)، ملاحظات،
/// وسبب الفرق. بترجع null لو المستخدم لغى أو كتب مبلغ مش رقم.
Future<CloseShiftResult?> showCloseShiftDialog(
  BuildContext context, {
  required double expectedCash,
}) {
  final cashController = TextEditingController(text: expectedCash.toStringAsFixed(2));
  final notesController = TextEditingController();
  final reasonController = TextEditingController();

  return showDialog<CloseShiftResult>(
    context: context,
    builder: (dialogContext) => AlertDialog(
      title: const Text('قفل الوردية'),
      content: SingleChildScrollView(
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            Text(
              'المتوقع في الخزنة: ${expectedCash.toStringAsFixed(2)}',
              style: Theme.of(dialogContext).textTheme.bodySmall,
            ),
            const SizedBox(height: 8),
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
          onPressed: () => Navigator.of(dialogContext).pop(),
          child: const Text('إلغاء'),
        ),
        FilledButton(
          onPressed: () {
            final counted = double.tryParse(cashController.text.trim().replaceAll(',', ''));
            if (counted == null) return;
            Navigator.of(dialogContext).pop(CloseShiftResult(
              countedCash: counted,
              notes: notesController.text,
              differenceReason: reasonController.text,
            ));
          },
          child: const Text('قفل الوردية'),
        ),
      ],
    ),
  );
}
