import 'dart:math' as math;
import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:tender_ai/core/storage/token_storage.dart';
import 'package:go_router/go_router.dart';
import 'package:tender_ai/core/api/api_client.dart';

/// SmartTender splash screen.
/// Animation timeline (~2.4s total):
///   0.15–1.20s  ring of magnifier draws (stroke)
///   0.55–1.10s  6 "tender" dots pop inside the lens
///   1.00–1.45s  handle of magnifier draws
///   1.25–1.80s  golden check mark draws inside the lens
///   1.55s+      "Smart Tender" wordmark + tagline fade up
///   1.70–2.20s  diagonal shine sweep across the lens
class SplashScreen extends StatefulWidget {
  const SplashScreen({super.key});

  @override
  State<SplashScreen> createState() => _SplashScreenState();
}

class _SplashScreenState extends State<SplashScreen>
    with TickerProviderStateMixin {
  late final AnimationController _c;
  late final AnimationController _shineLoop;

  // Brand colors
  static const _bg = Color(0xFF1F1F1F);
  static const _accent = Color(0xFF4F7CFF);
  static const _accent2 = Color(0xFF7BA0FF);
  static const _gold = Color(0xFFFFB547);
  static const _ink = Color(0xFFF5F5F7);
  static const _inkDim = Color(0xFF9A9A9F);

  @override
  void initState() {
    super.initState();
    _c = AnimationController(
      vsync: this,
      duration: const Duration(milliseconds: 2400),
    )..forward();

    _shineLoop = AnimationController(
      vsync: this,
      duration: const Duration(milliseconds: 1600),
    );

    _checkToken();
  }

  Future<void> _checkToken() async {
    await Future.delayed(const Duration(seconds: 2));
    final tokenStorage = TokenStorage();
    final token = await tokenStorage.getToken();

    if (token == null) {
      if (!mounted) return;
      context.go('/login');
      return;
    }

    try {
      await ApiClient().get('/api/search/GetProfiles');
      if (!mounted) return;
      context.go('/home');
    } on DioException catch (e) {
      if (e.response?.statusCode == 401) {
        await tokenStorage.deleteToken();
        if (!mounted) return;
        context.go('/login');
      } else {
        if (!mounted) return;
        context.go('/home');
      }
    } catch (_) {
      if (!mounted) return;
      context.go('/home');
    }
  }

  @override
  void dispose() {
    _c.dispose();
    _shineLoop.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      backgroundColor: _bg,
      body: Stack(
        children: [
          // Soft radial glow background
          const _BackgroundGlow(),

          Center(
            child: Column(
              mainAxisSize: MainAxisSize.min,
              children: [
                // Logo
                SizedBox(
                  width: 180,
                  height: 180,
                  child: AnimatedBuilder(
                    animation: _c,
                    builder: (_, __) => CustomPaint(
                      painter: _LogoPainter(
                        progress: _c.value,
                        accent: _accent,
                        accent2: _accent2,
                        gold: _gold,
                      ),
                    ),
                  ),
                ),

                const SizedBox(height: 38),

                // Wordmark
                _FadeUp(
                  controller: _c,
                  beginAt: 0.65, // 1.55s / 2.4s
                  endAt: 0.95,
                  child: RichText(
                    text: const TextSpan(
                      style: TextStyle(
                        fontSize: 32,
                        fontWeight: FontWeight.w800,
                        letterSpacing: -0.5,
                        color: _ink,
                        fontFamily: 'Manrope',
                      ),
                      children: [
                        TextSpan(text: 'Smart'),
                        TextSpan(
                          text: 'Tender',
                          style: TextStyle(color: _accent),
                        ),
                      ],
                    ),
                  ),
                ),

                const SizedBox(height: 10),

                // Tagline
                _FadeUp(
                  controller: _c,
                  beginAt: 0.75,
                  endAt: 1.0,
                  child: const Text(
                    'Умный поиск закупок для бизнеса',
                    style: TextStyle(
                      fontSize: 13,
                      fontWeight: FontWeight.w500,
                      letterSpacing: 0.5,
                      color: _inkDim,
                      fontFamily: 'Manrope',
                    ),
                  ),
                ),
              ],
            ),
          ),

          // Bottom progress bar
          Positioned(
            left: 0,
            right: 0,
            bottom: 64,
            child: Center(
              child: _FadeUp(
                controller: _c,
                beginAt: 0.85,
                endAt: 1.0,
                offset: 4,
                child: const _IndeterminateBar(
                  width: 120,
                  color: _accent,
                ),
              ),
            ),
          ),
        ],
      ),
    );
  }
}

// ────────────────────────────────────────────────────────────────────────────
// Background
// ────────────────────────────────────────────────────────────────────────────

class _BackgroundGlow extends StatelessWidget {
  const _BackgroundGlow();

