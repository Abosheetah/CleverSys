import 'package:flutter/material.dart';

import '../api/api_client.dart';
import '../data/app_state.dart';
import '../data/models.dart';
import '../theme/clever_theme.dart';
import '../widgets/ui.dart';

/// استلام تحويل مخزن: البضاعة اللي وصلت من فرع تاني — كاملة أو جزئية.
/// العامل بيشوف البنود ويكتب اللي وصل فعلاً، والسيرفر بيحرك المخزون بالكميات دي بس.
class TransfersScreen extends StatefulWidget {
  const TransfersScreen({super.key, required this.state});

  final AppState state;

  @override
  State<TransfersScreen> createState() => _TransfersScreenState();
}

class _TransfersScreenState extends State<TransfersScreen> {
  List<StockTransferSummary> _transfers = [];
  bool _loading = true;
  bool _saving = false;
  String? _error;
  String? _notice;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) => _load());
  }

  Future<void> _load() async {
    setState(() => _loading = true);
    try {
      final transfers = await widget.state.repository.stockTransfers(status: 'Sent');
      if (!mounted) return;
      setState(() {
        _transfers = transfers;
        _loading = false;
        _error = null;
      });
    } catch (e) {
      if (!mounted) return;
      setState(() {
        _loading = false;
        _error = e is ApiException ? e.message : 'تعذر تحميل التحويلات.';
      });
    }
  }

  Future<void> _receive(StockTransferSummary transfer, {Map<String, double>? lines}) async {
    setState(() {
      _saving = true;
      _error = null;
    });

    try {
      final saved = await widget.state.repository.receiveTransfer(
        transferId: transfer.id,
        lines: lines,
      );

      if (!mounted) return;
      setState(() {
        _saving = false;
        _notice = saved.isReceived
            ? 'التحويل ${saved.number} اتاستلم بالكامل.'
            : 'اتسجل استلام جزئي في ${saved.number} — باقي ${formatQty(saved.remainingTotal)}.';
      });
      await _load();
    } catch (e) {
      if (!mounted) return;
      setState(() {
        _saving = false;
        _error = e is ApiException ? e.message : 'تعذر استلام التحويل.';
      });
    }
  }

  Future<void> _partialReceive(StockTransferSummary transfer) async {
    final controllers = <String, TextEditingController>{
      for (final line in transfer.lines)
        if (!line.isDone)
          line.lineId: TextEditingController(text: formatQty(line.remainingQuantity)),
    };

    final confirmed = await showDialog<bool>(
      context: context,
      builder: (dialogContext) => AlertDialog(
        title: Text('استلام ${transfer.number}'),
        content: SingleChildScrollView(
          child: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              const Text(
                'اكتب الكمية اللي وصلت فعلاً في كل بند — الباقي يفضل مستني.',
                style: TextStyle(fontSize: 12, height: 1.6),
              ),
              const SizedBox(height: 10),
              for (final line in transfer.lines)
                if (!line.isDone)
                  Padding(
                    padding: const EdgeInsets.only(bottom: 8),
                    child: TextField(
                      controller: controllers[line.lineId],
                      keyboardType: const TextInputType.numberWithOptions(decimal: true),
                      decoration: InputDecoration(
                        labelText: line.itemName,
                        helperText: 'المتبقي ${formatQty(line.remainingQuantity)}',
                      ),
                    ),
                  ),
            ],
          ),
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.of(dialogContext).pop(false),
            child: const Text('إلغاء'),
          ),
          TextButton(
            onPressed: () => Navigator.of(dialogContext).pop(true),
            child: const Text('استلام'),
          ),
        ],
      ),
    );

    if (confirmed != true) return;

    final received = <String, double>{};
    for (final entry in controllers.entries) {
      final value = double.tryParse(entry.value.text.trim()) ?? 0;
      if (value < 0) {
        setState(() => _error = 'الكمية المستلمة لا تكون بالسالب.');
        return;
      }
      if (value > 0) {
        received[entry.key] = value;
      }
    }

    if (received.isEmpty) {
      setState(() => _error = 'مفيش كميات اتكتبت للاستلام.');
      return;
    }

    await _receive(transfer, lines: received);
  }

  @override
  Widget build(BuildContext context) {
    if (_loading && _transfers.isEmpty) {
      return const LoadingBox();
    }

    return RefreshIndicator(
      onRefresh: _load,
      child: ListView(
        padding: const EdgeInsets.all(12),
        children: [
          if (_error != null) _banner(_error!, CleverColors.dangerSoft, CleverColors.danger),
          if (_notice != null) _banner(_notice!, CleverColors.brandGreenSoft, CleverColors.brandGreen),
          if (_transfers.isEmpty)
            const Padding(
              padding: EdgeInsets.symmetric(vertical: 32),
              child: Center(
                child: Text('مفيش تحويلات مستنية استلام.', style: TextStyle(color: CleverColors.textMuted)),
              ),
            )
          else
            ..._transfers.map((transfer) => Container(
                  margin: const EdgeInsets.only(bottom: 10),
                  padding: const EdgeInsets.all(12),
                  decoration: BoxDecoration(
                    color: Colors.white,
                    borderRadius: BorderRadius.circular(12),
                    border: Border.all(color: const Color(0xFFE5E7EB)),
                  ),
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Row(
                        children: [
                          Expanded(
                            child: Text(
                              '${transfer.number} · ${transfer.fromWarehouseName} ← ${transfer.toWarehouseName}',
                              style: const TextStyle(fontSize: 13, fontWeight: FontWeight.bold),
                            ),
                          ),
                          Text(
                            'باقي ${formatQty(transfer.remainingTotal)}',
                            style: const TextStyle(fontSize: 12, color: CleverColors.brandOrangeHover),
                          ),
                        ],
                      ),
                      const SizedBox(height: 6),
                      ...transfer.lines.map((line) => Padding(
                            padding: const EdgeInsets.only(bottom: 4),
                            child: Row(
                              children: [
                                Expanded(
                                  child: Text(
                                    line.itemName,
                                    style: const TextStyle(fontSize: 12, color: CleverColors.text),
                                  ),
                                ),
                                Text(
                                  'وصل ${formatQty(line.receivedQuantity)} / ${formatQty(line.quantity)}',
                                  style: TextStyle(
                                    fontSize: 11,
                                    color: line.isDone ? CleverColors.brandGreen : CleverColors.textMuted,
                                  ),
                                ),
                              ],
                            ),
                          )),
                      const SizedBox(height: 8),
                      Row(
                        children: [
                          Expanded(
                            child: OutlinedButton(
                              onPressed: _saving ? null : () => _partialReceive(transfer),
                              child: const Text('استلام جزئي'),
                            ),
                          ),
                          const SizedBox(width: 8),
                          Expanded(
                            child: FilledButton(
                              onPressed: _saving ? null : () => _receive(transfer),
                              child: const Text('استلام الكل'),
                            ),
                          ),
                        ],
                      ),
                    ],
                  ),
                )),
        ],
      ),
    );
  }

  Widget _banner(String message, Color background, Color foreground) => Container(
        margin: const EdgeInsets.only(bottom: 10),
        padding: const EdgeInsets.all(10),
        decoration: BoxDecoration(color: background, borderRadius: BorderRadius.circular(10)),
        child: Text(message, style: TextStyle(fontSize: 12, color: foreground)),
      );
}
