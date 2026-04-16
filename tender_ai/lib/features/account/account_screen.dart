import 'package:flutter/material.dart';
import 'package:tender_ai/core/storage/token_storage.dart';
import 'package:go_router/go_router.dart';
import 'package:tender_ai/main.dart';

class AccountScreen extends StatefulWidget
{
  const AccountScreen({super.key});

  @override
  State<AccountScreen> createState()=>
  _AccountScreenState();
}

  class _AccountScreenState extends State<AccountScreen>
{
  String? userName;
  String? userEmail;
  final TokenStorage tokenStorage = TokenStorage();
  @override
  void initState()
  {
    super.initState();
    _loadUserData();
  }

  Future<void> _loadUserData() async
  {
    final name = await tokenStorage.getName();
    final email = await tokenStorage.getEmail();
    setState((){
      userName = name;
      userEmail = email;
    });
  }

  @override
  Widget build(BuildContext context)
  {
    return Scaffold(
      body:Column(
        children: [
          SizedBox(height: 60),
            Column(
              mainAxisAlignment: MainAxisAlignment.center,
              children: [
                CircleAvatar(
                  radius: 40,
                  child: Text(
                    (userName != null && userName!.isNotEmpty) ? userName![0].toUpperCase() : '?',
                    style: TextStyle(fontSize: 32)),
                ),
                SizedBox(height: 16),
                Text(userName ?? ''),
                Text(userEmail ?? ''),
              ],
            ),
          Divider(),
          ListTile(title: Text('Pro подписка'), trailing: Icon(Icons.arrow_forward_ios)),
          ListTile(title: Text('Сохранённые тендеры'),trailing: Icon(Icons.arrow_forward_ios)),
          ValueListenableBuilder<ThemeMode>(
            valueListenable: themeNotifier,
            builder: (context, themeMode, child) {
              return ListTile(
                title: Text(themeMode == ThemeMode.dark ? 'Светлая тема' : 'Тёмная тема'),
                trailing: Switch(
                  value: themeNotifier.value == ThemeMode.dark,
            onChanged: (v) 
            {
              themeNotifier.value = v? ThemeMode.dark : ThemeMode.light;
              TokenStorage().saveTheme(v ? 'dark' : 'light');
            },
                ),
              );
            }
          ),
          ListTile(title: Text('Выйти'), textColor: Colors.red,
          onTap: ()
          {
            showDialog(
            context: context,
            builder: (context) => AlertDialog(
              title: Text('Выход из аккаунта'),
              content: Text('Вы уверены, что хотите выйти из аккаунта?'),
              actions: [
                TextButton(onPressed: () => Navigator.pop(context), child: Text('Отмена')),
                TextButton(onPressed: () async 
                {
                  await tokenStorage.deleteToken();
                  if (!mounted) return;
                  context.go('/login');
                }, 
                  child: Text('Выйти'),),
              ],
            ),
            );
          }
          ),
          ],
      ),
      );
  }
}