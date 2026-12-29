import 'dart:async';

import 'package:signalr_netcore/signalr_client.dart';

import '../../core/guest.dart';

class OrderFeed {
  OrderFeed(this.id, this.token, this.reload, this.connected);
  final String id;
  final Future<String?> Function() token;
  final void Function() reload;
  final void Function(bool) connected;
  HubConnection? _hub;
  Timer? _retry;
  Timer? _poll;
  int delay = 1;
  int _generation = 0;
  bool disposed = false;

  void start() {
    _poll ??= Timer.periodic(const Duration(seconds: 10), (_) => reload());
    _connect();
  }

  Future<void> _connect() async {
    final attempt = ++_generation;
    try {
      final jwt = await token();
      if (disposed) return;
      if (jwt == null) throw StateError('No session');
      final hub = HubConnectionBuilder()
          .withUrl(
            '$apiBaseUrl/hubs/orders',
            options: HttpConnectionOptions(accessTokenFactory: () async => jwt),
          )
          // The package retries silently by default, losing group membership.
          // Own every retry here so we re-read the token, join and refetch.
          .withAutomaticReconnect(retryDelays: const <int>[])
          .build();
      _hub = hub;
      hub.onclose(({error}) {
        if (_hub == hub) _lost();
      });
      hub.on('OrderUpdated', (args) {
        if (_hub == hub &&
            args != null &&
            args.isNotEmpty &&
            args.first is Map &&
            (args.first as Map)['orderId'] == id) {
          reload();
        }
      });
      await hub.start()?.timeout(const Duration(seconds: 12));
      if (_hub != hub) return;
      await hub
          .invoke('JoinOrder', args: [id])
          .timeout(const Duration(seconds: 8));
      if (_hub != hub) return;
      _poll?.cancel();
      _poll = null;
      delay = 1;
      connected(true);
      reload();
    } catch (_) {
      if (!disposed && attempt == _generation && _retry == null) _lost();
    }
  }

  void _lost() {
    _stop();
    connected(false);
    _poll ??= Timer.periodic(const Duration(seconds: 10), (_) => reload());
    _retry = Timer(Duration(seconds: delay), () {
      _retry = null;
      _connect();
    });
    delay = delay >= 8 ? 8 : delay * 2;
  }

  void _stop() {
    final hub = _hub;
    _hub = null;
    hub?.stop().catchError((Object _) {});
  }

  void dispose() {
    disposed = true;
    _retry?.cancel();
    _poll?.cancel();
    _stop();
  }
}
