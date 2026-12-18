// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;

namespace XiaoXie
{
    internal sealed class AppSettings
    {
        public bool EyeEnabled;
        public int EyeMinutes;
        public bool MoveEnabled;
        public int MoveMinutes;
        public int MoveDurationMinutes;
        public bool WaterEnabled;
        public int WaterMinutes;
        public bool SleepEnabled;
        public int BedHour;
        public int BedMinute;
        public int WakeHour;
        public int WakeMinute;
        public int WindDownMinutes;
        public int OverdueMinutes;
        public int IdleResetMinutes;
        public bool SoundEnabled;
        public bool StartWithWindows;
        public bool AutoYieldEnabled;
        public bool PreAlertEnabled;

        public static AppSettings CreateDefault()
        {
            AppSettings s = new AppSettings();
            s.EyeEnabled = true;
            s.EyeMinutes = 20;
            s.MoveEnabled = true;
            s.MoveMinutes = 45;
            s.MoveDurationMinutes = 3;
            s.WaterEnabled = true;
            s.WaterMinutes = 60;
            s.SleepEnabled = true;
            s.BedHour = 23;
            s.BedMinute = 30;
            s.WakeHour = 7;
            s.WakeMinute = 30;
            s.WindDownMinutes = 30;
            s.OverdueMinutes = 15;
            s.IdleResetMinutes = 5;
            s.SoundEnabled = true;
            s.StartWithWindows = false;
            s.AutoYieldEnabled = true;
            s.PreAlertEnabled = true;
            return s;
        }

        public AppSettings Clone()
        {
            AppSettings s = new AppSettings();
            s.EyeEnabled = EyeEnabled;
            s.EyeMinutes = EyeMinutes;
            s.MoveEnabled = MoveEnabled;
            s.MoveMinutes = MoveMinutes;
            s.MoveDurationMinutes = MoveDurationMinutes;
            s.WaterEnabled = WaterEnabled;
            s.WaterMinutes = WaterMinutes;
            s.SleepEnabled = SleepEnabled;
            s.BedHour = BedHour;
            s.BedMinute = BedMinute;
            s.WakeHour = WakeHour;
            s.WakeMinute = WakeMinute;
            s.WindDownMinutes = WindDownMinutes;
            s.OverdueMinutes = OverdueMinutes;
            s.IdleResetMinutes = IdleResetMinutes;
            s.SoundEnabled = SoundEnabled;
            s.StartWithWindows = StartWithWindows;
            s.AutoYieldEnabled = AutoYieldEnabled;
            s.PreAlertEnabled = PreAlertEnabled;
            return s;
        }

        public void Sanitize()
        {
            EyeMinutes = MathUtil.Clamp(EyeMinutes, 5, 120);
            MoveMinutes = MathUtil.Clamp(MoveMinutes, 10, 180);
            MoveDurationMinutes = MathUtil.Clamp(MoveDurationMinutes, 1, 10);
            WaterMinutes = MathUtil.Clamp(WaterMinutes, 15, 240);
            BedHour = MathUtil.Clamp(BedHour, 0, 23);
            BedMinute = MathUtil.Clamp(BedMinute, 0, 59);
            WakeHour = MathUtil.Clamp(WakeHour, 0, 23);
            WakeMinute = MathUtil.Clamp(WakeMinute, 0, 59);
            WindDownMinutes = MathUtil.Clamp(WindDownMinutes, 5, 120);
            OverdueMinutes = MathUtil.Clamp(OverdueMinutes, 5, 60);
            IdleResetMinutes = MathUtil.Clamp(IdleResetMinutes, 1, 60);
        }
    }

