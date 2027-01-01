// Run the production match functions without Chromium. This checks match state
// and calculations; tools/test_browser_game.py covers real DOM and touch input.
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { test } from 'node:test';
import vm from 'node:vm';

const html = readFileSync(new URL('../public/index.html', import.meta.url), 'utf8');
const engine = html.slice(html.indexOf('    function positionOf('), html.indexOf('    // Match controls'));
const simulation = html.slice(html.indexOf('    function simulateFixture('), html.indexOf('    const simulationDialog'));
const archive = html.slice(html.indexOf('    function saveReport('), html.indexOf('    function validChanges('));
const formationSource = html.slice(html.indexOf('    const positions = {'), html.indexOf('    };', html.indexOf('    const positions = {')) + 6);

const shape = vm.runInNewContext(formationSource + '\npositions["4-3-3"]');

function marker(x, y, index, controlled = false) {
  const classes = new Set(controlled ? ['controlled'] : []);
  return {
    style: { left: x + '%', top: y + '%' },
    dataset: { playerIndex: String(index), startLeft: String(x), startTop: String(y) },
    classList: { add: name => classes.add(name), remove: name => classes.delete(name), contains: name => classes.has(name) },
    setAttribute() {},
    removeAttribute(key) { delete this[key]; },
  };
}

function setup() {
  const home = shape.map(([x, y], index) => marker(x, y, index, index === 9));
  const away = shape.map(([x, y], index) => marker(100 - x, 100 - y, index));
  const ball = marker(50, 50);
  const match = {
    possessionTeam: 'home', minute: 0, second: 0, stamina: 100,
    home: 0, away: 0, shots: 0, onTarget: 0, opponentShots: 0,
    opponentOnTarget: 0, controlledIndex: 9, passes: 0, tackles: 0,
    interceptions: 0, opponentPasses: 0, opponentPassesLost: 0, opponentTackles: 0,
    twoTeamStats: true, opponent: 'Visitors', mode: 'league', badge: 'VIS',
    competition: 'League', possessions: 50, playerName: 'Player 9', events: [],
    inProgress: true,
  };
  const game = {
    match, formation: '4-3-3', tactic: 'Balanced', reports: [],
    season: { played: 33, standings: [] },
    players: home.map((_, index) => ({
      name: 'Player ' + index, role: index === 0 ? 'GK' : 'CM',
      rating: 84, shoot: 80, pass: 82, defend: 75, dribble: 80, fitness: 100,
    })),
  };
  const document = {
    querySelectorAll(selector) { return selector.includes('opponent') ? away : home; },
    querySelector() { return home.find(p => p.classList.contains('controlled')); },
  };
  const context = vm.createContext({
    game, document, defaultPlayerIndex: 9, reportLimit: 34, Math: Object.create(Math),
    rewardMessage: () => 'Reward', byId: () => ball, currentMatchInfo: () => ({ opponent: 'Visitors' }),
    clamp: (value, min, max) => Math.max(min, Math.min(max, value)),
    canPlayOnPitch: () => !match.paused,
    playEffect() {}, buzz() {}, toast() {}, saveGame() {}, updateMatch() {}, stopDrag() {},
  });
  vm.runInContext([formationSource, engine, simulation, archive].join('\n'), context);
  context.restartKickoff('home');
  return { context, home, away, ball, match, game };
}

test('the kickoff forms two sides and starts the home striker at halfway', () => {
  const { context, home, away, ball, match } = setup();
  assert.equal(home[9].style.top, '50%');
  assert.equal(ball.style.top, '47%');
  assert.ok(home.every((p, i) => i === 9 || parseFloat(p.style.top) >= 55));
  assert.ok(away.every(p => parseFloat(p.style.top) <= 45));
  assert.equal(match.possessionTeam, 'home');
  assert.equal(context.getControlledPlayer(), home[9]);
});

