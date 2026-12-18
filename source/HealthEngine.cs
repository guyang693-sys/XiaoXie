// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;

namespace XiaoXie
{
    internal sealed class HealthEngine
    {
        internal const int PreAlertLeadSeconds = 30;
        internal const int ReminderMergeSeconds = 30;
        private AppSettings _settings;
        private readonly RuntimeState _state;
        private bool _wasNight;
        private bool _wasPaused;
        private bool _isAway;
        private DateTime _lastTick;
        private DateTime _pauseStartedAt;
        private DateTime _pauseEndsAt;
        private DateTime _preNotifiedEyeDue;
        private DateTime _preNotifiedMoveDue;
        private DateTime _preNotifiedWaterDue;
        private double _cycleSeconds;

        public HealthEngine(AppSettings settings, RuntimeState state, DateTime now)
        {
            _settings = settings;
            _state = state;
            _settings.Sanitize();
            EnsureDay(now);
            NormalizeInitialSchedules(now);
            if (_settings.SleepEnabled) InitializeSleepCycle(now);
            _wasNight = ScheduleLogic.IsNightWindow(now, _settings);
            _wasPaused = now < _state.PausedUntil;
            if (_wasPaused)
            {
                _pauseStartedAt = now;
                _pauseEndsAt = _state.PausedUntil;
            }
            _lastTick = now;
            _isAway = false;
            _cycleSeconds = 0;
        }

        public AppSettings Settings
        {
            get { return _settings; }
        }

        public RuntimeState State
        {
            get { return _state; }
        }

        public bool IsAway
        {
            get { return _isAway; }
        }

        public List<ReminderRequest> Tick(DateTime now, TimeSpan idle)
        {
            return Tick(now, idle, false);
        }

        public List<ReminderRequest> Tick(DateTime now, TimeSpan idle, bool yieldWorkNotifications)
        {
            List<ReminderRequest> due = new List<ReminderRequest>();
            EnsureDay(now);
            if (now < _lastTick) _lastTick = now;

            if (now < _state.PausedUntil)
            {
                _wasPaused = true;
                _lastTick = now;
                return due;
            }

            if (_wasPaused)
            {
                _wasPaused = false;
                _state.PausedUntil = DateTime.MinValue;
                ResetWorkSchedules(now);
                _cycleSeconds = 0;
                _isAway = false;
            }

            bool nightWindow = ScheduleLogic.IsNightWindow(now, _settings);
            if (_wasNight && !nightWindow)
            {
                ResetWorkSchedules(now);
                _cycleSeconds = 0;
                _isAway = false;
            }
            _wasNight = nightWindow;

            if (!nightWindow && _settings.IdleResetMinutes > 0 &&
                idle.TotalSeconds >= _settings.IdleResetMinutes * 60.0)
            {
                if (!_isAway)
                {
                    _isAway = true;
                    ResetWorkSchedules(now);
                }
                _lastTick = now;
                return due;
            }

            if (_isAway)
            {
                _isAway = false;
                ResetWorkSchedules(now);
                _cycleSeconds = 0;
            }

            if (!nightWindow)
            {
                double delta = (now - _lastTick).TotalSeconds;
                if (delta > 0 && delta <= 5.0) _cycleSeconds += delta;
            }
            _lastTick = now;

            bool emittedSleepRequest = false;
            if (_settings.SleepEnabled)
            {
                InitializeSleepCycle(now);
                DateTime target = ScheduleLogic.CurrentTargetBed(now, _settings);
                if (!nightWindow && _state.NextWindDown != DateTime.MinValue &&
                    now >= _state.NextWindDown && now < target)
                {
                    _state.NextWindDown = DateTime.MinValue;
                    due.Add(BuildWindDown(target, false));
                    emittedSleepRequest = true;
                    ResetWorkSchedules(now);
                    _cycleSeconds = 0;
                }
            }

            if (nightWindow)
            {
                if (_state.QuietUntil > now) return due;
                if (_state.NextSleepPrompt != DateTime.MinValue && now >= _state.NextSleepPrompt)
                {
                    ReminderRequest request = BuildSleepRequest(now);
                    due.Add(request);
                    _state.NextSleepPrompt = now.AddMinutes(_settings.OverdueMinutes);
                }
                return due;
            }

            if (!emittedSleepRequest) AppendWorkReminder(due, now, yieldWorkNotifications);
            return due;
        }

