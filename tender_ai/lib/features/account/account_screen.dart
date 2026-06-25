import 'package:flutter/material.dart';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:tender_ai/core/services/auth_service.dart';
import 'package:tender_ai/core/services/push_service.dart';
import 'package:tender_ai/core/storage/token_storage.dart';
import 'package:tender_ai/core/theme/app_palette.dart';
import 'package:tender_ai/features/saved/savedTenders_screen.dart';
import 'package:go_router/go_router.dart';
import 'package:tender_ai/features/account/edit_account_screen.dart';
import 'package:tender_ai/features/billing/paywall_screen.dart';
import 'package:tender_ai/main.dart';

class AccountScreen extends StatefulWidget {
  const AccountScreen({super.key});

  @override
  State<AccountScreen> createState() => _AccountScreenState();
}

class _AccountScreenState extends State<AccountScreen> {
  String? userName;
  String? userEmail;
  bool _hasActivePro = false;
  DateTime? _proExpiresAt;
  final TokenStorage tokenStorage = TokenStorage();

  @override
  void initState() {
    super.initState();
    _loadUserData();
  }

  Future<void> _loadUserData() async {
    final name = await tokenStorage.getName();
    final email = await tokenStorage.getEmail();
    final hasActivePro = await tokenStorage.getHasActivePro();
    final rawProExpiresAt = await tokenStorage.getProExpiresAt();
    final proExpiresAt = rawProExpiresAt == null || rawProExpiresAt.isEmpty
        ? null
        : DateTime.tryParse(rawProExpiresAt)?.toLocal();
    if (!mounted) return;
    setState(() {
      userName = name;
      userEmail = email;
      _hasActivePro = hasActivePro;
      _proExpiresAt = proExpiresAt;
    });
  }

  Future<void> _logout() async {
    await PushService().unregisterToken();
    // logout() — ПОСЛЕДНИЙ authed-запрос: он бампит TokenVersion и делает
    // текущий токен невалидным. После него никаких authed-вызовов быть не
    // должно, иначе они получат 401 и дёрнут глобальный перехватчик (ложный
    // тост «Сессия истекла» + навигация).
    await AuthService().logout();
    await tokenStorage.deleteToken();
    const storage = FlutterSecureStorage();
    final all = await storage.readAll();
    for (final key in all.keys) {
      if (key.startsWith('chat_history_')) {
        await storage.delete(key: key);
      }
    }
    selectedProfileIdNotifier.value = null;
    tabIndexNotifier.value = 0;
    personalScoresNotifier.value = {};
  }

