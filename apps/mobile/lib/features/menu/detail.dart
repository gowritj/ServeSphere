import 'package:material_ui/material_ui.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:intl/intl.dart';

import '../../l10n/strings.dart';
import '../cart/cart.dart';
import 'models.dart';
import 'repository.dart';

String price(String locale, MenuItem item) => NumberFormat.currency(
  locale: locale,
  name: 'AED',
  decimalDigits: 2,
).format(item.price);

class Detail extends ConsumerStatefulWidget {
  const Detail(this.item, this.selection, {super.key});
  final MenuItem item;
  final Selection selection;
  @override
  ConsumerState<Detail> createState() => _DetailState();
}

class _DetailState extends ConsumerState<Detail> {
  int quantity = 1;
  String notes = '';
  @override
  Widget build(BuildContext context) {
    final s = Strings.of(context)!;
    final item = widget.item;
    final menu = ref.watch(menuProvider(widget.selection));
    final enabled =
        menu.hasValue &&
        !menu.hasError &&
        !menu.isLoading &&
        !menu.requireValue.offline &&
        menu.requireValue.snapshot.items.contains(item) &&
        item.isAvailable;
    return SafeArea(
      child: SingleChildScrollView(
        padding: EdgeInsetsDirectional.fromSTEB(
          20,
          12,
          20,
          20 + MediaQuery.viewInsetsOf(context).bottom,
        ),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            Align(
              alignment: AlignmentDirectional.centerEnd,
              child: IconButton(
                tooltip: s.close,
                onPressed: () => Navigator.pop(context),
                icon: const Icon(Icons.close),
              ),
            ),
            Text(
              item.label(s.localeName),
              style: Theme.of(context).textTheme.headlineSmall,
            ),
            Text(item.description(s.localeName)),
            Text(price(s.localeName, item)),
            const SizedBox(height: 16),
            Text(s.quantity),
            Wrap(
              crossAxisAlignment: WrapCrossAlignment.center,
              spacing: 16,
              children: [
                IconButton(
                  tooltip: s.decrease,
                  onPressed: quantity > 1
                      ? () => setState(() => quantity--)
                      : null,
                  icon: const Icon(Icons.remove_circle_outline),
                ),
                Semantics(
                  liveRegion: true,
                  child: Text(
                    NumberFormat.decimalPattern(s.localeName).format(quantity),
                  ),
                ),
                IconButton(
                  tooltip: s.increase,
                  onPressed: quantity < 50
                      ? () => setState(() => quantity++)
                      : null,
                  icon: const Icon(Icons.add_circle_outline),
                ),
              ],
            ),
            TextField(
              maxLines: 3,
              maxLength: 2000,
              decoration: InputDecoration(
                labelText: s.notes,
                border: const OutlineInputBorder(),
              ),
              onChanged: (value) => notes = value,
            ),
            FilledButton(
              onPressed: enabled
                  ? () {
                      ref.read(cartProvider(widget.selection).notifier).add((
                        item: item,
                        quantity: quantity,
                        notes: notes.trim(),
                      ));
                      Navigator.pop(context);
                      ScaffoldMessenger.of(context)
                          .showSnackBar(SnackBar(content: Text(s.added)));
                    }
                  : null,
              child: Text(s.add),
            ),
          ],
        ),
      ),
    );
  }
}

class CartSheet extends ConsumerWidget {
  const CartSheet(this.selection, {super.key});
  final Selection selection;
  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final s = Strings.of(context)!;
    final lines = ref.watch(cartProvider(selection));
    return SafeArea(
      child: ListView(
        shrinkWrap: true,
        padding: const EdgeInsetsDirectional.all(20),
        children: [
          Text(s.cartTitle, style: Theme.of(context).textTheme.headlineSmall),
          if (lines.isEmpty) Text(s.empty),
          for (final (index, line) in lines.indexed)
            Card(
              child: Padding(
                padding: const EdgeInsetsDirectional.all(12),
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(line.item.label(s.localeName)),
                    Text(
                      '${s.quantity} · ${NumberFormat.decimalPattern(s.localeName).format(line.quantity)}',
                    ),
                    if (line.notes.isNotEmpty) Text(line.notes),
                    TextButton(
                      onPressed: () => ref
                          .read(cartProvider(selection).notifier)
                          .remove(index),
                      child: Text(s.remove),
                    ),
                  ],
                ),
              ),
            ),
          TextButton(
            onPressed: () => Navigator.pop(context),
            child: Text(s.close),
          ),
        ],
      ),
    );
  }
}
