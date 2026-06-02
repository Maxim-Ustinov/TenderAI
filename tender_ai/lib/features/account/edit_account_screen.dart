import 'package:flutter/material.dart';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:go_router/go_router.dart';
import 'package:tender_ai/core/services/auth_service.dart';
import 'package:tender_ai/core/services/push_service.dart';
import 'package:tender_ai/core/storage/token_storage.dart';
import 'package:tender_ai/core/theme/app_palette.dart';
import 'package:tender_ai/core/widgets/app_snack_bar.dart';
import 'package:tender_ai/main.dart';

class EditAccountScreen extends StatefulWidget {
  const EditAccountScreen({super.key, required this.name, required this.email});

  final String name;
  final String email;

  @override
  State<EditAccountScreen> createState() => _EditAccountScreenState();
}

class _EditAccountScreenState extends State<EditAccountScreen> {
  final AuthService _authService = AuthService();
  final TokenStorage _tokenStorage = TokenStorage();

  String get _initial => (widget.name.isNotEmpty && widget.name != '—')
      ? widget.name[0].toUpperCase()
      : '?';

  void _stub(BuildContext context, String label) {
    // Заглушка — логики пока нет.
    ScaffoldMessenger.of(context).showAppSnackBar(
      SnackBar(
        duration: const Duration(milliseconds: 1400),
        behavior: SnackBarBehavior.floating,
        content: Text(
          '$label — скоро',
          style: const TextStyle(fontFamily: 'Manrope'),
        ),
      ),
    );
  }

  Future<void> _confirmDelete(BuildContext context) async {
    final deleted = await showDialog<bool>(
      context: context,
      barrierColor: Colors.black.withValues(alpha: 0.65),
      builder: (_) => _DeleteAccountDialog(authService: _authService),
    );

    if (deleted != true) return;
    await _clearLocalAccountData();
    if (!context.mounted) return;
    context.go('/login');
  }

  Future<void> _clearLocalAccountData() async {
    // unregister до deleteToken — иначе бэк ответит 401.
    await PushService().unregisterToken();
    await _tokenStorage.deleteToken();
    const storage = FlutterSecureStorage();
    final all = await storage.readAll();
    for (final key in all.keys) {
      if (key == 'user_name' ||
          key == 'user_email' ||
          key == 'is_pro' ||
          key == 'pro_expires_at' ||
          key.startsWith('chat_history_')) {
        await storage.delete(key: key);
      }
    }
    selectedProfileIdNotifier.value = null;
    tabIndexNotifier.value = 0;
    personalScoresNotifier.value = {};
  }