  void _confirmLogout() {
    final p = context.pal;
    showDialog(
      context: context,
      barrierColor: Colors.black.withValues(alpha: 0.65),
      builder: (ctx) => Dialog(
        backgroundColor: p.surface,
        shape: RoundedRectangleBorder(
          borderRadius: BorderRadius.circular(20),
          side: BorderSide(color: p.border),
        ),
        child: Padding(
          padding: const EdgeInsets.fromLTRB(20, 22, 20, 16),
          child: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              Container(
                width: 56,
                height: 56,
                decoration: BoxDecoration(
                  color: p.red.withValues(alpha: 0.12),
                  shape: BoxShape.circle,
                  border: Border.all(color: p.red.withValues(alpha: 0.30)),
                ),
                child: Icon(Icons.logout_rounded, color: p.red, size: 26),
              ),
              const SizedBox(height: 14),
              Text(
                'Выход из аккаунта',
                style: TextStyle(
                  fontFamily: 'Manrope',
                  fontSize: 17,
                  fontWeight: FontWeight.w800,
                  color: p.ink,
                ),
              ),
              const SizedBox(height: 6),
              Text(
                'Вы уверены, что хотите выйти из аккаунта?',
                textAlign: TextAlign.center,
                style: TextStyle(
                  fontFamily: 'Manrope',
                  fontSize: 13,
                  fontWeight: FontWeight.w500,
                  color: p.inkDim,
                  height: 1.4,
                ),
              ),
              const SizedBox(height: 20),
              Row(
                children: [
                  Expanded(
                    child: TextButton(
                      onPressed: () => Navigator.pop(ctx),
                      style: TextButton.styleFrom(
                        padding: const EdgeInsets.symmetric(vertical: 14),
                        backgroundColor: p.surface2,
                        shape: RoundedRectangleBorder(
                          borderRadius: BorderRadius.circular(12),
                          side: BorderSide(color: p.border),
                        ),
                      ),
                      child: Text(
                        'Отмена',
                        style: TextStyle(
                          fontFamily: 'Manrope',
                          color: p.ink,
                          fontWeight: FontWeight.w700,
                        ),
                      ),
                    ),
                  ),
                  const SizedBox(width: 10),
                  Expanded(
                    child: ElevatedButton(
                      onPressed: () async {
                        await _logout();
                        if (!ctx.mounted) return;
                        Navigator.pop(ctx);
                        if (!mounted) return;
                        context.go('/login');
                      },
                      style: ElevatedButton.styleFrom(
                        padding: const EdgeInsets.symmetric(vertical: 14),
                        backgroundColor: p.red,
                        foregroundColor: Colors.white,
                        elevation: 0,
                        shape: RoundedRectangleBorder(
                          borderRadius: BorderRadius.circular(12),
                        ),
                      ),
                      child: const Text(
                        'Выйти',
                        style: TextStyle(
                          fontFamily: 'Manrope',
                          fontWeight: FontWeight.w700,
                        ),
                      ),
                    ),
                  ),
                ],
              ),
            ],
          ),
        ),
      ),
    );
  }

  void _setTheme(ThemeMode mode, Offset? origin) {
    if (themeNotifier.value == mode) return;

    setAppTheme(mode, origin: origin);
    final str = mode == ThemeMode.dark
        ? 'dark'
        : mode == ThemeMode.light
        ? 'light'
        : 'system';
    Future<void>.delayed(const Duration(milliseconds: 700), () {
      if (themeNotifier.value == mode) {
        TokenStorage().saveTheme(str);
      }
    });
  }

  Future<void> _openPaywall() async {
    final activated = await Navigator.push<bool>(
      context,
      MaterialPageRoute(builder: (_) => const PaywallScreen()),
    );
    if (activated == true) await _loadUserData();
  }

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    final initial = (userName != null && userName!.isNotEmpty)
        ? userName![0].toUpperCase()
        : '?';

    return Scaffold(
      backgroundColor: p.bg,
      body: Stack(
        children: [
          Positioned.fill(
            child: IgnorePointer(
              child: DecoratedBox(
                decoration: BoxDecoration(
                  gradient: RadialGradient(
                    center: const Alignment(0, -1.1),
                    radius: 1.0,
                    colors: [
                      p.accent.withValues(alpha: 0.18),
                      p.bg.withValues(alpha: 0),
                    ],
                  ),
                ),
              ),
            ),
          ),

          SafeArea(
            child: ListView(
              padding: const EdgeInsets.fromLTRB(18, 6, 18, 30),
              children: [
                Padding(
                  padding: const EdgeInsets.fromLTRB(0, 8, 0, 18),
                  child: Row(
                    children: [
                      Text(
                        'Аккаунт',
                        style: TextStyle(
                          fontFamily: 'Manrope',
                          fontSize: 24,
                          fontWeight: FontWeight.w800,
                          letterSpacing: -0.4,
                          color: p.ink,
                        ),
                      ),
                    ],
                  ),
                ),

                Material(
                  color: Colors.transparent,
                  child: InkWell(
                    onTap: () async {
                      await Navigator.push(
                        context,
                        MaterialPageRoute(
                          builder: (_) => EditAccountScreen(
                            name: userName ?? '—',
                            email: userEmail ?? '—',
                          ),
                        ),
                      );
                      // На случай если имя/аватар поменяются — перечитаем данные.
                      _loadUserData();
                    },
                    borderRadius: BorderRadius.circular(22),
                    child: _ProfileCard(
                      initial: initial,
                      name: userName ?? '—',
                      email: userEmail ?? '—',
                    ),
                  ),
                ),
                const SizedBox(height: 14),

                _ProBanner(
                  isActive: _hasActivePro,
                  expiresAt: _proExpiresAt,
                  onTap: _openPaywall,
                ),

                const _SectionLabel('Главное'),
                _ListGroup(
                  rows: [
                    _RowSpec(
                      icon: Icons.bookmark_rounded,
                      tone: _Tone.gold,
                      title: 'Сохранённые тендеры',
                      subtitle: 'Все важные закупки под рукой',
                      onTap: () => Navigator.push(
                        context,
                        MaterialPageRoute(
                          builder: (_) => const SavedTendersScreen(),
                        ),
                      ),
                    ),
                    _RowSpec(
                      icon: Icons.gps_fixed_rounded,
                      tone: _Tone.accent,
                      title: 'Поисковые профили',
                      subtitle: 'Настройка фильтров',
                      onTap: () {
                        tabIndexNotifier.value = 1;
                      },
                    ),
                  ],
                ),

                const _SectionLabel('Настройки'),
                _ListGroup.custom(
                  child: ValueListenableBuilder<ThemeMode>(
                    valueListenable: themeNotifier,
                    builder: (context, mode, _) {
                      return Column(
                        children: [
                          _ThemeRow(mode: mode, onChange: _setTheme),
                          const _Divider(),
                          _Row(
                            spec: _RowSpec(
                              icon: Icons.language_rounded,
                              title: 'Язык',
                              subtitle: 'Русский',
                              onTap: () {},
                            ),
                          ),
                          const _Divider(),
                          _Row(
                            spec: _RowSpec(
                              icon: Icons.shield_outlined,
                              title: 'Конфиденциальность',
                              onTap: () {},
                            ),
                          ),
                        ],
                      );
                    },
                  ),
                ),

                const _SectionLabel('Поддержка'),
                _ListGroup(
                  rows: [
                    _RowSpec(
                      icon: Icons.help_outline_rounded,
                      title: 'Помощь и FAQ',
                      onTap: () {},
                    ),
                    _RowSpec(
                      icon: Icons.chat_bubble_outline_rounded,
                      title: 'Связаться с нами',
                      onTap: () {},
                    ),
                    _RowSpec(
                      icon: Icons.description_outlined,
                      title: 'Условия и политика',
                      onTap: () {},
                    ),
                  ],
                ),
                const SizedBox(height: 14),

                _LogoutTile(onTap: _confirmLogout),

                const SizedBox(height: 22),

                Center(
                  child: Column(
                    children: [
                      Text(
                        'TenderScope · Умный поиск закупок',
                        style: TextStyle(
                          fontFamily: 'Manrope',
                          fontSize: 11,
                          fontWeight: FontWeight.w600,
                          color: p.inkMute,
                          letterSpacing: 0.3,
                        ),
                      ),
                      const SizedBox(height: 4),
                      Text(
                        'Версия 1.0.0',
                        style: TextStyle(
                          fontFamily: 'Manrope',
                          fontSize: 10,
                          fontWeight: FontWeight.w600,
                          color: p.inkMute.withValues(alpha: 0.6),
                        ),
                      ),
                    ],
                  ),
                ),
              ],
            ),
          ),
        ],
      ),
    );
  }
}

