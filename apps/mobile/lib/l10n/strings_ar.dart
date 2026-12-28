// ignore: unused_import
import 'package:intl/intl.dart' as intl;

import 'strings.dart';

// ignore_for_file: type=lint

/// The translations for Arabic (`ar`).
class StringsAr extends Strings {
  StringsAr([String locale = 'ar']) : super(locale);

  @override
  String get app => 'سيرف سفير';

  @override
  String get language => 'English';

  @override
  String get welcome => 'ابحث عن مطعمك';

  @override
  String get slug => 'معرّف المطعم';

  @override
  String get browse => 'استعرض الفروع';

  @override
  String get branches => 'اختر الفرع';

  @override
  String get menu => 'قائمة الطعام';

  @override
  String get retry => 'إعادة المحاولة';

  @override
  String get error => 'تعذر تحميل المطعم. تحقق من المعرّف والاتصال.';

  @override
  String get empty => 'لا توجد خيارات متاحة حاليًا.';

  @override
  String get more => 'عرض المزيد';

  @override
  String get required => 'أدخل معرّف المطعم.';

  @override
  String get back => 'رجوع';

  @override
  String get openLink => 'افتح رابط المطعم لتصفح قائمة الطعام.';

  @override
  String get available => 'متاح';

  @override
  String get unavailable => 'غير متاح';

  @override
  String get offline =>
      'أنت غير متصل. نعرض البيانات المحفوظة ولا يمكن الطلب الآن.';

  @override
  String get quantity => 'الكمية';

  @override
  String get increase => 'زيادة الكمية';

  @override
  String get decrease => 'تقليل الكمية';

  @override
  String get notes => 'ملاحظات';

  @override
  String get add => 'أضف إلى السلة';

  @override
  String get added => 'تمت الإضافة إلى السلة';

  @override
  String cart(int count) {
    return 'السلة ($count)';
  }

  @override
  String get cartTitle => 'سلتك';

  @override
  String get loading => 'جارٍ تحميل القائمة';

  @override
  String get refresh => 'تحديث القائمة';

  @override
  String get close => 'إغلاق';

  @override
  String get remove => 'إزالة الصنف';

  @override
  String get pick => 'اختر فرعًا';

  @override
  String get allItems => 'كل الأصناف';
}
