import 'dart:async';
import 'dart:math' as math;

import 'package:flutter/material.dart';

import 'models/club_player.dart';
import 'screens/career_screen.dart';
import 'screens/home_screen.dart';
import 'screens/kit_room_screen.dart';
import 'screens/match_screen.dart';
import 'screens/player_screen.dart';
import 'screens/pre_match_screen.dart';
import 'screens/squad_screen.dart';
import 'screens/store_screen.dart';
import 'screens/tournaments_screen.dart';
import 'theme/game_theme.dart';
import 'widgets/game_buttons.dart';
import 'widgets/game_painters.dart';
import 'widgets/game_widgets.dart';

void main() => runApp(const FC2026App());

class FC2026App extends StatelessWidget {
  const FC2026App({super.key});

  @override
  Widget build(BuildContext context) => MaterialApp(
        title: 'FC 2026',
        debugShowCheckedModeBanner: false,
        theme: buildGameTheme(),
        home: const GameShell(),
      );
}

class GameShell extends StatefulWidget {
  const GameShell({super.key});
  @override
  State<GameShell> createState() => _GameShellState();
}

enum _Screen {
  home,
  squad,
  player,
  kit,
  career,
  tournaments,
  store,
  preMatch,
  match,
  pause
}

class _GameShellState extends State<GameShell> {
  _Screen screen = _Screen.home;
  final List<ClubPlayer> lineup = List<ClubPlayer>.of(startingPlayers);
  final List<ClubPlayer> bench = List<ClubPlayer>.of(reservePlayers);
  static const _defaultStarter = 9;
  static const _trainingFee = 10000;
  int selectedPlayerIndex = _defaultStarter;
  int selectedKit = 0;
  int equippedKit = 0;
  int careerTab = 0;
  int storeTab = 0;
  int matchMinute = 0;
  int matchSecond = 0;
  String get _clockText =>
      "$matchMinute:${matchSecond.toString().padLeft(2, '0')}";
  int homeGoals = 1;
  int awayGoals = 0;
  int coins = 245870;
  int gems = 1250;
  int transferBudget = 180000000;
  String formation = '4-3-3';
  String tacticalStyle = 'Balanced';
  String captainName = startingPlayers[_defaultStarter].name;
  String? enteredTournament;
  String? scoutedPlayer;
  bool musicEnabled = true;
  bool soundEnabled = true;
  bool vibrationEnabled = true;
  final List<ClubPlayer> collection = [];
  static const _kickoffPlayer = Offset(.54, .52);
  static const _kickoffBall = Offset(.57, .50);
  Offset controlledPlayer = _kickoffPlayer;
  Offset ballPosition = _kickoffBall;
  String matchMessage = '';
  Timer? matchClock;
  Timer? matchMessageTimer;

  @override
  void dispose() {
    matchClock?.cancel();
    matchMessageTimer?.cancel();
    super.dispose();
  }

  void go(_Screen target) {
    if (screen == _Screen.match) matchClock?.cancel();
    setState(() {
      // Resume comes through here too. Only the pre-match route starts a new fixture.
      if (target == _Screen.match && screen == _Screen.preMatch) {
        matchMinute = matchSecond = 0;
        homeGoals = awayGoals = 0;
        controlledPlayer = _kickoffPlayer;
        ballPosition = _kickoffBall;
      }
      screen = target;
    });
    if (target == _Screen.match) _startMatchClock();
  }

  void _startMatchClock() {
    matchClock?.cancel();
    matchClock = Timer.periodic(const Duration(seconds: 1), (_) {
      if (!mounted || screen != _Screen.match) return;
      if (matchMinute >= 90) {
        message('Full time  •  $homeGoals - $awayGoals');
        go(_Screen.pause);
      } else {
        setState(() {
          // Each real second advances the match by 15 seconds. Shots can advance it separately.
          matchSecond += 15;
          if (matchSecond >= 60) {
            matchMinute++;
            matchSecond -= 60;
          }
        });
      }
    });
  }

