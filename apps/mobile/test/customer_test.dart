import 'dart:convert';

import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:servesphere_mobile/core/links.dart';
import 'package:servesphere_mobile/features/menu/repository.dart';
import 'package:dio/dio.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:servesphere_mobile/core/guest.dart';
import 'package:servesphere_mobile/core/language.dart';
import 'package:servesphere_mobile/features/menu/models.dart';
import 'package:servesphere_mobile/main.dart';
import 'package:shared_preferences/shared_preferences.dart';

String mockGuest(Dio api, List<String> paths) {
  FlutterSecureStorage.setMockInitialValues({});
  final token =
      'a.${base64Url.encode(utf8.encode(jsonEncode({'tenant_id': 'tenant-a'})))}.b';
  final issuer = Dio(BaseOptions(baseUrl: apiBaseUrl));
  addTearDown(issuer.close);
  issuer.interceptors.add(
    InterceptorsWrapper(
      onRequest: (request, handler) {
        expect(request.method, 'POST');
        expect(request.data, {'tenantSlug': 'cafe'});
        paths.add(request.path);
        handler.resolve(
          Response(
            requestOptions: request,
            data: {'accessToken': token},
            statusCode: 200,
          ),
        );
      },
    ),
  );
  attachGuest(api, issuer, 'cafe', const FlutterSecureStorage());
  return token;
}

