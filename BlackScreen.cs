using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Management;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("BlackScreen")]
[assembly: AssemblyDescription("Dual-monitor pure black overlay with WMI & DDC/CI backlight dimming (no Modern Standby sleep)")]
[assembly: AssemblyProduct("BlackScreen")]
[assembly: AssemblyVersion("1.1.0.0")]
[assembly: AssemblyFileVersion("1.1.0.0")]

namespace BlackScreenTool
{
    internal static class NativeMethods
    {
        public static readonly IntPtr DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2 = new IntPtr(-4);
        public static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        public const uint SWP_SHOWWINDOW = 0x0040;

        public const int WM_KEYDOWN = 0x0100;
        public const int WM_SYSKEYDOWN = 0x0104;
        public const int WM_HOTKEY = 0x0312;
        public const int WM_POWERBROADCAST = 0x0218;
        public const int PBT_POWERSETTINGCHANGE = 0x8013;
        public const int DEVICE_NOTIFY_WINDOW_HANDLE = 0x00000000;

        public const uint MOD_ALT = 0x0001;
        public const uint MOD_CONTROL = 0x0002;
        public const uint MOD_SHIFT = 0x0004;
        public const uint MOD_WIN = 0x0008;
        public const uint MOD_NOREPEAT = 0x4000;

        // GUID_CONSOLE_DISPLAY_STATE: 0 = Off, 1 = On, 2 = Dimmed
        public static Guid GUID_CONSOLE_DISPLAY_STATE = new Guid("6FE69556-704A-47A0-8F24-C28D936FDA47");

        public const uint ES_CONTINUOUS = 0x80000000;
        public const uint ES_SYSTEM_REQUIRED = 0x00000001;
        public const uint ES_DISPLAY_REQUIRED = 0x00000002;

        public delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdcMonitor, ref RECT lprcMonitor, IntPtr dwData);

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT
        {
            public int Left, Top, Right, Bottom;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct MONITORINFOEX
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public uint dwFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string szDevice;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct PHYSICAL_MONITOR
        {
            public IntPtr hPhysicalMonitor;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string szPhysicalMonitorDescription;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        public struct POWERBROADCAST_SETTING
        {
            public Guid PowerSetting;
            public uint DataLength;
            public byte Data;
        }

        [DllImport("user32.dll")]
        public static extern bool SetProcessDpiAwarenessContext(IntPtr dpiFlag);

        [DllImport("user32.dll")]
        public static extern bool SetProcessDPIAware();

        [DllImport("user32.dll")]
        public static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr lprcClip, MonitorEnumProc lpfnEnum, IntPtr dwData);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFOEX lpmi);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr RegisterPowerSettingNotification(IntPtr hRecipient, ref Guid PowerSettingGuid, int Flags);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool UnregisterPowerSettingNotification(IntPtr Handle);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern uint SetThreadExecutionState(uint esFlags);

