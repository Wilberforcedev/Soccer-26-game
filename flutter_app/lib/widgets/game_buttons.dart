import 'package:flutter/material.dart';

import '../theme/game_theme.dart';

class GameIconButton extends StatelessWidget {
  const GameIconButton(this.icon, this.onTap, {super.key});

  final IconData icon;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) => SizedBox(
        width: 42,
        height: 42,
        child: IconButton.filledTonal(
          onPressed: onTap,
          style: IconButton.styleFrom(
            backgroundColor: const Color(0xC90D2339),
            foregroundColor: Colors.white,
            side: const BorderSide(color: line),
          ),
          icon: Icon(icon, size: 19),
        ),
      );
}

class ActionButton extends StatelessWidget {
  const ActionButton(this.label, this.icon, this.onTap, {super.key});

  final String label;
  final IconData icon;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) => SizedBox(
      height: 46,
      child: FilledButton.icon(
          onPressed: onTap,
          icon: Icon(icon, size: 18),
          label: Text(label,
              style: const TextStyle(
                  fontSize: 11,
                  fontWeight: FontWeight.w900,
                  letterSpacing: .7)),
          style: FilledButton.styleFrom(
              backgroundColor: cyan,
              foregroundColor: ink,
              padding: const EdgeInsets.symmetric(horizontal: 17),
              shape: RoundedRectangleBorder(
                  borderRadius: BorderRadius.circular(12)),
              minimumSize: const Size(44, 44))));
}

class SmallButton extends StatelessWidget {
  const SmallButton(this.label, this.onTap, {super.key});

  final String label;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) => SizedBox(
      height: 44,
      child: OutlinedButton(
          onPressed: onTap,
          style: OutlinedButton.styleFrom(
              foregroundColor: cyan,
              side: const BorderSide(color: line),
              padding: const EdgeInsets.symmetric(horizontal: 10),
              shape: RoundedRectangleBorder(
                  borderRadius: BorderRadius.circular(9))),
          child: Text(label,
              style:
                  const TextStyle(fontSize: 10, fontWeight: FontWeight.w900))));
}

class OutlineAction extends StatelessWidget {
  const OutlineAction(this.label, this.icon, this.onTap, {super.key});

  final String label;
  final IconData icon;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) => SizedBox(
      height: 46,
      child: OutlinedButton.icon(
          onPressed: onTap,
          icon: Icon(icon, size: 15),
          label: Text(label,
              // Profile actions share one row. The fixed icon and padding
              // leave less room for the label on narrow phones.
              maxLines: 1,
              overflow: TextOverflow.ellipsis,
              style:
                  const TextStyle(fontSize: 10, fontWeight: FontWeight.w900)),
          style: OutlinedButton.styleFrom(
              foregroundColor: Colors.white,
              side: const BorderSide(color: line),
              padding: const EdgeInsets.symmetric(horizontal: 7),
              shape: RoundedRectangleBorder(
                  borderRadius: BorderRadius.circular(11)))));
}
