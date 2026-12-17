// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace XiaoXie
{
    internal sealed class ScreenSettings
    {
        public bool NightModeEnabled;
        public int NightIntensity;

        public static ScreenSettings CreateDefault()
        {
            ScreenSettings s = new ScreenSettings();
            s.NightModeEnabled = false;
            s.NightIntensity = 35;
            return s;
        }

        public void Sanitize()
        {
            NightIntensity = MathUtil.Clamp(NightIntensity, 10, 60);
        }

        public ScreenSettings Clone()
        {
            ScreenSettings s = new ScreenSettings();
            s.NightModeEnabled = NightModeEnabled;
            s.NightIntensity = NightIntensity;
            return s;
        }
    }

    internal static class ScreenSettingsStore
    {
        private static string FilePath
        {
            get { return Path.Combine(StateStore.DataDirectory, "screen.ini"); }
        }

        public static ScreenSettings Load()
        {
            ScreenSettings settings = ScreenSettings.CreateDefault();
            try
            {
                if (!File.Exists(FilePath)) return settings;
                string[] lines = File.ReadAllLines(FilePath, Encoding.UTF8);
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i].Trim();
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = line.Substring(0, eq).Trim();
                    string value = line.Substring(eq + 1).Trim();
                    if (String.Equals(key, "night.enabled", StringComparison.OrdinalIgnoreCase))
                    {
                        bool parsed;
                        if (Boolean.TryParse(value, out parsed)) settings.NightModeEnabled = parsed;
                    }
                    else if (String.Equals(key, "night.intensity", StringComparison.OrdinalIgnoreCase))
                    {
                        int parsed;
                        if (Int32.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed)) settings.NightIntensity = parsed;
                    }
                }
            }
            catch
            {
            }
            settings.Sanitize();
            return settings;
        }

        public static void Save(ScreenSettings settings)
        {
            try
            {
                settings.Sanitize();
                Directory.CreateDirectory(StateStore.DataDirectory);
                string[] lines =
                {
                    "# XiaoXie screen settings. Values are local to this Windows account.",
                    "version=1",
                    "night.enabled=" + (settings.NightModeEnabled ? "true" : "false"),
                    "night.intensity=" + settings.NightIntensity.ToString(CultureInfo.InvariantCulture)
                };
                string tmp = FilePath + ".tmp";
                File.WriteAllLines(tmp, lines, new UTF8Encoding(false));
                if (File.Exists(FilePath))
                {
                    try
                    {
                        File.Replace(tmp, FilePath, null);
                    }
                    catch
                    {
                        File.Copy(tmp, FilePath, true);
                        File.Delete(tmp);
                    }
                }
                else
                {
                    File.Move(tmp, FilePath);
                }
            }
            catch
            {
            }
        }
    }

    internal sealed class WarmOverlayForm : Form
    {
        private double _overlayOpacity;

        public double OverlayOpacity
        {
            get { return _overlayOpacity; }
            set
            {
                _overlayOpacity = Math.Max(0.01, Math.Min(0.35, value));
                Opacity = _overlayOpacity;
            }
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x00080000; // WS_EX_LAYERED
                cp.ExStyle |= 0x00000020; // WS_EX_TRANSPARENT
                cp.ExStyle |= 0x00000080; // WS_EX_TOOLWINDOW
                cp.ExStyle |= 0x08000000; // WS_EX_NOACTIVATE
                return cp;
            }
        }

        public WarmOverlayForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            ControlBox = false;
            MaximizeBox = false;
            MinimizeBox = false;
            TopMost = true;
            BackColor = Color.FromArgb(255, 143, 54);
            Text = "XiaoXie Warm Overlay";
            Cursor = Cursors.Default;
            Opacity = 0.01;
        }
    }

    internal sealed class NightOverlayManager : IDisposable
    {
        private readonly List<WarmOverlayForm> _overlays = new List<WarmOverlayForm>();
        private string _screenSignature;
        private int _intensity;

        public bool Enabled { get; private set; }
        public int OverlayCount { get { return _overlays.Count; } }
        public int Intensity { get { return _intensity; } }

        public void SetEnabled(bool enabled, int intensity)
        {
            _intensity = MathUtil.Clamp(intensity, 10, 60);
            Enabled = enabled;
            if (enabled)
            {
                Rebuild();
            }
            else
            {
                CloseAll();
                _screenSignature = "";
            }
        }

        public void SetIntensity(int intensity)
        {
            _intensity = MathUtil.Clamp(intensity, 10, 60);
            double opacity = ComputeOpacity(_intensity);
            for (int i = 0; i < _overlays.Count; i++)
            {
                _overlays[i].OverlayOpacity = opacity;
            }
        }

        public void SyncToScreens()
        {
            if (!Enabled) return;
            string signature = BuildScreenSignature();
            if (!String.Equals(signature, _screenSignature, StringComparison.Ordinal))
            {
                Rebuild();
            }
        }

        public static double ComputeOpacity(int intensity)
        {
            int clamped = MathUtil.Clamp(intensity, 10, 60);
            return 0.04 + (clamped / 100.0) * 0.22;
        }

        private static string BuildScreenSignature()
        {
            Screen[] screens = Screen.AllScreens;
            StringBuilder builder = new StringBuilder();
            for (int i = 0; i < screens.Length; i++)
            {
                Rectangle r = screens[i].Bounds;
                builder.Append(screens[i].DeviceName).Append('|').Append(r.X).Append(',').Append(r.Y)
                    .Append(',').Append(r.Width).Append(',').Append(r.Height).Append(';');
            }
            return builder.ToString();
        }

        private void Rebuild()
        {
            CloseAll();
            Screen[] screens = Screen.AllScreens;
            double opacity = ComputeOpacity(_intensity);
            for (int i = 0; i < screens.Length; i++)
            {
                WarmOverlayForm overlay = new WarmOverlayForm();
                overlay.Bounds = screens[i].Bounds;
                overlay.OverlayOpacity = opacity;
                overlay.Show();
                _overlays.Add(overlay);
            }
            _screenSignature = BuildScreenSignature();
        }

        private void CloseAll()
        {
            for (int i = _overlays.Count - 1; i >= 0; i--)
            {
                try
                {
                    _overlays[i].Close();
                    _overlays[i].Dispose();
                }
                catch
                {
                }
            }
            _overlays.Clear();
        }

        public void Dispose()
        {
            CloseAll();
            Enabled = false;
            _screenSignature = "";
        }
    }

    internal sealed class DdcMonitorHandle
    {
        public IntPtr Handle;
        public uint Minimum;
        public uint Maximum;
        public string Description;
    }

    internal sealed class BrightnessController : IDisposable
    {
        private delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdc, ref RECT rect, IntPtr data);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct PHYSICAL_MONITOR
        {
            public IntPtr hPhysicalMonitor;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string szPhysicalMonitorDescription;
        }

        [DllImport("user32.dll")]
        private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorEnumProc proc, IntPtr data);

        [DllImport("dxva2.dll", SetLastError = true)]
        private static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr hMonitor, out uint count);

        [DllImport("dxva2.dll", SetLastError = true)]
        private static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr hMonitor, uint count, [Out] PHYSICAL_MONITOR[] monitors);

        [DllImport("dxva2.dll", SetLastError = true)]
        private static extern bool GetMonitorBrightness(IntPtr hMonitor, out uint minimum, out uint current, out uint maximum);

        [DllImport("dxva2.dll", SetLastError = true)]
        private static extern bool SetMonitorBrightness(IntPtr hMonitor, uint brightness);

        [DllImport("dxva2.dll", SetLastError = true)]
        private static extern bool DestroyPhysicalMonitors(uint count, [In] PHYSICAL_MONITOR[] monitors);

        private readonly List<DdcMonitorHandle> _ddc = new List<DdcMonitorHandle>();
        private bool _wmiMode;
        private string _lastError;

        public bool IsSupported { get; private set; }
        public int CurrentPercent { get; private set; }
        public int InitialPercent { get; private set; }
        public string InterfaceName { get; private set; }
        public string MonitorSummary { get; private set; }
        public string LastError { get { return _lastError ?? ""; } }

        public BrightnessController()
        {
            IsSupported = false;
            CurrentPercent = 80;
            InitialPercent = 80;
            InterfaceName = "";
            MonitorSummary = "";
            _lastError = "";
        }

        public bool Refresh()
        {
            ReleaseDdc();
            _wmiMode = false;
            _lastError = "";
            List<int> values = new List<int>();
            CollectDdcMonitors(values);
            if (_ddc.Count > 0 && values.Count > 0)
            {
                IsSupported = true;
                CurrentPercent = Average(values);
                InitialPercent = CurrentPercent;
                InterfaceName = "DDC/CI";
                MonitorSummary = _ddc.Count.ToString(CultureInfo.InvariantCulture) + " 台显示器";
                return true;
            }

            int wmiValue;
            int wmiCount;
            if (TryReadWmi(out wmiValue, out wmiCount))
            {
                _wmiMode = true;
                IsSupported = true;
                CurrentPercent = wmiValue;
                InitialPercent = wmiValue;
                InterfaceName = "Windows 系统亮度";
                MonitorSummary = wmiCount.ToString(CultureInfo.InvariantCulture) + " 台显示器";
                return true;
            }

            IsSupported = false;
            InterfaceName = "";
            MonitorSummary = "";
            if (String.IsNullOrEmpty(_lastError))
                _lastError = "没有检测到支持 DDC/CI 或 Windows 系统亮度接口的可控显示器。";
            return false;
        }

        public bool SetBrightness(int percent)
        {
            int target = MathUtil.Clamp(percent, 5, 100);
            if (!IsSupported)
            {
                if (!Refresh()) return false;
            }

            bool ok = ApplyInternal(target);
            if (!ok)
            {
                if (Refresh() && IsSupported) ok = ApplyInternal(target);
            }
            if (ok)
            {
                CurrentPercent = target;
                _lastError = "";
            }
            else if (String.IsNullOrEmpty(_lastError))
            {
                _lastError = "显示器没有接受亮度调整，请确认显示器菜单已开启 DDC/CI。";
            }
            return ok;
        }

        internal static int MapPercent(uint minimum, uint maximum, int percent)
        {
            int p = MathUtil.Clamp(percent, 0, 100);
            if (maximum <= minimum) return (int)minimum;
            return (int)(minimum + (uint)Math.Round((maximum - minimum) * (p / 100.0)));
        }

        private bool ApplyInternal(int percent)
        {
            if (_wmiMode) return TrySetWmi(percent);
            int success = 0;
            for (int i = 0; i < _ddc.Count; i++)
            {
                DdcMonitorHandle monitor = _ddc[i];
                uint value = (uint)MapPercent(monitor.Minimum, monitor.Maximum, percent);
                if (SetMonitorBrightness(monitor.Handle, value)) success++;
            }
            if (success == 0)
            {
                int error = Marshal.GetLastWin32Error();
                _lastError = "SetMonitorBrightness failed: " + error.ToString(CultureInfo.InvariantCulture);
                return false;
            }
            return true;
        }

        private void CollectDdcMonitors(List<int> values)
        {
            try
            {
                EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, delegate(IntPtr hMonitor, IntPtr hdc, ref RECT rect, IntPtr data)
                {
                    uint count;
                    if (!GetNumberOfPhysicalMonitorsFromHMONITOR(hMonitor, out count) || count == 0) return true;
                    PHYSICAL_MONITOR[] monitors = new PHYSICAL_MONITOR[count];
                    if (!GetPhysicalMonitorsFromHMONITOR(hMonitor, count, monitors)) return true;
                    for (int i = 0; i < monitors.Length; i++)
                    {
                        uint minimum;
                        uint current;
                        uint maximum;
                        if (GetMonitorBrightness(monitors[i].hPhysicalMonitor, out minimum, out current, out maximum) && maximum > minimum)
                        {
                            DdcMonitorHandle handle = new DdcMonitorHandle();
                            handle.Handle = monitors[i].hPhysicalMonitor;
                            handle.Minimum = minimum;
                            handle.Maximum = maximum;
                            handle.Description = monitors[i].szPhysicalMonitorDescription ?? "";
                            _ddc.Add(handle);
                            double ratio = (current - minimum) / (double)(maximum - minimum);
                            values.Add(MathUtil.Clamp((int)Math.Round(ratio * 100.0), 0, 100));
                        }
                        else
                        {
                            DestroyOne(monitors[i]);
                        }
                    }
                    return true;
                }, IntPtr.Zero);
            }
            catch (Exception ex)
            {
                _lastError = ex.Message;
            }
        }

        private static void DestroyOne(PHYSICAL_MONITOR monitor)
        {
            try
            {
                DestroyPhysicalMonitors(1, new PHYSICAL_MONITOR[] { monitor });
            }
            catch
            {
            }
        }

        private static bool TryReadWmi(out int current, out int count)
        {
            current = 80;
            count = 0;
            int sum = 0;
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher("root\\WMI", "SELECT CurrentBrightness FROM WmiMonitorBrightness"))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementObject item in results)
                    {
                        try
                        {
                            object raw = item["CurrentBrightness"];
                            if (raw != null)
                            {
                                sum += MathUtil.Clamp(Convert.ToInt32(raw, CultureInfo.InvariantCulture), 0, 100);
                                count++;
                            }
                        }
                        finally
                        {
                            item.Dispose();
                        }
                    }
                }
            }
            catch
            {
                count = 0;
                return false;
            }
            if (count == 0) return false;
            current = MathUtil.Clamp((int)Math.Round(sum / (double)count), 0, 100);
            return true;
        }

        private static bool TrySetWmi(int percent)
        {
            int success = 0;
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher("root\\WMI", "SELECT * FROM WmiMonitorBrightnessMethods"))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementObject item in results)
                    {
                        try
                        {
                            item.InvokeMethod("WmiSetBrightness", new object[] { (uint)1, (byte)MathUtil.Clamp(percent, 0, 100) });
                            success++;
                        }
                        finally
                        {
                            item.Dispose();
                        }
                    }
                }
            }
            catch
            {
                return false;
            }
            return success > 0;
        }

        private static int Average(List<int> values)
        {
            if (values == null || values.Count == 0) return 80;
            int sum = 0;
            for (int i = 0; i < values.Count; i++) sum += values[i];
            return MathUtil.Clamp((int)Math.Round(sum / (double)values.Count), 0, 100);
        }

        private void ReleaseDdc()
        {
            for (int i = 0; i < _ddc.Count; i++)
            {
                PHYSICAL_MONITOR monitor = new PHYSICAL_MONITOR();
                monitor.hPhysicalMonitor = _ddc[i].Handle;
                DestroyOne(monitor);
            }
            _ddc.Clear();
        }

        public void Dispose()
        {
            ReleaseDdc();
        }
    }

    internal sealed class ScreenController : IDisposable
    {
        public BrightnessController Brightness { get; private set; }
        public NightOverlayManager Night { get; private set; }

        public ScreenController()
        {
            Brightness = new BrightnessController();
            Night = new NightOverlayManager();
        }

        public void OnTimer()
        {
            Night.SyncToScreens();
        }

        public void Dispose()
        {
            Night.Dispose();
            Brightness.Dispose();
        }
    }
}
