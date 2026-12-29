import '../orders/checkout.dart';
import '../orders/tracking.dart';

import 'package:material_ui/material_ui.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../core/page.dart';
import '../../l10n/strings.dart';
import '../cart/cart.dart';
import 'repository.dart';
import 'detail.dart';
import 'models.dart';

class MenuPage extends ConsumerWidget {
  const MenuPage(
    this.selection, {
    required this.back,
    required this.branchOffline,
    super.key,
  });
  final Selection selection;
  final VoidCallback? back;
  final bool branchOffline;
  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final s = Strings.of(context)!;
    final provider = menuProvider(selection);
    final result = ref.watch(provider);
    Future<void> reload() async {
      if (branchOffline) {
        ref.invalidate(branchesProvider(selection.slug));
      }
      try {
        ref.invalidate(provider);
        await ref.read(provider.future);
      } catch (_) {
        /* AsyncValue renders the retry state. */
      }
    }

    final count = ref
        .watch(cartProvider(selection))
        .fold<int>(0, (n, line) => n + line.quantity);
    final offline = branchOffline || result.value?.offline == true;
    return Scaffold(
      body: SafeArea(
        child: RefreshIndicator(
          semanticsLabel: s.refresh,
          onRefresh: reload,
          child: ListView(
            physics: const AlwaysScrollableScrollPhysics(),
            padding: const EdgeInsetsDirectional.fromSTEB(16, 12, 16, 36),
            children: [
              PageHeader(back: back),
              Wrap(
                alignment: WrapAlignment.spaceBetween,
                crossAxisAlignment: WrapCrossAlignment.center,
                children: [
                  Text(
                    s.menu,
                    style: Theme.of(context).textTheme.headlineMedium,
                  ),
                  TextButton(
                    onPressed: () => Navigator.push(
                      context,
                      MaterialPageRoute(
                        builder: (_) => OrderHistory(selection),
                      ),
                    ),
                    child: Text(s.history),
                  ),
                  TextButton.icon(
                    onPressed: () => showModalBottomSheet<void>(
                      context: context,
                      isScrollControlled: true,
                      useSafeArea: true,
                      builder: (_) => CartSheet(selection, offline: offline),
                    ),
                    icon: const Icon(Icons.shopping_bag_outlined),
                    label: Text(s.cart(count)),
                  ),
                ],
              ),
              if (offline) OfflineBanner(reload),
              ...result.when<List<Widget>>(
                loading: () => [
                  LinearProgressIndicator(semanticsLabel: s.loading),
                ],
                error: (_, _) => [
                  Text(s.error),
                  FilledButton(onPressed: reload, child: Text(s.retry)),
                ],
                data: (value) {
                  final categories = value.snapshot.categories;
                  if (categories.isEmpty) return [Text(s.empty)];
                  return [
                    MenuTabs(
                      snapshot: value.snapshot,
                      selection: selection,
                      offline: offline,
                    ),
                  ];
                },
              ),
            ],
          ),
        ),
      ),
    );
  }
}

class MenuTabs extends StatefulWidget {
  const MenuTabs({
    super.key,
    required this.snapshot,
    required this.selection,
    required this.offline,
  });
  final MenuSnapshot snapshot;
  final Selection selection;
  final bool offline;
  @override
  State<MenuTabs> createState() => _MenuTabsState();
}

class _MenuTabsState extends State<MenuTabs> {
  String? selected;
  @override
  Widget build(BuildContext context) {
    final s = Strings.of(context)!;
    final categories = widget.snapshot.categories;
    final current = categories.indexWhere((c) => c.id == selected);
    final index = current < 0 ? 0 : current;
    final items = widget.snapshot.items.where(
      (i) => i.categoryId == categories[index].id,
    );
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        DefaultTabController(
          key: ValueKey(categories.map((c) => c.id).join(',')),
          length: categories.length,
          initialIndex: index,
          child: TabBar(
            isScrollable: true,
            tabAlignment: TabAlignment.start,
            onTap: (i) => setState(() => selected = categories[i].id),
            tabs: [
              for (final c in categories)
                Tab(
                  height: MediaQuery.textScalerOf(context).scale(24) + 24,
                  text: c.label(s.localeName),
                ),
            ],
          ),
        ),
        const SizedBox(height: 12),
        if (items.isEmpty) Text(s.empty),
        for (final item in items)
          Card(
            clipBehavior: Clip.antiAlias,
            child: InkWell(
              onTap: widget.offline || !item.isAvailable
                  ? null
                  : () => showModalBottomSheet<void>(
                      context: context,
                      isScrollControlled: true,
                      useSafeArea: true,
                      builder: (_) => Detail(item, widget.selection),
                    ),
              child: Padding(
                padding: const EdgeInsetsDirectional.all(16),
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(
                      item.label(s.localeName),
                      style: Theme.of(context).textTheme.titleLarge,
                    ),
                    if (item.description(s.localeName).isNotEmpty)
                      Text(item.description(s.localeName)),
                    const SizedBox(height: 12),
                    Wrap(
                      spacing: 12,
                      runSpacing: 8,
                      crossAxisAlignment: WrapCrossAlignment.center,
                      children: [
                        Text(
                          price(s.localeName, item),
                          style: Theme.of(context).textTheme.titleMedium,
                        ),
                        DecoratedBox(
                          decoration: BoxDecoration(
                            color: item.isAvailable
                                ? Theme.of(context).colorScheme.primaryContainer
                                : Theme.of(context).colorScheme.errorContainer,
                            borderRadius: BorderRadius.circular(16),
                          ),
                          child: Padding(
                            padding: const EdgeInsetsDirectional.symmetric(
                              horizontal: 10,
                              vertical: 4,
                            ),
                            child: Text(
                              item.isAvailable ? s.available : s.unavailable,
                              style: TextStyle(
                                color: item.isAvailable
                                    ? Theme.of(context)
                                          .colorScheme
                                          .onPrimaryContainer
                                    : Theme.of(context)
                                          .colorScheme
                                          .onErrorContainer,
                              ),
                            ),
                          ),
                        ),
                      ],
                    ),
                  ],
                ),
              ),
            ),
          ),
      ],
    );
  }
}
