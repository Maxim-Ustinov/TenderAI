import 'package:flutter/material.dart';
import 'package:tender_ai/features/account/account_screen.dart';
import 'package:tender_ai/features/tenders/tenders_screen.dart';
import 'package:tender_ai/features/profile/profile_screen.dart';
import 'package:tender_ai/features/chat/chat_screen.dart';
import 'package:tender_ai/main.dart';

class HomeScreen extends StatefulWidget {
  const HomeScreen({super.key});
  @override
  State<HomeScreen> createState() => _HomeScreenState();
}

class _HomeScreenState extends State<HomeScreen> {
  @override
  Widget build(BuildContext context) {
    return ValueListenableBuilder<int>(
      valueListenable: tabIndexNotifier,
      builder: (context, currentIndex, child) {
        return Scaffold(
          body: [
            const TendersScreen(),
            const ChatScreen(),
            const ProfileScreen(),
            const AccountScreen(),
          ][currentIndex],
          bottomNavigationBar: BottomNavigationBar(
            type: BottomNavigationBarType.fixed,
            currentIndex: currentIndex,
            onTap: (index) => tabIndexNotifier.value = index,
            items: const [
              BottomNavigationBarItem(icon: Icon(Icons.list), label: 'Тендеры'),
              BottomNavigationBarItem(icon: Icon(Icons.chat_bubble_outline), label: 'Чат'),
              BottomNavigationBarItem(icon: Icon(Icons.manage_search), label: 'Профили'),
              BottomNavigationBarItem(icon: Icon(Icons.person), label: 'Аккаунт'),
            ],
          ),
        );
      },
    );
  }
}
