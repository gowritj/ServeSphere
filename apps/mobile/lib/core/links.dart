import 'package:app_links/app_links.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

final linksProvider = Provider<Stream<Uri>>((ref) => AppLinks().uriLinkStream);

String? restaurantSlug(Uri uri) {
  if (uri.userInfo.isNotEmpty || uri.hasPort) return null;
  final parts = uri.pathSegments;
  final custom =
      uri.scheme == 'servesphere' && uri.host == 'r' && parts.length == 1;
  final web =
      uri.scheme == 'https' &&
      uri.host == 'orders.example.com' &&
      parts.length == 2 &&
      parts.first == 'r';
  if (!custom && !web) return null;
  final slug = parts.last.trim().toLowerCase();
  return RegExp(r'^[a-z0-9][a-z0-9_-]{0,127}$').hasMatch(slug) ? slug : null;
}
