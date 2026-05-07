import 'dart:async';
import 'package:flutter/material.dart';
import 'package:flutter_inappwebview/flutter_inappwebview.dart';
import 'package:tender_ai/core/config/captcha_config.dart';

/// Показывает Cloudflare Turnstile в модалке.
/// Если challenge не нужен (invisible mode + хороший score) — токен возвращается за миллисекунды,
/// модалка закроется почти мгновенно. Если Cloudflare решит показать вызов — юзер увидит виджет.
///
/// Возвращает токен или null если юзер закрыл / был сбой.
Future<String?> showTurnstile(BuildContext context) {
  return showDialog<String>(
    context: context,
    barrierDismissible: false,
    barrierColor: Colors.black.withValues(alpha: 0.7),
    builder: (ctx) => const _TurnstileDialog(),
  );
}

class _TurnstileDialog extends StatefulWidget {
  const _TurnstileDialog();

  @override
  State<_TurnstileDialog> createState() => _TurnstileDialogState();
}

class _TurnstileDialogState extends State<_TurnstileDialog> {
  bool _showWebView = false; // показываем UI только если challenge виден
  Timer? _revealTimer;

  static const _bg = Color(0xFF1F1F1F);
  static const _surface = Color(0xFF262626);
  static const _ink = Color(0xFFF5F5F7);
  static const _inkDim = Color(0xFF9A9A9F);

  String _html() => '''
<!DOCTYPE html>
<html>
<head>
<meta charset="UTF-8">
<meta name="viewport" content="width=device-width, initial-scale=1.0">
<style>
  html, body { margin: 0; padding: 0; background: #1F1F1F; color: #F5F5F7;
    font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', sans-serif; }
  body { display: flex; align-items: center; justify-content: center;
    min-height: 100vh; }
  .wrap { text-align: center; padding: 16px; }
</style>
</head>
<body>
  <div class="wrap">
    <div id="captcha"></div>
  </div>
  <script src="https://challenges.cloudflare.com/turnstile/v0/api.js?onload=onCaptchaLoad"
          async defer></script>
  <script>
    function onCaptchaLoad() {
      turnstile.render('#captcha', {
        sitekey: '$kTurnstileSiteKey',
        size: 'flexible',
        theme: 'dark',
        callback: function (token) {
          window.flutter_inappwebview.callHandler('onSuccess', token);
        },
        'error-callback': function (err) {
          window.flutter_inappwebview.callHandler('onError', err || 'unknown');
        },
        'expired-callback': function () {
          window.flutter_inappwebview.callHandler('onError', 'expired');
        },
      });
    }
  </script>
</body>
</html>
''';

  @override
  void initState() {
    super.initState();
    // Если за 700мс токен не пришёл — challenge виден, показываем dialog
    _revealTimer = Timer(const Duration(milliseconds: 700), () {
      if (mounted) setState(() => _showWebView = true);
    });
  }

  @override
  void dispose() {
    _revealTimer?.cancel();
    super.dispose();
  }

  void _close([String? token]) {
    _revealTimer?.cancel();
    if (mounted) Navigator.of(context).pop(token);
  }

  @override
  Widget build(BuildContext context) {
    final web = InAppWebView(
      initialData: InAppWebViewInitialData(
        data: _html(),
        baseUrl: WebUri('https://localhost'),
      ),
      initialSettings: InAppWebViewSettings(
        transparentBackground: true,
        javaScriptEnabled: true,
      ),
      onWebViewCreated: (controller) {
        controller.addJavaScriptHandler(
          handlerName: 'onSuccess',
          callback: (args) {
            final token = args.isNotEmpty ? args[0]?.toString() : null;
            _close(token);
          },
        );
        controller.addJavaScriptHandler(
          handlerName: 'onError',
          callback: (args) {
            _close(null);
          },
        );
      },
    );

    return Dialog(
      backgroundColor: Colors.transparent,
      insetPadding: const EdgeInsets.all(24),
      child: AnimatedOpacity(
        duration: const Duration(milliseconds: 200),
        opacity: _showWebView ? 1 : 0,
        child: Container(
          decoration: BoxDecoration(
            color: _bg,
            borderRadius: BorderRadius.circular(16),
            border: Border.all(color: const Color(0xFF333333)),
          ),
          padding: const EdgeInsets.all(16),
          child: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              const Text(
                'Подтвердите, что вы не робот',
                style: TextStyle(
                  fontFamily: 'Manrope',
                  color: _ink,
                  fontSize: 15,
                  fontWeight: FontWeight.w700,
                ),
              ),
              const SizedBox(height: 12),
              SizedBox(
                height: 200,
                child: ClipRRect(
                  borderRadius: BorderRadius.circular(10),
                  child: ColoredBox(color: _surface, child: web),
                ),
              ),
              const SizedBox(height: 8),
              TextButton(
                onPressed: () => _close(null),
                child: const Text(
                  'Отмена',
                  style: TextStyle(
                    fontFamily: 'Manrope',
                    color: _inkDim,
                    fontWeight: FontWeight.w600,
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