  @override
  Widget build(BuildContext context) {
    final p = context.pal;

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
                // Хедер: назад + заголовок
                Padding(
                  padding: const EdgeInsets.fromLTRB(0, 4, 0, 14),
                  child: Row(
                    children: [
                      _BackButton(onTap: () => Navigator.pop(context)),
                      const SizedBox(width: 10),
                      Text(
                        'Редактирование',
                        style: TextStyle(
                          fontFamily: 'Manrope',
                          fontSize: 20,
                          fontWeight: FontWeight.w800,
                          letterSpacing: -0.4,
                          color: p.ink,
                        ),
                      ),
                    ],
                  ),
                ),

                // Аватар + имя/почта
                _AvatarBlock(
                  initial: _initial,
                  name: widget.name,
                  email: widget.email,
                  onEdit: () => _stub(context, 'Смена аватара'),
                ),

                const _SectionLabel('Профиль'),
                _ListGroup(
                  rows: [
                    _EditRowSpec(
                      icon: Icons.person_outline_rounded,
                      title: 'Имя',
                      value: widget.name == '—' ? 'Не указано' : widget.name,
                      onTap: () => _stub(context, 'Изменение имени'),
                    ),
                    _EditRowSpec(
                      icon: Icons.mail_outline_rounded,
                      title: 'Email',
                      value: widget.email == '—' ? 'Не указан' : widget.email,
                      readOnly: true,
                    ),
                  ],
                ),

                const _SectionLabel('Безопасность'),
                _ListGroup(
                  rows: [
                    _EditRowSpec(
                      icon: Icons.lock_outline_rounded,
                      title: 'Пароль',
                      value: 'Изменить',
                      onTap: () => _stub(context, 'Смена пароля'),
                    ),
                  ],
                ),

                const SizedBox(height: 26),

                // Danger zone
                _DangerButton(onTap: () => _confirmDelete(context)),

                const SizedBox(height: 10),
                Padding(
                  padding: const EdgeInsets.symmetric(horizontal: 6),
                  child: Text(
                    'Удаление аккаунта необратимо. Восстановить данные после удаления невозможно.',
                    textAlign: TextAlign.center,
                    style: TextStyle(
                      fontFamily: 'Manrope',
                      fontSize: 11,
                      fontWeight: FontWeight.w500,
                      color: p.inkMute,
                      height: 1.4,
                    ),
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

class _BackButton extends StatelessWidget {
  const _BackButton({required this.onTap});
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    return Material(
      color: Colors.transparent,
      child: InkWell(
        onTap: onTap,
        borderRadius: BorderRadius.circular(12),
        child: Container(
          width: 38,
          height: 38,
          decoration: BoxDecoration(
            color: p.surface,
            borderRadius: BorderRadius.circular(12),
            border: Border.all(color: p.border),
          ),
          child: Icon(Icons.arrow_back_ios_new_rounded, color: p.ink, size: 16),
        ),
      ),
    );
  }
}

class _AvatarBlock extends StatelessWidget {
  const _AvatarBlock({
    required this.initial,
    required this.name,
    required this.email,
    required this.onEdit,
  });

  final String initial;
  final String name;
  final String email;
  final VoidCallback onEdit;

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
      padding: const EdgeInsets.fromLTRB(18, 22, 18, 20),
      child: Column(
        children: [
          // Аватар + кнопка-камера
          GestureDetector(
            onTap: onEdit,
            behavior: HitTestBehavior.opaque,
            child: SizedBox(
              width: 96,
              height: 96,
              child: Stack(
                clipBehavior: Clip.none,
                children: [
                  Container(
                    width: 96,
                    height: 96,
                    decoration: BoxDecoration(
                      borderRadius: BorderRadius.circular(26),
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
                        fontSize: 38,
                        fontWeight: FontWeight.w800,
                        color: Colors.white,
                      ),
                    ),
                  ),
                  Positioned(
                    right: -2,
                    bottom: -2,
                    child: Container(
                      width: 32,
                      height: 32,
                      decoration: BoxDecoration(
                        color: p.surface,
                        shape: BoxShape.circle,
                        border: Border.all(color: p.border, width: 2),
                      ),
                      child: Icon(
                        Icons.camera_alt_rounded,
                        size: 16,
                        color: p.ink,
                      ),
                    ),
                  ),
                ],
              ),
            ),
          ),
          const SizedBox(height: 14),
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
            ),
          ),
          const SizedBox(height: 2),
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

class _EditRowSpec {
  final IconData icon;
  final String title;
  final String value;
  final VoidCallback? onTap;
  final bool readOnly;

  const _EditRowSpec({
    required this.icon,
    required this.title,
    required this.value,
    this.onTap,
    this.readOnly = false,
  });
}

class _ListGroup extends StatelessWidget {
  const _ListGroup({required this.rows});
  final List<_EditRowSpec> rows;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    return Container(
      decoration: BoxDecoration(
        color: p.surface,
        borderRadius: BorderRadius.circular(16),
        border: Border.all(color: p.borderSoft),
      ),
      clipBehavior: Clip.antiAlias,
      child: Column(
        children: [
          for (int i = 0; i < rows.length; i++) ...[
            _EditRow(spec: rows[i]),
            if (i != rows.length - 1)
              Container(
                height: 1,
                color: p.borderSoft,
                margin: const EdgeInsets.only(left: 64),
              ),
          ],
        ],
      ),
    );
  }
}

class _EditRow extends StatelessWidget {
  const _EditRow({required this.spec});
  final _EditRowSpec spec;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    return Material(
      color: Colors.transparent,
      child: InkWell(
        onTap: spec.readOnly ? null : spec.onTap,
        child: Padding(
          padding: const EdgeInsets.fromLTRB(14, 14, 14, 14),
          child: Row(
            children: [
              Container(
                width: 36,
                height: 36,
                decoration: BoxDecoration(
                  color: p.inkMute.withValues(alpha: 0.10),
                  borderRadius: BorderRadius.circular(10),
                ),
                child: Icon(spec.icon, color: p.inkDim, size: 18),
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
                        fontSize: 13,
                        fontWeight: FontWeight.w600,
                        color: p.inkDim,
                      ),
                    ),
                    const SizedBox(height: 2),
                    Text(
                      spec.value,
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                      style: TextStyle(
                        fontFamily: 'Manrope',
                        fontSize: 14,
                        fontWeight: FontWeight.w700,
                        color: p.ink,
                      ),
                    ),
                  ],
                ),
              ),
              const SizedBox(width: 8),
              if (!spec.readOnly)
                Icon(
                  Icons.arrow_forward_ios_rounded,
                  size: 14,
                  color: p.inkMute,
                )
              else
                Icon(Icons.lock_rounded, size: 14, color: p.inkMute),
            ],
          ),
        ),
      ),
    );
  }
}

