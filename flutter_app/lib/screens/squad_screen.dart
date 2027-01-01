import 'package:flutter/material.dart';

import '../models/club_player.dart';
import '../theme/game_theme.dart';
import '../widgets/game_buttons.dart';
import '../widgets/game_painters.dart';
import '../widgets/game_widgets.dart';

class SquadScreen extends StatelessWidget {
  const SquadScreen({
    super.key,
    required this.lineup,
    required this.bench,
    required this.formation,
    required this.tacticalStyle,
    required this.teamRating,
    required this.selectedPlayerIndex,
    required this.onSelectPlayer,
    required this.onSubstitute,
    required this.onEditTactics,
    required this.onEditRoles,
    required this.onAutoSelect,
    required this.onEditBench,
  });

  final List<ClubPlayer> lineup;
  final List<ClubPlayer> bench;
  final String formation;
  final String tacticalStyle;
  final int teamRating;
  final int selectedPlayerIndex;
  final ValueChanged<int> onSelectPlayer;
  final ValueChanged<ClubPlayer> onSubstitute;
  final VoidCallback onEditTactics;
  final VoidCallback onEditRoles;
  final VoidCallback onAutoSelect;
  final VoidCallback onEditBench;

  @override
  Widget build(BuildContext context) {
    final points = _formationPoints();
    final pitchWidth = MediaQuery.sizeOf(context).width - 48;
    return GamePage(
      eyebrow: 'REAL MADRID  •  FORMATION $formation  •  $tacticalStyle',
      title: 'My Squad',
      children: [
        Row(children: [
          const Expanded(
              child: Text('Starting XI',
                  style: TextStyle(color: muted, fontSize: 12))),
          GameBadge('OVR $teamRating', cyan),
        ]),
        const SizedBox(height: 10),
        Container(
          height: 430,
          padding: const EdgeInsets.symmetric(vertical: 16, horizontal: 8),
          decoration: BoxDecoration(
            borderRadius: BorderRadius.circular(18),
            border: Border.all(color: const Color(0xFF21754B)),
            gradient: const LinearGradient(colors: [
              Color(0xFF0B653D),
              Color(0xFF08452D),
              Color(0xFF073A2B)
            ]),
          ),
          child: Stack(children: [
            const Positioned.fill(child: CustomPaint(painter: PitchPainter())),
            // Formation points are indexed by lineup slot. A shorter formation
            // will fail here when the last starter is placed.
            ...List.generate(lineup.length, (i) {
              return Positioned(
                left: points[i].dx * pitchWidth - 29,
                top: points[i].dy * 398 - 39,
                child: _squadCard(i),
              );
            }),
          ]),
        ),
        const SizedBox(height: 12),
        Row(children: [
          Expanded(child: OutlineAction('TACTICS', Icons.tune, onEditTactics)),
          const SizedBox(width: 8),
          Expanded(
              child: OutlineAction('ROLES', Icons.badge_outlined, onEditRoles)),
          const SizedBox(width: 8),
          Expanded(
              child: OutlineAction(
                  'AUTO SELECT', Icons.auto_fix_high, onAutoSelect)),
        ]),
        const SizedBox(height: 14),
        SectionTitle('SUBSTITUTES', 'EDIT', onEditBench),
        const SizedBox(height: 8),
        SizedBox(
            height: 102,
            child: ListView.separated(
              scrollDirection: Axis.horizontal,
              itemCount: bench.length,
              separatorBuilder: (_, __) => const SizedBox(width: 8),
              itemBuilder: (context, i) => _benchCard(context, bench[i]),
            )),
      ],
    );
  }

