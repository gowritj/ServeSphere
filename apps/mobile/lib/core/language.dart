import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:shared_preferences/shared_preferences.dart';

final preferencesProvider = Provider<SharedPreferences>(
  (ref) => throw StateError('Missing preferences'),
);
final languageProvider = NotifierProvider<Language, String>(Language.new);

class Language extends Notifier<String> {
  @override
  String build() => ref.watch(preferencesProvider).getString('language') == 'ar'
      ? 'ar'
      : 'en';
  Future<void> toggle() async {
    state = state == 'ar' ? 'en' : 'ar';
    await ref.read(preferencesProvider).setString('language', state);
  }
}
