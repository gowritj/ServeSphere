// ignore: unused_import
import 'package:intl/intl.dart' as intl;

import 'strings.dart';

// ignore_for_file: type=lint

/// The translations for English (`en`).
class StringsEn extends Strings {
  StringsEn([String locale = 'en']) : super(locale);

  @override
  String get app => 'ServeSphere';

  @override
  String get language => 'العربية';

  @override
  String get welcome => 'Find your restaurant';

  @override
  String get slug => 'Restaurant slug';

  @override
  String get browse => 'Browse branches';

  @override
  String get branches => 'Choose a branch';

  @override
  String get menu => 'Menu';

  @override
  String get retry => 'Try again';

  @override
  String get error =>
      'Could not load the restaurant. Check the code and your connection.';

  @override
  String get empty => 'Nothing available yet.';

  @override
  String get more => 'Show more';

  @override
  String get required => 'Enter a restaurant slug.';

  @override
  String get back => 'Back';

  @override
  String get openLink => 'Open a restaurant link to browse its menu.';

  @override
  String get available => 'Available';

  @override
  String get unavailable => 'Unavailable';

  @override
  String get offline => 'Offline · Showing saved data. Ordering is disabled.';

  @override
  String get quantity => 'Quantity';

  @override
  String get increase => 'Increase quantity';

  @override
  String get decrease => 'Decrease quantity';

  @override
  String get notes => 'Notes';

  @override
  String get add => 'Add to cart';

  @override
  String get added => 'Added to cart';

  @override
  String cart(int count) {
    return 'Cart ($count)';
  }

  @override
  String get cartTitle => 'Your cart';

  @override
  String get loading => 'Loading menu';

  @override
  String get refresh => 'Refresh menu';

  @override
  String get close => 'Close';

  @override
  String get remove => 'Remove item';

  @override
  String get pick => 'Select a branch';

  @override
  String get allItems => 'All items';
}
