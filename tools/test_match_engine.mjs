// Run the production match functions without Chromium. This checks match state
// and calculations; tools/test_browser_game.py covers real DOM and touch input.
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { test } from 'node:test';
import vm from 'node:vm';

const html = readFileSync(new URL('../public/index.html', import.meta.url), 'utf8');
const engine = html.slice(html.indexOf('    function positionOf('), html.indexOf('    // Match controls'));
const formationSource = html.slice(html.indexOf('    const positions = {'), html.indexOf('    };', html.indexOf('    const positions = {')) + 6);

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
  const home = [88, 69, 73, 73, 69, 49, 53, 47, 25, 20, 25]
    .map((y, index) => marker(50, y, index, index === 9));
  const away = home.map((p, index) => marker(50, 100 - parseFloat(p.style.top), index));
  const ball = marker(50, 50);
  const match = {
    possessionTeam: 'home', minute: 0, second: 0, stamina: 100,
    home: 0, away: 0, shots: 0, onTarget: 0, opponentShots: 0,
    opponentOnTarget: 0, controlledIndex: 9, passes: 0, tackles: 0,
    possessions: 50, playerName: 'Player 9', events: [], inProgress: true,
  };
  const game = {
    match, formation: '4-3-3', tactic: 'Balanced',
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
    game, document, defaultPlayerIndex: 9, Math: Object.create(Math),
    byId: () => ball, currentMatchInfo: () => ({ opponent: 'Visitors' }),
    clamp: (value, min, max) => Math.max(min, Math.min(max, value)),
    canPlayOnPitch: () => !match.paused,
    playEffect() {}, buzz() {}, toast() {}, saveGame() {}, updateMatch() {},
  });
  vm.runInContext(formationSource + '\n' + engine, context);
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
