import 'package:flutter/material.dart';

import '../theme/game_theme.dart';
import '../widgets/game_buttons.dart';
import '../widgets/game_painters.dart';
import '../widgets/game_widgets.dart';

class MatchScreen extends StatelessWidget {
  const MatchScreen({
    super.key,
    required this.controlledPlayer,
    required this.ballPosition,
    required this.score,
    required this.clock,
    required this.matchMessage,
    required this.onPause,
    required this.onMove,
    required this.onShoot,
    required this.onPass,
    required this.onSprint,
  });

  final Offset controlledPlayer;
  final Offset ballPosition;
  final String score;
  final String clock;
  final String matchMessage;
  final VoidCallback onPause;
  final ValueChanged<Offset> onMove;
  final VoidCallback onShoot;
  final VoidCallback onPass;
  final VoidCallback onSprint;

  @override
  Widget build(BuildContext context) => LayoutBuilder(
      builder: (context, constraints) => Stack(children: [
            Positioned.fill(
                child: Container(
                    decoration: const BoxDecoration(
                        gradient: LinearGradient(
                            begin: Alignment.topCenter,
                            end: Alignment.bottomCenter,
                            colors: [
                          Color(0xFF287346),
                          Color(0xFF0E592F),
                          Color(0xFF145E34)
                        ])),
                    child: const CustomPaint(painter: PitchPainter()))),
            Positioned.fill(
                child: IgnorePointer(
                    child: CustomPaint(
                        painter: MatchPlayersPainter(
                            activePlayer: controlledPlayer,
                            ballPosition: ballPosition)))),
            Positioned(left: 12, top: 12, child: _scoreboard()),
            Positioned(
                right: 12,
                top: 12,
                child: GameIconButton(Icons.pause_rounded, onPause)),
            Positioned(left: 14, bottom: 22, child: _joystick()),
            Positioned(right: 16, bottom: 22, child: _matchControls()),
            Positioned(
                left: constraints.maxWidth * .37,
                right: constraints.maxWidth * .37,
                bottom: constraints.maxWidth < 500 ? 164 : 22,
                child: _miniMap()),
            if (matchMessage.isNotEmpty)
              Positioned(
                  top: 76,
                  left: 0,
                  right: 0,
                  child: Center(child: GameBadge(matchMessage, cyan))),
          ]));

  Widget _scoreboard() => Container(
      padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 8),
      decoration: BoxDecoration(
          color: const Color(0xE8071727),
          borderRadius: BorderRadius.circular(12),
          border: Border.all(color: line)),
      child: Row(mainAxisSize: MainAxisSize.min, children: [
        const Text('RMA',
            style: TextStyle(fontSize: 10, fontWeight: FontWeight.w900)),
        const SizedBox(width: 7),
        Text(score,
            style: const TextStyle(
                color: cyan, fontSize: 13, fontWeight: FontWeight.w900)),
        const SizedBox(width: 7),
        const Text('FCB',
            style: TextStyle(fontSize: 10, fontWeight: FontWeight.w900)),
        const SizedBox(width: 9),
        Text(clock, style: const TextStyle(color: muted, fontSize: 10))
      ]));

  Widget _joystick() => GestureDetector(
        // The shell scales these pixel deltas into pitch coordinates. Passing an
        // absolute touch position here would move the player again on every update.
        onPanUpdate: (details) => onMove(details.delta),
        onTap: () => onMove(const Offset(0, -22)),
        child: Container(
            width: 98,
            height: 98,
            decoration: BoxDecoration(
                shape: BoxShape.circle,
                color: const Color(0x663A6170),
                border: Border.all(color: Colors.white54)),
            child: Center(
                child: Container(
                    width: 42,
                    height: 42,
                    decoration: BoxDecoration(
                        shape: BoxShape.circle,
                        color: const Color(0xFFE4EDF3),
                        border: Border.all(color: Colors.white, width: 2),
                        boxShadow: const [
                          BoxShadow(color: Colors.black45, blurRadius: 9)
                        ])))),
      );

  Widget _matchControls() => Column(mainAxisSize: MainAxisSize.min, children: [
        _roundControl('SHOOT', 66, onShoot),
        const SizedBox(height: 8),
        Row(children: [
          _roundControl('PASS', 54, onPass),
          const SizedBox(width: 8),
          _roundControl('SPRINT', 54, onSprint),
        ]),
      ]);

  Widget _roundControl(String text, double size, VoidCallback onTap) => InkWell(
      onTap: onTap,
      borderRadius: BorderRadius.circular(size),
      child: Container(
          width: size,
          height: size,
          decoration: BoxDecoration(
              shape: BoxShape.circle,
              color: const Color(0xB90A2030),
              border: Border.all(color: cyan, width: 1.5),
              boxShadow: [
                BoxShadow(color: cyan.withValues(alpha: .24), blurRadius: 12)
              ]),
          child: Center(
              child: Text(text,
                  style: const TextStyle(
                      fontSize: 10, fontWeight: FontWeight.w900)))));

  Widget _miniMap() => Container(
      height: 62,
      decoration: BoxDecoration(
          color: const Color(0xC807291E),
          border: Border.all(color: Colors.white70),
          borderRadius: BorderRadius.circular(8)),
      child: const CustomPaint(
          painter: MiniMapPainter(), child: SizedBox.expand()));
}

