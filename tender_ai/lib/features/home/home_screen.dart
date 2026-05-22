import 'package:flutter/material.dart';
import 'package:tender_ai/core/services/push_service.dart';
import 'package:tender_ai/core/theme/app_palette.dart';
import 'package:tender_ai/features/account/account_screen.dart';
import 'package:tender_ai/features/tenders/tenders_screen.dart';
import 'package:tender_ai/features/profile/profile_screen.dart';
import 'package:tender_ai/main.dart';

class HomeScreen extends StatefulWidget {
  const HomeScreen({super.key});

  @override
  State<HomeScreen> createState() => _HomeScreenState();
}

class _HomeScreenState extends State<HomeScreen> {
  static const _items = [
    (icon: Icons.format_list_bulleted_rounded, label: 'Тендеры'),
    (icon: Icons.search_rounded, label: 'Профили'),
    (icon: Icons.person_outline_rounded, label: 'Аккаунт'),
  ];

  @override
  void initState() {
    super.initState();
    // HomeScreen — пост-авторизационный экран: юзер залогинен.
    // Регистрируем устройство в FCM. fire-and-forget — push не критичен.
    PushService().init();
  }

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    return ValueListenableBuilder<int>(
      valueListenable: tabIndexNotifier,
      builder: (context, currentIndex, child) {
        return Scaffold(
          backgroundColor: p.bg,
          // Вкладки держим в IndexedStack — состояние каждой сохраняется.
          // Тему берут обычным путём от MaterialApp; смена темы пересобирает
          // все три, но это скрыто оверлеем _ThemeSwitchCover (см. main.dart).
          body: IndexedStack(
            index: currentIndex,
            children: const [
              TendersScreen(),
              ProfileScreen(),
              AccountScreen(),
            ],
          ),
          bottomNavigationBar: Container(
            decoration: BoxDecoration(
              color: p.bg,
              border: Border(top: BorderSide(color: p.borderSoft)),
            ),
            child: SafeArea(
              top: false,
              child: SizedBox(
                height: 64,
                child: Row(
                  children: List.generate(_items.length, (i) {
                    final active = i == currentIndex;
                    return Expanded(
                      child: InkWell(
                        onTap: () => tabIndexNotifier.value = i,
                        child: Stack(
                          alignment: Alignment.topCenter,
                          children: [
                            if (active)
                              Container(
                                width: 24,
                                height: 3,
                                decoration: BoxDecoration(
                                  color: p.accent,
                                  borderRadius: const BorderRadius.vertical(
                                    bottom: Radius.circular(3),
                                  ),
                                ),
                              ),
                            Padding(
                              padding: const EdgeInsets.only(top: 10),
                              child: Column(
                                mainAxisSize: MainAxisSize.min,
                                children: [
                                  Icon(
                                    _items[i].icon,
                                    size: 24,
                                    color: active ? p.accent : p.inkMute,
                                  ),
                                  const SizedBox(height: 4),
                                  Text(
                                    _items[i].label,
                                    style: TextStyle(
                                      fontFamily: 'Manrope',
                                      fontSize: 11,
                                      fontWeight: FontWeight.w600,
                                      color: active ? p.accent : p.inkMute,
                                    ),
                                  ),
                                ],
                              ),
                            ),
                          ],
                        ),
                      ),
                    );
                  }),
                ),
              ),
            ),
          ),
        );
      },
    );
  }
}
