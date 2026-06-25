import 'dart:async';
import 'dart:math' as math;
import 'dart:ui' as ui;

import 'package:firebase_core/firebase_core.dart';
import 'package:firebase_messaging/firebase_messaging.dart';
import 'package:flutter/material.dart';
import 'package:flutter/rendering.dart';
import 'package:go_router/go_router.dart';
import 'package:google_fonts/google_fonts.dart';
import 'package:tender_ai/core/models/personal_score.dart';
import 'package:tender_ai/core/theme/app_palette.dart';
import 'package:tender_ai/features/splash/splash_screen.dart';
import 'package:tender_ai/features/auth/login_screen.dart';
import 'package:tender_ai/features/auth/register_screen.dart';
import 'package:tender_ai/features/home/home_screen.dart';
import 'package:tender_ai/core/storage/token_storage.dart';

final router = GoRouter(
  navigatorKey: navigatorKey,
  routes: [
    GoRoute(path: '/', builder: (context, state) => const SplashScreen()),
    GoRoute(path: '/login', builder: (context, state) => const LoginScreen()),
    GoRoute(
      path: '/register',
      builder: (context, state) => const RegisterScreen(),
    ),
    GoRoute(path: '/home', builder: (context, state) => const HomeScreen()),
  ],
);
final ValueNotifier<ThemeMode> themeNotifier = ValueNotifier(ThemeMode.light);
final ValueNotifier<int> tabIndexNotifier = ValueNotifier(0);
final ValueNotifier<String?> selectedProfileIdNotifier = ValueNotifier(null);
final GlobalKey<NavigatorState> navigatorKey = GlobalKey<NavigatorState>();
final GlobalKey<ScaffoldMessengerState> scaffoldMessengerKey =
    GlobalKey<ScaffoldMessengerState>();
final ValueNotifier<int> feedReloadNotifier = ValueNotifier(0);
final ValueNotifier<Map<String, PersonalScore>> personalScoresNotifier =
    ValueNotifier({});
final ValueNotifier<ProfileFiltersUpdate?> profileFiltersNotifier =
    ValueNotifier(null);

class ProfileFiltersUpdate {
  const ProfileFiltersUpdate({
    required this.profileId,
    required this.parsedParams,
  });

  final String profileId;
  final String parsedParams;
}

// ─────────────────────────────────────────────────────────────────────────────
// Premium animated theme switch
// ─────────────────────────────────────────────────────────────────────────────
//
// Идея:
//  1. Перед сменой темы делаем снимок (RepaintBoundary → ui.Image) текущего
//     UI — пиксель в пиксель то, что юзер видит.
//  2. Показываем снимок поверх всего приложения.
//  3. На следующем кадре свапаем themeNotifier — три тяжёлые вкладки в
//     IndexedStack пересобираются ПОД снимком, прыжок не виден.
//  4. Анимированно «стираем» снимок круговым раскрытием из точки тапа
//     (Android 12 style) с лёгким fade. Под ним проступает новая тема.
//  5. По окончании анимации диспоузим ui.Image.
//
// Защита от частых тапов через _themeSwitchSeq: новый запрос инвалидирует
// предыдущий — старый снимок диспоузится, анимация прерывается.

final GlobalKey _appBoundaryKey = GlobalKey();

class _ThemeTransition {
  _ThemeTransition({
    required this.image,
    required this.origin,
    required this.seq,
  });
  final ui.Image image;
  final Offset origin;
  final int seq;
}

final ValueNotifier<_ThemeTransition?> _themeTransitionNotifier = ValueNotifier(
  null,
);
int _themeSwitchSeq = 0;