    internal static class MathUtil
    {
        public static int Clamp(int value, int min, int max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        public static double Clamp(double value, double min, double max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
    }

    internal sealed class RuntimeState
    {
        public DateTime PausedUntil;
        public DateTime QuietUntil;
        public DateTime NextEye;
        public DateTime NextMove;
        public DateTime NextWater;
        public DateTime NextWindDown;
        public DateTime NextSleepPrompt;
        public string SleepCycleKey;
        public string StatsDay;
        public int DoneEye;
        public int DoneMove;
        public int DoneWater;

        public static RuntimeState CreateEmpty()
        {
            RuntimeState s = new RuntimeState();
            s.PausedUntil = DateTime.MinValue;
            s.QuietUntil = DateTime.MinValue;
            s.NextEye = DateTime.MinValue;
            s.NextMove = DateTime.MinValue;
            s.NextWater = DateTime.MinValue;
            s.NextWindDown = DateTime.MinValue;
            s.NextSleepPrompt = DateTime.MinValue;
            s.SleepCycleKey = "";
            s.StatsDay = "";
            return s;
        }
    }

    internal static class StateStore
    {
        public static string DataDirectory
        {
            get
            {
                string overrideDir = Environment.GetEnvironmentVariable("XIAOXIE_DATA_DIR");
                if (!String.IsNullOrWhiteSpace(overrideDir)) return overrideDir;
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "XiaoXie");
            }
        }

        public static string SettingsPath
        {
            get { return Path.Combine(DataDirectory, "settings.ini"); }
        }

        public static void Load(AppSettings settings, RuntimeState state)
        {
            settings.EyeEnabled = true;
            settings.EyeMinutes = 20;
            settings.MoveEnabled = true;
            settings.MoveMinutes = 45;
            settings.MoveDurationMinutes = 3;
            settings.WaterEnabled = true;
            settings.WaterMinutes = 60;
            settings.SleepEnabled = true;
            settings.BedHour = 23;
            settings.BedMinute = 30;
            settings.WakeHour = 7;
            settings.WakeMinute = 30;
            settings.WindDownMinutes = 30;
            settings.OverdueMinutes = 15;
            settings.IdleResetMinutes = 5;
            settings.SoundEnabled = true;
            settings.StartWithWindows = false;
            settings.AutoYieldEnabled = true;
            settings.PreAlertEnabled = true;
            state.PausedUntil = DateTime.MinValue;
            state.QuietUntil = DateTime.MinValue;
            state.NextEye = DateTime.MinValue;
            state.NextMove = DateTime.MinValue;
            state.NextWater = DateTime.MinValue;
            state.NextWindDown = DateTime.MinValue;
            state.NextSleepPrompt = DateTime.MinValue;
            state.SleepCycleKey = "";
            state.StatsDay = "";
            state.DoneEye = 0;
            state.DoneMove = 0;
            state.DoneWater = 0;

            try
            {
                if (!File.Exists(SettingsPath)) return;
                Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (string rawLine in File.ReadAllLines(SettingsPath, Encoding.UTF8))
                {
                    string line = rawLine.Trim();
                    if (line.Length == 0 || line.StartsWith("#")) continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    values[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
                }

                settings.EyeEnabled = ReadBool(values, "pref.eye.enabled", settings.EyeEnabled);
                settings.EyeMinutes = ReadInt(values, "pref.eye.minutes", settings.EyeMinutes);
                settings.MoveEnabled = ReadBool(values, "pref.move.enabled", settings.MoveEnabled);
                settings.MoveMinutes = ReadInt(values, "pref.move.minutes", settings.MoveMinutes);
                settings.MoveDurationMinutes = ReadInt(values, "pref.move.duration", settings.MoveDurationMinutes);
                settings.WaterEnabled = ReadBool(values, "pref.water.enabled", settings.WaterEnabled);
                settings.WaterMinutes = ReadInt(values, "pref.water.minutes", settings.WaterMinutes);
                settings.SleepEnabled = ReadBool(values, "pref.sleep.enabled", settings.SleepEnabled);
                settings.BedHour = ReadInt(values, "pref.sleep.bed.hour", settings.BedHour);
                settings.BedMinute = ReadInt(values, "pref.sleep.bed.minute", settings.BedMinute);
                settings.WakeHour = ReadInt(values, "pref.sleep.wake.hour", settings.WakeHour);
                settings.WakeMinute = ReadInt(values, "pref.sleep.wake.minute", settings.WakeMinute);
                settings.WindDownMinutes = ReadInt(values, "pref.sleep.winddown", settings.WindDownMinutes);
                settings.OverdueMinutes = ReadInt(values, "pref.sleep.overdue", settings.OverdueMinutes);
                settings.IdleResetMinutes = ReadInt(values, "pref.idle.minutes", settings.IdleResetMinutes);
                settings.SoundEnabled = ReadBool(values, "pref.sound", settings.SoundEnabled);
                settings.StartWithWindows = ReadBool(values, "pref.startup", settings.StartWithWindows);
                settings.AutoYieldEnabled = ReadBool(values, "pref.yield", settings.AutoYieldEnabled);
                settings.PreAlertEnabled = ReadBool(values, "pref.prealert", settings.PreAlertEnabled);
                settings.Sanitize();

                state.PausedUntil = ReadDate(values, "state.paused.until", DateTime.MinValue);
                state.QuietUntil = ReadDate(values, "state.quiet.until", DateTime.MinValue);
                state.NextEye = ReadDate(values, "state.next.eye", DateTime.MinValue);
                state.NextMove = ReadDate(values, "state.next.move", DateTime.MinValue);
                state.NextWater = ReadDate(values, "state.next.water", DateTime.MinValue);
                state.NextWindDown = ReadDate(values, "state.next.winddown", DateTime.MinValue);
                state.NextSleepPrompt = ReadDate(values, "state.next.sleep", DateTime.MinValue);
                string val;
                if (values.TryGetValue("state.sleep.cycle", out val)) state.SleepCycleKey = val;
                if (values.TryGetValue("state.stats.day", out val)) state.StatsDay = val;
                state.DoneEye = ReadInt(values, "state.done.eye", 0);
                state.DoneMove = ReadInt(values, "state.done.move", 0);
                state.DoneWater = ReadInt(values, "state.done.water", 0);
            }
            catch
            {
                // A damaged or unreadable settings file falls back to safe defaults.
            }
        }

        public static void Save(AppSettings settings, RuntimeState state)
        {
            try
            {
                settings.Sanitize();
                Directory.CreateDirectory(DataDirectory);
                List<string> lines = new List<string>();
                lines.Add("# XiaoXie settings. Values are local to this Windows account.");
                lines.Add("version=1");
                lines.Add("pref.eye.enabled=" + Bool(settings.EyeEnabled));
                lines.Add("pref.eye.minutes=" + settings.EyeMinutes.ToString(CultureInfo.InvariantCulture));
                lines.Add("pref.move.enabled=" + Bool(settings.MoveEnabled));
                lines.Add("pref.move.minutes=" + settings.MoveMinutes.ToString(CultureInfo.InvariantCulture));
                lines.Add("pref.move.duration=" + settings.MoveDurationMinutes.ToString(CultureInfo.InvariantCulture));
                lines.Add("pref.water.enabled=" + Bool(settings.WaterEnabled));
                lines.Add("pref.water.minutes=" + settings.WaterMinutes.ToString(CultureInfo.InvariantCulture));
                lines.Add("pref.sleep.enabled=" + Bool(settings.SleepEnabled));
                lines.Add("pref.sleep.bed.hour=" + settings.BedHour.ToString(CultureInfo.InvariantCulture));
                lines.Add("pref.sleep.bed.minute=" + settings.BedMinute.ToString(CultureInfo.InvariantCulture));
                lines.Add("pref.sleep.wake.hour=" + settings.WakeHour.ToString(CultureInfo.InvariantCulture));
                lines.Add("pref.sleep.wake.minute=" + settings.WakeMinute.ToString(CultureInfo.InvariantCulture));
                lines.Add("pref.sleep.winddown=" + settings.WindDownMinutes.ToString(CultureInfo.InvariantCulture));
                lines.Add("pref.sleep.overdue=" + settings.OverdueMinutes.ToString(CultureInfo.InvariantCulture));
                lines.Add("pref.idle.minutes=" + settings.IdleResetMinutes.ToString(CultureInfo.InvariantCulture));
                lines.Add("pref.sound=" + Bool(settings.SoundEnabled));
                lines.Add("pref.startup=" + Bool(settings.StartWithWindows));
                lines.Add("pref.yield=" + Bool(settings.AutoYieldEnabled));
                lines.Add("pref.prealert=" + Bool(settings.PreAlertEnabled));
                lines.Add("state.paused.until=" + Date(state.PausedUntil));
                lines.Add("state.quiet.until=" + Date(state.QuietUntil));
                lines.Add("state.next.eye=" + Date(state.NextEye));
                lines.Add("state.next.move=" + Date(state.NextMove));
                lines.Add("state.next.water=" + Date(state.NextWater));
                lines.Add("state.next.winddown=" + Date(state.NextWindDown));
                lines.Add("state.next.sleep=" + Date(state.NextSleepPrompt));
                lines.Add("state.sleep.cycle=" + (state.SleepCycleKey ?? ""));
                lines.Add("state.stats.day=" + (state.StatsDay ?? ""));
                lines.Add("state.done.eye=" + state.DoneEye.ToString(CultureInfo.InvariantCulture));
                lines.Add("state.done.move=" + state.DoneMove.ToString(CultureInfo.InvariantCulture));
                lines.Add("state.done.water=" + state.DoneWater.ToString(CultureInfo.InvariantCulture));

                string tmp = SettingsPath + ".tmp";
                File.WriteAllLines(tmp, lines.ToArray(), new UTF8Encoding(false));
                if (File.Exists(SettingsPath))
                {
                    try
                    {
                        File.Replace(tmp, SettingsPath, null);
                    }
                    catch
                    {
                        File.Copy(tmp, SettingsPath, true);
                        File.Delete(tmp);
                    }
                }
                else
                {
                    File.Move(tmp, SettingsPath);
                }
            }
            catch
            {
                // Reminders must keep working even when the profile directory is read-only.
            }
        }

        private static string Bool(bool value)
        {
            return value ? "true" : "false";
        }

        private static string Date(DateTime value)
        {
            return value.ToString("o", CultureInfo.InvariantCulture);
        }

        private static bool ReadBool(Dictionary<string, string> values, string key, bool fallback)
        {
            string text;
            bool value;
            return values.TryGetValue(key, out text) && Boolean.TryParse(text, out value) ? value : fallback;
        }

        private static int ReadInt(Dictionary<string, string> values, string key, int fallback)
        {
            string text;
            int value;
            return values.TryGetValue(key, out text) && Int32.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value) ? value : fallback;
        }

        private static DateTime ReadDate(Dictionary<string, string> values, string key, DateTime fallback)
        {
            string text;
            DateTime value;
            if (values.TryGetValue(key, out text) &&
                DateTime.TryParseExact(text, "o", CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out value))
            {
                return value;
            }
            return fallback;
        }
    }

