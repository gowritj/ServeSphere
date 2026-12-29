import 'dart:async';

import 'package:flutter/foundation.dart';
import 'package:flutter/widgets.dart';
import 'package:material_ui/material_ui.dart' show GlobalMaterialLocalizations;
import 'package:intl/intl.dart' as intl;

import 'strings_ar.dart';
import 'strings_en.dart';

// ignore_for_file: type=lint

/// Callers can lookup localized strings with an instance of Strings
/// returned by `Strings.of(context)`.
///
/// Applications need to include `Strings.delegate()` in their app's
/// `localizationDelegates` list, and the locales they support in the app's
/// `supportedLocales` list. For example:
///
/// ```dart
/// import 'l10n/strings.dart';
///
/// return MaterialApp(
///   localizationsDelegates: Strings.localizationsDelegates,
///   supportedLocales: Strings.supportedLocales,
///   home: MyApplicationHome(),
/// );
/// ```
///
/// ## Update pubspec.yaml
///
/// Please make sure to update your pubspec.yaml to include the following
/// packages:
///
/// ```yaml
/// dependencies:
///   # Internationalization support.
///   flutter_localizations:
///     sdk: flutter
///   intl: any # Use the pinned version from flutter_localizations
///
///   # Rest of dependencies
/// ```
///
/// ## iOS Applications
///
/// iOS applications define key application metadata, including supported
/// locales, in an Info.plist file that is built into the application bundle.
/// To configure the locales supported by your app, you’ll need to edit this
/// file.
///
/// First, open your project’s ios/Runner.xcworkspace Xcode workspace file.
/// Then, in the Project Navigator, open the Info.plist file under the Runner
/// project’s Runner folder.
///
/// Next, select the Information Property List item, select Add Item from the
/// Editor menu, then select Localizations from the pop-up menu.
///
/// Select and expand the newly-created Localizations item then, for each
/// locale your application supports, add a new item and select the locale
/// you wish to add from the pop-up menu in the Value field. This list should
/// be consistent with the languages listed in the Strings.supportedLocales
/// property.
abstract class Strings {
  Strings(String locale)
    : localeName = intl.Intl.canonicalizedLocale(locale.toString());

  final String localeName;

  static Strings? of(BuildContext context) {
    return Localizations.of<Strings>(context, Strings);
  }

  static const LocalizationsDelegate<Strings> delegate = _StringsDelegate();

  /// A list of this localizations delegate along with the default localizations
  /// delegates.
  ///
  /// Returns a list of localizations delegates containing this delegate along with
  /// GlobalMaterialLocalizations.delegates.
  ///
  /// Additional delegates can be added by appending to this list in
  /// MaterialApp. This list does not have to be used at all if a custom list
  /// of delegates is preferred or required.
  static const List<LocalizationsDelegate<dynamic>> localizationsDelegates =
      <LocalizationsDelegate<dynamic>>[
        delegate,
        ...GlobalMaterialLocalizations.delegates,
      ];

  /// A list of this localizations delegate's supported locales.
  static const List<Locale> supportedLocales = <Locale>[
    Locale('ar'),
    Locale('en'),
  ];

  /// No description provided for @app.
  ///
  /// In en, this message translates to:
  /// **'ServeSphere'**
  String get app;

  /// No description provided for @language.
  ///
  /// In en, this message translates to:
  /// **'العربية'**
  String get language;

  /// No description provided for @welcome.
  ///
  /// In en, this message translates to:
  /// **'Find your restaurant'**
  String get welcome;

  /// No description provided for @slug.
  ///
  /// In en, this message translates to:
  /// **'Restaurant slug'**
  String get slug;

  /// No description provided for @browse.
  ///
  /// In en, this message translates to:
  /// **'Browse branches'**
  String get browse;

  /// No description provided for @branches.
  ///
  /// In en, this message translates to:
  /// **'Choose a branch'**
  String get branches;

  /// No description provided for @menu.
  ///
  /// In en, this message translates to:
  /// **'Menu'**
  String get menu;

  /// No description provided for @retry.
  ///
  /// In en, this message translates to:
  /// **'Try again'**
  String get retry;

  /// No description provided for @error.
  ///
  /// In en, this message translates to:
  /// **'Could not load the restaurant. Check the code and your connection.'**
  String get error;

