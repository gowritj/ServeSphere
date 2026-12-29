# ServeSphere customer app

Run `flutter pub get`, `flutter gen-l10n` and `dart run build_runner build` from apps/mobile. Run `flutter analyze` and `flutter test` after changes.

Use `flutter run` on an Android emulator with the API listening on port 5115. Only Android debug builds permit HTTP to 10.0.2.2. Use `flutter run --dart-define=API_URL=https://api.example.com` with your HTTPS origin on devices and for release builds.

Open `servesphere://r/{slug}` for a tenant with active branches. Debug builds also accept a typed slug. For example, on Android run `adb shell am start -a android.intent.action.VIEW -d "servesphere://r/cafe"`. The API needs migrations through 004.

The placeholder link is `https://orders.example.com/r/{slug}`. Before deploying, replace the domain in the Android manifest, iOS entitlements and lib/core/links.dart. Configure the iOS associated domain capability and publish the matching Apple association and Android Digital Asset Links files on the production domain.

The app reuses a securely stored guest token or obtains one before requesting branches. A 401 replaces the guest identity because the API issues no guest refresh token. Shared preferences hold the language, cart with its pending checkout key, and last successful branch and menu data, scoped by API origin, tenant and branch. Offline menus are read-only.

Tap an available item to choose a quantity and add notes. Change quantities or notes in the cart. Checkout saves the attempt before submitting and displays the server total on confirmation. Use Check status to refresh the order. See ADR 0008.