class _DeleteAccountDialog extends StatefulWidget {
  const _DeleteAccountDialog({required this.authService});

  final AuthService authService;

  @override
  State<_DeleteAccountDialog> createState() => _DeleteAccountDialogState();
}

class _DeleteAccountDialogState extends State<_DeleteAccountDialog> {
  final _passwordController = TextEditingController();
  final _confirmationController = TextEditingController();
  bool _isDeleting = false;
  String? _errorText;

  @override
  void dispose() {
    _passwordController.dispose();
    _confirmationController.dispose();
    super.dispose();
  }

  Future<void> _deleteAccount() async {
    if (_isDeleting) return;

    final password = _passwordController.text.trim();
    final confirmation = _confirmationController.text.trim();
    if (password.isEmpty && confirmation.isEmpty) {
      setState(() {
        _errorText = 'Введите пароль или слово «Подтверждаю»';
      });
      return;
    }

    setState(() {
      _isDeleting = true;
      _errorText = null;
    });

    final error = await widget.authService.deleteAccount(
      password: password.isEmpty ? null : password,
      confirmation: confirmation.isEmpty ? null : confirmation,
    );

    if (!mounted) return;
    if (error != null) {
      setState(() {
        _isDeleting = false;
        _errorText = error;
      });
      return;
    }

    Navigator.pop(context, true);
  }

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    final media = MediaQuery.of(context);
    final maxDialogHeight =
        (media.size.height - media.viewInsets.bottom - media.padding.top - 32)
            .clamp(280.0, 560.0);

