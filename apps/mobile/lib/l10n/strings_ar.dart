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

  @override
  String get checkout => 'مراجعة الطلب';

  @override
  String get place => 'إرسال الطلب';

  @override
  String get placing => 'جارٍ إرسال الطلب…';

  @override
  String get editCart => 'تعديل السلة';

  @override
  String get save => 'حفظ';

  @override
  String estimated(String amount) {
    return 'المجموع التقديري: $amount';
  }

  @override
  String orderTotal(String amount) {
    return 'المجموع: $amount';
  }

  @override
  String orderNumber(String id) {
    return 'الطلب $id';
  }

  @override
  String get placed => 'تم استلام الطلب';

  @override
  String get checkStatus => 'تحديث الحالة';

  @override
  String get pending => 'بانتظار التأكيد';

  @override
  String get confirmed => 'تم التأكيد';

  @override
  String get preparing => 'قيد التحضير';

  @override
  String get ready => 'جاهز';

  @override
  String get completed => 'مكتمل';

  @override
  String get cancelled => 'ملغى';

  @override
  String get unknown => 'الحالة غير معروفة';

  @override
  String get trackingError => 'تعذر تحديث حالة الطلب.';

  @override
  String get storageError => 'تعذر حفظ السلة. حاول مرة أخرى.';

  @override
  String get uncertain =>
      'تعذر تأكيد الطلب. أعد المحاولة بنفس السلة لتجنب تكراره.';

  @override
  String get conflict =>
      'يتعارض مفتاح الطلب مع طلب سابق. راجع المطعم قبل تغيير السلة.';

  @override
  String get invalid => 'راجع السلة وحاول مرة أخرى.';

  @override
  String get unavailableCart =>
      'أحد الأصناف غير متاح في هذا الفرع. راجع القائمة واحذف الصنف غير المتاح.';

  @override
  String get longNotes => 'اختصر الملاحظات. الحد الإجمالي ٢٠٠٠ حرف.';

  @override
  String get branchError => 'هذا الفرع غير متاح. اختر فرعًا آخر.';

  @override
  String lineError(int index, String message) {
    return 'الصنف $index: $message';
  }

  @override
  String lineSummary(int index, int quantity, String name) {
    return '$index. $quantity × $name';
  }

  @override
  String get pendingAttempt =>
      'سبق إرسال هذه السلة. تعديلها يبدأ طلبًا جديدًا.';

  @override
  String get history => 'سجل الطلبات';

  @override
  String get cancelOrder => 'إلغاء الطلب';

  @override
  String get reconnecting => 'جارٍ إعادة الاتصال… نتحقق كل ١٠ ثوانٍ.';

  @override
  String get noHistory => 'لا توجد طلبات على هذا الجهاز بعد.';

  @override
  String get currentStep => 'المرحلة الحالية';

  @override
  String get trackingTitle => 'تتبع الطلب';
}
