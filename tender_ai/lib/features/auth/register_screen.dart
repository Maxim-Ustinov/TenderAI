import 'dart:async';
import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:tender_ai/core/services/auth_service.dart';
import 'package:tender_ai/core/storage/token_storage.dart';
import 'package:tender_ai/core/widgets/turnstile_widget.dart';
import 'package:go_router/go_router.dart';
import 'package:tender_ai/features/widgets/auth_widgets.dart';

class RegisterScreen extends StatefulWidget {
  const RegisterScreen({super.key});

  @override
  State<RegisterScreen> createState() => _RegisterScreenState();
}

class _RegisterScreenState extends State<RegisterScreen> {
  final AuthService authService = AuthService();
  final TokenStorage tokenStorage = TokenStorage();
  final nameController = TextEditingController();
  final emailController = TextEditingController();
  final passwordController = TextEditingController();
  final codeController = TextEditingController();

  bool _termsAccepted = false;
  bool _loading = false;
  bool _sendingCode = false;
  bool _codeSent = false;
  int _resendIn = 0;
  Timer? _resendTimer;

  @override
  void dispose() {
    nameController.dispose();
    emailController.dispose();
    passwordController.dispose();
    codeController.dispose();
    _resendTimer?.cancel();
    super.dispose();
  }

  void _startResendTimer(int seconds) {
    _resendTimer?.cancel();
    setState(() => _resendIn = seconds);
    _resendTimer = Timer.periodic(const Duration(seconds: 1), (t) {
      if (!mounted) {
        t.cancel();
        return;
      }
      setState(() => _resendIn--);
      if (_resendIn <= 0) t.cancel();
    });
  }

  bool _isEmailValid(String e) {
    final re = RegExp(r'^[\w\.\-]+@[\w\-]+\.[\w\-\.]+$');
    return re.hasMatch(e.trim());
  }

  Future<void> _onSendCode() async {
    final email = emailController.text.trim();
    if (!_isEmailValid(email)) {
      showAuthSnack(context, 'Введите корректный email');
      return;
    }
    setState(() => _sendingCode = true);

    final captchaToken = await showTurnstile(context);
    if (!mounted) return;
    if (captchaToken == null) {
      setState(() => _sendingCode = false);
      showAuthSnack(context, 'Проверка отменена');
      return;
    }

    final result = await authService.sendCode(email, captchaToken: captchaToken);
    if (!mounted) return;
    setState(() => _sendingCode = false);

    if (result.success) {
      setState(() => _codeSent = true);
      _startResendTimer(60);
      showAuthSnack(context, 'Код отправлен на $email');
    } else if (result.retryAfterSeconds != null) {
      // ещё активный код, считаем что юзер уже его получал
      setState(() => _codeSent = true);
      _startResendTimer(result.retryAfterSeconds!);
      showAuthSnack(
        context,
        result.message ?? 'Подождите ${result.retryAfterSeconds} сек',
      );
    } else {
      showAuthSnack(context, result.message ?? 'Не удалось отправить код');
    }
  }

