import 'package:flutter/material.dart';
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
final ValueNotifier<int> feedReloadNotifier = ValueNotifier(0);
final ValueNotifier<Map<String, PersonalScore>> personalScoresNotifier =
    ValueNotifier({});

void main() async {
  WidgetsFlutterBinding.ensureInitialized();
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

  @override
  Widget build(BuildContext context) {
    return ValueListenableBuilder<ThemeMode>(
      valueListenable: themeNotifier,
      builder: (context, themeMode, child) {
        return MaterialApp.router(
          routerConfig: router,
          title: 'TenderAI',
          theme: ThemeData(
            brightness: Brightness.light,
            colorScheme: ColorScheme.fromSeed(seedColor: Colors.deepPurple),
            scaffoldBackgroundColor: AppPalette.light.bg,
            textTheme: GoogleFonts.manropeTextTheme(),
            extensions: const [AppPalette.light],
          ),
          darkTheme: ThemeData.dark().copyWith(
            scaffoldBackgroundColor: AppPalette.dark.bg,
            textTheme: GoogleFonts.manropeTextTheme(ThemeData.dark().textTheme),
            extensions: const [AppPalette.dark],
          ),
          themeMode: themeMode,
        );
      },
    );
  }
}