    internal enum ReminderKind
    {
        Eye,
        Move,
        Water,
        WindDown,
        Bedtime,
        Overdue
    }

    internal enum ReminderOutcome
    {
        Completed,
        Snoozed,
        DismissedSilently
    }

    internal enum ReminderStatus
    {
        Active,
        Paused,
        Away,
        Quiet
    }

    internal enum SleepPhase
    {
        Disabled,
        Upcoming,
        WindDown,
        Late,
        Quiet
    }

    internal sealed class ReminderRequest
    {
        public ReminderKind Kind;
        public string Title;
        public string Message;
        public string PrimaryText;
        public string SecondaryText;
        public int SnoozeMinutes;
        public int DurationSeconds;
        public int OverdueMinutes;
        public DateTime TargetBed;
        public DateTime WakeAt;
        public bool Manual;
        public bool IsPreAlert;
        public List<ReminderKind> IncludedKinds = new List<ReminderKind>();
        public string Suggestion = "";
        public string CountdownSupport = "";
    }

    internal sealed class ReminderSlotInfo
    {
        public bool Enabled;
        public string Cadence;
        public string Status;
        public DateTime NextDue;
        public Glyph Icon;
        public Color Accent;
        public Color Soft;
    }

    internal sealed class DashboardState
    {
        public ReminderStatus Status;
        public DateTime StatusUntil;
        public string NextEyebrow;
        public string NextTitle;
        public string NextSubtitle;
        public string NextTimeText;
        public Color NextAccent;
        public Color NextSoft;
        public ReminderKind? NextKind;
        public double Progress;
        public int DoneEye;
        public int DoneMove;
        public int DoneWater;
        public int SittingMinutes;
        public ReminderSlotInfo Eye;
        public ReminderSlotInfo Move;
        public ReminderSlotInfo Water;
        public SleepPhase SleepPhase;
        public string SleepHeadline;
        public string SleepSummary;
        public string BedText;
        public string WindText;
        public string WakeText;
        public int OverdueMinutes;
        public bool SleepEnabled;
    }