class PauseMenu extends StatelessWidget {
  const PauseMenu({
    super.key,
    required this.score,
    required this.clock,
    required this.onResume,
    required this.onFormation,
    required this.onSettings,
    required this.onQuit,
  });

  final String score;
  final String clock;
  final VoidCallback onResume;
  final VoidCallback onFormation;
  final VoidCallback onSettings;
  final VoidCallback onQuit;

  @override
  Widget build(BuildContext context) => Stack(children: [
        Positioned.fill(
            child: Container(
                color: const Color(0x9D020914),
                child: const CustomPaint(painter: StadiumGlowPainter()))),
        Center(
            child: SingleChildScrollView(
                padding: const EdgeInsets.all(24),
                child: Container(
                    width: 340,
                    padding: const EdgeInsets.all(18),
                    decoration: BoxDecoration(
                        color: const Color(0xF2071728),
                        borderRadius: BorderRadius.circular(20),
                        border: Border.all(color: cyan)),
                    child: Column(mainAxisSize: MainAxisSize.min, children: [
                      const Text('FC 2026',
                          style: TextStyle(
                              color: cyan,
                              fontSize: 20,
                              fontWeight: FontWeight.w900,
                              fontStyle: FontStyle.italic)),
                      const SizedBox(height: 10),
                      Row(
                          mainAxisAlignment: MainAxisAlignment.spaceAround,
                          children: [
                            ClubCrest('RMA', gold),
                            Text(score,
                                style: const TextStyle(
                                    fontSize: 25, fontWeight: FontWeight.w900)),
                            ClubCrest('FCB', const Color(0xFFFF667A))
                          ]),
                      const SizedBox(height: 4),
                      Text(clock,
                          style: const TextStyle(color: muted, fontSize: 11)),
                      const SizedBox(height: 15),
                      _menuButton('RESUME', onResume),
                      const SizedBox(height: 7),
                      _menuButton('FORMATION', onFormation),
                      const SizedBox(height: 7),
                      _menuButton('SETTINGS', onSettings),
                      const SizedBox(height: 7),
                      _menuButton('QUIT MATCH', onQuit),
                    ])))),
      ]);

  Widget _menuButton(String label, VoidCallback onTap) => SizedBox(
      width: double.infinity,
      height: 46,
      child: OutlinedButton(
          onPressed: onTap,
          style: OutlinedButton.styleFrom(
              side: const BorderSide(color: cyan),
              foregroundColor: Colors.white,
              backgroundColor: const Color(0x66102134),
              shape: RoundedRectangleBorder(
                  borderRadius: BorderRadius.circular(10))),
          child: Text(label,
              style: const TextStyle(
                  fontWeight: FontWeight.w900, letterSpacing: .5))));
}