  Offset _clampFieldPoint(Offset point) => Offset(
        point.dx.clamp(.06, .94).toDouble(),
        point.dy.clamp(.08, .92).toDouble(),
      );

  void _movePlayerBy(Offset delta) {
    setState(() {
      controlledPlayer = _clampFieldPoint(Offset(
        controlledPlayer.dx + delta.dx / 320,
        controlledPlayer.dy + delta.dy / 420,
      ));
      ballPosition =
          _clampFieldPoint(controlledPlayer + const Offset(.025, -.035));
    });
  }

  Future<T?> _choose<T>({
    required String title,
    required List<T> options,
    required Widget Function(T) label,
    Widget Function(T)? subtitle,
    Widget Function(T)? leading,
    T? selected,
    bool inset = false,
  }) =>
      showModalBottomSheet<T>(
        context: context,
        backgroundColor: dialogBackground,
        builder: (context) => SafeArea(
          child: ListView(
            shrinkWrap: true,
            padding: inset ? const EdgeInsets.all(16) : EdgeInsets.zero,
            children: [
              Padding(
                padding: inset
                    ? const EdgeInsets.only(bottom: 10)
                    : const EdgeInsets.all(16),
                child: Text(title,
                    style: const TextStyle(
                        fontWeight: FontWeight.w900, letterSpacing: 1)),
              ),
              for (final option in options)
                ListTile(
                  leading: leading?.call(option),
                  title: label(option),
                  subtitle: subtitle?.call(option),
                  trailing: option == selected
                      ? const Icon(Icons.check_circle, color: cyan)
                      : null,
                  onTap: () => Navigator.pop(context, option),
                ),
            ],
          ),
        ),
      );

  Future<void> _editFormation() async {
    final choice = await _choose<String>(
      title: 'CHOOSE FORMATION',
      options: const ['4-3-3', '4-4-2', '3-5-2'],
      label: Text.new,
      selected: formation,
      inset: true,
      leading: (option) =>
          Icon(Icons.sports_soccer, color: option == formation ? cyan : muted),
    );
    if (mounted && choice != null) setState(() => formation = choice);
  }

  Future<void> _editTactics() async {
    final choice = await _choose<String>(
      title: 'TEAM TACTICS',
      options: const ['Balanced', 'Possession', 'High press', 'Counter attack'],
      label: Text.new,
      selected: tacticalStyle,
    );
    if (mounted && choice != null) setState(() => tacticalStyle = choice);
  }

  Future<void> _editRoles() async {
    final captain = await _choose<ClubPlayer>(
      title: 'CHOOSE CAPTAIN',
      options: lineup,
      label: (player) => Text(player.name),
      subtitle: (player) => Text(player.roleAndRating),
      selected:
          lineup.where((player) => player.name == captainName).firstOrNull,
    );
    if (mounted && captain != null) setState(() => captainName = captain.name);
  }

  void _autoSelect() {
    // Take both lists before clearing either one. A starter who misses the cut
    // still needs a place on the bench.
    final available = [...lineup, ...bench];
    final keepers = available.where((player) => player.isGoalkeeper).toList()
      ..sort((a, b) => b.rating.compareTo(a.rating));
    final outfield = available.where((player) => !player.isGoalkeeper).toList()
      ..sort((a, b) => b.rating.compareTo(a.rating));
    if (keepers.isEmpty || outfield.length < 10) return;
    setState(() {
      lineup
        ..clear()
        ..add(keepers.first)
        ..addAll(outfield.take(10));
      bench
        ..clear()
        ..addAll(available.where((player) => !lineup.contains(player)));
      selectedPlayerIndex =
          lineup.indexWhere((player) => player.name == captainName);
      if (selectedPlayerIndex < 0) {
        selectedPlayerIndex = _defaultStarter;
        captainName = lineup[selectedPlayerIndex].name;
      }
    });
    message('Best available starting XI selected');
  }

