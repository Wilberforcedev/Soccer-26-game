import 'package:flutter/material.dart';

import '../theme/game_theme.dart';
import '../widgets/game_buttons.dart';
import '../widgets/game_painters.dart';
import '../widgets/game_widgets.dart';

class PreMatchScreen extends StatelessWidget {
  const PreMatchScreen({
    super.key,
    required this.enteredTournament,
    required this.formation,
    required this.onKickoff,
  });

  final String? enteredTournament;
  final String formation;
  final VoidCallback onKickoff;

  @override
  Widget build(BuildContext context) => GamePage(
        // Home and Tournaments share this screen. If a cup title persists after
        // returning home, check when the shell clears enteredTournament.
        eyebrow: enteredTournament == null
            ? 'LA LIGA  •  MATCHDAY 32'
            : '${enteredTournament!.toUpperCase()}  •  ROUND OF 16',
        title: enteredTournament == null ? 'El Clásico' : 'Tournament Match',
        children: [
          Container(
              height: 258,
              decoration: BoxDecoration(
                  borderRadius: BorderRadius.circular(20),
                  border: Border.all(color: line),
                  gradient: const LinearGradient(
                      begin: Alignment.topCenter,
                      end: Alignment.bottomCenter,
                      colors: [
                        Color(0xFF174B70),
                        Color(0xFF0A223A),
                        Color(0xFF061321)
                      ])),
              child: Stack(children: [
                const Positioned.fill(
                    child: CustomPaint(painter: StadiumGlowPainter())),
                Positioned(
                  left: 0,
                  bottom: 0,
                  child: Image.asset(
                    'assets/images/fictional_player.webp',
                    width: 148,
                    height: 220,
                    fit: BoxFit.contain,
                    alignment: Alignment.bottomCenter,
                  ),
                ),
                Positioned(
                  right: 0,
                  bottom: 0,
                  child: Image.asset(
                    'assets/images/opponent_player.webp',
                    width: 148,
                    height: 220,
                    fit: BoxFit.contain,
                    alignment: Alignment.bottomCenter,
                  ),
                ),
                const Center(
                    child: Text('VS',
                        style: TextStyle(
                            fontSize: 36,
                            fontWeight: FontWeight.w900,
                            color: Colors.white,
                            shadows: [Shadow(color: cyan, blurRadius: 22)]))),
                Positioned(
                    left: 16,
                    bottom: 14,
                    child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          ClubCrest('RMA', gold),
                          const SizedBox(height: 5),
                          const Text('REAL MADRID',
                              style: TextStyle(
                                  fontWeight: FontWeight.w900, fontSize: 11))
                        ])),
                Positioned(
                    right: 16,
                    bottom: 14,
                    child: Column(
                        crossAxisAlignment: CrossAxisAlignment.end,
                        children: [
                          ClubCrest('FCB', const Color(0xFFFF667A)),
                          const SizedBox(height: 5),
                          const Text('BARCELONA',
                              style: TextStyle(
                                  fontWeight: FontWeight.w900, fontSize: 11))
                        ])),
              ])),
          const SizedBox(height: 10),
          Row(children: [
            Expanded(child: GameBadge(formation, cyan)),
            const SizedBox(width: 8),
            Expanded(child: GameBadge('24°C  •  CLEAR', cyan)),
            const SizedBox(width: 8),
            Expanded(child: GameBadge('62,000 FANS', cyan))
          ]),
          const SizedBox(height: 9),
          GamePanel(Row(children: [
            const Expanded(
                child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                  Text('SANTIAGO BERNABÉU',
                      style:
                          TextStyle(fontWeight: FontWeight.w900, fontSize: 11)),
                  SizedBox(height: 4),
                  Text('Madrid, Spain  •  Referee: J. Hernández',
                      style: TextStyle(color: muted, fontSize: 9))
                ])),
            ClubCrest('RMA', gold)
          ])),
          const SizedBox(height: 12),
          Center(
              child: ActionButton(
                  'PLAY MATCH', Icons.play_arrow_rounded, onKickoff)),
        ],
      );
}