class _ProfileCard extends StatelessWidget {
  const _ProfileCard({
    required this.initial,
    required this.name,
    required this.email,
  });
  final String initial;
  final String name;
  final String email;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    return Container(
      decoration: BoxDecoration(
        gradient: LinearGradient(
          begin: Alignment.topCenter,
          end: Alignment.bottomCenter,
          colors: [p.accent.withValues(alpha: 0.13), p.surface],
          stops: const [0.0, 0.6],
        ),
        borderRadius: BorderRadius.circular(22),
        border: Border.all(color: p.border),
      ),
      padding: const EdgeInsets.fromLTRB(18, 22, 18, 18),
      child: Column(
        children: [
          Row(
            children: [
              Container(
                width: 64,
                height: 64,
                decoration: BoxDecoration(
                  borderRadius: BorderRadius.circular(18),
                  gradient: LinearGradient(
                    begin: Alignment.topLeft,
                    end: Alignment.bottomRight,
                    colors: [p.accent, p.accent2],
                  ),
                  boxShadow: [
                    BoxShadow(
                      color: p.accent.withValues(alpha: 0.32),
                      blurRadius: 22,
                      offset: const Offset(0, 8),
                    ),
                  ],
                ),
                alignment: Alignment.center,
                child: Text(
                  initial,
                  style: const TextStyle(
                    fontFamily: 'Manrope',
                    fontSize: 26,
                    fontWeight: FontWeight.w800,
                    color: Colors.white,
                  ),
                ),
              ),
              const SizedBox(width: 14),
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(
                      name,
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                      style: TextStyle(
                        fontFamily: 'Manrope',
                        fontSize: 18,
                        fontWeight: FontWeight.w800,
                        color: p.ink,
                        letterSpacing: -0.2,
                        height: 1.1,
                      ),
                    ),
                    const SizedBox(height: 4),
                    Text(
                      email,
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                      style: TextStyle(
                        fontFamily: 'Manrope',
                        fontSize: 12,
                        fontWeight: FontWeight.w600,
                        color: p.inkDim,
                      ),
                    ),
                  ],
                ),
              ),
            ],
          ),
        ],
      ),
    );
  }
}

