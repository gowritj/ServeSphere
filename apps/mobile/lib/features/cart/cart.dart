import 'dart:convert';

import 'package:decimal/decimal.dart';
import 'package:decimal/intl.dart';
import 'package:dio/dio.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:intl/intl.dart';
import 'package:shared_preferences/shared_preferences.dart';
import 'package:uuid/uuid.dart';

import '../../core/guest.dart';
import '../../core/language.dart';
import '../menu/models.dart';
import '../menu/repository.dart';

typedef CartLine = ({MenuItem item, int quantity, String notes});
String historyKey(String tenant) => '$apiBaseUrl:t:$tenant:orders';
typedef Receipt = ({
  String id,
  num total,
  String status,
  List<Map<String, dynamic>> items,
});

int fils(num price) =>
    (Decimal.parse(price.toString()) * Decimal.fromInt(100)).toBigInt().toInt();
int estimate(List<CartLine> lines) => lines.fold<int>(
  0,
  (sum, line) => sum + fils(line.item.price) * line.quantity,
);
String money(String locale, int amount) => DecimalFormatter(
  NumberFormat.currency(locale: locale, name: 'AED', decimalDigits: 2),
).format(Decimal.fromInt(amount).shift(-2));

Receipt receipt(Map<String, dynamic> json) => (
  id: json['id'] as String,
  total: json['totalAmount'] as num,
  status: json['status'] as String,
  items: (json['items'] as List? ?? []).cast<Map<String, dynamic>>(),
);

class Cart extends Notifier<List<CartLine>> {
  Cart(this.selection);
  final Selection selection;
  late SharedPreferences prefs;
  String get storageKey =>
      '$apiBaseUrl:t:${selection.tenant}:branch:${selection.branch}:cart';
  String? _key;
  bool get attempted => _key != null;
  bool busy = false;
  Future<void> _writes = Future.value();

  @override
  List<CartLine> build() {
    prefs = ref.watch(preferencesProvider);
    final raw = prefs.getString(storageKey);
    if (raw == null) return const [];
    final data = jsonDecode(raw);
    _key = data['key'];
    return [
      for (final line in data['lines'])
        (
          item: MenuItem.fromJson(line['item']),
          quantity: line['quantity'] as int,
          notes: line['notes'] as String,
        ),
    ];
  }

  // Store the attempt and the exact source lines in one ordered write.
  Future<void> _write(List<CartLine> lines, String? key) {
    final raw = jsonEncode({
      'key': key,
      'lines': [
        for (final line in lines)
          {'item': line.item, 'quantity': line.quantity, 'notes': line.notes},
      ],
    });
    final write = _writes.then((_) async {
      if (!await prefs.setString(storageKey, raw)) {
        throw StateError('Cart storage failed');
      }
    });
    _writes = write.catchError((Object _) {});
    return write;
  }

  Future<void> _change(List<CartLine> lines) async {
    if (busy) return;
    final old = state;
    final previous = _key;
    _key = null;
    state = lines;
    try {
      await _write(lines, null);
    } catch (_) {
      if (identical(state, lines)) {
        _key = previous;
        state = old;
      }
      rethrow;
    }
  }

  Future<void> add(CartLine line) => _change([...state, line]);
  Future<void> remove(int index) => _change([...state]..removeAt(index));
  Future<void> edit(int index, {int? quantity, String? notes}) async {
    final old = state[index];
    final line = (
      item: old.item,
      quantity: quantity ?? old.quantity,
      notes: notes ?? old.notes,
    );
    if (line == old || line.quantity < 1 || line.quantity > 50) return;
    await _change([...state]..[index] = line);
  }

  Map<String, dynamic> get body {
    final notes = [
      for (final (i, line) in state.indexed)
        if (line.notes.isNotEmpty)
          '${i + 1}. ${line.item.nameEn}: ${line.notes}',
    ].join('\n');
    return {
      'branchId': selection.branch,
      'items': [
        for (final line in state)
          {'menuItemId': line.item.id, 'quantity': line.quantity},
      ],
      'notes': notes.isEmpty ? null : notes,
    };
  }

  Future<Receipt?> place(Dio api) async {
    if (busy || state.isEmpty) return null;
    busy = true;
    try {
      final payload = body;
      _key ??= const Uuid().v4();
      await _write(state, _key);
      final response = await api.post<Map<String, dynamic>>(
        '/orders',
        data: payload,
        options: Options(headers: {'Idempotency-Key': _key}),
      );
      if (response.statusCode != 201 && response.statusCode != 200) {
        throw const FormatException();
      }
      final result = receipt(response.data!);
      final history = historyKey(selection.tenant);
      if (!await prefs.setStringList(
        history,
        {result.id, ...?prefs.getStringList(history)}.toList(),
      )) {
        throw StateError('History storage failed');
      }
      await _write([], null);
      _key = null;
      state = const [];
      return result;
    } finally {
      busy = false;
    }
  }
}

final cartProvider = NotifierProvider.family<Cart, List<CartLine>, Selection>(
  Cart.new,
);