  @override
  Widget build(BuildContext context) {
    return Positioned.fill(
      child: DecoratedBox(
        decoration: BoxDecoration(
          gradient: RadialGradient(
            center: const Alignment(0, -0.3),
            radius: 0.9,
            colors: [
              const Color(0xFF4F7CFF).withValues(alpha: 0.14),
              const Color(0xFF1F1F1F).withValues(alpha: 0.0),
            ],
          ),
        ),
      ),
    );
  }
}

// ────────────────────────────────────────────────────────────────────────────
// Logo painter — magnifier + dots + check + shine
// ────────────────────────────────────────────────────────────────────────────

class _LogoPainter extends CustomPainter {
  _LogoPainter({
    required this.progress,
    required this.accent,
    required this.accent2,
    required this.gold,
  });

  final double progress; // 0..1 over the 2.4s timeline
  final Color accent;
  final Color accent2;
  final Color gold;

  // Sub-timeline helpers
  double _seg(double start, double end) {
    final t = ((progress - start) / (end - start)).clamp(0.0, 1.0);
    return _easeOutCubic(t);
  }

  double _easeOutCubic(double t) => 1 - math.pow(1 - t, 3).toDouble();
  double _easeOutBack(double t) {
    const c1 = 1.70158;
    const c3 = c1 + 1;
    return 1 + c3 * math.pow(t - 1, 3) + c1 * math.pow(t - 1, 2);
  }

  @override
  void paint(Canvas canvas, Size size) {
    // Coordinate system based on 200×200 viewBox, scaled to size.
    final scale = size.width / 200;
    canvas.save();
    canvas.scale(scale, scale);

    final lensCenter = const Offset(85, 85);
    const lensRadius = 55.0;

    // Outer subtle glow behind lens
    final glowAlpha = _seg(0.10, 0.50);
    if (glowAlpha > 0) {
      final glowPaint = Paint()
        ..shader = RadialGradient(
          colors: [
            accent.withValues(alpha: 0.35 * glowAlpha),
            accent.withValues(alpha: 0.0),
          ],
        ).createShader(
          Rect.fromCircle(center: lensCenter, radius: lensRadius + 30),
        )
        ..maskFilter = const MaskFilter.blur(BlurStyle.normal, 14);
      canvas.drawCircle(lensCenter, lensRadius + 14, glowPaint);
    }

    // 1. Ring (magnifier border) — drawn 0.15..1.20 of total => 0.0625..0.50 of progress
    final ringT = _seg(0.0625, 0.50);
    if (ringT > 0) {
      final ringPaint = Paint()
        ..style = PaintingStyle.stroke
        ..strokeWidth = 8
        ..strokeCap = StrokeCap.round
        ..color = accent;
      final ringPath = Path()
        ..addArc(
          Rect.fromCircle(center: lensCenter, radius: lensRadius),
          -math.pi / 2,
          2 * math.pi * ringT,
        );
      canvas.drawPath(ringPath, ringPaint);
    }

    // 2. Dots inside the lens — pop in between 0.55..1.10s => 0.229..0.458 progress
    final dotPositions = <Offset>[
      const Offset(60, 65),
      const Offset(105, 60),
      const Offset(55, 100),
      const Offset(115, 105),
      const Offset(75, 115),
    ];
    for (var i = 0; i < dotPositions.length; i++) {
      final delay = 0.229 + i * 0.04;
      final t = ((progress - delay) / 0.10).clamp(0.0, 1.0);
      if (t <= 0) continue;
      final scaleT = _easeOutBack(t);
      final paint = Paint()..color = accent2.withValues(alpha: 0.9 * t.clamp(0, 1));
      _clipLens(canvas, lensCenter, lensRadius, () {
        canvas.drawCircle(dotPositions[i], 3.0 * scaleT, paint);
      });
    }
    // Highlighted gold dot (the "best" tender)
    {
      const delay = 0.45;
      final t = ((progress - delay) / 0.12).clamp(0.0, 1.0);
      if (t > 0) {
        final scaleT = _easeOutBack(t);
        final paint = Paint()..color = gold.withValues(alpha: t);
        _clipLens(canvas, lensCenter, lensRadius, () {
          canvas.drawCircle(const Offset(95, 80), 4.0 * scaleT, paint);
        });
      }
    }

    // 3. Handle — drawn 1.00..1.45s => 0.417..0.604 progress
    final handleT = _seg(0.417, 0.604);
    if (handleT > 0) {
      final handlePaint = Paint()
        ..style = PaintingStyle.stroke
        ..strokeWidth = 14
        ..strokeCap = StrokeCap.round
        ..color = accent;
      const start = Offset(128, 128);
      const end = Offset(170, 170);
      final cur = Offset.lerp(start, end, handleT)!;
      canvas.drawLine(start, cur, handlePaint);
    }

    // 4. Check mark inside lens — drawn 1.25..1.80s => 0.521..0.75 progress
    final checkT = _seg(0.521, 0.75);
    if (checkT > 0) {
      final checkPaint = Paint()
        ..style = PaintingStyle.stroke
        ..strokeWidth = 9
        ..strokeCap = StrokeCap.round
        ..strokeJoin = StrokeJoin.round
        ..color = gold;
      // 3-point polyline: (60,90) -> (80,108) -> (115,68)
      const p1 = Offset(60, 90);
      const p2 = Offset(80, 108);
      const p3 = Offset(115, 68);
      final l1 = (p2 - p1).distance;
      final l2 = (p3 - p2).distance;
      final total = l1 + l2;
      final progressLen = total * checkT;

      final path = Path()..moveTo(p1.dx, p1.dy);
      if (progressLen <= l1) {
        final cur = Offset.lerp(p1, p2, progressLen / l1)!;
        path.lineTo(cur.dx, cur.dy);
      } else {
        path.lineTo(p2.dx, p2.dy);
        final rem = (progressLen - l1) / l2;
        final cur = Offset.lerp(p2, p3, rem)!;
        path.lineTo(cur.dx, cur.dy);
      }
      _clipLens(canvas, lensCenter, lensRadius, () {
        canvas.drawPath(path, checkPaint);
      });
    }

    // 5. Diagonal shine sweep across the lens — 1.70..2.20s => 0.708..0.917
    final shineT = ((progress - 0.708) / (0.917 - 0.708)).clamp(0.0, 1.0);
    if (shineT > 0 && shineT < 1) {
      _clipLens(canvas, lensCenter, lensRadius, () {
        canvas.save();
        canvas.translate(lensCenter.dx, lensCenter.dy);
        canvas.rotate(15 * math.pi / 180);
        final x = -60 + 120 * shineT;
        final shinePaint = Paint()
          ..shader = LinearGradient(
            colors: [
              Colors.white.withValues(alpha: 0),
              Colors.white.withValues(alpha: 0.55 * (1 - (shineT - 0.5).abs() * 2)),
              Colors.white.withValues(alpha: 0),
            ],
          ).createShader(Rect.fromLTWH(x - 20, -70, 40, 140));
        canvas.drawRect(Rect.fromLTWH(x - 20, -70, 40, 140), shinePaint);
        canvas.restore();
      });
    }

    canvas.restore();
  }

