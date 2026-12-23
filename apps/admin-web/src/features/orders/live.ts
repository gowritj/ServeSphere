import { baseUrl, hubToken } from "../auth/session";
export type ConnectionState = "connecting" | "live" | "reconnecting";
export type Update = { orderId: string; status: string };
const backoff = (attempt: number) =>
  Math.min(30000, 1000 * 2 ** Math.min(attempt, 5));
export function connectOrders(
  state: (value: ConnectionState) => void,
  update: (event: Update) => void,
  sync: () => void,
) {
  let disposed = false;
  let timer: ReturnType<typeof setTimeout> | undefined;
  let stop: (() => void) | undefined;
  let failures = 0;
  state("connecting");
  function retry(start: () => void) {
    if (disposed) return;
    state("reconnecting");
    clearTimeout(timer);
    timer = setTimeout(start, backoff(failures++));
  }
  function connected() {
    if (disposed) return;
    failures = 0;
    state("live");
    // Cover events missed between the snapshot and the handshake.
    sync();
  }
  async function setup() {
    const { HubConnectionBuilder, LogLevel } =
      await import("@microsoft/signalr");
    if (disposed) return;
    const hub = new HubConnectionBuilder()
      .withUrl(new URL("/hubs/orders", baseUrl).href, {
        accessTokenFactory: hubToken,
      })
      .configureLogging(LogLevel.Warning)
      .withAutomaticReconnect({
        nextRetryDelayInMilliseconds: (ctx) => backoff(ctx.previousRetryCount),
      })
      .build();
    hub.on("OrderUpdated", (event: Update) => {
      if (!disposed) update(event);
    });
    hub.onreconnecting(() => {
      if (!disposed) state("reconnecting");
    });
    hub.onreconnected(connected);
    // Automatic reconnect only applies after the initial connection succeeds.
    const start = () => {
      if (!disposed)
        void hub
          .start()
          .then(connected)
          .catch(() => retry(start));
    };
    hub.onclose(() => retry(start));
    stop = () => {
      hub.off("OrderUpdated");
      void hub.stop();
    };
    start();
  }
  const load = () => void setup().catch(() => retry(load));
  load();
  return () => {
    disposed = true;
    clearTimeout(timer);
    stop?.();
  };
}
