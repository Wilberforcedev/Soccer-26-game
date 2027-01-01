import 'package:flutter/material.dart';

import '../theme/game_theme.dart';
import '../widgets/game_buttons.dart';
import '../widgets/game_widgets.dart';

class TournamentsScreen extends StatelessWidget {
  const TournamentsScreen({
    super.key,
    required this.enteredTournament,
    required this.onEnter,
  });

  final String? enteredTournament;
  final ValueChanged<String> onEnter;

  @override
  Widget build(BuildContext context) => GamePage(
        eyebrow: 'COMPETE FOR GLORY',
        title: 'Tournaments',
        children: [
          _tournamentTile(Icons.emoji_events, 'UEFA Champions League',
              'ROUND OF 16  •  OVR 85+', cyan, 'ENTER'),
          const SizedBox(height: 9),
          _tournamentTile(Icons.shield, 'Copa del Rey',
              'QUARTER-FINAL  •  OVR 80+', gold, 'ENTER'),
          const SizedBox(height: 9),
          _tournamentTile(Icons.sports_soccer, 'Premier League',
              'FEATURED CUP  •  OVR 82+', const Color(0xFFC4A0FF), 'ENTER'),
          const SizedBox(height: 9),
          _tournamentTile(Icons.public, 'Club World Cup',
              'GROUP STAGE  •  OVR 84+', const Color(0xFFFF9C55), 'ENTER'),
          const SizedBox(height: 9),
          _tournamentTile(Icons.sports, 'Penalty Shootout',
              '5 SHOTS  •  ALL TEAMS', muted, 'PLAY'),
          const SizedBox(height: 12),
          Container(
              height: 130,
              decoration: BoxDecoration(
                  borderRadius: BorderRadius.circular(18),
                  border: Border.all(color: line),
                  gradient: const LinearGradient(
                      colors: [Color(0xFF0D2943), Color(0xFF081322)])),
              child: const Stack(children: [
                Positioned(
                    right: 14,
                    bottom: 4,
                    child: Icon(Icons.emoji_events,
                        size: 112, color: Color(0xFF91A9BE))),
                Positioned(
                    left: 15,
                    top: 20,
                    child: Text('ONE CLUB.\nONE DREAM.',
                        style: TextStyle(
                            fontSize: 18,
                            height: 1.05,
                            fontWeight: FontWeight.w900))),
                Positioned(
                    left: 15,
                    bottom: 16,
                    child: Text('THE ROAD TO THE FINAL',
                        style: TextStyle(
                            color: cyan,
                            fontSize: 10,
                            fontWeight: FontWeight.w900,
                            letterSpacing: 1.2)))
              ])),
        ],
      );
  Widget _tournamentTile(IconData icon, String title, String details,
          Color color, String action) =>
      InkWell(
        onTap: () => onEnter(title),
        borderRadius: BorderRadius.circular(15),
        child: Container(
            padding: const EdgeInsets.all(12),
            decoration: panelDecoration(radius: 15),
            child: Row(children: [
              IconTile(icon, color, 44),
              const SizedBox(width: 11),
              Expanded(
                  child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                    Text(title,
                        style: const TextStyle(
                            fontWeight: FontWeight.w900, fontSize: 12)),
                    const SizedBox(height: 4),
                    Text(details,
                        style: const TextStyle(
                            color: muted,
                            fontSize: 10,
                            fontWeight: FontWeight.w700))
                  ])),
              // The title doubles as the saved selection. Two cups with the
              // same title would both display Continue.
              SmallButton(enteredTournament == title ? 'CONTINUE' : action,
                  () => onEnter(title)),
            ])),
      );
}
