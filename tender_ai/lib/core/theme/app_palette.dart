import 'package:flutter/material.dart';

@immutable
class AppPalette extends ThemeExtension<AppPalette> {
  final Color bg;
  final Color surface;
  final Color surface2;
  final Color border;
  final Color borderSoft;
  final Color ink;
  final Color inkDim;
  final Color inkMute;
  final Color accent;
  final Color accent2;
  final Color gold;
  final Color green;
  final Color orange;
  final Color red;

  const AppPalette({
    required this.bg,
    required this.surface,
    required this.surface2,
    required this.border,
    required this.borderSoft,
    required this.ink,
    required this.inkDim,
    required this.inkMute,
    required this.accent,
    required this.accent2,
    required this.gold,
    required this.green,
    required this.orange,
    required this.red,
  });

  static const dark = AppPalette(
    bg: Color(0xFF1F1F1F),
    surface: Color(0xFF262626),
    surface2: Color(0xFF2E2E2E),
    border: Color(0xFF333333),
    borderSoft: Color(0xFF2A2A2A),
    ink: Color(0xFFF5F5F7),
    inkDim: Color(0xFF9A9A9F),
    inkMute: Color(0xFF6F6F74),
    accent: Color(0xFF4F7CFF),
    accent2: Color(0xFF7BA0FF),
    gold: Color(0xFFFFB547),
    green: Color(0xFF3CCB7F),
    orange: Color(0xFFFFA640),
    red: Color(0xFFFF6B6B),
  );

  static const light = AppPalette(
    bg: Color(0xFFF7F8FA),
    surface: Color(0xFFFFFFFF),
    surface2: Color(0xFFF1F2F5),
    border: Color(0xFFE3E5EA),
    borderSoft: Color(0xFFEEF0F4),
    ink: Color(0xFF1A1B1F),
    inkDim: Color(0xFF5C5F66),
    inkMute: Color(0xFF8B8E96),
    accent: Color(0xFF3E68FF),
    accent2: Color(0xFF6587FF),
    gold: Color(0xFFE8A53C),
    green: Color(0xFF1FA877),
    orange: Color(0xFFE08A2B),
    red: Color(0xFFE53E5B),
  );

  @override
  AppPalette copyWith() => this;

  @override
  AppPalette lerp(ThemeExtension<AppPalette>? other, double t) {
    if (other is! AppPalette) return this;
    Color mix(Color a, Color b) => Color.lerp(a, b, t) ?? b;
    return AppPalette(
      bg: mix(bg, other.bg),
      surface: mix(surface, other.surface),
      surface2: mix(surface2, other.surface2),
      border: mix(border, other.border),
      borderSoft: mix(borderSoft, other.borderSoft),
      ink: mix(ink, other.ink),
      inkDim: mix(inkDim, other.inkDim),
      inkMute: mix(inkMute, other.inkMute),
      accent: mix(accent, other.accent),
      accent2: mix(accent2, other.accent2),
      gold: mix(gold, other.gold),
      green: mix(green, other.green),
      orange: mix(orange, other.orange),
      red: mix(red, other.red),
    );
  }
}

extension AppPaletteContext on BuildContext {
  AppPalette get pal =>
      Theme.of(this).extension<AppPalette>() ?? AppPalette.dark;
}
