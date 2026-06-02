import 'package:flutter/material.dart';
import 'package:tender_ai/core/services/profile_service.dart';
import 'package:tender_ai/core/models/search_profile.dart';
import 'package:tender_ai/core/storage/token_storage.dart';
import 'package:tender_ai/core/theme/app_palette.dart';
import 'package:tender_ai/core/widgets/app_snack_bar.dart';
import 'package:tender_ai/features/profile/profile_card.dart';
import 'package:tender_ai/main.dart';

class ProfileScreen extends StatefulWidget {
  const ProfileScreen({super.key});

  @override
  State<ProfileScreen> createState() => _ProfileScreenState();
}

class _ProfileScreenState extends State<ProfileScreen> {
  final nameController = TextEditingController();
  final SearchService searchService = SearchService();
  final TokenStorage tokenStorage = TokenStorage();
  List<SearchProfile> profiles = [];
  bool isLoading = true;
  bool _hasActivePro = false;

  @override
  void initState() {
    super.initState();
    _loadProfiles();
  }

  @override
  void dispose() {
    nameController.dispose();
    super.dispose();
  }

  Future<void> _loadProfiles() async {
    final result = await searchService.getProfiles();
    final hasActivePro = await tokenStorage.getHasActivePro();
    if (!mounted) return;
    setState(() {
      profiles = result;
      _hasActivePro = hasActivePro;
      isLoading = false;
    });
  }

  int get _profileLimit => _hasActivePro ? 10 : 1;
  bool get _canCreateProfile => profiles.length < _profileLimit;

  void _showProfileLimitSnack() {
    final message = _hasActivePro
        ? 'Достигнут лимит: 10 профилей поиска.'
        : 'Создание более одного профиля поиска доступно только для PRO-статуса.';
    ScaffoldMessenger.of(context).showAppSnackBar(
      SnackBar(content: Text(message), duration: const Duration(seconds: 2)),
    );
  }

  void _openCreateSheet() {
    if (!_canCreateProfile) {
      _showProfileLimitSnack();
      return;
    }

    final p = context.pal;
    nameController.clear();
    showModalBottomSheet(
      context: context,
      backgroundColor: p.surface,
      isScrollControlled: true,
      shape: const RoundedRectangleBorder(
        borderRadius: BorderRadius.vertical(top: Radius.circular(22)),
      ),
      builder: (sheetCtx) => Padding(
        padding: EdgeInsets.fromLTRB(
          18,
          18,
          18,
          MediaQuery.of(sheetCtx).viewInsets.bottom + 18,
        ),
        child: Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Center(
              child: Container(
                width: 36,
                height: 4,
                decoration: BoxDecoration(
                  color: p.border,
                  borderRadius: BorderRadius.circular(2),
                ),
              ),
            ),
            const SizedBox(height: 18),
            Text(
              'Новый профиль',
              style: TextStyle(
                fontFamily: 'Manrope',
                fontSize: 18,
                fontWeight: FontWeight.w800,
                letterSpacing: -0.3,
                color: p.ink,
              ),
            ),
            const SizedBox(height: 6),
            Text(
              'Опиши, что ищешь — фильтры настроишь через чат',
              style: TextStyle(
                fontFamily: 'Manrope',
                fontSize: 12,
                fontWeight: FontWeight.w500,
                color: p.inkDim,
              ),
            ),
            const SizedBox(height: 18),
            TextField(
              controller: nameController,
              autofocus: true,
              style: TextStyle(
                fontFamily: 'Manrope',
                color: p.ink,
                fontSize: 14,
                fontWeight: FontWeight.w600,
              ),
              cursorColor: p.accent,
              decoration: InputDecoration(
                hintText: 'Например: Ремонт зданий в Москве',
                hintStyle: TextStyle(
                  fontFamily: 'Manrope',
                  color: p.inkMute,
                  fontWeight: FontWeight.w500,
                ),
                filled: true,
                fillColor: p.surface2,
                contentPadding: const EdgeInsets.symmetric(
                  horizontal: 14,
                  vertical: 14,
                ),
                border: OutlineInputBorder(
                  borderRadius: BorderRadius.circular(12),
                  borderSide: BorderSide(color: p.border),
                ),
                enabledBorder: OutlineInputBorder(
                  borderRadius: BorderRadius.circular(12),
                  borderSide: BorderSide(color: p.border),
                ),
                focusedBorder: OutlineInputBorder(
                  borderRadius: BorderRadius.circular(12),
                  borderSide: BorderSide(color: p.accent, width: 1.5),
                ),
              ),
            ),
            const SizedBox(height: 14),
            SizedBox(
              width: double.infinity,
              child: ElevatedButton(
                onPressed: () async {
                  final created = await searchService.createProfile(
                    nameController.text,
                  );
                  if (!sheetCtx.mounted) return;
                  if (created != null) {
                    Navigator.pop(sheetCtx);
                    _loadProfiles();
                    // авто-выбор новый профиль + переход на ленту
                    selectedProfileIdNotifier.value = created.id;
                    tabIndexNotifier.value = 0;
                  } else {
                    ScaffoldMessenger.of(sheetCtx).showAppSnackBar(
                      const SnackBar(
                        content: Text('Не удалось создать профиль'),
                        duration: Duration(seconds: 2),
                      ),
                    );
                  }
                },
                style: ElevatedButton.styleFrom(
                  backgroundColor: p.accent,
                  foregroundColor: Colors.white,
                  elevation: 0,
                  padding: const EdgeInsets.symmetric(vertical: 14),
                  shape: RoundedRectangleBorder(
                    borderRadius: BorderRadius.circular(12),
                  ),
                  textStyle: const TextStyle(
                    fontFamily: 'Manrope',
                    fontSize: 14,
                    fontWeight: FontWeight.w800,
                  ),
                ),
                child: const Text('Создать'),
              ),
            ),
          ],
        ),
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    final canCreateProfile = _canCreateProfile;
    return Scaffold(
      backgroundColor: p.bg,
      body: SafeArea(
        child: Column(
          children: [
            Padding(
              padding: const EdgeInsets.fromLTRB(18, 8, 12, 14),
              child: Row(
                children: [
                  Expanded(
                    child: Text(
                      'Профили',
                      style: TextStyle(
                        fontFamily: 'Manrope',
                        fontSize: 24,
                        fontWeight: FontWeight.w800,
                        letterSpacing: -0.4,
                        color: p.ink,
                      ),
                    ),
                  ),
                  Material(
                    color: p.surface,
                    shape: RoundedRectangleBorder(
                      borderRadius: BorderRadius.circular(12),
                      side: BorderSide(color: p.border),
                    ),
                    child: InkWell(
                      borderRadius: BorderRadius.circular(12),
                      onTap: canCreateProfile
                          ? _openCreateSheet
                          : _showProfileLimitSnack,
                      child: SizedBox(
                        width: 40,
                        height: 40,
                        child: Icon(
                          canCreateProfile
                              ? Icons.add_rounded
                              : Icons.lock_rounded,
                          color: canCreateProfile ? p.ink : p.gold,
                          size: 20,
                        ),
                      ),
                    ),
                  ),
                ],
              ),
            ),
            Expanded(
              child: isLoading
                  ? Center(child: CircularProgressIndicator(color: p.accent))
                  : profiles.isEmpty
                  ? _EmptyProfiles(onCreate: _openCreateSheet)
                  : RefreshIndicator(
                      color: p.accent,
                      backgroundColor: p.surface,
                      onRefresh: _loadProfiles,
                      child: ListView.separated(
                        physics: const AlwaysScrollableScrollPhysics(),
                        padding: const EdgeInsets.fromLTRB(14, 0, 14, 24),
                        itemCount: profiles.length,
                        separatorBuilder: (_, _) => const SizedBox(height: 10),
                        itemBuilder: (context, index) {
                          return ProfileCard(
                            searchProfile: profiles[index],
                            searchService: searchService,
                            hasActivePro: _hasActivePro,
                            onTap: () {
                              selectedProfileIdNotifier.value =
                                  profiles[index].id;
                              tabIndexNotifier.value = 0;
                            },
                            onDeleted: () {
                              if (selectedProfileIdNotifier.value ==
                                  profiles[index].id) {
                                selectedProfileIdNotifier.value = null;
                              }
                              _loadProfiles();
                              // Триггерим перезагрузку профилей в TendersScreen
                              feedReloadNotifier.value++;
                            },
                            onNotificationsChanged: (v) {
                              setState(() {
                                profiles[index].notificationsEnabled = v;
                              });
                            },
                          );
                        },
                      ),
                    ),
            ),
          ],
        ),
      ),
    );
  }
}