  /// No description provided for @empty.
  ///
  /// In en, this message translates to:
  /// **'Nothing available yet.'**
  String get empty;

  /// No description provided for @more.
  ///
  /// In en, this message translates to:
  /// **'Show more'**
  String get more;

  /// No description provided for @required.
  ///
  /// In en, this message translates to:
  /// **'Enter a restaurant slug.'**
  String get required;

  /// No description provided for @back.
  ///
  /// In en, this message translates to:
  /// **'Back'**
  String get back;

  /// No description provided for @openLink.
  ///
  /// In en, this message translates to:
  /// **'Open a restaurant link to browse its menu.'**
  String get openLink;

  /// No description provided for @available.
  ///
  /// In en, this message translates to:
  /// **'Available'**
  String get available;

  /// No description provided for @unavailable.
  ///
  /// In en, this message translates to:
  /// **'Unavailable'**
  String get unavailable;

  /// No description provided for @offline.
  ///
  /// In en, this message translates to:
  /// **'Offline · Showing saved data. Ordering is disabled.'**
  String get offline;

  /// No description provided for @quantity.
  ///
  /// In en, this message translates to:
  /// **'Quantity'**
  String get quantity;

  /// No description provided for @increase.
  ///
  /// In en, this message translates to:
  /// **'Increase quantity'**
  String get increase;

  /// No description provided for @decrease.
  ///
  /// In en, this message translates to:
  /// **'Decrease quantity'**
  String get decrease;

  /// No description provided for @notes.
  ///
  /// In en, this message translates to:
  /// **'Notes'**
  String get notes;

  /// No description provided for @add.
  ///
  /// In en, this message translates to:
  /// **'Add to cart'**
  String get add;

  /// No description provided for @added.
  ///
  /// In en, this message translates to:
  /// **'Added to cart'**
  String get added;

  /// No description provided for @cart.
  ///
  /// In en, this message translates to:
  /// **'Cart ({count})'**
  String cart(int count);

  /// No description provided for @cartTitle.
  ///
  /// In en, this message translates to:
  /// **'Your cart'**
  String get cartTitle;

  /// No description provided for @loading.
  ///
  /// In en, this message translates to:
  /// **'Loading menu'**
  String get loading;

  /// No description provided for @refresh.
  ///
  /// In en, this message translates to:
  /// **'Refresh menu'**
  String get refresh;

  /// No description provided for @close.
  ///
  /// In en, this message translates to:
  /// **'Close'**
  String get close;

  /// No description provided for @remove.
  ///
  /// In en, this message translates to:
  /// **'Remove item'**
  String get remove;

  /// No description provided for @pick.
  ///
  /// In en, this message translates to:
  /// **'Select a branch'**
  String get pick;

  /// No description provided for @allItems.
  ///
  /// In en, this message translates to:
  /// **'All items'**
  String get allItems;

  /// No description provided for @checkout.
  ///
  /// In en, this message translates to:
  /// **'Checkout'**
  String get checkout;

  /// No description provided for @place.
  ///
  /// In en, this message translates to:
  /// **'Place order'**
  String get place;

  /// No description provided for @placing.
  ///
  /// In en, this message translates to:
  /// **'Placing order…'**
  String get placing;

  /// No description provided for @editCart.
  ///
  /// In en, this message translates to:
  /// **'Edit cart'**
  String get editCart;

  /// No description provided for @save.
  ///
  /// In en, this message translates to:
  /// **'Save'**
  String get save;

  /// No description provided for @estimated.
  ///
  /// In en, this message translates to:
  /// **'Estimated total: {amount}'**
  String estimated(String amount);

  /// No description provided for @orderTotal.
  ///
  /// In en, this message translates to:
  /// **'Total: {amount}'**
  String orderTotal(String amount);

  /// No description provided for @orderNumber.
  ///
  /// In en, this message translates to:
  /// **'Order {id}'**
  String orderNumber(String id);

  /// No description provided for @placed.
  ///
  /// In en, this message translates to:
  /// **'Order received'**
  String get placed;

  /// No description provided for @checkStatus.
  ///
  /// In en, this message translates to:
  /// **'Check status'**
  String get checkStatus;

  /// No description provided for @pending.
  ///
  /// In en, this message translates to:
  /// **'Awaiting confirmation'**
  String get pending;

  /// No description provided for @confirmed.
  ///
  /// In en, this message translates to:
  /// **'Confirmed'**
  String get confirmed;

