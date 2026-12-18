// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("小歇 XiaoXie")]
[assembly: AssemblyDescription("轻量 Windows 健康节奏提醒：远眺、起身活动、喝水与睡前收尾")]
[assembly: AssemblyCompany("XiaoXie")]
[assembly: AssemblyProduct("小歇 XiaoXie")]
[assembly: AssemblyCopyright("Copyright (c) 2026 XiaoXie contributors. Licensed under GPL-3.0-only.")]
[assembly: AssemblyVersion("1.3.0.0")]
[assembly: AssemblyFileVersion("1.3.0.0")]

namespace XiaoXie
{
    internal static class StartupManager
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "XiaoXie";

        public static void SetEnabled(bool enabled)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey, true) ?? Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (key == null) return;
                    if (enabled)
                    {
                        string command = "\"" + Application.ExecutablePath + "\" --minimized";
                        key.SetValue(ValueName, command, RegistryValueKind.String);
                    }
                    else
                    {
                        key.DeleteValue(ValueName, false);
                    }
                }
            }
            catch
            {
                // Startup registration is optional; the reminder itself continues to work.
            }
        }
    }

    internal static class Program
    {
        private const string MutexName = "Local\\XiaoXie.HealthReminder.SingleInstance";
        private const string ShowEventName = "Local\\XiaoXie.ShowMain";
        private const string ExitEventName = "Local\\XiaoXie.Exit";

        [STAThread]
        private static int Main(string[] args)
        {
            if (args.Length > 0 && String.Equals(args[0], "--self-test", StringComparison.OrdinalIgnoreCase))
            {
                string report = args.Length > 1 ? args[1] : Path.Combine(Path.GetTempPath(), "xiaoxie-self-test.txt");
                bool passed = SelfTests.Run(report);
                return passed ? 0 : 1;
            }

            bool createdNew;
            using (Mutex mutex = new Mutex(true, MutexName, out createdNew))
            {
                if (!createdNew)
                {
                    SignalExistingInstance();
                    return 0;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                using (EventWaitHandle showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName))
                using (EventWaitHandle exitEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ExitEventName))
                {
                    MainForm form = new MainForm();
                    form.AttachShowEvents(showEvent, exitEvent);
                    bool minimized = false;
                    for (int i = 0; i < args.Length; i++)
                    {
                        if (String.Equals(args[i], "--minimized", StringComparison.OrdinalIgnoreCase)) minimized = true;
                    }
                    if (minimized) Application.Run(new TrayApplicationContext(form));
                    else Application.Run(form);
                }
                GC.KeepAlive(mutex);
            }
            return 0;
        }

        private static void SignalExistingInstance()
        {
            for (int attempt = 0; attempt < 6; attempt++)
            {
                try
                {
                    using (EventWaitHandle show = EventWaitHandle.OpenExisting(ShowEventName))
                    {
                        show.Set();
                        return;
                    }
                }
                catch
                {
                    Thread.Sleep(80);
                }
            }
        }
    }

    internal static class SelfTests
    {
        public static bool Run(string reportPath)
        {
            List<string> log = new List<string>();
            bool ok = true;
            string oldDir = Environment.GetEnvironmentVariable("XIAOXIE_DATA_DIR");
            string tempDir = Path.Combine(Path.GetTempPath(), "XiaoXieSelfTest-" + Guid.NewGuid().ToString("N"));
            try
            {
                Environment.SetEnvironmentVariable("XIAOXIE_DATA_DIR", tempDir);
                AppSettings defaults = AppSettings.CreateDefault();
                Check(log, ref ok, "defaults", defaults.EyeMinutes == 20 && defaults.BedHour == 23 && defaults.AutoYieldEnabled && defaults.PreAlertEnabled);
                Check(log, ref ok, "notification yield states",
                    NotificationStateProbe.IsBlockingState(2) &&
                    NotificationStateProbe.IsBlockingState(3) &&
                    NotificationStateProbe.IsBlockingState(4) &&
                    !NotificationStateProbe.IsBlockingState(5));
                Check(log, ref ok, "reminder fade settings",
                    Math.Abs(ReminderForm.AutoDismissSeconds - 5.0) < 0.001 &&
                    Math.Abs(ReminderForm.CardOpacity - 0.94) < 0.001);

                List<CuratedVideo> videos = VideosView.CreateCatalog();
                HashSet<string> videoIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                bool videoFieldsOk = videos.Count == 6;
                bool videoTopicsOk = false;
                for (int i = 0; i < videos.Count; i++)
                {
                    CuratedVideo v = videos[i];
                    if (String.IsNullOrWhiteSpace(v.Title) || String.IsNullOrWhiteSpace(v.Creator) || String.IsNullOrWhiteSpace(v.Url) ||
                        !v.Url.StartsWith("https://www.bilibili.com/video/BV", StringComparison.Ordinal)) videoFieldsOk = false;
                    videoIds.Add(v.Url);
                    if ((v.Topics & VideoTopic.Baduanjin) != 0) videoTopicsOk = true;
                }
                Check(log, ref ok, "video catalog fields", videoFieldsOk && videoIds.Count == 6);
                Check(log, ref ok, "video catalog topics", videoTopicsOk &&
                    (videos[4].Topics & VideoTopic.Quick) != 0 &&
                    (videos[3].Topics & VideoTopic.Shoulder) != 0);

                ScreenSettings screen = ScreenSettings.CreateDefault();
                screen.NightIntensity = 999;
                screen.Sanitize();
                Check(log, ref ok, "screen settings clamp", screen.NightIntensity == 60 && !screen.NightModeEnabled);
                screen.NightModeEnabled = true;
                screen.NightIntensity = 48;
                ScreenSettingsStore.Save(screen);
                ScreenSettings loadedScreen = ScreenSettingsStore.Load();
                Check(log, ref ok, "screen settings roundtrip", loadedScreen.NightModeEnabled && loadedScreen.NightIntensity == 48);
                Check(log, ref ok, "brightness percent mapping",
                    BrightnessController.MapPercent(0, 100, 84) == 84 &&
                    BrightnessController.MapPercent(20, 80, 50) == 50 &&
                    BrightnessController.MapPercent(0, 100, 150) == 100 &&
                    BrightnessController.MapPercent(0, 100, 0) == 0);
                Check(log, ref ok, "night overlay opacity mapping",
                    Math.Abs(NightOverlayManager.ComputeOpacity(10) - 0.062) < 0.0001 &&
                    Math.Abs(NightOverlayManager.ComputeOpacity(35) - 0.117) < 0.0001 &&
                    Math.Abs(NightOverlayManager.ComputeOpacity(60) - 0.172) < 0.0001 &&
                    Math.Abs(NightOverlayManager.ComputeOpacity(999) - 0.172) < 0.0001);

                AppSettings s = AppSettings.CreateDefault();
                DateTime bed2330 = new DateTime(2026, 12, 16, 23, 30, 0);
                Check(log, ref ok, "bedtime before target", ScheduleLogic.CurrentTargetBed(new DateTime(2026, 12, 16, 23, 0, 0), s) == bed2330);
                Check(log, ref ok, "bedtime after midnight", ScheduleLogic.CurrentTargetBed(new DateTime(2026, 12, 17, 3, 0, 0), s) == bed2330);
                Check(log, ref ok, "wake boundary", ScheduleLogic.CurrentTargetBed(new DateTime(2026, 12, 17, 7, 30, 0), s) == new DateTime(2026, 12, 17, 23, 30, 0));
                Check(log, ref ok, "night window", ScheduleLogic.IsNightWindow(new DateTime(2026, 12, 17, 3, 0, 0), s));
                Check(log, ref ok, "wake after target", ScheduleLogic.WakeAfter(bed2330, s) == new DateTime(2026, 12, 17, 7, 30, 0));

                AppSettings afterMidnight = AppSettings.CreateDefault();
                afterMidnight.BedHour = 0;
                afterMidnight.BedMinute = 30;
                DateTime next0030 = new DateTime(2026, 12, 17, 0, 30, 0);
                Check(log, ref ok, "after-midnight target at noon", ScheduleLogic.CurrentTargetBed(new DateTime(2026, 12, 16, 12, 0, 0), afterMidnight) == next0030);
                Check(log, ref ok, "after-midnight target late", ScheduleLogic.CurrentTargetBed(new DateTime(2026, 12, 17, 1, 0, 0), afterMidnight) == next0030);
                Check(log, ref ok, "after-midnight wake", ScheduleLogic.WakeAfter(next0030, afterMidnight) == new DateTime(2026, 12, 17, 7, 30, 0));

                AppSettings custom = AppSettings.CreateDefault();
                custom.EyeEnabled = false;
                custom.MoveMinutes = 55;
                custom.WaterMinutes = 75;
                custom.SleepEnabled = true;
                custom.BedHour = 0;
                custom.BedMinute = 45;
                custom.WakeHour = 8;
                custom.WakeMinute = 15;
                custom.WindDownMinutes = 45;
                custom.OverdueMinutes = 10;
                custom.SoundEnabled = false;
                custom.StartWithWindows = true;
                custom.AutoYieldEnabled = false;
                custom.PreAlertEnabled = false;
                RuntimeState st = RuntimeState.CreateEmpty();
                DateTime stamp = new DateTime(2026, 12, 16, 21, 15, 0);
                st.NextMove = stamp.AddMinutes(30);
                st.DoneEye = 3;
                st.DoneMove = 2;
                st.DoneWater = 4;
                StateStore.Save(custom, st);
                AppSettings loaded = AppSettings.CreateDefault();
                RuntimeState loadedState = RuntimeState.CreateEmpty();
                StateStore.Load(loaded, loadedState);
                Check(log, ref ok, "settings file roundtrip",
                    !loaded.EyeEnabled && loaded.MoveMinutes == 55 && loaded.BedHour == 0 && loaded.BedMinute == 45 &&
                    loaded.WakeHour == 8 && loaded.WindDownMinutes == 45 && loaded.OverdueMinutes == 10 &&
                    !loaded.SoundEnabled && loaded.StartWithWindows && !loaded.AutoYieldEnabled && !loaded.PreAlertEnabled &&
                    loadedState.DoneMove == 2 && loadedState.NextMove == stamp.AddMinutes(30));

                DateTime t0 = new DateTime(2026, 12, 16, 10, 0, 0);
                HealthEngine engine = new HealthEngine(AppSettings.CreateDefault(), RuntimeState.CreateEmpty(), t0);
                DashboardState initial = engine.GetDashboard(t0);
                Check(log, ref ok, "next reminder is eye break", initial.NextKind.HasValue && initial.NextKind.Value == ReminderKind.Eye && initial.NextTimeText == "20:00");
                Check(log, ref ok, "before pre-alert no trigger", engine.Tick(t0.AddMinutes(19).AddSeconds(29), TimeSpan.Zero).Count == 0);
                List<ReminderRequest> preAlert = engine.Tick(t0.AddMinutes(19).AddSeconds(30), TimeSpan.Zero);
                Check(log, ref ok, "pre-alert thirty seconds before due",
                    preAlert.Count == 1 && preAlert[0].IsPreAlert && preAlert[0].Kind == ReminderKind.Eye &&
                    preAlert[0].Title.Contains("30") && engine.State.NextEye == t0.AddMinutes(20));
                Check(log, ref ok, "pre-alert appears once", engine.Tick(t0.AddMinutes(19).AddSeconds(31), TimeSpan.Zero).Count == 0);
                List<ReminderRequest> eyeDue = engine.Tick(t0.AddMinutes(20), TimeSpan.Zero);
                Check(log, ref ok, "eye due", eyeDue.Count == 1 && eyeDue[0].Kind == ReminderKind.Eye);
                engine.HandleOutcome(eyeDue[0], ReminderOutcome.Completed, eyeDue[0].SnoozeMinutes, t0.AddMinutes(20).AddSeconds(5));
                Check(log, ref ok, "eye completion counted", engine.State.DoneEye == 1 && engine.State.NextEye == t0.AddMinutes(40).AddSeconds(5));
                engine.Tick(t0.AddMinutes(26), TimeSpan.FromMinutes(6));
                Check(log, ref ok, "idle marks away", engine.IsAway);
                List<ReminderRequest> afterReturn = engine.Tick(t0.AddMinutes(26).AddSeconds(1), TimeSpan.Zero);
                Check(log, ref ok, "return resets timers", afterReturn.Count == 0 && !engine.IsAway && engine.State.NextEye == t0.AddMinutes(46).AddSeconds(1));

                AppSettings moveOnly = AppSettings.CreateDefault();
                moveOnly.EyeEnabled = false;
                moveOnly.WaterEnabled = false;
                moveOnly.SleepEnabled = false;
                DateTime m0 = new DateTime(2026, 12, 16, 12, 0, 0);
                HealthEngine moveEngine = new HealthEngine(moveOnly, RuntimeState.CreateEmpty(), m0);
                List<ReminderRequest> moveDue = moveEngine.Tick(m0.AddMinutes(45), TimeSpan.Zero);
                Check(log, ref ok, "move due", moveDue.Count == 1 && moveDue[0].Kind == ReminderKind.Move);
                moveEngine.HandleOutcome(moveDue[0], ReminderOutcome.Completed, moveDue[0].SnoozeMinutes, m0.AddMinutes(48));
                Check(log, ref ok, "move completion resets cycle", moveEngine.State.DoneMove == 1 && moveEngine.State.NextMove == m0.AddMinutes(93) && moveEngine.State.NextEye == m0.AddMinutes(68));

                AppSettings noPreAlert = AppSettings.CreateDefault();
                noPreAlert.PreAlertEnabled = false;
                noPreAlert.SleepEnabled = false;
                HealthEngine noPreEngine = new HealthEngine(noPreAlert, RuntimeState.CreateEmpty(), t0);
                Check(log, ref ok, "pre-alert can be disabled", noPreEngine.Tick(t0.AddMinutes(19).AddSeconds(59), TimeSpan.Zero).Count == 0);

                AppSettings merged = AppSettings.CreateDefault();
                merged.EyeMinutes = 30;
                merged.MoveMinutes = 60;
                merged.WaterMinutes = 60;
                merged.SleepEnabled = false;
                RuntimeState mergeState = RuntimeState.CreateEmpty();
                HealthEngine mergeEngine = new HealthEngine(merged, mergeState, t0);
                List<ReminderRequest> mergedDue = mergeEngine.Tick(t0.AddMinutes(60), TimeSpan.Zero);
                Check(log, ref ok, "coincident reminders merge to move",
                    mergedDue.Count == 1 && mergedDue[0].Kind == ReminderKind.Move &&
                    mergedDue[0].IncludedKinds.Contains(ReminderKind.Eye) &&
                    mergedDue[0].IncludedKinds.Contains(ReminderKind.Move) &&
                    mergedDue[0].IncludedKinds.Contains(ReminderKind.Water));
                mergeEngine.HandleOutcome(mergedDue[0], ReminderOutcome.Completed, mergedDue[0].SnoozeMinutes, t0.AddMinutes(63));
                Check(log, ref ok, "move completion covers eye and water",
                    mergeEngine.State.DoneEye == 1 && mergeEngine.State.DoneMove == 1 && mergeEngine.State.DoneWater == 1 &&
                    mergeEngine.State.NextEye == t0.AddMinutes(93) &&
                    mergeEngine.State.NextMove == t0.AddMinutes(123) &&
                    mergeEngine.State.NextWater == t0.AddMinutes(123));

                AppSettings eyeWater = AppSettings.CreateDefault();
                eyeWater.EyeMinutes = 30;
                eyeWater.MoveEnabled = false;
                eyeWater.WaterMinutes = 30;
                eyeWater.SleepEnabled = false;
                HealthEngine eyeWaterEngine = new HealthEngine(eyeWater, RuntimeState.CreateEmpty(), t0);
                List<ReminderRequest> eyeWaterDue = eyeWaterEngine.Tick(t0.AddMinutes(30), TimeSpan.Zero);
                Check(log, ref ok, "eye and water merge under eye",
                    eyeWaterDue.Count == 1 && eyeWaterDue[0].Kind == ReminderKind.Eye &&
                    eyeWaterDue[0].IncludedKinds.Contains(ReminderKind.Water));
                eyeWaterEngine.HandleOutcome(eyeWaterDue[0], ReminderOutcome.Completed, eyeWaterDue[0].SnoozeMinutes, t0.AddMinutes(32));
                Check(log, ref ok, "eye and water completion counted together",
                    eyeWaterEngine.State.DoneEye == 1 && eyeWaterEngine.State.DoneWater == 1 &&
                    eyeWaterEngine.State.NextEye == t0.AddMinutes(62) && eyeWaterEngine.State.NextWater == t0.AddMinutes(62));

                AppSettings snoozeMerge = AppSettings.CreateDefault();
                snoozeMerge.EyeMinutes = 30;
                snoozeMerge.MoveMinutes = 60;
                snoozeMerge.WaterMinutes = 60;
                snoozeMerge.SleepEnabled = false;
                snoozeMerge.PreAlertEnabled = false;
                HealthEngine snoozeEngine = new HealthEngine(snoozeMerge, RuntimeState.CreateEmpty(), t0);
                List<ReminderRequest> snoozeDue = snoozeEngine.Tick(t0.AddMinutes(60), TimeSpan.Zero);
                snoozeEngine.HandleOutcome(snoozeDue[0], ReminderOutcome.Snoozed, 5, t0.AddMinutes(65));
                Check(log, ref ok, "merged snooze postpones whole group",
                    snoozeEngine.State.NextEye == t0.AddMinutes(70) &&
                    snoozeEngine.State.NextMove == t0.AddMinutes(70) &&
                    snoozeEngine.State.NextWater == t0.AddMinutes(70));
                List<ReminderRequest> snoozeAgain = snoozeEngine.Tick(t0.AddMinutes(70), TimeSpan.Zero);
                Check(log, ref ok, "merged group returns once", snoozeAgain.Count == 1 && snoozeAgain[0].Kind == ReminderKind.Move);

                AppSettings yielded = AppSettings.CreateDefault();
                yielded.EyeMinutes = 30;
                yielded.MoveMinutes = 60;
                yielded.WaterMinutes = 60;
                yielded.SleepEnabled = false;
                HealthEngine yieldEngine = new HealthEngine(yielded, RuntimeState.CreateEmpty(), t0);
                List<ReminderRequest> whileYielded = yieldEngine.Tick(t0.AddMinutes(60), TimeSpan.Zero, true);
                Check(log, ref ok, "fullscreen yield holds work reminders",
                    whileYielded.Count == 0 && yieldEngine.State.NextEye == t0.AddMinutes(30));
                List<ReminderRequest> afterYield = yieldEngine.Tick(t0.AddMinutes(61), TimeSpan.Zero, false);
                Check(log, ref ok, "yielded reminders merge when focus returns",
                    afterYield.Count == 1 && afterYield[0].Kind == ReminderKind.Move &&
                    afterYield[0].IncludedKinds.Count == 3);

                AppSettings sleepOnly = AppSettings.CreateDefault();
                sleepOnly.EyeEnabled = false;
                sleepOnly.MoveEnabled = false;
                sleepOnly.WaterEnabled = false;
                DateTime e0 = new DateTime(2026, 12, 16, 22, 59, 0);
                HealthEngine sleepEngine = new HealthEngine(sleepOnly, RuntimeState.CreateEmpty(), e0);
                List<ReminderRequest> wind = sleepEngine.Tick(new DateTime(2026, 12, 16, 23, 0, 0), TimeSpan.Zero);
                Check(log, ref ok, "wind-down due", wind.Count == 1 && wind[0].Kind == ReminderKind.WindDown);
                sleepEngine.HandleOutcome(wind[0], ReminderOutcome.Snoozed, 10, new DateTime(2026, 12, 16, 23, 0, 0));
                Check(log, ref ok, "wind-down snooze", sleepEngine.State.NextWindDown == new DateTime(2026, 12, 16, 23, 10, 0));
                wind = sleepEngine.Tick(new DateTime(2026, 12, 16, 23, 10, 0), TimeSpan.Zero);
                Check(log, ref ok, "wind-down repeat", wind.Count == 1 && wind[0].Kind == ReminderKind.WindDown);
                sleepEngine.HandleOutcome(wind[0], ReminderOutcome.Completed, 10, new DateTime(2026, 12, 16, 23, 10, 0));
                List<ReminderRequest> bed = sleepEngine.Tick(new DateTime(2026, 12, 16, 23, 30, 0), TimeSpan.Zero);
                Check(log, ref ok, "bedtime due", bed.Count == 1 && bed[0].Kind == ReminderKind.Bedtime);
                sleepEngine.HandleOutcome(bed[0], ReminderOutcome.Snoozed, 10, new DateTime(2026, 12, 16, 23, 30, 0));
                List<ReminderRequest> over = sleepEngine.Tick(new DateTime(2026, 12, 16, 23, 40, 0), TimeSpan.Zero);
                Check(log, ref ok, "overdue due", over.Count == 1 && over[0].Kind == ReminderKind.Overdue && over[0].OverdueMinutes == 10);
                sleepEngine.HandleOutcome(over[0], ReminderOutcome.Completed, 10, new DateTime(2026, 12, 16, 23, 40, 0));
                Check(log, ref ok, "tonight quiet until wake", sleepEngine.State.QuietUntil == new DateTime(2026, 12, 17, 7, 30, 0));
                Check(log, ref ok, "quiet night suppresses", sleepEngine.Tick(new DateTime(2026, 12, 16, 23, 50, 0), TimeSpan.Zero).Count == 0);
                Check(log, ref ok, "wake restores next cycle", sleepEngine.Tick(new DateTime(2026, 12, 17, 7, 30, 0), TimeSpan.Zero).Count == 0 && sleepEngine.State.NextSleepPrompt == new DateTime(2026, 12, 17, 23, 30, 0));

                DateTime p0 = new DateTime(2026, 12, 16, 15, 0, 0);
                HealthEngine pauseEngine = new HealthEngine(AppSettings.CreateDefault(), RuntimeState.CreateEmpty(), p0);
                pauseEngine.PauseFor(p0, 30);
                Check(log, ref ok, "pause suppresses", pauseEngine.Tick(p0.AddMinutes(25), TimeSpan.Zero).Count == 0);
                Check(log, ref ok, "pause expiry resets", pauseEngine.Tick(p0.AddMinutes(30), TimeSpan.Zero).Count == 0 && pauseEngine.State.NextEye == p0.AddMinutes(50));
            }
            catch (Exception ex)
            {
                ok = false;
                log.Add("FAIL exception: " + ex);
            }
            finally
            {
                Environment.SetEnvironmentVariable("XIAOXIE_DATA_DIR", oldDir);
                try
                {
                    if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
                }
                catch
                {
                }
            }
            log.Insert(0, ok ? "XiaoXie self-test: PASS" : "XiaoXie self-test: FAIL");
            try
            {
                string parent = Path.GetDirectoryName(reportPath);
                if (!String.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);
                File.WriteAllLines(reportPath, log.ToArray(), new UTF8Encoding(false));
            }
            catch
            {
            }
            return ok;
        }

        private static void Check(List<string> log, ref bool ok, string name, bool condition)
        {
            if (!condition) ok = false;
            log.Add((condition ? "PASS " : "FAIL ") + name);
        }
    }
}
