import 'package:dio/dio.dart';
import 'package:flutter/foundation.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';

const apiBaseUrl = String.fromEnvironment(
  'API_URL',
  defaultValue: 'http://10.0.2.2:5115',
);

final secureProvider = Provider((ref) => const FlutterSecureStorage());
String guestKey(String origin, String slug) =>
    'guest:${Uri.parse(origin).origin}:${Uri.encodeComponent(slug)}';

final guestProvider = Provider.autoDispose.family<Dio, String>((ref, slug) {
  final origin = Uri.parse(apiBaseUrl);
  if (origin.scheme != 'https' &&
      !(kDebugMode &&
          defaultTargetPlatform == TargetPlatform.android &&
          origin.scheme == 'http' &&
          origin.host == '10.0.2.2')) {
    throw StateError('Configure an HTTPS API_URL');
  }
  Dio transport() => Dio(
    BaseOptions(
      baseUrl: apiBaseUrl,
      followRedirects: false,
      connectTimeout: const Duration(seconds: 8),
      receiveTimeout: const Duration(seconds: 15),
    ),
  );
  final api = transport();
  final issuer = transport();
  attachGuest(api, issuer, slug, ref.watch(secureProvider));
  ref.onDispose(() {
    api.close(force: true);
    issuer.close(force: true);
  });
  return api;
});

void attachGuest(Dio api, Dio issuer, String slug, FlutterSecureStorage store) {
  final key = guestKey(api.options.baseUrl, slug);
  api.interceptors.add(
    GuestInterceptor(
      api,
      read: () => store.read(key: key),
      issue: () async {
        final response = await issuer.post<Map<String, dynamic>>(
          '/auth/guest',
          data: {'tenantSlug': slug},
        );
        final token = response.data!['accessToken'] as String;
        if (token.isEmpty) throw const FormatException();
        await store.write(key: key, value: token);
        return token;
      },
    ),
  );
}

class GuestInterceptor extends Interceptor {
  GuestInterceptor(this.api, {required this.read, required this.issue});
  final Dio api;
  final Future<String?> Function() read;
  final Future<String> Function() issue;
  Future<String>? _pending;
  String? _token;

  Future<String> _get({bool renew = false}) => _pending ??=
      Future(() async {
        if (!renew) _token ??= await read();
        if (renew || _token == null) _token = await issue();
        return _token!;
      }).whenComplete(() {
        _pending = null;
      });

  @override
  void onRequest(
    RequestOptions options,
    RequestInterceptorHandler handler,
  ) async {
    if (options.uri.origin != Uri.parse(api.options.baseUrl).origin) {
      handler.reject(DioException(requestOptions: options));
      return;
    }
    try {
      final renew =
          options.extra['enter'] == true && options.extra['guestRetry'] != true;
      options.headers['Authorization'] = 'Bearer ${await _get(renew: renew)}';
      handler.next(options);
    } catch (error) {
      handler.reject(DioException(requestOptions: options, error: error));
    }
  }

  @override
  void onError(DioException err, ErrorInterceptorHandler handler) async {
    final request = err.requestOptions;
    if (err.response?.statusCode != 401 ||
        request.extra['guestRetry'] == true) {
      handler.next(err);
      return;
    }
    try {
      // Guest tokens have no refresh token. Share one replacement across racing 401s.
      if (request.headers['Authorization'] == 'Bearer $_token') {
        await _get(renew: true);
      }
      final retry = request.copyWith(
        extra: {...request.extra, 'guestRetry': true},
      );
      handler.resolve(await api.fetch<dynamic>(retry));
    } on DioException catch (error) {
      handler.next(error);
    } catch (error) {
      handler.reject(DioException(requestOptions: request, error: error));
    }
  }
}