  Future<void> _onRegister() async {
    if (!_codeSent || codeController.text.trim().length != 6) {
      showAuthSnack(context, 'Сначала получите и введите 6-значный код');
      return;
    }
    setState(() => _loading = true);
    final error = await authService.register(
      nameController.text,
      emailController.text,
      passwordController.text,
      codeController.text.trim(),
    );

    if (error == null) {
      final token = await authService.login(
        emailController.text,
        passwordController.text,
      );
      if (!mounted) return;
      if (token == null) {
        setState(() => _loading = false);
        showAuthSnack(context, 'Ошибка входа после регистрации');
        return;
      }

      await tokenStorage.saveToken(token);
      if (!mounted) return;
      context.go('/home');
    } else {
      if (!mounted) return;
      setState(() => _loading = false);
      showAuthSnack(context, error);
    }
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      backgroundColor: AppColors.bg,
      body: AuthBackground(
        child: SafeArea(
          child: SingleChildScrollView(
            padding: const EdgeInsets.fromLTRB(28, 40, 28, 32),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                const BrandRow(),
                const SizedBox(height: 32),
                const Text(
                  'Создать аккаунт',
                  style: TextStyle(
                    fontFamily: 'Manrope',
                    fontSize: 28,
                    fontWeight: FontWeight.w800,
                    letterSpacing: -0.5,
                    color: AppColors.ink,
                    height: 1.15,
                  ),
                ),
                const SizedBox(height: 6),
                const Text(
                  'Получайте лучшие тендеры со всей России',
                  style: TextStyle(
                    fontFamily: 'Manrope',
                    fontSize: 13,
                    fontWeight: FontWeight.w500,
                    color: AppColors.inkDim,
                  ),
                ),
                const SizedBox(height: 28),
                AuthField(
                  controller: nameController,
                  label: 'Имя пользователя',
                  icon: Icons.person_outline_rounded,
                  textInputAction: TextInputAction.next,
                ),
                AuthField(
                  controller: emailController,
                  label: 'Email',
                  icon: Icons.mail_outline_rounded,
                  keyboardType: TextInputType.emailAddress,
                  textInputAction: TextInputAction.next,
                ),
                AuthField(
                  controller: passwordController,
                  label: 'Пароль',
                  icon: Icons.lock_outline_rounded,
                  obscure: true,
                  textInputAction: TextInputAction.next,
                ),
                _CodeRow(
                  controller: codeController,
                  codeSent: _codeSent,
                  sending: _sendingCode,
                  resendIn: _resendIn,
                  onSendCode: _sendingCode ? null : _onSendCode,
                ),
                _TermsRow(
                  accepted: _termsAccepted,
                  onChanged: (v) => setState(() => _termsAccepted = v),
                ),
                const SizedBox(height: 12),
                PrimaryButton(
                  label: 'Зарегистрироваться',
                  loading: _loading,
                  onPressed: _termsAccepted ? _onRegister : null,
                ),
                const SizedBox(height: 28),
                Center(
                  child: Wrap(
                    crossAxisAlignment: WrapCrossAlignment.center,
                    children: [
                      const Text(
                        'Уже есть аккаунт? ',
                        style: TextStyle(
                          fontFamily: 'Manrope',
                          color: AppColors.inkDim,
                          fontSize: 13,
                        ),
                      ),
                      GestureDetector(
                        onTap: () => context.go('/login'),
                        child: const Text(
                          'Войти',
                          style: TextStyle(
                            fontFamily: 'Manrope',
                            color: AppColors.accent,
                            fontWeight: FontWeight.w700,
                            fontSize: 13,
                          ),
                        ),
                      ),
                    ],
                  ),
                ),
              ],
            ),
          ),
        ),
      ),
    );
  }
}

class _CodeRow extends StatelessWidget {
  const _CodeRow({
    required this.controller,
    required this.codeSent,
    required this.sending,
    required this.resendIn,
    required this.onSendCode,
  });

  final TextEditingController controller;
  final bool codeSent;
  final bool sending;
  final int resendIn;
  final VoidCallback? onSendCode;

  @override
  Widget build(BuildContext context) {
    final canSend = !sending && resendIn <= 0;
    final btnLabel = sending
        ? '...'
        : (resendIn > 0 ? '$resendIn с' : (codeSent ? 'Ещё раз' : 'Получить'));

    return Padding(
      padding: const EdgeInsets.only(bottom: 14),
      child: Row(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Expanded(
            child: _CodeField(
              controller: controller,
              enabled: codeSent,
            ),
          ),
          const SizedBox(width: 10),
          SizedBox(
            height: 60,
            child: Material(
              color: canSend
                  ? AppColors.accent
                  : AppColors.surface2,
              borderRadius: BorderRadius.circular(14),
              child: InkWell(
                borderRadius: BorderRadius.circular(14),
                onTap: canSend ? onSendCode : null,
                child: Padding(
                  padding: const EdgeInsets.symmetric(horizontal: 18),
                  child: Center(
                    child: sending
                        ? const SizedBox(
                            width: 18,
                            height: 18,
                            child: CircularProgressIndicator(
                              color: Colors.white,
                              strokeWidth: 2.2,
                            ),
                          )
                        : Text(
                            btnLabel,
                            style: TextStyle(
                              fontFamily: 'Manrope',
                              fontSize: 13,
                              fontWeight: FontWeight.w700,
                              color: canSend
                                  ? Colors.white
                                  : AppColors.inkMute,
                            ),
                          ),
                  ),
                ),
              ),
            ),
          ),
        ],
      ),
    );
  }
}

class _CodeField extends StatefulWidget {
  const _CodeField({required this.controller, required this.enabled});
  final TextEditingController controller;
  final bool enabled;

  @override
  State<_CodeField> createState() => _CodeFieldState();
}

class _CodeFieldState extends State<_CodeField> {
  final _focus = FocusNode();

  @override
  void initState() {
    super.initState();
    _focus.addListener(() => setState(() {}));
  }