class _EmptyProfiles extends StatelessWidget {
  const _EmptyProfiles({required this.onCreate});
  final VoidCallback onCreate;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    return ListView(
      physics: const AlwaysScrollableScrollPhysics(),
      padding: const EdgeInsets.symmetric(horizontal: 30, vertical: 60),
      children: [
        Center(
          child: Container(
            width: 120,
            height: 120,
            decoration: BoxDecoration(
              shape: BoxShape.circle,
              gradient: RadialGradient(
                colors: [
                  p.accent.withValues(alpha: 0.18),
                  p.accent.withValues(alpha: 0.0),
                ],
              ),
            ),
            child: Icon(Icons.gps_fixed_rounded, size: 56, color: p.accent2),
          ),
        ),
        const SizedBox(height: 20),
        Center(
          child: Text(
            'Пока нет профилей',
            style: TextStyle(
              fontFamily: 'Manrope',
              fontSize: 18,
              fontWeight: FontWeight.w800,
              color: p.ink,
            ),
          ),
        ),
        const SizedBox(height: 8),
        Center(
          child: Text(
            'Создайте профиль и настройте фильтры через чат — мы будем искать тендеры под вас.',
            textAlign: TextAlign.center,
            style: TextStyle(
              fontFamily: 'Manrope',
              fontSize: 13,
              fontWeight: FontWeight.w500,
              color: p.inkDim,
              height: 1.5,
            ),
          ),
        ),
        const SizedBox(height: 22),
        Center(
          child: ElevatedButton.icon(
            onPressed: onCreate,
            icon: const Icon(Icons.add_rounded, size: 18),
            label: const Text('Создать профиль'),
            style: ElevatedButton.styleFrom(
              backgroundColor: p.accent,
              foregroundColor: Colors.white,
              elevation: 0,
              padding: const EdgeInsets.symmetric(horizontal: 20, vertical: 14),
              shape: RoundedRectangleBorder(
                borderRadius: BorderRadius.circular(12),
              ),
              textStyle: const TextStyle(
                fontFamily: 'Manrope',
                fontSize: 13,
                fontWeight: FontWeight.w700,
              ),
            ),
          ),
        ),
      ],
    );
  }
}