class _ProBanner extends StatefulWidget {
  const _ProBanner({
    required this.isActive,
    required this.expiresAt,
    required this.onTap,
  });

  final bool isActive;
  final DateTime? expiresAt;
  final VoidCallback onTap;

  @override
  State<_ProBanner> createState() => _ProBannerState();
}

class _ProBannerState extends State<_ProBanner>
    with SingleTickerProviderStateMixin {
  late final AnimationController _shimmer;

  @override
  void initState() {
    super.initState();
    _shimmer = AnimationController(
      vsync: this,
      duration: const Duration(milliseconds: 2600),
    );
    if (widget.isActive) _shimmer.repeat();
  }

  @override
  void didUpdateWidget(covariant _ProBanner old) {
    super.didUpdateWidget(old);
    if (widget.isActive && !_shimmer.isAnimating) {
      _shimmer.repeat();
    } else if (!widget.isActive && _shimmer.isAnimating) {
      _shimmer.stop();
      _shimmer.value = 0;
    }
  }

  @override
  void dispose() {
    _shimmer.dispose();
    super.dispose();
  }

  String _formatDateTime(DateTime date) {
    final d = date.toLocal();
    return '${d.day.toString().padLeft(2, '0')}.'
        '${d.month.toString().padLeft(2, '0')}.'
        '${d.year} '
        '${d.hour.toString().padLeft(2, '0')}:'
        '${d.minute.toString().padLeft(2, '0')}';
  }

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    final active = widget.isActive;

    // Базовая палитра под состояние
    final Color tint = active ? p.gold : p.inkMute;
    final Color statusColor = active ? p.green : p.inkDim;

    return Material(
      color: Colors.transparent,
      child: InkWell(
        onTap: widget.onTap,
        borderRadius: BorderRadius.circular(18),
        child: AnimatedBuilder(
          animation: _shimmer,
          builder: (context, child) {
            // Сдвиг блика по диагонали (-1..2), чтобы блик уходил за край.
            final t = _shimmer.value;
            final shift = -1.0 + t * 3.0;

            final BoxDecoration decoration = active
                ? BoxDecoration(
                    // Базовая золотая подложка
                    gradient: LinearGradient(
                      begin: Alignment.topLeft,
                      end: Alignment.bottomRight,
                      colors: [
                        p.gold.withValues(alpha: 0.22),
                        p.gold.withValues(alpha: 0.06),
                      ],
                    ),
                    border: Border.all(color: p.gold.withValues(alpha: 0.35)),
                    borderRadius: BorderRadius.circular(18),
                  )
                : BoxDecoration(
                    color: p.surface,
                    border: Border.all(color: p.border),
                    borderRadius: BorderRadius.circular(18),
                  );

            return Stack(
              children: [
                Container(
                  padding: const EdgeInsets.fromLTRB(14, 14, 14, 14),
                  decoration: decoration,
                  child: child,
                ),
                // Бегущий белый блик поверх — только если активна.
                // Узкая диагональная полоса с прозрачными краями: вне блика
                // gradient = transparent → видна базовая золотая decoration,
                // в зоне блика — полупрозрачный белый. Без ShaderMask, потому
                // что srcATop поверх белого child давал переливание всей
                // площади, а не бегущий блик.
                if (active)
                  Positioned.fill(
                    child: IgnorePointer(
                      child: ClipRRect(
                        borderRadius: BorderRadius.circular(18),
                        child: DecoratedBox(
                          decoration: BoxDecoration(
                            gradient: LinearGradient(
                              begin: Alignment(-1.0 + shift, -1.0),
                              end: Alignment(0.0 + shift, 1.0),
                              colors: [
                                Colors.transparent,
                                Colors.white.withValues(alpha: 0.35),
                                Colors.white.withValues(alpha: 0.55),
                                Colors.white.withValues(alpha: 0.35),
                                Colors.transparent,
                              ],
                              stops: const [0.0, 0.45, 0.5, 0.55, 1.0],
                            ),
                          ),
                        ),
                      ),
                    ),
                  ),
              ],
            );
          },
          child: Row(
            children: [
              Container(
                width: 42,
                height: 42,
                decoration: BoxDecoration(
                  color: tint.withValues(alpha: active ? 0.18 : 0.12),
                  borderRadius: BorderRadius.circular(12),
                  border: Border.all(
                    color: tint.withValues(alpha: active ? 0.35 : 0.25),
                  ),
                ),
                child: Icon(
                  Icons.workspace_premium_rounded,
                  color: active ? p.gold : p.inkDim,
                  size: 22,
                ),
              ),
              const SizedBox(width: 12),
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(
                      'PRO-статус',
                      style: TextStyle(
                        fontFamily: 'Manrope',
                        fontSize: 14,
                        fontWeight: FontWeight.w800,
                        color: p.ink,
                      ),
                    ),
                    const SizedBox(height: 2),
                    Text(
                      active ? 'Активно' : 'Неактивно',
                      style: TextStyle(
                        fontFamily: 'Manrope',
                        fontSize: 11,
                        fontWeight: FontWeight.w800,
                        color: statusColor,
                      ),
                    ),
                    if (active) ...[
                      const SizedBox(height: 2),
                      Text(
                        'Истекает: ${widget.expiresAt == null ? 'не указано' : _formatDateTime(widget.expiresAt!)}',
                        maxLines: 1,
                        overflow: TextOverflow.ellipsis,
                        style: TextStyle(
                          fontFamily: 'Manrope',
                          fontSize: 11,
                          fontWeight: FontWeight.w600,
                          color: p.inkDim,
                        ),
                      ),
                    ],
                  ],
                ),
              ),
              Icon(
                Icons.arrow_forward_ios_rounded,
                color: active ? p.gold : p.inkMute,
                size: 14,
              ),
            ],
          ),
        ),
      ),
    );
  }
}

