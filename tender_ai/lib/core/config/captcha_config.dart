/// Cloudflare Turnstile site key. Public — безопасно держать в коде клиента.
/// Можно перекрыть через `--dart-define=TURNSTILE_SITE_KEY=...` для разных сред.
const String kTurnstileSiteKey = String.fromEnvironment(
  'TURNSTILE_SITE_KEY',
  defaultValue: '0x4AAAAAADK7hX_c6JpOj8ZW',
);
