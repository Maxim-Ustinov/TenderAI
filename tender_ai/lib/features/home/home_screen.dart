import 'package:flutter/material.dart';
import 'package:tender_ai/features/account/account_screen.dart';
import 'package:tender_ai/features/tenders/tenders_screen.dart';
import 'package:tender_ai/features/profile/profile_screen.dart';

class HomeScreen extends StatefulWidget
{
  const HomeScreen ({super.key});

  @override

  State<HomeScreen> createState() =>

  _HomeScreenState();
}

class _HomeScreenState extends State<HomeScreen>
{
  int _currentIndex = 0;
  @override
  Widget build(BuildContext context)
  {
    return Scaffold
    (
      body:[
        TendersScreen(),
        SearchScreen(),
        AccountScreen(),
      ][_currentIndex],
      bottomNavigationBar: BottomNavigationBar(
      currentIndex: _currentIndex,
      onTap: (index) 
      {
        setState(()
        {
          _currentIndex = index;
        });
      },
      items: [
    BottomNavigationBarItem(icon: Icon(Icons.list), label: 'Тендеры'),
    BottomNavigationBarItem(icon: Icon(Icons.manage_search), label: 'Профили'),
    BottomNavigationBarItem(icon: Icon(Icons.person), label: 'Аккаунт'),      
    ],
    ));
  }
}