  Widget _squadCard(int index) {
    final player = lineup[index];
    return InkWell(
      onTap: () => onSelectPlayer(index),
      borderRadius: BorderRadius.circular(12),
      child: Container(
        width: 58,
        height: 78,
        padding: const EdgeInsets.all(5),
        decoration: BoxDecoration(
          borderRadius: BorderRadius.circular(12),
          gradient: const LinearGradient(
              begin: Alignment.topLeft,
              end: Alignment.bottomRight,
              colors: [
                Color(0xFF38DFFF),
                Color(0xFF0A5D82),
                Color(0xFF082D4C)
              ]),
          border: Border.all(
              color: index == selectedPlayerIndex
                  ? Colors.white
                  : const Color(0xFF64E6FF),
              width: index == selectedPlayerIndex ? 2 : 1),
          boxShadow: [
            BoxShadow(color: cyan.withValues(alpha: .18), blurRadius: 8)
          ],
        ),
        child: Column(children: [
          Row(mainAxisAlignment: MainAxisAlignment.spaceBetween, children: [
            Text('${player.rating}',
                style:
                    const TextStyle(fontSize: 12, fontWeight: FontWeight.w900)),
            Flexible(
                child: FittedBox(
                    fit: BoxFit.scaleDown,
                    child: Text(player.role,
                        style: const TextStyle(
                            fontSize: 10, fontWeight: FontWeight.w900)))),
          ]),
          Expanded(
              child: Icon(Icons.person,
                  color: Colors.white.withValues(alpha: .86), size: 30)),
          Text(player.shortName,
              maxLines: 1,
              overflow: TextOverflow.ellipsis,
              style:
                  const TextStyle(fontSize: 10, fontWeight: FontWeight.w900)),
        ]),
      ),
    );
  }

  Widget _benchCard(BuildContext context, ClubPlayer player) => InkWell(
        onTap: () => showDialog<void>(
          context: context,
          builder: (context) => AlertDialog(
            backgroundColor: dialogBackground,
            title: Text(player.name),
            content:
                Text('${player.roleAndRating}\nFitness ${player.fitness}%'),
            actions: [
              TextButton(
                  onPressed: () => Navigator.pop(context),
                  child: const Text('CLOSE')),
              FilledButton(
                  onPressed: () {
                    Navigator.pop(context);
                    onSubstitute(player);
                  },
                  child: const Text('SUB IN')),
            ],
          ),
        ),
        child: Container(
            width: 138,
            padding: const EdgeInsets.all(9),
            decoration: panelDecoration(),
            child: Row(children: [
              PlayerAvatar(player.role, cyan, 42),
              const SizedBox(width: 8),
              Expanded(
                  child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      mainAxisAlignment: MainAxisAlignment.center,
                      children: [
                    Text('${player.rating}  ${player.role}',
                        style: const TextStyle(
                            fontWeight: FontWeight.w900, fontSize: 11)),
                    Text(player.shortName,
                        maxLines: 1,
                        overflow: TextOverflow.ellipsis,
                        style: const TextStyle(fontSize: 10, color: muted)),
                  ])),
            ])),
      );

  List<Offset> _formationPoints() => switch (formation) {
        '4-4-2' => const [
            Offset(.50, .90),
            Offset(.16, .70),
            Offset(.39, .73),
            Offset(.61, .73),
            Offset(.84, .70),
            Offset(.16, .48),
            Offset(.39, .51),
            Offset(.61, .51),
            Offset(.84, .48),
            Offset(.37, .23),
            Offset(.63, .23),
          ],
        '3-5-2' => const [
            Offset(.50, .90),
            Offset(.25, .70),
            Offset(.50, .73),
            Offset(.75, .70),
            Offset(.12, .49),
            Offset(.32, .51),
            Offset(.50, .47),
            Offset(.68, .51),
            Offset(.88, .49),
            Offset(.38, .23),
            Offset(.62, .23),
          ],
        _ => const [
            Offset(.50, .90),
            Offset(.16, .70),
            Offset(.39, .73),
            Offset(.61, .73),
            Offset(.84, .70),
            Offset(.31, .49),
            Offset(.51, .53),
            Offset(.70, .47),
            Offset(.18, .24),
            Offset(.50, .19),
            Offset(.82, .24),
          ],
      };
}