        [DllImport("dxva2.dll", SetLastError = true)]
        public static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr hMonitor, out uint pdwNumberOfPhysicalMonitors);

        [DllImport("dxva2.dll", SetLastError = true)]
        public static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr hMonitor, uint dwPhysicalMonitorArraySize, [Out] PHYSICAL_MONITOR[] pPhysicalMonitorArray);

        [DllImport("dxva2.dll", SetLastError = true)]
        public static extern bool DestroyPhysicalMonitors(uint dwPhysicalMonitorArraySize, PHYSICAL_MONITOR[] pPhysicalMonitorArray);

        [DllImport("dxva2.dll", SetLastError = true)]
        public static extern bool GetMonitorBrightness(IntPtr hMonitor, out uint pdwMinimumBrightness, out uint pdwCurrentBrightness, out uint pdwMaximumBrightness);

        [DllImport("dxva2.dll", SetLastError = true)]
        public static extern bool SetMonitorBrightness(IntPtr hMonitor, uint dwNewBrightness);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool DestroyIcon(IntPtr hIcon);
    }

    internal sealed class SavedDdcMonitor
    {
        public string DeviceKey;
        public string Description;
        public uint Brightness;
    }

    internal static class HotkeyFormatter
    {
        public static string Format(uint modifiers, Keys key)
        {
            var parts = new List<string>();
            if ((modifiers & NativeMethods.MOD_CONTROL) != 0) parts.Add("Ctrl");
            if ((modifiers & NativeMethods.MOD_ALT) != 0) parts.Add("Alt");
            if ((modifiers & NativeMethods.MOD_SHIFT) != 0) parts.Add("Shift");
            if ((modifiers & NativeMethods.MOD_WIN) != 0) parts.Add("Win");
            parts.Add(FormatKeyName(key));
            return string.Join(" + ", parts.ToArray());
        }

        private static string FormatKeyName(Keys key)
        {
            if (key >= Keys.D0 && key <= Keys.D9)
            {
                return ((char)('0' + (key - Keys.D0))).ToString();
            }
            return key.ToString();
        }
    }

    internal sealed class BrightnessController : IDisposable
    {
        private static readonly int[] RetryDelaysMs = new[] { 500, 1500, 3000 };

        private static readonly string RecoveryDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "BlackScreenTool");
        private static readonly string RecoveryFilePath = Path.Combine(RecoveryDir, "recovery.dat");

        // Short lock: only guards _desiredDimmed, _desiredDimDdc, _generation, _stopping, _lastStatus
        private readonly object _stateLock = new object();
        // I/O lock: only guards _wmiSaved, _ddcSaved, _currentlyDimmed, recovery file, and WMI/DDC-CI calls
        // Strict lock order: _ioLock -> _stateLock (never reversed)
        private readonly object _ioLock = new object();

        private readonly AutoResetEvent _signal = new AutoResetEvent(false);
        private readonly Thread _worker;

        private readonly Dictionary<string, byte> _wmiSaved = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase);
        private readonly List<SavedDdcMonitor> _ddcSaved = new List<SavedDdcMonitor>();

        private bool _desiredDimmed = false;
        private bool _desiredDimWmi = true;
        private bool _desiredDimDdc = true;
        private bool _currentlyDimmed = false;
        private long _generation = 0;
        private bool _probeRequested = false;
        private bool _probeCompleted = false;
        private bool _wmiSupported = false;
        private string[] _ddcMonitorNames = new string[0];
        private bool _stopping = false;
        private bool _disposed = false;
        private string _lastStatus = "正常";

        public string LastStatus
        {
            get { lock (_stateLock) { return _lastStatus; } }
        }

        public void GetCapabilities(out bool probeCompleted, out bool wmiSupported, out string[] ddcMonitorNames)
        {
            lock (_stateLock)
            {
                probeCompleted = _probeCompleted;
                wmiSupported = _wmiSupported;
                ddcMonitorNames = _ddcMonitorNames;
            }
        }

        public void ProbeCapabilitiesAsync()
        {
            lock (_stateLock)
            {
                if (_stopping) return;
                _probeRequested = true;
            }
            try { _signal.Set(); } catch (ObjectDisposedException) { }
        }

        private void SetStatus(string status)
        {
            lock (_stateLock)
            {
                _lastStatus = status;
            }
        }

        public BrightnessController()
        {
            _worker = new Thread(WorkerLoop)
            {
                IsBackground = true,
                Name = "BrightnessWorker"
            };
            _worker.Start();
        }

        // Called on startup: if a previous instance was force-killed while dimmed, recover saved brightness
        public bool RecoverFromCrashIfNeeded()
        {
            bool loaded = false;
            lock (_ioLock)
            {
                loaded = LoadRecoveryFileLocked();
            }

            if (loaded)
            {
                RequestRestoreAsync();
            }
            return loaded;
        }

        public void RequestDimAsync(bool dimInternalWmi, bool dimExternalDdc)
        {
            lock (_stateLock)
            {
                if (_stopping) return;
                _desiredDimmed = true;
                _desiredDimWmi = dimInternalWmi;
                _desiredDimDdc = dimExternalDdc;
                _generation++;
            }
            try { _signal.Set(); } catch (ObjectDisposedException) { }
        }

        public void RequestRestoreAsync()
        {
            lock (_stateLock)
            {
                if (_stopping) return;
                _desiredDimmed = false;
                _generation++;
            }
            try { _signal.Set(); } catch (ObjectDisposedException) { }
        }

        public void RestoreSyncForShutdown()
        {
            lock (_stateLock)
            {
                _desiredDimmed = false;
                _generation++;
            }
            try { _signal.Set(); } catch (ObjectDisposedException) { }

            lock (_ioLock)
            {
                try
                {
                    RestoreWmiLocked();
                    bool ddcDone = RestoreDdcOnceLocked();
                    _currentlyDimmed = false;
                    if (_wmiSaved.Count == 0 && ddcDone)
                    {
                        DeleteRecoveryFileLocked();
                    }
                    else
                    {
                        SaveRecoveryFileLocked();
                    }
                }
                catch (Exception ex)
                {
                    SetStatus("退出還原異常: " + ex.Message);
                }
            }
        }

        private void WorkerLoop()
        {
            long processedGen = 0;
            while (true)
            {
                bool hasGenWork;
                bool doProbe = false;
                bool wantDim;
                bool wantWmi;
                bool wantDdc;
                long gen;

                lock (_stateLock)
                {
                    if (_stopping) return;
                    hasGenWork = (_generation != processedGen);
                    wantDim = _desiredDimmed;
                    wantWmi = _desiredDimWmi;
                    wantDdc = _desiredDimDdc;
                    gen = _generation;

                    if (!hasGenWork && _probeRequested && !_desiredDimmed)
                    {
                        _probeRequested = false;
                        doProbe = true;
                    }
                }

                if (hasGenWork)
                {
                    processedGen = gen;
                    if (wantDim)
                    {
                        ExecuteDim(gen, wantWmi, wantDdc);
                    }
                    else
                    {
                        ExecuteRestoreWithRetry(gen);
                    }
                    continue;
                }

                if (doProbe)
                {
                    ExecuteProbe();
                    continue;
                }

                try
                {
                    _signal.WaitOne();
                }
                catch (ObjectDisposedException)
                {
                    return;
                }
            }
        }

        private void ExecuteProbe()
        {
            bool wmiOk = false;
            var ddcNames = new List<string>();

            lock (_ioLock)
            {
                if (_currentlyDimmed) return;

                // 1. Read-only probe for WMI internal brightness
                try
                {
                    using (var searcher = new ManagementObjectSearcher(@"root\wmi", "SELECT Active FROM WmiMonitorBrightness WHERE Active = True"))
                    using (var results = searcher.Get())
                    {
                        foreach (ManagementObject obj in results)
                        {
                            using (obj)
                            {
                                wmiOk = true;
                                break;
                            }
                        }
                    }
                }
                catch
                {
                    wmiOk = false;
                }

                // 2. Read-only probe for DDC/CI external monitors
                try
                {
                    NativeMethods.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr hMon, IntPtr hdc, ref NativeMethods.RECT rect, IntPtr data) =>
                    {
                        uint count = 0;
                        if (NativeMethods.GetNumberOfPhysicalMonitorsFromHMONITOR(hMon, out count) && count > 0)
                        {
                            var pms = new NativeMethods.PHYSICAL_MONITOR[count];
                            if (NativeMethods.GetPhysicalMonitorsFromHMONITOR(hMon, count, pms))
                            {
                                try
                                {
                                    for (int i = 0; i < count; i++)
                                    {
                                        uint minB, curB, maxB;
                                        if (NativeMethods.GetMonitorBrightness(pms[i].hPhysicalMonitor, out minB, out curB, out maxB))
                                        {
                                            string desc = (pms[i].szPhysicalMonitorDescription ?? string.Empty).Trim();
                                            if (string.IsNullOrEmpty(desc)) desc = "外接螢幕";
                                            ddcNames.Add(desc);
                                        }
                                    }
                                }
                                finally
                                {
                                    NativeMethods.DestroyPhysicalMonitors(count, pms);
                                }
                            }
                        }
                        return true;
                    }, IntPtr.Zero);
                }
                catch { }
            }

            lock (_stateLock)
            {
                _probeCompleted = true;
                _wmiSupported = wmiOk;
                _ddcMonitorNames = ddcNames.ToArray();
            }
        }

        private bool IsStale(long gen)
        {
            lock (_stateLock)
            {
                return _stopping || _generation != gen;
            }
        }

        private void ExecuteDim(long gen, bool dimInternalWmi, bool dimExternalDdc)
        {
            lock (_ioLock)
            {
                if (_currentlyDimmed || IsStale(gen)) return;

                // 1. Read and dim internal laptop panel via WMI (if enabled)
                if (dimInternalWmi)
                {
                    try
                    {
                        using (var searcher = new ManagementObjectSearcher(@"root\wmi", "SELECT InstanceName, CurrentBrightness FROM WmiMonitorBrightness WHERE Active = True"))
                        using (var results = searcher.Get())
                        {
                            foreach (ManagementObject obj in results)
                            {
                                using (obj)
                                {
                                    string inst = Convert.ToString(obj["InstanceName"]);
                                    byte cur = Convert.ToByte(obj["CurrentBrightness"]);
                                    if (!string.IsNullOrEmpty(inst) && !_wmiSaved.ContainsKey(inst))
                                    {
                                        _wmiSaved[inst] = cur;
                                    }
                                }
                            }
                        }

                        if (!IsStale(gen) && _wmiSaved.Count > 0)
                        {
                            SaveRecoveryFileLocked();
                            SetWmiBrightness(null, 0);
                        }
                    }
                    catch (Exception ex)
                    {
                        string msg = "WMI 調暗失敗: " + ex.Message;
                        SetStatus(msg);
                        Trace.WriteLine(msg);
                    }
                }

                if (IsStale(gen))
                {
                    RestoreWmiLocked();
                    if (_wmiSaved.Count == 0 && _ddcSaved.Count == 0) DeleteRecoveryFileLocked();
                    return;
                }

                // 2. Read and dim external monitors via DDC/CI (if enabled)
                if (dimExternalDdc)
                {
                    try
                    {
                        NativeMethods.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr hMon, IntPtr hdc, ref NativeMethods.RECT rect, IntPtr data) =>
                        {
                            if (IsStale(gen)) return false;

                            string devName = GetSafeDeviceName(hMon);
                            uint count = 0;
                            if (NativeMethods.GetNumberOfPhysicalMonitorsFromHMONITOR(hMon, out count) && count > 0)
                            {
                                var pms = new NativeMethods.PHYSICAL_MONITOR[count];
                                if (NativeMethods.GetPhysicalMonitorsFromHMONITOR(hMon, count, pms))
                                {
                                    try
                                    {
                                        for (int i = 0; i < count; i++)
                                        {
                                            if (IsStale(gen)) break;

                                            uint minB, curB, maxB;
                                            if (NativeMethods.GetMonitorBrightness(pms[i].hPhysicalMonitor, out minB, out curB, out maxB))
                                            {
                                                string devKey = devName + "|" + i;
                                                string desc = pms[i].szPhysicalMonitorDescription ?? string.Empty;
                                                bool alreadySaved = false;
                                                foreach (var existing in _ddcSaved)
                                                {
                                                    if (string.Equals(existing.DeviceKey, devKey, StringComparison.OrdinalIgnoreCase))
                                                    {
                                                        alreadySaved = true;
                                                        break;
                                                    }
                                                }

                                                if (!alreadySaved)
                                                {
                                                    _ddcSaved.Add(new SavedDdcMonitor
                                                    {
                                                        DeviceKey = devKey,
                                                        Description = desc,
                                                        Brightness = curB
                                                    });
                                                    SaveRecoveryFileLocked();
                                                }

                                                if (!NativeMethods.SetMonitorBrightness(pms[i].hPhysicalMonitor, minB))
                                                {
                                                    string msg = "DDC/CI 調暗失敗 (err=" + Marshal.GetLastWin32Error() + ")";
                                                    SetStatus(msg);
                                                    Trace.WriteLine(msg);
                                                }
                                            }
                                        }
                                    }
                                    finally
                                    {
                                        NativeMethods.DestroyPhysicalMonitors(count, pms);
                                    }
                                }
                            }
                            return true;
                        }, IntPtr.Zero);
                    }
                    catch (Exception ex)
                    {
                        string msg = "DDC/CI 調暗異常: " + ex.Message;
                        SetStatus(msg);
                        Trace.WriteLine(msg);
                    }
                }

                if (IsStale(gen))
                {
                    RestoreWmiLocked();
                    bool ddcDone = RestoreDdcOnceLocked();
                    _currentlyDimmed = false;
                    if (_wmiSaved.Count == 0 && ddcDone) DeleteRecoveryFileLocked();
                    else SaveRecoveryFileLocked();
                    return;
                }

                _currentlyDimmed = true;
                SetStatus("正常");
            }
        }

        private void ExecuteRestoreWithRetry(long gen)
        {
            bool ddcPending;
            lock (_ioLock)
            {
                _currentlyDimmed = false;
                RestoreWmiLocked();
                ddcPending = !RestoreDdcOnceLocked();
                if (_wmiSaved.Count == 0 && !ddcPending)
                {
                    DeleteRecoveryFileLocked();
                }
                else
                {
                    SaveRecoveryFileLocked();
                }
            }

            // Retry failed DDC/CI restores (e.g. external monitor relinking after S0 wake)
            for (int attempt = 0; ddcPending && attempt < RetryDelaysMs.Length; attempt++)
            {
                if (IsStale(gen)) return;

                try
                {
                    if (_signal.WaitOne(RetryDelaysMs[attempt]))
                    {
                        return;
                    }
                }
                catch (ObjectDisposedException)
                {
                    return;
                }

                if (IsStale(gen)) return;

                lock (_ioLock)
                {
                    ddcPending = !RestoreDdcOnceLocked();
                    if (_wmiSaved.Count == 0 && !ddcPending)
                    {
                        DeleteRecoveryFileLocked();
                    }
                    else
                    {
                        SaveRecoveryFileLocked();
                    }
                }
            }

            if (!ddcPending)
            {
                SetStatus("正常");
            }
            else
            {
                string msg = "外接螢幕 DDC/CI 還原重試後仍失敗";
                SetStatus(msg);
                Trace.WriteLine(msg);
            }
        }

        private void RestoreWmiLocked()
        {
            if (_wmiSaved.Count == 0) return;
            var remaining = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase);
            foreach (var kv in _wmiSaved)
            {
                try
                {
                    SetWmiBrightness(kv.Key, kv.Value);
                }
                catch (Exception ex)
                {
                    remaining[kv.Key] = kv.Value;
                    string msg = "WMI 還原失敗: " + ex.Message;
                    SetStatus(msg);
                    Trace.WriteLine(msg);
                }
            }
            _wmiSaved.Clear();
            foreach (var kv in remaining)
            {
                _wmiSaved[kv.Key] = kv.Value;
            }
        }

        private bool RestoreDdcOnceLocked()
        {
            if (_ddcSaved.Count == 0) return true;

            var restoredItems = new HashSet<SavedDdcMonitor>();
            var usedMonitors = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            try
            {
                NativeMethods.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr hMon, IntPtr hdc, ref NativeMethods.RECT rect, IntPtr data) =>
                {
                    string devName = GetSafeDeviceName(hMon);
                    uint count = 0;
                    if (NativeMethods.GetNumberOfPhysicalMonitorsFromHMONITOR(hMon, out count) && count > 0)
                    {
                        var pms = new NativeMethods.PHYSICAL_MONITOR[count];
                        if (NativeMethods.GetPhysicalMonitorsFromHMONITOR(hMon, count, pms))
                        {
                            try
                            {
                                for (int i = 0; i < count; i++)
                                {
                                    string key = devName + "|" + i;
                                    string desc = pms[i].szPhysicalMonitorDescription ?? string.Empty;

                                    SavedDdcMonitor match = null;
                                    foreach (var item in _ddcSaved)
                                    {
                                        if (!restoredItems.Contains(item) &&
                                            string.Equals(item.DeviceKey, key, StringComparison.OrdinalIgnoreCase))
                                        {
                                            match = item;
                                            break;
                                        }
                                    }

                                    if (match == null && !string.IsNullOrEmpty(desc) && !usedMonitors.Contains(key))
                                    {
                                        foreach (var item in _ddcSaved)
                                        {
                                            if (!restoredItems.Contains(item) &&
                                                string.Equals(item.Description, desc, StringComparison.OrdinalIgnoreCase))
                                            {
                                                match = item;
                                                break;
                                            }
                                        }
                                    }

                                    if (match != null)
                                    {
                                        if (NativeMethods.SetMonitorBrightness(pms[i].hPhysicalMonitor, match.Brightness))
                                        {
                                            restoredItems.Add(match);
                                            usedMonitors.Add(key);
                                        }
                                        else
                                        {
                                            string msg = "DDC/CI 還原失敗 (err=" + Marshal.GetLastWin32Error() + ")";
                                            SetStatus(msg);
                                            Trace.WriteLine(msg);
                                        }
                                    }
                                }
                            }
                            finally
                            {
                                NativeMethods.DestroyPhysicalMonitors(count, pms);
                            }
                        }
                    }
                    return true;
                }, IntPtr.Zero);
            }
            catch (Exception ex)
            {
                string msg = "DDC/CI 還原異常: " + ex.Message;
                SetStatus(msg);
                Trace.WriteLine(msg);
            }

            _ddcSaved.RemoveAll(item => restoredItems.Contains(item));
            return _ddcSaved.Count == 0;
        }

        private void SaveRecoveryFileLocked()
        {
            try
            {
                if (_wmiSaved.Count == 0 && _ddcSaved.Count == 0)
                {
                    DeleteRecoveryFileLocked();
                    return;
                }

                Directory.CreateDirectory(RecoveryDir);
                var sb = new StringBuilder();
                foreach (var kv in _wmiSaved)
                {
                    sb.Append("WMI|")
                      .Append(Convert.ToBase64String(Encoding.UTF8.GetBytes(kv.Key)))
                      .Append('|')
                      .Append(kv.Value)
                      .AppendLine();
                }
                foreach (var item in _ddcSaved)
                {
                    sb.Append("DDC|")
                      .Append(Convert.ToBase64String(Encoding.UTF8.GetBytes(item.DeviceKey ?? string.Empty)))
                      .Append('|')
                      .Append(Convert.ToBase64String(Encoding.UTF8.GetBytes(item.Description ?? string.Empty)))
                      .Append('|')
                      .Append(item.Brightness)
                      .AppendLine();
                }

                string tmpPath = RecoveryFilePath + ".tmp";
                File.WriteAllText(tmpPath, sb.ToString(), Encoding.UTF8);
                if (File.Exists(RecoveryFilePath))
                {
                    File.Replace(tmpPath, RecoveryFilePath, null);
                }
                else
                {
                    File.Move(tmpPath, RecoveryFilePath);
                }
            }
            catch (Exception ex)
            {
                Trace.WriteLine("SaveRecoveryFile failed: " + ex.Message);
            }
        }

        private bool LoadRecoveryFileLocked()
        {
            try
            {
                if (!File.Exists(RecoveryFilePath)) return false;
                string[] lines = File.ReadAllLines(RecoveryFilePath, Encoding.UTF8);
                bool any = false;
                foreach (string rawLine in lines)
                {
                    string line = rawLine.Trim();
                    if (string.IsNullOrEmpty(line)) continue;
                    string[] parts = line.Split('|');
                    if (parts.Length == 3 && parts[0] == "WMI")
                    {
                        string inst = Encoding.UTF8.GetString(Convert.FromBase64String(parts[1]));
                        byte b;
                        if (!string.IsNullOrEmpty(inst) && byte.TryParse(parts[2], out b))
                        {
                            _wmiSaved[inst] = b;
                            any = true;
                        }
                    }
                    else if (parts.Length == 4 && parts[0] == "DDC")
                    {
                        string devKey = Encoding.UTF8.GetString(Convert.FromBase64String(parts[1]));
                        string desc = Encoding.UTF8.GetString(Convert.FromBase64String(parts[2]));
                        uint b;
                        if (uint.TryParse(parts[3], out b))
                        {
                            _ddcSaved.Add(new SavedDdcMonitor
                            {
                                DeviceKey = devKey,
                                Description = desc,
                                Brightness = b
                            });
                            any = true;
                        }
                    }
                }
                if (!any)
                {
                    DeleteRecoveryFileLocked();
                }
                return any;
            }
            catch (Exception ex)
            {
                Trace.WriteLine("LoadRecoveryFile failed: " + ex.Message);
                DeleteRecoveryFileLocked();
                return false;
            }
        }

        private static void DeleteRecoveryFileLocked()
        {
            try
            {
                if (File.Exists(RecoveryFilePath))
                {
                    File.Delete(RecoveryFilePath);
                }
            }
            catch { }
        }

        private static string GetSafeDeviceName(IntPtr hMon)
        {
            var mi = new NativeMethods.MONITORINFOEX();
            mi.cbSize = Marshal.SizeOf(typeof(NativeMethods.MONITORINFOEX));
            if (NativeMethods.GetMonitorInfo(hMon, ref mi) && !string.IsNullOrEmpty(mi.szDevice))
            {
                return mi.szDevice;
            }
            return "HMON_" + hMon.ToInt64();
        }

        private static void SetWmiBrightness(string targetInstance, byte level)
        {
            using (var searcher = new ManagementObjectSearcher(@"root\wmi", "SELECT * FROM WmiMonitorBrightnessMethods WHERE Active = True"))
            using (var results = searcher.Get())
            {
                foreach (ManagementObject obj in results)
                {
                    using (obj)
                    {
                        string inst = Convert.ToString(obj["InstanceName"]);
                        if (targetInstance == null || string.Equals(inst, targetInstance, StringComparison.OrdinalIgnoreCase))
                        {
                            obj.InvokeMethod("WmiSetBrightness", new object[] { (uint)0, level });
                        }
                    }
                }
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            lock (_stateLock)
            {
                _stopping = true;
                _desiredDimmed = false;
                _generation++;
            }
            try { _signal.Set(); } catch (ObjectDisposedException) { }

            RestoreSyncForShutdown();

            bool exited = false;
            try { exited = _worker.Join(1000); } catch { }
            if (exited)
            {
                _signal.Dispose();
            }
        }
    }

    internal sealed class AppMessageWindow : NativeWindow, IDisposable
    {
        public const int HotkeyId = 0xB501;

        private readonly Action _onHotkey;
        private readonly Action _onDisplayTurnedOn;
        private IntPtr _powerNotifyHandle = IntPtr.Zero;
        private bool _hotkeyRegistered = false;
        private int _lastDisplayState = -1;
        private bool _disposed = false;

        public AppMessageWindow(Action onHotkey, Action onDisplayTurnedOn)
        {
            _onHotkey = onHotkey;
            _onDisplayTurnedOn = onDisplayTurnedOn;
            CreateHandle(new CreateParams());

            Guid guid = NativeMethods.GUID_CONSOLE_DISPLAY_STATE;
            _powerNotifyHandle = NativeMethods.RegisterPowerSettingNotification(
                Handle,
                ref guid,
                NativeMethods.DEVICE_NOTIFY_WINDOW_HANDLE);
        }

        public bool RegisterAppHotkey(uint modifiers, Keys key, out int errorCode)
        {
            UnregisterAppHotkey();
            errorCode = 0;
            bool ok = NativeMethods.RegisterHotKey(Handle, HotkeyId, modifiers | NativeMethods.MOD_NOREPEAT, (uint)key);
            if (ok)
            {
                _hotkeyRegistered = true;
                return true;
            }
            errorCode = Marshal.GetLastWin32Error();
            return false;
        }

        public void UnregisterAppHotkey()
        {
            if (_hotkeyRegistered && Handle != IntPtr.Zero)
            {
                NativeMethods.UnregisterHotKey(Handle, HotkeyId);
                _hotkeyRegistered = false;
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == NativeMethods.WM_HOTKEY && m.WParam.ToInt32() == HotkeyId)
            {
                if (_onHotkey != null) _onHotkey();
                return;
            }

            if (m.Msg == NativeMethods.WM_POWERBROADCAST && m.WParam.ToInt32() == NativeMethods.PBT_POWERSETTINGCHANGE && m.LParam != IntPtr.Zero)
            {
                try
                {
                    var setting = (NativeMethods.POWERBROADCAST_SETTING)Marshal.PtrToStructure(m.LParam, typeof(NativeMethods.POWERBROADCAST_SETTING));
                    if (setting.PowerSetting == NativeMethods.GUID_CONSOLE_DISPLAY_STATE && setting.DataLength >= 1)
                    {
                        int newState = setting.Data;
                        if (_lastDisplayState == 0 && newState == 1)
                        {
                            if (_onDisplayTurnedOn != null) _onDisplayTurnedOn();
                        }
                        _lastDisplayState = newState;
                    }
                }
                catch { }
            }

            base.WndProc(ref m);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            UnregisterAppHotkey();

            if (_powerNotifyHandle != IntPtr.Zero)
            {
                NativeMethods.UnregisterPowerSettingNotification(_powerNotifyHandle);
                _powerNotifyHandle = IntPtr.Zero;
            }
            if (Handle != IntPtr.Zero)
            {
                DestroyHandle();
            }
        }
    }

    internal sealed class BlackOverlayForm : Form
    {
        private readonly Action _onWake;

        public BlackOverlayForm(Rectangle bounds, Cursor blankCursor, Action onWake)
        {
            _onWake = onWake;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Color.Black;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            KeyPreview = true;
            Cursor = blankCursor;
            Location = bounds.Location;
            Size = bounds.Size;

            MouseDown += (s, e) => { if (_onWake != null) _onWake(); };
            KeyDown += (s, e) =>
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                if (_onWake != null) _onWake();
            };
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == NativeMethods.WM_KEYDOWN || m.Msg == NativeMethods.WM_SYSKEYDOWN)
            {
                // Ignore auto-repeat keystrokes (bit 30 of lParam) so holding the trigger hotkey never self-wakes
                if ((m.LParam.ToInt64() & 0x40000000L) != 0)
                {
                    return;
                }
            }
            base.WndProc(ref m);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if ((msg.LParam.ToInt64() & 0x40000000L) != 0)
            {
                return true;
            }
            if (_onWake != null) _onWake();
            return true;
        }
    }

    internal sealed class HotkeyDialog : Form
    {
        private readonly TextBox _previewBox;
        private readonly Label _hintLabel;
        private readonly Font _previewFont;
        private readonly Func<uint, Keys, bool> _tryApply;

        public uint SelectedModifiers { get; private set; }
        public Keys SelectedKey { get; private set; }

        public HotkeyDialog(uint currentModifiers, Keys currentKey, Func<uint, Keys, bool> tryApply)
        {
            SelectedModifiers = currentModifiers;
            SelectedKey = currentKey;
            _tryApply = tryApply;

            Text = "設定黑屏熱鍵";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(340, 155);
            KeyPreview = true;

            var lbl = new Label
            {
                Text = "請直接按下想要的組合鍵（需包含 Ctrl / Alt / Shift）：",
                Location = new Point(14, 14),
                Size = new Size(312, 22)
            };

            _previewFont = new Font("Segoe UI", 11f, FontStyle.Bold);
            _previewBox = new TextBox
            {
                ReadOnly = true,
                TextAlign = HorizontalAlignment.Center,
                Font = _previewFont,
                Location = new Point(14, 42),
                Size = new Size(312, 30),
                Text = HotkeyFormatter.Format(SelectedModifiers, SelectedKey)
            };

            _hintLabel = new Label
            {
                Text = "預設值：Ctrl + Alt + F7",
                ForeColor = Color.DimGray,
                Location = new Point(14, 78),
                Size = new Size(312, 20)
            };

            var btnReset = new Button
            {
                Text = "重設預設",
                Location = new Point(14, 112),
                Size = new Size(88, 28)
            };
            btnReset.Click += (s, e) =>
            {
                SelectedModifiers = NativeMethods.MOD_CONTROL | NativeMethods.MOD_ALT;
                SelectedKey = Keys.F7;
                _previewBox.Text = HotkeyFormatter.Format(SelectedModifiers, SelectedKey);
                _hintLabel.ForeColor = Color.DimGray;
                _hintLabel.Text = "已選取預設熱鍵，按「確定」套用";
            };

            var btnOk = new Button
            {
                Text = "確定",
                Location = new Point(164, 112),
                Size = new Size(76, 28)
            };
            btnOk.Click += (s, e) =>
            {
                if (_tryApply != null && !_tryApply(SelectedModifiers, SelectedKey))
                {
                    _hintLabel.ForeColor = Color.Firebrick;
                    _hintLabel.Text = "此熱鍵已被其他程式佔用，請換一組組合鍵";
                    return;
                }
                DialogResult = DialogResult.OK;
                Close();
            };

            var btnCancel = new Button
            {
                Text = "取消",
                DialogResult = DialogResult.Cancel,
                Location = new Point(250, 112),
                Size = new Size(76, 28)
            };

            Controls.Add(lbl);
            Controls.Add(_previewBox);
            Controls.Add(_hintLabel);
            Controls.Add(btnReset);
            Controls.Add(btnOk);
            Controls.Add(btnCancel);

            AcceptButton = btnOk;
            CancelButton = btnCancel;
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            Keys keyCode = keyData & Keys.KeyCode;
            if ((keyData & Keys.Modifiers) == Keys.None)
            {
                if (keyCode == Keys.Escape)
                {
                    DialogResult = DialogResult.Cancel;
                    Close();
                    return true;
                }
                if (keyCode == Keys.Enter || keyCode == Keys.Tab)
                {
                    return base.ProcessCmdKey(ref msg, keyData);
                }
            }

            // Ignore standalone modifier presses
            if (keyCode == Keys.ControlKey || keyCode == Keys.ShiftKey || keyCode == Keys.Menu ||
                keyCode == Keys.LControlKey || keyCode == Keys.RControlKey ||
                keyCode == Keys.LShiftKey || keyCode == Keys.RShiftKey ||
                keyCode == Keys.LMenu || keyCode == Keys.RMenu ||
                keyCode == Keys.LWin || keyCode == Keys.RWin || keyCode == Keys.None)
            {
                return true;
            }

            uint mods = 0;
            if ((keyData & Keys.Control) != 0) mods |= NativeMethods.MOD_CONTROL;
            if ((keyData & Keys.Alt) != 0) mods |= NativeMethods.MOD_ALT;
            if ((keyData & Keys.Shift) != 0) mods |= NativeMethods.MOD_SHIFT;

            if (mods == 0)
            {
                _hintLabel.ForeColor = Color.Firebrick;
                _hintLabel.Text = "請至少搭配一個修飾鍵（Ctrl / Alt / Shift）";
                return true;
            }

            SelectedModifiers = mods;
            SelectedKey = keyCode;
            _previewBox.Text = HotkeyFormatter.Format(SelectedModifiers, SelectedKey);
            _hintLabel.ForeColor = Color.DimGray;
            _hintLabel.Text = "按「確定」套用此熱鍵";
            return true;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _previewFont != null)
            {
                _previewFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    internal sealed class BlackScreenContext : ApplicationContext
    {
        private const string StartupRegPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string SettingsRegPath = @"Software\BlackScreenTool";
        private const string KeepAwakeRegValue = "KeepAwake";
        private const string DimInternalWmiRegValue = "DimInternalWmi";
        private const string DimExternalDdcRegValue = "DimExternalDdc";
        private const string HotkeyModifiersRegValue = "HotkeyModifiers";
        private const string HotkeyKeyRegValue = "HotkeyKey";
        private const string StartupAppName = "BlackScreenTool";
        private const int WakeGraceMs = 350;

        private const uint DefaultHotkeyModifiers = NativeMethods.MOD_CONTROL | NativeMethods.MOD_ALT;
        private const Keys DefaultHotkeyKey = Keys.F7;

        private readonly NotifyIcon _trayIcon;
        private readonly ContextMenuStrip _trayMenu;
        private readonly ToolStripMenuItem _blackoutItem;
        private readonly ToolStripMenuItem _keepAwakeItem;
        private readonly ToolStripMenuItem _dimInternalWmiItem;
        private readonly ToolStripMenuItem _dimExternalDdcItem;
        private readonly ToolStripMenuItem _startupItem;
        private readonly ToolStripMenuItem _statusItem;
        private readonly BrightnessController _brightness = new BrightnessController();
        private readonly List<Form> _blackForms = new List<Form>();
        private readonly IntPtr _blankCursorHandle;
        private readonly Cursor _blankCursor;
        private readonly Icon _appIcon;
        private readonly Control _invoker;
        private readonly AppMessageWindow _messageWindow;

        private uint _hotkeyModifiers;
        private Keys _hotkeyKey;
        private bool _hotkeyRegistered = false;
        private bool _keepAwakeEnabled = true;
        private bool _dimInternalWmiEnabled = true;
        private bool _dimExternalDdcEnabled = true;
        private bool _hotkeyDialogOpen = false;
        private volatile bool _isBlackedOut = false;
        private bool _rebuildingForms = false;
        private bool _cleanedUp = false;
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private long _enteredMs = 0;

        public BlackScreenContext()
        {
            _invoker = new Control();
            _invoker.CreateControl();

            _blankCursor = CreateBlankCursor(out _blankCursorHandle);
            _appIcon = LoadAppIcon();
            _keepAwakeEnabled = LoadBoolSetting(KeepAwakeRegValue, true);
            _dimInternalWmiEnabled = LoadBoolSetting(DimInternalWmiRegValue, true);
            _dimExternalDdcEnabled = LoadBoolSetting(DimExternalDdcRegValue, true);
            LoadHotkeySetting(out _hotkeyModifiers, out _hotkeyKey);

            _trayMenu = new ContextMenuStrip { ShowItemToolTips = true };
            _blackoutItem = new ToolStripMenuItem("", null, (s, e) => EnterBlackScreen(_keepAwakeEnabled));
            var itemSetHotkey = new ToolStripMenuItem("設定熱鍵...", null, OnOpenHotkeyDialog);
            _keepAwakeItem = new ToolStripMenuItem("黑屏時防止睡眠", null, OnToggleKeepAwake);
            _keepAwakeItem.Checked = _keepAwakeEnabled;
            _dimInternalWmiItem = new ToolStripMenuItem("降低內建螢幕背光 (WMI - 偵測中...)", null, OnToggleDimInternalWmi) { Enabled = false };
            _dimExternalDdcItem = new ToolStripMenuItem("降低外接螢幕背光 (DDC/CI - 偵測中...)", null, OnToggleDimExternalDdc) { Enabled = false };
            _startupItem = new ToolStripMenuItem("開機自動啟動", null, OnToggleStartup);
            _startupItem.Checked = IsStartupEnabled();
            _statusItem = new ToolStripMenuItem("狀態：正常") { Enabled = false };
            var itemExit = new ToolStripMenuItem("退出", null, (s, e) => ExitThread());

            _trayMenu.Items.Add(_blackoutItem);
            _trayMenu.Items.Add(itemSetHotkey);
            _trayMenu.Items.Add(new ToolStripSeparator());
            _trayMenu.Items.Add(_keepAwakeItem);
            _trayMenu.Items.Add(_dimInternalWmiItem);
            _trayMenu.Items.Add(_dimExternalDdcItem);
            _trayMenu.Items.Add(_startupItem);
            _trayMenu.Items.Add(_statusItem);
            _trayMenu.Items.Add(new ToolStripSeparator());
            _trayMenu.Items.Add(itemExit);
            _trayMenu.Opening += (s, e) =>
            {
                _keepAwakeItem.Checked = _keepAwakeEnabled;
                RefreshCapabilityMenuItems();
                _startupItem.Checked = IsStartupEnabled();
                string st = !_hotkeyRegistered ? "熱鍵衝突（請重設）" : _brightness.LastStatus;
                _statusItem.Text = "狀態：" + st;
            };

            _trayIcon = new NotifyIcon
            {
                Icon = _appIcon,
                ContextMenuStrip = _trayMenu,
                Visible = true
            };

            _messageWindow = new AppMessageWindow(OnHotkeyPressed, OnDisplayTurnedOn);

            int err;
            _hotkeyRegistered = _messageWindow.RegisterAppHotkey(_hotkeyModifiers, _hotkeyKey, out err);
            UpdateTrayLabels();

            if (!_hotkeyRegistered)
            {
                string hkText = HotkeyFormatter.Format(_hotkeyModifiers, _hotkeyKey);
                _trayIcon.ShowBalloonTip(5000, "BlackScreen 熱鍵已被佔用", "無法註冊 " + hkText + " (err=" + err + ")，請於系統匣右鍵點「設定熱鍵」更換。", ToolTipIcon.Warning);
            }

            if (_brightness.RecoverFromCrashIfNeeded())
            {
                _trayIcon.ShowBalloonTip(4000, "BlackScreen 亮度救援", "偵測到上次異常結束，已自動還原螢幕亮度。", ToolTipIcon.Info);
            }

            // Probe WMI and DDC/CI capabilities asynchronously on startup
            _brightness.ProbeCapabilitiesAsync();

            SystemEvents.SessionEnding += OnSessionEnding;
            SystemEvents.PowerModeChanged += OnPowerModeChanged;
            SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
        }

        private void OnHotkeyPressed()
        {
            if (_hotkeyDialogOpen) return;

            if (_isBlackedOut)
            {
                long elapsed = _clock.ElapsedMilliseconds - _enteredMs;
                if (elapsed >= WakeGraceMs)
                {
                    ExitBlackScreen();
                }
            }
            else
            {
                EnterBlackScreen(_keepAwakeEnabled);
            }
        }

        private void OnDisplayTurnedOn()
        {
            BeginInvokeOnUi(ExitBlackScreen);
        }

        public void EnterBlackScreen(bool keepAwake)
        {
            if (_isBlackedOut) return;
            _isBlackedOut = true;
            _enteredMs = _clock.ElapsedMilliseconds;

            if (keepAwake)
            {
                NativeMethods.SetThreadExecutionState(
                    NativeMethods.ES_CONTINUOUS |
                    NativeMethods.ES_SYSTEM_REQUIRED |
                    NativeMethods.ES_DISPLAY_REQUIRED);
            }
            else
            {
                NativeMethods.SetThreadExecutionState(NativeMethods.ES_CONTINUOUS);
            }

            ShowBlackFormsForAllMonitors();
            _brightness.RequestDimAsync(_dimInternalWmiEnabled, _dimExternalDdcEnabled);
        }

        public void ExitBlackScreen()
        {
            if (!_isBlackedOut) return;
            _isBlackedOut = false;

            CloseBlackForms();

            try
            {
                NativeMethods.SetThreadExecutionState(NativeMethods.ES_CONTINUOUS);
            }
            catch { }

            _brightness.RequestRestoreAsync();
        }

        public void EmergencyRestore()
        {
            try
            {
                _brightness.RestoreSyncForShutdown();
            }
            catch { }

            try
            {
                NativeMethods.SetThreadExecutionState(NativeMethods.ES_CONTINUOUS);
            }
            catch { }
        }

        private void OnWakeRequested()
        {
            long elapsed = _clock.ElapsedMilliseconds - _enteredMs;
            if (elapsed >= WakeGraceMs)
            {
                ExitBlackScreen();
            }
        }

        private void ShowBlackFormsForAllMonitors()
        {
            var rects = new List<NativeMethods.RECT>();
            NativeMethods.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr hMon, IntPtr hdc, ref NativeMethods.RECT rect, IntPtr data) =>
            {
                var mi = new NativeMethods.MONITORINFOEX();
                mi.cbSize = Marshal.SizeOf(typeof(NativeMethods.MONITORINFOEX));
                if (NativeMethods.GetMonitorInfo(hMon, ref mi))
                {
                    rects.Add(mi.rcMonitor);
                }
                else
                {
                    rects.Add(rect);
                }
                return true;
            }, IntPtr.Zero);

            foreach (var r in rects)
            {
                int w = r.Right - r.Left;
                int h = r.Bottom - r.Top;
                var bounds = new Rectangle(r.Left, r.Top, w, h);

                var f = new BlackOverlayForm(bounds, _blankCursor, OnWakeRequested);
                f.FormClosed += (s, e) =>
                {
                    if (_isBlackedOut && !_rebuildingForms)
                    {
                        ExitBlackScreen();
                    }
                };

                _blackForms.Add(f);
                f.Show();
                NativeMethods.SetWindowPos(f.Handle, NativeMethods.HWND_TOPMOST, r.Left, r.Top, w, h, NativeMethods.SWP_SHOWWINDOW);
            }

            if (_blackForms.Count > 0)
            {
                _blackForms[0].Activate();
                NativeMethods.SetForegroundWindow(_blackForms[0].Handle);
            }
        }

        private void CloseBlackForms()
        {
            var formsCopy = new List<Form>(_blackForms);
            _blackForms.Clear();
            foreach (var f in formsCopy)
            {
                try
                {
                    if (!f.IsDisposed)
                    {
                        f.Close();
                        f.Dispose();
                    }
                }
                catch { }
            }
        }

        private void OnOpenHotkeyDialog(object sender, EventArgs e)
        {
            if (_hotkeyDialogOpen || _isBlackedOut) return;
            _hotkeyDialogOpen = true;

            uint prevMods = _hotkeyModifiers;
            Keys prevKey = _hotkeyKey;
            bool applied = false;

            try
            {
                _messageWindow.UnregisterAppHotkey();

                using (var dlg = new HotkeyDialog(_hotkeyModifiers, _hotkeyKey, (mods, key) =>
                {
                    int err;
                    if (_messageWindow.RegisterAppHotkey(mods, key, out err))
                    {
                        _hotkeyModifiers = mods;
                        _hotkeyKey = key;
                        _hotkeyRegistered = true;
                        SaveHotkeySetting(mods, key);
                        UpdateTrayLabels();
                        applied = true;
                        return true;
                    }
                    return false;
                }))
                {
                    dlg.ShowDialog();
                }

                if (!applied)
                {
                    int err;
                    _hotkeyRegistered = _messageWindow.RegisterAppHotkey(prevMods, prevKey, out err);
                    UpdateTrayLabels();
                }
            }
            finally
            {
                _hotkeyDialogOpen = false;
            }
        }

        private void OnDisplaySettingsChanged(object sender, EventArgs e)
        {
            _brightness.ProbeCapabilitiesAsync();

            BeginInvokeOnUi(() =>
            {
                if (!_isBlackedOut) return;
                _rebuildingForms = true;
                try
                {
                    CloseBlackForms();
                    ShowBlackFormsForAllMonitors();
                }
                finally
                {
                    _rebuildingForms = false;
                }
            });
        }

        private void OnSessionEnding(object sender, SessionEndingEventArgs e)
        {
            InvokeOnUi(() =>
            {
                ExitBlackScreen();
                _brightness.RestoreSyncForShutdown();
            });
        }

        private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode == PowerModes.Resume)
            {
                BeginInvokeOnUi(ExitBlackScreen);
            }
        }

        private void BeginInvokeOnUi(Action action)
        {
            try
            {
                if (_invoker != null && !_invoker.IsDisposed && _invoker.IsHandleCreated)
                {
                    _invoker.BeginInvoke(action);
                }
            }
            catch { }
        }

        private void InvokeOnUi(Action action)
        {
            try
            {
                if (_invoker != null && !_invoker.IsDisposed && _invoker.IsHandleCreated)
                {
                    if (_invoker.InvokeRequired)
                        _invoker.Invoke(action);
                    else
                        action();
                }
                else
                {
                    action();
                }
            }
            catch { }
        }

        private void OnToggleKeepAwake(object sender, EventArgs e)
        {
            _keepAwakeEnabled = !_keepAwakeEnabled;
            _keepAwakeItem.Checked = _keepAwakeEnabled;
            SaveBoolSetting(KeepAwakeRegValue, _keepAwakeEnabled);
            UpdateTrayLabels();
        }

        private void OnToggleDimInternalWmi(object sender, EventArgs e)
        {
            _dimInternalWmiEnabled = !_dimInternalWmiEnabled;
            _dimInternalWmiItem.Checked = _dimInternalWmiEnabled;
            SaveBoolSetting(DimInternalWmiRegValue, _dimInternalWmiEnabled);
        }

        private void OnToggleDimExternalDdc(object sender, EventArgs e)
        {
            _dimExternalDdcEnabled = !_dimExternalDdcEnabled;
            _dimExternalDdcItem.Checked = _dimExternalDdcEnabled;
            SaveBoolSetting(DimExternalDdcRegValue, _dimExternalDdcEnabled);
        }

        private void RefreshCapabilityMenuItems()
        {
            bool probed;
            bool wmiSupported;
            string[] ddcNames;
            _brightness.GetCapabilities(out probed, out wmiSupported, out ddcNames);

            if (!probed)
            {
                _dimInternalWmiItem.Text = "降低內建螢幕背光 (WMI - 偵測中...)";
                _dimInternalWmiItem.Enabled = false;
                _dimInternalWmiItem.Checked = false;
                _dimInternalWmiItem.ToolTipText = "正在偵測系統 WMI 亮度支援...";

                _dimExternalDdcItem.Text = "降低外接螢幕背光 (DDC/CI - 偵測中...)";
                _dimExternalDdcItem.Enabled = false;
                _dimExternalDdcItem.Checked = false;
                _dimExternalDdcItem.ToolTipText = "正在偵測外接螢幕 DDC/CI 支援...";
                return;
            }

            if (wmiSupported)
            {
                _dimInternalWmiItem.Text = "降低內建螢幕背光 (WMI)";
                _dimInternalWmiItem.Enabled = true;
                _dimInternalWmiItem.Checked = _dimInternalWmiEnabled;
                _dimInternalWmiItem.ToolTipText = "已偵測到支援 WMI 背光控制（筆電內建面板）";
            }
            else
            {
                _dimInternalWmiItem.Text = "降低內建螢幕背光 (WMI - 不支援)";
                _dimInternalWmiItem.Enabled = false;
                _dimInternalWmiItem.Checked = false;
                _dimInternalWmiItem.ToolTipText = "此電腦未提供 WMI 內建螢幕背光介面（如桌機或獨顯直連模式）";
            }

            if (ddcNames != null && ddcNames.Length > 0)
            {
                _dimExternalDdcItem.Text = "降低外接螢幕背光 (DDC/CI)";
                _dimExternalDdcItem.Enabled = true;
                _dimExternalDdcItem.Checked = _dimExternalDdcEnabled;
                _dimExternalDdcItem.ToolTipText = "已偵測到支援 DDC/CI：" + string.Join(", ", ddcNames);
            }
            else
            {
                _dimExternalDdcItem.Text = "降低外接螢幕背光 (DDC/CI - 無支援螢幕)";
                _dimExternalDdcItem.Enabled = false;
                _dimExternalDdcItem.Checked = false;
                _dimExternalDdcItem.ToolTipText = "目前未偵測到支援 DDC/CI 的外接螢幕（請確認螢幕 OSD 已開啟 DDC/CI）";
            }
        }

        private void UpdateTrayLabels()
        {
            string hk = HotkeyFormatter.Format(_hotkeyModifiers, _hotkeyKey);
            _blackoutItem.Text = "黑屏 (" + hk + ")";

            string tip = "BlackScreen (" + hk + " | 防睡眠:" + (_keepAwakeEnabled ? "開" : "關") + ")";
            if (tip.Length > 63)
            {
                tip = tip.Substring(0, 63);
            }
            _trayIcon.Text = tip;
        }

        private static bool LoadBoolSetting(string valueName, bool defaultValue)
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(SettingsRegPath, false))
                {
                    if (key == null) return defaultValue;
                    object val = key.GetValue(valueName);
                    if (val == null) return defaultValue;
                    return Convert.ToInt32(val) != 0;
                }
            }
            catch
            {
                return defaultValue;
            }
        }

        private static void SaveBoolSetting(string valueName, bool enabled)
        {
            try
            {
                using (var key = Registry.CurrentUser.CreateSubKey(SettingsRegPath))
                {
                    if (key != null)
                    {
                        key.SetValue(valueName, enabled ? 1 : 0, RegistryValueKind.DWord);
                    }
                }
            }
            catch { }
        }

        private static void LoadHotkeySetting(out uint modifiers, out Keys key)
        {
            modifiers = DefaultHotkeyModifiers;
            key = DefaultHotkeyKey;
            try
            {
                using (var reg = Registry.CurrentUser.OpenSubKey(SettingsRegPath, false))
                {
                    if (reg == null) return;
                    object mVal = reg.GetValue(HotkeyModifiersRegValue);
                    object kVal = reg.GetValue(HotkeyKeyRegValue);
                    if (mVal != null && kVal != null)
                    {
                        uint m = unchecked((uint)Convert.ToInt32(mVal));
                        Keys k = (Keys)Convert.ToInt32(kVal);
                        if ((m & (NativeMethods.MOD_CONTROL | NativeMethods.MOD_ALT | NativeMethods.MOD_SHIFT | NativeMethods.MOD_WIN)) != 0 && k != Keys.None)
                        {
                            modifiers = m & (NativeMethods.MOD_CONTROL | NativeMethods.MOD_ALT | NativeMethods.MOD_SHIFT | NativeMethods.MOD_WIN);
                            key = k;
                        }
                    }
                }
            }
            catch { }
        }

        private static void SaveHotkeySetting(uint modifiers, Keys key)
        {
            try
            {
                using (var reg = Registry.CurrentUser.CreateSubKey(SettingsRegPath))
                {
                    if (reg != null)
                    {
                        reg.SetValue(HotkeyModifiersRegValue, unchecked((int)modifiers), RegistryValueKind.DWord);
                        reg.SetValue(HotkeyKeyRegValue, (int)key, RegistryValueKind.DWord);
                    }
                }
            }
            catch { }
        }

        private void OnToggleStartup(object sender, EventArgs e)
        {
            try
            {
                bool enable = !_startupItem.Checked;
                using (var key = Registry.CurrentUser.CreateSubKey(StartupRegPath))
                {
                    if (key != null)
                    {
                        if (enable)
                            key.SetValue(StartupAppName, "\"" + Application.ExecutablePath + "\"");
                        else
                            key.DeleteValue(StartupAppName, false);
                    }
                }
                _startupItem.Checked = IsStartupEnabled();
            }
            catch { }
        }

        private static bool IsStartupEnabled()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(StartupRegPath, false))
                {
                    if (key == null) return false;
                    string val = Convert.ToString(key.GetValue(StartupAppName));
                    string expected = "\"" + Application.ExecutablePath + "\"";
                    return string.Equals(val, expected, StringComparison.OrdinalIgnoreCase);
                }
            }
            catch
            {
                return false;
            }
        }

        private static Cursor CreateBlankCursor(out IntPtr hIcon)
        {
            using (var bmp = new Bitmap(1, 1))
            {
                bmp.SetPixel(0, 0, Color.Transparent);
                hIcon = bmp.GetHicon();
                return new Cursor(hIcon);
            }
        }

        private static Icon LoadAppIcon()
        {
            try
            {
                Icon extracted = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (extracted != null) return extracted;
            }
            catch { }

            using (var bmp = new Bitmap(16, 16))
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                using (var border = new Pen(Color.FromArgb(180, 215, 255), 1.5f))
                using (var fill = new SolidBrush(Color.FromArgb(24, 24, 30)))
                {
                    g.FillRectangle(fill, 1, 2, 13, 9);
                    g.DrawRectangle(border, 1, 2, 13, 9);
                    g.DrawLine(border, 5, 13, 10, 13);
                    g.DrawLine(border, 7, 11, 7, 13);
                }
                IntPtr hIcon = bmp.GetHicon();
                Icon icon = (Icon)Icon.FromHandle(hIcon).Clone();
                NativeMethods.DestroyIcon(hIcon);
                return icon;
            }
        }

        private void Cleanup()
        {
            if (_cleanedUp) return;
            _cleanedUp = true;

            try { ExitBlackScreen(); } catch { }

            SystemEvents.SessionEnding -= OnSessionEnding;
            SystemEvents.PowerModeChanged -= OnPowerModeChanged;
            SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;

            try { _messageWindow.Dispose(); } catch { }
            try { _brightness.Dispose(); } catch { }

            try
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
            }
            catch { }

            try { _trayMenu.Dispose(); } catch { }
            try { _appIcon.Dispose(); } catch { }
            try { _blankCursor.Dispose(); } catch { }

            if (_blankCursorHandle != IntPtr.Zero)
            {
                NativeMethods.DestroyIcon(_blankCursorHandle);
            }

            try { _invoker.Dispose(); } catch { }
        }

        protected override void ExitThreadCore()
        {
            Cleanup();
            base.ExitThreadCore();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Cleanup();
            }
            base.Dispose(disposing);
        }
    }

    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            try
            {
                if (!NativeMethods.SetProcessDpiAwarenessContext(NativeMethods.DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2))
                {
                    NativeMethods.SetProcessDPIAware();
                }
            }
            catch
            {
                try { NativeMethods.SetProcessDPIAware(); } catch { }
            }

            bool createdNew;
            using (var mutex = new Mutex(true, @"Local\BlackScreenTool_SingleInstance_v1", out createdNew))
            {
                if (!createdNew)
                {
                    return;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                using (var ctx = new BlackScreenContext())
                {
                    EventHandler onProcessExit = (s, e) => ctx.EmergencyRestore();
                    UnhandledExceptionEventHandler onUnhandled = (s, e) => ctx.EmergencyRestore();
                    ThreadExceptionEventHandler onThreadEx = (s, e) => ctx.EmergencyRestore();

                    AppDomain.CurrentDomain.ProcessExit += onProcessExit;
                    AppDomain.CurrentDomain.UnhandledException += onUnhandled;
                    Application.ThreadException += onThreadEx;

                    try
                    {
                        Application.Run(ctx);
                    }
                    finally
                    {
                        AppDomain.CurrentDomain.ProcessExit -= onProcessExit;
                        AppDomain.CurrentDomain.UnhandledException -= onUnhandled;
                        Application.ThreadException -= onThreadEx;
                    }
                }
            }
        }
    }
}
