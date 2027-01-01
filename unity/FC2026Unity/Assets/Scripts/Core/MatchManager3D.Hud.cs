using System.Collections.Generic;
using FC2026.Gameplay;
using FC2026.World;
using UnityEngine;
using static FC2026.Core.MatchReviewView;

namespace FC2026.Core
{
    public sealed partial class MatchManager3D
    {
        private readonly GUIContent teamCaption = new();

        private void OnGUI()
        {
            PrepareHudStyles();
            var safeArea = SafeGuiArea();
            if (paused || halfTimePending || matchFinished)
            {
                modalBackdrop ??= HubTheme.SolidTexture(new Color(0.02f, 0.035f, 0.05f, 0.72f));
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), modalBackdrop);
                DrawReview(safeArea);
                return;
            }

            var boardRect = MatchTouchControls.Scoreboard(safeArea);
            DrawScoreboard(new ScoreboardLayout(boardRect, MatchTouchControls.PauseButton(safeArea)));
            // The score stays visible during the goal card. Skip the live controls and commentary until it clears.
            if (Time.time < goalCardUntil && goalLog.Latest != null)
            {
                DrawGoalCard(safeArea, goalLog.Latest);
                return;
            }

            float meterBottom = DrawPlayerMeter(boardRect);
            var map = DrawLiveControls(safeArea, boardRect);

            if (!Application.isMobilePlatform)
                DrawKeyboardHelp(safeArea);

            if (cornerPrepActive || (Time.time < goalBannerUntil &&
                (broadcastCamera == null || !broadcastCamera.ShowingCelebration)))
            {
                var banner = ScoreboardLayout.Banner(safeArea, meterBottom, map,
                    Application.isMobilePlatform ? touches : null, JoystickRadius);
                string instruction = cornerPrepActive ? "CORNER SETUP\nMove your attacker, then deliver" : goalBanner;
                HubTheme.FittedLabel(banner, instruction, goalStyle);
                return;
            }