  /// No description provided for @preparing.
  ///
  /// In en, this message translates to:
  /// **'Preparing'**
  String get preparing;

  /// No description provided for @ready.
  ///
  /// In en, this message translates to:
  /// **'Ready'**
  String get ready;

  /// No description provided for @completed.
  ///
  /// In en, this message translates to:
  /// **'Completed'**
  String get completed;

  /// No description provided for @cancelled.
  ///
  /// In en, this message translates to:
  /// **'Cancelled'**
  String get cancelled;

  /// No description provided for @unknown.
  ///
  /// In en, this message translates to:
  /// **'Status unknown'**
  String get unknown;

  /// No description provided for @trackingError.
  ///
  /// In en, this message translates to:
  /// **'Could not update the status.'**
  String get trackingError;

  /// No description provided for @storageError.
  ///
  /// In en, this message translates to:
  /// **'Could not save your cart. Try again.'**
  String get storageError;

  /// No description provided for @uncertain.
  ///
  /// In en, this message translates to:
  /// **'We could not confirm your order. Retry with the same cart to avoid a duplicate.'**
  String get uncertain;

  /// No description provided for @conflict.
  ///
  /// In en, this message translates to:
  /// **'This checkout key conflicts with an earlier order. Check with the restaurant before changing your cart.'**
  String get conflict;

  /// No description provided for @invalid.
  ///
  /// In en, this message translates to:
  /// **'Review your cart and try again.'**
  String get invalid;

  /// No description provided for @unavailableCart.
  ///
  /// In en, this message translates to:
  /// **'An item is unavailable at this branch. Check the menu and remove the unavailable item.'**
  String get unavailableCart;

  /// No description provided for @longNotes.
  ///
  /// In en, this message translates to:
  /// **'Shorten your notes. The combined limit is 2,000 characters.'**
  String get longNotes;

  /// No description provided for @branchError.
  ///
  /// In en, this message translates to:
  /// **'This branch is unavailable. Choose another branch.'**
  String get branchError;

  /// No description provided for @lineError.
  ///
  /// In en, this message translates to:
  /// **'Item {index}: {message}'**
  String lineError(int index, String message);

  /// No description provided for @lineSummary.
  ///
  /// In en, this message translates to:
  /// **'{index}. {quantity} × {name}'**
  String lineSummary(int index, int quantity, String name);

  /// No description provided for @pendingAttempt.
  ///
  /// In en, this message translates to:
  /// **'This cart has a previous attempt. Editing it starts a new order.'**
  String get pendingAttempt;

  /// No description provided for @history.
  ///
  /// In en, this message translates to:
  /// **'Order history'**
  String get history;

  /// No description provided for @cancelOrder.
  ///
  /// In en, this message translates to:
  /// **'Cancel order'**
  String get cancelOrder;

  /// No description provided for @reconnecting.
  ///
  /// In en, this message translates to:
  /// **'Reconnecting… Checking every 10 seconds.'**
  String get reconnecting;

  /// No description provided for @noHistory.
  ///
  /// In en, this message translates to:
  /// **'No orders on this device yet.'**
  String get noHistory;

  /// No description provided for @currentStep.
  ///
  /// In en, this message translates to:
  /// **'Current step'**
  String get currentStep;

  /// No description provided for @trackingTitle.
  ///
  /// In en, this message translates to:
  /// **'Order tracking'**
  String get trackingTitle;
}

class _StringsDelegate extends LocalizationsDelegate<Strings> {
  const _StringsDelegate();

  @override
  Future<Strings> load(Locale locale) {
    return SynchronousFuture<Strings>(lookupStrings(locale));
  }

  @override
  bool isSupported(Locale locale) =>
      <String>['ar', 'en'].contains(locale.languageCode);

  @override
  bool shouldReload(_StringsDelegate old) => false;
}

Strings lookupStrings(Locale locale) {
  // Lookup logic when only language code is specified.
  switch (locale.languageCode) {
    case 'ar':
      return StringsAr();
    case 'en':
      return StringsEn();
  }

  throw FlutterError(
    'Strings.delegate failed to load unsupported locale "$locale". This is likely '
    'an issue with the localizations generation tool. Please file an issue '
    'on GitHub with a reproducible sample app and the gen-l10n configuration '
    'that was used.',
  );
}
