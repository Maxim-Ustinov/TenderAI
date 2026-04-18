import 'package:flutter/material.dart';
import 'package:tender_ai/core/services/auth_service.dart';
import 'package:tender_ai/core/storage/token_storage.dart';
import 'package:go_router/go_router.dart';

class LoginScreen extends StatefulWidget 
{
  const LoginScreen({super.key});

  @override 
  State<LoginScreen> createState() =>

  _LoginScreenState();
}
  class _LoginScreenState extends State<LoginScreen>
  {
     final AuthService authService = AuthService();
     final TokenStorage tokenStorage = TokenStorage();
     final emailController = TextEditingController();
     final passwordController = TextEditingController();
  @override
  Widget build(BuildContext context) 
  {
    return Scaffold(
      body: Center(child: Column(mainAxisAlignment: MainAxisAlignment.center,
      children: [
      TextField(controller: emailController,
      decoration: InputDecoration(
        labelText: 'Email',
        border: OutlineInputBorder(),
      ),), 
      SizedBox(height: 16),
      TextField(controller: passwordController,
      decoration: InputDecoration(
        labelText: 'Пароль',
        border: OutlineInputBorder(),
      ),),
      ElevatedButton(onPressed:() async {
        final token = await authService.login(emailController.text, passwordController.text);
        print('token: $token');
        if(token == null)
        {
          ScaffoldMessenger.of(context).showSnackBar(
            SnackBar(content: Text('Неверный email или пароль.')),
          );
          return;
        }
        await tokenStorage.saveToken(token);
        print('token saved');
        if (!mounted) return;
        context.go('/home');
      },
      child: Text('Войти'),
      ),
      SizedBox(height: 10),
      TextButton(
        onPressed: () {
          context.go('/register');
        },
        child: Text('Нет аккаунта? Зарегистрироваться'),
      ),
      ],
      ),
      )
      ,);
  }
}