  Future<void> _swapPlayer() async {
    if (bench.isEmpty) {
      message('There are no substitutes available');
      return;
    }
    final replacement = await _choose<ClubPlayer>(
      title: 'SELECT A SUBSTITUTE',
      options: bench,
      label: (player) => Text(player.name),
      subtitle: (player) => Text(player.roleAndRating),
      leading: (player) => PlayerAvatar(player.role, cyan, 42),
    );
    if (mounted && replacement != null) _substitute(replacement);
  }

  void _substitute(ClubPlayer replacement, {bool fromBench = false}) {
    final outgoing = lineup[selectedPlayerIndex];
    setState(() {
      lineup[selectedPlayerIndex] = replacement;
      bench
        ..remove(replacement)
        ..add(outgoing);
      // The profile swap hands off the armband. A substitution from the bench
      // leaves captainName pointing at the original captain.
      if (!fromBench && captainName == outgoing.name) {
        captainName = replacement.name;
      }
    });
    message(fromBench
        ? '${replacement.shortName} enters for ${outgoing.shortName}'
        : '${replacement.name} replaces ${outgoing.name}');
  }

  void _trainPlayer() {
    final player = lineup[selectedPlayerIndex];
    if (player.rating >= 99) {
      message('${player.name} has reached the training limit');
      return;
    }
    final cost = '${formatAmount(_trainingFee)} coins';
    if (coins < _trainingFee) {
      message('Training costs $cost');
      return;
    }
    setState(() {
      lineup[selectedPlayerIndex] = player.trained();
      coins -= _trainingFee;
    });
    message('${player.name} improved  •  $cost spent');
  }

  void _autoPass() {
    setState(() {
      ballPosition = _clampFieldPoint(
        Offset(controlledPlayer.dx + .18, controlledPlayer.dy - .12),
      );
      controlledPlayer = _clampFieldPoint(
        Offset(controlledPlayer.dx + .10, controlledPlayer.dy - .06),
      );
    });
    message('Pass played');
  }

  void _sprint() {
    setState(() {
      controlledPlayer = _clampFieldPoint(
        Offset(controlledPlayer.dx, controlledPlayer.dy - .10),
      );
      ballPosition = _clampFieldPoint(
        controlledPlayer + const Offset(.025, -.025),
      );
    });
    message('Sprint');
  }

  void _shoot() {
    final inRange = controlledPlayer.dy < .34 && ballPosition.dy < .38;
    setState(() {
      matchMinute = (matchMinute + 1).clamp(0, 90).toInt();
      matchSecond = 0;
      if (inRange) homeGoals++;
      ballPosition = _clampFieldPoint(
          Offset(controlledPlayer.dx, controlledPlayer.dy - .22));
    });
    message(inRange
        ? 'GOAL! Real Madrid scores'
        : 'Shot blocked  •  Move closer to goal');
  }

  void _equipKit() {
    setState(() => equippedKit = selectedKit);
    message('${KitRoomScreen.kits[equippedKit].name} kit equipped');
  }

  void _showTrainingReport() {
    final player = lineup[selectedPlayerIndex];
    // Only the original starters have a baseline here. A promoted reserve can
    // show zero upgrades even after a successful training session.
    final original = startingPlayers.firstWhere(
      (starter) => starter.name == player.name,
      orElse: () => player,
    );
    final upgrades = math.max(0, player.rating - original.rating);
    final isCaptain = captainName == player.name;
    showDialog<void>(
      context: context,
      builder: (context) => AlertDialog(
        backgroundColor: dialogBackground,
        title: const Text('PLAYER REPORT'),
        content: Text(
          '${player.name}\n\n${player.roleAndRating}\n'
          'Captain: ${isCaptain ? 'Yes' : 'No'}\n'
          'Fitness: ${player.fitness}%\n'
          'Training upgrades: $upgrades',
        ),
        actions: [
          TextButton(
              onPressed: () => Navigator.pop(context),
              child: const Text('CLOSE'))
        ],
      ),
    );
  }