        public void HandleOutcome(ReminderRequest request, ReminderOutcome outcome, int snoozeMinutes, DateTime now)
        {
            if (request == null) return;
            if (request.IsPreAlert || outcome == ReminderOutcome.DismissedSilently) return;
            int delay = Math.Max(1, snoozeMinutes);
            DateTime snoozeUntil = now.AddMinutes(delay);

            if (request.Kind == ReminderKind.Eye || request.Kind == ReminderKind.Move || request.Kind == ReminderKind.Water)
            {
                if (outcome == ReminderOutcome.Completed)
                {
                    bool primaryMove = request.Kind == ReminderKind.Move;
                    if (primaryMove)
                    {
                        _state.DoneMove++;
                        if (_settings.EyeEnabled) _state.DoneEye++;
                        if (_settings.WaterEnabled) _state.DoneWater++;
                        _cycleSeconds = 0;
                        ResetWorkSchedules(now);
                    }
                    else
                    {
                        List<ReminderKind> completed = IncludedOrPrimary(request);
                        for (int i = 0; i < completed.Count; i++)
                        {
                            ReminderKind kind = completed[i];
                            if (kind == ReminderKind.Eye)
                            {
                                _state.DoneEye++;
                                _state.NextEye = now.AddMinutes(_settings.EyeMinutes);
                            }
                            else if (kind == ReminderKind.Water)
                            {
                                _state.DoneWater++;
                                _state.NextWater = now.AddMinutes(_settings.WaterMinutes);
                            }
                            else if (kind == ReminderKind.Move)
                            {
                                _state.DoneMove++;
                                _cycleSeconds = 0;
                                ResetWorkSchedules(now);
                            }
                        }
                    }
                }
                else
                {
                    List<ReminderKind> postponed = IncludedOrPrimary(request);
                    for (int i = 0; i < postponed.Count; i++)
                    {
                        ReminderKind kind = postponed[i];
                        if (kind == ReminderKind.Eye) _state.NextEye = Earlier(_state.NextEye, snoozeUntil, now);
                        else if (kind == ReminderKind.Move) _state.NextMove = Earlier(_state.NextMove, snoozeUntil, now);
                        else if (kind == ReminderKind.Water) _state.NextWater = Earlier(_state.NextWater, snoozeUntil, now);
                    }
                }
            }
            else if (request.Kind == ReminderKind.WindDown)
            {
                if (outcome == ReminderOutcome.Snoozed && snoozeUntil < request.TargetBed)
                {
                    _state.NextWindDown = snoozeUntil;
                }
                else
                {
                    _state.NextWindDown = DateTime.MinValue;
                }
            }
            else
            {
                if (outcome == ReminderOutcome.Completed)
                {
                    _state.QuietUntil = ScheduleLogic.WakeAfter(request.TargetBed, _settings);
                    _state.NextSleepPrompt = DateTime.MinValue;
                }
                else
                {
                    _state.NextSleepPrompt = snoozeUntil;
                }
            }
        }

        public ReminderRequest TriggerManual(ReminderKind kind, DateTime now)
        {
            if (kind == ReminderKind.Eye)
            {
                _state.NextEye = now.AddMinutes(_settings.EyeMinutes);
                return BuildEye(true);
            }
            if (kind == ReminderKind.Move)
            {
                _state.NextMove = now.AddMinutes(_settings.MoveMinutes);
                return BuildMove(true);
            }
            if (kind == ReminderKind.Water)
            {
                _state.NextWater = now.AddMinutes(_settings.WaterMinutes);
                return BuildWater(true);
            }
            if (kind == ReminderKind.WindDown)
            {
                _state.NextWindDown = DateTime.MinValue;
                return BuildWindDown(ScheduleLogic.CurrentTargetBed(now, _settings), true);
            }
            _state.NextSleepPrompt = DateTime.MinValue;
            return BuildSleepRequest(now);
        }

        public void PauseFor(DateTime now, int minutes)
        {
            _state.PausedUntil = now.AddMinutes(Math.Max(1, minutes));
            _pauseStartedAt = now;
            _pauseEndsAt = _state.PausedUntil;
            _wasPaused = true;
            _isAway = false;
        }

        public void PauseUntilWake(DateTime now)
        {
            _state.PausedUntil = ScheduleLogic.NextWake(now, _settings);
            _pauseStartedAt = now;
            _pauseEndsAt = _state.PausedUntil;
            _wasPaused = true;
            _isAway = false;
        }

        public void Resume(DateTime now)
        {
            _state.PausedUntil = DateTime.MinValue;
            _state.QuietUntil = DateTime.MinValue;
            _wasPaused = false;
            _isAway = false;
            _lastTick = now;
            ResetWorkSchedules(now);
            _cycleSeconds = 0;
            if (_settings.SleepEnabled)
            {
                _state.SleepCycleKey = "";
                InitializeSleepCycle(now);
                if (ScheduleLogic.IsNightWindow(now, _settings))
                {
                    _state.NextSleepPrompt = now;
                }
            }
        }