            // Leave room for the touch controls on small landscape displays.
            if (!Application.isMobilePlatform || safeArea.height > 480f)
                DrawCommentary(safeArea, meterBottom, map);
        }

        private void PrepareHudStyles()
        {
            if (styleScreenWidth != Screen.width || styleScreenHeight != Screen.height)
            {
                styleScreenWidth = Screen.width;
                styleScreenHeight = Screen.height;
                scoreStyle = helpStyle = goalStyle = null;
                buttonStyle = panelStyle = null;
                playerLabelStyle = commentaryStyle = null;
                teamNameStyle = clockStyle = scoreboardStyle = null;
                pauseIconStyle = pauseCloseStyle = actionPrimaryStyle = actionSecondaryStyle = null;
            }

            scoreStyle ??= HudLabel(HubTheme.ResponsiveFontSize(30f, 18, 34), HubTheme.TextColor);
            helpStyle ??= HudLabel(HubTheme.ResponsiveFontSize(52f, 13, 16), HubTheme.TextColor);
            goalStyle ??= HudLabel(HubTheme.ResponsiveFontSize(12f, 38, 82), HubTheme.GoldTextColor);

            var hudButtonFontSize = Mathf.Clamp(
                Mathf.RoundToInt(Mathf.Clamp(Screen.height * 0.105f, 62f, 88f) / 6f), 10, 16);
            buttonStyle ??= HubTheme.SecondaryButton(hudButtonFontSize);
            panelStyle ??= HubTheme.Panel();
            teamNameStyle ??= HudLabel(HubTheme.ResponsiveFontSize(56f, 11, 17), HubTheme.TextColor);
            teamNameStyle.wordWrap = true;
            clockStyle ??= HudLabel(HubTheme.ResponsiveFontSize(62f, 11, 16), HubTheme.SecondaryTextColor);
            scoreboardStyle ??= HubTheme.Card();
            pauseIconStyle ??= HubTheme.CircleButton(HubTheme.ResponsiveFontSize(46f, 13, 20));
            pauseCloseStyle ??= HubTheme.CircleButton(HubTheme.ResponsiveFontSize(52f, 12, 18));
        }

        private static GUIStyle HudLabel(int size, Color32 color)
        {
            var style = HubTheme.Label(size, color, TextAnchor.MiddleCenter, true);
            style.padding = new RectOffset();
            style.clipping = TextClipping.Clip;
            return style;
        }

        private void DrawScoreboard(ScoreboardLayout layout)
        {
            GUI.Box(layout.Panel, GUIContent.none, scoreboardStyle);
            DrawScoreTeam(layout.HomeCrest, layout.HomeName, homeClub, homeTeamName);
            DrawScoreTeam(layout.AwayCrest, layout.AwayName, awayClub, awayTeamName);
            HubTheme.FittedLabel(layout.Score, $"{homeScore} – {awayScore}", scoreStyle);

            bool compact = layout.Panel.width < 400f;
            string period = compact ? (half == 0 ? "1H" : "2H") : (half == 0 ? "1ST HALF" : "2ND HALF");
            HubTheme.FittedLabel(layout.Clock, $"{period} {CurrentMinute():00}' • {matchLabel}", clockStyle);
            int share = HomePossessionPercent;
            string label = compact ? "POSS" : "POSSESSION";
            HubTheme.FittedLabel(layout.Possession, $"{label}  {share}% – {100 - share}%", clockStyle);
        }

        private void DrawScoreTeam(Rect crest, Rect name, WorldClub club, string team)
        {
            string initials = CrestInitials(club, team);
            teamCaption.text = team.ToUpperInvariant();
            teamNameStyle.CalcMinMaxWidth(teamCaption, out float longestWord, out _);
            bool useCode = longestWord > name.width || teamNameStyle.CalcHeight(teamCaption, name.width) > name.height;
            int font = Mathf.Clamp(Mathf.FloorToInt(crest.width / 3.5f), 7, 12);
            HubTheme.Crest(crest, ClubPrimary32(club), ClubSecondary32(club),
                useCode ? string.Empty : initials, font);
            if (useCode)
                HubTheme.FittedLabel(name, initials, teamNameStyle);
            else
                GUI.Label(name, teamCaption, teamNameStyle);
        }

        private Rect DrawLiveControls(Rect safeArea, Rect boardRect)
        {
            if ((!live && !cornerPrepActive) || halfTimePending || matchFinished)
                return Rect.zero;

            if (live)
            {
                var pauseRect = MatchTouchControls.PauseButton(safeArea);
                if (Application.isMobilePlatform)
                    DrawTouchButton(MatchControl.Pause, pauseRect, "II", pauseIconStyle);
                else if (GUI.Button(pauseRect, "II", pauseIconStyle))
                    PauseMatch();
            }
            if (paused)
                return Rect.zero;

            var map = RadarBounds(safeArea, boardRect);
            radar.Draw(map, ball, FootballPlayerController.ActiveUserPlayer ?? userPlayer, buttonStyle, passPreview);
            if (Application.isMobilePlatform)
                DrawMobileControls();
            return map;
        }

        private void DrawKeyboardHelp(Rect safe)
        {
            bool narrow = safe.width < 720f;
            string movement = narrow ? "WASD  Move   •   Shift  Sprint   •   Esc  Pause"
                : "WASD / arrows  Move   •   Shift  Sprint   •   Tab  Switch   •   M  Map   •   P / Esc  Pause";
            string actions;
            if (cornerPrepActive)
                actions = "Z  Avoid   •   V  Shield   •   Enter  Deliver";
            else if (ball != null && ball.Owner != null && ball.Owner.TeamId != 1)
                actions = "Tab  Switch   •   X  Tackle   •   Left Alt  Jockey   •   C  Press";
            else if (narrow)
                actions = "E  Pass   •   Q  Through   •   Space  Shoot   •   F  Cross";
            else
                actions = "E  Pass   •   R  Lob   •   Q  Through   •   F  Cross   •   G  Run   •   " +
                    "E + G  Follow   •   Space  Shoot   •   B  Low   •   V  Shield";

            float left = safe.x + 8f;
            float width = safe.width - 16f;
            HubTheme.FittedLabel(new Rect(left, safe.yMax - 48f, width, 21f), movement, helpStyle);
            HubTheme.FittedLabel(new Rect(left, safe.yMax - 27f, width, 21f), actions, helpStyle);
        }

        private void DrawCommentary(Rect safeArea, float meterBottom, Rect map)
        {
            commentaryStyle ??= HubTheme.Label(
                HubTheme.ResponsiveFontSize(48f, 14, 24), HubTheme.TextColor, TextAnchor.MiddleCenter, true, true);
            var commentaryY = Mathf.Max(meterBottom + 5f, safeArea.yMin + 120f);
            var inset = safeArea.width * .12f;
            if (map.yMax > commentaryY)
                inset = Mathf.Max(inset, map.xMax - safeArea.xMin + 6f);
            if (Application.isMobilePlatform && touches.ActionSize > 0f)
                inset = Mathf.Max(inset, 18f + 2.1f * touches.ActionSize);
            var commentaryRect = new Rect(safeArea.xMin + inset, commentaryY,
                safeArea.width - 2f * inset, 42f);
            if (commentaryRect.width < 160f)
                return;

            GUI.Box(commentaryRect, string.Empty, panelStyle);
            GUI.Label(commentaryRect, commentary, commentaryStyle);
        }

        // Keep the player's identity visible while the meter switches between
        // stamina, shot power and a queued first-time action.
        private float DrawPlayerMeter(Rect board)
        {
            var player = FootballPlayerController.ActiveUserPlayer;
            if (player == null)
                player = userPlayer;
            if (player == null)
                return board.yMax;

            if (meterPlayer != player)
            {
                meterPlayer = player;
                meterNumber = "#" + player.ShirtNumber;
                string fullName = player.gameObject.name.Trim();
                int space = fullName.LastIndexOf(' ');
                meterName = space < 0 ? fullName : fullName.Substring(space + 1);
            }

            float width = Mathf.Min(board.width, 420f);
            int font = Mathf.Clamp(Mathf.FloorToInt(width / 25f), 10, 15);
            float height = font * 2f + 10f;
            var strip = new Rect(board.center.x - width * .5f, board.yMax + 4f, width, height);
            GUI.Box(strip, GUIContent.none, scoreboardStyle);
            playerLabelStyle ??= HubTheme.Label(font, HubTheme.TextColor, TextAnchor.MiddleLeft, true);
            playerLabelStyle.fontSize = font;
            playerLabelStyle.clipping = TextClipping.Ellipsis;

            var portrait = new Rect(strip.x + 5f, strip.y + 3f, height - 6f, height - 6f);
            portraitCache.Draw(portrait, player.FaceVariant, player.SkinTone);
            float numberWidth = font * 2.8f;
            var number = new Rect(portrait.xMax + 4f, strip.y, numberWidth, height);
            GUI.Label(number, meterNumber, playerLabelStyle);

            float split = strip.x + width * .54f;
            GUI.Label(new Rect(number.xMax, strip.y, Mathf.Max(0f, split - number.xMax - 4f), height),
                meterName, playerLabelStyle);
            float available = strip.xMax - split - 6f;
            // A queued first touch takes the meter slot ahead of any charge the player has already started.
            if (live && ball != null && ball.PendingAction is OneTouchAction pending)
            {
                var action = pending.ToString().ToUpperInvariant();
                var caption = new GUIContent("1-TOUCH  " + action);
                if (playerLabelStyle.CalcSize(caption).x > available)
                    caption.text = "1T  " + action;
                GUI.Label(new Rect(split, strip.y, available, height), caption, playerLabelStyle);
                return strip.yMax;
            }

            bool charging = live && player.ShotCharge01 > 0f;
            if (!charging && live && player.HasBall && player.PassHold01 > 0f)
            {
                bool throwing = IsThrowInTaker(player);
                string type = throwing ? "THROW" : player.LobReady ? "LOB" : "PASS";
                string target = passPreview != null ? $"{type}   #{passPreview.ShirtNumber}" : "NO TARGET";
                GUI.Label(new Rect(split, strip.y + 1f, available, height - 10f), target, playerLabelStyle);
                HubTheme.Bar(new Rect(split, strip.yMax - 9f, available, 5f), throwing ? 1f : player.PassHold01,
                    passPreview != null ? HubTheme.PositiveColor : HubTheme.WarningColor);
                return strip.yMax;
            }
            float value = Mathf.Clamp01(charging ? player.ShotCharge01 : player.Stamina01);
            var color = charging || (value >= .25f && value < .55f)
                ? new Color32(0xFA, 0xB8, 0x33, 0xFF)
                : value < .25f ? new Color32(0xEC, 0x40, 0x38, 0xFF)
                : new Color32(0x40, 0xDB, 0x94, 0xFF);
            GUI.Label(new Rect(split, strip.y + 1f, available, height - 10f),
                (charging ? "PWR  " : "STA  ") + Mathf.RoundToInt(value * 100f) + "%", playerLabelStyle);
            HubTheme.Bar(new Rect(split, strip.yMax - 9f, available, 5f), value, color);
            return strip.yMax;
        }

        private void UpdateCommentary()
        {
            var lines = new List<string>();
            var minute = CurrentMinute();
            var owner = ball != null ? ball.Owner : null;

            if (owner == null)
            {
                lines.Add(ball != null && ball.Speed > 9f
                    ? "The ball breaks loose and both sides race to the second ball."
                    : "Both teams close in as possession hangs in the balance.");
            }
            else if (owner.IsGoalkeeper)
            {
                var team = owner.TeamId == 1 ? homeTeamName : awayTeamName;
                lines.Add($"{team}'s goalkeeper settles the ball and looks upfield.");
                lines.Add($"{team} can reset their shape from the back.");
            }
            else
            {
                var team = owner.TeamId == 1 ? homeTeamName : awayTeamName;
                var progress = Mathf.Clamp01(
                    owner.transform.position.z * owner.TeamDirection / (PitchLength * 0.5f));
                var nearestOpponent = float.PositiveInfinity;

                foreach (var candidate in FootballPlayerController.All)
                {
                    if (candidate == null || candidate.TeamId == owner.TeamId)
                        continue;

                    var separation = candidate.transform.position - owner.transform.position;
                    separation.y = 0f;
                    nearestOpponent = Mathf.Min(nearestOpponent, separation.magnitude);
                }

                var trailing = owner.TeamId == 1 ? homeScore < awayScore : awayScore < homeScore;
                if (minute >= 75 && trailing)
                    lines.Add($"{team} push forward in search of an equaliser.");
                if (progress >= 0.68f)
                    lines.Add($"{team} work the ball into the attacking third.");
                if (nearestOpponent < 3.2f)
                    lines.Add("The nearest defender closes quickly; the ball carrier has little time.");
                else if (progress < 0.32f)
                    lines.Add($"{team} build patiently from the back.");

                var totalPossession = homePossession + awayPossession;
                if (totalPossession > 12f)
                {
                    var homeShare = homePossession / totalPossession;
                    if (homeShare > 0.62f)
                        lines.Add($"{homeTeamName} have controlled much of the possession so far.");
                    else if (homeShare < 0.38f)
                        lines.Add($"{awayTeamName} have controlled much of the possession so far.");
                }

                if (lines.Count == 0)
                    lines.Add($"{team} keep the ball moving through midfield.");
            }

            if (minute >= 85 && homeScore == awayScore)
                lines.Add("The match is finely balanced as the final minutes tick away.");

            commentary = lines[Random.Range(0, lines.Count)];
        }

        private static Rect SafeGuiArea()
        {
            var safe = Screen.safeArea;
            // Unity measures the safe area from the bottom. The HUD and touch hitboxes share a top-left origin.
            return new Rect(safe.xMin, Screen.height - safe.yMax, safe.width, safe.height);
        }

        private Rect RadarBounds(Rect safe, Rect board)
        {
            if (ball == null || (broadcastCamera != null && broadcastCamera.ShowingCelebration))
                return Rect.zero;
            return TacticalRadar.Bounds(safe, board, Application.isMobilePlatform ? JoystickRadius : 0f);
        }

        private void ResetMatchInput()
        {
            touches.Reset();
            var player = FootballPlayerController.ActiveUserPlayer;
            if (player == null)
                player = userPlayer;
            if (player == null)
                return;
            player.SetMobileMove(Vector2.zero);
            player.SetMobileCornerAvoidanceHeld(false);
            player.SetMobileCornerShieldHeld(false);
            player.ClearQueuedActions();
        }

        private void UpdateMobileControls()
        {
            if ((!live && !cornerPrepActive) || halfTimePending || userPlayer == null)
            {
                if (touches.ActionSize > 0f)
                    ResetMatchInput();
                return;
            }

            var owner = ball != null ? ball.Owner : null;
            var context = cornerPrepActive ? TouchContext.Corner :
                owner == null ? TouchContext.LooseBall :
                owner == userPlayer ? TouchContext.Carrying :
                owner.TeamId == userPlayer.TeamId ? TouchContext.Supporting : TouchContext.Defending;
            var position = userPlayer.transform.position;
            var safe = SafeGuiArea();
            var map = RadarBounds(safe, MatchTouchControls.Scoreboard(safe));
            touches.BeginFrame(safe, JoystickRadius, radar.HitArea(map), context,
                Mathf.Abs(position.x) >= 14f && position.z * userPlayer.TeamDirection >= 8f,
                ball != null && ball.CanQueueOneTouch(userPlayer));
            for (int i = 0; i < Input.touchCount; i++)
            {
                var touch = Input.GetTouch(i);
                var point = new Vector2(touch.position.x, Screen.height - touch.position.y);
                touches.Read(touch.fingerId, touch.phase, point);
            }
            touches.EndFrame();

            if (touches.Tapped(MatchControl.Pause))
            {
                PauseMatch();
                return;
            }
            if (touches.Tapped(MatchControl.Radar))
                radar.Toggle();

            if (cornerPrepActive)
            {
                userPlayer.SetMobileMove(touches.Move);
                userPlayer.SetMobileCornerAvoidanceHeld(touches.Held(MatchControl.Avoid));
                userPlayer.SetMobileCornerShieldHeld(touches.Held(MatchControl.CornerShield));
                if (touches.Tapped(MatchControl.Deliver))
                    ConfirmCornerPreparation();
                return;
            }

            if (touches.Tapped(MatchControl.Switch))
            {
                var next = userPlayer.SwitchToNearestTeammate();
                if (next != userPlayer)
                {
                    userPlayer = next;
                    broadcastCamera?.SetControlledPlayer(next.transform);
                    autoSwitchTimer = .9f;
                    touches.CancelActions();
                }
            }

            userPlayer.SetMobileMove(touches.Move, touches.Held(MatchControl.Sprint));
            // Clear interrupted charges before the player reads the new holds. A lost touch must never fire a shot.
            userPlayer.CancelInterruptedCharges(touches);
            userPlayer.SetMobileShotHeld(touches.Held(MatchControl.Shoot));
            userPlayer.SetMobilePassHeld(touches.Held(MatchControl.Pass));
            userPlayer.SetMobileCrossHeld(touches.Held(MatchControl.Cross));
            userPlayer.SetMobileDinkHeld(touches.Held(MatchControl.Dink));
            userPlayer.SetMobileJockeyHeld(touches.Held(MatchControl.Jockey));
            userPlayer.SetMobileSecondManPressHeld(touches.Held(MatchControl.Press));
            userPlayer.SetMobileShieldHeld(touches.Held(MatchControl.Shield));
            if (touches.Tapped(MatchControl.Tackle) && userPlayer.TackleCooldown <= 0f)
                userPlayer.QueueTackle();
            if (touches.Tapped(MatchControl.Through))
                userPlayer.QueueThroughBall();
            if (touches.Tapped(MatchControl.Chip))
                userPlayer.QueueChipShot();
            if (touches.Tapped(MatchControl.Finesse))
                userPlayer.QueueFinesseShot();
            if (touches.Tapped(MatchControl.Low))
                userPlayer.QueueLowDrivenShot();
            if (touches.Tapped(MatchControl.Run))
                SimpleFootballAI.TriggerCurvedRun(userPlayer);
            if (touches.Tapped(MatchControl.Follow))
                userPlayer.TogglePassFollowArm();
        }

        private void DrawMobileControls()
        {
            if (Event.current.type != EventType.Repaint || userPlayer == null || touches.ActionSize <= 0f)
                return;
            DrawJoystick(touches.StickCenter, JoystickRadius, touches.StickOffset);

            int font = Mathf.Clamp(Mathf.RoundToInt(touches.ActionSize * .16f), 8, 15);
            if (actionPrimaryStyle == null || actionPrimaryStyle.fontSize != font)
            {
                actionPrimaryStyle = HubTheme.CircleButton(font, true);
                actionSecondaryStyle = HubTheme.CircleButton(font);
                actionPrimaryStyle.padding = actionSecondaryStyle.padding = new RectOffset(1, 1, 1, 1);
            }

            for (var action = MatchControl.Shoot; action < MatchControl.Count; action++)
            {
                var rect = touches.Area(action);
                if (rect.width <= 0f)
                    continue;
                bool primary = action == MatchControl.Shoot || action == MatchControl.Deliver;
                var style = primary ? actionPrimaryStyle : actionSecondaryStyle;
                DrawTouchButton(action, rect, ActionCaption(action), style);
            }
        }

        private void DrawTouchButton(MatchControl action, Rect rect, string caption, GUIStyle style)
        {
            if (Event.current.type != EventType.Repaint)
                return;
            bool pressed = touches.Highlighted(action);
            style.Draw(rect, caption, pressed, pressed, false, false);
        }

        private string ActionCaption(MatchControl action)
        {
            switch (action)
            {
                case MatchControl.Shoot:
                    return ChargeLabel("SHOOT", userPlayer.ShotCharge01);
                case MatchControl.Pass:
                    if (IsThrowInTaker(userPlayer))
                        return "THROW";
                    return userPlayer.LobReady ? "LOB" : ChargeLabel("PASS", userPlayer.PassHold01);
                case MatchControl.Tackle:
                    float wait = userPlayer.TackleCooldown;
                    return wait > 0f ? $"WAIT\n{Mathf.CeilToInt(wait * 10f) / 10f:0.0}s" : "TACKLE";
                case MatchControl.Press:
                    return "PRESS";
                case MatchControl.Through:
                    return "THRU";
                case MatchControl.Sprint:
                    return "SPRINT";
                case MatchControl.Switch:
                    return "SWITCH";
                case MatchControl.Cross:
                    return ChargeLabel("CROSS", userPlayer.CrossHold01);
                case MatchControl.Chip:
                    return "CHIP";
                case MatchControl.Finesse:
                    return "FINESSE";
                case MatchControl.Shield:
                case MatchControl.CornerShield:
                    return "SHIELD";
                case MatchControl.Low:
                    return "LOW";
                case MatchControl.Jockey:
                    return "JOCKEY";
                case MatchControl.Dink:
                    return ChargeLabel("DINK", userPlayer.DinkHold01);
                case MatchControl.Run:
                    return "RUN";
                case MatchControl.Follow:
                    return userPlayer.PassFollowArmed ? "FOLLOW\nON" : "FOLLOW";
                case MatchControl.Avoid:
                    return "AVOID";
                case MatchControl.Deliver:
                    return "DELIVER";
                default:
                    return string.Empty;
            }
        }

        private static string ChargeLabel(string text, float amount) =>
            amount > .03f ? $"{text}\n{Mathf.RoundToInt(amount * 100f)}%" : text;

        private void DrawJoystick(Vector2 center, float radius, Vector2 offset)
        {
            if (joystickDisc == null)
                CreateJoystickTexture();
            GUI.color = new Color(0.03f, 0.08f, 0.13f, 0.45f);
            GUI.DrawTexture(new Rect(center.x - radius, center.y - radius, radius * 2f, radius * 2f),
                joystickDisc);
            GUI.color = new Color(0.31f, 0.86f, 0.97f, 0.9f);
            GUI.DrawTexture(new Rect(center.x - radius, center.y - radius, radius * 2f, radius * 2f),
                HubTheme.RingTexture());
            var knobRadius = radius * 0.37f;
            var knobCenter = center + offset;
            GUI.color = new Color(0.9f, 0.97f, 1f, 0.92f);
            GUI.DrawTexture(new Rect(knobCenter.x - knobRadius, knobCenter.y - knobRadius,
                knobRadius * 2f, knobRadius * 2f), joystickDisc);
            GUI.color = Color.white;
        }

        private void CreateJoystickTexture()
        {
            if (joystickDisc != null)
                return;
            const int size = 64;
            joystickDisc = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "FC 2026 Virtual Joystick Disc",
                hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Bilinear
            };
            var center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var distance = Vector2.Distance(new Vector2(x, y), center);
                    var alpha = Mathf.Clamp01((size * 0.48f - distance) / 2f);
                    joystickDisc.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            joystickDisc.Apply(false, true);
        }
    }
}
