import 'package:freezed_annotation/freezed_annotation.dart';
part 'models.freezed.dart';
part 'models.g.dart';

String localized(String locale, String? en, String? ar) {
  final primary = locale == 'ar' ? ar : en;
  final fallback = locale == 'ar' ? en : ar;
  return primary?.trim().isNotEmpty == true ? primary! : fallback ?? '';
}

@freezed
abstract class Branch with _$Branch {
  const factory Branch({required String id, required String name}) = _Branch;
  factory Branch.fromJson(Map<String, dynamic> json) => _$BranchFromJson(json);
}

@freezed
abstract class Category with _$Category {
  const Category._();
  const factory Category({
    required String id,
    required String nameEn,
    required String nameAr,
    required bool isActive,
  }) = _Category;
  factory Category.fromJson(Map<String, dynamic> json) =>
      _$CategoryFromJson(json);
  String label(String locale) => localized(locale, nameEn, nameAr);
}

@freezed
abstract class MenuItem with _$MenuItem {
  const MenuItem._();
  const factory MenuItem({
    required String id,
    required String categoryId,
    required String nameEn,
    required String nameAr,
    String? descriptionEn,
    String? descriptionAr,
    required num price,
    required bool isAvailable,
  }) = _MenuItem;
  factory MenuItem.fromJson(Map<String, dynamic> json) =>
      _$MenuItemFromJson(json);
  String label(String locale) => localized(locale, nameEn, nameAr);
  String description(String locale) =>
      localized(locale, descriptionEn, descriptionAr);
}

@freezed
abstract class MenuSnapshot with _$MenuSnapshot {
  const factory MenuSnapshot({
    required List<Category> categories,
    required List<MenuItem> items,
  }) = _MenuSnapshot;
  factory MenuSnapshot.fromJson(Map<String, dynamic> json) =>
      _$MenuSnapshotFromJson(json);
}