  Future<void> _showSettings() async {
    await showDialog<void>(
      context: context,
      builder: (context) => StatefulBuilder(
        builder: (context, updateDialog) => AlertDialog(
          backgroundColor: dialogBackground,
          title: const Text('SETTINGS'),
          content: Column(mainAxisSize: MainAxisSize.min, children: [
            SwitchListTile.adaptive(
              contentPadding: EdgeInsets.zero,
              title: const Text('Music'),
              value: musicEnabled,
              onChanged: (value) => updateDialog(() => musicEnabled = value),
            ),
            SwitchListTile.adaptive(
              contentPadding: EdgeInsets.zero,
              title: const Text('Match sound'),
              value: soundEnabled,
              onChanged: (value) => updateDialog(() => soundEnabled = value),
            ),
            SwitchListTile.adaptive(
              contentPadding: EdgeInsets.zero,
              title: const Text('Vibration'),
              value: vibrationEnabled,
              onChanged: (value) =>
                  updateDialog(() => vibrationEnabled = value),
            ),
          ]),
          actions: [
            TextButton(
                onPressed: () => Navigator.pop(context),
                child: const Text('DONE')),
          ],
        ),
      ),
    );
    if (mounted) setState(() {});
  }

  bool _ownsPlayer(ClubPlayer player) =>
      lineup.followedBy(bench).any((member) => member.name == player.name);

  void _buyPlayer(ClubPlayer player, int cost) {
    final name = player.shortName;
    if (_ownsPlayer(player)) {
      message('$name is already in your club');
      return;
    }
    if (coins < cost) {
      message('You need ${cost - coins} more coins to sign $name');
      return;
    }
    setState(() {
      coins -= cost;
      bench.add(player);
      collection.add(player);
    });
    message('$name added to your squad');
  }

