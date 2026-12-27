using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using FC2026.Gameplay;
using FC2026.World;

namespace FC2026.Core
{
    // Sample touches before the player's Update detects a press or release.
    [DefaultExecutionOrder(-10)]
    public sealed class MatchManager3D : MonoBehaviour
    {
        private const float PitchWidth = PitchBoundary.PitchWidth;
        private const float PitchLength = PitchBoundary.PitchLength;
        private const float GoalWidth = PitchBoundary.GoalWidth;
        private const float GoalHeight = PitchBoundary.GoalHeight;

        private readonly List<(Transform transform, Vector3 start)> playerStarts = new();
        private readonly HashSet<Collider> goalFrame = new();
        private readonly HashSet<FootballPlayerController> offsideCandidates = new();
        private int offsideTeamDirection;
        private int offsideExemptionDirection;
        private FootballPlayerController throwInTaker;
        private FootballPlayerController indirectFreeKickTaker;
        private FootballPlayerController directFreeKickTaker;
        private FootballPlayerController goalKickTaker;
        private FootballPlayerController cornerRestartTaker;
        private FootballPlayerController kickoffTaker;

        private const float HalfDurationSeconds = 90f;

        private BallController ball;
        private GoalNet northNet;
        private GoalNet southNet;
        private Vector3 previousBallPosition;
        private bool hasPreviousBallPosition;
        private FootballPlayerController userPlayer;
        private BroadcastCameraController broadcastCamera;
        private int homeScore;
        private int awayScore;
        private bool resetting;
        private bool paused;
        private bool confirmRestart;
        private bool confirmAbandon;
        private bool live;
        private bool halfTimePending;
        private int half;
        private float halfElapsed;
        private float autoSwitchTimer;
        private float homePossession;
        private float awayPossession;
        private int homeShots;
        private int awayShots;
        private int homeShotsOnTarget;
        private int awayShotsOnTarget;
        private int homeTacklesWon;
        private int awayTacklesWon;
        private GUIStyle scoreStyle;
        private GUIStyle helpStyle;
        private GUIStyle goalStyle;
        private float goalBannerUntil;
        private string goalBanner = string.Empty;
        private GUIStyle buttonStyle;
        private GUIStyle primaryButtonStyle;
        private GUIStyle flowButtonStyle;
        private GUIStyle panelStyle;
        private GUIStyle labelSmallStyle;
        private Texture2D joystickDisc;
        private Texture2D modalBackdrop;
        private float matchElapsed;
        private float nextCommentaryAt = 8f;
        private string commentary = "The referee gets us underway!";
        private bool matchFinished;
        private bool penaltyPending;
        private bool advantagePending;
        private bool freeKickPending;
        private FootballPlayerController freeKickTaker;
        private FootballPlayerController penaltyTaker;
        private bool cornerPrepActive;
        private int cornerPrepDirection;
        private Vector3 cornerPrepSpot;
        private FootballPlayerController cornerTaker;
        private float cornerShapeHoldUntil;
        private bool resultSaved;
        private GUIStyle commentaryStyle;
        private GUIStyle fullTimeStyle;
        private GUIStyle teamNameStyle;
        private GUIStyle clockStyle;
        private GUIStyle brandStyle;
        private GUIStyle scoreboardStyle;
        private GUIStyle playerLabelStyle;
        private PlayerPortraitCache portraitCache;
        private readonly TacticalRadar radar = new();
        private readonly MatchTouchControls touches = new();
        private static float JoystickRadius => Mathf.Clamp(Screen.height * 0.115f, 64f, 94f);
        private FootballPlayerController passPreview;
        private FootballPlayerController meterPlayer;
        private string meterName;
        private string meterNumber;
        private GUIStyle statStyle;
        private GUIStyle pauseIconStyle;
        private GUIStyle pauseCloseStyle;
        private GUIStyle actionPrimaryStyle;
        private GUIStyle actionSecondaryStyle;
        private int styleScreenWidth = -1;
        private int styleScreenHeight = -1;

        private Vector3[] homeFormation;
        private string formationId = "4-3-3";
        private string homeTeamName = "HOME";
        private string awayTeamName = "AWAY";
        private WorldClub homeClub;
        private WorldClub awayClub;
        private CareerSaveData careerSave;
        private CareerNextFixture nextFixture;
        private bool cupTie;
        private MatchTacticPreset selectedTactic = MatchTacticPreset.Balanced;
        private MatchTacticPreset opponentBaseTactic = MatchTacticPreset.Balanced;
        private MatchTacticPreset opponentTactic = MatchTacticPreset.Balanced;
        private float nextOpponentTacticCheck;
        private MatchDifficultyPreset selectedDifficulty = MatchDifficultyPreset.Standard;
        private MatchDifficultyPreset selectedTeammateDifficulty = MatchDifficultyPreset.Standard;
        private bool cupShootoutPending;
        private CareerShootout cupShootout;
        private string matchLabel = "LEAGUE";

        public static MatchManager3D Instance { get; private set; }
        public static bool IsLive => Instance != null && Instance.live;
        public bool Live => live;
        public int GetGoalDifferenceForTeam(int teamId) =>
            teamId == 1 ? homeScore - awayScore : awayScore - homeScore;
        public float RemainingMatchFraction =>
            Mathf.Clamp01(1f - matchElapsed / (HalfDurationSeconds * 2f));
        public bool IsPenaltyTaker(FootballPlayerController controller) =>
            penaltyPending && penaltyTaker == controller && ball != null && ball.IsOwnedBy(controller);

        public bool IsFreeKickTaker(FootballPlayerController controller) =>
            freeKickPending && freeKickTaker == controller && ball != null && ball.IsOwnedBy(controller);

        public bool ShouldHoldForSetPiece(FootballPlayerController player)
        {
            if (player == null || ball == null)
                return false;

            if (kickoffTaker != null && ball.IsOwnedBy(kickoffTaker))
                return player != kickoffTaker;

            var penaltySetup = penaltyPending && penaltyTaker != null &&
                               ball.IsOwnedBy(penaltyTaker) && player != penaltyTaker;
            var freeKickSetup = freeKickPending && freeKickTaker != null &&
                                ball.IsOwnedBy(freeKickTaker) && player != freeKickTaker;
            var goalKickSetup = goalKickTaker != null && ball.IsOwnedBy(goalKickTaker) &&
                                player.TeamDirection != goalKickTaker.TeamDirection &&
                                IsInsideGoalKickPenaltyArea(player, goalKickTaker.TeamDirection);
            var throwSetup = throwInTaker != null && ball.IsOwnedBy(throwInTaker) &&
                             player.TeamDirection != throwInTaker.TeamDirection &&
                             FlatDistance(player.transform.position, throwInTaker.transform.position) <= 2.5f;
            return penaltySetup || freeKickSetup || goalKickSetup || throwSetup;
        }

        public static bool IsCornerPrep => Instance != null && Instance.cornerPrepActive;
        public bool IsThrowInTaker(FootballPlayerController player) => throwInTaker == player;
        public bool IsIndirectFreeKickTaker(FootballPlayerController player) => indirectFreeKickTaker == player;
        public bool IsDirectFreeKickTaker(FootballPlayerController player) => directFreeKickTaker == player;
        public bool IsGoalKickTaker(FootballPlayerController player) => goalKickTaker == player;
        public bool IsCornerRestartTaker(FootballPlayerController player) => cornerRestartTaker == player;
        public bool IsKickoffTaker(FootballPlayerController player) => kickoffTaker == player;

        public void CompleteKickoff(FootballPlayerController taker)
        {
            if (kickoffTaker == taker)
                kickoffTaker = null;
        }

        public void RegisterKickoffTouch(FootballPlayerController player)
        {
            if (kickoffTaker != null && player != kickoffTaker)
                kickoffTaker = null;
        }
        public bool HasOffsideRestartExemption(FootballPlayerController player) =>
            player != null && offsideExemptionDirection == player.TeamDirection;

        public void CompleteThrowIn(FootballPlayerController taker)
        {
            if (throwInTaker == taker)
                throwInTaker = null;
        }

        public void CompleteIndirectFreeKick(FootballPlayerController taker)
        {
            if (indirectFreeKickTaker == taker)
                indirectFreeKickTaker = null;
        }

        public void CompletePenalty(FootballPlayerController taker)
        {
            if (penaltyTaker == taker)
            {
                penaltyTaker = null;
                penaltyPending = false;
            }
        }

        public void CompleteDirectFreeKick(FootballPlayerController taker)
        {
            if (directFreeKickTaker == taker)
                directFreeKickTaker = null;
        }

        public void CompleteGoalKick(FootballPlayerController taker)
        {
            if (goalKickTaker == taker)
                goalKickTaker = null;
        }

        public void CompleteCornerRestart(FootballPlayerController taker)
        {
            if (cornerRestartTaker == taker)
                cornerRestartTaker = null;
        }
        public int CornerPrepDirection => cornerPrepDirection;
        public Vector3 CornerPrepSpot => cornerPrepSpot;
        public FootballPlayerController CornerPrepTaker => cornerTaker;
        public bool CornerPlayersPositioning => cornerPrepActive ||
            (cornerTaker != null && ball != null &&
             (ball.IsOwnedBy(cornerTaker) ||
              (Time.time < cornerShapeHoldUntil && ball.LastKicker == cornerTaker.transform)));


        private void Awake()
        {
            Instance = this;
            portraitCache = PlayerPortraitCache.For(gameObject);
            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Screen.orientation = ScreenOrientation.AutoRotation;
            Screen.autorotateToPortrait = false;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft = true;
            Screen.autorotateToLandscapeRight = true;

            var career = CareerSaveSystem.Load();
            careerSave = career;
            formationId = career != null ? career.formationId : "4-3-3";
            homeFormation = CareerFormationSystem.GetPositions(career != null ? career.formationId : null,
                career != null ? career.tacticalStyle : null);
            ResolveTeamNames(career);

            BuildWorld();
            CreateJoystickTexture();
            StartCoroutine(StartMatch());
        }

        private Material crowdMaterial;
        private readonly List<UnityEngine.Object> stadiumAssets = new();

        private void OnDestroy()
        {
            radar.Release();
            foreach (var asset in stadiumAssets)
                if (asset != null) Destroy(asset);

            if (paused)
                Time.timeScale = 1f;

            // This joystick texture belongs only to the current match instance.
            if (joystickDisc != null)
                Destroy(joystickDisc);

            if (Instance == this)
                Instance = null;
        }

        private void OnApplicationPause(bool isPaused)
        {
            // Keep active matches paused after a phone call or app switch.
            if (!isPaused) return;
            if (live) PauseMatch();
            else if (cornerPrepActive) ResetMatchInput();
        }

        private void ResolveTeamNames(CareerSaveData career)
        {
            if (career == null)
                return;

            nextFixture = CareerLeagueSystem.GetNextFixture(career);
            cupTie = nextFixture.Kind == CareerFixtureKind.Cup;
            matchLabel = cupTie ? CareerCupSystem.ShortRoundName(nextFixture.Round) : "LEAGUE";

            homeClub = WorldDatabase.GetClub(career.managedClubId);
            awayClub = WorldDatabase.GetClub(nextFixture.OpponentClubId);
            homeTeamName = homeClub != null ? homeClub.Name : "HOME";
            awayTeamName = awayClub != null ? awayClub.Name : "AWAY";
        }

        private IEnumerator StartMatch()
        {
            yield return new WaitForSeconds(1.1f);
            yield return StartCoroutine(BeginKickoff(1, 0.7f));
        }