class _SectionLabel extends StatelessWidget {
  const _SectionLabel(this.text);
  final String text;
  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    return Padding(
      padding: const EdgeInsets.fromLTRB(4, 22, 0, 8),
      child: Text(
        text.toUpperCase(),
        style: TextStyle(
          fontFamily: 'Manrope',
          fontSize: 10,
          fontWeight: FontWeight.w800,
          letterSpacing: 1.0,
          color: p.inkMute,
        ),
      ),
    );
  }
}

class _ListGroup extends StatelessWidget {
  const _ListGroup({required this.rows}) : child = null;
  const _ListGroup.custom({required this.child}) : rows = const [];

  final List<_RowSpec> rows;
  final Widget? child;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    Widget content;
    if (child != null) {
      content = child!;
    } else {
      content = Column(
        children: [
          for (int i = 0; i < rows.length; i++) ...[
            _Row(spec: rows[i]),
            if (i != rows.length - 1) const _Divider(),
          ],
        ],
      );
    }
    return Container(
      decoration: BoxDecoration(
        color: p.surface,
        borderRadius: BorderRadius.circular(16),
        border: Border.all(color: p.borderSoft),
      ),
      clipBehavior: Clip.antiAlias,
      child: content,
    );
  }
}

class _Divider extends StatelessWidget {
  const _Divider();
  @override
  Widget build(BuildContext context) => Container(
    height: 1,
    color: context.pal.borderSoft,
    margin: const EdgeInsets.only(left: 64),
  );
}