        public void ApplySettings(AppSettings next, DateTime now)
        {
            AppSettings old = _settings;
            AppSettings updated = next.Clone();
            updated.Sanitize();
            bool workTimingChanged =
                old.EyeEnabled != updated.EyeEnabled ||
                old.EyeMinutes != updated.EyeMinutes ||
                old.MoveEnabled != updated.MoveEnabled ||
                old.MoveMinutes != updated.MoveMinutes ||
                old.MoveDurationMinutes != updated.MoveDurationMinutes ||
                old.WaterEnabled != updated.WaterEnabled ||
                old.WaterMinutes != updated.WaterMinutes;
            bool sleepTimingChanged =
                old.SleepEnabled != updated.SleepEnabled ||
                old.BedHour != updated.BedHour ||
                old.BedMinute != updated.BedMinute ||
                old.WakeHour != updated.WakeHour ||
                old.WakeMinute != updated.WakeMinute ||
                old.WindDownMinutes != updated.WindDownMinutes ||
                old.OverdueMinutes != updated.OverdueMinutes;

            _settings = updated;
            if (workTimingChanged)
            {
                ResetWorkSchedules(now);
                _cycleSeconds = 0;
                _isAway = false;
            }
            if (sleepTimingChanged)
            {
                _state.SleepCycleKey = "";
                _state.NextWindDown = DateTime.MinValue;
                _state.NextSleepPrompt = DateTime.MinValue;
                if (updated.SleepEnabled) InitializeSleepCycle(now);
                _wasNight = ScheduleLogic.IsNightWindow(now, updated);
                if (!updated.SleepEnabled) _state.QuietUntil = DateTime.MinValue;
            }
        }

