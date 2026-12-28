import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../menu/models.dart';
import '../menu/repository.dart';

typedef CartLine = ({MenuItem item, int quantity, String notes});

class Cart extends Notifier<List<CartLine>> {
  @override
  List<CartLine> build() => const [];
  void add(CartLine line) => state = [...state, line];
  void remove(int index) => state = [...state]..removeAt(index);
}

final cartProvider = NotifierProvider.family<Cart, List<CartLine>, Selection>(
  (_) => Cart(),
);
