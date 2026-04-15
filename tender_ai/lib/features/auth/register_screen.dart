import 'package:flutter/material.dart';
import 'package:tender_ai/core/services/auth_service.dart';
import 'package:tender_ai/core/storage/token_storage.dart';
import 'package:go_router/go_router.dart';

class RegisterScreen extends StatefulWidget
{
  const RegisterScreen({super.key});

  @override 
  State<RegisterScreen> createState() => 

  _RegisterScreenState();
}

class _RegisterScreenState extends State<RegisterScreen>
{
  final AuthService authService = AuthService();
  final TokenStorage tokenStorage = TokenStorage();
  final nameController = TextEditingController();
  final emailController = TextEditingController();
  final passwordController = TextEditingController(); 
  @override
  Widget build(BuildContext context)
  {
    return Scaffold(
      appBar: AppBar(title: Text('Регистрация')),
      body: Column(mainAxisAlignment: MainAxisAlignment.center,
      children:[
      TextField(controller: nameController),
      TextField(controller: emailController),
      TextField(controller: passwordController),
      ElevatedButton(onPressed: () async
{
  final registration = await authService.register(
    nameController.text, 
    emailController.text, 
    passwordController.text
  );
  print('registration: $registration');
  
  if (registration == true) { 
    print('calling login...');
    final loginService = AuthService();
    final token = await loginService.login(emailController.text, passwordController.text);
    print('token received: $token');
    if (token == null) {
      print('ERROR: token is null after successful registration!');
      if (!mounted) return;
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(content: Text('Ошибка входа после регистрации')),
      );
      return;
    }
    
    await tokenStorage.saveToken(token);
    if (!mounted) return;
    context.go('/home');
  } else {
    ScaffoldMessenger.of(context).showSnackBar(
      SnackBar(content: Text('Пользователь с таким Email уже зарегистрирован.')),
    );
  }
},
child: Text('Зарегистрироваться'),)
      ],
      ),
    );
  }
}