    internal static class ScheduleLogic
    {
        public static DateTime CurrentTargetBed(DateTime now, AppSettings s)
        {
            TimeSpan bedTime = new TimeSpan(s.BedHour, s.BedMinute, 0);
            DateTime wakeToday = now.Date.Add(new TimeSpan(s.WakeHour, s.WakeMinute, 0));
            if (now < wakeToday)
            {
                DateTime candidate = now.Date.Add(bedTime);
                if (candidate > wakeToday) candidate = candidate.AddDays(-1);
                return candidate;
            }

            DateTime next = now.Date.Add(bedTime);
            if (next < wakeToday) next = next.AddDays(1);
            return next;
        }

        public static DateTime NextBed(DateTime now, AppSettings s)
        {
            DateTime target = CurrentTargetBed(now, s);
            if (now >= target) return target.AddDays(1);
            return target;
        }

        public static bool IsNightWindow(DateTime now, AppSettings s)
        {
            if (!s.SleepEnabled) return false;
            DateTime target = CurrentTargetBed(now, s);
            DateTime wake = WakeAfter(target, s);
            return now >= target && now < wake;
        }

        public static DateTime WakeAfter(DateTime target, AppSettings s)
        {
            DateTime wake = target.Date.Add(new TimeSpan(s.WakeHour, s.WakeMinute, 0));
            if (wake <= target) wake = wake.AddDays(1);
            return wake;
        }

        public static DateTime WakeAfterCurrentTarget(DateTime now, AppSettings s)
        {
            return WakeAfter(CurrentTargetBed(now, s), s);
        }

        public static DateTime NextWake(DateTime now, AppSettings s)
        {
            DateTime wakeToday = now.Date.Add(new TimeSpan(s.WakeHour, s.WakeMinute, 0));
            if (now < wakeToday) return wakeToday;
            return wakeToday.AddDays(1);
        }

        public static string CycleKey(DateTime target)
        {
            return target.ToString("yyyyMMddHHmm", CultureInfo.InvariantCulture);
        }

        public static string Clock(DateTime value)
        {
            return value.ToString("HH:mm", CultureInfo.InvariantCulture);
        }
    }
}
