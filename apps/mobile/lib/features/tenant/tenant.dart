import 'package:material_ui/material_ui.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../core/page.dart';

import 'package:flutter/foundation.dart';

import '../menu/menu.dart';
import '../../l10n/strings.dart';
import '../menu/repository.dart';

class TenantPage extends StatefulWidget {
  const TenantPage({super.key});
  @override
  State<TenantPage> createState() => _TenantPageState();
}

class _TenantPageState extends State<TenantPage> {
  String slug = '';
  bool invalid = false;
  @override
  Widget build(BuildContext context) {
    final s = Strings.of(context)!;
    if (!kDebugMode) return PageFrame(s.welcome, [Text(s.openLink)]);
    void submit() {
      if (slug.isEmpty) {
        setState(() => invalid = true);
        return;
      }
      context.pushNamed('branches', pathParameters: {'slug': slug});
    }

    return PageFrame(s.welcome, [
      TextField(
        autocorrect: false,
        onChanged: (value) {
          slug = value.trim().toLowerCase();
          if (invalid) setState(() => invalid = false);
        },
        onSubmitted: (_) => submit(),
        decoration: InputDecoration(
          labelText: s.slug,
          errorText: invalid ? s.required : null,
          border: const OutlineInputBorder(),
        ),
      ),
      const SizedBox(height: 16),
      FilledButton(onPressed: submit, child: Text(s.browse)),
    ]);
  }
}

class BranchPage extends ConsumerStatefulWidget {
  const BranchPage(this.slug, {super.key});
  final String slug;
  @override
  ConsumerState<BranchPage> createState() => _BranchPageState();
}

class _BranchPageState extends ConsumerState<BranchPage> {
  String? selected;
  @override
  Widget build(BuildContext context) {
    final s = Strings.of(context)!;
    final provider = branchesProvider(widget.slug);
    void retry() => ref.invalidate(provider);
    return ref
        .watch(provider)
        .when(
          loading: () => PageFrame(s.branches, [
            LinearProgressIndicator(semanticsLabel: s.loading),
          ]),
          error: (_, _) => PageFrame(s.branches, [
            Text(s.error),
            FilledButton(onPressed: retry, child: Text(s.retry)),
          ]),
          data: (value) {
            final branches = value.branches;
            final branch = branches.length == 1 ? branches.single.id : selected;
            if (branch != null && branches.any((b) => b.id == branch)) {
              final selection = (
                slug: widget.slug,
                tenant: value.tenant,
                branch: branch,
              );
              void back() => setState(() => selected = null);
              return PopScope(
                canPop: branches.length == 1,
                onPopInvokedWithResult: (popped, _) {
                  if (!popped && branches.length > 1) back();
                },
                child: MenuPage(
                  selection,
                  key: ValueKey(selection),
                  branchOffline: value.offline,
                  back: branches.length == 1 ? null : back,
                ),
              );
            }
            return PageFrame(s.branches, [
              if (value.offline) OfflineBanner(retry),
              if (branches.isEmpty) Text(s.empty),
              for (final b in branches)
                Card(
                  child: TextButton(
                    onPressed: () => setState(() => selected = b.id),
                    child: Text(b.name),
                  ),
                ),
            ]);
          },
        );
  }
}
