import 'package:flutter/material.dart';

import '../theme/clever_theme.dart';

/// تنسيق فلوس بأرقام إنجليزية وفاصلة آلاف — أوضح في القراءة السريعة.
String formatMoney(num value) {
  final negative = value < 0;
  final cents = (value.abs() * 100).round();
  final whole = (cents ~/ 100).toString();
  final frac = (cents % 100).toString().padLeft(2, '0');
  final buffer = StringBuffer();
  for (var i = 0; i < whole.length; i++) {
    if (i > 0 && (whole.length - i) % 3 == 0) {
      buffer.write(',');
    }
    buffer.write(whole[i]);
  }

  return '${negative ? '-' : ''}$buffer.$frac';
}

String formatQty(num value) {
  if (value == value.roundToDouble()) {
    return value.round().toString();
  }
  return value.toStringAsFixed(2);
}

String formatDate(DateTime? value) {
  if (value == null) return '—';
  final local = value.toLocal();
  final month = local.month.toString().padLeft(2, '0');
  final day = local.day.toString().padLeft(2, '0');
  return '${local.year}/$month/$day';
}

String formatTime(DateTime? value) {
  if (value == null) return '—';
  final local = value.toLocal();
  final hour = local.hour.toString().padLeft(2, '0');
  final minute = local.minute.toString().padLeft(2, '0');
  return '$hour:$minute';
}

/// كارت أبيض بحواف دائرية — نفس شكل كروت برنامج كليفر.
class CleverCard extends StatelessWidget {
  const CleverCard({super.key, required this.child, this.padding = const EdgeInsets.all(kSpace16)});

  final Widget child;
  final EdgeInsets padding;

  @override
  Widget build(BuildContext context) {
    return Container(
      padding: padding,
      decoration: BoxDecoration(
        color: CleverColors.card,
        borderRadius: BorderRadius.circular(kRadius),
        border: Border.all(color: CleverColors.line),
        boxShadow: const [
          BoxShadow(color: CleverColors.shadow, blurRadius: 16, offset: Offset(0, 4)),
        ],
      ),
      child: child,
    );
  }
}

/// شعار كليفر — نفس صورة البرنامج الرسمية (assets/images/cleversys-logo.png).
/// الصورة خلفيتها شفافة، فلو هتحطها على لون غامق (زي هيدر أخضر) استخدم onLightTile.
class CleverLogo extends StatelessWidget {
  const CleverLogo({super.key, this.size = 32, this.onLightTile = false});

  /// ارتفاع الشعار بالبكسل — العرض بيتحسب من نسبة الصورة (240×280).
  final double size;

  /// بيلف الشعار في مربع أبيض بحواف دائرية — للخلفيات الغامقة.
  final bool onLightTile;

  @override
  Widget build(BuildContext context) {
    final logo = Image.asset(
      'assets/images/cleversys-logo.png',
      height: size,
      width: size * 240 / 280,
      fit: BoxFit.contain,
      filterQuality: FilterQuality.high,
      semanticLabel: 'كليفر',
    );

    if (!onLightTile) return logo;

    return Container(
      padding: EdgeInsets.all(size * 0.2),
      decoration: BoxDecoration(
        color: Colors.white,
        borderRadius: BorderRadius.circular(size * 0.36),
      ),
      child: logo,
    );
  }
}

/// بطاقة رقم كبيرة — بتستخدم في شاشة «النهاردة».
class MetricCard extends StatelessWidget {
  const MetricCard({
    super.key,
    required this.title,
    required this.value,
    this.subtitle,
    this.icon,
    this.accent = CleverColors.brandGreen,
  });

  final String title;
  final String value;
  final String? subtitle;
  final IconData? icon;
  final Color accent;

  @override
  Widget build(BuildContext context) {
    return CleverCard(
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            children: [
              if (icon != null) ...[
                Icon(icon, size: 18, color: accent),
                const SizedBox(width: 6),
              ],
              Expanded(
                child: Text(
                  title,
                  maxLines: 1,
                  overflow: TextOverflow.ellipsis,
                  style: const TextStyle(fontSize: 13, color: CleverColors.textMuted),
                ),
              ),
            ],
          ),
          const SizedBox(height: kSpace8),
          // الأرقام الكبيرة بتصغر لوحدها بدل ما تطلع بره الكارت.
          FittedBox(
            fit: BoxFit.scaleDown,
            alignment: AlignmentDirectional.centerStart,
            child: Text(
              value,
              maxLines: 1,
              style: TextStyle(fontSize: 22, fontWeight: FontWeight.w800, color: accent),
            ),
          ),
          if (subtitle != null) ...[
            const SizedBox(height: kSpace4),
            Text(
              subtitle!,
              maxLines: 2,
              overflow: TextOverflow.ellipsis,
              style: const TextStyle(fontSize: 12, color: CleverColors.textMuted, height: 1.5),
            ),
          ],
        ],
      ),
    );
  }
}

/// شريط «آخر تحديث» + تنبيه إن البيانات من الكاش.
class CacheBanner extends StatelessWidget {
  const CacheBanner({super.key, required this.fromCache, required this.cachedAt});

  final bool fromCache;
  final DateTime? cachedAt;

  @override
  Widget build(BuildContext context) {
    final text = fromCache
        ? 'مفيش اتصال — بتشوف آخر بيانات محفوظة (${formatDate(cachedAt)} ${formatTime(cachedAt)})'
        : 'آخر تحديث ${formatTime(cachedAt)}';

    return Container(
      width: double.infinity,
      padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 8),
      decoration: BoxDecoration(
        color: fromCache ? CleverColors.brandOrangeSoft : CleverColors.brandGreenSoft,
        borderRadius: BorderRadius.circular(kRadiusXs),
      ),
      child: Row(
        children: [
          Icon(
            fromCache ? Icons.cloud_off : Icons.cloud_done,
            size: 16,
            color: fromCache ? CleverColors.brandOrangeHover : CleverColors.brandGreen,
          ),
          const SizedBox(width: 8),
          Expanded(
            child: Text(
              text,
              style: TextStyle(
                fontSize: 12,
                color: fromCache ? CleverColors.brandOrangeHover : CleverColors.brandGreen,
              ),
            ),
          ),
        ],
      ),
    );
  }
}

class StateMessage extends StatelessWidget {
  const StateMessage({
    super.key,
    required this.message,
    this.icon = Icons.info_outline,
    this.onRetry,
    this.retryLabel = 'حاول تاني',
  });

  final String message;
  final IconData icon;
  final VoidCallback? onRetry;
  final String retryLabel;

  @override
  Widget build(BuildContext context) {
    return Center(
      child: Padding(
        padding: const EdgeInsets.all(24),
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            Icon(icon, size: 44, color: CleverColors.textMuted),
            const SizedBox(height: 12),
            Text(
              message,
              textAlign: TextAlign.center,
              style: const TextStyle(color: CleverColors.text, height: 1.6),
            ),
            if (onRetry != null) ...[
              const SizedBox(height: 16),
              OutlinedButton(onPressed: onRetry, child: Text(retryLabel)),
            ],
          ],
        ),
      ),
    );
  }
}

class LoadingBox extends StatelessWidget {
  const LoadingBox({super.key});

  @override
  Widget build(BuildContext context) {
    return const Center(
      child: Padding(
        padding: EdgeInsets.all(32),
        child: CircularProgressIndicator(color: CleverColors.brandGreen),
      ),
    );
  }
}

