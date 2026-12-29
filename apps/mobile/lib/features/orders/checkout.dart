import 'package:dio/dio.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:material_ui/material_ui.dart';
import 'package:intl/intl.dart';

import '../../core/guest.dart';
import '../../l10n/strings.dart';
import '../cart/cart.dart';
import '../menu/repository.dart';
import 'tracking.dart';

String problem(Object error, Strings s) {
  if (error is StateError) return s.storageError;
  if (error is! DioException) return s.uncertain;
  final response = error.response;
  if (response?.statusCode == 409) return s.conflict;
  if (response?.statusCode != 400) return s.uncertain;
  final data = response?.data;
  if (data is! Map) return s.invalid;
  final errors = data['errors'];
  if (errors is! Map) return data['detail']?.toString() ?? s.invalid;
  return errors.entries
      .map((entry) {
        final field = entry.key.toString().toLowerCase();
        final message = entry.value is List
            ? (entry.value as List).join(' ')
            : entry.value.toString();
        if (field == 'items' && message.toLowerCase().contains('unavailable')) {
          return s.unavailableCart;
        }
        if (field == 'notes') return s.longNotes;
        if (field == 'branchid') return s.branchError;
        final match = RegExp(r'items\[(\d+)\]').firstMatch(field);
        if (match != null) {
          return s.lineError(int.parse(match[1]!) + 1, message);
        }
        return message;
      })
      .join('\n');
}

class Checkout extends ConsumerStatefulWidget {
  const Checkout(this.selection, {super.key});
  final Selection selection;
  @override
  ConsumerState<Checkout> createState() => _CheckoutState();
}

class _CheckoutState extends ConsumerState<Checkout> {
  bool busy = false;
  Object? failure;
  Receipt? confirmed;
  Future<void> submit() async {
    if (busy) return;
    setState(() {
      busy = true;
      failure = null;
    });
    try {
      final order = await ref
          .read(cartProvider(widget.selection).notifier)
          .place(ref.read(guestProvider(widget.selection.slug)));
      if (!mounted || order == null) return;
      setState(() => confirmed = order);
    } catch (error) {
      if (mounted) setState(() => failure = error);
    } finally {
      if (mounted) setState(() => busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final s = Strings.of(context)!;
    if (confirmed != null) return Tracking(widget.selection, confirmed!);
    final lines = ref.watch(cartProvider(widget.selection));
    final cart = ref.read(cartProvider(widget.selection).notifier);
    final tooLong = (cart.body['notes'] as String?)?.length ?? 0;
    return PopScope(
      canPop: !busy,
      child: Scaffold(
        body: SafeArea(
          child: ListView(
            padding: const EdgeInsetsDirectional.all(20),
            children: [
              Text(
                s.checkout,
                style: Theme.of(context).textTheme.headlineMedium,
              ),
              for (final (i, line) in lines.indexed)
                Card(
                  child: Padding(
                    padding: const EdgeInsetsDirectional.all(16),
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Text(
                          s.lineSummary(
                            i + 1,
                            line.quantity,
                            line.item.label(s.localeName),
                          ),
                          style: Theme.of(context).textTheme.titleMedium,
                        ),
                        if (line.notes.isNotEmpty) Text(line.notes),
                        Text(
                          money(
                            s.localeName,
                            fils(line.item.price) * line.quantity,
                          ),
                        ),
                      ],
                    ),
                  ),
                ),
              Text(
                s.estimated(money(s.localeName, estimate(lines))),
                style: Theme.of(context).textTheme.titleLarge,
              ),
              if (tooLong > 2000 || failure != null)
                Padding(
                  padding: const EdgeInsetsDirectional.symmetric(vertical: 16),
                  child: Semantics(
                    liveRegion: true,
                    child: Text(
                      tooLong > 2000 ? s.longNotes : problem(failure!, s),
                      style: TextStyle(
                        color: Theme.of(context).colorScheme.error,
                      ),
                    ),
                  ),
                ),
              FilledButton(
                onPressed: busy || lines.isEmpty || tooLong > 2000
                    ? null
                    : submit,
                child: Text(
                  busy
                      ? s.placing
                      : failure != null || cart.attempted
                      ? s.retry
                      : s.place,
                ),
              ),
              TextButton(
                onPressed: busy ? null : () => Navigator.pop(context),
                child: Text(s.editCart),
              ),
            ],
          ),
        ),
      ),
    );
  }
}

