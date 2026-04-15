import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';
import 'package:tender_ai/features/splash/splash_screen.dart';
import 'package:tender_ai/features/auth/login_screen.dart';
import 'package:tender_ai/features/auth/register_screen.dart';
import 'package:tender_ai/features/home/home_screen.dart';

final router = GoRouter(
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

void main() {
  runApp(const MyApp());
}

class MyApp extends StatelessWidget {
  const MyApp({super.key});

  @override
  Widget build(BuildContext context) {
    return MaterialApp.router(
      routerConfig: router,
      title: 'TenderAI',
      theme: ThemeData(
        colorScheme: ColorScheme.fromSeed(seedColor: Colors.deepPurple),
      ),
    );
  }
}
