import 'package:material_ui/material_ui.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../l10n/strings.dart';
import 'language.dart';

class PageHeader extends ConsumerWidget {
  const PageHeader({super.key, this.back});
  final VoidCallback? back;
  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final s = Strings.of(context)!;
    return Wrap(
      alignment: WrapAlignment.spaceBetween,
      crossAxisAlignment: WrapCrossAlignment.center,
      children: [
        if (back != null || Navigator.canPop(context))
          IconButton(
            tooltip: s.back,
            onPressed: back ?? () => Navigator.pop(context),
            icon: const Icon(Icons.arrow_back),
          ),
        Text(s.app, style: Theme.of(context).textTheme.titleLarge),
        TextButton(
          onPressed: ref.read(languageProvider.notifier).toggle,
          child: Text(s.language),
        ),
      ],
    );
  }
}

class OfflineBanner extends StatelessWidget {
  const OfflineBanner(this.retry, {super.key});
  final VoidCallback retry;
  @override
  Widget build(BuildContext context) {
    final s = Strings.of(context)!;
    return ColoredBox(
      color: Theme.of(context).colorScheme.errorContainer,
      child: Padding(
        padding: const EdgeInsetsDirectional.all(12),
        child: Column(
          children: [
            Semantics(liveRegion: true, child: Text(s.offline)),
            TextButton(onPressed: retry, child: Text(s.retry)),
          ],
        ),
      ),
    );
  }
}

class PageFrame extends StatelessWidget {
  const PageFrame(this.title, this.children, {super.key});
  final String title;
  final List<Widget> children;
  @override
  Widget build(BuildContext context) => Scaffold(
    body: SafeArea(
      child: ListView(
        padding: const EdgeInsetsDirectional.fromSTEB(20, 12, 20, 32),
        children: [
          const PageHeader(),
          const SizedBox(height: 28),
          Semantics(
            header: true,
            child: Text(
              title,
              style: Theme.of(context).textTheme.headlineMedium,
            ),
          ),
          const SizedBox(height: 24),
          ...children,
        ],
      ),
    ),
  );
}
