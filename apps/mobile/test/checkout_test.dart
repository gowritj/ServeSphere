import 'dart:async';
import 'dart:convert';

import 'package:dio/dio.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:servesphere_mobile/core/guest.dart';
import 'package:servesphere_mobile/core/language.dart';
import 'package:servesphere_mobile/features/cart/cart.dart';
import 'package:servesphere_mobile/features/menu/models.dart';
import 'package:servesphere_mobile/features/orders/checkout.dart';
import 'package:servesphere_mobile/l10n/strings.dart';
import 'package:shared_preferences/shared_preferences.dart';

const scope = (tenant: 'tenant', branch: 'branch', slug: 'cafe');
const line = (
  item: MenuItem(
    id: 'tea',
    categoryId: 'drinks',
    nameEn: 'Tea',
    nameAr: 'شاي',
    price: 0.29,
    isAvailable: true,
  ),
  quantity: 3,
  notes: 'بدون سكر',
);
void main() {
  late SharedPreferences prefs;
  late ProviderContainer container;
  late Dio api;
  late List<String> keys;
  late List<String> bodies;
  late List<int> codes;
  Completer<void>? gate;
  final provider = cartProvider(scope);
  Cart cart() => container.read(provider.notifier);
  ProviderContainer open() => ProviderContainer(
    overrides: [
      preferencesProvider.overrideWithValue(prefs),
      guestProvider('cafe').overrideWithValue(api),
    ],
  );
  setUp(() async {
    SharedPreferences.setMockInitialValues({});
    prefs = await SharedPreferences.getInstance();
    api = Dio();
    keys = [];
    bodies = [];
    codes = [];
    gate = null;
    container = open();
    api.interceptors.add(
      InterceptorsWrapper(
        onRequest: (request, handler) async {
          expect(request.path, '/orders');
          final key = request.headers['Idempotency-Key'] as String;
          keys.add(key);
          expect(jsonDecode(prefs.getString(cart().storageKey)!)['key'], key);
          bodies.add(jsonEncode(request.data));
          if (gate != null) await gate!.future;
          final code = codes.removeAt(0);
          if (code == 0) {
            handler.reject(
              DioException(
                requestOptions: request,
                type: DioExceptionType.receiveTimeout,
              ),
            );
            return;
          }
          final response = Response<Map<String, dynamic>>(
            requestOptions: request,
            statusCode: code,
            data: code == 400
                ? {
                    'errors': {
                      'items': ['One or more items are unavailable.'],
                    },
                  }
                : {'id': 'server-id', 'status': 'pending', 'totalAmount': 9.75},
          );
          if (code >= 400) {
            handler.reject(
              DioException.badResponse(
                statusCode: code,
                requestOptions: request,
                response: response,
              ),
            );
            return;
          }
          handler.resolve(response);
        },
      ),
    );
    await cart().add(line);
  });
  tearDown(() {
    container.dispose();
    api.close();
  });
  test(
    'integer fils and persisted lines are scoped to tenant and branch',
    () async {
      expect(estimate(container.read(provider)), 87);
      await cart().edit(0, quantity: 4, notes: 'Mint');
      container.dispose();
      container = open();
      expect(container.read(provider).single.quantity, 4);
      expect(container.read(provider).single.notes, 'Mint');
      expect(
        container.read(
          cartProvider((tenant: 'b', branch: 'branch', slug: 'cafe')),
        ),
        isEmpty,
      );
      expect(
        container.read(
          cartProvider((tenant: 'tenant', branch: 'b', slug: 'cafe')),
        ),
        isEmpty,
      );
      await cart().remove(0);
      container.dispose();
      container = open();
      expect(container.read(provider), isEmpty);
    },
  );
  test(
    'timeout, restart and 503 reuse the exact request until a 200 replay',
    () async {
      codes = [0, 503, 200, 201];
      await expectLater(cart().place(api), throwsA(isA<DioException>()));
      container.dispose();
      container = open();
      await expectLater(cart().place(api), throwsA(isA<DioException>()));
      final receipt = await cart().place(api);
      expect(receipt!.total, 9.75);
      expect(keys.toSet(), hasLength(1));
      expect(keys.first, matches(RegExp(r'^[a-f0-9-]{36}$')));
      expect(bodies.toSet(), hasLength(1));
      expect(bodies.first, contains('بدون سكر'));
      expect(container.read(provider), isEmpty);
      await cart().add(line);
      await cart().place(api);
      expect(keys.last, isNot(keys.first));
    },
  );
  test(
    '409 keeps key for unchanged cart and rotates on quantity or notes edits',
    () async {
      codes = [409, 409, 409, 201];
      for (final quantity in [3, 3, 4]) {
        await cart().edit(0, quantity: quantity);
        await expectLater(cart().place(api), throwsA(isA<DioException>()));
        expect(container.read(provider), isNotEmpty);
      }
      await cart().edit(0, notes: 'hot');
      await cart().place(api);
      expect(keys[0], keys[1]);
      expect(keys[2], isNot(keys[1]));
      expect(keys[3], isNot(keys[2]));
    },
  );
  Future<void> mount(WidgetTester tester) async {
    // Restore the saved cart inside the widget test's simulated event loop.
    container.dispose();
    container = open();
    await tester.pumpWidget(
      UncontrolledProviderScope(
        container: container,
        child: MaterialApp(
          localizationsDelegates: Strings.localizationsDelegates,
          supportedLocales: Strings.supportedLocales,
          home: const Checkout(scope),
        ),
      ),
    );
    await tester.pumpAndSettle();
  }

  testWidgets(
    'rapid double tap posts once, disables submit and shows the server total',
    (tester) async {
      codes = [201];
      gate = Completer<void>();
      await mount(tester);
      await tester.tap(find.text('Place order'));
      await tester.tap(find.text('Place order'));
      await tester.pump(const Duration(milliseconds: 50));
      expect(
        tester.widget<FilledButton>(find.byType(FilledButton)).onPressed,
        isNull,
      );
      await tester.pumpAndSettle();
      expect(keys, hasLength(1));
      gate!.complete();
      await tester.pumpAndSettle();
      expect(find.textContaining('9.75'), findsOneWidget);
      expect(find.textContaining('0.87'), findsNothing);
      expect(container.read(provider), isEmpty);
    },
  );
  testWidgets('400 and 409 explain the failure and allow cart correction', (
    tester,
  ) async {
    codes = [400, 409];
    await mount(tester);
    await tester.tap(find.text('Place order'));
    await tester.pumpAndSettle();
    expect(find.textContaining('unavailable'), findsOneWidget);
    expect(find.text('Edit cart'), findsOneWidget);
    await tester.tap(find.text('Try again'));
    await tester.pumpAndSettle();
    expect(find.textContaining('conflicts'), findsOneWidget);
    expect(keys.first, keys.last);
    expect(container.read(provider), [line]);
  });
}
