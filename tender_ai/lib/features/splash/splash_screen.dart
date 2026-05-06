import 'package:flutter/material.dart';
import 'package:tender_ai/core/storage/token_storage.dart';
import 'package:go_router/go_router.dart';
import 'package:tender_ai/core/api/api_client.dart';

class SplashScreen extends StatefulWidget 
{
  const SplashScreen({super.key});
  
  @override
  State<SplashScreen> createState() =>
  
  _SplashScreenState();
}

class _SplashScreenState extends State<SplashScreen>
{
    @override
  void initState() {
    super.initState();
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

  // Проверяем валидность токена реальным запросом
  try {
    await ApiClient().get('/api/search/GetProfiles');
    if (!mounted) return;
    context.go('/home');
  } catch (_) {
    // 401 / любая ошибка — токен невалиден, чистим и на логин
    await tokenStorage.deleteToken();
    if (!mounted) return;
    context.go('/login');
  }
}

  
  @override 
  Widget build(BuildContext context) {
    return Scaffold(
        backgroundColor: const Color.fromARGB(255, 31, 31, 31),
        body: Center(
          child: Image.asset('assets/images/logo.png',
          width: 500.0,
          height: 700.0,
          fit: BoxFit.contain)
        ),
    );
  }
}