test('the keeper tracks the goal and no home-possession tick creates an away shot', () => {
  const { context, away, match } = setup();
  context.Math.random = () => .99;
  match.minute = 40;
  for (let tick = 0; tick < 60; tick++) context.updateOpponentAI();
  assert.equal(match.opponentShots, 0);
  assert.equal(match.possessionTeam, 'home');
  assert.equal(match.possessions, 100);
  assert.equal(away[0].style.top, '12%');
});

test('a missed shot transfers possession to the keeper and cannot be repeated', () => {
  const { context, match, away } = setup();
  context.Math.random = () => .99;
  context.shootBall();
  assert.equal(match.shots, 1);
  assert.equal(match.awayCarrier, 0);
  context.shootBall();
  assert.equal(match.shots, 1);
  assert.equal(match.minute, 0);
  context.updateOpponentAI();
  context.updateOpponentAI();
  assert.notEqual(match.awayCarrier, 0);
  assert.equal(context.awayBallCarrier(), away[match.awayCarrier]);
});

test('an outfield carrier must advance before shooting', () => {
  const { context, away, match, ball } = setup();
  context.givePossession('away', away[9]);
  const before = parseFloat(ball.style.top);
  context.Math.random = () => .99;
  context.updateOpponentAI();
  assert.ok(parseFloat(ball.style.top) > before);
  assert.equal(match.opponentShots, 0);
  for (let tick = 0; tick < 30 && !match.opponentShots; tick++) context.updateOpponentAI();
  assert.equal(match.opponentShots, 1);
  assert.equal(match.possessionTeam, 'home');
  assert.equal(match.controlledIndex, 0);
  assert.ok(match.possessions >= 0 && match.possessions <= 100);
});

test('goals restart with the conceding side and log the proper scorer', () => {
  const { context, home, away, match } = setup();
  context.Math.random = () => 0;
  context.setPosition(home[9], 50, 20);
  context.shootBall();
  assert.equal(match.home, 1);
  assert.equal(match.onTarget, 1);
  assert.equal(match.events[0].scorer, 'Player 9');
  assert.equal(match.possessionTeam, 'away');
  assert.equal(away[9].style.top, '50%');
  context.setPosition(away[9], 50, 79);
  match.possessionTicks = 2;
  context.updateOpponentAI();
  assert.equal(match.away, 1);
  assert.equal(match.events[1].scorer, null);
  assert.equal(match.possessionTeam, 'home');
  assert.equal(home[9].style.top, '50%');
});

test('switching keeps the old fitness and a successful tackle recovers the ball', () => {
  const { context, match, game, home, away, ball } = setup();
  match.stamina = 73;
  context.setPosition(away[9], 50, 65);
  context.setPosition(home[2], 50, 65);
  context.givePossession('away', away[9]);
  context.switchDefender(home[2]);
  assert.equal(game.players[9].fitness, 73);
  assert.equal(match.controlledIndex, 2);
  assert.equal(match.possessionTeam, 'away');
  context.Math.random = () => 0;
  context.tackle();
  assert.equal(match.tackles, 1);
  assert.equal(match.possessionTeam, 'home');
  assert.equal(match.awayCarrier, null);
  assert.equal(ball.style.top, '62%');
});

test('a legacy away save recovers the nearest carrier to the saved ball', () => {
  const { context, away, match, ball } = setup();
  match.possessionTeam = 'away';
  delete match.awayCarrier;
  context.setPosition(away[3], 67, 68);
  context.setPosition(ball, 67, 68);
  assert.equal(context.awayBallCarrier(), away[3]);
  assert.equal(match.awayCarrier, 3);
});

test('passing checks the entire lane, not just its midpoint', () => {
  const { context, away } = setup();
  away.forEach(p => context.setPosition(p, 90, 90));
  context.setPosition(away[3], 50, 24);
  const lane = context.passLane({ x: 50, y: 20 }, { x: 50, y: 50 });
  assert.equal(lane.blocker, away[3]);
  assert.equal(lane.clearance, 0);
});