        public DashboardState GetDashboard(DateTime now)
        {
            EnsureDay(now);
            bool paused = now < _state.PausedUntil;
            bool night = ScheduleLogic.IsNightWindow(now, _settings);
            bool quiet = night && _state.QuietUntil > now;

            DashboardState d = new DashboardState();
            d.Status = paused ? ReminderStatus.Paused : quiet ? ReminderStatus.Quiet : _isAway ? ReminderStatus.Away : ReminderStatus.Active;
            d.StatusUntil = paused ? _state.PausedUntil : quiet ? _state.QuietUntil : DateTime.MinValue;
            d.DoneEye = _state.DoneEye;
            d.DoneMove = _state.DoneMove;
            d.DoneWater = _state.DoneWater;
            d.SittingMinutes = (int)Math.Floor(_cycleSeconds / 60.0);
            d.SleepEnabled = _settings.SleepEnabled;

            DateTime target = ScheduleLogic.CurrentTargetBed(now, _settings);
            DateTime wake = ScheduleLogic.WakeAfter(target, _settings);
            DateTime windStart = target.AddMinutes(-_settings.WindDownMinutes);
            d.BedText = ScheduleLogic.Clock(target);
            d.WindText = ScheduleLogic.Clock(windStart);
            d.WakeText = ScheduleLogic.Clock(wake);
            d.OverdueMinutes = Math.Max(0, (int)Math.Floor((now - target).TotalMinutes));

            if (!_settings.SleepEnabled)
            {
                d.SleepPhase = SleepPhase.Disabled;
                d.SleepHeadline = "就寝提醒已关闭";
                d.SleepSummary = "可在“提醒设置”中重新开启固定的睡前收尾。";
            }
            else if (quiet)
            {
                d.SleepPhase = SleepPhase.Quiet;
                d.SleepHeadline = "今晚已静音 · " + ScheduleLogic.Clock(wake) + " 恢复";
                d.SleepSummary = "今晚不再弹出提醒，明早起床锚点后再继续。";
            }
            else if (night)
            {
                d.SleepPhase = SleepPhase.Late;
                d.SleepHeadline = d.OverdueMinutes < 1 ? "已到目标就寝时间" : "已超过目标就寝 " + d.OverdueMinutes + " 分钟";
                d.SleepSummary = "现在离开屏幕，没做完的事留给明天。";
            }
            else if (now >= windStart)
            {
                d.SleepPhase = SleepPhase.WindDown;
                d.SleepHeadline = "现在开始收尾 · " + ScheduleLogic.Clock(target) + " 就寝";
                d.SleepSummary = "保存进度，写下明天第一件事，别再开新任务。";
            }
            else
            {
                d.SleepPhase = SleepPhase.Upcoming;
                d.SleepHeadline = d.WindText + " 收尾 · " + d.BedText + " 就寝";
                d.SleepSummary = "目标起床 " + d.WakeText + "，提前 " + _settings.WindDownMinutes + " 分钟提醒收尾。";
            }

            d.Eye = BuildSlot(true, _settings.EyeEnabled, "每 " + _settings.EyeMinutes + " 分钟 · 远眺 20 秒", _state.NextEye, now, night, paused, Glyph.Eye);
            d.Move = BuildSlot(true, _settings.MoveEnabled, "每 " + _settings.MoveMinutes + " 分钟 · 活动 " + _settings.MoveDurationMinutes + " 分钟", _state.NextMove, now, night, paused, Glyph.Move);
            d.Water = BuildSlot(true, _settings.WaterEnabled, "每 " + _settings.WaterMinutes + " 分钟 · 小口补水", _state.NextWater, now, night, paused, Glyph.Water);

            if (paused)
            {
                d.NextEyebrow = "提醒已暂停";
                d.NextTitle = "先专心处理手头的事";
                d.NextSubtitle = "暂停期间不会弹出任何健康提醒。";
                d.NextTimeText = FormatRemaining(_state.PausedUntil - now);
                d.NextAccent = Theme.Orange;
                d.NextSoft = Theme.OrangeSoft;
                TimeSpan total = _pauseEndsAt > _pauseStartedAt ? _pauseEndsAt - _pauseStartedAt : TimeSpan.FromMinutes(30);
                d.Progress = ClampProgress(1.0 - (_state.PausedUntil - now).TotalSeconds / Math.Max(1, total.TotalSeconds));
                return d;
            }

            if (_isAway)
            {
                d.NextEyebrow = "自动休息中";
                d.NextTitle = "离开电脑，计时已暂停";
                d.NextSubtitle = "回来后重新计算下一次提醒，不用手动操作。";
                d.NextTimeText = "休息中";
                d.NextAccent = Theme.Teal;
                d.NextSoft = Theme.TealSoft;
                d.Progress = 1;
                return d;
            }

            if (quiet)
            {
                d.NextEyebrow = "今晚已静音";
                d.NextTitle = "今天到此为止";
                d.NextSubtitle = "明早 " + ScheduleLogic.Clock(wake) + " 后恢复工作提醒。";
                d.NextTimeText = "晚安";
                d.NextAccent = Theme.Danger;
                d.NextSoft = Theme.OrangeSoft;
                d.Progress = 1;
                return d;
            }

            Candidate best = null;
            if (!night)
            {
                if (_settings.EyeEnabled)
                    Consider(ref best, new Candidate(ReminderKind.Eye, _state.NextEye, _settings.EyeMinutes * 60, "让眼睛歇一歇", "看向 6 米外，放慢眨眼 20 秒", Theme.Teal, Theme.TealSoft));
                if (_settings.MoveEnabled)
                    Consider(ref best, new Candidate(ReminderKind.Move, _state.NextMove, _settings.MoveMinutes * 60, "该起身活动了", "离开椅子走动或伸展 " + _settings.MoveDurationMinutes + " 分钟", Theme.Orange, Theme.OrangeSoft));
                if (_settings.WaterEnabled)
                    Consider(ref best, new Candidate(ReminderKind.Water, _state.NextWater, _settings.WaterMinutes * 60, "喝几口水", "补充一点水分，顺便放松肩颈", Theme.Blue, Theme.BlueSoft));
            }

            if (_settings.SleepEnabled)
            {
                if (!night && _state.NextWindDown != DateTime.MinValue && _state.NextWindDown < target)
                {
                    string sub = "为 " + ScheduleLogic.Clock(target) + " 就寝提前收尾";
                    Consider(ref best, new Candidate(ReminderKind.WindDown, _state.NextWindDown, _settings.WindDownMinutes * 60, "开始收尾", sub, Theme.Danger, Theme.OrangeSoft));
                }
                if (!night && now < target)
                {
                    string sub = "目标就寝 " + ScheduleLogic.Clock(target) + "，到点后提醒离开屏幕";
                    Consider(ref best, new Candidate(ReminderKind.Bedtime, target, Math.Max(600, _settings.WindDownMinutes * 60), "准备就寝", sub, Theme.Danger, Theme.OrangeSoft));
                }
                else if (night && _state.NextSleepPrompt != DateTime.MinValue)
                {
                    int over = Math.Max(0, (int)Math.Floor((now - target).TotalMinutes));
                    string sub = over < 1 ? "已经到目标就寝时间，今天先到这里" : "已超过目标就寝 " + over + " 分钟，别再继续撑";
                    Consider(ref best, new Candidate(ReminderKind.Overdue, _state.NextSleepPrompt, Math.Max(60, _settings.OverdueMinutes * 60), over < 1 ? "到点睡觉了" : "该睡了", sub, Theme.Danger, Theme.OrangeSoft));
                }
            }

            if (best != null)
            {
                d.NextEyebrow = best.Kind == ReminderKind.WindDown || best.Kind == ReminderKind.Bedtime || best.Kind == ReminderKind.Overdue ? "今晚的收尾" : "接下来";
                d.NextTitle = best.Title;
                d.NextSubtitle = best.Subtitle;
                d.NextAccent = best.Accent;
                d.NextSoft = best.Soft;
                d.NextKind = best.Kind;
                double remaining = (best.Due - now).TotalSeconds;
                d.NextTimeText = remaining <= 0 ? "现在" : FormatRemaining(TimeSpan.FromSeconds(remaining));
                d.Progress = ClampProgress(1.0 - remaining / Math.Max(60.0, best.TotalSeconds));
            }
            else
            {
                d.NextEyebrow = "提醒计划";
                d.NextTitle = "今天暂无提醒";
                d.NextSubtitle = "在“提醒设置”中打开至少一项计划。";
                d.NextTimeText = "—";
                d.NextAccent = Theme.Teal;
                d.NextSoft = Theme.TealSoft;
                d.NextKind = null;
                d.Progress = 0;
            }
            return d;
        }

