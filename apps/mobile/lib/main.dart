import 'package:material_ui/material_ui.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:shared_preferences/shared_preferences.dart';

import 'core/language.dart';
import 'features/tenant/tenant.dart';
import 'core/links.dart';
import 'l10n/strings.dart';

Future<void> main() async {
  WidgetsFlutterBinding.ensureInitialized();
  final preferences = await SharedPreferences.getInstance();
  runApp(
    ProviderScope(
      overrides: [preferencesProvider.overrideWithValue(preferences)],
      child: const CustomerApp(),
    ),
  );
}

final routerProvider = Provider<GoRouter>((ref) {
  final router = GoRouter(
    routes: [
      GoRoute(path: '/', builder: (_, _) => const TenantPage()),
      GoRoute(
        path: '/r/:slug',
        name: 'branches',
        builder: (_, state) => BranchPage(state.pathParameters['slug']!),
      ),
    ],
  );
  final links = ref.watch(linksProvider).listen((uri) {
    final slug = restaurantSlug(uri);
    if (slug != null) {
      router.goNamed('branches', pathParameters: {'slug': slug});
    }
  });
  ref.onDispose(links.cancel);
  ref.onDispose(router.dispose);
  return router;
});

class CustomerApp extends ConsumerWidget {
  const CustomerApp({super.key});
  @override
  Widget build(BuildContext context, WidgetRef ref) {
    ThemeData theme(Brightness brightness) => ThemeData(
      colorScheme: ColorScheme.fromSeed(
        seedColor: const Color(0xff00695c),
        brightness: brightness,
      ),
    );
    return MaterialApp.router(
      debugShowCheckedModeBanner: false,
      routerConfig: ref.watch(routerProvider),
      locale: Locale(ref.watch(languageProvider)),
      supportedLocales: Strings.supportedLocales,
      localizationsDelegates: Strings.localizationsDelegates,
      onGenerateTitle: (context) => Strings.of(context)!.app,
      theme: theme(Brightness.light),
      darkTheme: theme(Brightness.dark),
    );
  }
}
