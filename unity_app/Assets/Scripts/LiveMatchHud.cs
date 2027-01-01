using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FC2026
{
    public sealed partial class LiveMatchHud : MonoBehaviour
    {
        private MatchManager match;
        private ArenaPlayController play;
        private FC2026UITheme theme;
        private Action leave;
        private GameObject controls;
        private GameObject breakPanel;
        private GameObject continueButton;
        private TMP_Text breakTitle;
        private TMP_Text continueText;
        private TMP_Text score;
        private TMP_Text clock;
        private TMP_Text notice;
        private TMP_Text playerName;
        private RectTransform marker;
        private RectTransform safeFrame;
        private Rect safeArea;
        private float? runningSpeed;
        private int displayedSecond = -1;
        private Sprite disc;
        private Texture2D discTexture;

        public void Initialize(MatchManager manager, ArenaPlayController session,
            FC2026UITheme colors, Action returnToClub)
        {
            match = manager;
            play = session;
            theme = colors;
            leave = returnToClub;
            BuildLayout();
            match.ScoreChanged += ShowScore;
            match.StateChanged += ShowState;
            ShowScore(match.HomeScore, match.AwayScore);
            ShowState(match.State);
        }

        private void OnDisable()
        {
            if (match != null)
            {
                match.ScoreChanged -= ShowScore;
                match.StateChanged -= ShowState;
            }
            if (play != null && play.Controls != null)
                play.Controls.ResetInput();
            ResumeClock();
        }

        private void OnDestroy()
        {
            if (disc != null)
                Destroy(disc);
            if (discTexture != null)
                Destroy(discTexture);
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused)
                PauseOnInterruption();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused)
                PauseOnInterruption();
        }

        private void PauseOnInterruption()
        {
            if (match != null && match.State == MatchState.Playing)
                match.TogglePause();
        }

        private void ShowState(MatchState state)
        {
            bool playing = state == MatchState.Playing;
            // A finger can still be down when the controls disappear at half-time.
            // Clear its input now so a missed release cannot carry into the restart.
            play.Controls.ResetInput();
            controls.SetActive(playing);
            marker.gameObject.SetActive(playing);
            breakPanel.SetActive(!playing);
            UpdateClock();

            if (playing)
            {
                ResumeClock();
                return;
            }

            // Keep the ball, AI and player motion at the whistle until the
            // same match resumes. The UI still receives pointer events.
            runningSpeed ??= Time.timeScale;
            Time.timeScale = 0f;
            breakTitle.text = state switch
            {
                MatchState.HalfTime => "HALF TIME",
                MatchState.FullTime => "FULL TIME",
                _ => "MATCH PAUSED"
            };
            continueButton.SetActive(state != MatchState.FullTime);
            continueText.text = state == MatchState.HalfTime ? "SECOND HALF" : "RESUME";
        }

        private void ResumeClock()
        {
            if (!runningSpeed.HasValue)
                return;
            Time.timeScale = runningSpeed.Value;
            runningSpeed = null;
        }

        private void ContinueMatch()
        {
            if (match.State == MatchState.HalfTime)
                match.ResumeSecondHalf();
            else if (match.State == MatchState.Paused)
                match.TogglePause();
        }

        private void ShowScore(int home, int away) => score.text = $"{home}  -  {away}";

        private void UpdateClock()
        {
            if (match.Config == null)
                return;

            float total = match.Config.halfLengthMinutes * 120f;
            int second = Mathf.FloorToInt(90f * 60f * Mathf.Clamp01(match.MatchSeconds / total));
            if (second == displayedSecond)
                return;
            displayedSecond = second;
            clock.text = $"{second / 60:00}:{second % 60:00}";
        }

        private void Update()
        {
            if (safeArea != Screen.safeArea)
                FitToScreen();
            ReadKeyboard();
            UpdateClock();
            if (match.State != MatchState.Playing || play.Controlled == null)
                return;

            notice.text = play.Notice;
            playerName.text = play.Controlled.Player.displayName;
        }

        private void LateUpdate()
        {
            if (match.State != MatchState.Playing || play.Controlled == null)
                return;

            var point = play.MatchCamera.WorldToViewportPoint(play.Controlled.transform.position + Vector3.up * 1.8f);
            marker.gameObject.SetActive(point.z > 0f);
            marker.anchorMin = marker.anchorMax = new Vector2(point.x, point.y);
        }

        private void ReadKeyboard()
        {
#if ENABLE_INPUT_SYSTEM
            var keys = UnityEngine.InputSystem.Keyboard.current;
            if (keys == null)
            {
                play.Controls.SetMove(Vector2.zero);
                play.Controls.SetSprint(false);
                return;
            }
            if (keys.escapeKey.wasPressedThisFrame)
            {
                match.TogglePause();
                return;
            }
            if (match.State != MatchState.Playing)
                return;

            var move = new Vector2(
                Axis(keys.aKey.isPressed || keys.leftArrowKey.isPressed, keys.dKey.isPressed || keys.rightArrowKey.isPressed),
                Axis(keys.sKey.isPressed || keys.downArrowKey.isPressed, keys.wKey.isPressed || keys.upArrowKey.isPressed));
            ApplyKeys(move, keys.leftShiftKey.isPressed, keys.fKey.wasPressedThisFrame,
                keys.spaceKey.wasPressedThisFrame, keys.qKey.wasPressedThisFrame);
#elif ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                match.TogglePause();
                return;
            }
            if (match.State != MatchState.Playing)
                return;

            var move = new Vector2(
                Axis(Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow), Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)),
                Axis(Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow), Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)));
            ApplyKeys(move, Input.GetKey(KeyCode.LeftShift), Input.GetKeyDown(KeyCode.F),
                Input.GetKeyDown(KeyCode.Space), Input.GetKeyDown(KeyCode.Q));
#endif
        }

        private static int Axis(bool negative, bool positive) => (positive ? 1 : 0) - (negative ? 1 : 0);

        private void ApplyKeys(Vector2 move, bool sprint, bool pass, bool shoot, bool change)
        {
            var input = play.Controls;
            input.SetMove(move);
            input.SetSprint(sprint);
            if (pass)
                input.PressPass();
            else if (shoot)
                input.PressShoot();
            else if (change)
                input.PressSwitchPlayer();
        }
    }
}