test('shot chances reward space, proximity and a central angle', () => {
  const { context } = setup();
  const close = context.shotChances({ x: 50, y: 20 }, 5, 85, 100, 18, 84);
  const far = context.shotChances({ x: 50, y: 70 }, 5, 85, 100, 18, 84);
  const wide = context.shotChances({ x: 90, y: 20 }, 5, 85, 100, 18, 84);
  const pressured = context.shotChances({ x: 50, y: 20 }, 5, 85, 100, 2, 84);
  for (const chance of [far, wide, pressured]) {
    assert.ok(close.goal > chance.goal);
    assert.ok(close.onTarget > chance.onTarget);
  }
});

test('a completed pass switches control and a blocked pass assigns an away carrier', () => {
  const { context, home, away, match } = setup();
  context.Math.random = () => .99;
  context.passBall();
  assert.equal(match.passes, 1);
  assert.equal(match.possessionTeam, 'home');
  assert.notEqual(match.controlledIndex, 9);
  const current = context.positionOf(home[match.controlledIndex]);
  away.forEach(p => context.setPosition(p, current.x, current.y));
  context.Math.random = () => 0;
  context.passBall();
  assert.equal(match.passes, 2);
  assert.equal(match.interceptions, 1);
  assert.equal(match.possessionTeam, 'away');
  assert.equal(context.awayBallCarrier(), away[match.awayCarrier]);
});

test('the opponent needs sustained pressure to win the ball', () => {
  const { context, match, away, home } = setup();
  context.Math.random = () => 0;
  const point = context.positionOf(home[9]);
  context.setPosition(away[4], point.x, point.y);
  context.updateOpponentAI();
  assert.equal(match.possessionTeam, 'home');
  context.updateOpponentAI();
  assert.equal(match.possessionTeam, 'home');
  context.updateOpponentAI();
  assert.equal(match.possessionTeam, 'away');
  assert.equal(match.opponentShots, 0);
});

test('fixture profiles have distinct playing tendencies and a safe fallback', () => {
  const { context } = setup();
  const possession = context.opponentProfile('Barcelona');
  const press = context.opponentProfile('Liverpool');
  const counter = context.opponentProfile('Atlético Madrid');
  assert.equal(possession.style, 'Possession');
  assert.equal(press.style, 'High press');
  assert.equal(counter.style, 'Counter attack');
  assert.ok(possession.passSkill > counter.passSkill);
  assert.ok(press.pressSpeed > possession.pressSpeed);
  assert.ok(counter.carrySpeed > press.carrySpeed);
  assert.equal(context.opponentProfile('Unknown').style, 'Balanced');
});

test('an opponent pass uses the same lane test and switches control on interception', () => {
  const { context, match, away, home } = setup();
  home.forEach(p => context.setPosition(p, 90, 90));
  context.setPosition(away[5], 20, 40);
  context.setPosition(away[6], 20, 60);
  context.setPosition(home[2], 20, 50);
  context.givePossession('away', away[5]);
  context.Math.random = () => 0;
  context.passOpponentBall(away[5], away[6], context.opponentProfile('Barcelona'));
  assert.equal(match.opponentPasses, 1);
  assert.equal(match.opponentPassesLost, 1);
  assert.equal(match.possessionTeam, 'home');
  assert.equal(match.controlledIndex, 2);
  assert.equal(match.tackles, 0, 'a pass interception is not a tackle');
});

test('an accurate away pass preserves a pending tackle cooldown', () => {
  const { context, match, away, home } = setup();
  home.forEach(p => context.setPosition(p, 90, 90));
  context.setPosition(away[5], 20, 40);
  context.setPosition(away[6], 20, 60);
  context.givePossession('away', away[5]);
  match.tackleCooldown = 1;
  context.Math.random = () => 0;
  context.passOpponentBall(away[5], away[6], context.opponentProfile('Barcelona'));
  assert.equal(match.opponentPasses, 1);
  assert.equal(match.opponentPassesLost, 0);
  assert.equal(match.awayCarrier, 6);
  assert.equal(match.tackleCooldown, 1);
});