        private void Update()
        {
            if (matchFinished)
                return;

            if (!paused && (live || cornerPrepActive) && Input.GetKeyDown(KeyCode.M))
                radar.Toggle();

            if (cornerPrepActive && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)))
                ConfirmCornerPreparation();

            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.P))
            {
                if (paused)
                    ResumeMatch();
                else if (live)
                    PauseMatch();
            }

            if (paused)
                return;

            if (!cornerPrepActive && float.IsPositiveInfinity(cornerShapeHoldUntil) &&
                cornerTaker != null && ball != null && ball.LastKicker == cornerTaker.transform)
                cornerShapeHoldUntil = Time.time + 4.2f;

            if (Input.GetKeyDown(KeyCode.Alpha1))
                ApplyHomeTactic(MatchTacticPreset.Balanced);
            else if (Input.GetKeyDown(KeyCode.Alpha2))
                ApplyHomeTactic(MatchTacticPreset.HighPress);
            else if (Input.GetKeyDown(KeyCode.Alpha3))
                ApplyHomeTactic(MatchTacticPreset.CounterAttack);
            else if (Input.GetKeyDown(KeyCode.Alpha4))
                ApplyCpuDifficulty(MatchDifficultyPreset.Easy);
            else if (Input.GetKeyDown(KeyCode.Alpha5))
                ApplyCpuDifficulty(MatchDifficultyPreset.Standard);
            else if (Input.GetKeyDown(KeyCode.Alpha6))
                ApplyCpuDifficulty(MatchDifficultyPreset.Hard);
            else if (Input.GetKeyDown(KeyCode.Alpha7))
                ApplyTeammateCpuDifficulty(MatchDifficultyPreset.Easy);
            else if (Input.GetKeyDown(KeyCode.Alpha8))
                ApplyTeammateCpuDifficulty(MatchDifficultyPreset.Standard);
            else if (Input.GetKeyDown(KeyCode.Alpha9))
                ApplyTeammateCpuDifficulty(MatchDifficultyPreset.Hard);

            if (userPlayer == null || !userPlayer.IsUserControlled)
                FindUserPlayer();

            if (Application.isMobilePlatform)
                UpdateMobileControls();

            if (halfTimePending || !live)
                return;

            // The clock and possession start with the first kick.
            if (kickoffTaker != null && ball != null && ball.IsOwnedBy(kickoffTaker))
                return;

            halfElapsed += Time.deltaTime;
            matchElapsed += Time.deltaTime;
            if (matchElapsed >= nextOpponentTacticCheck)
            {
                UpdateOpponentTactic();
                nextOpponentTacticCheck = matchElapsed + 4f;
            }
            TrackPossession();

            if (halfElapsed >= HalfDurationSeconds)
            {
                EndHalf();
                return;
            }

            if (matchElapsed >= nextCommentaryAt)
            {
                UpdateCommentary();
                nextCommentaryAt = matchElapsed + Random.Range(12f, 21f);
            }

            UpdateAutoSwitch();

            if (ball == null)
                return;

            // A penalty ends when the taker strikes the ball; rebounds then play normally.
            if (penaltyPending && penaltyTaker != null && !ball.IsOwnedBy(penaltyTaker))
            {
                penaltyPending = false;
                penaltyTaker = null;
            }
            if (freeKickPending && freeKickTaker != null && !ball.IsOwnedBy(freeKickTaker))
            {
                freeKickPending = false;
                freeKickTaker = null;
            }

            var position = ball.transform.position;
            var previousPosition = hasPreviousBallPosition ? previousBallPosition : position;
            if (Mathf.Abs(position.x) > PitchWidth * 0.5f + ball.WorldRadius ||
                Mathf.Abs(position.z) > PitchLength * 0.5f + ball.WorldRadius || position.y < -2f)
            {
                HandleOutOfPlay(position, previousPosition);
            }
            previousBallPosition = ball.transform.position;
            hasPreviousBallPosition = true;
        }

        // Share a single selection between the meter and the radar, even when
        // IMGUI invokes OnGUI several times during the same frame.
        private void LateUpdate()
        {
            var player = FootballPlayerController.ActiveUserPlayer;
            passPreview = live && player != null && player.PassHold01 > 0f
                ? player.PreviewPassTarget(player.LobReady)
                : null;
        }

        private void PauseMatch()
        {
            if (!live || paused)
                return;

            ball?.CancelOneTouchAction();
            ResetMatchInput();
            paused = true;
            live = false;
            Time.timeScale = 0f;
        }

        private void ResumeMatch()
        {
            if (!paused)
                return;

            paused = false;
            live = true;
            Time.timeScale = 1f;
            confirmRestart = false;
            confirmAbandon = false;
        }

        private void RestartMatch()
        {
            if (half > 0)
                SwitchSides();

            paused = false;
            Time.timeScale = 1f;
            live = false;
            homeScore = 0;
            awayScore = 0;
            homePossession = 0f;
            awayPossession = 0f;
            homeShots = awayShots = 0;
            homeShotsOnTarget = awayShotsOnTarget = 0;
            homeTacklesWon = awayTacklesWon = 0;
            half = 0;
            halfElapsed = 0f;
            matchElapsed = 0f;
            nextCommentaryAt = 8f;
            autoSwitchTimer = 0f;
            matchFinished = false;
            resultSaved = false;
            halfTimePending = false;
            cupShootoutPending = false;
            resetting = false;
            confirmRestart = false;
            confirmAbandon = false;
            goalBanner = string.Empty;
            goalBannerUntil = 0f;
            commentary = "The referee gets us underway!";
            nextOpponentTacticCheck = 0f;
            ApplyOpponentTactic(opponentBaseTactic);
            userPlayer?.ClearQueuedActions();
            StartCoroutine(BeginKickoff(1, 0.45f));
        }

        private void AbandonMatch()
        {
            ResumeMatch();
            CompleteCareerMatch(false);
        }

        private void FindUserPlayer()
        {
            foreach (var controller in FootballPlayerController.All)
            {
                if (controller == null || !controller.IsUserControlled)
                    continue;
                userPlayer = controller;
                broadcastCamera?.SetControlledPlayer(userPlayer.transform);
                return;
            }
        }

        private void TrackPossession()
        {
            var owner = ball != null ? ball.Owner : null;
            if (owner == null)
                return;

            if (owner.TeamId == 1) homePossession += Time.deltaTime;
            else awayPossession += Time.deltaTime;
        }

        public void RecordShot(int teamId, bool onTarget)
        {
            if (teamId == 1)
            {
                homeShots++;
                if (onTarget) homeShotsOnTarget++;
            }
            else
            {
                awayShots++;
                if (onTarget) awayShotsOnTarget++;
            }
        }

        public int GetTacklesWon(int teamId) => teamId == 1 ? homeTacklesWon : awayTacklesWon;

        public void RecordTackleWon(int teamId)
        {
            if (teamId == 1) homeTacklesWon++;
            else awayTacklesWon++;
        }

        public void RegisterPassForOffside(FootballPlayerController passer)
        {
            offsideCandidates.Clear();
            offsideTeamDirection = 0;
            if (passer == null)
                return;

            if (offsideExemptionDirection == passer.TeamDirection)
            {
                offsideExemptionDirection = 0;
                return;
            }

            var attackDirection = passer.TeamDirection;
            var lastDefender = float.NegativeInfinity;
            var secondLastDefender = float.NegativeInfinity;
            foreach (var candidate in FootballPlayerController.All)
            {
                if (candidate == null || candidate.TeamDirection == attackDirection)
                    continue;

                var goalSidePosition = candidate.transform.position.z * attackDirection;
                if (goalSidePosition > lastDefender)
                {
                    secondLastDefender = lastDefender;
                    lastDefender = goalSidePosition;
                }
                else if (goalSidePosition > secondLastDefender)
                {
                    secondLastDefender = goalSidePosition;
                }
            }

            if (secondLastDefender == float.NegativeInfinity)
                return;

            var ballPosition = ball != null ? ball.Position : passer.transform.position;
            var offsideLine = Mathf.Max(ballPosition.z * attackDirection, secondLastDefender);
            foreach (var candidate in FootballPlayerController.All)
            {
                if (candidate == null || candidate == passer || candidate.TeamDirection != attackDirection)
                    continue;

                var goalSidePosition = candidate.transform.position.z * attackDirection;
                if (goalSidePosition > 0f && goalSidePosition > offsideLine)
                    offsideCandidates.Add(candidate);
            }

            if (offsideCandidates.Count > 0)
                offsideTeamDirection = attackDirection;
        }

        // Read the snapshot from the last kick without awarding a free kick.
        public bool IsPendingOffside(FootballPlayerController player) =>
            player != null && player.TeamDirection == offsideTeamDirection &&
            offsideCandidates.Contains(player);

        public bool CheckOffsideContact(FootballPlayerController player, bool playerHasControl = false)
        {
            if (player == null || !live || resetting)
                return false;

            var isOffside = IsPendingOffside(player);
            if (isOffside || playerHasControl)
            {
                offsideCandidates.Clear();
                offsideTeamDirection = 0;
            }
            offsideExemptionDirection = 0;

            if (!isOffside)
                return false;

            var spot = new Vector3(
                Mathf.Clamp(player.transform.position.x, -PitchWidth * 0.5f + 1f, PitchWidth * 0.5f - 1f),
                0.14f,
                Mathf.Clamp(player.transform.position.z, -PitchLength * 0.5f + 1f, PitchLength * 0.5f - 1f));
            commentary = "Offside. The defending team will restart play.";
            StartCoroutine(RestartPlay(spot, -player.TeamDirection, false, 0.9f, "OFFSIDE"));
            return true;
        }

        private void UpdateAutoSwitch()
        {
            if (userPlayer == null || ball == null)
                return;

            autoSwitchTimer = Mathf.Max(0f, autoSwitchTimer - Time.deltaTime);
            if (autoSwitchTimer > 0f)
                return;

            var owner = ball.Owner;
            if (owner == null || owner.TeamDirection == userPlayer.TeamDirection)
                return;

            var ballPosition = FootballPlayerController.SwitchTarget(ball, userPlayer.TeamId);
            var userDistance = FlatDistance(userPlayer.transform.position, ballPosition);
            var best = FootballPlayerController.FindNearestTo(ballPosition, userPlayer.TeamDirection, true);
            if (best == null || best == userPlayer)
                return;

            var bestDistance = FlatDistance(best.transform.position, ballPosition);
            if (bestDistance > userDistance - 5f)
                return;

            // Auto-switch to the player who passed the distance check. Manual cycling
            // can skip that player when the user recently switched away from them.
            SetControlledPlayer(best);
            autoSwitchTimer = 0.9f;
        }

        private static float FlatDistance(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }

        private void EndHalf()
        {
            if (half == 0)
            {
                halfTimePending = true;
                live = false;
                commentary = "Half time. The players head in for the break.";
                return;
            }

            FinishMatch();
        }

        private void ApplyHomeTactic(MatchTacticPreset preset)
        {
            selectedTactic = preset;
            foreach (var player in FootballPlayerController.All)
            {
                if (player == null || player.TeamId != 1)
                    continue;

                var ai = player.GetComponent<SimpleFootballAI>();
                if (ai != null)
                    ai.SetTacticPreset(preset);
            }
        }

        private void ApplyOpponentTactic(MatchTacticPreset preset)
        {
            var changed = opponentTactic != preset;
            opponentTactic = preset;
            foreach (var player in FootballPlayerController.All)
            {
                if (player == null || player.TeamId != -1)
                    continue;

                var ai = player.GetComponent<SimpleFootballAI>();
                if (ai != null)
                    ai.SetTacticPreset(preset);
            }

            if (!changed || !live)
                return;

            commentary = preset switch
            {
                MatchTacticPreset.HighPress => "The visitors push higher to win the ball.",
                MatchTacticPreset.CounterAttack => "The visitors look to break quickly.",
                _ => "The visitors return to a balanced shape."
            };
            nextCommentaryAt = matchElapsed + 14f;
        }

        private void UpdateOpponentTactic()
        {
            var goalDifference = awayScore - homeScore;
            var timeRemaining = RemainingMatchFraction;
            var tactic = opponentBaseTactic;

            if (goalDifference < 0 && (timeRemaining <= 0.42f || goalDifference <= -2))
                tactic = MatchTacticPreset.HighPress;
            else if (goalDifference > 0 && (timeRemaining <= 0.2f || goalDifference >= 2))
                tactic = MatchTacticPreset.CounterAttack;

            ApplyOpponentTactic(tactic);
        }

        private MatchTacticPreset ResolveOpponentBaseTactic()
        {
            if (awayClub == null)
                return MatchTacticPreset.Balanced;

            var identityHash = 0;
            var identity = !string.IsNullOrEmpty(awayClub.Id)
                ? awayClub.Id
                : awayClub.Name ?? string.Empty;
            for (var i = 0; i < identity.Length; i++)
                identityHash = (identityHash * 31 + identity[i]) % 3;

            var styleIndex = (Mathf.Max(0, awayClub.Strength) + identityHash) % 3;
            return (MatchTacticPreset)styleIndex;
        }

        private void ApplyCpuDifficulty(MatchDifficultyPreset preset)
        {
            selectedDifficulty = preset;
            foreach (var player in FootballPlayerController.All)
            {
                if (player == null || player.TeamId == 1)
                    continue;

                var ai = player.GetComponent<SimpleFootballAI>();
                if (ai != null)
                    ai.SetDifficultyPreset(preset);
            }
        }

        private void ApplyTeammateCpuDifficulty(MatchDifficultyPreset preset)
        {
            selectedTeammateDifficulty = preset;
            foreach (var player in FootballPlayerController.All)
            {
                if (player == null || player.TeamId != 1 || player.IsUserControlled)
                    continue;

                var ai = player.GetComponent<SimpleFootballAI>();
                if (ai != null)
                    ai.SetDifficultyPreset(preset);
            }
        }

        public void BeginSecondHalf()
        {
            if (!halfTimePending)
                return;

            halfTimePending = false;
            half = 1;
            halfElapsed = 0f;
            commentary = "The second half is under way.";
            SwitchSides();
            StartCoroutine(BeginKickoff(1, 1.05f));
        }

        private void FinishMatch()
        {
            matchFinished = true;
            live = false;
            halfTimePending = false;
            commentary = "Full time! The referee brings the match to an end.";
            goalBannerUntil = 0f;

            if (!cupTie || homeScore != awayScore || careerSave == null)
                return;

            var tie = CareerCupSystem.GetUserTie(careerSave);
            if (tie == null)
                return;

            cupShootout = CareerCupSystem.SimulateShootout(careerSave, tie, tie.Round);
            cupShootoutPending = true;
            commentary = cupShootout.UserWon
                ? $"Penalties! {homeTeamName} win the shootout {cupShootout.UserScore}-{cupShootout.OpponentScore}."
                : $"Penalties! {awayTeamName} win the shootout {cupShootout.OpponentScore}-{cupShootout.UserScore}.";
        }

        private void SwitchSides()
        {
            foreach (var controller in FootballPlayerController.All)
            {
                if (controller == null)
                    continue;
                controller.FlipSides();
                var ai = controller.GetComponent<SimpleFootballAI>();
                if (ai != null)
                    ai.FlipSides();
            }

            for (var i = 0; i < playerStarts.Count; i++)
            {
                var entry = playerStarts[i];
                playerStarts[i] = (entry.transform, new Vector3(-entry.start.x, entry.start.y, -entry.start.z));
            }

            userPlayer?.ClearQueuedActions();
        }

        private IEnumerator BeginKickoff(int kickoffTeamDirection, float delay)
        {
            advantagePending = false;
            freeKickPending = false;
            freeKickTaker = null;
            offsideCandidates.Clear();
            offsideTeamDirection = 0;
            offsideExemptionDirection = 0;
            kickoffTaker = null;
            live = false;
            resetting = true;

            if (ball != null)
            {
                northNet?.Clear();
                southNet?.Clear();
                ball.ResetBall(new Vector3(0f, 0.14f, 0f));
                broadcastCamera?.ResetView();
                previousBallPosition = ball.transform.position;
                hasPreviousBallPosition = true;
            }

            cornerTaker = null;
            cornerShapeHoldUntil = 0f;
            // Select from the original formation so the previous play cannot affect the choice.
            var bestProgress = float.NegativeInfinity;
            foreach (var entry in playerStarts)
            {
                if (entry.transform == null) continue;
                var player = entry.transform.GetComponent<FootballPlayerController>();
                if (player == null || player.TeamDirection != kickoffTeamDirection || player.IsGoalkeeper)
                    continue;
                var progress = entry.start.z * kickoffTeamDirection;
                if (progress <= bestProgress) continue;
                bestProgress = progress;
                kickoffTaker = player;
            }

            foreach (var entry in playerStarts)
            {
                if (entry.transform == null) continue;
                var player = entry.transform.GetComponent<FootballPlayerController>();
                if (player == null) continue;
                var direction = player.TeamDirection;
                var start = entry.start;
                if (player == kickoffTaker)
                    start = new Vector3(0f, start.y, -direction * 0.9f);
                else
                {
                    var depth = Mathf.Max(4f, -direction * start.z);
                    if (direction != kickoffTeamDirection && start.x * start.x + depth * depth < 9.6f * 9.6f)
                        depth = player.Role == PlayerRole.Forward ? 9.6f : 13f;
                    start.z = -direction * depth;
                }
                player.ClearQueuedActions();
                player.Body.linearVelocity = Vector3.zero;
                player.Body.angularVelocity = Vector3.zero;
                entry.transform.SetPositionAndRotation(start, Quaternion.LookRotation(Vector3.forward * direction));
            }

            yield return new WaitForSeconds(delay);
            resetting = false;
            if (ball != null && kickoffTaker != null)
            {
                if (userPlayer != null && userPlayer.TeamId == kickoffTaker.TeamId)
                    SetControlledPlayer(kickoffTaker);
                ball.ForcePossession(kickoffTaker);
            }

            goalBanner = "KICK OFF";
            goalBannerUntil = Time.time + 1.1f;
            live = true;
        }

        private void HandleOutOfPlay(Vector3 position, Vector3 previousPosition)
        {
            if (resetting)
                return;

            var lastDirection = LastTouchDirection();
            var exit = PitchBoundary.Classify(previousPosition.x, previousPosition.y, previousPosition.z,
                position.x, position.y, position.z, ball.WorldRadius, out var crossing);
            if (exit == PitchExit.Touchline)
            {
                var awarded = lastDirection == 0 ? 1 : -lastDirection;
                var crossingZ = crossing;
                var spot = new Vector3(
                    Mathf.Sign(position.x) * (PitchWidth * 0.5f - 0.5f),
                    0.14f,
                    Mathf.Clamp(crossingZ, -PitchLength * 0.5f + 0.5f, PitchLength * 0.5f - 0.5f));
                StartCoroutine(RestartPlay(spot, awarded, false, 1.05f, "THROW-IN"));
                return;
            }

            if (exit == PitchExit.Goal)
            {
                ResolveGoal(position.z < 0f);
                return;
            }

            if (exit == PitchExit.GoalLine)
            {
                var crossingX = crossing;
                var side = Mathf.Sign(position.z) >= 0f ? 1 : -1;
                var defendingDirection = -side;
                if (lastDirection == defendingDirection)
                {
                    var awarded = -defendingDirection;
                    var cornerX = Mathf.Sign(crossingX == 0f ? position.x : crossingX) *
                                  (PitchWidth * 0.5f - 0.5f);
                    var spot = new Vector3(cornerX, 0.14f, side * (PitchLength * 0.5f - 0.5f));
                    StartCoroutine(RestartPlay(spot, awarded, false, 1.3f, "CORNER"));
                }
                else
                {
                    var spot = new Vector3(0f, 0.14f, side * (PitchLength * 0.5f - 5.5f));
                    StartCoroutine(RestartPlay(spot, defendingDirection, true, 1.1f, "GOAL KICK"));
                }
                return;
            }

            if (position.y < -2f)
                StartCoroutine(RestartPlay(new Vector3(0f, 0.14f, 0f), 1, false, 0.8f, "RESTART"));
        }

        private void ResolveGoal(bool homeGoal)
        {
            var scorer = ball.LastKicker;
            var scorerController = scorer != null ? scorer.GetComponent<FootballPlayerController>() : null;
            var scoringDirection = homeGoal ? -1 : 1;
            var isGoalKick = ball.IsDirectGoalKickDelivery;
            if ((isGoalKick || ball.IsDirectCornerDelivery) && scorerController != null &&
                scorerController.TeamDirection != scoringDirection)
            {
                HandleGoalKickOrCornerOwnGoal(homeGoal, scorerController, isGoalKick);
                return;
            }

            if (ball.IsDirectKickoffDelivery && scorerController != null &&
                scorerController.TeamDirection != scoringDirection)
            {
                HandleKickoffOwnGoal(homeGoal, scorerController);
                return;
            }

            if (ball.IsDirectFreeKickDelivery && scorerController != null &&
                scorerController.TeamDirection != scoringDirection)
            {
                HandleDirectFreeKickOwnGoal(homeGoal, scorerController);
                return;
            }

            var isThrowIn = ball.IsDirectThrowInDelivery;
            if ((isThrowIn || ball.IsIndirectFreeKickDelivery) && scorerController != null)
            {
                HandleDirectRestartGoal(homeGoal, scorerController, isThrowIn);
                return;
            }
            // Do not give an own-goal scorer a celebration.
            RegisterGoal(homeGoal, scorerController != null && scorerController.TeamDirection == scoringDirection
                ? scorer.GetComponent<FootballMotionAnimator>() : null);
        }

        public bool AwardFoul(int fouledTeamDirection, Vector3 foulPosition)
        {
            if (!live || resetting || matchFinished || advantagePending)
                return false;

            var awardedDirection = fouledTeamDirection >= 0 ? 1 : -1;
            var spot = new Vector3(
                Mathf.Clamp(foulPosition.x, -PitchWidth * 0.5f + 1f, PitchWidth * 0.5f - 1f),
                0.14f,
                Mathf.Clamp(foulPosition.z, -PitchLength * 0.5f + 1f, PitchLength * 0.5f - 1f));
            var attackingProgress = spot.z * awardedDirection;
            var inPenaltyArea = Mathf.Abs(spot.x) <= 20.16f && attackingProgress >= 36f;
            var label = inPenaltyArea ? "PENALTY" : "FREE KICK";

            if (inPenaltyArea)
                spot = new Vector3(0f, 0.14f, awardedDirection * 41.5f);

            advantagePending = true;
            commentary = "Advantage. Play on.";
            StartCoroutine(ResolveFoulAdvantage(spot, awardedDirection, label));
            return true;
        }

        private IEnumerator ResolveFoulAdvantage(Vector3 spot, int awardedDirection, string label)
        {
            var advantageEnd = Time.time + 1.25f;
            while (Time.time < advantageEnd)
            {
                if (paused)
                {
                    yield return null;
                    continue;
                }

                if (matchFinished || resetting || !live)
                {
                    advantagePending = false;
                    yield break;
                }

                var currentOwner = ball != null ? ball.Owner : null;
                var currentLastKicker = ball != null && ball.LastKicker != null
                    ? ball.LastKicker.GetComponent<FootballPlayerController>()
                    : null;
                var opponentHasBall = currentOwner != null &&
                                      currentOwner.TeamDirection != awardedDirection;
                var opponentLastTouchedLooseBall = currentOwner == null &&
                    currentLastKicker != null && currentLastKicker.TeamDirection != awardedDirection;
                if (opponentHasBall || opponentLastTouchedLooseBall)
                    break;

                yield return null;
            }

            if (!advantagePending)
                yield break;

            advantagePending = false;
            if (matchFinished || resetting || !live)
                yield break;

            var owner = ball != null ? ball.Owner : null;
            var lastKicker = ball != null && ball.LastKicker != null
                ? ball.LastKicker.GetComponent<FootballPlayerController>()
                : null;
            var advantageRetained = owner != null && owner.TeamDirection == awardedDirection ||
                                    owner == null && lastKicker != null &&
                                    lastKicker.TeamDirection == awardedDirection;

            if (advantageRetained)
            {
                commentary = "Advantage played. Play continues.";
                yield break;
            }

            commentary = "The referee brings play back for a foul.";
            StartCoroutine(RestartPlay(spot, awardedDirection, false, 0.8f, label));
        }

        private static bool IsInsideGoalKickPenaltyArea(
            FootballPlayerController player, int goalKickTeamDirection)
        {
            if (player == null)
                return false;

            var position = player.transform.position;
            var distanceFromGoal = position.z * -goalKickTeamDirection;
            return Mathf.Abs(position.x) <= 20.2f &&
                   distanceFromGoal >= PitchLength * 0.5f - 16.5f &&
                   distanceFromGoal <= PitchLength * 0.5f;
        }

        private void StageGoalKickOpponents(int awardedDirection)
        {
            var outsidePenaltyAreaZ = -awardedDirection * (PitchLength * 0.5f - 16.5f - 0.65f);
            foreach (var player in FootballPlayerController.All)
            {
                if (player == null || player.TeamDirection == awardedDirection ||
                    !IsInsideGoalKickPenaltyArea(player, awardedDirection))
                    continue;

                var position = player.transform.position;
                position.z = outsidePenaltyAreaZ;
                player.transform.position = position;
                if (player.Body != null)
                {
                    player.Body.linearVelocity = Vector3.zero;
                    player.Body.angularVelocity = Vector3.zero;
                }
            }
        }

        private void PrepareThrowIn(
            Vector3 spot, int awardedDirection, FootballPlayerController taker)
        {
            var side = Mathf.Sign(spot.x);
            if (side == 0f)
                side = 1f;

            var throwPoint = new Vector3(side * PitchWidth * 0.5f, 0f, spot.z);
            foreach (var player in FootballPlayerController.All)
            {
                if (player == null || player == taker || player.TeamDirection == awardedDirection)
                    continue;

                var offset = player.transform.position - throwPoint;
                offset.y = 0f;
                if (offset.sqrMagnitude >= 2f * 2f)
                    continue;

                var direction = offset.sqrMagnitude < 0.01f
                    ? new Vector3(-side, 0f, 0f)
                    : offset.normalized;
                if (direction.x * side > 0f)
                    direction.x *= -1f;

                var position = throwPoint + direction * 2.15f;
                position.x = Mathf.Clamp(position.x, -PitchWidth * 0.5f + 0.05f, PitchWidth * 0.5f - 0.05f);
                position.z = Mathf.Clamp(position.z, -PitchLength * 0.5f + 0.05f, PitchLength * 0.5f - 0.05f);
                var distance = Vector2.Distance(
                    new Vector2(position.x, position.z), new Vector2(throwPoint.x, throwPoint.z));
                if (distance < 2.01f)
                {
                    position = throwPoint + new Vector3(-side * 2.15f, 0f, 0f);
                    position.z = Mathf.Clamp(position.z, -PitchLength * 0.5f + 0.05f,
                        PitchLength * 0.5f - 0.05f);
                }

                position.y = player.transform.position.y;
                player.transform.position = position;
                if (player.Body != null)
                {
                    player.Body.linearVelocity = Vector3.zero;
                    player.Body.angularVelocity = Vector3.zero;
                }
            }
        }

        private void PrepareFreeKickWall(Vector3 spot, int awardedDirection, FootballPlayerController taker)
        {
            if (taker == null)
                return;

            freeKickPending = true;
            freeKickTaker = taker;

            var goal = new Vector3(0f, 0f, awardedDirection * PitchLength * 0.5f);
            var towardGoal = goal - new Vector3(spot.x, 0f, spot.z);
            towardGoal.y = 0f;
            if (towardGoal.sqrMagnitude < 0.01f)
                towardGoal = new Vector3(0f, 0f, awardedDirection);
            towardGoal.Normalize();

            var distanceToGoal = Vector3.Distance(new Vector3(spot.x, 0f, spot.z), goal);
            var setWall = spot.z * awardedDirection >= 0f && distanceToGoal <= 32f;
            var wallPlayers = new HashSet<FootballPlayerController>();
            if (setWall)
            {
                var wallCount = distanceToGoal < 18f ? 5 : distanceToGoal < 25f ? 4 : 3;
                var wallCenter = new Vector3(spot.x, 0f, spot.z) + towardGoal * 9.5f;
                var wallSide = new Vector3(-towardGoal.z, 0f, towardGoal.x);
                var candidates = FootballPlayerController.All
                    .Where(player => player != null && player != taker &&
                                     player.TeamDirection != awardedDirection && !player.IsGoalkeeper)
                    .OrderBy(player => FlatDistance(player.transform.position, wallCenter))
                    .Take(wallCount)
                    .ToList();

                for (var i = 0; i < candidates.Count; i++)
                {
                    var player = candidates[i];
                    wallPlayers.Add(player);
                    var lateralOffset = (i - (candidates.Count - 1) * 0.5f) * 0.95f;
                    var position = wallCenter + wallSide * lateralOffset;
                    position.x = Mathf.Clamp(position.x, -PitchWidth * 0.5f + 1f, PitchWidth * 0.5f - 1f);
                    position.z = Mathf.Clamp(position.z, -PitchLength * 0.5f + 1f, PitchLength * 0.5f - 1f);
                    var wallDistance = Vector2.Distance(
                        new Vector2(position.x, position.z), new Vector2(spot.x, spot.z));
                    if (wallDistance < 9.5f)
                    {
                        position += towardGoal * (9.7f - wallDistance);
                        position.x = Mathf.Clamp(position.x, -PitchWidth * 0.5f + 1f, PitchWidth * 0.5f - 1f);
                        position.z = Mathf.Clamp(position.z, -PitchLength * 0.5f + 1f, PitchLength * 0.5f - 1f);
                    }
                    position.y = player.transform.position.y;
                    player.transform.position = position;
                    player.transform.rotation = Quaternion.LookRotation(-towardGoal, Vector3.up);
                    if (player.Body != null)
                    {
                        player.Body.linearVelocity = Vector3.zero;
                        player.Body.angularVelocity = Vector3.zero;
                    }
                }
            }

            // Move any nearby player outside the free-kick radius while preserving their side of the play.
            foreach (var player in FootballPlayerController.All)
            {
                if (player == null || player == taker || player.TeamDirection == awardedDirection ||
                    wallPlayers.Contains(player))
                    continue;

                var offset = player.transform.position - spot;
                offset.y = 0f;
                if (offset.sqrMagnitude >= 9.5f * 9.5f)
                    continue;

                if (offset.sqrMagnitude < 0.01f)
                    offset = -towardGoal;
                var position = spot + offset.normalized * 9.6f;
                position.x = Mathf.Clamp(position.x, -PitchWidth * 0.5f + 1f, PitchWidth * 0.5f - 1f);
                position.z = Mathf.Clamp(position.z, -PitchLength * 0.5f + 1f, PitchLength * 0.5f - 1f);
                var stagedDistance = Vector2.Distance(
                    new Vector2(position.x, position.z), new Vector2(spot.x, spot.z));
                if (stagedDistance < 9.5f)
                {
                    var safeDirection = new Vector3(-Mathf.Sign(spot.x), 0f, -Mathf.Sign(spot.z));
                    if (safeDirection.sqrMagnitude < 0.01f)
                        safeDirection = -towardGoal;
                    position = spot + safeDirection.normalized * 9.6f;
                    position.x = Mathf.Clamp(position.x, -PitchWidth * 0.5f + 1f, PitchWidth * 0.5f - 1f);
                    position.z = Mathf.Clamp(position.z, -PitchLength * 0.5f + 1f, PitchLength * 0.5f - 1f);
                }
                position.y = player.transform.position.y;
                player.transform.position = position;
                if (player.Body != null)
                {
                    player.Body.linearVelocity = Vector3.zero;
                    player.Body.angularVelocity = Vector3.zero;
                }
            }
        }

        private IEnumerator RestartPlay(Vector3 spot, int awardedDirection, bool useGoalkeeper, float delay, string label)
        {
            advantagePending = false;
            freeKickPending = false;
            freeKickTaker = null;
            offsideCandidates.Clear();
            offsideTeamDirection = 0;
            offsideExemptionDirection = label == "THROW-IN" || label == "CORNER" || label == "GOAL KICK"
                ? awardedDirection
                : 0;
            resetting = true;
            live = false;
            cornerPrepActive = false;
            cornerTaker = null;
            cornerShapeHoldUntil = 0f;
            penaltyPending = label == "PENALTY";
            penaltyTaker = null;
            throwInTaker = null;
            indirectFreeKickTaker = null;
            directFreeKickTaker = null;
            goalKickTaker = null;
            cornerRestartTaker = null;

            if (ball != null)
            {
                ball.ResetBall(spot);
                previousBallPosition = ball.transform.position;
                hasPreviousBallPosition = true;
            }

            yield return null;

            var userTakesRestart = userPlayer != null &&
                                   userPlayer.TeamDirection == awardedDirection &&
                                   (label == "THROW-IN" || label == "PENALTY" || label == "FREE KICK" ||
                                    label == "OFFSIDE" || label == "INDIRECT FREE KICK");
            var taker = useGoalkeeper
                ? FindGoalkeeper(awardedDirection)
                : userTakesRestart
                    ? userPlayer
                    : label == "PENALTY" || label == "FREE KICK"
                        ? FindBestFinishingTaker(awardedDirection) ??
                          FootballPlayerController.FindNearestTo(spot, awardedDirection, true)
                        : FootballPlayerController.FindNearestTo(spot, awardedDirection, true);
            if (label == "THROW-IN")
                throwInTaker = taker;
            if (label == "OFFSIDE" || label == "INDIRECT FREE KICK")
                indirectFreeKickTaker = taker;
            if (label == "FREE KICK")
                directFreeKickTaker = taker;
            if (label == "GOAL KICK")
                goalKickTaker = taker;
            if (label == "CORNER")
                cornerRestartTaker = taker;

            if (taker != null && ball != null)
            {
                var standPosition = label == "THROW-IN"
                    ? new Vector3(
                        Mathf.Sign(spot.x) * PitchWidth * 0.5f,
                        taker.transform.position.y,
                        spot.z)
                    : spot - new Vector3(0f, 0f, awardedDirection * 0.8f);
                standPosition.y = taker.transform.position.y;
                taker.transform.position = standPosition;
                var facing = label == "THROW-IN"
                    ? new Vector3(-Mathf.Sign(spot.x), 0f, 0f)
                    : new Vector3(0f, 0f, awardedDirection);
                taker.transform.rotation = Quaternion.LookRotation(facing, Vector3.up);
                if (taker.Body != null)
                {
                    taker.Body.linearVelocity = Vector3.zero;
                    taker.Body.angularVelocity = Vector3.zero;
                }
                if (label == "GOAL KICK")
                    StageGoalKickOpponents(awardedDirection);
                if (label == "THROW-IN")
                    PrepareThrowIn(spot, awardedDirection, taker);
                ball.ForcePossession(taker);
                if (label == "FREE KICK")
                    PrepareFreeKickWall(spot, awardedDirection, taker);

                if (label == "PENALTY")
                {
                    penaltyTaker = taker;
                    var goalkeeper = FindGoalkeeper(-awardedDirection);
                    if (goalkeeper != null)
                    {
                        goalkeeper.transform.position = new Vector3(
                            0f, goalkeeper.transform.position.y, awardedDirection * (PitchLength * 0.5f - 0.1f));
                        goalkeeper.transform.rotation = Quaternion.LookRotation(
                            new Vector3(0f, 0f, -awardedDirection), Vector3.up);
                        if (goalkeeper.Body != null)
                        {
                            goalkeeper.Body.linearVelocity = Vector3.zero;
                            goalkeeper.Body.angularVelocity = Vector3.zero;
                        }
                    }

                    // Keep every other player behind the mark and outside the box until the kick.
                    var stagedPlayerIndex = 0;
                    foreach (var player in FootballPlayerController.All)
                    {
                        if (player == null || player == taker || player == goalkeeper)
                            continue;

                        var row = stagedPlayerIndex / 10;
                        var column = stagedPlayerIndex % 10;
                        var x = (column - 4.5f) * 5.2f;
                        var behindSpot = 10.5f + row * 3.5f;
                        player.transform.position = new Vector3(
                            x, player.transform.position.y, spot.z - awardedDirection * behindSpot);
                        player.transform.rotation = Quaternion.LookRotation(
                            new Vector3(0f, 0f, awardedDirection), Vector3.up);
                        if (player.Body != null)
                        {
                            player.Body.linearVelocity = Vector3.zero;
                            player.Body.angularVelocity = Vector3.zero;
                        }
                        stagedPlayerIndex++;
                    }
                }
            }

            goalBanner = label;
            goalBannerUntil = Time.time + delay;
            commentary = label switch
            {
                "CORNER" => "A corner kick is awarded. Bodies pile into the box.",
                "GOAL KICK" => "The goalkeeper will restart play from the back.",
                "FREE KICK" => "A free kick is awarded after a foul.",
                "PENALTY" => "A penalty kick is awarded.",
                "THROW-IN" => "A throw-in restarts the game down the touchline.",
                "OFFSIDE" => "An offside offence is given. The other team takes an indirect free kick.",
                "INDIRECT FREE KICK" => "A restart taker touched the ball twice. Indirect free kick.",
                _ => "Play restarts."
            };

            if (label == "CORNER" && taker != null && userPlayer != null && taker.TeamId == userPlayer.TeamId)
            {
                BeginCornerPreparation(spot, awardedDirection, taker);
                yield return new WaitUntil(() => !cornerPrepActive || matchFinished);
            }
            else
            {
                yield return new WaitForSeconds(delay);
            }

            resetting = false;
            if (!matchFinished)
                live = true;
        }

        private void BeginCornerPreparation(Vector3 spot, int awardedDirection, FootballPlayerController taker)
        {
            cornerPrepActive = true;
            cornerPrepDirection = awardedDirection;
            cornerPrepSpot = spot;
            cornerTaker = taker;
            goalBanner = "CORNER SETUP";
            goalBannerUntil = float.PositiveInfinity;
            commentary = "Move into space before delivering the corner.";

            var runnerTarget = new Vector3(0f, 0f, awardedDirection * 39f);
            FootballPlayerController runner = null;
            var bestDistance = float.MaxValue;
            foreach (var candidate in FootballPlayerController.All)
            {
                if (candidate == null || candidate == taker || candidate.IsGoalkeeper ||
                    candidate.TeamDirection != awardedDirection)
                    continue;

                var position = candidate.transform.position;
                var distance = Vector2.Distance(
                    new Vector2(position.x, position.z), new Vector2(runnerTarget.x, runnerTarget.z));
                if (candidate.Role == PlayerRole.Forward)
                    distance -= 3f;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    runner = candidate;
                }
            }

            if (runner != null)
                SetControlledPlayer(runner);
        }

        private void ConfirmCornerPreparation()
        {
            if (!cornerPrepActive)
                return;

            cornerPrepActive = false;
            cornerShapeHoldUntil = float.PositiveInfinity;
            if (cornerTaker != null)
                SetControlledPlayer(cornerTaker);
            goalBanner = "CORNER";
            goalBannerUntil = Time.time + 1.15f;
            commentary = "Corner set. Deliver into the box or play short.";
        }

        internal void OnPassReceived(FootballPlayerController receiver, Transform passer,
            FootballPlayerController keeperOutletUser)
        {
            var active = FootballPlayerController.ActiveUserPlayer;
            if (active == null || (active.transform != passer && active != keeperOutletUser) || active.IsFollowingPass ||
                receiver.IsGoalkeeper || receiver.TeamId != active.TeamId || receiver == active)
                return;

            // Manual switches can happen between the last Update and this physics tick.
            userPlayer = active;
            SetControlledPlayer(receiver);
            receiver.ContinueInputFrom(active);
            if (active.transform == passer)
                active.GetComponent<SimpleFootballAI>()?.OfferReturnPass(receiver);
        }

        private void SetControlledPlayer(FootballPlayerController selected)
        {
            if (selected == null)
                return;
            if (userPlayer != null && userPlayer != selected)
            {
                userPlayer.SetUserControlled(false);
                var previousAI = userPlayer.GetComponent<SimpleFootballAI>();
                if (previousAI != null) previousAI.enabled = true;
            }

            var selectedAI = selected.GetComponent<SimpleFootballAI>();
            if (selectedAI != null) selectedAI.enabled = false;
            selected.SetUserControlled(true);
            if (Application.isMobilePlatform)
                selected.SetMobileMove(touches.Move, touches.Held(MatchControl.Sprint));
            userPlayer = selected;
            broadcastCamera?.SetControlledPlayer(selected.transform);
        }

        private int LastTouchDirection()
        {
            if (ball == null)
                return 0;
            if (ball.Owner != null)
                return ball.Owner.TeamDirection;

            var last = ball.LastKicker;
            var controller = last != null ? last.GetComponent<FootballPlayerController>() : null;
            return controller != null ? controller.TeamDirection : 0;
        }

        private static FootballPlayerController FindBestFinishingTaker(int teamDirection)
        {
            FootballPlayerController best = null;
            var bestRating = float.MinValue;
            foreach (var controller in FootballPlayerController.All)
            {
                if (controller == null || controller.IsGoalkeeper || controller.TeamDirection != teamDirection)
                    continue;

                var rating = controller.ShootingStat * 0.9f + controller.Stamina01 * 0.1f;
                if (rating > bestRating)
                {
                    best = controller;
                    bestRating = rating;
                }
            }

            return best;
        }

        private static FootballPlayerController FindGoalkeeper(int teamDirection)
        {
            foreach (var controller in FootballPlayerController.All)
            {
                if (controller != null && controller.IsGoalkeeper && controller.TeamDirection == teamDirection)
                    return controller;
            }
            return null;
        }

        private void BuildWorld()
        {
            CreateLighting();
            CreatePitch();
            CreateStadiumShell();
            CreateGoals();
            CreateBall();
            CreateTeams();
            var contacts = new GameObject("Pitch contacts");
            contacts.transform.SetParent(transform);
            contacts.AddComponent<PitchContacts>().Build(playerStarts, ball.transform);
            CreateBroadcastCamera();
        }

        private void CreateLighting()
        {
            StadiumPresentation.ApplyAtmosphere();
            RenderSettings.ambientLight = new Color(0.34f, 0.39f, 0.47f);

            var sun = new GameObject("Stadium Floodlight Sun");
            sun.transform.SetParent(transform);
            var light = sun.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.15f;
            light.color = new Color(1f, 0.95f, 0.88f);
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.72f;
            sun.transform.rotation = Quaternion.Euler(46f, -38f, 0f);
            RenderSettings.sun = light;

            for (var i = 0; i < 4; i++)
            {
                var flood = new GameObject($"Floodlight {i + 1}");
                flood.transform.SetParent(transform);
                var spot = flood.AddComponent<Light>();
                spot.type = LightType.Spot;
                spot.range = 125f;
                spot.intensity = 340f;
                spot.spotAngle = 76f;
                spot.color = new Color(0.9f, 0.95f, 1f);
                spot.shadows = LightShadows.None;
                var x = i % 2 == 0 ? -39f : 39f;
                var z = i < 2 ? -46f : 46f;
                flood.transform.position = new Vector3(x, 24f, z);
                flood.transform.LookAt(Vector3.zero);
            }

            var metal = StadiumPresentation.CreateMetalMaterial();
            var glow = StadiumPresentation.CreateFloodlightMaterial();
            StadiumPresentation.CreateFloodlightTowers(transform, metal, glow);
        }

        private GameObject AddStadiumMesh(string name, StadiumGeometry geometry, Material material,
            Vector3 position, Quaternion rotation)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(transform, false);
            obj.transform.SetPositionAndRotation(position, rotation);
            var mesh = geometry.Build(name);
            stadiumAssets.Add(mesh);
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mesh.UploadMeshData(true);
            return obj;
        }

        private void CreatePitch()
        {
            var grass = StadiumPresentation.CreateGrassMaterial();
            stadiumAssets.Add(grass.mainTexture);
            stadiumAssets.Add(grass);
            var pitch = GameObject.CreatePrimitive(PrimitiveType.Plane);
            pitch.name = "3D Pitch";
            pitch.transform.SetParent(transform);
            pitch.transform.localScale = new Vector3(PitchWidth / 10f, 1f, PitchLength / 10f);
            pitch.GetComponent<Renderer>().sharedMaterial = grass;

            var paint = new StadiumGeometry();
            const float halfWidth = PitchWidth / 2f;
            const float halfLength = PitchLength / 2f;
            paint.Rectangle(0f, 0f, PitchWidth, 0.11f, 0f);
            paint.Arc(Vector3.zero, 9.15f, 0f, 360f, 128);
            paint.Spot(Vector3.zero);
            var arcAngle = Mathf.Asin(5.5f / 9.15f) * Mathf.Rad2Deg;
            for (var side = -1; side <= 1; side += 2)
            {
                var z = side * halfLength;
                paint.Rectangle(0f, z, PitchWidth, 0.11f, 0f);
                paint.Rectangle(side * halfWidth, 0f, 0.11f, PitchLength, 0f);
                AddBox(paint, side, 40.32f, 16.5f);
                AddBox(paint, side, 18.32f, 5.5f);
                var penalty = Vector3.forward * (z - side * 11f);
                paint.Spot(penalty);
                var start = side < 0 ? 0f : 180f;
                paint.Arc(penalty, 9.15f, start + arcAngle, start + 180f - arcAngle, 48);
                paint.Arc(new Vector3(-side * halfWidth, 0f, z), 1f, start + 90f, start + 180f, 16);
                paint.Arc(new Vector3(side * halfWidth, 0f, z), 1f, start, start + 90f, 16);
            }
            var white = CreateMaterial(new Color(0.95f, 0.97f, 1f), 0.08f);
            stadiumAssets.Add(white);
            AddStadiumMesh("Pitch paint", paint, white, Vector3.up * 0.008f, Quaternion.identity);
        }

        private static void AddBox(StadiumGeometry paint, int side, float width, float depth)
        {
            var goal = side * PitchLength * 0.5f;
            paint.Rectangle(0f, goal - side * depth, width, 0.11f, 0f);
            paint.Rectangle(-width / 2f, goal - side * depth / 2f, 0.11f, depth, 0f);
            paint.Rectangle(width / 2f, goal - side * depth / 2f, 0.11f, depth, 0f);
        }

        private void CreateStadiumShell()
        {
            var crowd = StadiumPresentation.CreateCrowdMaterial();
            crowdMaterial = crowd;
            stadiumAssets.Add(crowd.mainTexture);
            stadiumAssets.Add(crowd);
            var apron = new StadiumGeometry();
            apron.Rectangle(0f, 0f, 76f, 114f, -0.025f);
            AddStadiumMesh("Pitch surround", apron, crowd, Vector3.zero, Quaternion.identity);
            CreateStand("West Stand", Vector3.left, 37f, 112f, crowd, 4, 27);
            CreateStand("East Stand", Vector3.right, 37f, 112f, crowd, 5, 28);
            CreateStand("North Stand", Vector3.forward, 56f, 74f, crowd, 4, 29);
            CreateStand("South Stand", Vector3.back, 56f, 74f, crowd, 5, 30);

            var canopy = CreateMaterial(new Color(0.025f, 0.04f, 0.065f), 0.62f);
            CreateStadiumBlock("West Canopy", new Vector3(-52f, 17.6f, 0f), new Vector3(10f, 0.8f, 112f), canopy);
            CreateStadiumBlock("East Canopy", new Vector3(52f, 17.6f, 0f), new Vector3(10f, 0.8f, 112f), canopy);
            CreateStadiumBlock("North Canopy", new Vector3(0f, 17.6f, 71f), new Vector3(74f, 0.8f, 10f), canopy);
            CreateStadiumBlock("South Canopy", new Vector3(0f, 17.6f, -71f), new Vector3(74f, 0.8f, 10f), canopy);

            var fascia = StadiumPresentation.CreateAdBoardMaterial(new Color(0.12f, 0.68f, 0.9f));
            CreateStadiumBlock("West LED Fascia", new Vector3(-36.7f, 1.15f, 0f), new Vector3(0.35f, 0.7f, 104f), fascia);
            CreateStadiumBlock("East LED Fascia", new Vector3(36.7f, 1.15f, 0f), new Vector3(0.35f, 0.7f, 104f), fascia);
            CreateStadiumBlock("North LED Fascia", new Vector3(0f, 1.15f, 55.3f), new Vector3(66f, 0.7f, 0.35f), fascia);
            CreateStadiumBlock("South LED Fascia", new Vector3(0f, 1.15f, -55.3f), new Vector3(66f, 0.7f, 0.35f), fascia);

            CreateCornerFlags();
        }

        private void CreateCornerFlags()
        {
            var poleMaterial = CreateMaterial(new Color(0.78f, 0.83f, 0.9f), 0.62f);
            var flagMaterial = CreateMaterial(new Color(0.08f, 0.72f, 0.92f), 0.24f);
            stadiumAssets.Add(poleMaterial);
            stadiumAssets.Add(flagMaterial);
            var fabric = gameObject.AddComponent<CornerFlagCloth>().CreateMesh();

            for (var xSide = -1; xSide <= 1; xSide += 2)
            for (var zSide = -1; zSide <= 1; zSide += 2)
            {
                var x = xSide * PitchWidth * 0.5f;
                var z = zSide * PitchLength * 0.5f;
                var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                pole.name = "Corner Flag Pole";
                pole.transform.SetParent(transform);
                pole.transform.position = new Vector3(x, 0.78f, z);
                pole.transform.localScale = new Vector3(0.035f, 0.78f, 0.035f);
                pole.GetComponent<Renderer>().sharedMaterial = poleMaterial;
                Destroy(pole.GetComponent<Collider>());

                var flag = new GameObject("Corner Flag");
                flag.transform.SetParent(transform);
                flag.transform.position = new Vector3(x, 1.39f, z);
                flag.transform.rotation = Quaternion.Euler(0f, -24f, 0f);
                flag.AddComponent<MeshFilter>().sharedMesh = fabric;
                flag.AddComponent<MeshRenderer>().sharedMaterial = flagMaterial;
            }
        }

        private void CreateStadiumBlock(string name, Vector3 position, Vector3 scale, Material material)
        {
            var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = name;
            block.transform.SetParent(transform);
            block.transform.position = position;
            block.transform.localScale = scale;
            block.GetComponent<Renderer>().material = material;
            Destroy(block.GetComponent<Collider>());
        }

        private void CreateStand(string name, Vector3 outward, float distance, float span,
            Material material, int teamColor, int seed)
        {
            var geometry = new StadiumGeometry();
            geometry.Stand(span, teamColor, seed);
            var stand = AddStadiumMesh(name, geometry, material, outward * distance, Quaternion.LookRotation(outward));
            // Keep the existing solid boundary independent of the decorative mesh.
            var wall = stand.AddComponent<BoxCollider>();
            wall.center = new Vector3(0f, 6f, 10f);
            wall.size = new Vector3(outward.x == 0f ? 76f : 118f, 12f, 20f);
        }

        internal bool IsGoalFrame(Collider hit) => goalFrame.Contains(hit);

        private void CreateGoals()
        {
            var white = CreateMaterial(Color.white, 0.1f);
            var cords = new Material(Resources.Load<Shader>("GoalMesh"));
            stadiumAssets.Add(white);
            stadiumAssets.Add(cords);
            southNet = CreateGoal(-1, white, cords);
            northNet = CreateGoal(1, white, cords);
        }

        private GoalNet CreateGoal(int side, Material material, Material cords)
        {
            var z = side * PitchLength / 2f;
            var left = -GoalWidth / 2f - 0.06f;
            var right = GoalWidth / 2f + 0.06f;

            CreatePost(new Vector3(left, GoalHeight / 2f, z), new Vector3(0.12f, GoalHeight, 0.12f), material);
            CreatePost(new Vector3(right, GoalHeight / 2f, z), new Vector3(0.12f, GoalHeight, 0.12f), material);
            CreatePost(new Vector3(0, GoalHeight + 0.06f, z), new Vector3(GoalWidth + 0.24f, 0.12f, 0.12f), material);

            var net = new GameObject(side < 0 ? "South goal net" : "North goal net");
            net.transform.SetParent(transform, false);
            net.transform.SetPositionAndRotation(Vector3.forward * z, Quaternion.LookRotation(Vector3.forward * side));
            var pocket = net.AddComponent<GoalNet>();
            pocket.Build(cords);
            return pocket;
        }

        private void CreatePost(Vector3 position, Vector3 scale, Material material)
        {
            var post = GameObject.CreatePrimitive(PrimitiveType.Cube);
            post.name = "Goal Post";
            goalFrame.Add(post.GetComponent<Collider>());
            post.transform.SetParent(transform);
            post.transform.position = position;
            post.transform.localScale = scale;
            post.GetComponent<Renderer>().material = material;
        }

        private void CreateBall()
        {
            var ballObject = new GameObject("FC2026 Match Ball");
            ballObject.AddComponent<SphereCollider>().radius = 0.5f;
            ballObject.transform.SetParent(transform);
            ballObject.transform.position = new Vector3(0f, 0.14f, 0f);
            ballObject.transform.localScale = Vector3.one * 0.22f;
            var material = StadiumPresentation.CreateBallMaterial();
            stadiumAssets.Add(material.mainTexture);
            stadiumAssets.Add(material);
            var shell = new GameObject("Match ball panels");
            shell.transform.SetParent(ballObject.transform, false);
            var visual = shell.AddComponent<MatchBallVisual>();
            ballObject.AddComponent<Rigidbody>();
            ball = ballObject.AddComponent<BallController>();
            visual.Build(ball, material);
            previousBallPosition = ballObject.transform.position;
            hasPreviousBallPosition = true;
        }

        private void CreateTeams()
        {
            var homePrimary = homeClub != null ? ToColor(homeClub.PrimaryColor) : new Color(0.96f, 0.96f, 0.99f);
            var homeSecondary = homeClub != null ? ToColor(homeClub.SecondaryColor) : new Color(0.08f, 0.1f, 0.18f);
            var awayPrimary = awayClub != null ? ToColor(awayClub.PrimaryColor) : new Color(0.07f, 0.28f, 0.72f);
            var awaySecondary = awayClub != null ? ToColor(awayClub.SecondaryColor) : new Color(0.03f, 0.08f, 0.2f);
            if (homeClub != null && careerSave != null && homeClub.Id == careerSave.managedClubId)
            {
                var activeKitSlot = CareerKitSystem.GetActiveMatchSlot(homeClub.Id);
                homePrimary = CareerKitSystem.GetPrimary(homeClub.Id, activeKitSlot, homePrimary);
                homeSecondary = CareerKitSystem.GetSecondary(homeClub.Id, activeKitSlot, homeSecondary);
            }
            if (ColorDistance(awayPrimary, homePrimary) < 0.4f)
            {
                var original = awayPrimary;
                awayPrimary = ColorDistance(awaySecondary, homePrimary) >= 0.4f
                    ? awaySecondary
                    : homePrimary.grayscale > 0.5f
                        ? new Color(0.07f, 0.12f, 0.26f)
                        : new Color(0.96f, 0.96f, 0.99f);
                awaySecondary = original;
            }

            if (crowdMaterial.HasProperty("_HomeKit"))
            {
                crowdMaterial.SetColor("_HomeKit", homePrimary);
                crowdMaterial.SetColor("_AwayKit", awayPrimary);
            }
            var homeShirt = CreateMaterial(homePrimary, 0.3f);
            var awayShirt = CreateMaterial(awayPrimary, 0.32f);
            var homeKeeperColor = homeClub != null ? ToColor(homeClub.GoalkeeperColor) : new Color(0.95f, 0.65f, 0.08f);
            if (homeClub != null && careerSave != null && homeClub.Id == careerSave.managedClubId)
                homeKeeperColor = CareerKitSystem.GetPrimary(homeClub.Id, 3, homeKeeperColor);
            homeKeeperColor = KeeperColor(homeKeeperColor, homePrimary, awayPrimary);
            var awayKeeperColor = awayClub != null ? ToColor(awayClub.GoalkeeperColor) : new Color(0.88f, 0.17f, 0.22f);
            awayKeeperColor = KeeperColor(awayKeeperColor, homePrimary, awayPrimary, homeKeeperColor);
            var homeKeeper = CreateMaterial(homeKeeperColor, 0.3f);
            var awayKeeper = CreateMaterial(awayKeeperColor, 0.3f);
            var homeShorts = CreateMaterial(homeSecondary, 0.35f);
            var awayShorts = CreateMaterial(awaySecondary, 0.35f);

            stadiumAssets.AddRange(new[] { homeShirt, awayShirt, homeKeeper, awayKeeper, homeShorts, awayShorts });
            var homeLineup = BuildLineup(
                CareerTransferSystem.GetSquad(careerSave, homeClub != null ? homeClub.Id : string.Empty));
            var awayLineup = BuildLineup(
                CareerTransferSystem.GetSquad(careerSave, awayClub != null ? awayClub.Id : string.Empty));

            var homeNumbers = MatchNumbers(homeLineup);
            var awayNumbers = MatchNumbers(awayLineup);
            for (var i = 0; i < homeFormation.Length; i++)
            {
                var player = homeLineup[i];
                var role = RoleForIndex(i, formationId);
                var isUser = i == 9;
                var playerName = player != null ? player.Name : $"Home Player {i + 1}";
                var profile = BuildMatchProfile(player, i, playerName, homeNumbers[i]);
                var created = CreatePlayer(
                    playerName,
                    homeFormation[i],
                    role == PlayerRole.Goalkeeper ? homeKeeper : homeShirt,
                    homeShorts,
                    isUser,
                    1,
                    role,
                    profile);
                if (isUser)
                    userPlayer = created.GetComponent<FootballPlayerController>();
            }

            for (var i = 0; i < homeFormation.Length; i++)
            {
                var player = awayLineup[i];
                var mirrored = new Vector3(-homeFormation[i].x, 0f, -homeFormation[i].z);
                var role = RoleForIndex(i, formationId);
                var playerName = player != null ? player.Name : $"Away Player {i + 1}";
                var profile = BuildMatchProfile(player, i + 11, playerName, awayNumbers[i]);
                CreatePlayer(
                    playerName,
                    mirrored,
                    role == PlayerRole.Goalkeeper ? awayKeeper : awayShirt,
                    awayShorts,
                    false,
                    -1,
                    role,
                    profile);
            }

            opponentBaseTactic = ResolveOpponentBaseTactic();
            opponentTactic = MatchTacticPreset.Balanced;
            ApplyOpponentTactic(opponentBaseTactic);
        }

        private static PlayerMatchProfile BuildMatchProfile(WorldPlayer player, int index, string playerName, int shirtNumber)
        {
            // Keep career ratings and generated appearance data together in one named profile.
            return new PlayerMatchProfile(
                heightScale: HeightScaleFor(player, index),
                widthScale: WidthScaleFor(player, index),
                shooting: ShootingFor(player),
                passing: PassingFor(player),
                defending: DefendingFor(player),
                pace: SpeedFor(player),
                physical: PhysicalFor(player),
                balance: BalanceFor(player),
                agility: AgilityFor(player),
                dribbling: DribblingFor(player),
                skinTone: player != null ? player.SkinTone : WorldHash.Index(playerName, 3),
                hairColor: player != null ? player.HairColor : WorldHash.Index(playerName, 4),
                faceVariant: player != null ? player.FaceVariant : index,
                leftFooted: player != null && player.LeftFooted,
                shirtNumber: shirtNumber,
                hairStyle: player != null ? player.HairStyle : -1);
        }

        private WorldPlayer[] BuildLineup(WorldPlayer[] squad)
        {
            var lineup = new WorldPlayer[homeFormation.Length];
            if (squad == null || squad.Length == 0)
                return lineup;

            var keepers = squad.Where(item => item != null && item.Position == PlayerPosition.Goalkeeper)
                .OrderByDescending(item => item.Overall).ToArray();
            var defenders = squad.Where(item => item != null && item.Position == PlayerPosition.Defender)
                .OrderByDescending(item => item.Overall).ToArray();
            var midfielders = squad.Where(item => item != null && item.Position == PlayerPosition.Midfielder)
                .OrderByDescending(item => item.Overall).ToArray();
            var forwards = squad.Where(item => item != null && item.Position == PlayerPosition.Forward)
                .OrderByDescending(item => item.Overall).ToArray();

            var keeperIndex = 0;
            var defenderIndex = 0;
            var midfielderIndex = 0;
            var forwardIndex = 0;
            for (var i = 0; i < lineup.Length; i++)
            {
                var role = RoleForIndex(i, formationId);
                lineup[i] = role switch
                {
                    PlayerRole.Goalkeeper => NextPlayer(keepers, ref keeperIndex),
                    PlayerRole.Defender => NextPlayer(defenders, ref defenderIndex),
                    PlayerRole.Midfielder => NextPlayer(midfielders, ref midfielderIndex),
                    _ => NextPlayer(forwards, ref forwardIndex)
                };
            }
            // Fill a short position only after every specialist has a place.
            var reserves = new Queue<WorldPlayer>(squad.Where(p => p != null &&
                p.Position != PlayerPosition.Goalkeeper && !lineup.Contains(p)).OrderByDescending(p => p.Overall));
            for (var i = 1; i < lineup.Length && reserves.Count > 0; i++)
                if (lineup[i] == null)
                    lineup[i] = reserves.Dequeue();
            return lineup;
        }

        private static WorldPlayer NextPlayer(WorldPlayer[] players, ref int index) =>
            index < players.Length ? players[index++] : null;

        private static int[] MatchNumbers(WorldPlayer[] lineup)
        {
            var numbers = new int[lineup.Length];
            var used = new HashSet<int>();
            for (var i = 0; i < lineup.Length; i++)
            {
                var number = lineup[i]?.ShirtNumber ?? 0;
                if (number >= 1 && number <= 99 && used.Add(number))
                    numbers[i] = number;
            }

            // Keep generated replacements from taking another starter's career number.
            var next = 1;
            for (var i = 0; i < numbers.Length; i++)
            {
                if (numbers[i] != 0) continue;
                while (used.Contains(next)) next++;
                numbers[i] = next++;
            }
            return numbers;
        }

        private static PlayerRole RoleForIndex(int index, string formation)
        {
            if (index == 0)
                return PlayerRole.Goalkeeper;

            return formation switch
            {
                "4-2-3-1" => index <= 4 ? PlayerRole.Defender : index <= 9 ? PlayerRole.Midfielder : PlayerRole.Forward,
                "4-4-2" => index <= 4 ? PlayerRole.Defender : index <= 8 ? PlayerRole.Midfielder : PlayerRole.Forward,
                "3-5-2" => index <= 3 ? PlayerRole.Defender : index <= 8 ? PlayerRole.Midfielder : PlayerRole.Forward,
                _ => index <= 4 ? PlayerRole.Defender : index <= 7 ? PlayerRole.Midfielder : PlayerRole.Forward
            };
        }

        private static float Attribute01(int value)
        {
            return Mathf.Clamp01((value - 40f) / 54f);
        }

        private static float ShootingFor(WorldPlayer player)
        {
            return player == null ? 0.6f : Mathf.Lerp(0.32f, 0.95f, Attribute01(player.Shooting));
        }

        private static float PassingFor(WorldPlayer player)
        {
            return player == null ? 0.6f : Mathf.Lerp(0.32f, 0.95f, Attribute01(player.Passing));
        }

        private static float DefendingFor(WorldPlayer player)
        {
            return player == null ? 0.6f : Mathf.Lerp(0.32f, 0.95f, Attribute01(player.Defending));
        }

        private static float PhysicalFor(WorldPlayer player)
        {
            return player == null ? 0.5f : Mathf.Lerp(0.32f, 0.95f, Attribute01(player.Physical));
        }

        private static float SpeedFor(WorldPlayer player)
        {
            return player == null ? 0.96f : 0.88f + Attribute01(player.Pace) * 0.26f;
        }

        private static float BalanceFor(WorldPlayer player)
        {
            return player == null ? 0.6f : Mathf.Lerp(0.32f, 0.95f, Attribute01(player.Balance));
        }

        private static float AgilityFor(WorldPlayer player)
        {
            return player == null ? 0.6f : Mathf.Lerp(0.32f, 0.95f, Attribute01(player.Agility));
        }

        private static float DribblingFor(WorldPlayer player)
        {
            return player == null ? 0.6f : Mathf.Lerp(0.32f, 0.95f, Attribute01(player.Dribbling));
        }

        private static float HeightScaleFor(WorldPlayer player, int index)
        {
            if (player != null)
                return Mathf.Clamp(player.HeightCm / 182f, 0.88f, 1.18f);
            return 0.95f + ((index * 7) % 11) * 0.012f;
        }

        private static float WidthScaleFor(WorldPlayer player, int index)
        {
            if (player != null)
                return Mathf.Clamp(0.9f + Attribute01(player.Physical) * 0.24f, 0.82f, 1.18f);
            return index is 2 or 3 or 9 ? 1.07f : 0.96f;
        }

        private static Color ToColor(WorldColor color)
        {
            return new Color(color.R, color.G, color.B);
        }

        private static Color KeeperColor(Color preferred, params Color[] otherShirts)
        {
            float Separation(Color candidate) => otherShirts.Min(other => ColorDistance(candidate, other));
            if (Separation(preferred) >= 0.4f)
                return preferred;

            var options = new Color[]
            {
                new Color32(255, 196, 20, 255), new Color32(13, 219, 155, 255),
                new Color32(248, 52, 121, 255), new Color32(108, 56, 222, 255),
                new Color32(24, 34, 51, 255), new Color32(245, 249, 255, 255)
            };
            return options.OrderByDescending(Separation).First();
        }

        private static float ColorDistance(Color left, Color right)
        {
            var red = left.r - right.r;
            var green = left.g - right.g;
            var blue = left.b - right.b;
            return Mathf.Sqrt(red * red + green * green + blue * blue);
        }

        private static Color SkinColorFor(int skinTone)
        {
            switch (Mathf.Clamp(skinTone, 0, 4))
            {
                case 0:
                    return new Color(0.86f, 0.68f, 0.55f);
                case 1:
                    return new Color(0.76f, 0.56f, 0.42f);
                case 2:
                    return new Color(0.64f, 0.44f, 0.31f);
                case 3:
                    return new Color(0.45f, 0.29f, 0.20f);
                default:
                    return new Color(0.32f, 0.20f, 0.14f);
            }
        }

        private static Color HairColorFor(int hairColor)
        {
            switch (Mathf.Clamp(hairColor, 0, 3))
            {
                case 0:
                    return new Color(0.035f, 0.025f, 0.02f);
                case 1:
                    return new Color(0.13f, 0.08f, 0.05f);
                case 2:
                    return new Color(0.26f, 0.16f, 0.08f);
                default:
                    return new Color(0.62f, 0.48f, 0.24f);
            }
        }

        private GameObject CreatePlayer(string name, Vector3 start, Material shirt, Material shorts,
            bool user, int attackDirection, PlayerRole role, PlayerMatchProfile profile)
        {
            var player = new GameObject(name);
            player.transform.SetParent(transform);
            player.transform.position = start;

            var rigidbody = player.AddComponent<Rigidbody>();
            rigidbody.mass = 78f;
            rigidbody.linearDamping = 4.2f;
            rigidbody.angularDamping = 8f;
            rigidbody.constraints = RigidbodyConstraints.FreezeRotation;
            rigidbody.interpolation = RigidbodyInterpolation.Interpolate;

            var capsule = player.AddComponent<CapsuleCollider>();
            capsule.height = 1.82f * profile.HeightScale;
            capsule.radius = 0.31f * profile.WidthScale;
            capsule.center = new Vector3(0, capsule.height / 2f, 0);

            var torso = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            torso.name = "3D Body";
            torso.transform.SetParent(player.transform);
            torso.transform.localPosition = new Vector3(0, 0.9f * profile.HeightScale, 0);
            torso.transform.localScale = new Vector3(0.62f * profile.WidthScale, 0.9f * profile.HeightScale, 0.5f * profile.WidthScale);
            torso.GetComponent<Renderer>().material = shirt;
            Destroy(torso.GetComponent<Collider>());

            var lower = GameObject.CreatePrimitive(PrimitiveType.Cube);
            lower.name = "Shorts";
            lower.transform.SetParent(player.transform);
            lower.transform.localPosition = new Vector3(0, 0.78f * profile.HeightScale, 0);
            lower.transform.localScale = new Vector3(0.62f * profile.WidthScale, 0.34f, 0.46f * profile.WidthScale);
            lower.GetComponent<Renderer>().material = shorts;
            Destroy(lower.GetComponent<Collider>());

            var resolvedSkinTone = profile.SkinTone;
            var resolvedHairColor = profile.HairColor;
            var skin = CreateMaterial(SkinColorFor(resolvedSkinTone), 0.38f);
            var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            head.name = "Head";
            head.transform.SetParent(player.transform);
            head.transform.localPosition = new Vector3(0, 1.95f * profile.HeightScale, 0.04f);
            head.transform.localScale = Vector3.one * 0.42f;
            head.GetComponent<Renderer>().material = skin;
            Destroy(head.GetComponent<Collider>());

            var hair = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            hair.name = "Hair";
            hair.transform.SetParent(head.transform);
            hair.transform.localPosition = new Vector3(0, 0.34f, -0.02f);
            hair.transform.localScale = new Vector3(1.02f, 0.45f, 1.02f);
            hair.GetComponent<Renderer>().material = CreateMaterial(HairColorFor(resolvedHairColor), 0.52f);
            Destroy(hair.GetComponent<Collider>());

            var controller = player.AddComponent<FootballPlayerController>();
            controller.Configure(role, start, attackDirection, profile);
            controller.SetUserControlled(user);

            var ai = player.AddComponent<SimpleFootballAI>();
            ai.Configure(start, attackDirection, role, role == PlayerRole.Goalkeeper ? 0.9f : profile.Pace);
            ai.SetDifficultyPreset(controller.TeamId == 1
                ? selectedTeammateDifficulty
                : selectedDifficulty);
            ai.enabled = !user;

            playerStarts.Add((player.transform, start));
            return player;
        }

        private void CreateBroadcastCamera()
        {
            var previousHubCamera = transform.Find("Career Hub Camera");
            if (previousHubCamera != null)
                previousHubCamera.gameObject.SetActive(false);

            var cameraObject = new GameObject("Broadcast Camera");
            cameraObject.transform.SetParent(transform);
            cameraObject.transform.position = new Vector3(0f, 27f, -31f);
            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.allowHDR = true;
            camera.depth = 1f;
            cameraObject.AddComponent<AudioListener>();
            broadcastCamera = cameraObject.AddComponent<BroadcastCameraController>();
            broadcastCamera.Configure(ball.transform, userPlayer != null ? userPlayer.transform : null);
        }

        private Material CreateMaterial(Color color, float smoothness)
        {
            var shader = Shader.Find("Standard") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default");
            var material = new Material(shader) { color = color };
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
            return material;
        }

        public bool HandleRestartDoubleTouch(FootballPlayerController taker)
        {
            if (taker == null || resetting || matchFinished || !live)
                return false;

            var spot = ball != null ? ball.Position : taker.transform.position;
            spot.y = 0.14f;
            StartCoroutine(RestartPlay(spot, -taker.TeamDirection, false, 0.9f, "INDIRECT FREE KICK"));
            return true;
        }

        public bool HandleGoalKickOrCornerOwnGoal(
            bool homeGoal, FootballPlayerController kicker, bool isGoalKick) =>
            HandleDirectRestartOwnGoal(homeGoal, kicker, isGoalKick ? "goal kick" : "corner kick");

        public bool HandleDirectFreeKickOwnGoal(bool homeGoal, FootballPlayerController kicker) =>
            HandleDirectRestartOwnGoal(homeGoal, kicker, "direct free kick");

        public bool HandleKickoffOwnGoal(bool homeGoal, FootballPlayerController kicker) =>
            HandleDirectRestartOwnGoal(homeGoal, kicker, "kickoff");

        private bool HandleDirectRestartOwnGoal(
            bool homeGoal, FootballPlayerController kicker, string restartName)
        {
            if (kicker == null || resetting || matchFinished || !live)
                return false;

            var goalDirection = homeGoal ? -1 : 1;
            var awardedDirection = -kicker.TeamDirection;
            var side = Mathf.Sign(ball != null ? ball.Position.x : 0f);
            if (side == 0f)
                side = 1f;
            var spot = new Vector3(
                side * (PitchWidth * 0.5f - 0.5f),
                0.14f,
                goalDirection * (PitchLength * 0.5f - 0.5f));
            commentary = $"A {restartName} went straight into the kicker's own goal. Corner.";
            StartCoroutine(RestartPlay(spot, awardedDirection, false, 1.3f, "CORNER"));
            return true;
        }

        public bool HandleDirectRestartGoal(bool homeGoal, FootballPlayerController kicker, bool isThrowIn)
        {
            if (kicker == null || resetting || matchFinished || !live)
                return false;

            var goalDirection = homeGoal ? -1 : 1;
            var awardedDirection = -kicker.TeamDirection;
            var restartName = isThrowIn ? "throw-in" : "indirect free kick";
            if (kicker.TeamDirection == goalDirection)
            {
                // Neither restart can score directly into the opponents' goal.
                var spot = new Vector3(0f, 0.14f, goalDirection * (PitchLength * 0.5f - 5.5f));
                commentary = $"A {restartName} went straight into the goal. Goal kick.";
                StartCoroutine(RestartPlay(spot, awardedDirection, true, 1.1f, "GOAL KICK"));
            }
            else
            {
                // Either restart entering the kicker's own goal gives the opponents a corner.
                var side = Mathf.Sign(ball != null ? ball.Position.x : 0f);
                if (side == 0f)
                    side = 1f;
                var spot = new Vector3(
                    side * (PitchWidth * 0.5f - 0.5f),
                    0.14f,
                    goalDirection * (PitchLength * 0.5f - 0.5f));
                commentary = $"A {restartName} went straight into the kicker's own goal. Corner.";
                StartCoroutine(RestartPlay(spot, awardedDirection, false, 1.3f, "CORNER"));
            }

            return true;
        }

        public void RegisterGoal(bool homeGoal) => RegisterGoal(homeGoal, null);

        private void RegisterGoal(bool homeGoal, FootballMotionAnimator scorer)
        {
            if (resetting || matchFinished || !live)
                return;

            offsideCandidates.Clear();
            offsideTeamDirection = 0;
            offsideExemptionDirection = 0;
            var goalSide = homeGoal ? -1 : 1;
            var scoringTeamId = 1;
            foreach (var controller in FootballPlayerController.All)
            {
                if (controller != null && controller.TeamDirection == goalSide)
                {
                    scoringTeamId = controller.TeamId;
                    break;
                }
            }

            if (crowdMaterial != null && crowdMaterial.HasProperty("_Goal"))
                crowdMaterial.SetVector("_Goal", new Vector4(scoringTeamId, Time.timeSinceLevelLoad, 0f, 0f));
            if (scoringTeamId == 1) homeScore++;
            else awayScore++;

            var scoringName = scoringTeamId == 1 ? homeTeamName : awayTeamName;
            goalBanner = $"GOAL — {scoringName.ToUpperInvariant()}";
            commentary = $"GOAL for {scoringName}! The crowd erupts!";
            nextCommentaryAt = matchElapsed + 14f;
            var duration = 1.5f;
            if (scorer != null)
            {
                duration = FootballMotionAnimator.CelebrationDuration;
                scorer.TriggerCelebration();
                broadcastCamera?.FocusCelebration(scorer.transform, duration);
            }
            goalBannerUntil = Time.time + duration;
            StartCoroutine(ResetAfterGoal(homeGoal, duration));
        }

        private IEnumerator ResetAfterGoal(bool homeGoal, float duration)
        {
            resetting = true;
            live = false;
            if (ball != null)
                (homeGoal ? southNet : northNet).Catch(ball);

            yield return new WaitForSeconds(duration);
            yield return StartCoroutine(BeginKickoff(homeGoal ? 1 : -1, 0.9f));
            resetting = false;
        }

        private void OnGUI()
        {
            if (styleScreenWidth != Screen.width || styleScreenHeight != Screen.height)
            {
                styleScreenWidth = Screen.width;
                styleScreenHeight = Screen.height;
                scoreStyle = helpStyle = goalStyle = null;
                buttonStyle = primaryButtonStyle = flowButtonStyle = panelStyle = null;
                playerLabelStyle = labelSmallStyle = commentaryStyle = fullTimeStyle = null;
                teamNameStyle = clockStyle = brandStyle = scoreboardStyle = statStyle = null;
                pauseIconStyle = pauseCloseStyle = actionPrimaryStyle = actionSecondaryStyle = null;
            }

            scoreStyle ??= HubTheme.Label(
                HubTheme.ResponsiveFontSize(30f, 18, 34), HubTheme.TextColor, TextAnchor.MiddleCenter, true);
            helpStyle ??= HubTheme.Label(
                HubTheme.ResponsiveFontSize(52f, 13, 24), HubTheme.SecondaryTextColor, TextAnchor.UpperLeft, true, true);
            goalStyle ??= HubTheme.Label(
                HubTheme.ResponsiveFontSize(12f, 38, 82), HubTheme.GoldTextColor, TextAnchor.MiddleCenter, true);

            var hudButtonFontSize = Mathf.Clamp(
                Mathf.RoundToInt(Mathf.Clamp(Screen.height * 0.105f, 62f, 88f) / 6f), 10, 16);
            buttonStyle ??= HubTheme.SecondaryButton(hudButtonFontSize);
            primaryButtonStyle ??= HubTheme.PrimaryButton(hudButtonFontSize);
            flowButtonStyle ??= HubTheme.PrimaryButton(HubTheme.ResponsiveFontSize(36f, 14, 22));
            panelStyle ??= HubTheme.Panel();
            labelSmallStyle ??= HubTheme.Label(
                HubTheme.ResponsiveFontSize(65f, 11, 18), HubTheme.SecondaryTextColor, TextAnchor.MiddleCenter, true);
            labelSmallStyle.clipping = TextClipping.Ellipsis;
            teamNameStyle ??= HubTheme.Label(
                HubTheme.ResponsiveFontSize(56f, 11, 17), HubTheme.TextColor, TextAnchor.MiddleCenter, true);
            teamNameStyle.clipping = TextClipping.Clip;
            clockStyle ??= HubTheme.Label(
                HubTheme.ResponsiveFontSize(62f, 10, 16), HubTheme.SecondaryTextColor, TextAnchor.MiddleCenter, true);
            clockStyle.clipping = TextClipping.Ellipsis;
            brandStyle ??= HubTheme.Label(
                HubTheme.ResponsiveFontSize(64f, 10, 16), HubTheme.AccentTextColor, TextAnchor.MiddleCenter, true);
            scoreboardStyle ??= HubTheme.Card();
            statStyle ??= HubTheme.Label(
                HubTheme.ResponsiveFontSize(90f, 9, 13), HubTheme.SecondaryTextColor, TextAnchor.MiddleCenter, true);
            statStyle.clipping = TextClipping.Ellipsis;
            pauseIconStyle ??= HubTheme.CircleButton(HubTheme.ResponsiveFontSize(46f, 13, 20));
            pauseCloseStyle ??= HubTheme.CircleButton(HubTheme.ResponsiveFontSize(52f, 12, 18));

            var safeArea = SafeGuiArea();
            var safeTop = safeArea.yMin;
            var boardRect = MatchTouchControls.Scoreboard(safeArea);
            var boardWidth = boardRect.width;
            var boardHeight = boardRect.height;
            GUI.Box(boardRect, GUIContent.none, scoreboardStyle);

            var boardPad = Mathf.Clamp(boardWidth * 0.02f, 8f, 14f);
            var crestSize = Mathf.Clamp(boardHeight * 0.34f, 22f, 34f);
            var crestY = boardRect.y + boardPad;
            var crestFont = HubTheme.ResponsiveFontSize(78f, 7, 12);
            HubTheme.Crest(new Rect(boardRect.x + boardPad, crestY, crestSize, crestSize),
                ClubPrimary32(homeClub), ClubSecondary32(homeClub),
                CrestInitials(homeClub, homeTeamName), crestFont);
            var awayCrestX = boardRect.xMax - boardPad - crestSize;
            HubTheme.Crest(new Rect(awayCrestX, crestY, crestSize, crestSize),
                ClubPrimary32(awayClub), ClubSecondary32(awayClub),
                CrestInitials(awayClub, awayTeamName), crestFont);

            var nameWidth = Mathf.Clamp(boardWidth * 0.27f, 60f, 168f);
            GUI.Label(new Rect(boardRect.x + boardPad + crestSize + 6f, crestY, nameWidth, crestSize),
                homeTeamName.ToUpperInvariant(), teamNameStyle);
            GUI.Label(new Rect(awayCrestX - 6f - nameWidth, crestY, nameWidth, crestSize),
                awayTeamName.ToUpperInvariant(), teamNameStyle);
            GUI.Label(new Rect(boardRect.x + boardWidth * 0.3f, crestY - 3f, boardWidth * 0.4f, crestSize + 6f),
                $"{homeScore}  —  {awayScore}", scoreStyle);

            var totalPossession = homePossession + awayPossession;
            var homePossessionPercent = totalPossession > 0.5f ? Mathf.RoundToInt(homePossession / totalPossession * 100f) : 50;
            var minute = CurrentMinute();
            GUI.Label(new Rect(boardRect.x + boardPad, boardRect.yMax - boardPad - 18f,
                    boardRect.width - boardPad * 2f, 18f),
                $"{matchLabel}   •   {(half == 0 ? "1ST HALF" : "2ND HALF")}  {minute:00}'   •   POSSESSION {homePossessionPercent}% - {100 - homePossessionPercent}%",
                clockStyle);

            float meterBottom = DrawPlayerMeter(boardRect);
            var map = Rect.zero;

            if ((live || cornerPrepActive) && !halfTimePending && !matchFinished)
            {
                if (live)
                {
                    var pauseRect = MatchTouchControls.PauseButton(safeArea);
                    if (Application.isMobilePlatform)
                        GUI.Box(pauseRect, "II", pauseIconStyle);
                    else if (GUI.Button(pauseRect, "II", pauseIconStyle))
                        PauseMatch();
                }
                if (!paused)
                {
                    map = RadarBounds(safeArea, boardRect);
                    radar.Draw(map, ball, FootballPlayerController.ActiveUserPlayer ?? userPlayer, buttonStyle, passPreview);
                    if (Application.isMobilePlatform) DrawMobileControls();
                }
            }

            if (!Application.isMobilePlatform)
            {
                var desktopSafeArea = Screen.safeArea;
                var safeBottom = Screen.height - desktopSafeArea.yMin;
                GUI.Label(new Rect(desktopSafeArea.xMin + 18f, safeBottom - 48f,
                    Mathf.Max(0f, desktopSafeArea.width - 36f), 36f),
                    "WASD / arrows: move   •   Shift: sprint   •   Space: shoot   •   E: pass/hold lob   •   R: lob   •   Q: through ball   •   F: cross   •   G: teammate run / E+G: pass & follow   •   Corner: Enter to deliver   •   Hold Z: avoid, hold V: shield   •   X: tackle   •   C: call pressure   •   V: shield   •   B: low shot   •   Tab: switch   •   M: map   •   P / Esc: pause",
                    helpStyle);
            }

            if (cornerPrepActive)
                GUI.Label(new Rect(0, Screen.height * 0.33f, Screen.width, 100f),
                    "CORNER SETUP  •  MOVE YOUR ATTACKER, THEN DELIVER", goalStyle);
            else if (Time.time < goalBannerUntil && (broadcastCamera == null || !broadcastCamera.ShowingCelebration))
                GUI.Label(new Rect(0, Screen.height * 0.33f, Screen.width, 100f), goalBanner, goalStyle);

            // On landscape phones the touch controls occupy the lower half of the
            // display, so omit the non-essential commentary strip when space is tight.
            if (!Application.isMobilePlatform || safeArea.height > 480f)
            {
                commentaryStyle ??= HubTheme.Label(
                    HubTheme.ResponsiveFontSize(48f, 14, 24), HubTheme.TextColor, TextAnchor.MiddleCenter, true, true);
                var commentaryY = Mathf.Max(meterBottom + 5f, safeTop + 120f);
                var inset = safeArea.width * .12f;
                if (map.yMax > commentaryY)
                    inset = Mathf.Max(inset, map.xMax - safeArea.xMin + 6f);
                if (Application.isMobilePlatform && touches.ActionSize > 0f)
                    inset = Mathf.Max(inset, 18f + 2.1f * touches.ActionSize);
                var commentaryRect = new Rect(safeArea.xMin + inset, commentaryY,
                    safeArea.width - 2f * inset, 42f);
                GUI.Box(commentaryRect, string.Empty, panelStyle);
                GUI.Label(commentaryRect, commentary, commentaryStyle);
            }

            if (paused || halfTimePending || matchFinished)
            {
                modalBackdrop ??= HubTheme.SolidTexture(new Color(0.02f, 0.035f, 0.05f, 0.72f));
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), modalBackdrop);
            }

            if (paused)
            {
                fullTimeStyle ??= CreatePanelStyle();
                var confirm = confirmRestart || confirmAbandon;
                var compactPauseLayout = Screen.height < 480f;
                var pausePanelHeight = compactPauseLayout
                    ? Mathf.Min(Screen.height * 0.92f, 520f)
                    : Mathf.Min(Mathf.Max(Screen.height * 0.86f, 420f), 520f);
                var panel = HubTheme.CenteredPanel(
                    Mathf.Min(Screen.width * 0.86f, 520f),
                    pausePanelHeight,
                    12f);
                GUI.Box(panel, string.Empty, panelStyle);
                GUI.Label(new Rect(panel.x + 56f, panel.y + 12f, panel.width - 112f, 20f), "SOCCER 27",
                    brandStyle);

                var title = confirmRestart ? "RESTART MATCH?" : confirmAbandon ? "LEAVE MATCH?" : "MATCH PAUSED";
                GUI.Label(new Rect(panel.x + 12f, panel.y + 32f, panel.width - 24f, 40f), title, fullTimeStyle);

                DrawModalScore(new Rect(panel.x + 16f, panel.y + 74f, panel.width - 32f, 70f), 44f);
                GUI.Label(new Rect(panel.x + 12f, panel.y + 146f, panel.width - 24f, 20f),
                    $"{homeTeamName}  {homeScore}  —  {awayScore}  {awayTeamName}", labelSmallStyle);
                GUI.Label(new Rect(panel.x + 12f, panel.y + 166f, panel.width - 24f, 18f),
                    $"{CurrentMinute():00}'  •  {(half == 0 ? "1ST HALF" : "2ND HALF")}", clockStyle);

                if (!confirm)
                {
                    var closeSize = Mathf.Clamp(panel.width * 0.1f, 32f, 42f);
                    if (GUI.Button(new Rect(panel.xMax - closeSize - 12f, panel.y + 12f, closeSize, closeSize),
                        "X", pauseCloseStyle))
                        ResumeMatch();
                }

                var buttonX = panel.x + panel.width * 0.14f;
                var buttonWidth = panel.width * 0.72f;
                const float buttonGap = 5f;
                var buttonHeight = compactPauseLayout
                    ? Mathf.Clamp((panel.height - 212f) / 4f, 22f, 42f)
                    : Mathf.Clamp((panel.height - 230f) / 6f, 30f, 42f);
                var buttonY = panel.y + (compactPauseLayout ? 190f : 198f);

                if (confirm)
                {
                    var prompt = confirmRestart
                        ? "The score and match clock will reset."
                        : "Leave without recording this match in your career?";
                    GUI.Label(new Rect(panel.x + 18f, buttonY, panel.width - 36f, 30f), prompt, labelSmallStyle);
                    buttonY += 34f;
                    if (GUI.Button(new Rect(buttonX, buttonY, buttonWidth, buttonHeight),
                        confirmRestart ? "RESTART MATCH" : "LEAVE MATCH", flowButtonStyle))
                    {
                        if (confirmRestart) RestartMatch();
                        else AbandonMatch();
                    }
                    buttonY += buttonHeight + buttonGap;
                    if (GUI.Button(new Rect(buttonX, buttonY, buttonWidth, buttonHeight),
                        confirmRestart ? "CANCEL" : "KEEP PLAYING", buttonStyle))
                    {
                        confirmRestart = false;
                        confirmAbandon = false;
                    }
                }
                else if (compactPauseLayout)
                {
                    var halfButtonWidth = (buttonWidth - buttonGap) * 0.5f;
                    if (GUI.Button(new Rect(buttonX, buttonY, buttonWidth, buttonHeight),
                        "RESUME MATCH", flowButtonStyle))
                        ResumeMatch();
                    buttonY += buttonHeight + buttonGap;

                    var nextTactic = (MatchTacticPreset)(((int)selectedTactic + 1) % 3);
                    var tacticName = selectedTactic switch
                    {
                        MatchTacticPreset.Balanced => "BALANCED",
                        MatchTacticPreset.HighPress => "HIGH PRESS",
                        _ => "COUNTER ATTACK"
                    };
                    if (GUI.Button(new Rect(buttonX, buttonY, halfButtonWidth, buttonHeight),
                        $"TACTIC: {tacticName}", buttonStyle))
                        ApplyHomeTactic(nextTactic);

                    var nextDifficulty = (MatchDifficultyPreset)(((int)selectedDifficulty + 1) % 3);
                    var difficultyName = selectedDifficulty switch
                    {
                        MatchDifficultyPreset.Easy => "EASY",
                        MatchDifficultyPreset.Standard => "STANDARD",
                        _ => "HARD"
                    };
                    if (GUI.Button(new Rect(buttonX + halfButtonWidth + buttonGap, buttonY,
                        halfButtonWidth, buttonHeight), $"CPU: {difficultyName}", buttonStyle))
                        ApplyCpuDifficulty(nextDifficulty);
                    buttonY += buttonHeight + buttonGap;

                    var nextTeammateDifficulty = (MatchDifficultyPreset)(((int)selectedTeammateDifficulty + 1) % 3);
                    var teammateDifficultyName = selectedTeammateDifficulty switch
                    {
                        MatchDifficultyPreset.Easy => "EASY",
                        MatchDifficultyPreset.Standard => "STANDARD",
                        _ => "HARD"
                    };
                    if (GUI.Button(new Rect(buttonX, buttonY, buttonWidth, buttonHeight),
                        $"TEAM AI: {teammateDifficultyName}", buttonStyle))
                        ApplyTeammateCpuDifficulty(nextTeammateDifficulty);
                    buttonY += buttonHeight + buttonGap;

                    if (GUI.Button(new Rect(buttonX, buttonY, halfButtonWidth, buttonHeight),
                        "RESTART", buttonStyle))
                        confirmRestart = true;
                    if (GUI.Button(new Rect(buttonX + halfButtonWidth + buttonGap, buttonY,
                        halfButtonWidth, buttonHeight), "RETURN TO CAREER", buttonStyle))
                        confirmAbandon = true;
                }
                else
                {
                    if (GUI.Button(new Rect(buttonX, buttonY, buttonWidth, buttonHeight),
                        "RESUME MATCH", flowButtonStyle))
                        ResumeMatch();
                    buttonY += buttonHeight + buttonGap;

                    var nextTactic = (MatchTacticPreset)(((int)selectedTactic + 1) % 3);
                    var tacticName = selectedTactic switch
                    {
                        MatchTacticPreset.Balanced => "BALANCED",
                        MatchTacticPreset.HighPress => "HIGH PRESS",
                        _ => "COUNTER ATTACK"
                    };
                    if (GUI.Button(new Rect(buttonX, buttonY, buttonWidth, buttonHeight),
                        $"TEAM TACTIC: {tacticName}", buttonStyle))
                        ApplyHomeTactic(nextTactic);
                    buttonY += buttonHeight + buttonGap;

                    var nextDifficulty = (MatchDifficultyPreset)(((int)selectedDifficulty + 1) % 3);
                    var difficultyName = selectedDifficulty switch
                    {
                        MatchDifficultyPreset.Easy => "EASY",
                        MatchDifficultyPreset.Standard => "STANDARD",
                        _ => "HARD"
                    };
                    if (GUI.Button(new Rect(buttonX, buttonY, buttonWidth, buttonHeight),
                        $"CPU LEVEL: {difficultyName}", buttonStyle))
                        ApplyCpuDifficulty(nextDifficulty);
                    buttonY += buttonHeight + buttonGap;

                    var nextTeammateDifficulty = (MatchDifficultyPreset)(((int)selectedTeammateDifficulty + 1) % 3);
                    var teammateDifficultyName = selectedTeammateDifficulty switch
                    {
                        MatchDifficultyPreset.Easy => "EASY",
                        MatchDifficultyPreset.Standard => "STANDARD",
                        _ => "HARD"
                    };
                    if (GUI.Button(new Rect(buttonX, buttonY, buttonWidth, buttonHeight),
                        $"TEAMMATE CPU: {teammateDifficultyName}", buttonStyle))
                        ApplyTeammateCpuDifficulty(nextTeammateDifficulty);
                    buttonY += buttonHeight + buttonGap;

                    if (GUI.Button(new Rect(buttonX, buttonY, buttonWidth, buttonHeight),
                        "RESTART MATCH", buttonStyle))
                        confirmRestart = true;
                    buttonY += buttonHeight + buttonGap;
                    if (GUI.Button(new Rect(buttonX, buttonY, buttonWidth, buttonHeight),
                        "RETURN TO CAREER", buttonStyle))
                        confirmAbandon = true;
                }
            }

            if (halfTimePending)
            {
                fullTimeStyle ??= CreatePanelStyle();
                var panel = HubTheme.CenteredPanel(
                    Mathf.Min(Screen.width * 0.68f, 620f),
                    Mathf.Min(Mathf.Max(Screen.height * 0.5f, 408f), 440f),
                    12f);
                GUI.Box(panel, string.Empty, panelStyle);
                GUI.Label(new Rect(panel.x + 12f, panel.y + 10f, panel.width - 24f, 20f), "SOCCER 27",
                    brandStyle);
                GUI.Label(new Rect(panel.x + 12f, panel.y + 30f, panel.width - 24f, 42f), "HALF TIME",
                    fullTimeStyle);
                DrawModalScore(new Rect(panel.x + 16f, panel.y + 76f, panel.width - 32f, 64f), 40f);
                GUI.Label(new Rect(panel.x + 12f, panel.y + 144f, panel.width - 24f, 20f),
                    $"{homeTeamName}  {homeScore}  —  {awayScore}  {awayTeamName}", labelSmallStyle);
                GUI.Label(new Rect(panel.x + 12f, panel.y + 164f, panel.width - 24f, 18f),
                    $"{CurrentMinute():00}'", clockStyle);
                DrawMatchStats(panel, panel.y + 184f);
                GUI.Label(new Rect(panel.x + 12f, panel.y + 272f, panel.width - 24f, 16f),
                    "SECOND-HALF TEAM TACTICS", brandStyle);
                var tacticGap = 6f;
                var tacticWidth = (panel.width - 36f - tacticGap * 2f) / 3f;
                var tacticY = panel.y + 290f;
                var tacticHeight = 32f;
                if (GUI.Button(new Rect(panel.x + 18f, tacticY, tacticWidth, tacticHeight),
                    selectedTactic == MatchTacticPreset.Balanced ? "BALANCED ✓" : "BALANCED", buttonStyle))
                    ApplyHomeTactic(MatchTacticPreset.Balanced);
                if (GUI.Button(new Rect(panel.x + 18f + tacticWidth + tacticGap, tacticY, tacticWidth, tacticHeight),
                    selectedTactic == MatchTacticPreset.HighPress ? "HIGH PRESS ✓" : "HIGH PRESS", buttonStyle))
                    ApplyHomeTactic(MatchTacticPreset.HighPress);
                if (GUI.Button(new Rect(panel.x + 18f + (tacticWidth + tacticGap) * 2f, tacticY, tacticWidth, tacticHeight),
                    selectedTactic == MatchTacticPreset.CounterAttack ? "COUNTER ✓" : "COUNTER", buttonStyle))
                    ApplyHomeTactic(MatchTacticPreset.CounterAttack);
                if (GUI.Button(new Rect(panel.x + panel.width * 0.16f, panel.yMax - 72f,
                    panel.width * 0.68f, 52f), "START SECOND HALF", flowButtonStyle))
                    BeginSecondHalf();
            }

            if (matchFinished)
            {
                fullTimeStyle ??= CreatePanelStyle();
                var panel = HubTheme.CenteredPanel(
                    Mathf.Min(Screen.width * 0.7f, 680f),
                    Mathf.Min(Mathf.Max(Screen.height * 0.36f, cupShootoutPending ? 396f : 368f),
                        cupShootoutPending ? 412f : 384f),
                    12f);
                GUI.Box(panel, string.Empty, panelStyle);
                GUI.Label(new Rect(panel.x + 12f, panel.y + 12f, panel.width - 24f, 20f), "SOCCER 27",
                    brandStyle);
                GUI.Label(new Rect(panel.x + 12f, panel.y + 32f, panel.width - 24f, 42f),
                    cupShootoutPending ? "PENALTIES" : "FULL TIME", fullTimeStyle);
                DrawModalScore(new Rect(panel.x + 16f, panel.y + 78f, panel.width - 32f, 64f), 40f);
                GUI.Label(new Rect(panel.x + 12f, panel.y + 146f, panel.width - 24f, 20f),
                    $"{homeTeamName}  {homeScore}  —  {awayScore}  {awayTeamName}", labelSmallStyle);
                GUI.Label(new Rect(panel.x + 12f, panel.y + 166f, panel.width - 24f, 18f),
                    $"{CurrentMinute():00}'", clockStyle);
                if (cupShootoutPending)
                    GUI.Label(new Rect(panel.x + 12f, panel.y + 186f, panel.width - 24f, 30f),
                        $"SHOOTOUT  {cupShootout.UserScore} — {cupShootout.OpponentScore}  •  {(cupShootout.UserWon ? homeTeamName + " ADVANCE" : awayTeamName + " ADVANCE")}",
                        labelSmallStyle);
                DrawMatchStats(panel, panel.y + (cupShootoutPending ? 218f : 194f));
                if (GUI.Button(new Rect(panel.x + panel.width * 0.15f, panel.yMax - 72f,
                    panel.width * 0.7f, 52f), "SAVE RESULT & RETURN TO CAREER", flowButtonStyle))
                    CompleteCareerMatch();
            }
        }

        private int CurrentMinute()
        {
            return Mathf.Clamp(half * 45 + Mathf.FloorToInt(halfElapsed / HalfDurationSeconds * 45f), 0, 90);
        }

        private void DrawMatchStats(Rect panel, float top)
        {
            GUI.Label(new Rect(panel.x + 12f, top, panel.width - 24f, 18f), "MATCH STATS", brandStyle);

            var possessionTotal = homePossession + awayPossession;
            var homePossessionPercent = possessionTotal > 0.01f
                ? Mathf.RoundToInt(homePossession / possessionTotal * 100f)
                : 50;
            var awayPossessionPercent = 100 - homePossessionPercent;
            var contentX = panel.x + 18f;
            var contentWidth = panel.width - 36f;
            var sideWidth = contentWidth * 0.25f;
            var metricWidth = contentWidth - sideWidth * 2f;
            var rowY = top + 18f;
            DrawMatchStatRow(contentX, rowY, sideWidth, metricWidth,
                $"{homePossessionPercent}%", "POSSESSION", $"{awayPossessionPercent}%");
            DrawMatchStatRow(contentX, rowY + 16f, sideWidth, metricWidth,
                homeShots.ToString(), "SHOTS", awayShots.ToString());
            DrawMatchStatRow(contentX, rowY + 32f, sideWidth, metricWidth,
                homeShotsOnTarget.ToString(), "ON TARGET", awayShotsOnTarget.ToString());
            DrawMatchStatRow(contentX, rowY + 48f, sideWidth, metricWidth,
                homeTacklesWon.ToString(), "TACKLES WON", awayTacklesWon.ToString());
        }

        private void DrawMatchStatRow(float x, float y, float sideWidth, float metricWidth,
            string homeValue, string metric, string awayValue)
        {
            GUI.Label(new Rect(x, y, sideWidth, 14f), homeValue, statStyle);
            GUI.Label(new Rect(x + sideWidth, y, metricWidth, 14f), metric, statStyle);
            GUI.Label(new Rect(x + sideWidth + metricWidth, y, sideWidth, 14f), awayValue, statStyle);
        }

        private void DrawModalScore(Rect area, float crestSize)
        {
            var mid = area.x + area.width * 0.5f;
            var crestY = area.y + (area.height - crestSize) * 0.5f;
            var crestFont = HubTheme.ResponsiveFontSize(78f, 7, 12);
            HubTheme.Crest(new Rect(mid - area.width * 0.27f - crestSize * 0.5f, crestY, crestSize, crestSize),
                ClubPrimary32(homeClub), ClubSecondary32(homeClub), CrestInitials(homeClub, homeTeamName),
                crestFont);
            HubTheme.Crest(new Rect(mid + area.width * 0.27f - crestSize * 0.5f, crestY, crestSize, crestSize),
                ClubPrimary32(awayClub), ClubSecondary32(awayClub), CrestInitials(awayClub, awayTeamName),
                crestFont);
            GUI.Label(new Rect(area.x, area.y, area.width, area.height), $"{homeScore}  —  {awayScore}",
                scoreStyle);
        }

        private static string CrestInitials(WorldClub club, string teamName)
        {
            if (club != null && !string.IsNullOrEmpty(club.ShortName))
                return club.ShortName;
            if (string.IsNullOrEmpty(teamName))
                return "?";
            return teamName.Substring(0, teamName.Length < 3 ? teamName.Length : 3).ToUpperInvariant();
        }

        private static Color32 ClubPrimary32(WorldClub club)
        {
            return club == null ? new Color32(0x2A, 0x4A, 0x66, 0xFF) : ToColor32(club.PrimaryColor);
        }

        private static Color32 ClubSecondary32(WorldClub club)
        {
            return club == null ? new Color32(0x0F, 0x22, 0x33, 0xFF) : ToColor32(club.SecondaryColor);
        }

        private static Color32 ToColor32(WorldColor color)
        {
            return new Color32(
                (byte)Mathf.Clamp(color.R * 255f, 0f, 255f),
                (byte)Mathf.Clamp(color.G * 255f, 0f, 255f),
                (byte)Mathf.Clamp(color.B * 255f, 0f, 255f),
                0xFF);
        }

        // Keep the player's identity visible while the meter switches between
        // stamina, shot power and a queued first-time action.
        private float DrawPlayerMeter(Rect board)
        {
            var player = FootballPlayerController.ActiveUserPlayer;
            if (player == null) player = userPlayer;
            if (player == null) return board.yMax;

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

        private static GUIStyle CreatePanelStyle()
        {
            return HubTheme.Label(
                HubTheme.ResponsiveFontSize(16f, 28, 54), HubTheme.TextColor, TextAnchor.MiddleCenter, true, true);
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

        private void CompleteCareerMatch(bool saveResult = true)
        {
            if (resultSaved) return;
            resultSaved = true;
            var save = saveResult ? CareerSaveSystem.Load() : null;
            if (save != null)
            {
                // The managed club always plays the left/home side of this scene,
                // so homeScore belongs to the user regardless of the fixture venue.
                if (!CareerLeagueSystem.CompleteNextFixture(save, homeScore, awayScore))
                    Debug.LogWarning("FC 2026: could not apply this match to the career.");
                else if (!CareerSaveSystem.Save(save))
                    Debug.LogWarning("FC 2026: match finished, but career result could not be saved.");
            }
            // The hub and match manager share this root. Preserve it and remove only generated children.
            for (var i = transform.childCount - 1; i >= 0; i--)
                Destroy(transform.GetChild(i).gameObject);

            var hasActiveCamera = false;
            foreach (var candidateCamera in FindObjectsByType<Camera>(FindObjectsSortMode.None))
            {
                if (candidateCamera == null)
                    continue;
                if (candidateCamera.transform.IsChildOf(transform))
                {
                    candidateCamera.gameObject.SetActive(false);
                    continue;
                }
                hasActiveCamera = true;
            }

            if (!hasActiveCamera)
            {
                var hubCameraObject = new GameObject("Career Hub Camera");
                hubCameraObject.transform.SetParent(transform);
                hubCameraObject.transform.position = new Vector3(0f, 1.8f, -7f);
                hubCameraObject.transform.rotation = Quaternion.Euler(3f, 0f, 0f);
                var hubCamera = hubCameraObject.AddComponent<Camera>();
                hubCamera.clearFlags = CameraClearFlags.SolidColor;
                hubCamera.backgroundColor = new Color(0.015f, 0.04f, 0.07f);
                hubCamera.fieldOfView = 60f;
                hubCamera.nearClipPlane = 0.1f;
                hubCamera.farClipPlane = 120f;
                hubCameraObject.AddComponent<AudioListener>();
            }

            var hub = GetComponent<CareerHubManager>();
            if (hub != null)
            {
                hub.RefreshCareer(saveResult);
                hub.enabled = true;
            }

            // Remove this match component so the career hub can create a fresh manager
            // next time. Merely disabling it leaves a stale component that blocks rematches.
            Destroy(this);
        }

        private static Rect SafeGuiArea()
        {
            var safe = Screen.safeArea;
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
            if (player == null) player = userPlayer;
            if (player == null) return;
            player.SetMobileMove(Vector2.zero);
            player.SetMobileCornerAvoidanceHeld(false);
            player.SetMobileCornerShieldHeld(false);
            player.ClearQueuedActions();
        }

        private void UpdateMobileControls()
        {
            if ((!live && !cornerPrepActive) || halfTimePending || userPlayer == null)
            {
                if (touches.ActionSize > 0f) ResetMatchInput();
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
            if (touches.Tapped(MatchControl.Radar)) radar.Toggle();

            if (cornerPrepActive)
            {
                userPlayer.SetMobileMove(touches.Move);
                userPlayer.SetMobileCornerAvoidanceHeld(touches.Held(MatchControl.Avoid));
                userPlayer.SetMobileCornerShieldHeld(touches.Held(MatchControl.CornerShield));
                if (touches.Tapped(MatchControl.Deliver)) ConfirmCornerPreparation();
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
            if (touches.Tapped(MatchControl.Through)) userPlayer.QueueThroughBall();
            if (touches.Tapped(MatchControl.Chip)) userPlayer.QueueChipShot();
            if (touches.Tapped(MatchControl.Finesse)) userPlayer.QueueFinesseShot();
            if (touches.Tapped(MatchControl.Low)) userPlayer.QueueLowDrivenShot();
            if (touches.Tapped(MatchControl.Run)) SimpleFootballAI.TriggerCurvedRun(userPlayer);
            if (touches.Tapped(MatchControl.Follow)) userPlayer.TogglePassFollowArm();
        }

        private void DrawMobileControls()
        {
            if (Event.current.type != EventType.Repaint || userPlayer == null || touches.ActionSize <= 0f) return;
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
                if (rect.width <= 0f) continue;
                bool primary = action == MatchControl.Shoot || action == MatchControl.Deliver;
                var style = primary ? actionPrimaryStyle : actionSecondaryStyle;
                bool pressed = touches.Held(action);
                var caption = ActionCaption(action);
                style.Draw(rect, caption, pressed, pressed, false, false);
            }
        }

        private string ActionCaption(MatchControl action)
        {
            switch (action)
            {
                case MatchControl.Shoot: return ChargeLabel("SHOOT", userPlayer.ShotCharge01);
                case MatchControl.Pass:
                    if (IsThrowInTaker(userPlayer)) return "THROW";
                    return userPlayer.LobReady ? "LOB" : ChargeLabel("PASS", userPlayer.PassHold01);
                case MatchControl.Tackle:
                    float wait = userPlayer.TackleCooldown;
                    return wait > 0f ? $"WAIT\n{Mathf.CeilToInt(wait * 10f) / 10f:0.0}s" : "TACKLE";
                case MatchControl.Press: return "PRESS";
                case MatchControl.Through: return "THRU";
                case MatchControl.Sprint: return "SPRINT";
                case MatchControl.Switch: return "SWITCH";
                case MatchControl.Cross: return ChargeLabel("CROSS", userPlayer.CrossHold01);
                case MatchControl.Chip: return "CHIP";
                case MatchControl.Finesse: return "FINESSE";
                case MatchControl.Shield:
                case MatchControl.CornerShield: return "SHIELD";
                case MatchControl.Low: return "LOW";
                case MatchControl.Jockey: return "JOCKEY";
                case MatchControl.Dink: return ChargeLabel("DINK", userPlayer.DinkHold01);
                case MatchControl.Run: return "RUN";
                case MatchControl.Follow: return userPlayer.PassFollowArmed ? "FOLLOW\nON" : "FOLLOW";
                case MatchControl.Avoid: return "AVOID";
                case MatchControl.Deliver: return "DELIVER";
                default: return string.Empty;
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
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var distance = Vector2.Distance(new Vector2(x, y), new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f));
                var alpha = Mathf.Clamp01((size * 0.48f - distance) / 2f);
                joystickDisc.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
            joystickDisc.Apply(false, true);
        }
    }
}
