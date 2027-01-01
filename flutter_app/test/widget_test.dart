import 'package:fc2026_squad/main.dart';
import 'package:fc2026_squad/widgets/game_painters.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  Future<void> launch(WidgetTester tester) async {
    tester.view.physicalSize = const Size(390, 844);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.resetPhysicalSize);
    addTearDown(tester.view.resetDevicePixelRatio);
    await tester.pumpWidget(const FC2026App());
  }

  Future<void> tapLabel(WidgetTester tester, String title) async {
    // A heading and a button can share a label. Restrict taps to visible targets.
    await tester.tap(find.text(title).hitTestable().first);
    await tester.pumpAndSettle();
  }

  testWidgets('renders the FC 2026 home screen', (tester) async {
    await launch(tester);
    expect(find.text('BUILD YOUR\nLEGACY'), findsOneWidget);
    expect(find.text('MY SQUAD'), findsOneWidget);
    expect(find.text('TOURNAMENTS'), findsOneWidget);
  });

  testWidgets('switching kits previews the selection before equipping it',
      (tester) async {
    await launch(tester);
    await tapLabel(tester, 'KIT ROOM');
    expect(find.text('HOME KIT'), findsOneWidget);

    await tapLabel(tester, 'AWAY');
    expect(find.text('AWAY KIT'), findsOneWidget);
    expect(find.text('EQUIPPED'), findsNothing);

    await tapLabel(tester, 'EQUIP KIT');
    expect(find.text('EQUIPPED'), findsWidgets);
  });

  test('the controlled player and ball use the same pitch coordinates', () {
    const painter = MatchPlayersPainter(
      activePlayer: Offset(.25, .75),
      ballPosition: Offset(.5, .25),
    );
    final canvas = TestRecordingCanvas();
    painter.paint(canvas, const Size(400, 200));

    final centers = canvas.invocations
        .map((call) => call.invocation)
        .where((call) => call.memberName == #drawCircle)
        .map((call) => call.positionalArguments.first);
    // The marker and its selection ring must stay together as the player moves.
    expect(centers.where((center) => center == const Offset(100, 150)),
        hasLength(2));
    expect(centers, contains(const Offset(200, 50)));
  });

  testWidgets('scouting and signing persist across career tabs',
      (tester) async {
    await launch(tester);
    await tapLabel(tester, 'CAREER');
    await tapLabel(tester, 'TRANSFERS');
    await tapLabel(tester, 'SCOUT');
    expect(find.text('SIGN'), findsOneWidget);
    await tapLabel(tester, 'FIXTURES');
    await tapLabel(tester, 'TRANSFERS');
    await tapLabel(tester, 'SIGN');
    expect(find.text('€125.0M'), findsOneWidget);
    expect(find.text('SIGN'), findsNothing);
  });

  testWidgets('pack purchase updates the club and wallet', (tester) async {
    await launch(tester);
    await tapLabel(tester, 'STORE');
    await tapLabel(tester, 'PACKS');
    await tapLabel(tester, '◆ 750');
    expect(find.text('GOLD PLAYER PACK REWARD'), findsOneWidget);
    await tapLabel(tester, 'ADD TO SQUAD');
    expect(find.text('500'), findsOneWidget);
    expect(find.textContaining('1 NEW CARDS'), findsOneWidget);
  });

  testWidgets('kickoff, shoot, pause and resume', (tester) async {
    await launch(tester);
    await tapLabel(tester, 'PLAY MATCH');
    await tester.tap(find.text('PLAY MATCH'));
    await tester.pump();
    await tester.tap(find.text('SHOOT'));
    await tester.pump();
    await tester.tap(find.byIcon(Icons.pause_rounded));
    await tester.pumpAndSettle();
    expect(find.text('1:00'), findsOneWidget);
    await tester.tap(find.text('RESUME'));
    await tester.pump();
    expect(find.text('1:00'), findsOneWidget);
    // Dispose the shell before the test ends so the resumed clock cancels its timer.
    await tester.pumpWidget(const SizedBox.shrink());
  });

  testWidgets('training a starter improves rating and spends coins',
      (tester) async {
    await launch(tester);
    await tapLabel(tester, 'SQUAD');
    await tapLabel(tester, 'MBAPPÉ');
    expect(find.text('Kylian Mbappé'), findsOneWidget);
    await tapLabel(tester, 'TRAIN · 10K');
    expect(find.text('235870'), findsOneWidget);
    await tapLabel(tester, 'DETAILS');
    expect(find.textContaining('OVR 95'), findsOneWidget);
  });

  testWidgets('entering a tournament opens its match preview', (tester) async {
    await launch(tester);
    await tapLabel(tester, 'TOURNAMENTS');
    await tapLabel(tester, 'UEFA Champions League');
    expect(find.text('Tournament Match'), findsOneWidget);
    expect(find.textContaining('UEFA CHAMPIONS LEAGUE'), findsOneWidget);
  });
}