class CartSheet extends ConsumerWidget {
  const CartSheet(this.selection, {required this.offline, super.key});
  final Selection selection;
  final bool offline;
  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final s = Strings.of(context)!;
    final lines = ref.watch(cartProvider(selection));
    final cart = ref.read(cartProvider(selection).notifier);
    Future<void> change(Future<void> operation) async {
      try {
        await operation;
      } catch (_) {
        if (context.mounted) {
          ScaffoldMessenger.of(context)
              .showSnackBar(SnackBar(content: Text(s.storageError)));
        }
      }
    }

    Future<void> notes(int index) async {
      var value = lines[index].notes;
      final result = await showDialog<String>(
        context: context,
        builder: (ctx) => AlertDialog(
          scrollable: true,
          title: Text(s.notes),
          content: TextFormField(
            initialValue: value,
            maxLength: 2000,
            maxLines: 3,
            decoration: InputDecoration(labelText: s.notes),
            onChanged: (text) => value = text,
          ),
          actions: [
            TextButton(
              onPressed: () => Navigator.pop(ctx),
              child: Text(s.close),
            ),
            FilledButton(
              onPressed: () => Navigator.pop(ctx, value.trim()),
              child: Text(s.save),
            ),
          ],
        ),
      );
      if (result != null) await change(cart.edit(index, notes: result));
    }

    return SafeArea(
      child: ListView(
        shrinkWrap: true,
        padding: const EdgeInsetsDirectional.all(20),
        children: [
          Text(s.cartTitle, style: Theme.of(context).textTheme.headlineSmall),
          if (lines.isEmpty) Text(s.empty),
          if (cart.attempted) Text(s.pendingAttempt),
          for (final (i, line) in lines.indexed)
            Card(
              child: Padding(
                padding: const EdgeInsetsDirectional.all(12),
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(
                      line.item.label(s.localeName),
                      style: Theme.of(context).textTheme.titleMedium,
                    ),
                    Text(
                      money(
                        s.localeName,
                        fils(line.item.price) * line.quantity,
                      ),
                    ),
                    if (line.notes.isNotEmpty) Text(line.notes),
                    Wrap(
                      crossAxisAlignment: WrapCrossAlignment.center,
                      children: [
                        IconButton(
                          tooltip: s.decrease,
                          onPressed: line.quantity > 1
                              ? () => change(
                                  cart.edit(i, quantity: line.quantity - 1),
                                )
                              : null,
                          icon: const Icon(Icons.remove_circle_outline),
                        ),
                        Text(
                          NumberFormat.decimalPattern(s.localeName)
                              .format(line.quantity),
                        ),
                        IconButton(
                          tooltip: s.increase,
                          onPressed: line.quantity < 50
                              ? () => change(
                                  cart.edit(i, quantity: line.quantity + 1),
                                )
                              : null,
                          icon: const Icon(Icons.add_circle_outline),
                        ),
                        TextButton(
                          onPressed: () => notes(i),
                          child: Text(s.notes),
                        ),
                        TextButton(
                          onPressed: () => change(cart.remove(i)),
                          child: Text(s.remove),
                        ),
                      ],
                    ),
                  ],
                ),
              ),
            ),
          if (lines.isNotEmpty) ...[
            Text(
              s.estimated(money(s.localeName, estimate(lines))),
              style: Theme.of(context).textTheme.titleLarge,
            ),
            FilledButton(
              onPressed: offline
                  ? null
                  : () async {
                      await Navigator.push(
                        context,
                        MaterialPageRoute<void>(
                          builder: (_) => Checkout(selection),
                        ),
                      );
                      if (context.mounted &&
                          ref.read(cartProvider(selection)).isEmpty) {
                        Navigator.pop(context);
                      }
                    },
              child: Text(s.checkout),
            ),
          ],
          TextButton(
            onPressed: () => Navigator.pop(context),
            child: Text(s.close),
          ),
        ],
      ),
    );
  }
}