Future<void> setAppTheme(ThemeMode mode, {Offset? origin}) async {
  if (themeNotifier.value == mode) return;
  final seq = ++_themeSwitchSeq;

  // 1) Снимаем кадр текущего UI.
  final boundary =
      _appBoundaryKey.currentContext?.findRenderObject()
          as RenderRepaintBoundary?;
  final ctx = navigatorKey.currentContext;
  if (boundary == null || ctx == null) {
    themeNotifier.value = mode;
    return;
  }
  final media = MediaQuery.of(ctx);
  final ratio = media.devicePixelRatio;
  final size = media.size;

  ui.Image snapshot;
  try {
    snapshot = await boundary.toImage(pixelRatio: ratio);
  } catch (_) {
    themeNotifier.value = mode;
    return;
  }
  if (seq != _themeSwitchSeq) {
    snapshot.dispose();
    return;
  }

  // 2) Подкладываем снимок поверх UI.
  final tap = origin ?? Offset(size.width / 2, size.height * 0.95);
  _themeTransitionNotifier.value = _ThemeTransition(
    image: snapshot,
    origin: tap,
    seq: seq,
  );

  // 3) Ждём один кадр — снимок успевает попасть на экран.
  await _nextFrame();
  if (seq != _themeSwitchSeq) return; // диспоуз сделает overlay-layer

  // 4) Свапаем тему. IndexedStack пересобирается под снимком.
  themeNotifier.value = mode;
  // 5) Reveal-анимацию запускает _CircularReveal в своём initState; по её
  //    окончании он диспоузит ui.Image и сбрасывает notifier.
}

Future<void> _nextFrame() {
  final c = Completer<void>();
  WidgetsBinding.instance.addPostFrameCallback((_) => c.complete());
  return c.future;
}

@pragma('vm:entry-point')
Future<void> firebaseMessagingBackgroundHandler(RemoteMessage message) async {
  // Android сам показывает notification-пуши в фоне. Handler нужен, чтобы
  // Firebase Messaging корректно поднял background isolate.
  await Firebase.initializeApp();

  // Single-session force-logout. Само приложение может быть в background или
  // killed — чистим storage прямо здесь, и при следующем открытии пользователь
  // окажется на /login. Если push не дойдёт по любой причине, страховка —
  // TokenVersion check на бэке вернёт 401 на первом же запросе.
  if (message.data['type'] == 'force_logout') {
    await TokenStorage().clearSession();
  }
}

void main() async {
  WidgetsFlutterBinding.ensureInitialized();
  await Firebase.initializeApp();
  FirebaseMessaging.onBackgroundMessage(firebaseMessagingBackgroundHandler);
  final savedTheme = await TokenStorage().getTheme();
  themeNotifier.value = switch (savedTheme) {
    'dark' => ThemeMode.dark,
    'system' => ThemeMode.system,
    _ => ThemeMode.light,
  };

  runApp(const MyApp());
}

class MyApp extends StatelessWidget {
  const MyApp({super.key});

  static final ThemeData _lightTheme = ThemeData(
    brightness: Brightness.light,
    colorScheme: ColorScheme.fromSeed(seedColor: Colors.deepPurple),
    scaffoldBackgroundColor: AppPalette.light.bg,
    textTheme: GoogleFonts.manropeTextTheme(),
    extensions: const [AppPalette.light],
  );

  static final ThemeData _darkTheme = ThemeData.dark().copyWith(
    scaffoldBackgroundColor: AppPalette.dark.bg,
    textTheme: GoogleFonts.manropeTextTheme(ThemeData.dark().textTheme),
    extensions: const [AppPalette.dark],
  );

  @override
  Widget build(BuildContext context) {
    return ValueListenableBuilder<ThemeMode>(
      valueListenable: themeNotifier,
      builder: (context, themeMode, child) {
        return MaterialApp.router(
          debugShowCheckedModeBanner: false,
          routerConfig: router,
          scaffoldMessengerKey: scaffoldMessengerKey,
          title: 'TenderScope',
          theme: _lightTheme,
          darkTheme: _darkTheme,
          themeMode: themeMode,
          themeAnimationDuration: Duration.zero,
          builder: (context, child) {
            return _ThemeTransitionLayer(
              child: child ?? const SizedBox.shrink(),
            );
          },
        );
      },
    );
  }
}

/// Накладывает поверх `child` оверлей со снимком предыдущей темы и плавно
/// «срезает» его круговым клипом из точки тапа.
class _ThemeTransitionLayer extends StatelessWidget {
  const _ThemeTransitionLayer({required this.child});
  final Widget child;

  @override
  Widget build(BuildContext context) {
    return Stack(
      children: [
        // Здесь живёт реальный UI — RepaintBoundary позволяет снимать его
        // целиком в один ui.Image.
        RepaintBoundary(key: _appBoundaryKey, child: child),
        ValueListenableBuilder<_ThemeTransition?>(
          valueListenable: _themeTransitionNotifier,
          builder: (context, transition, _) {
            if (transition == null) return const SizedBox.shrink();
            return Positioned.fill(
              child: IgnorePointer(
                child: _CircularReveal(
                  // key важен: при быстрых повторных тапах создаётся новый
                  // _CircularReveal с новой анимацией с нуля
                  key: ValueKey(transition.seq),
                  image: transition.image,
                  origin: transition.origin,
                  onComplete: () {
                    // Диспоузим только если этот transition всё ещё актуален
                    // (новый тап мог запустить новый, тогда он сам почистит).
                    if (_themeTransitionNotifier.value == transition) {
                      transition.image.dispose();
                      _themeTransitionNotifier.value = null;
                    }
                  },
                ),
              ),
            );
          },
        ),
      ],
    );
  }
}