    return Dialog(
      insetPadding: const EdgeInsets.symmetric(horizontal: 24, vertical: 16),
      backgroundColor: p.surface,
      shape: RoundedRectangleBorder(
        borderRadius: BorderRadius.circular(20),
        side: BorderSide(color: p.border),
      ),
      child: ConstrainedBox(
        constraints: BoxConstraints(maxHeight: maxDialogHeight),
        child: SingleChildScrollView(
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
                child: Icon(
                  Icons.warning_amber_rounded,
                  color: p.red,
                  size: 28,
                ),
              ),
              const SizedBox(height: 14),
              Text(
                'Удалить аккаунт?',
                style: TextStyle(
                  fontFamily: 'Manrope',
                  fontSize: 17,
                  fontWeight: FontWeight.w800,
                  color: p.ink,
                ),
              ),
              const SizedBox(height: 6),
              Text(
                'Это действие необратимо. Все ваши данные, сохранённые тендеры и история чатов будут удалены навсегда.',
                textAlign: TextAlign.center,
                style: TextStyle(
                  fontFamily: 'Manrope',
                  fontSize: 13,
                  fontWeight: FontWeight.w500,
                  color: p.inkDim,
                  height: 1.4,
                ),
              ),
              const SizedBox(height: 16),
              _DeleteInput(
                controller: _passwordController,
                label: 'Пароль',
                hint: 'Введите пароль',
                obscureText: true,
                enabled: !_isDeleting,
              ),
              const SizedBox(height: 10),
              _DeleteInput(
                controller: _confirmationController,
                label: 'Или подтверждение',
                hint: 'Подтверждаю',
                enabled: !_isDeleting,
              ),
              if (_errorText != null) ...[
                const SizedBox(height: 10),
                Text(
                  _errorText!,
                  textAlign: TextAlign.center,
                  style: TextStyle(
                    fontFamily: 'Manrope',
                    fontSize: 12,
                    fontWeight: FontWeight.w600,
                    color: p.red,
                    height: 1.35,
                  ),
                ),
              ],
              const SizedBox(height: 18),
              Row(
                children: [
                  Expanded(
                    child: TextButton(
                      onPressed: _isDeleting
                          ? null
                          : () => Navigator.pop(context, false),
                      style: TextButton.styleFrom(
                        padding: const EdgeInsets.symmetric(vertical: 14),
                        backgroundColor: p.surface2,
                        disabledBackgroundColor: p.surface2,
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
                      onPressed: _isDeleting ? null : _deleteAccount,
                      style: ElevatedButton.styleFrom(
                        padding: const EdgeInsets.symmetric(vertical: 14),
                        backgroundColor: p.red,
                        disabledBackgroundColor: p.red.withValues(alpha: 0.45),
                        foregroundColor: Colors.white,
                        elevation: 0,
                        shape: RoundedRectangleBorder(
                          borderRadius: BorderRadius.circular(12),
                        ),
                      ),
                      child: _isDeleting
                          ? const SizedBox(
                              width: 18,
                              height: 18,
                              child: CircularProgressIndicator(
                                strokeWidth: 2,
                                color: Colors.white,
                              ),
                            )
                          : const Text(
                              'Удалить',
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
}

class _DeleteInput extends StatelessWidget {
  const _DeleteInput({
    required this.controller,
    required this.label,
    required this.hint,
    required this.enabled,
    this.obscureText = false,
  });

  final TextEditingController controller;
  final String label;
  final String hint;
  final bool enabled;
  final bool obscureText;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    final border = OutlineInputBorder(
      borderRadius: BorderRadius.circular(12),
      borderSide: BorderSide(color: p.border),
    );

    return TextField(
      controller: controller,
      enabled: enabled,
      obscureText: obscureText,
      cursorColor: p.accent,
      style: TextStyle(
        fontFamily: 'Manrope',
        fontSize: 13,
        fontWeight: FontWeight.w700,
        color: p.ink,
      ),
      decoration: InputDecoration(
        labelText: label,
        hintText: hint,
        isDense: true,
        filled: true,
        fillColor: p.surface2,
        contentPadding: const EdgeInsets.symmetric(
          horizontal: 14,
          vertical: 13,
        ),
        labelStyle: TextStyle(
          fontFamily: 'Manrope',
          fontSize: 12,
          fontWeight: FontWeight.w700,
          color: p.inkDim,
        ),
        hintStyle: TextStyle(
          fontFamily: 'Manrope',
          fontSize: 13,
          fontWeight: FontWeight.w600,
          color: p.inkMute,
        ),
        border: border,
        enabledBorder: border,
        disabledBorder: border,
        focusedBorder: border.copyWith(
          borderSide: BorderSide(color: p.accent, width: 1.2),
        ),
      ),
    );
  }
}

class _DangerButton extends StatelessWidget {
  const _DangerButton({required this.onTap});
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    return Material(
      color: Colors.transparent,
      child: InkWell(
        onTap: onTap,
        borderRadius: BorderRadius.circular(16),
        child: Container(
          padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 16),
          decoration: BoxDecoration(
            color: p.red.withValues(alpha: 0.10),
            borderRadius: BorderRadius.circular(16),
            border: Border.all(color: p.red.withValues(alpha: 0.40)),
          ),
          child: Row(
            children: [
              Container(
                width: 32,
                height: 32,
                decoration: BoxDecoration(
                  color: p.red.withValues(alpha: 0.18),
                  borderRadius: BorderRadius.circular(9),
                ),
                child: Icon(
                  Icons.warning_amber_rounded,
                  color: p.red,
                  size: 20,
                ),
              ),
              const SizedBox(width: 12),
              Expanded(
                child: Text(
                  'Удалить аккаунт',
                  style: TextStyle(
                    fontFamily: 'Manrope',
                    fontSize: 15,
                    fontWeight: FontWeight.w800,
                    color: p.red,
                  ),
                ),
              ),
              Icon(
                Icons.arrow_forward_ios_rounded,
                size: 14,
                color: p.red.withValues(alpha: 0.7),
              ),
            ],
          ),
        ),
      ),
    );
  }
}