  void _clipLens(
    Canvas canvas,
    Offset center,
    double radius,
    VoidCallback draw,
  ) {
    canvas.save();
    canvas.clipPath(
      Path()..addOval(Rect.fromCircle(center: center, radius: radius)),
    );
    draw();
    canvas.restore();
  }

  @override
  bool shouldRepaint(covariant _LogoPainter old) => old.progress != progress;
}

// ────────────────────────────────────────────────────────────────────────────
// Helpers
// ────────────────────────────────────────────────────────────────────────────

class _FadeUp extends StatelessWidget {
  const _FadeUp({
    required this.controller,
    required this.beginAt,
    required this.endAt,
    required this.child,
    this.offset = 10,
  });

  final AnimationController controller;
  final double beginAt; // 0..1 of controller
  final double endAt;
  final double offset;
  final Widget child;

  @override
  Widget build(BuildContext context) {
    return AnimatedBuilder(
      animation: controller,
      builder: (_, __) {
        final raw =
            ((controller.value - beginAt) / (endAt - beginAt)).clamp(0.0, 1.0);
        final eased = Curves.easeOutCubic.transform(raw);
        return Opacity(
          opacity: eased,
          child: Transform.translate(
            offset: Offset(0, (1 - eased) * offset),
            child: child,
          ),
        );
      },
    );
  }
}

class _IndeterminateBar extends StatefulWidget {
  const _IndeterminateBar({required this.width, required this.color});

  final double width;
  final Color color;

  @override
  State<_IndeterminateBar> createState() => _IndeterminateBarState();
}

class _IndeterminateBarState extends State<_IndeterminateBar>
    with SingleTickerProviderStateMixin {
  late final AnimationController _c = AnimationController(
    vsync: this,
    duration: const Duration(milliseconds: 1400),
  )..repeat();

  @override
  void dispose() {
    _c.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    return SizedBox(
      width: widget.width,
      height: 3,
      child: ClipRRect(
        borderRadius: BorderRadius.circular(2),
        child: Stack(
          children: [
            Container(color: Colors.white.withValues(alpha: 0.08)),
            AnimatedBuilder(
              animation: _c,
              builder: (_, __) {
                final t = _c.value;
                final segWidth = widget.width * 0.4;
                final x = -segWidth + (widget.width + segWidth) * t;
                return Positioned(
                  left: x,
                  top: 0,
                  bottom: 0,
                  width: segWidth,
                  child: DecoratedBox(
                    decoration: BoxDecoration(
                      gradient: LinearGradient(
                        colors: [
                          widget.color.withValues(alpha: 0),
                          widget.color,
                          widget.color.withValues(alpha: 0),
                        ],
                      ),
                    ),
                  ),
                );
              },
            ),
          ],
        ),
      ),
    );
  }
}