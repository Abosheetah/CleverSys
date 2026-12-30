import 'package:flutter/material.dart';

/// نفس هوية برنامج كليفر على ويندوز — القيم من src/CleverSys.App/wwwroot/app.css
class CleverColors {
  static const brandGreen = Color(0xFF02623D);
  static const brandGreenHover = Color(0xFF014B2E);
  static const brandGreenDeep = Color(0xFF052F26);
  static const brandGreenSoft = Color(0xFFE8F2ED);
  static const brandOrange = Color(0xFFFDA402);
  static const brandOrangeHover = Color(0xFFE08E00);
  static const brandOrangeSoft = Color(0xFFFFF3D0);
  static const ink = Color(0xFF1F2937);
  static const text = Color(0xFF374151);
  static const textMuted = Color(0xFF9CA3AF);
  static const sand = Color(0xFFF6F9F7);
  static const sand2 = Color(0xFFEEF5F0);
  static const card = Colors.white;
  static const line = Color(0xFFD9E6DF);
  static const danger = Color(0xFFC0392B);
  static const dangerSoft = Color(0xFFFBEAE7);

  /// ظل الكروت — بديل ثابت بدل withOpacity
  static const shadow = Color(0x14111827);
}

const double kRadius = 12;
const double kRadiusSm = 10;
const double kRadiusXs = 8;

// ── نظام المسافات: مضاعفات 4dp بس، عشان كل الشاشات تتنفس بنفس الإيقاع ──
const double kSpace4 = 4;
const double kSpace8 = 8;
const double kSpace12 = 12;
const double kSpace16 = 16;
const double kSpace24 = 24;

/// أقل مساحة لمس مريحة للإصبع (Material: 48×48dp).
const double kTouchMin = 48;

/// ارتفاع شريط التنقل السفلي — يوسّع الأيقونة والنص من غير ما يركبوا على بعض.
const double kNavBarHeight = 72;

ThemeData cleverTheme() {
  final base = ThemeData(
    useMaterial3: true,
    colorScheme: ColorScheme.fromSeed(
      seedColor: CleverColors.brandGreen,
      primary: CleverColors.brandGreen,
      secondary: CleverColors.brandOrange,
      surface: CleverColors.card,
      error: CleverColors.danger,
      brightness: Brightness.light,
    ),
    scaffoldBackgroundColor: CleverColors.sand,
  );

  return base.copyWith(
    textTheme: base.textTheme.apply(
      bodyColor: CleverColors.text,
      displayColor: CleverColors.ink,
    ),
    navigationBarTheme: NavigationBarThemeData(
      height: kNavBarHeight,
      backgroundColor: CleverColors.card,
      indicatorColor: CleverColors.brandGreenSoft,
      elevation: 0,
      labelBehavior: NavigationDestinationLabelBehavior.alwaysShow,
      labelTextStyle: WidgetStateProperty.resolveWith((states) {
        final selected = states.contains(WidgetState.selected);
        return TextStyle(
          fontSize: 11,
          height: 1.2,
          fontWeight: selected ? FontWeight.w700 : FontWeight.w500,
          color: selected ? CleverColors.brandGreen : CleverColors.textMuted,
        );
      }),
      iconTheme: WidgetStateProperty.resolveWith((states) {
        final selected = states.contains(WidgetState.selected);
        return IconThemeData(
          size: 22,
          color: selected ? CleverColors.brandGreen : CleverColors.textMuted,
        );
      }),
    ),
    appBarTheme: const AppBarTheme(
      backgroundColor: CleverColors.brandGreen,
      foregroundColor: Colors.white,
      // العنوان على اليمين (بداية السطر في RTL) — أوضح للتسلسل البصري من العنوان في النص.
      centerTitle: false,
      elevation: 0,
      titleTextStyle: TextStyle(
        color: Colors.white,
        fontSize: 18,
        fontWeight: FontWeight.w700,
      ),
    ),
    cardTheme: CardThemeData(
      color: CleverColors.card,
      elevation: 0,
      margin: EdgeInsets.zero,
      shape: RoundedRectangleBorder(
        borderRadius: BorderRadius.circular(kRadius),
        side: const BorderSide(color: CleverColors.line),
      ),
    ),
    inputDecorationTheme: InputDecorationTheme(
      filled: true,
      fillColor: Colors.white,
      contentPadding: const EdgeInsets.symmetric(horizontal: 14, vertical: 14),
      border: OutlineInputBorder(
        borderRadius: BorderRadius.circular(kRadiusSm),
        borderSide: const BorderSide(color: CleverColors.line),
      ),
      enabledBorder: OutlineInputBorder(
        borderRadius: BorderRadius.circular(kRadiusSm),
        borderSide: const BorderSide(color: CleverColors.line),
      ),
      focusedBorder: OutlineInputBorder(
        borderRadius: BorderRadius.circular(kRadiusSm),
        borderSide: const BorderSide(color: CleverColors.brandGreen, width: 1.6),
      ),
      labelStyle: const TextStyle(color: CleverColors.textMuted),
    ),
    filledButtonTheme: FilledButtonThemeData(
      style: FilledButton.styleFrom(
        backgroundColor: CleverColors.brandGreen,
        foregroundColor: Colors.white,
        minimumSize: const Size.fromHeight(50),
        shape: RoundedRectangleBorder(
          borderRadius: BorderRadius.circular(kRadiusSm),
        ),
        textStyle: const TextStyle(fontSize: 16, fontWeight: FontWeight.w700),
      ),
    ),
    textButtonTheme: TextButtonThemeData(
      style: TextButton.styleFrom(foregroundColor: CleverColors.brandGreen),
    ),
    dividerTheme: const DividerThemeData(color: CleverColors.line, thickness: 1),
    chipTheme: base.chipTheme.copyWith(
      backgroundColor: CleverColors.brandGreenSoft,
      labelStyle: const TextStyle(color: CleverColors.brandGreen, fontWeight: FontWeight.w600),
      side: BorderSide.none,
    ),
  );
}