        private void NormalizeInitialSchedules(DateTime now)
        {
            _state.NextEye = NormalizeOne(_state.NextEye, now, _settings.EyeMinutes);
            _state.NextMove = NormalizeOne(_state.NextMove, now, _settings.MoveMinutes);
            _state.NextWater = NormalizeOne(_state.NextWater, now, _settings.WaterMinutes);
            ClearPreAlertMarks();
        }

        private static DateTime NormalizeOne(DateTime due, DateTime now, int minutes)
        {
            if (due == DateTime.MinValue || due <= now || due > now.AddMinutes(minutes + 1))
                return now.AddMinutes(minutes);
            return due;
        }

        private void AppendWorkReminder(List<ReminderRequest> due, DateTime now, bool yieldWorkNotifications)
        {
            if (yieldWorkNotifications) return;
            DateTime earliest = EarliestWorkDue();
            if (earliest == DateTime.MinValue) return;

            if (earliest <= now)
            {
                List<ReminderKind> group = CollectWorkCluster(earliest, now);
                ReminderKind primary = SelectWorkPrimary(group);
                for (int i = 0; i < group.Count; i++) ScheduleNextFrom(now, group[i]);
                due.Add(BuildWorkGroup(primary, group, false));
                return;
            }

            if (!_settings.PreAlertEnabled || HasNearWindDown(now)) return;
            if (earliest > now.AddSeconds(PreAlertLeadSeconds)) return;

            List<ReminderKind> upcoming = CollectWorkCluster(earliest, now);
            bool hasUnnotified = false;
            for (int i = 0; i < upcoming.Count; i++)
            {
                if (!WasPreNotified(upcoming[i])) hasUnnotified = true;
            }
            if (!hasUnnotified) return;

            int seconds = Math.Max(1, (int)Math.Ceiling((earliest - now).TotalSeconds));
            ReminderKind prePrimary = SelectWorkPrimary(upcoming);
            for (int i = 0; i < upcoming.Count; i++) MarkPreNotified(upcoming[i]);
            due.Add(BuildPreAlert(prePrimary, upcoming, seconds));
        }

        private DateTime EarliestWorkDue()
        {
            DateTime earliest = DateTime.MaxValue;
            if (_settings.EyeEnabled && _state.NextEye < earliest) earliest = _state.NextEye;
            if (_settings.MoveEnabled && _state.NextMove < earliest) earliest = _state.NextMove;
            if (_settings.WaterEnabled && _state.NextWater < earliest) earliest = _state.NextWater;
            return earliest == DateTime.MaxValue ? DateTime.MinValue : earliest;
        }

        private List<ReminderKind> CollectWorkCluster(DateTime anchorDue, DateTime now)
        {
            List<ReminderKind> kinds = new List<ReminderKind>();
            DateTime mergeUntil = anchorDue.AddSeconds(ReminderMergeSeconds);
            if (_settings.EyeEnabled && _state.NextEye != DateTime.MinValue && (_state.NextEye <= mergeUntil || _state.NextEye <= now)) kinds.Add(ReminderKind.Eye);
            if (_settings.MoveEnabled && _state.NextMove != DateTime.MinValue && (_state.NextMove <= mergeUntil || _state.NextMove <= now)) kinds.Add(ReminderKind.Move);
            if (_settings.WaterEnabled && _state.NextWater != DateTime.MinValue && (_state.NextWater <= mergeUntil || _state.NextWater <= now)) kinds.Add(ReminderKind.Water);
            return kinds;
        }