  void _purchasePack(int cost, {required String title}) {
    if (gems < cost) {
      message('You need ${cost - gems} more gems for $title');
      return;
    }
    final pool = [
      ...startingPlayers.where((player) => player.rating >= 84),
      ...reservePlayers.where((player) => player.rating >= 82),
    ];
    final reward = pool[math.Random().nextInt(pool.length)];
    setState(() {
      gems -= cost;
      // The collection records repeat pulls. Only a new name gets a bench slot.
      collection.add(reward);
      if (!_ownsPlayer(reward)) {
        bench.add(reward);
      }
    });
    showDialog<void>(
      context: context,
      builder: (context) => AlertDialog(
        backgroundColor: dialogBackground,
        title: Text('$title REWARD'),
        content: Row(children: [
          PlayerAvatar(reward.role, cyan, 54),
          const SizedBox(width: 12),
          Expanded(
              child: Column(
                  mainAxisSize: MainAxisSize.min,
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                Text(reward.name,
                    style: const TextStyle(fontWeight: FontWeight.w900)),
                Text(reward.roleAndRating,
                    style: const TextStyle(color: muted)),
              ])),
        ]),
        actions: [
          TextButton(
              onPressed: () => Navigator.pop(context),
              child: const Text('ADD TO SQUAD'))
        ],
      ),
    );
  }

  int get _teamRating => lineup.isEmpty
      ? 0
      : (lineup.fold<int>(0, (total, player) => total + player.rating) /
              lineup.length)
          .round();

  void _enterTournament(String title) {
    enteredTournament = title;
    go(_Screen.preMatch);
  }

  void _selectPlayer(int index) {
    selectedPlayerIndex = index;
    go(_Screen.player);
  }

  void _scoutOrSign(ClubPlayer player, int fee) {
    // There is one active scouting report. Choosing another player replaces it
    // and makes the first player require a fresh scout tap.
    if (scoutedPlayer != player.name) {
      setState(() => scoutedPlayer = player.name);
      message('Scouting report: ${player.name} is rated ${player.rating}');
      return;
    }
    _signTransfer(player, fee);
  }

  void _signTransfer(ClubPlayer player, int fee) {
    final name = player.name;
    if (transferBudget < fee) {
      message('The transfer budget cannot cover $name');
      return;
    }
    setState(() {
      transferBudget -= fee;
      bench.add(player);
      collection.add(player);
      scoutedPlayer = null;
    });
    message('$name signed and added to the reserves');
  }

  void back() => go(screen == _Screen.player ? _Screen.squad : _Screen.home);

  void message(String text) {
    setState(() => matchMessage = text);
    matchMessageTimer?.cancel();
    matchMessageTimer = Timer(const Duration(seconds: 2), () {
      if (mounted) setState(() => matchMessage = '');
    });
    if (screen != _Screen.match) {
      ScaffoldMessenger.of(context).showSnackBar(SnackBar(
        content: Text(text),
        behavior: SnackBarBehavior.floating,
        backgroundColor: const Color(0xFF0E3550),
      ));
    }
  }

  @override
  Widget build(BuildContext context) {
    final isMatch = screen == _Screen.match || screen == _Screen.pause;
    return Scaffold(
      body: DecoratedBox(
        decoration: const BoxDecoration(
          gradient: LinearGradient(
            begin: Alignment.topCenter,
            end: Alignment.bottomCenter,
            colors: [Color(0xFF071A30), ink, Color(0xFF020812)],
          ),
        ),
        child: Stack(children: [
          const Positioned.fill(
              child: CustomPaint(painter: StadiumGlowPainter())),
          SafeArea(
            child: Column(children: [
              if (!isMatch) _topBar(),
              Expanded(child: _screenBody()),
              if (!isMatch) _bottomNav(),
            ]),
          ),
        ]),
      ),
    );
  }

  String get _score => '$homeGoals  -  $awayGoals';

  Widget _screenBody() => switch (screen) {
        _Screen.home => HomeScreen(
            teamRating: _teamRating,
            formation: formation,
            onPlay: () => go(_Screen.preMatch),
            onCareer: () => go(_Screen.career),
            onTournaments: () => go(_Screen.tournaments),
            onSquad: () => go(_Screen.squad),
          ),
        _Screen.squad => SquadScreen(
            lineup: lineup,
            bench: bench,
            selectedPlayerIndex: selectedPlayerIndex,
            teamRating: _teamRating,
            formation: formation,
            tacticalStyle: tacticalStyle,
            onSelectPlayer: _selectPlayer,
            onSubstitute: (player) => _substitute(player, fromBench: true),
            onEditTactics: _editTactics,
            onEditRoles: _editRoles,
            onAutoSelect: _autoSelect,
            onEditBench: () => message('Bench editor opened'),
          ),
        _Screen.player => PlayerScreen(
            player: lineup[selectedPlayerIndex],
            isCaptain: captainName == lineup[selectedPlayerIndex].name,
            onSwap: _swapPlayer,
            onTrain: _trainPlayer,
            onDetails: _showTrainingReport,
          ),
        _Screen.kit => KitRoomScreen(
            selectedKit: selectedKit,
            equippedKit: equippedKit,
            onSelect: (index) => setState(() => selectedKit = index),
            onEquip: _equipKit,
          ),
        _Screen.career => CareerScreen(
            selectedTab: careerTab,
            transferBudget: transferBudget,
            scoutedPlayer: scoutedPlayer,
            onSelectTab: (index) => setState(() => careerTab = index),
            onSquad: () => go(_Screen.squad),
            onContinue: () => go(_Screen.preMatch),
            onTransfer: _scoutOrSign,
          ),
        _Screen.tournaments => TournamentsScreen(
            enteredTournament: enteredTournament,
            onEnter: _enterTournament,
          ),
        _Screen.store => StoreScreen(
            selectedTab: storeTab,
            cardCount: collection.length,
            onSelectTab: (index) => setState(() => storeTab = index),
            onBuyPlayer: _buyPlayer,
            onBuyPack: _purchasePack,
            onCheckout: () => message(
                'Real-money checkout needs the store billing connection'),
          ),
        _Screen.preMatch => PreMatchScreen(
            enteredTournament: enteredTournament,
            formation: formation,
            onKickoff: () => go(_Screen.match),
          ),
        _Screen.match => MatchScreen(
            controlledPlayer: controlledPlayer,
            ballPosition: ballPosition,
            score: _score,
            clock: _clockText,
            matchMessage: matchMessage,
            onPause: () => go(_Screen.pause),
            onMove: _movePlayerBy,
            onShoot: _shoot,
            onPass: _autoPass,
            onSprint: _sprint,
          ),
        _Screen.pause => PauseMenu(
            score: _score,
            clock: _clockText,
            onResume: () => go(_Screen.match),
            onFormation: _editFormation,
            onSettings: _showSettings,
            onQuit: () => go(_Screen.home),
          ),
      };

  Widget _topBar() => Padding(
        padding: const EdgeInsets.fromLTRB(16, 8, 14, 7),
        child: Row(children: [
          if (screen != _Screen.home) ...[
            GameIconButton(Icons.arrow_back_rounded, back),
            const SizedBox(width: 8),
          ],
          Expanded(
            child: InkWell(
              onTap: () => go(_Screen.home),
              child: const Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text('FC 2026',
                      style: TextStyle(
                          fontSize: 21,
                          height: 1,
                          fontWeight: FontWeight.w900,
                          fontStyle: FontStyle.italic,
                          letterSpacing: -1)),
                  SizedBox(height: 3),
                  Text('NEXT GEN FOOTBALL',
                      style: TextStyle(
                          color: cyan,
                          fontSize: 10,
                          fontWeight: FontWeight.w800,
                          letterSpacing: 1.2)),
                ],
              ),
            ),
          ),
          _currency(Icons.monetization_on, '$coins', gold),
          const SizedBox(width: 6),
          _currency(Icons.diamond, '$gems', cyan),
          const SizedBox(width: 6),
          GameIconButton(Icons.settings_outlined, _showSettings),
        ]),
      );

  Widget _currency(IconData icon, String value, Color tint) => Container(
        padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 7),
        decoration: BoxDecoration(
          color: const Color(0xE90A1D30),
          border: Border.all(color: line),
          borderRadius: BorderRadius.circular(11),
        ),
        child: Row(mainAxisSize: MainAxisSize.min, children: [
          Icon(icon, size: 14, color: tint),
          const SizedBox(width: 4),
          Text(value,
              style:
                  const TextStyle(fontSize: 10, fontWeight: FontWeight.w900)),
        ]),
      );

  Widget _bottomNav() => Container(
        padding: const EdgeInsets.fromLTRB(6, 6, 6, 8),
        decoration: const BoxDecoration(
          color: Color(0xF5061220),
          border: Border(top: BorderSide(color: line)),
        ),
        child: Row(mainAxisAlignment: MainAxisAlignment.spaceAround, children: [
          _navItem(Icons.home_rounded, 'HOME', _Screen.home),
          _navItem(Icons.emoji_events_outlined, 'CAREER', _Screen.career),
          _navItem(Icons.groups_rounded, 'SQUAD', _Screen.squad),
          _navItem(Icons.checkroom_rounded, 'KIT ROOM', _Screen.kit),
          _navItem(Icons.storefront_outlined, 'STORE', _Screen.store),
        ]),
      );

  Widget _navItem(IconData icon, String label, _Screen target) {
    final active = screen == target ||
        (target == _Screen.squad && screen == _Screen.player);
    return InkWell(
      onTap: () => go(target),
      borderRadius: BorderRadius.circular(12),
      child: Padding(
        padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 4),
        child: Column(mainAxisSize: MainAxisSize.min, children: [
          Icon(icon, size: 20, color: active ? cyan : muted),
          const SizedBox(height: 3),
          Text(label,
              style: TextStyle(
                  color: active ? cyan : muted,
                  fontSize: 10,
                  fontWeight: FontWeight.w900,
                  letterSpacing: .5)),
        ]),
      ),
    );
  }
}