void main() {
  test('accepts restaurant links only on the intended origins', () {
    expect(restaurantSlug(Uri.parse('servesphere://r/Cafe')), 'cafe');
    expect(
      restaurantSlug(Uri.parse('https://orders.example.com/r/cafe')),
      'cafe',
    );
    expect(restaurantSlug(Uri.parse('https://other.example/r/cafe')), isNull);
    expect(restaurantSlug(Uri.parse('servesphere://r/a%2Fb')), isNull);
  });
  testWidgets(
    'guest link selects one branch, filters tabs and adds notes and quantity',
    (tester) async {
      SharedPreferences.setMockInitialValues({});
      final prefs = await SharedPreferences.getInstance();
      final api = Dio(BaseOptions(baseUrl: apiBaseUrl));
      addTearDown(api.close);
      final paths = <String>[];
      final token = mockGuest(api, paths);
      var offline = false;
      api.interceptors.add(
        InterceptorsWrapper(
          onRequest: (request, handler) async {
            paths.add(request.path);
            expect(
              await const FlutterSecureStorage().read(
                key: guestKey(apiBaseUrl, 'cafe'),
              ),
              token,
            );
            expect(request.headers['Authorization'], 'Bearer $token');
            if (offline) {
              handler.reject(
                DioException(
                  requestOptions: request,
                  type: DioExceptionType.connectionError,
                ),
              );
              return;
            }
            final Object data = switch (request.path) {
              '/branches' => [
                {'id': 'b', 'name': 'Dubai'},
              ],
              '/menu/categories' => [
                {
                  'id': 'c',
                  'nameEn': 'Drinks',
                  'nameAr': 'مشروبات',
                  'isActive': true,
                },
                {
                  'id': 'd',
                  'nameEn': 'Desserts',
                  'nameAr': 'حلويات',
                  'isActive': true,
                },
              ],
              '/menu/items' => {
                'totalCount': 2,
                'items': [
                  {
                    'id': 'tea',
                    'categoryId': 'c',
                    'nameEn': 'Tea',
                    'nameAr': 'شاي',
                    'descriptionEn': 'Mint tea',
                    'price': 5,
                    'isAvailable': true,
                  },
                  {
                    'id': 'cake',
                    'categoryId': 'd',
                    'nameEn': 'Cake',
                    'nameAr': 'كيك',
                    'price': 10,
                    'isAvailable': false,
                  },
                ],
              },
              _ => throw StateError(request.path),
            };
            handler.resolve(
              Response(requestOptions: request, data: data, statusCode: 200),
            );
          },
        ),
      );
      await tester.pumpWidget(
        ProviderScope(
          overrides: [
            preferencesProvider.overrideWithValue(prefs),
            guestProvider('cafe').overrideWithValue(api),
            linksProvider.overrideWithValue(
              Stream.value(Uri.parse('servesphere://r/cafe')),
            ),
          ],
          child: const CustomerApp(),
        ),
      );
      await tester.pumpAndSettle();
      expect(paths, [
        '/auth/guest',
        '/branches',
        '/menu/categories',
        '/menu/items',
      ]);
      expect(find.text('Mint tea'), findsOneWidget);
      await tester.tap(find.text('Desserts'));
      await tester.pumpAndSettle();
      expect(find.text('Unavailable'), findsOneWidget);
      await tester.tap(find.text('Drinks'));
      await tester.pumpAndSettle();
      await tester.tap(find.text('Tea'));
      await tester.pumpAndSettle();
      await tester.tap(find.byTooltip('Increase quantity'));
      await tester.enterText(find.byType(TextField), 'No sugar');
      await tester.ensureVisible(find.text('Add to cart'));
      await tester.tap(find.text('Add to cart'));
      await tester.pumpAndSettle();
      await tester.tap(find.text('Cart (2)'));
      await tester.pumpAndSettle();
      expect(find.text('No sugar'), findsOneWidget);
      await tester.tap(find.text('Close'));
      await tester.pumpAndSettle();
      offline = true;
      await tester.drag(find.byType(ListView).first, const Offset(0, 450));
      await tester.pumpAndSettle();
      expect(find.textContaining('Offline'), findsOneWidget);
      expect(find.text('Tea'), findsOneWidget);
      final container = ProviderScope.containerOf(
        tester.element(find.byType(CustomerApp)),
      );
      final rejected = expectLater(
        container.read(
          menuProvider((slug: 'cafe', tenant: 'tenant-a', branch: 'other'))
              .future,
        ),
        throwsA(isA<DioException>()),
      );
      await tester.pumpAndSettle();
      await rejected;
      expect(
        prefs.getKeys().any((key) => prefs.get(key).toString().contains(token)),
        isFalse,
      );
    },
  );

  test('uses the alternate menu name if the requested language is blank', () {
    final item = MenuItem.fromJson({
      'id': '1',
      'categoryId': 'c',
      'descriptionAr': 'قهوة بالهيل',
      'descriptionEn': ' ',
      'nameEn': 'Coffee',
      'nameAr': 'قهوة',
      'price': 12.5,
      'isAvailable': true,
    });
    expect(item.label('ar'), 'قهوة');
    expect(item.description('en'), 'قهوة بالهيل');
    expect(item.copyWith(nameAr: ' ').label('ar'), 'Coffee');
    expect(item.copyWith(nameEn: '').label('en'), 'قهوة');
    expect(MenuItem.fromJson(item.toJson()), item);
  });

  for (final fails in [false, true]) {
    test(
      fails
          ? 'stops after a second 401'
          : 'concurrent 401s share a replacement guest token',
      () async {
        final api = Dio(BaseOptions(baseUrl: 'https://api.example.invalid'));
        addTearDown(api.close);
        var issued = 0;
        final sent = <String>[];
        api.interceptors.add(
          GuestInterceptor(
            api,
            read: () async => 'old',
            issue: () async {
              issued++;
              await Future<void>.delayed(const Duration(milliseconds: 10));
              return 'new';
            },
          ),
        );
        api.interceptors.add(
          InterceptorsWrapper(
            onRequest: (options, handler) {
              final token = options.headers['Authorization'] as String;
              sent.add(token);
              if (token == 'Bearer old' || fails) {
                handler.reject(
                  DioException(
                    requestOptions: options,
                    response: Response(
                      requestOptions: options,
                      statusCode: 401,
                    ),
                  ),
                  true,
                );
              } else {
                handler.resolve(
                  Response(
                    requestOptions: options,
                    statusCode: 200,
                    data: 'ok',
                  ),
                );
              }
            },
          ),
        );
        if (fails) {
          await expectLater(
            api.get<String>('/branches'),
            throwsA(isA<DioException>()),
          );
          expect(sent, ['Bearer old', 'Bearer new']);
        } else {
          final results = await Future.wait([
            api.get<String>('/branches'),
            api.get<String>('/menu/items'),
          ]);
          expect(results.map((r) => r.data), ['ok', 'ok']);
          expect(sent, [
            'Bearer old',
            'Bearer old',
            'Bearer new',
            'Bearer new',
          ]);
        }
        expect(issued, 1);
      },
    );
  }

  testWidgets(
    'persists Arabic and browses the selected branch at 200% text scale',
    (tester) async {
      SharedPreferences.setMockInitialValues({});
      final prefs = await SharedPreferences.getInstance();
      tester.platformDispatcher.textScaleFactorTestValue = 2;
      addTearDown(tester.platformDispatcher.clearTextScaleFactorTestValue);
      await tester.binding.setSurfaceSize(const Size(360, 800));
      addTearDown(() => tester.binding.setSurfaceSize(null));
      final api = Dio(BaseOptions(baseUrl: apiBaseUrl));
      addTearDown(api.close);
      final paths = <String>[];
      final token = mockGuest(api, paths);

      api.interceptors.add(
        InterceptorsWrapper(
          onRequest: (request, handler) {
            paths.add(request.path);
            expect(request.headers['Authorization'], 'Bearer $token');
            if (request.path.startsWith('/menu/')) {
              expect(request.queryParameters['branchId'], 'b');
            }
            final Object data = switch (request.path) {
              '/branches' => [
                {'id': 'b', 'name': 'دبي'},
                {'id': 'other', 'name': 'العين'},
              ],
              '/menu/categories' => [
                {
                  'id': 'c',
                  'isActive': true,
                  'nameEn': 'Drinks',
                  'nameAr': 'مشروبات',
                },
              ],
              '/menu/items' => {
                'totalCount': 1,
                'items': [
                  {
                    'id': 'i',
                    'nameEn': 'Tea',
                    'nameAr': 'شاي',
                    'categoryId': 'c',
                    'isAvailable': true,
                    'price': 5,
                  },
                ],
              },
              _ => throw StateError(request.path),
            };
            handler.resolve(
              Response(requestOptions: request, data: data, statusCode: 200),
            );
          },
        ),
      );
      await tester.pumpWidget(
        ProviderScope(
          overrides: [
            preferencesProvider.overrideWithValue(prefs),
            guestProvider('cafe').overrideWithValue(api),
            linksProvider.overrideWithValue(const Stream.empty()),
          ],
          child: const CustomerApp(),
        ),
      );
      await tester.pumpAndSettle();
      await tester.tap(find.text('العربية'));
      await tester.pumpAndSettle();
      expect(prefs.getString('language'), 'ar');
      expect(
        Directionality.of(tester.element(find.byType(TextField))),
        TextDirection.rtl,
      );
      await tester.enterText(find.byType(TextField), 'cafe');
      await tester.ensureVisible(find.byType(FilledButton));
      await tester.tap(find.byType(FilledButton));
      await tester.pumpAndSettle();
      await tester.tap(find.text('دبي'));
      await tester.pumpAndSettle();
      expect(find.text('شاي'), findsOneWidget);
      expect(paths, [
        '/auth/guest',
        '/branches',
        '/menu/categories',
        '/menu/items',
      ]);
      expect(tester.takeException(), isNull);
    },
  );
}
