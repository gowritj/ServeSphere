import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/guest.dart';
import '../../core/page.dart';
import '../../l10n/strings.dart';
import '../cart/cart.dart';
import '../menu/repository.dart';

class Tracking extends ConsumerStatefulWidget {
  const Tracking(this.selection, this.order, {super.key});
  final Selection selection;
  final Receipt order;
  @override
  ConsumerState<Tracking> createState() => _TrackingState();
}

class _TrackingState extends ConsumerState<Tracking> {
  late Receipt order = widget.order;
  bool loading = false, failed = false;
  Future<void> reload() async {
    setState(() => loading = true);
    try {
      final response = await ref
          .read(guestProvider(widget.selection.slug))
          .get<Map<String, dynamic>>('/orders/${order.id}');
      order = receipt(response.data!);
      failed = false;
    } catch (_) {
      failed = true;
    } finally {
      if (mounted) setState(() => loading = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final s = Strings.of(context)!;
    final status = switch (order.status) {
      'pending' => s.pending,
      'confirmed' => s.confirmed,
      'preparing' => s.preparing,
      'ready' => s.ready,
      'completed' => s.completed,
      'cancelled' => s.cancelled,
      _ => s.unknown,
    };
    return PageFrame(s.placed, [
      Text(s.orderNumber(order.id)),
      const SizedBox(height: 16),
      Text(
        s.orderTotal(money(s.localeName, fils(order.total))),
        style: Theme.of(context).textTheme.headlineSmall,
      ),
      Semantics(liveRegion: true, child: Text(status)),
      if (failed) Text(s.trackingError),
      FilledButton(
        onPressed: loading ? null : reload,
        child: Text(s.checkStatus),
      ),
      TextButton(onPressed: () => Navigator.pop(context), child: Text(s.menu)),
    ]);
  }
}
