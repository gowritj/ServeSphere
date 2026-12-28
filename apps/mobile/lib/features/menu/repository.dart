import 'dart:convert';

import 'package:dio/dio.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../core/guest.dart';
import '../../core/language.dart';
import 'models.dart';

typedef Selection = ({String slug, String tenant, String branch});
typedef Directory = ({List<Branch> branches, String tenant, bool offline});
typedef MenuResult = ({MenuSnapshot snapshot, bool offline});

bool unreachable(DioException e) {
  final cause = e.error;
  if (cause is DioException) return unreachable(cause);
  return switch (e.type) {
    DioExceptionType.connectionError ||
    DioExceptionType.connectionTimeout ||
    DioExceptionType.sendTimeout ||
    DioExceptionType.receiveTimeout => true,
    _ => false,
  };
}

final branchesProvider = FutureProvider.autoDispose.family<Directory, String>((
  ref,
  slug,
) async {
  final prefs = ref.watch(preferencesProvider);
  final api = ref.watch(guestProvider(slug));
  final origin = api.options.baseUrl;
  final session = ref.watch(secureProvider);
  final key = guestKey(origin, slug);
  // The JWT is decoded solely to partition offline data. The API authorizes reads.
  Future<String> tenant() async {
    final token = await session.read(key: key);
    if (token == null) throw const FormatException();
    final payload = utf8.decode(
      base64Url.decode(base64Url.normalize(token.split('.')[1])),
    );
    return jsonDecode(payload)['tenant_id'] as String;
  }

  String cacheKey(String id) => '$origin:t:$id:branches';
  List<Branch> parse(List<dynamic> rows) =>
      rows.map((r) => Branch.fromJson(r)).toList();
  try {
    final response = await api.get<List<dynamic>>(
      '/branches',
      options: Options(extra: {'enter': true}),
    );
    final id = await tenant();
    final branches = parse(response.data!);
    await prefs.setString(cacheKey(id), jsonEncode(branches));
    return (branches: branches, tenant: id, offline: false);
  } on DioException catch (error) {
    if (!unreachable(error)) rethrow;
    final id = await tenant();
    final raw = prefs.getString(cacheKey(id));
    if (raw == null) rethrow;
    return (branches: parse(jsonDecode(raw)), tenant: id, offline: true);
  }
}, retry: (_, _) => null);

final menuProvider = FutureProvider.autoDispose.family<MenuResult, Selection>((
  ref,
  selection,
) async {
  final prefs = ref.watch(preferencesProvider);
  final api = ref.watch(guestProvider(selection.slug));
  final branch = selection.branch;
  final key =
      '${api.options.baseUrl}:t:${selection.tenant}:branch:$branch:menu';
  try {
    final categories = await api.get<List<dynamic>>(
      '/menu/categories',
      queryParameters: {'branchId': branch},
    );
    final active = categories.data!
        .map((r) => Category.fromJson(r))
        .where((c) => c.isActive)
        .toList();
    final ids = active.map((c) => c.id).toSet();
    final items = <MenuItem>[];
    for (var page = 1; ; page++) {
      final response = await api.get<Map<String, dynamic>>(
        '/menu/items',
        queryParameters: {'branchId': branch, 'page': page, 'pageSize': 100},
      );
      final data = response.data!;
      final rows = data['items'] as List;
      for (final row in rows) {
        if (ids.contains(row['categoryId'])) {
          items.add(MenuItem.fromJson(row));
        }
      }
      if (rows.isEmpty || page * 100 >= data['totalCount']) break;
    }
    final snapshot = MenuSnapshot(categories: active, items: items);
    await prefs.setString(key, jsonEncode(snapshot));
    return (snapshot: snapshot, offline: false);
  } on DioException catch (error) {
    final raw = prefs.getString(key);
    if (raw == null || !unreachable(error)) rethrow;
    return (snapshot: MenuSnapshot.fromJson(jsonDecode(raw)), offline: true);
  }
}, retry: (_, _) => null);