enum _Tone { neutral, accent, gold, green }

class _RowSpec {
  final IconData icon;
  final _Tone tone;
  final String title;
  final String? subtitle;
  final VoidCallback? onTap;

  const _RowSpec({
    required this.icon,
    this.tone = _Tone.neutral,
    required this.title,
    this.subtitle,
    this.onTap,
  });
}

class _Row extends StatelessWidget {
  const _Row({required this.spec});
  final _RowSpec spec;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    final (icoBg, icoFg) = switch (spec.tone) {
      _Tone.accent => (p.accent.withValues(alpha: 0.14), p.accent2),
      _Tone.gold => (p.gold.withValues(alpha: 0.14), p.gold),
      _Tone.green => (p.green.withValues(alpha: 0.14), p.green),
      _Tone.neutral => (p.inkMute.withValues(alpha: 0.10), p.inkDim),
    };

    return Material(
      color: Colors.transparent,
      child: InkWell(
        onTap: spec.onTap,
        child: Padding(
          padding: const EdgeInsets.fromLTRB(14, 12, 14, 12),
          child: Row(
            children: [
              Container(
                width: 36,
                height: 36,
                decoration: BoxDecoration(
                  color: icoBg,
                  borderRadius: BorderRadius.circular(10),
                ),
                child: Icon(spec.icon, color: icoFg, size: 18),
              ),
              const SizedBox(width: 14),
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(
                      spec.title,
                      style: TextStyle(
                        fontFamily: 'Manrope',
                        fontSize: 14,
                        fontWeight: FontWeight.w700,
                        color: p.ink,
                      ),
                    ),
                    if (spec.subtitle != null) ...[
                      const SizedBox(height: 2),
                      Text(
                        spec.subtitle!,
                        style: TextStyle(
                          fontFamily: 'Manrope',
                          fontSize: 11,
                          fontWeight: FontWeight.w500,
                          color: p.inkMute,
                        ),
                      ),
                    ],
                  ],
                ),
              ),
              const SizedBox(width: 8),
              Icon(Icons.arrow_forward_ios_rounded, size: 14, color: p.inkMute),
            ],
          ),
        ),
      ),
    );
  }
}

class _ThemeRow extends StatelessWidget {
  const _ThemeRow({required this.mode, required this.onChange});
  final ThemeMode mode;
  final void Function(ThemeMode mode, Offset? origin) onChange;

  String _label(ThemeMode m) => switch (m) {
    ThemeMode.light => 'Светлая',
    ThemeMode.dark => 'Тёмная',
    ThemeMode.system => 'Системная',
  };

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    return Padding(
      padding: const EdgeInsets.fromLTRB(14, 12, 14, 12),
      child: Row(
        children: [
          Container(
            width: 36,
            height: 36,
            decoration: BoxDecoration(
              color: p.accent.withValues(alpha: 0.14),
              borderRadius: BorderRadius.circular(10),
            ),
            child: Icon(Icons.palette_outlined, color: p.accent2, size: 18),
          ),
          const SizedBox(width: 14),
          Expanded(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(
                  'Тема',
                  style: TextStyle(
                    fontFamily: 'Manrope',
                    fontSize: 14,
                    fontWeight: FontWeight.w700,
                    color: p.ink,
                  ),
                ),
                const SizedBox(height: 2),
                Text(
                  _label(mode),
                  style: TextStyle(
                    fontFamily: 'Manrope',
                    fontSize: 11,
                    fontWeight: FontWeight.w500,
                    color: p.inkMute,
                  ),
                ),
              ],
            ),
          ),
          const SizedBox(width: 8),
          _ThemeToggle(mode: mode, onChange: onChange),
        ],
      ),
    );
  }
}

