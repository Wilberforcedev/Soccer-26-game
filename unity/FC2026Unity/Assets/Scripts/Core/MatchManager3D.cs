using System.Collections;
using System.Collections.Generic;
using FC2026.Gameplay;
using FC2026.World;
using UnityEngine;

namespace FC2026.Core
{
    // Sample touches before the player's Update detects a press or release.
    [DefaultExecutionOrder(-10)]
    public sealed partial class MatchManager3D : MonoBehaviour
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

        // The managed side is always the home side on the scoreboard, even at an away fixture.
        private readonly MatchGoalLog goalLog = new();
        public IReadOnlyList<MatchGoal> Goals => goalLog.Goals;
        private int homeScore => goalLog.HomeScore;
        private int awayScore => goalLog.AwayScore;
        private float goalCardUntil;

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
        private GUIStyle panelStyle;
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

        private bool leavingMatch;
        private string resultSaveError;

        private GUIStyle commentaryStyle;
        private GUIStyle teamNameStyle;
        private GUIStyle clockStyle;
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
        private CareerNationalMatch nationalMatch;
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

        private Material crowdMaterial;
        private readonly List<UnityEngine.Object> stadiumAssets = new();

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
            // The hub hands off a national fixture once. Keep that snapshot for the lineup and the result screen.
            nationalMatch = GetComponent<CareerHubManager>()?.TakeNationalKickoff();
            formationId = nationalMatch != null ? CareerNationalSelection.Formation : career?.formationId ?? "4-3-3";
            homeFormation = CareerFormationSystem.GetPositions(formationId,
                nationalMatch != null ? "Balanced" : career?.tacticalStyle);
            ResolveTeamNames(career);

            BuildWorld();
            CreateJoystickTexture();
            StartCoroutine(StartMatch());
        }

        private void OnDestroy()
        {
            radar.Release();
            foreach (var asset in stadiumAssets)
                if (asset != null)
                    Destroy(asset);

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
            if (isPaused)
                InterruptMatch();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            // A mobile system overlay can take touch focus without suspending the app.
            if (!hasFocus && Application.isMobilePlatform)
                InterruptMatch();
        }

        private void InterruptMatch()
        {
            if (live)
                PauseMatch();
            else if (cornerPrepActive)
                ResetMatchInput();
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

            HandleTacticShortcuts();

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
                // Physics has already run for this frame. Count a legal goal before
                // blowing the whistle, without scheduling a throw-in or a corner.
                if (ball != null)
                    CheckPitchExit(atWhistle: true);
                if (!resetting)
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

            ReleaseSetPieceTakers();

            CheckPitchExit(atWhistle: false);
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
            ResetReview();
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
            // Undo the half-time rotation before resetting the half counter or the replay starts at the wrong end.
            if (half > 0)
                SwitchSides();

            paused = false;
            Time.timeScale = 1f;
            live = false;
            goalLog.Clear();
            goalCardUntil = 0f;
            resultSaveError = null;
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

        private void TrackPossession()
        {
            var owner = ball != null ? ball.Owner : null;
            if (owner == null)
                return;

            if (owner.TeamId == 1)
                homePossession += Time.deltaTime;
            else
                awayPossession += Time.deltaTime;
        }

        public void RecordShot(int teamId, bool onTarget)
        {
            if (teamId == 1)
            {
                homeShots++;
                if (onTarget)
                    homeShotsOnTarget++;
            }
            else
            {
                awayShots++;
                if (onTarget)
                    awayShotsOnTarget++;
            }
        }

        public int GetTacklesWon(int teamId) => teamId == 1 ? homeTacklesWon : awayTacklesWon;

        public void RecordTackleWon(int teamId)
        {
            if (teamId == 1)
                homeTacklesWon++;
            else
                awayTacklesWon++;
        }

        private int CurrentMinute()
        {
            return Mathf.Clamp(half * 45 + Mathf.FloorToInt(halfElapsed / HalfDurationSeconds * 45f), 0, 90);
        }

        private void EndHalf()
        {
            ResetReview();
            if (half == 0)
            {
                halfTimePending = true;
                live = false;
                commentary = "Half time. The players head in for the break.";
                return;
            }

            FinishMatch();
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

            if (!cupTie || homeScore != awayScore)
                return;

            if (nationalMatch != null)
                cupShootout = nationalMatch.Penalties;
            else
            {
                if (careerSave == null)
                    return;
                var tie = CareerCupSystem.GetUserTie(careerSave);
                if (tie == null)
                    return;
                cupShootout = CareerCupSystem.SimulateShootout(careerSave, tie, tie.Round);
            }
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

            // Kick-offs read these stored positions. Flipping only the live players would undo the switch at the next goal.
            for (var i = 0; i < playerStarts.Count; i++)
            {
                var entry = playerStarts[i];
                playerStarts[i] = (entry.transform, new Vector3(-entry.start.x, entry.start.y, -entry.start.z));
            }

            userPlayer?.ClearQueuedActions();
        }

        private bool TrySaveResult()
        {
            // Reload for each attempt. A failed write must not advance the next
            // retry, or apply a result to a different fixture or a new club.
            var save = CareerSaveSystem.Load();
            if (nationalMatch != null)
            {
                if (nationalMatch.SaveResult(save, homeScore, awayScore, false, CareerSaveSystem.Save))
                    return true;
                resultSaveError = "Could not save this Nations Cup result. Check the fixture and storage space.";
                return false;
            }
            var report = CareerMatchReport.Capture(careerSave, nextFixture, Goals, HomePossessionPercent,
                homeShots, awayShots, homeShotsOnTarget, awayShotsOnTarget, homeTacklesWon, awayTacklesWon);
            if (save == null || report == null || !report.TryApply(save))
            {
                resultSaveError = "The saved fixture is unavailable or has changed. This result was not applied.";
                return false;
            }
            if (CareerSaveSystem.Save(save))
                return true;
            resultSaveError = "Could not save the result. Check storage space and try again.";
            return false;
        }

        private void CompleteCareerMatch(bool saveResult = true)
        {
            if (leavingMatch)
                return;
            bool record = saveResult && (nationalMatch != null || careerSave != null);
            // Leave the match intact on a failed write so the result screen can retry with the same goal log.
            if (record && !TrySaveResult())
                return;
            leavingMatch = true;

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
                hub.RefreshCareer(record);
                if (nationalMatch != null)
                    hub.ReturnToNationsCup(record);
                hub.enabled = true;
            }

            // Remove this match component so the career hub can create a fresh manager
            // next time. Merely disabling it leaves a stale component that blocks rematches.
            Destroy(this);
        }
    }
}
