// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'models.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

_Branch _$BranchFromJson(Map<String, dynamic> json) =>
    _Branch(id: json['id'] as String, name: json['name'] as String);

Map<String, dynamic> _$BranchToJson(_Branch instance) => <String, dynamic>{
  'id': instance.id,
  'name': instance.name,
};

_Category _$CategoryFromJson(Map<String, dynamic> json) => _Category(
  id: json['id'] as String,
  nameEn: json['nameEn'] as String,
  nameAr: json['nameAr'] as String,
  isActive: json['isActive'] as bool,
);

Map<String, dynamic> _$CategoryToJson(_Category instance) => <String, dynamic>{
  'id': instance.id,
  'nameEn': instance.nameEn,
  'nameAr': instance.nameAr,
  'isActive': instance.isActive,
};

_MenuItem _$MenuItemFromJson(Map<String, dynamic> json) => _MenuItem(
  id: json['id'] as String,
  categoryId: json['categoryId'] as String,
  nameEn: json['nameEn'] as String,
  nameAr: json['nameAr'] as String,
  descriptionEn: json['descriptionEn'] as String?,
  descriptionAr: json['descriptionAr'] as String?,
  price: json['price'] as num,
  isAvailable: json['isAvailable'] as bool,
);

Map<String, dynamic> _$MenuItemToJson(_MenuItem instance) => <String, dynamic>{
  'id': instance.id,
  'categoryId': instance.categoryId,
  'nameEn': instance.nameEn,
  'nameAr': instance.nameAr,
  'descriptionEn': instance.descriptionEn,
  'descriptionAr': instance.descriptionAr,
  'price': instance.price,
  'isAvailable': instance.isAvailable,
};

_MenuSnapshot _$MenuSnapshotFromJson(Map<String, dynamic> json) =>
    _MenuSnapshot(
      categories: (json['categories'] as List<dynamic>)
          .map((e) => Category.fromJson(e as Map<String, dynamic>))
          .toList(),
      items: (json['items'] as List<dynamic>)
          .map((e) => MenuItem.fromJson(e as Map<String, dynamic>))
          .toList(),
    );

Map<String, dynamic> _$MenuSnapshotToJson(_MenuSnapshot instance) =>
    <String, dynamic>{
      'categories': instance.categories,
      'items': instance.items,
    };