class _ThemeToggle extends StatefulWidget {
  const _ThemeToggle({required this.mode, required this.onChange});
  final ThemeMode mode;
  final void Function(ThemeMode mode, Offset? origin) onChange;

  @override
  State<_ThemeToggle> createState() => _ThemeToggleState();
}

class _ThemeToggleState extends State<_ThemeToggle> {
  // Последняя позиция тапа в глобальных координатах — её прокидываем
  // в setAppTheme как origin для кругового раскрытия.
  Offset? _lastTap;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;

    Widget seg(ThemeMode m, IconData icon) {
      final selected = widget.mode == m;
      return GestureDetector(
        // onTapDown срабатывает раньше onTap и даёт точку касания.
        onTapDown: (d) => _lastTap = d.globalPosition,
        onTap: () => widget.onChange(m, _lastTap),
        behavior: HitTestBehavior.opaque,
        child: AnimatedContainer(
          duration: const Duration(milliseconds: 180),
          curve: Curves.easeOut,
          padding: const EdgeInsets.symmetric(horizontal: 9, vertical: 7),
          decoration: BoxDecoration(
            color: selected ? p.accent : Colors.transparent,
            borderRadius: BorderRadius.circular(7),
            boxShadow: selected
                ? [
                    BoxShadow(
                      color: p.accent.withValues(alpha: 0.45),
                      blurRadius: 10,
                      offset: const Offset(0, 3),
                    ),
                  ]
                : null,
          ),
          child: Icon(
            icon,
            size: 14,
            color: selected ? Colors.white : p.inkDim,
          ),
        ),
      );
    }

    return Container(
      decoration: BoxDecoration(
        color: p.surface2,
        borderRadius: BorderRadius.circular(10),
        border: Border.all(color: p.border),
      ),
      padding: const EdgeInsets.all(3),
      child: Row(
        mainAxisSize: MainAxisSize.min,
        children: [
          seg(ThemeMode.light, Icons.light_mode_rounded),
          const SizedBox(width: 2),
          seg(ThemeMode.dark, Icons.dark_mode_rounded),
          const SizedBox(width: 2),
          seg(ThemeMode.system, Icons.smartphone_rounded),
        ],
      ),
    );
  }
}

class _LogoutTile extends StatelessWidget {
  const _LogoutTile({required this.onTap});
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    return Material(
      color: p.surface,
      borderRadius: BorderRadius.circular(16),
      child: InkWell(
        onTap: onTap,
        borderRadius: BorderRadius.circular(16),
        child: Container(
          padding: const EdgeInsets.all(14),
          decoration: BoxDecoration(
            borderRadius: BorderRadius.circular(16),
            border: Border.all(color: p.borderSoft),
          ),
          child: Row(
            children: [
              Container(
                width: 36,
                height: 36,
                decoration: BoxDecoration(
                  color: p.red.withValues(alpha: 0.12),
                  borderRadius: BorderRadius.circular(10),
                ),
                child: Icon(Icons.logout_rounded, color: p.red, size: 18),
              ),
              const SizedBox(width: 14),
              Expanded(
                child: Text(
                  'Выйти из аккаунта',
                  style: TextStyle(
                    fontFamily: 'Manrope',
                    fontSize: 14,
                    fontWeight: FontWeight.w700,
                    color: p.red,
                  ),
                ),
              ),
            ],
          ),
        ),
      ),
    );
  }
}
