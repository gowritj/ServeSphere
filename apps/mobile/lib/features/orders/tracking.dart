import 'package:dio/dio.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/guest.dart';
import '../../core/language.dart';
import '../../core/page.dart';
import '../../l10n/strings.dart';
import '../cart/cart.dart';
import '../menu/models.dart';
import '../menu/repository.dart';
import 'live.dart';

Future<Receipt> fetchOrder(Dio api, String id) async =>
    receipt((await api.get<Map<String, dynamic>>('/orders/$id')).data!);

class OrderHistory extends ConsumerWidget {
  const OrderHistory(this.selection, {super.key});
  final Selection selection;
  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final s = Strings.of(context)!;
    final ids =
        ref
            .watch(preferencesProvider)
            .getStringList(historyKey(selection.tenant)) ??
        [];
    return PageFrame(s.history, [
      if (ids.isEmpty) Text(s.noHistory),
      for (final id in ids) _Entry(selection, id, key: ValueKey(id)),
    ]);
  }
}

class _Entry extends ConsumerStatefulWidget {
  const _Entry(this.selection, this.id, {super.key});
  final Selection selection;
  final String id;
  @override
  ConsumerState<_Entry> createState() => _EntryState();
}

class _EntryState extends ConsumerState<_Entry> {
  late Future<Receipt> data = load();
  Future<Receipt> load() =>
      fetchOrder(ref.read(guestProvider(widget.selection.slug)), widget.id);
  void refresh() => setState(() => data = load());
  @override
  Widget build(BuildContext context) {
    ref.watch(guestProvider(widget.selection.slug));
    final s = Strings.of(context)!;
    return FutureBuilder(
      future: data,
      builder: (context, snap) {
        final order = snap.data;
        return Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            Text(s.orderNumber(widget.id)),
            if (snap.hasError) ...[
              Text(s.trackingError),
              TextButton(onPressed: refresh, child: Text(s.retry)),
            ] else if (order == null)
              const LinearProgressIndicator()
            else
              OutlinedButton(
                onPressed: () async {
                  await Navigator.push(
                    context,
                    MaterialPageRoute(
                      builder: (_) =>
                          Tracking(widget.selection, order, history: true),
                    ),
                  );
                  if (mounted) refresh();
                },
                child: Text(
                  '${steps(s)[order.status] ?? s.unknown} · ${money(s.localeName, fils(order.total))}',
                ),
              ),
            const Divider(),
          ],
        );
      },
    );
  }
}

Map<String, String> steps(Strings s) => {
  'pending': s.pending,
  'confirmed': s.confirmed,
  'preparing': s.preparing,
  'ready': s.ready,
  'completed': s.completed,
  'cancelled': s.cancelled,
};

class OrderSteps extends StatelessWidget {
  const OrderSteps(this.status, {super.key});
  final String status;
  @override
  Widget build(BuildContext context) {
    final s = Strings.of(context)!;
    final labels = steps(s);
    final path = status == 'cancelled'
        ? ['pending', 'cancelled']
        : labels.keys.take(5).toList();
    return Column(
      children: [
        for (final (i, key) in path.indexed)
          Padding(
            padding: const EdgeInsetsDirectional.symmetric(vertical: 6),
            child: Row(
              children: [
                Icon(
                  key == status
                      ? Icons.radio_button_checked
                      : i < path.indexOf(status)
                      ? Icons.check_circle_outline
                      : Icons.radio_button_unchecked,
                ),
                const SizedBox(width: 12),
                Expanded(
                  child: Semantics(
                    liveRegion: key == status,
                    selected: key == status,
                    label: key == status ? s.currentStep : null,
                    child: Text(
                      labels[key]!,
                      style: key == status
                          ? const TextStyle(fontWeight: FontWeight.bold)
                          : null,
                    ),
                  ),
                ),
              ],
            ),
          ),
        if (!labels.containsKey(status)) Text(s.unknown),
      ],
    );
  }
}

class Tracking extends ConsumerStatefulWidget {
  const Tracking(this.selection, this.order, {super.key, this.history = false});
  final Selection selection;
  final Receipt order;
  final bool history;
  @override
  ConsumerState<Tracking> createState() => _TrackingState();
}

class _TrackingState extends ConsumerState<Tracking> {
  late Receipt order = widget.order;
  OrderFeed? feed;
  bool loading = false, failed = false, online = false, queued = false;
  bool get terminal =>
      order.status == 'completed' || order.status == 'cancelled';
  @override
  void initState() {
    super.initState();
    final store = ref.read(secureProvider);
    if (!terminal) {
      feed = OrderFeed(
        order.id,
        () => store.read(key: guestKey(apiBaseUrl, widget.selection.slug)),
        reload,
        (value) => setState(() => online = value),
      )..start();
    }
  }

  @override
  void dispose() {
    feed?.dispose();
    super.dispose();
  }

  Future<void> reload({bool cancel = false}) async {
    if (loading) {
      queued = true;
      return;
    }
    setState(() => loading = true);
    try {
      final api = ref.read(guestProvider(widget.selection.slug));
      order = cancel
          ? receipt(
              (await api.patch<Map<String, dynamic>>(
                '/orders/${order.id}/status',
                data: {'status': 'cancelled'},
              )).data!,
            )
          : await fetchOrder(api, order.id);
      if (terminal) feed?.dispose();
      failed = false;
    } catch (_) {
      failed = true;
      if (cancel) queued = true;
    } finally {
      if (mounted) {
        setState(() => loading = false);
        if (queued && !terminal) {
          queued = false;
          reload();
        }
      }
    }
  }

  @override
  Widget build(BuildContext context) {
    ref.watch(guestProvider(widget.selection.slug));
    final s = Strings.of(context)!;
    return PageFrame(widget.history ? s.trackingTitle : s.placed, [
      Text(s.orderNumber(order.id)),
      const SizedBox(height: 16),
      Text(
        s.orderTotal(money(s.localeName, fils(order.total))),
        style: Theme.of(context).textTheme.headlineSmall,
      ),
      if (!online && !terminal)
        Semantics(liveRegion: true, child: Text(s.reconnecting)),
      OrderSteps(order.status),
      if (failed) Text(s.trackingError),
      if (order.status == 'pending')
        OutlinedButton(
          onPressed: loading ? null : () => reload(cancel: true),
          child: Text(s.cancelOrder),
        ),
      for (final line in order.items)
        Padding(
          padding: const EdgeInsetsDirectional.symmetric(vertical: 8),
          child: Text(
            "${line['quantity']} × ${localized(s.localeName, line['nameEn'], line['nameAr'])} · ${money(s.localeName, fils(line['lineTotal']))}",
          ),
        ),
      if (!terminal)
        FilledButton(
          onPressed: loading ? null : reload,
          child: Text(s.checkStatus),
        ),
      TextButton(
        onPressed: () => Navigator.pop(context),
        child: Text(widget.history ? s.history : s.menu),
      ),
    ]);
  }
}