  @override
  void dispose() {
    _focus.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final focused = _focus.hasFocus;
    return AnimatedContainer(
      duration: const Duration(milliseconds: 180),
      decoration: BoxDecoration(
        borderRadius: BorderRadius.circular(14),
        boxShadow: focused
            ? [
                BoxShadow(
                  color: AppColors.accent.withValues(alpha: 0.18),
                  blurRadius: 0,
                  spreadRadius: 4,
                ),
              ]
            : const [],
      ),
      child: TextField(
        controller: widget.controller,
        focusNode: _focus,
        enabled: widget.enabled,
        keyboardType: TextInputType.number,
        textInputAction: TextInputAction.done,
        maxLength: 6,
        inputFormatters: [FilteringTextInputFormatter.digitsOnly],
        style: TextStyle(
          color: widget.enabled ? AppColors.ink : AppColors.inkMute,
          fontFamily: 'Manrope',
          fontWeight: FontWeight.w700,
          fontSize: 17,
          letterSpacing: 4,
        ),
        cursorColor: AppColors.accent,
        decoration: InputDecoration(
          counterText: '',
          labelText: 'Код из письма',
          labelStyle: TextStyle(
            fontFamily: 'Manrope',
            color: focused ? AppColors.accent : AppColors.inkMute,
            fontWeight: FontWeight.w500,
            fontSize: 14,
            letterSpacing: 0,
          ),
          floatingLabelStyle: const TextStyle(
            color: AppColors.accent,
            fontFamily: 'Manrope',
            fontWeight: FontWeight.w600,
            fontSize: 12,
            letterSpacing: 0,
          ),
          prefixIcon: Padding(
            padding: const EdgeInsets.only(left: 16, right: 12),
            child: Icon(
              Icons.shield_outlined,
              size: 20,
              color: focused ? AppColors.accent : AppColors.inkMute,
            ),
          ),
          prefixIconConstraints: const BoxConstraints(minWidth: 48),
          filled: true,
          fillColor: focused ? AppColors.surface2 : AppColors.surface,
          contentPadding: const EdgeInsets.symmetric(
            vertical: 18,
            horizontal: 4,
          ),
          border: OutlineInputBorder(
            borderRadius: BorderRadius.circular(14),
            borderSide: const BorderSide(color: AppColors.border, width: 1.5),
          ),
          enabledBorder: OutlineInputBorder(
            borderRadius: BorderRadius.circular(14),
            borderSide: const BorderSide(color: AppColors.border, width: 1.5),
          ),
          focusedBorder: OutlineInputBorder(
            borderRadius: BorderRadius.circular(14),
            borderSide: const BorderSide(color: AppColors.accent, width: 1.5),
          ),
          disabledBorder: OutlineInputBorder(
            borderRadius: BorderRadius.circular(14),
            borderSide: const BorderSide(color: AppColors.border, width: 1.5),
          ),
        ),
      ),
    );
  }
}

class _TermsRow extends StatelessWidget {
  const _TermsRow({required this.accepted, required this.onChanged});

  final bool accepted;
  final ValueChanged<bool> onChanged;

  @override
  Widget build(BuildContext context) {
    return Padding(
      padding: const EdgeInsets.fromLTRB(2, 6, 2, 16),
      child: Row(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          GestureDetector(
            onTap: () => onChanged(!accepted),
            child: AnimatedContainer(
              duration: const Duration(milliseconds: 150),
              width: 20,
              height: 20,
              margin: const EdgeInsets.only(top: 1),
              decoration: BoxDecoration(
                color: accepted ? AppColors.accent : AppColors.surface,
                borderRadius: BorderRadius.circular(6),
                border: Border.all(
                  color: accepted ? AppColors.accent : AppColors.border,
                  width: 1.5,
                ),
              ),
              child: accepted
                  ? const Icon(Icons.check, size: 14, color: Colors.white)
                  : null,
            ),
          ),
          const SizedBox(width: 10),
          Expanded(
            child: RichText(
              text: const TextSpan(
                style: TextStyle(
                  fontFamily: 'Manrope',
                  fontSize: 12,
                  color: AppColors.inkDim,
                  height: 1.45,
                ),
                children: [
                  TextSpan(text: 'Я принимаю '),
                  TextSpan(
                    text: 'Пользовательское соглашение',
                    style: TextStyle(
                      color: AppColors.accent,
                      fontWeight: FontWeight.w600,
                    ),
                  ),
                  TextSpan(text: ' и '),
                  TextSpan(
                    text: 'Политику конфиденциальности',
                    style: TextStyle(
                      color: AppColors.accent,
                      fontWeight: FontWeight.w600,
                    ),
                  ),
                ],
              ),
            ),
          ),
        ],
      ),
    );
  }
}
