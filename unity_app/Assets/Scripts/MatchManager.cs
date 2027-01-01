using System;
using UnityEngine;

namespace FC2026
{
    public sealed class MatchManager : MonoBehaviour
    {
        private float halfSeconds;

        public MatchState State { get; private set; } = MatchState.Menu;
        public MatchConfig Config { get; private set; }
        public float MatchSeconds { get; private set; }
        public int HomeScore { get; private set; }
        public int AwayScore { get; private set; }
        public event Action MatchStarted;
        public event Action MatchPaused;
        public event Action<int, int> ScoreChanged;
        public event Action<MatchState> StateChanged;

        public void StartMatch(MatchConfig config)
        {
            if (config == null || config.halfLengthMinutes <= 0f)
                return;

            Config = config;
            halfSeconds = config.halfLengthMinutes * 60f;
            ResetScoreboard();
            SetState(MatchState.Playing);
            MatchStarted?.Invoke();
        }

        public void TogglePause()
        {
            if (State == MatchState.Playing)
            {
                SetState(MatchState.Paused);
                MatchPaused?.Invoke();
            }
            else if (State == MatchState.Paused)
                SetState(MatchState.Playing);
        }

        public void ResumeSecondHalf()
        {
            if (State == MatchState.HalfTime)
                SetState(MatchState.Playing);
        }

        public void EndMatch()
        {
            if (State == MatchState.Menu)
                return;

            // Full time leaves the result available for the HUD. Returning to the menu
            // clears it here, so read the final score before calling EndMatch.
            Config = null;
            ResetScoreboard();
            SetState(MatchState.Menu);
        }

        private void ResetScoreboard()
        {
            MatchSeconds = 0f;
            HomeScore = 0;
            AwayScore = 0;
        }

        public void RegisterGoal(bool homeTeam)
        {
            if (State != MatchState.Playing)
                return;
            if (homeTeam)
                HomeScore++;
            else
                AwayScore++;
            ScoreChanged?.Invoke(HomeScore, AwayScore);
        }

        private void Update() => AdvanceClock(Time.deltaTime);

        public void AdvanceClock(float elapsedSeconds)
        {
            if (State != MatchState.Playing || elapsedSeconds <= 0f)
                return;

            // A long frame stops at the whistle. On restart, the clock is already
            // at halfSeconds, so the next boundary is full time.
            bool firstHalf = MatchSeconds < halfSeconds;
            float boundary = firstHalf ? halfSeconds : 2f * halfSeconds;
            MatchSeconds = Mathf.Min(MatchSeconds + elapsedSeconds, boundary);
            if (MatchSeconds >= boundary)
                SetState(firstHalf ? MatchState.HalfTime : MatchState.FullTime);
        }

        private void SetState(MatchState next)
        {
            State = next;
            StateChanged?.Invoke(next);
        }
    }
}
