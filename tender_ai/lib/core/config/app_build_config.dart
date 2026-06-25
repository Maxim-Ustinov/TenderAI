class AppBuildConfig {
  static const store = String.fromEnvironment('STORE', defaultValue: 'rustore');

  static bool get isRuStore => store.toLowerCase() == 'rustore';
}
