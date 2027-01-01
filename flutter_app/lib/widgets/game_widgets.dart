import 'package:flutter/material.dart';

import '../theme/game_theme.dart';
import 'game_painters.dart';

String formatAmount(int value) => value
    .toString()
    .replaceAllMapped(RegExp(r'\B(?=(\d{3})+(?!\d))'), (match) => ',');

BoxDecoration panelDecoration({double radius = 16}) => BoxDecoration(
    color: panel,
    borderRadius: BorderRadius.circular(radius),
    border: Border.all(color: line));

class GamePage extends StatelessWidget {
  const GamePage({
    super.key,
    required this.title,
    this.eyebrow,
    required this.children,
  });

  final String title;
  final String? eyebrow;
  final List<Widget> children;

  @override
  Widget build(BuildContext context) => ListView(
        padding: const EdgeInsets.fromLTRB(16, 13, 16, 22),
        children: [
          if (eyebrow != null) PageEyebrow(eyebrow!),
          Text(title,
              style: const TextStyle(
                  fontSize: 24,
                  height: 1.05,
                  fontWeight: FontWeight.w900,
                  letterSpacing: -.5)),
          const SizedBox(height: 14),
          // This list scrolls vertically. Give nested horizontal lists, such as the
          // squad bench, a finite height so their viewports can lay out.
          ...children,
        ],
      );
}

class PageEyebrow extends StatelessWidget {
  const PageEyebrow(this.text, {super.key});

  final String text;

  @override
  Widget build(BuildContext context) => Padding(
        padding: const EdgeInsets.only(bottom: 6),
        child: Text(text.toUpperCase(),
            style: const TextStyle(
                color: cyan,
                fontSize: 10,
                fontWeight: FontWeight.w900,
                letterSpacing: 1.5)),
      );
}

class SectionTitle extends StatelessWidget {
  const SectionTitle(this.title, this.action, this.onTap, {super.key});

  final String title;
  final String action;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) => Row(children: [
        Expanded(
            child: Text(title,
                style: const TextStyle(
                    fontSize: 11,
                    fontWeight: FontWeight.w900,
                    letterSpacing: .8))),
        TextButton(
            onPressed: onTap,
            child: Text(action,
                style: const TextStyle(
                    color: cyan, fontSize: 10, fontWeight: FontWeight.w900)))
      ]);
}

class GamePanel extends StatelessWidget {
  const GamePanel(this.child, {super.key});

  final Widget child;

  @override
  Widget build(BuildContext context) => Container(
      padding: const EdgeInsets.all(13),
      decoration: panelDecoration(),
      child: child);
}

class GameBadge extends StatelessWidget {
  const GameBadge(this.label, this.color, {super.key});

  final String label;
  final Color color;

  @override
  Widget build(BuildContext context) => Container(
      padding: const EdgeInsets.symmetric(horizontal: 9, vertical: 6),
      decoration: BoxDecoration(
          color: color.withValues(alpha: .12),
          border: Border.all(color: color.withValues(alpha: .5)),
          borderRadius: BorderRadius.circular(20)),
      child: Text(label,
          maxLines: 1,
          overflow: TextOverflow.ellipsis,
          style: TextStyle(
              color: color,
              fontSize: 10,
              fontWeight: FontWeight.w900,
              letterSpacing: .7)));
}

class IconTile extends StatelessWidget {
  const IconTile(this.icon, this.tint, this.size, {super.key});

  final IconData icon;
  final Color tint;
  final double size;

  @override
  Widget build(BuildContext context) => Container(
      width: size,
      height: size,
      decoration: BoxDecoration(
          color: tint.withValues(alpha: .13),
          borderRadius: BorderRadius.circular(12),
          border: Border.all(color: tint.withValues(alpha: .34))),
      child: Icon(icon, size: size * .52, color: tint));
}

class PlayerAvatar extends StatelessWidget {
  const PlayerAvatar(this.letters, this.color, this.size, {super.key});

  final String letters;
  final Color color;
  final double size;

  @override
  Widget build(BuildContext context) => Container(
      width: size,
      height: size,
      decoration: BoxDecoration(
          shape: BoxShape.circle,
          color: color.withValues(alpha: .13),
          border: Border.all(color: color.withValues(alpha: .65))),
      child: Center(
          child: Text(letters,
              style: TextStyle(
                  color: color,
                  fontWeight: FontWeight.w900,
                  fontSize: size * .23))));
}

class ClubCrest extends StatelessWidget {
  const ClubCrest(this.letters, this.color, {super.key});

  final String letters;
  final Color color;

  @override
  Widget build(BuildContext context) => Container(
      width: 42,
      height: 42,
      decoration: BoxDecoration(
          shape: BoxShape.circle,
          color: color.withValues(alpha: .15),
          border: Border.all(color: color, width: 1.5),
          boxShadow: [
            BoxShadow(color: color.withValues(alpha: .12), blurRadius: 10)
          ]),
      child: Center(
          child: Text(letters,
              style: TextStyle(
                  color: color, fontSize: 10, fontWeight: FontWeight.w900))));
}

class PlayerSilhouette extends StatelessWidget {
  const PlayerSilhouette({
    super.key,
    required this.size,
    this.color = cyan,
  });

  final double size;
  final Color color;

  @override
  Widget build(BuildContext context) => SizedBox.square(
        dimension: size,
        child: CustomPaint(
          painter: PlayerSilhouettePainter(jerseyColor: color, opacity: .76),
        ),
      );
}
