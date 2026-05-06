import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';
import 'package:tender_ai/features/splash/splash_screen.dart';
import 'package:tender_ai/features/auth/login_screen.dart';
import 'package:tender_ai/features/auth/register_screen.dart';
import 'package:tender_ai/features/home/home_screen.dart';
import 'package:tender_ai/core/storage/token_storage.dart';

final router = GoRouter(
  navigatorKey: navigatorKey,
  routes: [
    GoRoute(
      path: '/',
      builder: (context, state) => const SplashScreen(),
    ),
    GoRoute(
      path: '/login',
      builder:(context, state) =>  const LoginScreen(),
    ),
    GoRoute(
      path: '/register',
      builder:(context, state) => const RegisterScreen(),
    ),
    GoRoute(
      path: '/home',
      builder:(context, state) => const HomeScreen(),
    ),
  ],
);
final ValueNotifier<ThemeMode> themeNotifier = ValueNotifier(ThemeMode.light);
final ValueNotifier<int> tabIndexNotifier = ValueNotifier(0);
final ValueNotifier<String?> selectedProfileIdNotifier = ValueNotifier(null);
final GlobalKey<NavigatorState> navigatorKey = GlobalKey<NavigatorState>();
final ValueNotifier<int> feedReloadNotifier = ValueNotifier(0);

void main() async
 {
  WidgetsFlutterBinding.ensureInitialized();
  final savedTheme = await TokenStorage().getTheme();
  if (savedTheme == 'dark')
  {
    themeNotifier.value = ThemeMode.dark;
  }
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
        colorScheme: ColorScheme.fromSeed(seedColor: Colors.deepPurple),
      ),
        darkTheme: ThemeData.dark(),
        themeMode: themeMode,
    );
      },
    );
  }
}
