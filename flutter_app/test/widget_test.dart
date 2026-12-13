import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:fc2026_squad/main.dart';

void main() {
  testWidgets('renders the FC 2026 home screen', (tester) async {
    tester.view.physicalSize = const Size(390, 844);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.resetPhysicalSize);
    addTearDown(tester.view.resetDevicePixelRatio);
    await tester.pumpWidget(const FC2026App());
    expect(find.text('BUILD YOUR\nLEGACY'), findsOneWidget);
    expect(find.text('MY SQUAD'), findsOneWidget);
    expect(find.text('TOURNAMENTS'), findsOneWidget);
  });
}
