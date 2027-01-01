import 'package:flutter/material.dart';

import '../models/club_player.dart';
import '../theme/game_theme.dart';
import '../widgets/game_buttons.dart';
import '../widgets/game_widgets.dart';

class PlayerScreen extends StatelessWidget {
  const PlayerScreen({
    super.key,
    required this.player,
    required this.isCaptain,
    required this.onSwap,
    required this.onTrain,
    required this.onDetails,
  });

  final ClubPlayer player;
  final bool isCaptain;
  final VoidCallback onSwap;
  final VoidCallback onTrain;
  final VoidCallback onDetails;

  @override
  Widget build(BuildContext context) {
    return GamePage(
      eyebrow: 'PLAYER PROFILE  •  REAL MADRID',
      title: player.name,
      children: [
        Container(
          padding: const EdgeInsets.all(14),
          decoration: panelDecoration(radius: 20),
          child: IntrinsicHeight(
              child: Row(
                  crossAxisAlignment: CrossAxisAlignment.stretch,
                  children: [
                Expanded(flex: 4, child: _playerCard()),
                const SizedBox(width: 12),
                Expanded(flex: 5, child: _attributes()),
              ])),
        ),
        const SizedBox(height: 14),
        Row(children: [
          Expanded(child: ActionButton('SWAP', Icons.swap_horiz, onSwap)),
          const SizedBox(width: 8),
          Expanded(
              child:
                  OutlineAction('TRAIN · 10K', Icons.fitness_center, onTrain)),
          const SizedBox(width: 8),
          Expanded(
              child: OutlineAction('DETAILS', Icons.info_outline, onDetails)),
        ]),
      ],
    );
  }

  Widget _playerCard() => Container(
        constraints: const BoxConstraints(minHeight: 285),
        decoration: BoxDecoration(
          borderRadius: BorderRadius.circular(17),
          border: Border.all(color: cyan.withValues(alpha: .55)),
          gradient: const LinearGradient(
              begin: Alignment.topCenter,
              end: Alignment.bottomCenter,
              colors: [
                Color(0xFF155880),
                Color(0xFF092744),
                Color(0xFF071626)
              ]),
        ),
        child: Stack(children: [
          Positioned(
              right: 0, bottom: 0, child: const PlayerSilhouette(size: 175)),
          Padding(
              padding: const EdgeInsets.all(12),
              child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text('${player.rating}',
                        style: const TextStyle(
                            fontSize: 34, fontWeight: FontWeight.w900)),
                    Text(player.role,
                        style: const TextStyle(
                            color: cyan, fontWeight: FontWeight.w900)),
                    const Spacer(),
                    Text(isCaptain ? 'CAPTAIN  •  REAL MADRID' : 'REAL MADRID',
                        style: const TextStyle(
                            fontWeight: FontWeight.w900, fontSize: 10)),
                    const SizedBox(height: 4),
                    Text(
                        'AGE     ${player.age}\nHEIGHT  ${player.heightCm} cm\nFOOT    ${player.preferredFoot.toUpperCase()}',
                        style: const TextStyle(
                            color: Color(0xFFD0DEEA),
                            fontSize: 10,
                            height: 1.7)),
                  ])),
        ]),
      );

  Widget _attributes() =>
      Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
        _statRow('PAC', player.pace),
        _statRow('SHO', player.shooting),
        _statRow('PAS', player.passing),
        _statRow('DRI', player.dribbling),
        _statRow('DEF', player.defending),
        _statRow('PHY', player.physical),
        const SizedBox(height: 12),
        const Text('FITNESS',
            style: TextStyle(
                fontSize: 10,
                color: muted,
                fontWeight: FontWeight.w900,
                letterSpacing: 1)),
        const SizedBox(height: 6),
        ClipRRect(
            borderRadius: BorderRadius.circular(8),
            child: LinearProgressIndicator(
                value: player.fitness / 100,
                minHeight: 10,
                color: const Color(0xFF18D888),
                backgroundColor: const Color(0xFF173447))),
        const SizedBox(height: 5),
        Text('${player.fitness}%',
            style: const TextStyle(
                color: Color(0xFF18D888),
                fontWeight: FontWeight.w900,
                fontSize: 10)),
      ]);

  Widget _statRow(String label, int value) => Padding(
        padding: const EdgeInsets.symmetric(vertical: 7),
        child: Row(children: [
          SizedBox(
              width: 35,
              child: Text(label,
                  style: const TextStyle(
                      color: muted,
                      fontSize: 10,
                      fontWeight: FontWeight.w800))),
          Expanded(
              child: ClipRRect(
                  borderRadius: BorderRadius.circular(5),
                  child: LinearProgressIndicator(
                      // A maxed attribute is 99, so its bar should reach the end.
                      value: value / 99,
                      minHeight: 6,
                      color: cyan,
                      backgroundColor: const Color(0xFF173447)))),
          const SizedBox(width: 8),
          Text('$value',
              style:
                  const TextStyle(fontWeight: FontWeight.w900, fontSize: 11)),
        ]),
      );
}
