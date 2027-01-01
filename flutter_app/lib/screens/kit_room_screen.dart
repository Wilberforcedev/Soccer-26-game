import 'package:flutter/material.dart';

import '../theme/game_theme.dart';
import '../widgets/game_buttons.dart';
import '../widgets/game_painters.dart';
import '../widgets/game_widgets.dart';
import '../widgets/segmented_tabs.dart';

class KitRoomScreen extends StatelessWidget {
  const KitRoomScreen({
    super.key,
    required this.selectedKit,
    required this.equippedKit,
    required this.onSelect,
    required this.onEquip,
  });

  final int selectedKit;
  final int equippedKit;
  final ValueChanged<int> onSelect;
  final VoidCallback onEquip;

  static const kits = [
    (name: 'Home', color: Colors.white, stripes: true),
    (name: 'Away', color: Color(0xFF101C2B), stripes: false),
    (name: 'Third', color: Color(0xFF6546B5), stripes: true),
    (name: 'Goalkeeper', color: Color(0xFF00A898), stripes: false),
    (name: 'Retro', color: Color(0xFFB58B55), stripes: true),
    (name: 'Training', color: Color(0xFF00A7D8), stripes: false),
  ];

  @override
  Widget build(BuildContext context) => GamePage(
        eyebrow: 'REAL MADRID  •  6 / 6 KITS',
        title: 'Kit Room',
        children: [
          SegmentedTabs(
              labels: const ['HOME', 'AWAY', 'THIRD', 'GK'],
              selected: selectedKit % 4,
              onSelect: onSelect),
          const SizedBox(height: 12),
          Container(
            height: 335,
            decoration: BoxDecoration(
              borderRadius: BorderRadius.circular(20),
              border: Border.all(color: line),
              gradient: const LinearGradient(
                  begin: Alignment.topCenter,
                  end: Alignment.bottomCenter,
                  colors: [
                    Color(0xFF113550),
                    Color(0xFF061321),
                    Color(0xFF091A2A)
                  ]),
            ),
            child: Stack(children: [
              const Positioned.fill(
                  child: CustomPaint(painter: StadiumGlowPainter())),
              Align(
                  alignment: Alignment.center,
                  child: _jersey(selectedKit, 178)),
              Positioned(
                  left: 6,
                  top: 0,
                  bottom: 0,
                  child: Center(
                      // Dart's % wraps the first kit back to the last one.
                      child: GameIconButton(Icons.chevron_left,
                          () => onSelect((selectedKit - 1) % kits.length)))),
              Positioned(
                  right: 6,
                  top: 0,
                  bottom: 0,
                  child: Center(
                      child: GameIconButton(Icons.chevron_right,
                          () => onSelect((selectedKit + 1) % kits.length)))),
              Positioned(
                  left: 15,
                  top: 14,
                  child: GameBadge(
                      '${kits[selectedKit].name.toUpperCase()} KIT', cyan)),
              // The arrows and thumbnails only change the preview. The shell
              // updates equippedKit when the user taps Equip.
              if (equippedKit == selectedKit)
                Positioned(
                    right: 14,
                    top: 14,
                    child: GameBadge('EQUIPPED', const Color(0xFF18D888))),
            ]),
          ),
          const SizedBox(height: 12),
          SizedBox(
              height: 86,
              child: ListView.separated(
                scrollDirection: Axis.horizontal,
                itemCount: kits.length,
                separatorBuilder: (_, __) => const SizedBox(width: 8),
                itemBuilder: (_, i) => InkWell(
                  onTap: () => onSelect(i),
                  child: Container(
                      width: 73,
                      decoration: BoxDecoration(
                          color: const Color(0xD9091B2C),
                          borderRadius: BorderRadius.circular(14),
                          border: Border.all(
                              color: i == selectedKit ? cyan : line,
                              width: i == selectedKit ? 2 : 1)),
                      child: Center(child: _jersey(i, 54))),
                ),
              )),
          const SizedBox(height: 12),
          Center(
              child: ActionButton(
                  equippedKit == selectedKit ? 'EQUIPPED' : 'EQUIP KIT',
                  Icons.checkroom,
                  onEquip)),
        ],
      );

  Widget _jersey(int kit, double size) => SizedBox.square(
        dimension: size,
        child: CustomPaint(
          painter: JerseyPainter(
            color: kits[kit].color,
            stripes: kits[kit].stripes,
          ),
        ),
      );
}
