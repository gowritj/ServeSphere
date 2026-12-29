import 'package:flutter_test/flutter_test.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:material_ui/material_ui.dart';
import 'package:dio/dio.dart';
import 'package:servesphere_mobile/core/guest.dart';
import 'package:servesphere_mobile/features/orders/live.dart';
import 'package:servesphere_mobile/features/orders/tracking.dart';
import 'package:servesphere_mobile/l10n/strings.dart';

void main() {
  testWidgets('Disconnected feed polls at ten seconds and stops on disposal', (
    tester,
  ) async {
    int reads = 0;
    final connections = <bool>[];
    final feed = OrderFeed(
      'one',
      () async => null,
      () => reads++,
      connections.add,
    )..start();
    await tester.pump();
    await tester.pump(const Duration(seconds: 9));
    expect(reads, 0);
    expect(connections, isNotEmpty);
    expect(connections, everyElement(false));
    await tester.pump(const Duration(seconds: 1));
    expect(reads, 1);
    await tester.pump(const Duration(seconds: 10));
    expect(reads, 2);
    feed.dispose();
    await tester.pump(const Duration(seconds: 30));
    expect(reads, 2);
  });
  for (final locale in ['en', 'ar']) {
    testWidgets(
      'Tracking at 200% in $locale shows snapshots and current step',
      (tester) async {
        tester.view.physicalSize = const Size(340, 1600);
        tester.view.devicePixelRatio = 1;
        addTearDown(tester.view.reset);

        final api = Dio();
        await tester.pumpWidget(
          ProviderScope(
            overrides: [guestProvider('cafe').overrideWithValue(api)],
            child: MaterialApp(
              locale: Locale(locale),
              localizationsDelegates: Strings.localizationsDelegates,
              supportedLocales: Strings.supportedLocales,
              theme: locale == 'ar' ? ThemeData.dark() : ThemeData.light(),
              builder: (context, child) => MediaQuery(
                data: MediaQuery.of(context)
                    .copyWith(textScaler: const TextScaler.linear(2)),
                child: child!,
              ),
              home: const Tracking(
                (slug: 'cafe', tenant: 't', branch: 'b'),
                (
                  id: 'one',
                  total: 10,
                  status: 'completed',
                  items: [
                    {
                      'nameEn': 'Coffee',
                      'nameAr': 'قهوة',
                      'quantity': 1,
                      'lineTotal': 10,
                    },
                  ],
                ),
              ),
            ),
          ),
        );
        await tester.pumpAndSettle();
        final s = Strings.of(tester.element(find.byType(OrderSteps)))!;
        expect(
          find.textContaining(locale == 'en' ? 'Coffee' : 'قهوة'),
          findsOneWidget,
        );
        expect(find.text(s.completed), findsOneWidget);
        expect(find.text(s.cancelOrder), findsNothing);
        expect(find.byIcon(Icons.check_circle_outline), findsNWidgets(4));
        expect(tester.takeException(), isNull);
        await expectLater(tester, meetsGuideline(androidTapTargetGuideline));
        await expectLater(tester, meetsGuideline(labeledTapTargetGuideline));
      },
    );
  }
  testWidgets('Cancelled path excludes fulfillment steps', (tester) async {
    await tester.pumpWidget(
      const MaterialApp(
        localizationsDelegates: Strings.localizationsDelegates,
        supportedLocales: Strings.supportedLocales,
        home: Scaffold(body: OrderSteps('cancelled')),
      ),
    );
    await tester.pumpAndSettle();
    final s = Strings.of(tester.element(find.byType(OrderSteps)))!;
    expect(find.text(s.cancelled), findsOneWidget);
    expect(find.text(s.ready), findsNothing);
  });
}