        private static ReminderKind SelectWorkPrimary(List<ReminderKind> kinds)
        {
            if (kinds.Contains(ReminderKind.Move)) return ReminderKind.Move;
            if (kinds.Contains(ReminderKind.Eye)) return ReminderKind.Eye;
            return ReminderKind.Water;
        }

        private void ScheduleNextFrom(DateTime now, ReminderKind kind)
        {
            if (kind == ReminderKind.Eye) _state.NextEye = now.AddMinutes(_settings.EyeMinutes);
            else if (kind == ReminderKind.Move) _state.NextMove = now.AddMinutes(_settings.MoveMinutes);
            else if (kind == ReminderKind.Water) _state.NextWater = now.AddMinutes(_settings.WaterMinutes);
        }

        private bool HasNearWindDown(DateTime now)
        {
            if (!_settings.SleepEnabled || _state.NextWindDown == DateTime.MinValue) return false;
            DateTime target = ScheduleLogic.CurrentTargetBed(now, _settings);
            DateTime wind = _state.NextWindDown;
            return wind >= now && wind < target && wind <= now.AddSeconds(PreAlertLeadSeconds * 2);
        }

        private bool WasPreNotified(ReminderKind kind)
        {
            if (kind == ReminderKind.Eye) return _preNotifiedEyeDue != DateTime.MinValue && _preNotifiedEyeDue == _state.NextEye;
            if (kind == ReminderKind.Move) return _preNotifiedMoveDue != DateTime.MinValue && _preNotifiedMoveDue == _state.NextMove;
            return _preNotifiedWaterDue != DateTime.MinValue && _preNotifiedWaterDue == _state.NextWater;
        }

        private void MarkPreNotified(ReminderKind kind)
        {
            if (kind == ReminderKind.Eye) _preNotifiedEyeDue = _state.NextEye;
            else if (kind == ReminderKind.Move) _preNotifiedMoveDue = _state.NextMove;
            else _preNotifiedWaterDue = _state.NextWater;
        }

        private void ClearPreAlertMarks()
        {
            _preNotifiedEyeDue = DateTime.MinValue;
            _preNotifiedMoveDue = DateTime.MinValue;
            _preNotifiedWaterDue = DateTime.MinValue;
        }

        private List<ReminderKind> IncludedOrPrimary(ReminderRequest request)
        {
            if (request.IncludedKinds != null && request.IncludedKinds.Count > 0) return request.IncludedKinds;
            List<ReminderKind> single = new List<ReminderKind>();
            single.Add(request.Kind);
            return single;
        }

        private ReminderRequest BuildWorkGroup(ReminderKind primary, List<ReminderKind> kinds, bool manual)
        {
            ReminderRequest r;
            if (primary == ReminderKind.Move)
            {
                r = BuildMove(manual);
                bool coversEye = _settings.EyeEnabled;
                bool coversWater = _settings.WaterEnabled;
                if (coversEye && coversWater)
                {
                    r.Title = "起身活动 · 护眼补水";
                    r.Message = "离开椅子活动 " + _settings.MoveDurationMinutes + " 分钟。起身后先远眺、喝几口水，再放松肩颈。";
                    r.CountdownSupport = "起身后先喝几口水、看向远处，再慢慢活动；计时结束会同时记录三项。";
                }
                else if (coversEye)
                {
                    r.Title = "起身活动 · 顺便远眺";
                    r.Message = "离开椅子活动 " + _settings.MoveDurationMinutes + " 分钟。起身后先看向远处，让眼睛歇一歇。";
                    r.CountdownSupport = "起身后先看向远处，再慢慢活动；计时结束会同时记录活动和远眺。";
                }
                else if (coversWater)
                {
                    r.Title = "起身活动 · 顺便补水";
                    r.Message = "离开椅子活动 " + _settings.MoveDurationMinutes + " 分钟。起身后顺手喝几口水。";
                    r.CountdownSupport = "起身后先喝几口水，再慢慢活动；计时结束会同时记录活动和补水。";
                }
            }
            else if (primary == ReminderKind.Eye)
            {
                r = BuildEye(manual);
                if (kinds.Contains(ReminderKind.Water))
                {
                    r.Title = "远眺一下 · 顺便补水";
                    r.Message = "看向 6 米外，放慢眨眼 20 秒；结束后顺手喝几口水。";
                    r.CountdownSupport = "把视线放远、慢慢眨眼；结束后顺手喝几口水，计时结束会自动记录。";
                }
            }
            else
            {
                r = BuildWater(manual);
            }
            r.IncludedKinds = new List<ReminderKind>(kinds);
            return r;
        }

