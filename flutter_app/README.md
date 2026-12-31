# FC 2026 mobile interface

The Flutter prototype lets you manage a squad, preview kits and play a short match. The main game and its Android build live in [the Unity project](../unity/FC2026Unity).

## Run locally

From this directory, with Flutter installed and a device or emulator connected, run

```sh
flutter pub get
flutter run
```

## Find a feature

- [GameShell](lib/main.dart) holds the current screen, player selection, balances and match clock.
- [Screen widgets](lib/screens) render each view and send actions back to GameShell. Shared [buttons](lib/widgets/game_buttons.dart) and [page layouts](lib/widgets/game_widgets.dart) keep tap targets and spacing consistent.
- [ClubPlayer](lib/models/club_player.dart) holds the roster data.
- [Game painters](lib/widgets/game_painters.dart) draw the pitch and players. Match coordinates are fractions of the available width and height.
- [Segmented tabs](lib/widgets/segmented_tabs.dart) handle the shared page selectors.
- [Widget tests](test/widget_test.dart) exercise the interface and check drawing positions.

## Check a change

```sh
dart format --output=none --set-exit-if-changed lib test
flutter analyze
flutter test
```

The Vercel site serves [public/index.html](public/index.html) directly. It runs independently of the Flutter app. Keep it in sync with [the root browser demo](../public/index.html).
