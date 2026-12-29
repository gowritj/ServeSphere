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

  @override
  String get checkout => 'Checkout';

  @override
  String get place => 'Place order';

  @override
  String get placing => 'Placing order…';

  @override
  String get editCart => 'Edit cart';

  @override
  String get save => 'Save';

  @override
  String estimated(String amount) {
    return 'Estimated total: $amount';
  }

  @override
  String orderTotal(String amount) {
    return 'Total: $amount';
  }

  @override
  String orderNumber(String id) {
    return 'Order $id';
  }

  @override
  String get placed => 'Order received';

  @override
  String get checkStatus => 'Check status';

  @override
  String get pending => 'Awaiting confirmation';

  @override
  String get confirmed => 'Confirmed';

  @override
  String get preparing => 'Preparing';

  @override
  String get ready => 'Ready';

  @override
  String get completed => 'Completed';

  @override
  String get cancelled => 'Cancelled';

  @override
  String get unknown => 'Status unknown';

  @override
  String get trackingError => 'Could not update the status.';

  @override
  String get storageError => 'Could not save your cart. Try again.';

  @override
  String get uncertain =>
      'We could not confirm your order. Retry with the same cart to avoid a duplicate.';

  @override
  String get conflict =>
      'This checkout key conflicts with an earlier order. Check with the restaurant before changing your cart.';

  @override
  String get invalid => 'Review your cart and try again.';

  @override
  String get unavailableCart =>
      'An item is unavailable at this branch. Check the menu and remove the unavailable item.';

  @override
  String get longNotes =>
      'Shorten your notes. The combined limit is 2,000 characters.';

  @override
  String get branchError =>
      'This branch is unavailable. Choose another branch.';

  @override
  String lineError(int index, String message) {
    return 'Item $index: $message';
  }

  @override
  String lineSummary(int index, int quantity, String name) {
    return '$index. $quantity × $name';
  }

  @override
  String get pendingAttempt =>
      'This cart has a previous attempt. Editing it starts a new order.';

  @override
  String get history => 'Order history';

  @override
  String get cancelOrder => 'Cancel order';

  @override
  String get reconnecting => 'Reconnecting… Checking every 10 seconds.';

  @override
  String get noHistory => 'No orders on this device yet.';

  @override
  String get currentStep => 'Current step';

  @override
  String get trackingTitle => 'Order tracking';
}
