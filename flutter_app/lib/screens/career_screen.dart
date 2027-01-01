import 'package:flutter/material.dart';

import '../models/club_player.dart';
import '../theme/game_theme.dart';
import '../widgets/game_buttons.dart';
import '../widgets/game_widgets.dart';
import '../widgets/segmented_tabs.dart';

class CareerScreen extends StatelessWidget {
  const CareerScreen({
    super.key,
    required this.selectedTab,
    required this.transferBudget,
    required this.scoutedPlayer,
    required this.onSelectTab,
    required this.onSquad,
    required this.onContinue,
    required this.onTransfer,
  });

  final int selectedTab;
  final int transferBudget;
  final String? scoutedPlayer;
  final ValueChanged<int> onSelectTab;
  final VoidCallback onSquad;
  final VoidCallback onContinue;
  final void Function(ClubPlayer player, int fee) onTransfer;

  @override
  Widget build(BuildContext context) => GamePage(
        eyebrow: 'SEASON 2025/26  •  MANAGER LEVEL 12',
        title: 'Career',
        children: [
          SegmentedTabs(
              labels: const ['OVERVIEW', 'STANDINGS', 'FIXTURES', 'TRANSFERS'],
              selected: selectedTab,
              onSelect: onSelectTab),
          const SizedBox(height: 12),
          if (selectedTab == 0) ...[
            Row(children: [
              Expanded(child: _careerSummary()),
              const SizedBox(width: 9),
              Expanded(child: _fixtureSummary()),
            ]),
            const SizedBox(height: 11),
            SectionTitle('SEASON SNAPSHOT', 'FULL TABLE', () => onSelectTab(1)),
            const SizedBox(height: 7),
            _standingsTable(compact: true),
            const SizedBox(height: 11),
            Row(children: [
              Expanded(child: _careerAction(Icons.groups, 'SQUAD', onSquad)),
              const SizedBox(width: 8),
              Expanded(
                  child: _careerAction(
                      Icons.calendar_month, 'CALENDAR', () => onSelectTab(2))),
              const SizedBox(width: 8),
              Expanded(
                  child: _careerAction(
                      Icons.swap_horiz, 'TRANSFERS', () => onSelectTab(3))),
            ]),
          ] else if (selectedTab == 1)
            _standingsTable()
          else if (selectedTab == 2)
            _fixtures()
          else
            _transfers(),
        ],
      );