        private ReminderRequest BuildPreAlert(ReminderKind primary, List<ReminderKind> kinds, int seconds)
        {
            ReminderRequest r = BuildWorkGroup(primary, kinds, false);
            r.IsPreAlert = true;
            r.Title = "休息预告 · 还有 " + seconds + " 秒";
            r.PrimaryText = "知道了";
            r.SecondaryText = "";
            r.SnoozeMinutes = 0;
            if (primary == ReminderKind.Move)
            {
                if (_settings.EyeEnabled && _settings.WaterEnabled)
                    r.Message = "马上起身活动。可以先收尾当前这一步，等会儿顺便远眺、喝几口水。";
                else if (_settings.EyeEnabled)
                    r.Message = "马上起身活动。可以先收尾当前这一步，等会儿顺便让眼睛歇一歇。";
                else if (_settings.WaterEnabled)
                    r.Message = "马上起身活动。可以先收尾当前这一步，等会儿顺手喝几口水。";
                else
                    r.Message = "马上起身活动。可以先收尾当前这一步，准备离开椅子。";
            }
            else if (primary == ReminderKind.Eye)
            {
                r.Message = kinds.Contains(ReminderKind.Water)
                    ? "马上让眼睛歇一歇。先把视线从屏幕移开，等会儿顺手喝几口水。"
                    : "马上让眼睛歇一歇。先把视线从屏幕移开，给注意力一个短暂停顿。";
            }
            else
            {
                r.Message = "马上喝几口水。可以先把当前这句话收尾，不必等忙完再起身。";
            }
            return r;
        }

        private void ResetWorkSchedules(DateTime now)
        {
            _state.NextEye = now.AddMinutes(_settings.EyeMinutes);
            _state.NextMove = now.AddMinutes(_settings.MoveMinutes);
            _state.NextWater = now.AddMinutes(_settings.WaterMinutes);
            ClearPreAlertMarks();
        }

        private void InitializeSleepCycle(DateTime now)
        {
            DateTime target = ScheduleLogic.CurrentTargetBed(now, _settings);
            string key = ScheduleLogic.CycleKey(target);
            if (String.Equals(_state.SleepCycleKey, key, StringComparison.Ordinal)) return;
            _state.SleepCycleKey = key;
            _state.NextSleepPrompt = target;
            DateTime windStart = target.AddMinutes(-_settings.WindDownMinutes);
            if (now < windStart) _state.NextWindDown = windStart;
            else if (now < target) _state.NextWindDown = now;
            else _state.NextWindDown = DateTime.MinValue;
        }

        private void EnsureDay(DateTime now)
        {
            string day = now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            if (String.Equals(_state.StatsDay, day, StringComparison.Ordinal)) return;
            _state.StatsDay = day;
            _state.DoneEye = 0;
            _state.DoneMove = 0;
            _state.DoneWater = 0;
        }

        private ReminderRequest BuildEye(bool manual)
        {
            ReminderRequest r = new ReminderRequest();
            r.Kind = ReminderKind.Eye;
            r.Title = "让眼睛歇 20 秒";
            r.Message = "看向 6 米外，放慢眨眼。让视线离开近处屏幕。";
            r.PrimaryText = "开始远眺";
            r.SecondaryText = "5 分钟后";
            r.SnoozeMinutes = 5;
            r.DurationSeconds = 20;
            r.Manual = manual;
            r.IncludedKinds.Add(ReminderKind.Eye);
            return r;
        }

        private ReminderRequest BuildMove(bool manual)
        {
            ReminderRequest r = new ReminderRequest();
            r.Kind = ReminderKind.Move;
            r.Title = "该起身了";
            r.Message = "已专注一阵子，离开椅子活动 " + _settings.MoveDurationMinutes + " 分钟。";
            r.PrimaryText = "开始活动";
            r.SecondaryText = "5 分钟后";
            r.SnoozeMinutes = 5;
            r.DurationSeconds = _settings.MoveDurationMinutes * 60;
            r.Manual = manual;
            r.IncludedKinds.Add(ReminderKind.Move);
            return r;
        }

        private ReminderRequest BuildWater(bool manual)
        {
            ReminderRequest r = new ReminderRequest();
            r.Kind = ReminderKind.Water;
            r.Title = "喝几口水";
            r.Message = "补充一点水分，顺便放松一下肩颈。";
            r.PrimaryText = "喝了";
            r.SecondaryText = "10 分钟后";
            r.SnoozeMinutes = 10;
            r.Manual = manual;
            r.IncludedKinds.Add(ReminderKind.Water);
            return r;
        }

