import 'package:flutter/material.dart';

import '../theme/game_theme.dart';
import '../widgets/game_buttons.dart';
import '../widgets/game_painters.dart';
import '../widgets/game_widgets.dart';

class HomeScreen extends StatelessWidget {
  const HomeScreen({
    super.key,
    required this.teamRating,
    required this.formation,
    required this.onPlay,
    required this.onCareer,
    required this.onTournaments,
    required this.onSquad,
  });

  final int teamRating;
  final String formation;
  final VoidCallback onPlay;
  final VoidCallback onCareer;
  final VoidCallback onTournaments;
  final VoidCallback onSquad;

  @override
  Widget build(BuildContext context) => GamePage(
        eyebrow: 'MATCHDAY 32  •  LA LIGA',
        title: 'The next chapter\nstarts here.',
        children: [
          _homeFeature(),
          const SizedBox(height: 12),
          Row(children: [
            Expanded(
                child: _quickMode(
                    Icons.sports_soccer, 'PLAY MATCH', 'Kick off now', onPlay)),
            const SizedBox(width: 9),
            Expanded(
                child: _quickMode(
                    Icons.emoji_events, 'CAREER', 'Season 2025/26', onCareer)),
          ]),
          const SizedBox(height: 12),
          Row(children: [
            Expanded(
                child: _quickMode(Icons.emoji_events_outlined, 'TOURNAMENTS',
                    '5 competitions', onTournaments)),
            const SizedBox(width: 9),
            Expanded(
                child: _quickMode(Icons.groups_rounded, 'MY SQUAD',
                    'OVR $teamRating  •  $formation', onSquad)),
          ]),
          const SizedBox(height: 12),
          // View Fixture and Play Match both open the pre-match screen.
          SectionTitle('NEXT MATCH', 'VIEW FIXTURE', onPlay),
          const SizedBox(height: 8),
          _nextMatchCard(),
        ],
      );

  Widget _homeFeature() => Container(
        height: 202,
        clipBehavior: Clip.antiAlias,
        decoration: BoxDecoration(
          borderRadius: BorderRadius.circular(20),
          border: Border.all(color: const Color(0xFF1E7299)),
          gradient: const LinearGradient(
              begin: Alignment.topRight,
              end: Alignment.bottomLeft,
              colors: [
                Color(0xFF14517A),
                Color(0xFF09243B),
                Color(0xFF061322)
              ]),
        ),
        child: Stack(children: [
          const Positioned.fill(
              child: CustomPaint(painter: StadiumGlowPainter())),
          Positioned(
            right: -4,
            bottom: 0,
            child: IgnorePointer(
              child: Image.asset(
                'assets/images/fictional_player.webp',
                width: 155,
                height: 194,
                fit: BoxFit.contain,
                alignment: Alignment.bottomCenter,
              ),
            ),
          ),
          Positioned.fill(
            child: Padding(
              padding: const EdgeInsets.all(16),
              child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    GameBadge('ULTIMATE TEAM', cyan),
                    const Spacer(),
                    const Text('BUILD YOUR\nLEGACY',
                        style: TextStyle(
                            fontSize: 29,
                            height: .98,
                            letterSpacing: -.8,
                            fontWeight: FontWeight.w900)),
                    const SizedBox(height: 7),
                    const FittedBox(
                      fit: BoxFit.scaleDown,
                      child: Text('Every match moves you forward.',
                          style: TextStyle(
                              color: Color(0xFFC1D2E1), fontSize: 11)),
                    ),
                    const SizedBox(height: 11),
                    ActionButton(
                        'PLAY MATCH', Icons.play_arrow_rounded, onPlay),
                  ]),
            ),
          ),
        ]),
      );
  Widget _quickMode(
          IconData icon, String label, String sub, VoidCallback onTap) =>
      InkWell(
        onTap: onTap,
        borderRadius: BorderRadius.circular(16),
        child: Container(
          height: 82,
          padding: const EdgeInsets.all(12),
          decoration: panelDecoration(),
          child: Row(children: [
            IconTile(icon, cyan, 39),
            const SizedBox(width: 10),
            Expanded(
                child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    mainAxisAlignment: MainAxisAlignment.center,
                    children: [
                  Text(label,
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                      style: const TextStyle(
                          fontSize: 11, fontWeight: FontWeight.w900)),
                  const SizedBox(height: 4),
                  Text(sub,
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                      style: const TextStyle(fontSize: 10, color: muted)),
                ])),
          ]),
        ),
      );

  Widget _nextMatchCard() => GamePanel(
        Row(children: [
          ClubCrest('RMA', gold),
          const SizedBox(width: 9),
          const Expanded(
              child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                Text('REAL MADRID',
                    style:
                        TextStyle(fontWeight: FontWeight.w900, fontSize: 12)),
                SizedBox(height: 3),
                Text('SAT  •  20:00  •  SANTIAGO BERNABÉU',
                    maxLines: 1,
                    overflow: TextOverflow.ellipsis,
                    style: TextStyle(fontSize: 10, color: muted)),
              ])),
          ClubCrest('FCB', const Color(0xFFFF667A)),
        ]),
      );
}