test('a forward passing option respects its maximum range and excludes the carrier', () => {
  const { context, away, home } = setup();
  home.forEach(p => context.setPosition(p, 90, 90));
  context.setPosition(away[5], 20, 40);
  context.setPosition(away[6], 20, 55);
  context.setPosition(away[7], 20, 80);
  context.setPosition(away[8], 20, 21);
  const option = context.choosePass(away[5], [away[5], away[6], away[7], away[8]], home, 1, 30, 6);
  assert.equal(option.teammate, away[6]);
});

test('the possession opponent looks for a forward pass while in open play', () => {
  const { context, match, away, home } = setup();
  match.opponent = 'Barcelona';
  home.forEach(p => context.setPosition(p, 90, 90));
  context.setPosition(away[5], 20, 30);
  context.setPosition(away[9], 20, 59);
  context.givePossession('away', away[5]);
  match.possessionTicks = 2;
  context.Math.random = () => .99;
  context.updateOpponentAI();
  assert.equal(match.opponentPasses, 1);
  assert.equal(match.possessionTeam, 'away');
  assert.notEqual(match.awayCarrier, 5);
});

test('pass accuracy is bounded and unattempted passing has no percentage', () => {
  const { context } = setup();
  assert.equal(context.passAccuracy(0, 0), null);
  assert.equal(context.passAccuracy(10, 3), 70);
  assert.equal(context.passAccuracy(10, 20), 0);
  assert.equal(context.passAccuracy(10, -1), 100);
});

test('simulated reports contain complete two-team statistics across varied fixtures', () => {
  for (let trial = 1; trial <= 40; trial++) {
    const { context, match, game } = setup();
    match.opponent = ['Barcelona', 'Liverpool', 'Atlético Madrid', 'Sevilla'][trial % 4];
    game.tactic = ['Balanced', 'High press', 'Counter attack', 'Possession'][trial % 4];
    let seed = trial;
    context.Math.random = () => {
      seed = (Math.imul(seed, 1664525) + 1013904223) >>> 0;
      return seed / 4294967296;
    };
    context.simulateFixture(match);
    context.saveReport(match);
    const report = game.reports[0];
    assert.equal(report.twoTeamStats, true);
    assert.ok(report.passes > 0 && report.opponentPasses > 0);
    assert.ok(report.interceptions <= report.passes);
    assert.ok(report.opponentPassesLost <= report.opponentPasses);
    assert.ok(report.home <= report.onTarget && report.onTarget <= report.shots);
    assert.ok(report.away <= report.opponentOnTarget && report.opponentOnTarget <= report.opponentShots);
    assert.equal(report.events.length, report.home + report.away);
    assert.ok(report.events.every((event, i) => i === 0 || event.minute > report.events[i - 1].minute));
    assert.ok(report.possessions >= 0 && report.possessions <= 100);
  }
});

test('an older in-progress save keeps the original report layout', () => {
  const { context, match, game } = setup();
  delete match.twoTeamStats;
  delete match.opponentPasses;
  context.saveReport(match);
  assert.equal(game.reports[0].twoTeamStats, false);
  assert.equal(game.reports[0].opponentPasses, undefined);
});

test('a requested teammate receives the pass instead of the automatic target', () => {
  const { context, home, away, match } = setup();
  away.forEach(p => context.setPosition(p, 90, 90));
  context.Math.random = () => .99;
  context.passBall(home[1]);
  assert.equal(match.controlledIndex, 1);
  assert.equal(match.playerName, 'Player 1');
  assert.equal(match.passes, 1);
  context.passBall(home[1]); // A tap on the active player is not another attempt.
  assert.equal(match.passes, 1);
});

test('simulated passing respects skill and resolves every attempt', () => {
  const { context } = setup();
  context.Math.random = () => .2;
  assert.equal(context.simulateLostPasses(8, 60, .49), 8);
  assert.equal(context.simulateLostPasses(8, 92, .34), 0);
});