        private ReminderRequest BuildWindDown(DateTime target, bool manual)
        {
            ReminderRequest r = new ReminderRequest();
            r.Kind = ReminderKind.WindDown;
            r.Title = manual ? "现在开始收尾" : "开始收尾";
            if (manual)
            {
                r.Message = "保存手头进度，写下明天第一件事。目标就寝 " + ScheduleLogic.Clock(target) + "。";
            }
            else
            {
                r.Message = "距离 " + ScheduleLogic.Clock(target) + " 就寝还有 " + _settings.WindDownMinutes + " 分钟。保存进度，写下明天第一件事。";
            }
            r.PrimaryText = "知道了，开始收尾";
            r.SecondaryText = "10 分钟后";
            r.SnoozeMinutes = 10;
            r.TargetBed = target;
            r.WakeAt = ScheduleLogic.WakeAfter(target, _settings);
            r.Manual = manual;
            return r;
        }

        private ReminderRequest BuildSleepRequest(DateTime now)
        {
            DateTime target = ScheduleLogic.CurrentTargetBed(now, _settings);
            int overdue = Math.Max(0, (int)Math.Floor((now - target).TotalMinutes));
            ReminderRequest r = new ReminderRequest();
            r.Kind = overdue < 1 ? ReminderKind.Bedtime : ReminderKind.Overdue;
            r.Title = overdue < 1 ? "到点睡觉了" : "夜深了，别再撑";
            r.Message = overdue < 1
                ? "目标就寝时间是 " + ScheduleLogic.Clock(target) + "。今天先到这里，明早继续。"
                : "已超过目标就寝 " + overdue + " 分钟。没做完的事，留给明天。";
            r.PrimaryText = overdue < 1 ? "今晚到此为止" : "现在去睡";
            r.SecondaryText = "10 分钟后";
            r.SnoozeMinutes = 10;
            r.OverdueMinutes = overdue;
            r.TargetBed = target;
            r.WakeAt = ScheduleLogic.WakeAfter(target, _settings);
            return r;
        }

        private ReminderSlotInfo BuildSlot(bool supported, bool enabled, string cadence, DateTime due, DateTime now, bool night, bool paused, Glyph glyph)
        {
            ReminderSlotInfo slot = new ReminderSlotInfo();
            slot.Enabled = enabled;
            slot.Cadence = cadence;
            slot.NextDue = due;
            slot.Icon = glyph;
            slot.Accent = Theme.AccentColor(glyph);
            slot.Soft = Theme.SoftColor(glyph);
            if (!enabled) slot.Status = "已关闭";
            else if (paused) slot.Status = "已暂停";
            else if (_isAway) slot.Status = "休息计时中";
            else if (night) slot.Status = "夜间暂停";
            else if (due <= now) slot.Status = "即将提醒";
            else if (due.Date == now.Date) slot.Status = "下次 " + due.ToString("HH:mm", CultureInfo.InvariantCulture);
            else slot.Status = "明天 " + due.ToString("HH:mm", CultureInfo.InvariantCulture);
            return slot;
        }

        private static DateTime Earlier(DateTime existing, DateTime candidate, DateTime now)
        {
            if (existing == DateTime.MinValue || existing <= now) return candidate;
            return candidate < existing ? candidate : existing;
        }

        private static double ClampProgress(double value)
        {
            return Math.Max(0.0, Math.Min(1.0, value));
        }

        private static void Consider(ref Candidate current, Candidate next)
        {
            if (current == null || next.Due < current.Due) current = next;
        }

        public static string FormatRemaining(TimeSpan span)
        {
            if (span.TotalSeconds < 0) span = TimeSpan.Zero;
            int totalSeconds = (int)Math.Floor(span.TotalSeconds);
            int hours = totalSeconds / 3600;
            int minutes = (totalSeconds % 3600) / 60;
            int seconds = totalSeconds % 60;
            if (hours > 0)
                return hours.ToString("00", CultureInfo.InvariantCulture) + ":" + minutes.ToString("00", CultureInfo.InvariantCulture) + ":" + seconds.ToString("00", CultureInfo.InvariantCulture);
            return minutes.ToString("00", CultureInfo.InvariantCulture) + ":" + seconds.ToString("00", CultureInfo.InvariantCulture);
        }

        private sealed class Candidate
        {
            public ReminderKind Kind;
            public DateTime Due;
            public double TotalSeconds;
            public string Title;
            public string Subtitle;
            public Color Accent;
            public Color Soft;

            public Candidate(ReminderKind kind, DateTime due, double totalSeconds, string title, string subtitle, Color accent, Color soft)
            {
                Kind = kind;
                Due = due;
                TotalSeconds = totalSeconds;
                Title = title;
                Subtitle = subtitle;
                Accent = accent;
                Soft = soft;
            }
        }
    }
}
