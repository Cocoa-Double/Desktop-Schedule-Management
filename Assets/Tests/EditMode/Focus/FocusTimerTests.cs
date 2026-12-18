using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Focus;
using DesktopSchedule.Tests.Common;
using NUnit.Framework;

namespace DesktopSchedule.Tests.Focus
{
    public class FocusTimerTests
    {
        #region Constants

        private static readonly DateTime BaseTime = new DateTime(2026, 12, 18, 9, 0, 0);

        #endregion

        #region Private Helpers

        private static FocusTimer Create(out FakeClock clock, bool autoBreak = true, bool autoFocus = false, int longEvery = 4)
        {
            clock = new FakeClock(BaseTime);
            FocusSettings settings = new FocusSettings();
            settings.FocusMinutes = 25;
            settings.ShortBreakMinutes = 5;
            settings.LongBreakMinutes = 15;
            settings.LongBreakEvery = longEvery;
            settings.AutoStartBreak = autoBreak;
            settings.AutoStartFocus = autoFocus;
            return new FocusTimer(clock, settings);
        }

        //== 지금 단계를 끝까지 보낸다
        private static void RunOut(FocusTimer timer, FakeClock clock)
        {
            clock.Advance(timer.Remaining);
            Assert.IsTrue(timer.Tick());
        }

        #endregion

        #region Basic

        [Test]
        public void Start_SetsRemainingAndProgress()
        {
            FocusTimer timer = Create(out FakeClock clock);
            timer.Start(FocusPhase.Focus);

            Assert.AreEqual(FocusPhase.Focus, timer.Phase);
            Assert.AreEqual(TimeSpan.FromMinutes(25), timer.Remaining);

            clock.Advance(TimeSpan.FromMinutes(5));
            Assert.AreEqual(TimeSpan.FromMinutes(20), timer.Remaining);
            Assert.AreEqual(0.2f, timer.Progress, 0.001f);
            Assert.IsFalse(timer.Tick());
        }

        [Test]
        public void FocusComplete_AutoStartsShortBreak_CountsToday()
        {
            FocusTimer timer = Create(out FakeClock clock);
            List<string> log = new List<string>();
            timer.PhaseStarted += phase => log.Add("start " + phase);
            timer.PhaseFinished += (phase, done) => log.Add("finish " + phase + " " + done);

            timer.Start(FocusPhase.Focus);
            RunOut(timer, clock);

            Assert.AreEqual(FocusPhase.ShortBreak, timer.Phase);
            Assert.AreEqual(1, timer.CompletedToday);
            CollectionAssert.AreEqual(new[] { "start Focus", "finish Focus True", "start ShortBreak" }, log);
        }

        [Test]
        public void BreakComplete_WithoutAutoFocus_WaitsWithFocusNext()
        {
            FocusTimer timer = Create(out FakeClock clock);
            timer.Start(FocusPhase.Focus);
            RunOut(timer, clock);
            RunOut(timer, clock);

            Assert.AreEqual(FocusPhase.Idle, timer.Phase);
            Assert.AreEqual(FocusPhase.Focus, timer.NextPhase);

            timer.StartNext();
            Assert.AreEqual(FocusPhase.Focus, timer.Phase);
        }

        [Test]
        public void WithoutAutoBreak_FocusCompleteWaits()
        {
            FocusTimer timer = Create(out FakeClock clock, autoBreak: false);
            timer.Start(FocusPhase.Focus);
            RunOut(timer, clock);

            Assert.AreEqual(FocusPhase.Idle, timer.Phase);
            Assert.AreEqual(FocusPhase.ShortBreak, timer.NextPhase);
        }

        #endregion

        #region Long Break

        [Test]
        public void EveryNthFocus_GoesToLongBreak_ThenStreakResets()
        {
            FocusTimer timer = Create(out FakeClock clock, autoFocus: true, longEvery: 2);
            timer.Start(FocusPhase.Focus);

            RunOut(timer, clock);
            Assert.AreEqual(FocusPhase.ShortBreak, timer.Phase);
            RunOut(timer, clock);
            Assert.AreEqual(FocusPhase.Focus, timer.Phase);
            Assert.AreEqual(FocusPhase.LongBreak, timer.NextPhase);
            RunOut(timer, clock);
            Assert.AreEqual(FocusPhase.LongBreak, timer.Phase);
            Assert.AreEqual(TimeSpan.FromMinutes(15), timer.Remaining);
            RunOut(timer, clock);
            RunOut(timer, clock);
            Assert.AreEqual(FocusPhase.ShortBreak, timer.Phase);
        }