class _CircularReveal extends StatefulWidget {
  const _CircularReveal({
    super.key,
    required this.image,
    required this.origin,
    required this.onComplete,
  });
  final ui.Image image;
  final Offset origin;
  final VoidCallback onComplete;

  @override
  State<_CircularReveal> createState() => _CircularRevealState();
}

class _CircularRevealState extends State<_CircularReveal>
    with SingleTickerProviderStateMixin {
  late final AnimationController _controller;
  late final Animation<double> _t;

  @override
  void initState() {
    super.initState();
    _controller = AnimationController(
      vsync: this,
      duration: const Duration(milliseconds: 620),
    );
    // Кривая Apple-style: быстро стартует, плавно тормозит на краю.
    _t = CurvedAnimation(parent: _controller, curve: Curves.easeInOutCubic);
    _controller.forward().whenComplete(widget.onComplete);
  }

  @override
  void dispose() {
    _controller.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    return LayoutBuilder(
      builder: (context, c) {
        final size = c.biggest;
        final maxR = _maxRadiusFrom(widget.origin, size);
        return AnimatedBuilder(
          animation: _t,
          builder: (context, _) {
            // Радиус "дыры" в снимке растёт, поглощая весь экран.
            final holeR = _t.value * maxR;
            // Лёгкий fade к концу, чтобы переход не выглядел как
            // механическое срезание.
            final opacity = (1 - math.pow(_t.value, 3).toDouble()).clamp(
              0.0,
              1.0,
            );
            return CustomPaint(
              size: size,
              painter: _SnapshotHolePainter(
                image: widget.image,
                origin: widget.origin,
                holeRadius: holeR,
                opacity: opacity,
              ),
            );
          },
        );
      },
    );
  }

  double _maxRadiusFrom(Offset o, Size s) {
    final dx = math.max(o.dx, s.width - o.dx);
    final dy = math.max(o.dy, s.height - o.dy);
    return math.sqrt(dx * dx + dy * dy);
  }
}

/// Рисует снимок старой темы, выкусывая из него круг с центром в `origin`.
/// По мере роста `holeRadius` снимок «улетучивается», обнажая новую тему.
class _SnapshotHolePainter extends CustomPainter {
  _SnapshotHolePainter({
    required this.image,
    required this.origin,
    required this.holeRadius,
    required this.opacity,
  });
  final ui.Image image;
  final Offset origin;
  final double holeRadius;
  final double opacity;

  @override
  void paint(Canvas canvas, Size size) {
    final outer = Path()..addRect(Offset.zero & size);
    final hole = Path()
      ..addOval(Rect.fromCircle(center: origin, radius: holeRadius));
    final clip = Path.combine(PathOperation.difference, outer, hole);

    canvas.save();
    canvas.clipPath(clip);

    final dst = Offset.zero & size;
    final src = Rect.fromLTWH(
      0,
      0,
      image.width.toDouble(),
      image.height.toDouble(),
    );
    // saveLayer + полупрозрачная заливка даёт корректный fade всего снимка.
    canvas.saveLayer(
      dst,
      Paint()..color = Colors.white.withValues(alpha: opacity),
    );
    canvas.drawImageRect(
      image,
      src,
      dst,
      Paint()..filterQuality = FilterQuality.medium,
    );
    canvas.restore();

    // Тонкое индиго-кольцо на кромке круга — премиум-акцент.
    final ring = Paint()
      ..style = PaintingStyle.stroke
      ..strokeWidth = 2
      ..color = const Color(0xFF4F7CFF).withValues(alpha: 0.18 * opacity);
    canvas.drawCircle(origin, holeRadius, ring);

    canvas.restore();
  }

  @override
  bool shouldRepaint(_SnapshotHolePainter old) =>
      old.holeRadius != holeRadius ||
      old.opacity != opacity ||
      old.image != image;
}
