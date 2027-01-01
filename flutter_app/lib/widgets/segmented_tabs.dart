import 'package:flutter/material.dart';

import '../theme/game_theme.dart';

class SegmentedTabs extends StatelessWidget {
  const SegmentedTabs({
    super.key,
    required this.labels,
    required this.selected,
    required this.onSelect,
  });

  final List<String> labels;
  final int selected;
  final ValueChanged<int> onSelect;

  @override
  Widget build(BuildContext context) {
    return Container(
      padding: const EdgeInsets.all(4),
      decoration: BoxDecoration(
        color: const Color(0xE8071726),
        border: Border.all(color: line),
        borderRadius: BorderRadius.circular(12),
      ),
      child: Row(
        children: [
          for (var i = 0; i < labels.length; i++) Expanded(child: _tab(i)),
        ],
      ),
    );
  }

  Widget _tab(int index) {
    final active = index == selected;
    final radius = BorderRadius.circular(9);
    return InkWell(
      // The parent owns the active tab. The highlight follows the selected index
      // it passes back on the next build.
      onTap: () => onSelect(index),
      borderRadius: radius,
      child: Container(
        height: 36,
        alignment: Alignment.center,
        decoration: BoxDecoration(
          color: active ? const Color(0xFF0D597A) : Colors.transparent,
          border: active ? Border.all(color: cyan) : null,
          borderRadius: radius,
        ),
        child: Text(
          labels[index],
          maxLines: 1,
          overflow: TextOverflow.ellipsis,
          style: TextStyle(
            color: active ? Colors.white : muted,
            fontSize: 10,
            fontWeight: FontWeight.w900,
          ),
        ),
      ),
    );
  }
}