        [Test]
        public void LongBreakEveryZero_NeverLongBreak()
        {
            FocusTimer timer = Create(out FakeClock clock, autoFocus: true, longEvery: 0);
            timer.Start(FocusPhase.Focus);

            for (int i = 0; i < 6; i++)
            {
                RunOut(timer, clock);
                Assert.AreNotEqual(FocusPhase.LongBreak, timer.Phase);
            }
        }

        #endregion

        #region Pause / Skip / Stop

        [Test]
        public void Pause_FreezesRemaining_ResumeContinues()
        {
            FocusTimer timer = Create(out FakeClock clock);
            timer.Start(FocusPhase.Focus);
            clock.Advance(TimeSpan.FromMinutes(10));
            timer.Pause();

            clock.Advance(TimeSpan.FromHours(1));
            Assert.IsTrue(timer.IsPaused);
            Assert.AreEqual(TimeSpan.FromMinutes(15), timer.Remaining);
            Assert.IsFalse(timer.Tick());

            timer.Resume();
            clock.Advance(TimeSpan.FromMinutes(15));
            Assert.IsTrue(timer.Tick());
        }

        [Test]
        public void SkipFocus_GoesToBreak_WithoutCounting()
        {
            FocusTimer timer = Create(out _);
            bool? completed = null;
            timer.PhaseFinished += (phase, done) => completed = done;

            timer.Start(FocusPhase.Focus);
            timer.Skip();

            Assert.AreEqual(false, completed);
            Assert.AreEqual(0, timer.CompletedToday);
            Assert.AreEqual(FocusPhase.ShortBreak, timer.Phase);
        }

        [Test]
        public void Stop_GoesIdle_NextIsFocus_NoFinishEvent()
        {
            FocusTimer timer = Create(out _);
            int finished = 0;
            timer.PhaseFinished += (phase, done) => finished++;

            timer.Start(FocusPhase.ShortBreak);
            timer.Stop();

            Assert.AreEqual(FocusPhase.Idle, timer.Phase);
            Assert.AreEqual(FocusPhase.Focus, timer.NextPhase);
            Assert.AreEqual(TimeSpan.Zero, timer.Remaining);
            Assert.AreEqual(0, finished);
        }

        #endregion

        #region Clock

        [Test]
        public void LongSleep_FinishesOnce_NextStartsFromNow()
        {
            FocusTimer timer = Create(out FakeClock clock);
            timer.Start(FocusPhase.Focus);

            clock.Advance(TimeSpan.FromHours(3));
            Assert.IsTrue(timer.Tick());

            Assert.AreEqual(FocusPhase.ShortBreak, timer.Phase);
            Assert.AreEqual(TimeSpan.FromMinutes(5), timer.Remaining);
            Assert.AreEqual(1, timer.CompletedToday);
        }

        [Test]
        public void CompletedToday_ResetsOnNewDay()
        {
            FocusTimer timer = Create(out FakeClock clock);
            timer.Start(FocusPhase.Focus);
            RunOut(timer, clock);
            Assert.AreEqual(1, timer.CompletedToday);

            clock.Advance(TimeSpan.FromDays(1));
            Assert.AreEqual(0, timer.CompletedToday);
        }

        [Test]
        public void Settings_AreClamped()
        {
            FocusSettings settings = new FocusSettings();
            settings.FocusMinutes = 0;
            settings.ShortBreakMinutes = 999;
            settings.LongBreakEvery = -3;

            FocusTimer timer = new FocusTimer(new FakeClock(BaseTime), settings);

            Assert.AreEqual(FocusSettings.MinMinutes, timer.Settings.FocusMinutes);
            Assert.AreEqual(FocusSettings.MaxMinutes, timer.Settings.ShortBreakMinutes);
            Assert.AreEqual(0, timer.Settings.LongBreakEvery);
            Assert.AreEqual(0, settings.FocusMinutes);
        }

        #endregion

        #region FocusText

        [TestCase(0, "00:00")]
        [TestCase(59.4, "01:00")]
        [TestCase(1499, "24:59")]
        [TestCase(3723, "1:02:03")]
        [TestCase(-5, "00:00")]
        public void FormatRemaining_RoundsUp(double seconds, string expected)
        {
            Assert.AreEqual(expected, FocusText.FormatRemaining(TimeSpan.FromSeconds(seconds)));
        }

        [Test]
        public void GetPhaseLabel_AllPhases()
        {
            Assert.AreEqual("집중", FocusText.GetPhaseLabel(FocusPhase.Focus));
            Assert.AreEqual("짧은 휴식", FocusText.GetPhaseLabel(FocusPhase.ShortBreak));
            Assert.AreEqual("긴 휴식", FocusText.GetPhaseLabel(FocusPhase.LongBreak));
            Assert.AreEqual("대기", FocusText.GetPhaseLabel(FocusPhase.Idle));
        }

        #endregion
    }
}