  Widget _careerSummary() =>
      GamePanel(Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
        PageEyebrow('SEASON 2025/26'),
        ClubCrest('RMA', gold),
        const SizedBox(height: 7),
        const Text('Real Madrid',
            style: TextStyle(fontWeight: FontWeight.w900, fontSize: 15)),
        const SizedBox(height: 3),
        const Text('1st  •  La Liga',
            style: TextStyle(color: muted, fontSize: 10)),
        const SizedBox(height: 10),
        const Text('TRANSFER BUDGET',
            style: TextStyle(
                color: muted, fontSize: 10, fontWeight: FontWeight.w800)),
        const SizedBox(height: 3),
        Text('€${formatAmount(transferBudget)}',
            style: const TextStyle(
                color: gold, fontSize: 13, fontWeight: FontWeight.w900)),
      ]));

  Widget _fixtureSummary() =>
      GamePanel(Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
        PageEyebrow('NEXT FIXTURE'),
        const SizedBox(height: 7),
        const Text('REAL MADRID',
            style: TextStyle(fontWeight: FontWeight.w900, fontSize: 12)),
        const Padding(
            padding: EdgeInsets.symmetric(vertical: 4),
            child: Text('VS',
                style: TextStyle(color: cyan, fontWeight: FontWeight.w900))),
        const Text('BARCELONA',
            style: TextStyle(fontWeight: FontWeight.w900, fontSize: 12)),
        const SizedBox(height: 5),
        const Text('APR 26, 2026', style: TextStyle(color: muted, fontSize: 9)),
        const SizedBox(height: 8),
        SizedBox(
            width: double.infinity, child: SmallButton('CONTINUE', onContinue)),
      ]));

  Widget _standingsTable({bool compact = false}) => GamePanel(Column(children: [
        _tableRow('POS', 'CLUB', 'P', 'PTS', header: true),
        _tableRow('1', 'Real Madrid', '32', '78', highlight: true),
        _tableRow('2', 'Barcelona', '32', '74'),
        _tableRow('3', 'Atlético Madrid', '32', '67'),
        if (!compact) ...[
          _tableRow('4', 'Athletic Club', '32', '60'),
          _tableRow('5', 'Girona', '32', '56'),
          _tableRow('6', 'Real Sociedad', '32', '52'),
        ],
      ]));

  Widget _tableRow(String pos, String club, String played, String points,
          {bool header = false, bool highlight = false}) =>
      Padding(
        padding: const EdgeInsets.symmetric(vertical: 8),
        child: Row(children: [
          SizedBox(
              width: 36,
              child: Text(pos,
                  style: TextStyle(
                      color: header
                          ? muted
                          : highlight
                              ? cyan
                              : Colors.white,
                      fontSize: header ? 8 : 10,
                      fontWeight: FontWeight.w900))),
          Expanded(
              child: Text(club,
                  style: TextStyle(
                      color: header ? muted : Colors.white,
                      fontSize: header ? 8 : 10,
                      fontWeight: header || highlight
                          ? FontWeight.w900
                          : FontWeight.w600))),
          SizedBox(
              width: 34,
              child: Text(played,
                  textAlign: TextAlign.center,
                  style: TextStyle(
                      color: header ? muted : Colors.white,
                      fontSize: header ? 8 : 10))),
          SizedBox(
              width: 34,
              child: Text(points,
                  textAlign: TextAlign.right,
                  style: TextStyle(
                      color: header
                          ? muted
                          : highlight
                              ? cyan
                              : Colors.white,
                      fontSize: header ? 8 : 10,
                      fontWeight: FontWeight.w900))),
        ]),
      );

  Widget _fixtures() => Column(children: [
        _fixtureTile(
            'APR 26  •  20:00', 'Real Madrid', 'Barcelona', 'EL CLÁSICO'),
        const SizedBox(height: 8),
        _fixtureTile('MAY 03  •  18:30', 'Valencia', 'Real Madrid', 'AWAY'),
        const SizedBox(height: 8),
        _fixtureTile('MAY 10  •  20:00', 'Real Madrid', 'Sevilla', 'HOME'),
      ]);

  Widget _fixtureTile(String date, String home, String away, String tag) =>
      GamePanel(Row(children: [
        SizedBox(
            width: 83,
            child: Text(date,
                style: const TextStyle(
                    color: muted, fontSize: 10, fontWeight: FontWeight.w800))),
        Expanded(
            child:
                Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Text(home,
              style:
                  const TextStyle(fontWeight: FontWeight.w900, fontSize: 11)),
          const Text('vs', style: TextStyle(color: cyan, fontSize: 9)),
          Text(away,
              style: const TextStyle(fontWeight: FontWeight.w900, fontSize: 11))
        ])),
        GameBadge(tag, cyan),
      ]));

  Widget _transfers() => Column(children: [
        GamePanel(Row(children: [
          const Expanded(
              child: Text('Transfer budget', style: TextStyle(color: muted))),
          Text('€${(transferBudget / 1000000).toStringAsFixed(1)}M',
              style: const TextStyle(color: gold, fontWeight: FontWeight.w900))
        ])),
        const SizedBox(height: 8),
        _transferCard(
            const ClubPlayer(
                'Alphonso Davies', 'DAVIES', 'LB', 88, 95, 66, 81, 100),
            club: 'Bayern Munich',
            fee: 55000000),
        const SizedBox(height: 8),
        _transferCard(
            const ClubPlayer(
                'Florian Wirtz', 'WIRTZ', 'CAM', 91, 82, 85, 91, 100),
            club: 'Leverkusen',
            fee: 92000000),
        const SizedBox(height: 8),
        _transferCard(
            const ClubPlayer(
                'Lautaro Martínez', 'LAUTARO', 'ST', 90, 84, 91, 78, 100),
            club: 'Inter',
            fee: 78000000),
      ]);

  Widget _transferCard(ClubPlayer player,
      {required String club, required int fee}) {
    final name = player.name;
    final details = '${player.role}  •  $club';
    return GamePanel(Row(children: [
      PlayerAvatar(name.substring(0, 2).toUpperCase(), cyan, 44),
      const SizedBox(width: 10),
      Expanded(
          child:
              Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
        Text(name,
            style: const TextStyle(fontWeight: FontWeight.w900, fontSize: 12)),
        Text(details, style: const TextStyle(color: muted, fontSize: 10))
      ])),
      Column(crossAxisAlignment: CrossAxisAlignment.end, children: [
        Text('${player.rating} OVR',
            style: const TextStyle(
                color: cyan, fontWeight: FontWeight.w900, fontSize: 10)),
        Text('€${(fee / 1000000).toStringAsFixed(0)}M',
            style: const TextStyle(
                color: gold, fontWeight: FontWeight.w900, fontSize: 11))
      ]),
      const SizedBox(width: 8),
      // The shell remembers the scouted name across tab changes.
      // Both actions use the same callback.
      SmallButton(scoutedPlayer == name ? 'SIGN' : 'SCOUT',
          () => onTransfer(player, fee)),
    ]));
  }

  Widget _careerAction(IconData icon, String text, VoidCallback onTap) =>
      InkWell(
        onTap: onTap,
        borderRadius: BorderRadius.circular(15),
        child: Container(
            height: 72,
            decoration: panelDecoration(radius: 15),
            child:
                Column(mainAxisAlignment: MainAxisAlignment.center, children: [
              Icon(icon, color: cyan, size: 22),
              const SizedBox(height: 5),
              Text(text,
                  style: const TextStyle(
                      fontSize: 10, fontWeight: FontWeight.w900))
            ])),
      );
}
