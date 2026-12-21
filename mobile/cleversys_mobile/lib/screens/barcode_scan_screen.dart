import 'package:flutter/material.dart';
import 'package:mobile_scanner/mobile_scanner.dart';

import '../theme/clever_theme.dart';

/// شاشة مسح الباركود بالكاميرا — بترجّع نص الباركود أول ما يتقرأ.
/// لو الكاميرا مش متاحة أو الإذن مرفوض، الشاشة بتقول كده وترجع،
/// والكاشير بيكمّل بالبحث اليدوي (البحث اليدوي شغال دايمًا في شاشة البيع).
class BarcodeScanScreen extends StatefulWidget {
  const BarcodeScanScreen({super.key});

  @override
  State<BarcodeScanScreen> createState() => _BarcodeScanScreenState();
}

class _BarcodeScanScreenState extends State<BarcodeScanScreen> {
  late final MobileScannerController _controller;
  bool _handled = false;
  bool _torchOn = false;
  String? _cameraError;

  @override
  void initState() {
    super.initState();
    _controller = MobileScannerController(
      // بيمنع قراءة نفس الباركود مرتين ورا بعض بسرعة
      detectionSpeed: DetectionSpeed.noDuplicates,
      formats: const [
        BarcodeFormat.ean13,
        BarcodeFormat.ean8,
        BarcodeFormat.upcA,
        BarcodeFormat.upcE,
        BarcodeFormat.code128,
        BarcodeFormat.code39,
        BarcodeFormat.code93,
        BarcodeFormat.itf,
        BarcodeFormat.codabar,
        BarcodeFormat.qrCode,
      ],
    );
  }

  @override
  void dispose() {
    _controller.dispose();
    super.dispose();
  }

  void _onDetect(BarcodeCapture capture) {
    if (_handled) return;

    for (final barcode in capture.barcodes) {
      final value = barcode.rawValue?.trim();
      if (value != null && value.isNotEmpty) {
        _handled = true;
        Navigator.of(context).pop(value);
        return;
      }
    }
  }

  Future<void> _toggleTorch() async {
    try {
      await _controller.toggleTorch();
      if (!mounted) return;
      setState(() => _torchOn = !_torchOn);
    } catch (_) {
      // بعض الأجهزة مش بتدعم الفلاش — مفيش داعي نزعج الكاشير برسالة.
    }
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(
        title: const Text('مسح الباركود'),
        actions: [
          IconButton(
            tooltip: 'الفلاش',
            onPressed: _toggleTorch,
            icon: Icon(_torchOn ? Icons.flash_on : Icons.flash_off),
          ),
        ],
      ),
      body: Stack(
        children: [
          MobileScanner(
            controller: _controller,
            onDetect: _onDetect,
            errorBuilder: (context, error) {
              _cameraError = 'الكاميرا مش متاحة: ${error.errorCode.name}';
              return _CameraProblem(
                message: 'مش قادر أفتح الكاميرا. اتأكد من إذن الكاميرا في إعدادات الموبايل، '
                    'أو استخدم البحث اليدوي.',
                onClose: () => Navigator.of(context).pop(),
              );
            },
          ),
          if (_cameraError == null)
            Positioned(
              left: 0,
              right: 0,
              bottom: 32,
              child: Center(
                child: Container(
                  padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 10),
                  decoration: BoxDecoration(
                    color: CleverColors.brandGreenDeep,
                    borderRadius: BorderRadius.circular(kRadiusXs),
                  ),
                  child: const Text(
                    'وجّه الكاميرا ناحية الباركود',
                    style: TextStyle(color: Colors.white, fontSize: 13),
                  ),
                ),
              ),
            ),
          Positioned(
            left: 16,
            right: 16,
            top: 16,
            child: Container(
              padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 8),
              decoration: BoxDecoration(
                color: Colors.black.withValues(alpha: 0.45),
                borderRadius: BorderRadius.circular(kRadiusXs),
              ),
              child: const Text(
                'لو الباركود مش بيتقرأ، ارجع واستخدم البحث بالاسم أو الكود.',
                style: TextStyle(color: Colors.white, fontSize: 12, height: 1.6),
              ),
            ),
          ),
        ],
      ),
    );
  }
}

class _CameraProblem extends StatelessWidget {
  const _CameraProblem({required this.message, required this.onClose});

  final String message;
  final VoidCallback onClose;

  @override
  Widget build(BuildContext context) {
    return Container(
      color: CleverColors.sand,
      child: Center(
        child: Padding(
          padding: const EdgeInsets.all(24),
          child: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              const Icon(Icons.no_photography_outlined, size: 44, color: CleverColors.textMuted),
              const SizedBox(height: 12),
              Text(
                message,
                textAlign: TextAlign.center,
                style: const TextStyle(height: 1.7),
              ),
              const SizedBox(height: 16),
              OutlinedButton(onPressed: onClose, child: const Text('رجوع للبحث اليدوي')),
            ],
          ),
        ),
      ),
    );
  }
}
