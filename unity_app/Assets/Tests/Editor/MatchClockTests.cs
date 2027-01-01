using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace FC2026.Tests
{
    public sealed class MatchClockTests
    {
        private GameObject host;
        private MatchManager match;

        [SetUp]
        public void SetUp()
        {
            host = new GameObject("Match clock");
            match = host.AddComponent<MatchManager>();
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(host);

        [TestCase(1f)]
        [TestCase(150f)]
        public void ClockStopsAtEachWhistleEvenWhenAFrameRunsLong(float finalFrame)
        {
            var states = new List<MatchState>();
            match.StateChanged += states.Add;
            match.StartMatch(new MatchConfig { halfLengthMinutes = 1f });

            match.AdvanceClock(59f);
            Assert.That(match.State, Is.EqualTo(MatchState.Playing));
            match.AdvanceClock(finalFrame);
            Assert.That(match.State, Is.EqualTo(MatchState.HalfTime));
            match.TogglePause();
            match.AdvanceClock(10f);
            match.RegisterGoal(true);
            Assert.That(match.MatchSeconds, Is.EqualTo(60f));
            Assert.That(match.HomeScore, Is.Zero);

            // Simulate a double tap on Second Half. A duplicate state notification can
            // restart listeners even if the clock itself stays correct.
            match.ResumeSecondHalf();
            match.ResumeSecondHalf();
            match.AdvanceClock(.25f);
            Assert.That(match.State, Is.EqualTo(MatchState.Playing));
            Assert.That(match.MatchSeconds, Is.EqualTo(60.25f));
            match.RegisterGoal(false);
            match.AdvanceClock(58.75f);
            match.AdvanceClock(finalFrame);
            match.ResumeSecondHalf();
            match.TogglePause();
            match.RegisterGoal(false);
            match.AdvanceClock(10f);

            Assert.That(match.MatchSeconds, Is.EqualTo(120f));
            Assert.That(match.AwayScore, Is.EqualTo(1));
            Assert.That(states, Is.EqualTo(new[]
            {
                MatchState.Playing, MatchState.HalfTime, MatchState.Playing, MatchState.FullTime
            }));
        }

        [Test]
        public void PauseFreezesTheClockAndScoreUntilPlayResumes()
        {
            int starts = 0;
            int pauses = 0;
            var scores = new List<(int home, int away)>();
            match.MatchStarted += () => starts++;
            match.MatchPaused += () => pauses++;
            match.ScoreChanged += (home, away) => scores.Add((home, away));

            match.StartMatch(new MatchConfig());
            match.AdvanceClock(179f);
            match.RegisterGoal(true);
            match.TogglePause();
            match.ResumeSecondHalf();
            match.AdvanceClock(30f);
            match.RegisterGoal(false);
            Assert.That(match.State, Is.EqualTo(MatchState.Paused));
            Assert.That(match.MatchSeconds, Is.EqualTo(179f));

            match.TogglePause();
            match.AdvanceClock(1f);
            Assert.That(match.State, Is.EqualTo(MatchState.HalfTime));
            match.ResumeSecondHalf();
            match.TogglePause();
            match.AdvanceClock(30f);
            match.TogglePause();
            match.RegisterGoal(false);
            match.AdvanceClock(1f);

            Assert.That(match.MatchSeconds, Is.EqualTo(181f));
            Assert.That(starts, Is.EqualTo(1));
            Assert.That(pauses, Is.EqualTo(2));
            Assert.That(scores, Is.EqualTo(new[] { (1, 0), (1, 1) }));
        }

        [TestCase(MatchState.Playing)]
        [TestCase(MatchState.Paused)]
        [TestCase(MatchState.HalfTime)]
        [TestCase(MatchState.FullTime)]
        public void ExitReturnsToMenuOnceAndAllowsAFreshKickoff(MatchState exitFrom)
        {
            match.StartMatch(new MatchConfig { halfLengthMinutes = 1f });
            match.RegisterGoal(true);
            match.AdvanceClock(1f);
            if (exitFrom == MatchState.Paused)
                match.TogglePause();
            if (exitFrom == MatchState.HalfTime || exitFrom == MatchState.FullTime)
                match.AdvanceClock(59f);
            if (exitFrom == MatchState.FullTime)
            {
                match.ResumeSecondHalf();
                match.AdvanceClock(60f);
            }
            Assert.That(match.State, Is.EqualTo(exitFrom));

            var states = new List<MatchState>();
            match.StateChanged += states.Add;
            match.EndMatch();
            match.EndMatch();
            match.TogglePause();
            match.ResumeSecondHalf();
            match.AdvanceClock(10f);
            Assert.That(states, Is.EqualTo(new[] { MatchState.Menu }));
            Assert.That(match.Config, Is.Null);
            Assert.That(match.MatchSeconds, Is.Zero);
            Assert.That(match.HomeScore, Is.Zero);

            match.StartMatch(new MatchConfig { halfLengthMinutes = .5f });
            match.AdvanceClock(30f);
            Assert.That(match.State, Is.EqualTo(MatchState.HalfTime));
        }
    }
}
