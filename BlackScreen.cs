using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Management;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("BlackScreen-NoSleep")]
[assembly: AssemblyDescription("Multi-monitor pure black overlay with WMI & DDC/CI backlight dimming (no Modern Standby sleep)")]
[assembly: AssemblyProduct("BlackScreen-NoSleep")]
[assembly: AssemblyVersion("1.6.0.0")]
[assembly: AssemblyFileVersion("1.6.0.0")]

namespace BlackScreenTool
{
    internal enum UiLanguage
    {
        Auto = 0,
        En = 1,
        ZhTw = 2
    }

    internal static class Strings
    {
        private static volatile bool _isZhTw = DetectSystemZhTw();
        public static UiLanguage CurrentMode { get; private set; }

        static Strings()
        {
            CurrentMode = UiLanguage.Auto;
        }

        public static void SetMode(UiLanguage mode)
        {
            CurrentMode = mode;
            if (mode == UiLanguage.ZhTw) _isZhTw = true;
            else if (mode == UiLanguage.En) _isZhTw = false;
            else _isZhTw = DetectSystemZhTw();
        }

        public static UiLanguage ParseMode(string value)
        {
            if (string.Equals(value, "en", StringComparison.OrdinalIgnoreCase)) return UiLanguage.En;
            if (string.Equals(value, "zh-TW", StringComparison.OrdinalIgnoreCase)) return UiLanguage.ZhTw;
            return UiLanguage.Auto;
        }

        public static string SerializeMode(UiLanguage mode)
        {
            if (mode == UiLanguage.En) return "en";
            if (mode == UiLanguage.ZhTw) return "zh-TW";
            return "auto";
        }

        private static bool DetectSystemZhTw()
        {
            try
            {
                string name = CultureInfo.CurrentUICulture.Name;
                if (string.IsNullOrEmpty(name)) return false;
                return name.StartsWith("zh-TW", StringComparison.OrdinalIgnoreCase) ||
                       name.StartsWith("zh-HK", StringComparison.OrdinalIgnoreCase) ||
                       name.StartsWith("zh-MO", StringComparison.OrdinalIgnoreCase) ||
                       name.StartsWith("zh-Hant", StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        private static string T(string en, string zh)
        {
            return _isZhTw ? zh : en;
        }

        // Tray menu
        public static string MenuBlackout(string hk) { return T("Black Screen (" + hk + ")", "黑屏 (" + hk + ")"); }
        public static string MenuExitBlackout(string hk) { return T("Exit Black Screen (" + hk + ")", "解除黑屏 (" + hk + ")"); }
        public static string MenuSetHotkey { get { return T("Set Hotkey...", "設定熱鍵..."); } }
        public static string MenuAutoBlackout(int minutes)
        {
            if (minutes <= 0) return T("Auto Blackout (Off)", "自動黑屏 (關閉)");
            return T("Auto Blackout (" + minutes + " min)", "自動黑屏 (" + minutes + " 分鐘)");
        }
        public static string MenuIdleOff { get { return T("Off", "關閉"); } }
        public static string MenuIdleMinutes(int m) { return T(m + " min", m + " 分鐘"); }
        public static string MenuIdleCustom(int currentMinutes, bool isCustom)
        {
            if (isCustom && currentMinutes > 0)
                return T("Custom (" + currentMinutes + " min)...", "自訂 (" + currentMinutes + " 分鐘)...");
            return T("Custom...", "自訂分鐘數...");
        }
        public static string MenuPauseFullscreen { get { return T("Pause in Fullscreen / Games", "全螢幕／遊戲時暫停"); } }
        public static string MenuKeepAwake { get { return T("Keep Awake While Blacked Out", "黑屏時防止睡眠"); } }
        public static string MenuWakeOnMouseMove { get { return T("Wake on Mouse Move", "滑鼠移動喚醒"); } }
        public static string TipWakeOnMouseMove { get { return T("Wakes from normal blackout when mouse moves over 80 px (not used in Remote Passthrough mode).", "一般黑屏時滑鼠移動超過 80px 自動喚醒（遠端穿透模式下不適用）。"); } }
        public static string MenuPhysicalOnly { get { return T("Physical Monitors Only (Skip Wireless/Virtual/RDP)", "僅黑屏實體螢幕（略過無線／虛擬／RDP）"); } }
        public static string TipPhysicalOnly { get { return T("Only blacks out internal and wired monitors; skips Miracast wireless displays, virtual displays, and native RDP sessions.", "僅黑屏筆電內建與實體接線螢幕；略過 Miracast 無線螢幕、虛擬延伸螢幕與原生 RDP 遠端桌面。"); } }
        public static string MenuRemotePassthrough { get { return T("Remote Passthrough (Local Black, Remote Usable)", "遠端穿透模式（本機黑屏、遠端可操作）"); } }
        public static string MenuRemotePassthroughUnsupported { get { return T("Remote Passthrough (Requires Win10 2004+)", "遠端穿透模式（需 Win10 2004 以上）"); } }
        public static string TipRemotePassthrough { get { return T("Hides manual black screen from remote capture (Chrome Remote Desktop, RustDesk, Parsec, etc.) and allows clicks/keys through. Exit via hotkey or tray menu (not applied to Auto Blackout).", "手動黑屏時對遠端畫面擷取隱藏黑幕並點擊穿透，本機全黑但遠端可正常操作；解除請按熱鍵或點系統匣（自動黑屏不套用穿透以防盲打）。"); } }
        public static string TipRemotePassthroughUnsupported { get { return T("Requires Windows 10 version 2004 (Build 19041) or Windows 11 for WDA_EXCLUDEFROMCAPTURE.", "需 Windows 10 2004（Build 19041）或 Windows 11 才支援 WDA_EXCLUDEFROMCAPTURE。"); } }
        public static string MenuHideCursorPassthrough { get { return T("Hide Cursor in Passthrough Mode", "穿透模式隱藏系統游標"); } }
        public static string TipHideCursorPassthrough { get { return T("Uses Magnification API to hide the hardware cursor globally across all screens during Remote Passthrough for a 100% pure black screen. Note: also hides the cursor on extended wireless displays and some remote apps.", "於遠端穿透模式使用 Magnification API 全域隱藏所有螢幕的硬體游標以達到 100% 純黑；注意：會同步隱藏無線延伸螢幕（如 GlideX／Miracast）及部分遠端軟體的游標。"); } }
        public static string TipHideCursorPassthroughDisabled { get { return T("Enable 'Remote Passthrough' first to use cursor hiding.", "需先勾選「遠端穿透模式」才可啟用隱藏系統游標。"); } }
        public static string MenuRunAtStartup { get { return T("Run at Startup", "開機自動啟動"); } }
        public static string MenuLanguage { get { return T("Language", "語言 (Language)"); } }
        public static string MenuLangAuto { get { return T("Auto (System)", "自動 (跟隨系統)"); } }
        public static string MenuLangEn { get { return "English"; } }
        public static string MenuLangZhTw { get { return "繁體中文"; } }
        public static string MenuExit { get { return T("Exit", "退出"); } }

        // Capability items
        public static string WmiProbing { get { return T("Dim Internal Display (WMI - Detecting...)", "降低內建螢幕背光 (WMI - 偵測中...)"); } }
        public static string WmiSupported { get { return T("Dim Internal Display (WMI)", "降低內建螢幕背光 (WMI)"); } }
        public static string WmiUnsupported { get { return T("Dim Internal Display (WMI - Not Supported)", "降低內建螢幕背光 (WMI - 不支援)"); } }
        public static string WmiTipProbing { get { return T("Detecting WMI backlight support...", "正在偵測系統 WMI 亮度支援..."); } }
        public static string WmiTipSupported { get { return T("WMI internal panel backlight control detected.", "已偵測到支援 WMI 背光控制（筆電內建面板）"); } }
        public static string WmiTipUnsupported { get { return T("WMI backlight interface not available (e.g. desktop or dGPU-only mode).", "此電腦未提供 WMI 內建螢幕背光介面（如桌機或獨顯直連模式）"); } }

        public static string DdcProbing { get { return T("Dim External Monitors (DDC/CI - Detecting...)", "降低外接螢幕背光 (DDC/CI - 偵測中...)"); } }
        public static string DdcSupported { get { return T("Dim External Monitors (DDC/CI)", "降低外接螢幕背光 (DDC/CI)"); } }
        public static string DdcUnsupported { get { return T("Dim External Monitors (DDC/CI - None Found)", "降低外接螢幕背光 (DDC/CI - 無支援螢幕)"); } }
        public static string DdcTipProbing { get { return T("Detecting DDC/CI monitor support...", "正在偵測外接螢幕 DDC/CI 支援..."); } }
        public static string DdcTipSupported(string[] names) { return T("DDC/CI supported: " + string.Join(", ", names), "已偵測到支援 DDC/CI：" + string.Join(", ", names)); }
        public static string DdcTipUnsupported { get { return T("No DDC/CI-capable external monitor detected (check monitor OSD settings).", "目前未偵測到支援 DDC/CI 的外接螢幕（請確認螢幕 OSD 已開啟 DDC/CI）"); } }
        public static string GenericExternalMonitor { get { return T("External Monitor", "外接螢幕"); } }

        // Status & tooltip
        public static string StatusPrefix(string status) { return T("Status: " + status, "狀態：" + status); }
        public static string StatusOk { get { return T("OK", "正常"); } }
        public static string StatusHotkeyConflict { get { return T("Hotkey conflict (please change)", "熱鍵衝突（請重設）"); } }
        public static string TrayTooltip(string hk, bool keepAwake, int idleMinutes)
        {
            string idlePart = idleMinutes > 0
                ? T(" | Auto:" + idleMinutes + "m", " | 自動:" + idleMinutes + "分")
                : string.Empty;
            string tip = T(
                "BlackScreen (" + hk + " | Awake:" + (keepAwake ? "On" : "Off") + idlePart + ")",
                "BlackScreen (" + hk + " | 防睡眠:" + (keepAwake ? "開" : "關") + idlePart + ")");
            return tip.Length > 63 ? tip.Substring(0, 63) : tip;
        }

        // Balloons
        public static string BalloonHotkeyTitle { get { return T("BlackScreen Hotkey Unavailable", "BlackScreen 熱鍵已被佔用"); } }
        public static string BalloonHotkeyBody(string hk, int err)
        {
            return T(
                "Could not register " + hk + " (err=" + err + "). Right-click the tray icon -> Set Hotkey to choose another.",
                "無法註冊 " + hk + " (err=" + err + ")，請於系統匣右鍵點「設定熱鍵」更換。");
        }
        public static string BalloonRecoveryTitle { get { return T("BlackScreen Brightness Recovered", "BlackScreen 亮度救援"); } }
        public static string BalloonRecoveryBody { get { return T("Detected an unexpected exit; screen brightness has been restored.", "偵測到上次異常結束，已自動還原螢幕亮度。"); } }
        public static string BalloonCursorRecoveryTitle { get { return T("BlackScreen Cursor Recovered", "BlackScreen 游標救援"); } }
        public static string BalloonCursorRecoveryBody { get { return T("Detected an unexpected exit while cursor was hidden; system cursor has been restored.", "偵測到上次於隱藏游標期間異常結束，已自動還原系統滑鼠游標。"); } }
        public static string BalloonCombinedRecoveryTitle { get { return T("BlackScreen Session Recovered", "BlackScreen 異常救援完成"); } }
        public static string BalloonCombinedRecoveryBody { get { return T("Detected an unexpected exit; screen brightness and system cursor have been restored.", "偵測到上次異常結束，已自動還原螢幕亮度與系統滑鼠游標。"); } }
        public static string BalloonHideCursorFailedTitle { get { return T("Could Not Hide System Cursor", "無法隱藏系統游標"); } }
        public static string BalloonHideCursorFailedBody { get { return T("Magnification API (MagShowSystemCursor) failed; continuing passthrough blackout with cursor visible.", "Magnification API 呼叫失敗，將維持游標可見繼續穿透黑屏。"); } }
        public static string ErrCursorRestore { get { return T("System cursor restore pending (retrying...)", "系統游標還原重試中..."); } }
        public static string BalloonRdpSkippedTitle { get { return T("RDP Session Detected", "偵測到遠端桌面 (RDP)"); } }
        public static string BalloonRdpSkippedBody { get { return T("Blackout skipped in a native Remote Desktop (RDP) session per current display/remote settings.", "目前處於 Windows 原生遠端桌面 (RDP) 工作階段，已依目前設定略過黑屏以避免遮蔽遠端畫面。"); } }
        public static string BalloonNoPhysicalTitle { get { return T("No Physical Monitors Found", "未偵測到實體螢幕"); } }
        public static string BalloonNoPhysicalBody { get { return T("All active displays are wireless/virtual; blackout skipped per 'Physical Monitors Only'.", "目前作用中的螢幕皆為無線或虛擬螢幕，已依「僅黑屏實體螢幕」設定略過黑屏。"); } }
        public static string BalloonPassthroughUnsupportedTitle { get { return T("Remote Passthrough Unsupported", "不支援遠端穿透模式"); } }
        public static string BalloonPassthroughUnsupportedBody { get { return T("SetWindowDisplayAffinity(WDA_EXCLUDEFROMCAPTURE) failed or OS is below Windows 10 2004 (Build 19041). Blackout canceled to avoid blinding your remote session.", "系統不支援遠端穿透擷取排除（需 Windows 10 2004 / Build 19041 以上），已取消本次黑屏以避免遮蔽遠端畫面。"); } }
        public static string BalloonPassthroughNeedsHotkeyTitle { get { return T("Valid Hotkey Required", "需要先設定可用熱鍵"); } }
        public static string BalloonPassthroughNeedsHotkeyBody { get { return T("Remote Passthrough disables key/mouse wake, so a working global hotkey is required before entering blackout. Right-click tray -> Set Hotkey.", "遠端穿透模式停用鍵鼠喚醒，必須先設定可用的全域熱鍵才可進入（避免本機無法解除）。請右鍵系統匣 -> 設定熱鍵。"); } }

        // Errors
        public static string ErrShutdownRestore(string msg) { return T("Shutdown restore error: " + msg, "退出還原異常: " + msg); }
        public static string ErrWmiDim(string msg) { return T("WMI dim failed: " + msg, "WMI 調暗失敗: " + msg); }
        public static string ErrWmiRestore(string msg) { return T("WMI restore failed: " + msg, "WMI 還原失敗: " + msg); }
        public static string ErrDdcDim(int err) { return T("DDC/CI dim failed (err=" + err + ")", "DDC/CI 調暗失敗 (err=" + err + ")"); }
        public static string ErrDdcDimEx(string msg) { return T("DDC/CI dim error: " + msg, "DDC/CI 調暗異常: " + msg); }
        public static string ErrDdcRestore(int err) { return T("DDC/CI restore failed (err=" + err + ")", "DDC/CI 還原失敗 (err=" + err + ")"); }
        public static string ErrDdcRestoreEx(string msg) { return T("DDC/CI restore error: " + msg, "DDC/CI 還原異常: " + msg); }
        public static string ErrDdcRetryFailed { get { return T("External monitor DDC/CI restore failed after retries", "外接螢幕 DDC/CI 還原重試後仍失敗"); } }

        // HotkeyDialog
        public static string DlgTitle { get { return T("Set Black Screen Hotkey", "設定黑屏熱鍵"); } }
        public static string DlgPrompt { get { return T("Press a key combination (must include Ctrl / Alt / Shift):", "請直接按下想要的組合鍵（需包含 Ctrl / Alt / Shift）："); } }
        public static string DlgDefaultHint { get { return T("Default: Ctrl + Alt + F7", "預設值：Ctrl + Alt + F7"); } }
        public static string DlgDefaultSelected { get { return T("Default selected. Click OK to apply.", "已選取預設熱鍵，按「確定」套用"); } }
        public static string DlgHotkeyInUse { get { return T("Hotkey is already in use by another app. Try another.", "此熱鍵已被其他程式佔用，請換一組組合鍵"); } }
        public static string DlgModifierRequired { get { return T("Include at least one modifier (Ctrl / Alt / Shift).", "請至少搭配一個修飾鍵（Ctrl / Alt / Shift）"); } }
        public static string DlgApplyHint { get { return T("Click OK to apply this hotkey.", "按「確定」套用此熱鍵"); } }
        public static string DlgReset { get { return T("Reset", "重設預設"); } }
        public static string DlgOk { get { return T("OK", "確定"); } }
        public static string DlgCancel { get { return T("Cancel", "取消"); } }

        // IdleMinutesDialog
        public static string IdleDlgTitle { get { return T("Custom Auto Blackout", "自訂自動黑屏時間"); } }
        public static string IdleDlgPrompt { get { return T("Black out screens after idle for (1 - 1440 minutes):", "系統閒置多久後自動黑屏（1 ～ 1440 分鐘）："); } }
        public static string IdleDlgUnit { get { return T("minutes", "分鐘"); } }

        // StatusPopupForm
        public static string PopupStateIdle { get { return T("Not Blacked Out", "未黑屏"); } }
        public static string PopupStateBlackedOut { get { return T("Black Screen Active", "黑屏中"); } }
        public static string PopupStatePassthrough { get { return T("Remote Passthrough Active", "遠端穿透黑屏中"); } }
        public static string PopupSummaryKeepAwake(bool on) { return T("Keep Awake: " + (on ? "On" : "Off"), "防睡眠：" + (on ? "開" : "關")); }
        public static string PopupSummaryAutoIdle(int minutes)
        {
            if (minutes <= 0) return T("Auto: Off", "自動黑屏：關");
            return T("Auto: " + minutes + "m", "自動黑屏：" + minutes + " 分");
        }
        public static string PopupSummaryPhysicalOnly(bool on) { return T("Physical Only: " + (on ? "On" : "Off"), "僅實體：" + (on ? "開" : "關")); }
        public static string PopupSummaryHideCursor(bool on) { return T("Hide Cursor: " + (on ? "On" : "Off"), "隱藏游標：" + (on ? "開" : "關")); }
        public static string KindInternal { get { return T("Internal", "內建"); } }
        public static string KindWired { get { return T("Wired", "實體外接"); } }
        public static string KindMiracast { get { return T("Wireless", "無線延伸"); } }
        public static string KindVirtual { get { return T("Virtual", "虛擬延伸"); } }
        public static string KindRdp { get { return T("RDP", "遠端桌面"); } }
        public static string KindOther { get { return T("Display", "螢幕"); } }
        public static string MonStateActive { get { return T("Active", "顯示中"); } }
        public static string MonStateBlackedOut { get { return T("Blacked Out", "已黑屏"); } }
        public static string MonStatePassthrough { get { return T("Passthrough", "穿透黑屏"); } }
        public static string MonStateSkipped { get { return T("Not Blacked Out (Skipped)", "未黑屏 (已略過)"); } }
    }

    internal static class NativeMethods
    {
        public static readonly IntPtr DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2 = new IntPtr(-4);
        public static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        public const uint SWP_NOSIZE = 0x0001;
        public const uint SWP_NOMOVE = 0x0002;
        public const uint SWP_NOACTIVATE = 0x0010;
        public const uint SWP_SHOWWINDOW = 0x0040;

        public const int WS_EX_TRANSPARENT = 0x00000020;
        public const int WS_EX_TOOLWINDOW = 0x00000080;
        public const int WS_EX_LAYERED = 0x00080000;
        public const int WS_EX_NOACTIVATE = 0x08000000;
        public const uint LWA_ALPHA = 0x00000002;
        public const uint WDA_EXCLUDEFROMCAPTURE = 0x00000011;

        public const uint QDC_ONLY_ACTIVE_PATHS = 0x00000002;
        public const int ERROR_INSUFFICIENT_BUFFER = 122;
        public const int DISPLAYCONFIG_DEVICE_INFO_GET_SOURCE_NAME = 1;
        public const int DISPLAYCONFIG_DEVICE_INFO_GET_TARGET_NAME = 2;
        public const uint DISPLAYCONFIG_OUTPUT_TECHNOLOGY_OTHER = 0xFFFFFFFFu;
        public const uint DISPLAYCONFIG_OUTPUT_TECHNOLOGY_MIRACAST = 15u;
        public const uint DISPLAYCONFIG_OUTPUT_TECHNOLOGY_INDIRECT_VIRTUAL = 17u;

        public const int WM_KEYDOWN = 0x0100;
        public const int WM_SYSKEYDOWN = 0x0104;
        public const int WM_HOTKEY = 0x0312;
        public const int WM_POWERBROADCAST = 0x0218;
        public const int PBT_APMSUSPEND = 0x0004;
        public const int PBT_APMRESUMESUSPEND = 0x0007;
        public const int PBT_APMRESUMEAUTOMATIC = 0x0012;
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

        [StructLayout(LayoutKind.Sequential)]
        public struct LASTINPUTINFO
        {
            public uint cbSize;
            public uint dwTime;
        }

        public enum QUERY_USER_NOTIFICATION_STATE
        {
            QUNS_NOT_PRESENT = 1,
            QUNS_BUSY = 2,
            QUNS_RUNNING_D3D_FULL_SCREEN = 3,
            QUNS_PRESENTATION_MODE = 4,
            QUNS_ACCEPTS_NOTIFICATIONS = 5,
            QUNS_QUIET_TIME = 6,
            QUNS_APP = 7
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct LUID
        {
            public uint LowPart;
            public int HighPart;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct DISPLAYCONFIG_RATIONAL
        {
            public uint Numerator;
            public uint Denominator;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct DISPLAYCONFIG_PATH_SOURCE_INFO
        {
            public LUID adapterId;
            public uint id;
            public uint modeInfoIdx;
            public uint statusFlags;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct DISPLAYCONFIG_PATH_TARGET_INFO
        {
            public LUID adapterId;
            public uint id;
            public uint modeInfoIdx;
            public uint outputTechnology;
            public uint rotation;
            public uint scaling;
            public DISPLAYCONFIG_RATIONAL refreshRate;
            public uint scanLineOrdering;
            [MarshalAs(UnmanagedType.Bool)]
            public bool targetAvailable;
            public uint statusFlags;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct DISPLAYCONFIG_PATH_INFO
        {
            public DISPLAYCONFIG_PATH_SOURCE_INFO sourceInfo;
            public DISPLAYCONFIG_PATH_TARGET_INFO targetInfo;
            public uint flags;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct DISPLAYCONFIG_MODE_INFO
        {
            public uint infoType;
            public uint id;
            public LUID adapterId;
            // Blittable 48-byte payload (6 x 8-byte ulongs) matching native 64-byte / 8-byte-aligned union
            private ulong _d0;
            private ulong _d1;
            private ulong _d2;
            private ulong _d3;
            private ulong _d4;
            private ulong _d5;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct RTL_OSVERSIONINFOW
        {
            public uint dwOSVersionInfoSize;
            public uint dwMajorVersion;
            public uint dwMinorVersion;
            public uint dwBuildNumber;
            public uint dwPlatformId;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string szCSDVersion;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct DISPLAYCONFIG_DEVICE_INFO_HEADER
        {
            public int type;
            public uint size;
            public LUID adapterId;
            public uint id;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct DISPLAYCONFIG_SOURCE_DEVICE_NAME
        {
            public DISPLAYCONFIG_DEVICE_INFO_HEADER header;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string viewGdiDeviceName;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct DISPLAYCONFIG_TARGET_DEVICE_NAME
        {
            public DISPLAYCONFIG_DEVICE_INFO_HEADER header;
            public uint flags;
            public uint outputTechnology;
            public ushort edidManufactureId;
            public ushort edidProductCodeId;
            public uint connectorInstance;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
            public string monitorFriendlyDeviceName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string monitorDevicePath;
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

        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint crKey, byte bAlpha, uint dwFlags);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool SetWindowDisplayAffinity(IntPtr hWnd, uint dwAffinity);

        [DllImport("user32.dll")]
        public static extern int GetDisplayConfigBufferSizes(uint flags, out uint numPathArrayElements, out uint numModeInfoArrayElements);

        [DllImport("user32.dll")]
        public static extern int QueryDisplayConfig(
            uint flags,
            ref uint numPathArrayElements,
            [Out] DISPLAYCONFIG_PATH_INFO[] pathArray,
            ref uint numModeInfoArrayElements,
            [Out] DISPLAYCONFIG_MODE_INFO[] modeInfoArray,
            IntPtr currentTopologyId);

        [DllImport("user32.dll")]
        public static extern int DisplayConfigGetDeviceInfo(ref DISPLAYCONFIG_SOURCE_DEVICE_NAME requestPacket);

        [DllImport("user32.dll")]
        public static extern int DisplayConfigGetDeviceInfo(ref DISPLAYCONFIG_TARGET_DEVICE_NAME requestPacket);

        [DllImport("ntdll.dll")]
        public static extern int RtlGetVersion(ref RTL_OSVERSIONINFOW versionInformation);

        private static bool? _excludeFromCaptureSupported;

        // WDA_EXCLUDEFROMCAPTURE requires Windows 10 version 2004 (Build 19041) or later;
        // older Windows 10 builds may silently downgrade to WDA_MONITOR (black box in capture) while returning TRUE.
        public static bool IsExcludeFromCaptureSupported()
        {
            if (_excludeFromCaptureSupported.HasValue)
            {
                return _excludeFromCaptureSupported.Value;
            }
            try
            {
                var info = new RTL_OSVERSIONINFOW();
                info.dwOSVersionInfoSize = (uint)Marshal.SizeOf(typeof(RTL_OSVERSIONINFOW));
                if (RtlGetVersion(ref info) == 0)
                {
                    bool ok = (info.dwMajorVersion > 10) ||
                              (info.dwMajorVersion == 10 && info.dwBuildNumber >= 19041);
                    _excludeFromCaptureSupported = ok;
                    return ok;
                }
            }
            catch { }
            _excludeFromCaptureSupported = false;
            return false;
        }

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr RegisterPowerSettingNotification(IntPtr hRecipient, ref Guid PowerSettingGuid, int Flags);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool UnregisterPowerSettingNotification(IntPtr Handle);

        [DllImport("user32.dll")]
        public static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);

        [DllImport("shell32.dll")]
        public static extern int SHQueryUserNotificationState(out QUERY_USER_NOTIFICATION_STATE pquns);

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

        [DllImport("Magnification.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool MagInitialize();

        [DllImport("Magnification.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool MagUninitialize();

        [DllImport("Magnification.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool MagShowSystemCursor([MarshalAs(UnmanagedType.Bool)] bool fShow);
    }

    internal sealed class SavedDdcMonitor
    {
        public string DeviceKey;
        public string Description;
        public uint Brightness;
    }

    internal sealed class SystemCursorHider : IDisposable
    {
        private static readonly string RecoveryDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "BlackScreenTool");
        private static readonly string CursorFlagPath = Path.Combine(RecoveryDir, "cursor_hidden.flag");

        private readonly object _lock = new object();
        private bool _initialized = false;
        private bool _hidden = false;
        private bool _disposed = false;
        private string _lastError = null;

        public bool NeedsRestore
        {
            get { lock (_lock) { return _hidden; } }
        }

        public string LastError
        {
            get { lock (_lock) { return _lastError; } }
        }

        public bool RecoverFromCrashIfNeeded()
        {
            lock (_lock)
            {
                if (_disposed || !File.Exists(CursorFlagPath)) return false;
                // Mark as hidden so Restore() / retry timer will keep retrying if DWM isn't ready yet at logon
                _hidden = true;
                return RestoreLocked();
            }
        }

        public bool Hide()
        {
            lock (_lock)
            {
                if (_disposed) return false;
                if (_hidden) return true;

                try
                {
                    // Require crash-recovery flag on disk BEFORE hiding the global system cursor
                    if (!WriteFlagLocked())
                    {
                        return false;
                    }

                    if (!EnsureInitializedLocked())
                    {
                        Trace.WriteLine("MagInitialize failed: err=" + Marshal.GetLastWin32Error());
                        DeleteFlagLocked();
                        return false;
                    }

                    if (NativeMethods.MagShowSystemCursor(false))
                    {
                        _hidden = true;
                        _lastError = null;
                        return true;
                    }

                    // Retry once after re-initializing Magnification in case DWM previously restarted
                    UninitializeLocked();
                    if (EnsureInitializedLocked() && NativeMethods.MagShowSystemCursor(false))
                    {
                        _hidden = true;
                        _lastError = null;
                        return true;
                    }

                    Trace.WriteLine("MagShowSystemCursor(false) failed: err=" + Marshal.GetLastWin32Error());
                    UninitializeLocked();
                    DeleteFlagLocked();
                }
                catch (Exception ex)
                {
                    Trace.WriteLine("SystemCursorHider.Hide exception: " + ex.Message);
                    UninitializeLocked();
                    DeleteFlagLocked();
                }
                return false;
            }
        }

        public bool Restore()
        {
            lock (_lock)
            {
                return RestoreLocked();
            }
        }

        private bool RestoreLocked()
        {
            if (!_hidden) return true;

            bool tempInitForDisposed = false;
            try
            {
                if (_disposed && !_initialized)
                {
                    tempInitForDisposed = true;
                }

                bool ok = EnsureInitializedLocked() && NativeMethods.MagShowSystemCursor(true);
                if (!ok)
                {
                    // Re-initialize once to recover from DWM / GPU TDR restart
                    UninitializeLocked();
                    ok = EnsureInitializedLocked() && NativeMethods.MagShowSystemCursor(true);
                }

                if (ok)
                {
                    _hidden = false;
                    _lastError = null;
                    DeleteFlagLocked();
                    // On-demand lifecycle: release Magnification immediately when idle so stale DWM state is never held
                    UninitializeLocked();
                    return true;
                }

                int err = Marshal.GetLastWin32Error();
                Trace.WriteLine("MagShowSystemCursor(true) failed: err=" + err);
                _lastError = Strings.ErrCursorRestore;
                if (tempInitForDisposed)
                {
                    UninitializeLocked();
                }
            }
            catch (Exception ex)
            {
                Trace.WriteLine("SystemCursorHider.Restore exception: " + ex.Message);
                _lastError = Strings.ErrCursorRestore;
                if (tempInitForDisposed)
                {
                    UninitializeLocked();
                }
            }
            return false;
        }

        private bool EnsureInitializedLocked()
        {
            if (_initialized) return true;
            _initialized = NativeMethods.MagInitialize();
            return _initialized;
        }

        private void UninitializeLocked()
        {
            if (_initialized)
            {
                try { NativeMethods.MagUninitialize(); } catch { }
                _initialized = false;
            }
        }

        private static bool WriteFlagLocked()
        {
            try
            {
                Directory.CreateDirectory(RecoveryDir);
                File.WriteAllText(CursorFlagPath, "1", Encoding.ASCII);
                return true;
            }
            catch (Exception ex)
            {
                Trace.WriteLine("WriteFlagLocked failed: " + ex.Message);
                return false;
            }
        }

        private static void DeleteFlagLocked()
        {
            try
            {
                if (File.Exists(CursorFlagPath))
                {
                    File.Delete(CursorFlagPath);
                }
            }
            catch { }
        }

        public void Dispose()
        {
            lock (_lock)
            {
                if (_disposed) return;
                RestoreLocked();
                _disposed = true;
                UninitializeLocked();
            }
        }
    }

    internal enum DisplayKind
    {
        Internal,
        Wired,
        Miracast,
        Virtual,
        Rdp,
        Other
    }

    internal sealed class DisplayInfo
    {
        public string GdiDeviceName;
        public string FriendlyName;
        public DisplayKind Kind;
    }

    internal static class DisplayTopologyHelper
    {
        private static bool IsPhysicalKind(DisplayKind kind)
        {
            return kind == DisplayKind.Internal || kind == DisplayKind.Wired;
        }

        private static DisplayKind MapOutputTechnology(uint tech)
        {
            if (tech == 0x80000000u || tech == 6u || tech == 11u || tech == 13u) return DisplayKind.Internal;
            if (tech == NativeMethods.DISPLAYCONFIG_OUTPUT_TECHNOLOGY_MIRACAST) return DisplayKind.Miracast;
            if (tech == NativeMethods.DISPLAYCONFIG_OUTPUT_TECHNOLOGY_INDIRECT_VIRTUAL) return DisplayKind.Virtual;
            if (tech == NativeMethods.DISPLAYCONFIG_OUTPUT_TECHNOLOGY_OTHER) return DisplayKind.Other;
            return DisplayKind.Wired;
        }

        public static Dictionary<string, DisplayInfo> GetActiveDisplayInfos()
        {
            var map = new Dictionary<string, DisplayInfo>(StringComparer.OrdinalIgnoreCase);
            bool isRdp = SystemInformation.TerminalServerSession;
            try
            {
                NativeMethods.DISPLAYCONFIG_PATH_INFO[] paths = null;
                uint pathCount = 0;

                for (int attempt = 0; attempt < 5; attempt++)
                {
                    uint modeCount;
                    int err = NativeMethods.GetDisplayConfigBufferSizes(NativeMethods.QDC_ONLY_ACTIVE_PATHS, out pathCount, out modeCount);
                    if (err != 0)
                    {
                        Trace.WriteLine("GetDisplayConfigBufferSizes failed: err=" + err);
                        return map;
                    }
                    if (pathCount == 0) return map;

                    paths = new NativeMethods.DISPLAYCONFIG_PATH_INFO[pathCount];
                    var modes = new NativeMethods.DISPLAYCONFIG_MODE_INFO[modeCount];
                    err = NativeMethods.QueryDisplayConfig(NativeMethods.QDC_ONLY_ACTIVE_PATHS, ref pathCount, paths, ref modeCount, modes, IntPtr.Zero);
                    if (err == 0) break;
                    if (err != NativeMethods.ERROR_INSUFFICIENT_BUFFER)
                    {
                        Trace.WriteLine("QueryDisplayConfig failed: err=" + err);
                        return map;
                    }
                    paths = null;
                    Thread.Sleep(20);
                }

                if (paths == null)
                {
                    Trace.WriteLine("QueryDisplayConfig exceeded retry limit on ERROR_INSUFFICIENT_BUFFER");
                    return map;
                }

                for (int i = 0; i < pathCount; i++)
                {
                    var src = new NativeMethods.DISPLAYCONFIG_SOURCE_DEVICE_NAME();
                    src.header.type = NativeMethods.DISPLAYCONFIG_DEVICE_INFO_GET_SOURCE_NAME;
                    src.header.size = (uint)Marshal.SizeOf(typeof(NativeMethods.DISPLAYCONFIG_SOURCE_DEVICE_NAME));
                    src.header.adapterId = paths[i].sourceInfo.adapterId;
                    src.header.id = paths[i].sourceInfo.id;

                    if (NativeMethods.DisplayConfigGetDeviceInfo(ref src) != 0) continue;
                    string gdiName = src.viewGdiDeviceName;
                    if (string.IsNullOrEmpty(gdiName)) continue;

                    string friendly = string.Empty;
                    var tgt = new NativeMethods.DISPLAYCONFIG_TARGET_DEVICE_NAME();
                    tgt.header.type = NativeMethods.DISPLAYCONFIG_DEVICE_INFO_GET_TARGET_NAME;
                    tgt.header.size = (uint)Marshal.SizeOf(typeof(NativeMethods.DISPLAYCONFIG_TARGET_DEVICE_NAME));
                    tgt.header.adapterId = paths[i].targetInfo.adapterId;
                    tgt.header.id = paths[i].targetInfo.id;
                    if (NativeMethods.DisplayConfigGetDeviceInfo(ref tgt) == 0)
                    {
                        friendly = (tgt.monitorFriendlyDeviceName ?? string.Empty).Trim();
                    }

                    DisplayKind kind = isRdp ? DisplayKind.Rdp : MapOutputTechnology(paths[i].targetInfo.outputTechnology);

                    DisplayInfo existing;
                    if (!map.TryGetValue(gdiName, out existing))
                    {
                        map[gdiName] = new DisplayInfo
                        {
                            GdiDeviceName = gdiName,
                            FriendlyName = friendly,
                            Kind = kind
                        };
                    }
                    else
                    {
                        // In clone mode (physical + virtual/wireless sharing same GDI device), prefer physical kind
                        if (!isRdp && !IsPhysicalKind(existing.Kind) && IsPhysicalKind(kind))
                        {
                            existing.Kind = kind;
                            if (!string.IsNullOrEmpty(friendly)) existing.FriendlyName = friendly;
                        }
                        else if (string.IsNullOrEmpty(existing.FriendlyName) && !string.IsNullOrEmpty(friendly))
                        {
                            existing.FriendlyName = friendly;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Trace.WriteLine("GetActiveDisplayInfos failed: " + ex.Message);
            }
            return map;
        }

        // Returns GDI device names (e.g. \\.\DISPLAY2) whose active display paths are strictly wireless/virtual.
        // Note: INDIRECT_WIRED (16) is intentionally kept as physical to avoid skipping USB/DisplayLink wired docks.
        public static HashSet<string> GetExcludedWirelessOrVirtualDevices()
        {
            var excluded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                NativeMethods.DISPLAYCONFIG_PATH_INFO[] paths = null;
                uint pathCount = 0;

                for (int attempt = 0; attempt < 5; attempt++)
                {
                    uint modeCount;
                    int err = NativeMethods.GetDisplayConfigBufferSizes(NativeMethods.QDC_ONLY_ACTIVE_PATHS, out pathCount, out modeCount);
                    if (err != 0)
                    {
                        Trace.WriteLine("GetDisplayConfigBufferSizes failed: err=" + err);
                        return excluded;
                    }
                    if (pathCount == 0) return excluded;

                    paths = new NativeMethods.DISPLAYCONFIG_PATH_INFO[pathCount];
                    var modes = new NativeMethods.DISPLAYCONFIG_MODE_INFO[modeCount];
                    err = NativeMethods.QueryDisplayConfig(NativeMethods.QDC_ONLY_ACTIVE_PATHS, ref pathCount, paths, ref modeCount, modes, IntPtr.Zero);
                    if (err == 0) break;
                    if (err != NativeMethods.ERROR_INSUFFICIENT_BUFFER)
                    {
                        Trace.WriteLine("QueryDisplayConfig failed: err=" + err);
                        return excluded;
                    }
                    paths = null;
                    Thread.Sleep(20);
                }

                if (paths == null)
                {
                    Trace.WriteLine("QueryDisplayConfig exceeded retry limit on ERROR_INSUFFICIENT_BUFFER");
                    return excluded;
                }

                var hasPhysical = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var hasVirtualOrWireless = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                for (int i = 0; i < pathCount; i++)
                {
                    var src = new NativeMethods.DISPLAYCONFIG_SOURCE_DEVICE_NAME();
                    src.header.type = NativeMethods.DISPLAYCONFIG_DEVICE_INFO_GET_SOURCE_NAME;
                    src.header.size = (uint)Marshal.SizeOf(typeof(NativeMethods.DISPLAYCONFIG_SOURCE_DEVICE_NAME));
                    src.header.adapterId = paths[i].sourceInfo.adapterId;
                    src.header.id = paths[i].sourceInfo.id;

                    if (NativeMethods.DisplayConfigGetDeviceInfo(ref src) != 0) continue;
                    string gdiName = src.viewGdiDeviceName;
                    if (string.IsNullOrEmpty(gdiName)) continue;

                    uint tech = paths[i].targetInfo.outputTechnology;
                    bool isWirelessOrVirtual =
                        tech == NativeMethods.DISPLAYCONFIG_OUTPUT_TECHNOLOGY_MIRACAST ||
                        tech == NativeMethods.DISPLAYCONFIG_OUTPUT_TECHNOLOGY_INDIRECT_VIRTUAL ||
                        tech == NativeMethods.DISPLAYCONFIG_OUTPUT_TECHNOLOGY_OTHER;

                    if (isWirelessOrVirtual)
                        hasVirtualOrWireless.Add(gdiName);
                    else
                        hasPhysical.Add(gdiName);
                }

                foreach (string dev in hasVirtualOrWireless)
                {
                    if (!hasPhysical.Contains(dev))
                    {
                        excluded.Add(dev);
                    }
                }
            }
            catch (Exception ex)
            {
                Trace.WriteLine("GetExcludedWirelessOrVirtualDevices failed: " + ex.Message);
            }
            return excluded;
        }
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

        // Short lock: only guards state fields (never held during WMI/DDC-CI I/O)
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
        private HashSet<string> _desiredExcludedDevices = null;
        private bool _currentlyDimmed = false;
        private long _generation = 0;
        private bool _probeRequested = false;
        private bool _probeCompleted = false;
        private bool _wmiSupported = false;
        private string[] _ddcMonitorNames = new string[0];
        private bool _stopping = false;
        private bool _disposed = false;
        private string _lastError = null;
        private bool _stateWmiDimmed = false;
        private HashSet<string> _stateDdcDimmedDevices = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public string LastError
        {
            get { lock (_stateLock) { return _lastError; } }
        }

        public void GetDimmedSnapshot(out bool wmiDimmed, out HashSet<string> ddcDimmedDevices)
        {
            lock (_stateLock)
            {
                wmiDimmed = _stateWmiDimmed;
                ddcDimmedDevices = new HashSet<string>(_stateDdcDimmedDevices, StringComparer.OrdinalIgnoreCase);
            }
        }

        private void UpdateDimmedSnapshotLocked()
        {
            bool wmi = _currentlyDimmed && _wmiSaved.Count > 0;
            var ddc = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (_currentlyDimmed)
            {
                for (int i = 0; i < _ddcSaved.Count; i++)
                {
                    string key = _ddcSaved[i].DeviceKey;
                    if (string.IsNullOrEmpty(key)) continue;
                    int sep = key.IndexOf('|');
                    ddc.Add(sep > 0 ? key.Substring(0, sep) : key);
                }
            }
            lock (_stateLock)
            {
                _stateWmiDimmed = wmi;
                _stateDdcDimmedDevices = ddc;
            }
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

        private void SetError(string err)
        {
            lock (_stateLock)
            {
                _lastError = err;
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

        public void RequestDimAsync(bool dimInternalWmi, bool dimExternalDdc, HashSet<string> excludedDevices)
        {
            HashSet<string> snapshot = (excludedDevices != null && excludedDevices.Count > 0)
                ? new HashSet<string>(excludedDevices, StringComparer.OrdinalIgnoreCase)
                : null;
            lock (_stateLock)
            {
                if (_stopping) return;
                _desiredDimmed = true;
                _desiredDimWmi = dimInternalWmi;
                _desiredDimDdc = dimExternalDdc;
                _desiredExcludedDevices = snapshot;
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
                    UpdateDimmedSnapshotLocked();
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
                    SetError(Strings.ErrShutdownRestore(ex.Message));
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
                HashSet<string> excludedDevices;
                long gen;

                lock (_stateLock)
                {
                    if (_stopping) return;
                    hasGenWork = (_generation != processedGen);
                    wantDim = _desiredDimmed;
                    wantWmi = _desiredDimWmi;
                    wantDdc = _desiredDimDdc;
                    excludedDevices = _desiredExcludedDevices;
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
                        ExecuteDim(gen, wantWmi, wantDdc, excludedDevices);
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
                                            if (string.IsNullOrEmpty(desc)) desc = Strings.GenericExternalMonitor;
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

        private void ExecuteDim(long gen, bool dimInternalWmi, bool dimExternalDdc, HashSet<string> excludedDevices)
        {
            lock (_ioLock)
            {
                if (_currentlyDimmed || IsStale(gen)) return;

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
                        string msg = Strings.ErrWmiDim(ex.Message);
                        SetError(msg);
                        Trace.WriteLine(msg);
                    }
                }

                if (IsStale(gen))
                {
                    RestoreWmiLocked();
                    if (_wmiSaved.Count == 0 && _ddcSaved.Count == 0) DeleteRecoveryFileLocked();
                    return;
                }

                if (dimExternalDdc)
                {
                    try
                    {
                        NativeMethods.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr hMon, IntPtr hdc, ref NativeMethods.RECT rect, IntPtr data) =>
                        {
                            if (IsStale(gen)) return false;

                            string devName = GetSafeDeviceName(hMon);
                            if (excludedDevices != null && excludedDevices.Contains(devName))
                            {
                                return true;
                            }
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
                                                    string msg = Strings.ErrDdcDim(Marshal.GetLastWin32Error());
                                                    SetError(msg);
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
                        string msg = Strings.ErrDdcDimEx(ex.Message);
                        SetError(msg);
                        Trace.WriteLine(msg);
                    }
                }

                if (IsStale(gen))
                {
                    RestoreWmiLocked();
                    bool ddcDone = RestoreDdcOnceLocked();
                    _currentlyDimmed = false;
                    UpdateDimmedSnapshotLocked();
                    if (_wmiSaved.Count == 0 && ddcDone) DeleteRecoveryFileLocked();
                    else SaveRecoveryFileLocked();
                    return;
                }

                _currentlyDimmed = true;
                UpdateDimmedSnapshotLocked();
                SetError(null);
            }
        }

        private void ExecuteRestoreWithRetry(long gen)
        {
            bool ddcPending;
            lock (_ioLock)
            {
                _currentlyDimmed = false;
                UpdateDimmedSnapshotLocked();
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
                SetError(null);
            }
            else
            {
                string msg = Strings.ErrDdcRetryFailed;
                SetError(msg);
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
                    string msg = Strings.ErrWmiRestore(ex.Message);
                    SetError(msg);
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
                                            string msg = Strings.ErrDdcRestore(Marshal.GetLastWin32Error());
                                            SetError(msg);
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
                string msg = Strings.ErrDdcRestoreEx(ex.Message);
                SetError(msg);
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

            if (m.Msg == NativeMethods.WM_POWERBROADCAST)
            {
                int w = m.WParam.ToInt32();
                if (w == NativeMethods.PBT_APMSUSPEND ||
                    w == NativeMethods.PBT_APMRESUMEAUTOMATIC ||
                    w == NativeMethods.PBT_APMRESUMESUSPEND)
                {
                    if (_onDisplayTurnedOn != null) _onDisplayTurnedOn();
                }
                else if (w == NativeMethods.PBT_POWERSETTINGCHANGE && m.LParam != IntPtr.Zero)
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
        private readonly bool _passthroughMode;
        private bool _passthroughRevealed = false;

        public BlackOverlayForm(Rectangle bounds, Cursor blankCursor, Action onWake, bool passthroughMode)
        {
            _onWake = onWake;
            _passthroughMode = passthroughMode;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Color.Black;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            KeyPreview = !passthroughMode;
            if (!passthroughMode)
            {
                Cursor = blankCursor;
            }
            Location = bounds.Location;
            Size = bounds.Size;

            if (!passthroughMode)
            {
                MouseDown += (s, e) => { if (_onWake != null) _onWake(); };
                KeyDown += (s, e) =>
                {
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                    if (_onWake != null) _onWake();
                };
            }
        }

        protected override bool ShowWithoutActivation
        {
            get { return _passthroughMode; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                if (_passthroughMode)
                {
                    cp.ExStyle |= NativeMethods.WS_EX_LAYERED |
                                  NativeMethods.WS_EX_TRANSPARENT |
                                  NativeMethods.WS_EX_NOACTIVATE |
                                  NativeMethods.WS_EX_TOOLWINDOW;
                }
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if (_passthroughMode)
            {
                // Start invisible (alpha=0) before first Show() so remote capture never sees a 1-frame black flash;
                // if handle is later recreated after reveal, immediately re-apply affinity before setting alpha=255.
                bool affinityOk = NativeMethods.SetWindowDisplayAffinity(Handle, NativeMethods.WDA_EXCLUDEFROMCAPTURE);
                byte alpha = (_passthroughRevealed && affinityOk) ? (byte)255 : (byte)0;
                NativeMethods.SetLayeredWindowAttributes(Handle, 0, alpha, NativeMethods.LWA_ALPHA);
            }
        }

        // Called after Show() registers the layered window with DWM: enforces capture exclusion first, then reveals opaque black
        public bool FinalizePassthroughReveal()
        {
            if (!_passthroughMode) return true;
            if (!NativeMethods.SetWindowDisplayAffinity(Handle, NativeMethods.WDA_EXCLUDEFROMCAPTURE))
            {
                Trace.WriteLine("SetWindowDisplayAffinity failed: err=" + Marshal.GetLastWin32Error());
                return false;
            }
            if (!NativeMethods.SetLayeredWindowAttributes(Handle, 0, 255, NativeMethods.LWA_ALPHA))
            {
                Trace.WriteLine("SetLayeredWindowAttributes(255) failed: err=" + Marshal.GetLastWin32Error());
                return false;
            }
            _passthroughRevealed = true;
            return true;
        }

        protected override void WndProc(ref Message m)
        {
            if (!_passthroughMode && (m.Msg == NativeMethods.WM_KEYDOWN || m.Msg == NativeMethods.WM_SYSKEYDOWN))
            {
                if ((m.LParam.ToInt64() & 0x40000000L) != 0)
                {
                    return;
                }
            }
            base.WndProc(ref m);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (_passthroughMode)
            {
                return base.ProcessCmdKey(ref msg, keyData);
            }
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

            Text = Strings.DlgTitle;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(360, 155);
            KeyPreview = true;

            var lbl = new Label
            {
                Text = Strings.DlgPrompt,
                Location = new Point(14, 14),
                Size = new Size(332, 22)
            };

            _previewFont = new Font("Segoe UI", 11f, FontStyle.Bold);
            _previewBox = new TextBox
            {
                ReadOnly = true,
                TextAlign = HorizontalAlignment.Center,
                Font = _previewFont,
                Location = new Point(14, 42),
                Size = new Size(332, 30),
                Text = HotkeyFormatter.Format(SelectedModifiers, SelectedKey)
            };

            _hintLabel = new Label
            {
                Text = Strings.DlgDefaultHint,
                ForeColor = Color.DimGray,
                Location = new Point(14, 78),
                Size = new Size(332, 20)
            };

            var btnReset = new Button
            {
                Text = Strings.DlgReset,
                Location = new Point(14, 112),
                Size = new Size(88, 28)
            };
            btnReset.Click += (s, e) =>
            {
                SelectedModifiers = NativeMethods.MOD_CONTROL | NativeMethods.MOD_ALT;
                SelectedKey = Keys.F7;
                _previewBox.Text = HotkeyFormatter.Format(SelectedModifiers, SelectedKey);
                _hintLabel.ForeColor = Color.DimGray;
                _hintLabel.Text = Strings.DlgDefaultSelected;
            };

            var btnOk = new Button
            {
                Text = Strings.DlgOk,
                Location = new Point(184, 112),
                Size = new Size(76, 28)
            };
            btnOk.Click += (s, e) =>
            {
                if (_tryApply != null && !_tryApply(SelectedModifiers, SelectedKey))
                {
                    _hintLabel.ForeColor = Color.Firebrick;
                    _hintLabel.Text = Strings.DlgHotkeyInUse;
                    return;
                }
                DialogResult = DialogResult.OK;
                Close();
            };

            var btnCancel = new Button
            {
                Text = Strings.DlgCancel,
                DialogResult = DialogResult.Cancel,
                Location = new Point(270, 112),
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
                _hintLabel.Text = Strings.DlgModifierRequired;
                return true;
            }

            SelectedModifiers = mods;
            SelectedKey = keyCode;
            _previewBox.Text = HotkeyFormatter.Format(SelectedModifiers, SelectedKey);
            _hintLabel.ForeColor = Color.DimGray;
            _hintLabel.Text = Strings.DlgApplyHint;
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

    internal sealed class IdleMinutesDialog : Form
    {
        private readonly NumericUpDown _numMinutes;

        public int SelectedMinutes
        {
            get { return (int)_numMinutes.Value; }
        }

        public IdleMinutesDialog(int initialMinutes)
        {
            Text = Strings.IdleDlgTitle;
            AutoScaleDimensions = new SizeF(96f, 96f);
            AutoScaleMode = AutoScaleMode.Dpi;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(340, 125);

            var lbl = new Label
            {
                Text = Strings.IdleDlgPrompt,
                AutoSize = true,
                Location = new Point(14, 14)
            };

            int clamped = initialMinutes >= 1 && initialMinutes <= 1440 ? initialMinutes : 5;
            _numMinutes = new NumericUpDown
            {
                Minimum = 1,
                Maximum = 1440,
                Value = clamped,
                Location = new Point(14, 44),
                Size = new Size(100, 24)
            };

            var lblUnit = new Label
            {
                Text = Strings.IdleDlgUnit,
                AutoSize = true,
                Location = new Point(122, 47)
            };

            var btnOk = new Button
            {
                Text = Strings.DlgOk,
                DialogResult = DialogResult.OK,
                Location = new Point(164, 84),
                Size = new Size(76, 28)
            };

            var btnCancel = new Button
            {
                Text = Strings.DlgCancel,
                DialogResult = DialogResult.Cancel,
                Location = new Point(250, 84),
                Size = new Size(76, 28)
            };

            Controls.Add(lbl);
            Controls.Add(_numMinutes);
            Controls.Add(lblUnit);
            Controls.Add(btnOk);
            Controls.Add(btnCancel);

            AcceptButton = btnOk;
            CancelButton = btnCancel;
        }
    }

    internal sealed class StatusPopupForm : Form
    {
        internal sealed class MonitorRowData
        {
            public string Label;
            public string StateText;
            public Color StateColor;
        }

        private static readonly Color BgColor = Color.FromArgb(24, 24, 30);
        private static readonly Color BorderColor = Color.FromArgb(65, 72, 86);
        private static readonly Color DividerColor = Color.FromArgb(52, 58, 70);
        private static readonly Color TextPrimary = Color.FromArgb(236, 240, 246);
        private static readonly Color TextMuted = Color.FromArgb(160, 168, 184);
        private static readonly Color DotIdle = Color.FromArgb(88, 196, 130);
        private static readonly Color DotBlackout = Color.FromArgb(255, 168, 76);
        private static readonly Color DotPassthrough = Color.FromArgb(100, 180, 255);
        private static readonly Color StateSkippedColor = Color.FromArgb(150, 158, 172);

        private readonly System.Windows.Forms.Timer _dismissTimer;
        private readonly Font _headerFont;
        private readonly Font _summaryFont;
        private readonly Font _rowFont;
        private readonly Font _rowBoldFont;

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_TOOLWINDOW;
                return cp;
            }
        }

        public StatusPopupForm(
            bool isBlackedOut,
            bool isPassthrough,
            string hotkeyText,
            bool keepAwake,
            int idleMinutes,
            bool physicalOnly,
            bool hideCursor,
            List<MonitorRowData> rows)
        {
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96f, 96f);
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            BackColor = BgColor;
            ForeColor = TextPrimary;
            DoubleBuffered = true;

            _headerFont = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            _summaryFont = new Font("Segoe UI", 8.25f, FontStyle.Regular);
            _rowFont = new Font("Segoe UI", 8.5f, FontStyle.Regular);
            _rowBoldFont = new Font("Segoe UI", 8.5f, FontStyle.Bold);

            _dismissTimer = new System.Windows.Forms.Timer { Interval = 3500 };
            _dismissTimer.Tick += (s, e) => Close();

            int width = 340;
            int padX = 14;
            int y = 12;

            Color dotColor = isBlackedOut ? (isPassthrough ? DotPassthrough : DotBlackout) : DotIdle;
            string headerText = isBlackedOut
                ? (isPassthrough ? Strings.PopupStatePassthrough : Strings.PopupStateBlackedOut)
                : Strings.PopupStateIdle;

            var lblDot = new Label
            {
                Text = "\u25CF",
                Font = _headerFont,
                ForeColor = dotColor,
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(padX, y)
            };
            var lblHeader = new Label
            {
                Text = headerText,
                Font = _headerFont,
                ForeColor = TextPrimary,
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(padX + 18, y)
            };
            var lblHotkey = new Label
            {
                Text = hotkeyText,
                Font = _summaryFont,
                ForeColor = TextMuted,
                BackColor = Color.Transparent,
                AutoSize = true,
                TextAlign = ContentAlignment.MiddleRight
            };

            Controls.Add(lblDot);
            Controls.Add(lblHeader);
            Controls.Add(lblHotkey);
            lblHotkey.Location = new Point(width - padX - lblHotkey.PreferredWidth, y + 2);
            y += 24;

            string secondPart = isPassthrough
                ? Strings.PopupSummaryHideCursor(hideCursor)
                : Strings.PopupSummaryPhysicalOnly(physicalOnly);
            string summary = Strings.PopupSummaryKeepAwake(keepAwake) + "  |  " +
                             Strings.PopupSummaryAutoIdle(idleMinutes) + "  |  " +
                             secondPart;
            var lblSummary = new Label
            {
                Text = summary,
                Font = _summaryFont,
                ForeColor = TextMuted,
                BackColor = Color.Transparent,
                AutoSize = false,
                Size = new Size(width - padX * 2, 18),
                AutoEllipsis = true,
                Location = new Point(padX, y)
            };
            Controls.Add(lblSummary);
            y += 22;

            var divider = new Panel
            {
                BackColor = DividerColor,
                Location = new Point(padX, y),
                Size = new Size(width - padX * 2, 1)
            };
            Controls.Add(divider);
            y += 9;

            if (rows != null && rows.Count > 0)
            {
                for (int i = 0; i < rows.Count; i++)
                {
                    var r = rows[i];
                    var lblState = new Label
                    {
                        Text = r.StateText,
                        Font = _rowBoldFont,
                        ForeColor = r.StateColor,
                        BackColor = Color.Transparent,
                        AutoSize = true
                    };
                    int stateWidth = lblState.PreferredWidth;
                    var lblName = new Label
                    {
                        Text = r.Label,
                        Font = _rowFont,
                        ForeColor = TextPrimary,
                        BackColor = Color.Transparent,
                        AutoSize = false,
                        AutoEllipsis = true,
                        Location = new Point(padX, y),
                        Size = new Size(Math.Max(60, width - padX * 2 - stateWidth - 10), 20)
                    };
                    lblState.Location = new Point(width - padX - stateWidth, y);

                    Controls.Add(lblName);
                    Controls.Add(lblState);
                    y += 22;
                }
            }
            else
            {
                var lblEmpty = new Label
                {
                    Text = "-",
                    Font = _rowFont,
                    ForeColor = StateSkippedColor,
                    BackColor = Color.Transparent,
                    AutoSize = true,
                    Location = new Point(padX, y)
                };
                Controls.Add(lblEmpty);
                y += 22;
            }

            ClientSize = new Size(width, y + 10);

            WireMouseEvents(this);
            foreach (Control c in Controls)
            {
                WireMouseEvents(c);
            }

            Rectangle wa = Screen.PrimaryScreen != null
                ? Screen.PrimaryScreen.WorkingArea
                : new Rectangle(0, 0, 1280, 720);
            Location = new Point(wa.Right - Width - 12, wa.Bottom - Height - 12);
        }

        private void WireMouseEvents(Control ctrl)
        {
            ctrl.MouseEnter += (s, e) => _dismissTimer.Stop();
            ctrl.MouseLeave += (s, e) =>
            {
                if (!IsDisposed && !ClientRectangle.Contains(PointToClient(Cursor.Position)))
                {
                    _dismissTimer.Start();
                }
            };
            ctrl.MouseClick += (s, e) => Close();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            _dismissTimer.Start();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var pen = new Pen(BorderColor, 1f))
            {
                e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                try { _dismissTimer.Stop(); _dismissTimer.Dispose(); } catch { }
                try { _headerFont.Dispose(); } catch { }
                try { _summaryFont.Dispose(); } catch { }
                try { _rowFont.Dispose(); } catch { }
                try { _rowBoldFont.Dispose(); } catch { }
            }
            base.Dispose(disposing);
        }
    }

    internal sealed class BlackScreenContext : ApplicationContext
    {
        private const string StartupRegPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string SettingsRegPath = @"Software\BlackScreenTool";
        private const string KeepAwakeRegValue = "KeepAwake";
        private const string WakeOnMouseMoveRegValue = "WakeOnMouseMove";
        private const string PhysicalMonitorsOnlyRegValue = "PhysicalMonitorsOnly";
        private const string RemotePassthroughRegValue = "RemotePassthrough";
        private const string HideCursorPassthroughRegValue = "HideCursorInPassthrough";
        private const string DimInternalWmiRegValue = "DimInternalWmi";
        private const string DimExternalDdcRegValue = "DimExternalDdc";
        private const string HotkeyModifiersRegValue = "HotkeyModifiers";
        private const string HotkeyKeyRegValue = "HotkeyKey";
        private const string LanguageRegValue = "Language";
        private const string IdleMinutesRegValue = "IdleMinutes";
        private const string PauseFullscreenRegValue = "PauseInFullscreen";
        private const string StartupAppName = "BlackScreenTool";
        private const int WakeGraceMs = 350;
        private const int MaxIdleMinutes = 1440;
        private const long MouseWakeThresholdSq = 80L * 80L; // 80px deadzone to ignore sensor noise / desk vibration
        private static readonly int[] IdlePresets = new[] { 0, 1, 3, 5, 10, 15, 30 };

        private const uint DefaultHotkeyModifiers = NativeMethods.MOD_CONTROL | NativeMethods.MOD_ALT;
        private const Keys DefaultHotkeyKey = Keys.F7;

        private readonly NotifyIcon _trayIcon;
        private readonly ContextMenuStrip _trayMenu;
        private readonly ToolStripMenuItem _blackoutItem;
        private readonly ToolStripMenuItem _setHotkeyItem;
        private readonly ToolStripMenuItem _idleMenu;
        private readonly Dictionary<int, ToolStripMenuItem> _idlePresetItems = new Dictionary<int, ToolStripMenuItem>();
        private readonly ToolStripMenuItem _idleCustomItem;
        private readonly ToolStripMenuItem _pauseFullscreenItem;
        private readonly ToolStripMenuItem _keepAwakeItem;
        private readonly ToolStripMenuItem _wakeOnMouseMoveItem;
        private readonly ToolStripMenuItem _physicalOnlyItem;
        private readonly ToolStripMenuItem _remotePassthroughItem;
        private readonly ToolStripMenuItem _hideCursorPassthroughItem;
        private readonly ToolStripMenuItem _dimInternalWmiItem;
        private readonly ToolStripMenuItem _dimExternalDdcItem;
        private readonly ToolStripMenuItem _startupItem;
        private readonly ToolStripMenuItem _languageMenu;
        private readonly ToolStripMenuItem _langAutoItem;
        private readonly ToolStripMenuItem _langEnItem;
        private readonly ToolStripMenuItem _langZhTwItem;
        private readonly ToolStripMenuItem _statusItem;
        private readonly ToolStripMenuItem _exitItem;
        private readonly BrightnessController _brightness = new BrightnessController();
        private readonly SystemCursorHider _cursorHider = new SystemCursorHider();
        private readonly List<Form> _blackForms = new List<Form>();
        private readonly IntPtr _blankCursorHandle;
        private readonly Cursor _blankCursor;
        private readonly Icon _appIcon;
        private readonly Control _invoker;
        private readonly AppMessageWindow _messageWindow;
        private readonly System.Windows.Forms.Timer _idleTimer;
        private readonly System.Windows.Forms.Timer _wakeWatchTimer;
        private readonly System.Windows.Forms.Timer _passthroughTopMostTimer;
        private readonly System.Windows.Forms.Timer _displayChangeTimer;
        private readonly System.Windows.Forms.Timer _cursorRetryTimer;

        private uint _hotkeyModifiers;
        private Keys _hotkeyKey;
        private bool _hotkeyRegistered = false;
        private bool _keepAwakeEnabled = true;
        private bool _wakeOnMouseMoveEnabled = true;
        private bool _physicalMonitorsOnly = false;
        private bool _remotePassthroughEnabled = false;
        private bool _hideCursorPassthroughEnabled = false;
        private bool _dimInternalWmiEnabled = true;
        private bool _dimExternalDdcEnabled = true;
        private int _idleMinutes = 0;
        private bool _pauseInFullscreen = true;
        private uint _idleBaseTick = 0;
        private uint _enteredTick = 0;
        private bool _enteredByAutoIdle = false;
        private bool _enteredInPassthrough = false;
        private bool _mouseWakeOriginCaptured = false;
        private Point _mouseWakeOrigin = Point.Empty;
        private bool _hotkeyDialogOpen = false;
        private bool _idleDialogOpen = false;
        private volatile bool _isBlackedOut = false;
        private bool _rebuildingForms = false;
        private bool _cleanedUp = false;
        private HashSet<string> _activeExcludedDevices = null;
        private StatusPopupForm _statusPopup = null;
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private long _enteredMs = 0;

        public BlackScreenContext()
        {
            _invoker = new Control();
            _invoker.CreateControl();

            Strings.SetMode(LoadLanguageSetting());

            _blankCursor = CreateBlankCursor(out _blankCursorHandle);
            _appIcon = LoadAppIcon();
            _keepAwakeEnabled = LoadBoolSetting(KeepAwakeRegValue, true);
            _wakeOnMouseMoveEnabled = LoadBoolSetting(WakeOnMouseMoveRegValue, true);
            _physicalMonitorsOnly = LoadBoolSetting(PhysicalMonitorsOnlyRegValue, false);
            _remotePassthroughEnabled = LoadBoolSetting(RemotePassthroughRegValue, false);
            _hideCursorPassthroughEnabled = LoadBoolSetting(HideCursorPassthroughRegValue, false);
            _dimInternalWmiEnabled = LoadBoolSetting(DimInternalWmiRegValue, true);
            _dimExternalDdcEnabled = LoadBoolSetting(DimExternalDdcRegValue, true);
            _idleMinutes = LoadIntSetting(IdleMinutesRegValue, 0, 0, MaxIdleMinutes);
            _pauseInFullscreen = LoadBoolSetting(PauseFullscreenRegValue, true);
            LoadHotkeySetting(out _hotkeyModifiers, out _hotkeyKey);

            _trayMenu = new ContextMenuStrip { ShowItemToolTips = true };
            _blackoutItem = new ToolStripMenuItem("", null, (s, e) =>
            {
                if (_hotkeyDialogOpen || _idleDialogOpen) return;
                if (_isBlackedOut)
                    ExitBlackScreen();
                else
                    EnterBlackScreen(_keepAwakeEnabled, false);
            });
            _setHotkeyItem = new ToolStripMenuItem("", null, OnOpenHotkeyDialog);

            _idleMenu = new ToolStripMenuItem("");
            foreach (int m in IdlePresets)
            {
                int minutesCopy = m;
                var presetItem = new ToolStripMenuItem("", null, (s, e) => OnSelectIdleMinutes(minutesCopy));
                _idlePresetItems[minutesCopy] = presetItem;
                _idleMenu.DropDownItems.Add(presetItem);
            }
            _idleCustomItem = new ToolStripMenuItem("", null, OnOpenIdleCustomDialog);
            _idleMenu.DropDownItems.Add(_idleCustomItem);
            _idleMenu.DropDownItems.Add(new ToolStripSeparator());
            _pauseFullscreenItem = new ToolStripMenuItem("", null, OnTogglePauseFullscreen) { Checked = _pauseInFullscreen };
            _idleMenu.DropDownItems.Add(_pauseFullscreenItem);

            _keepAwakeItem = new ToolStripMenuItem("", null, OnToggleKeepAwake) { Checked = _keepAwakeEnabled };
            _wakeOnMouseMoveItem = new ToolStripMenuItem("", null, OnToggleWakeOnMouseMove) { Checked = _wakeOnMouseMoveEnabled };
            _physicalOnlyItem = new ToolStripMenuItem("", null, OnTogglePhysicalOnly) { Checked = _physicalMonitorsOnly };
            _remotePassthroughItem = new ToolStripMenuItem("", null, OnToggleRemotePassthrough) { Checked = _remotePassthroughEnabled };
            _hideCursorPassthroughItem = new ToolStripMenuItem("", null, OnToggleHideCursorPassthrough) { Checked = _hideCursorPassthroughEnabled };
            _dimInternalWmiItem = new ToolStripMenuItem("", null, OnToggleDimInternalWmi) { Enabled = false };
            _dimExternalDdcItem = new ToolStripMenuItem("", null, OnToggleDimExternalDdc) { Enabled = false };
            _startupItem = new ToolStripMenuItem("", null, OnToggleStartup) { Checked = IsStartupEnabled() };

            _langAutoItem = new ToolStripMenuItem("", null, (s, e) => OnSelectLanguage(UiLanguage.Auto));
            _langEnItem = new ToolStripMenuItem(Strings.MenuLangEn, null, (s, e) => OnSelectLanguage(UiLanguage.En));
            _langZhTwItem = new ToolStripMenuItem(Strings.MenuLangZhTw, null, (s, e) => OnSelectLanguage(UiLanguage.ZhTw));
            _languageMenu = new ToolStripMenuItem("");
            _languageMenu.DropDownItems.Add(_langAutoItem);
            _languageMenu.DropDownItems.Add(_langEnItem);
            _languageMenu.DropDownItems.Add(_langZhTwItem);

            _statusItem = new ToolStripMenuItem("") { Enabled = false };
            _exitItem = new ToolStripMenuItem("", null, (s, e) => ExitThread());

            _trayMenu.Items.Add(_blackoutItem);
            _trayMenu.Items.Add(_setHotkeyItem);
            _trayMenu.Items.Add(_idleMenu);
            _trayMenu.Items.Add(new ToolStripSeparator());
            _trayMenu.Items.Add(_keepAwakeItem);
            _trayMenu.Items.Add(_wakeOnMouseMoveItem);
            _trayMenu.Items.Add(_physicalOnlyItem);
            _trayMenu.Items.Add(_remotePassthroughItem);
            _trayMenu.Items.Add(_hideCursorPassthroughItem);
            _trayMenu.Items.Add(_dimInternalWmiItem);
            _trayMenu.Items.Add(_dimExternalDdcItem);
            _trayMenu.Items.Add(_startupItem);
            _trayMenu.Items.Add(_languageMenu);
            _trayMenu.Items.Add(_statusItem);
            _trayMenu.Items.Add(new ToolStripSeparator());
            _trayMenu.Items.Add(_exitItem);
            _trayMenu.Opening += (s, e) =>
            {
                UpdateTrayLabels();
                _setHotkeyItem.Enabled = !_isBlackedOut;
                _keepAwakeItem.Checked = _keepAwakeEnabled;
                _wakeOnMouseMoveItem.Checked = _wakeOnMouseMoveEnabled;
                _physicalOnlyItem.Checked = _physicalMonitorsOnly;
                RefreshPassthroughMenuItem();
                RefreshIdleMenuItems();
                RefreshCapabilityMenuItems();
                _startupItem.Checked = IsStartupEnabled();
                RefreshStatusItem();
            };

            _trayIcon = new NotifyIcon
            {
                Icon = _appIcon,
                ContextMenuStrip = _trayMenu,
                Visible = true
            };
            _trayIcon.MouseClick += OnTrayIconMouseClick;

            _messageWindow = new AppMessageWindow(OnHotkeyPressed, OnDisplayTurnedOn);

            _idleTimer = new System.Windows.Forms.Timer { Interval = 1000 };
            _idleTimer.Tick += OnIdleTimerTick;
            _wakeWatchTimer = new System.Windows.Forms.Timer { Interval = 150 };
            _wakeWatchTimer.Tick += OnWakeWatchTick;
            _passthroughTopMostTimer = new System.Windows.Forms.Timer { Interval = 1000 };
            _passthroughTopMostTimer.Tick += OnPassthroughTopMostTick;
            _displayChangeTimer = new System.Windows.Forms.Timer { Interval = 250 };
            _displayChangeTimer.Tick += OnDisplayChangeDebounceTick;
            _cursorRetryTimer = new System.Windows.Forms.Timer { Interval = 1000 };
            _cursorRetryTimer.Tick += OnCursorRetryTick;
            ResetIdleBaseline();
            UpdateIdleTimerState();

            int err;
            _hotkeyRegistered = _messageWindow.RegisterAppHotkey(_hotkeyModifiers, _hotkeyKey, out err);
            ApplyLanguage();

            if (!_hotkeyRegistered)
            {
                string hkText = HotkeyFormatter.Format(_hotkeyModifiers, _hotkeyKey);
                _trayIcon.ShowBalloonTip(5000, Strings.BalloonHotkeyTitle, Strings.BalloonHotkeyBody(hkText, err), ToolTipIcon.Warning);
            }

            bool brRecovered = _brightness.RecoverFromCrashIfNeeded();
            bool curRecovered = _cursorHider.RecoverFromCrashIfNeeded();
            if (_cursorHider.NeedsRestore)
            {
                _cursorRetryTimer.Start();
            }

            if (brRecovered && curRecovered)
            {
                _trayIcon.ShowBalloonTip(4000, Strings.BalloonCombinedRecoveryTitle, Strings.BalloonCombinedRecoveryBody, ToolTipIcon.Info);
            }
            else if (brRecovered)
            {
                _trayIcon.ShowBalloonTip(4000, Strings.BalloonRecoveryTitle, Strings.BalloonRecoveryBody, ToolTipIcon.Info);
            }
            else if (curRecovered)
            {
                _trayIcon.ShowBalloonTip(4000, Strings.BalloonCursorRecoveryTitle, Strings.BalloonCursorRecoveryBody, ToolTipIcon.Info);
            }

            _brightness.ProbeCapabilitiesAsync();

            SystemEvents.SessionEnding += OnSessionEnding;
            SystemEvents.SessionSwitch += OnSessionSwitch;
            SystemEvents.PowerModeChanged += OnPowerModeChanged;
            SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
        }

        private void OnSelectLanguage(UiLanguage mode)
        {
            Strings.SetMode(mode);
            SaveLanguageSetting(mode);
            ApplyLanguage();
        }

        private void ApplyLanguage()
        {
            _setHotkeyItem.Text = Strings.MenuSetHotkey;
            _keepAwakeItem.Text = Strings.MenuKeepAwake;
            _wakeOnMouseMoveItem.Text = Strings.MenuWakeOnMouseMove;
            _wakeOnMouseMoveItem.ToolTipText = Strings.TipWakeOnMouseMove;
            _physicalOnlyItem.Text = Strings.MenuPhysicalOnly;
            _physicalOnlyItem.ToolTipText = Strings.TipPhysicalOnly;
            RefreshPassthroughMenuItem();
            _startupItem.Text = Strings.MenuRunAtStartup;
            _languageMenu.Text = Strings.MenuLanguage;
            _langAutoItem.Text = Strings.MenuLangAuto;
            _langAutoItem.Checked = (Strings.CurrentMode == UiLanguage.Auto);
            _langEnItem.Checked = (Strings.CurrentMode == UiLanguage.En);
            _langZhTwItem.Checked = (Strings.CurrentMode == UiLanguage.ZhTw);
            _exitItem.Text = Strings.MenuExit;

            UpdateTrayLabels();
            RefreshIdleMenuItems();
            RefreshCapabilityMenuItems();
            RefreshStatusItem();
        }

        private void RefreshStatusItem()
        {
            string st;
            if (!_hotkeyRegistered)
            {
                st = Strings.StatusHotkeyConflict;
            }
            else if (!string.IsNullOrEmpty(_cursorHider.LastError))
            {
                st = _cursorHider.LastError;
            }
            else
            {
                string err = _brightness.LastError;
                st = string.IsNullOrEmpty(err) ? Strings.StatusOk : err;
            }
            _statusItem.Text = Strings.StatusPrefix(st);
        }

        private void OnHotkeyPressed()
        {
            if (_hotkeyDialogOpen || _idleDialogOpen) return;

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
                EnterBlackScreen(_keepAwakeEnabled, false);
            }
        }

        private void OnDisplayTurnedOn()
        {
            // AppMessageWindow.WndProc already runs on UI thread; update synchronously before WM_TIMER can fire
            ResetIdleBaseline();
            ExitBlackScreen();
        }

        public void EnterBlackScreen(bool keepAwake, bool triggeredByAutoIdle)
        {
            if (_isBlackedOut) return;

            // Auto Blackout never uses Remote Passthrough to prevent blind input injection if user forgets it is enabled
            bool usePassthrough = !triggeredByAutoIdle && _remotePassthroughEnabled;

            // Protect native Windows RDP sessions when either Physical Monitors Only or Remote Passthrough is active
            if ((_physicalMonitorsOnly || usePassthrough) && SystemInformation.TerminalServerSession)
            {
                ResetIdleBaseline();
                if (!triggeredByAutoIdle)
                {
                    _trayIcon.ShowBalloonTip(4000, Strings.BalloonRdpSkippedTitle, Strings.BalloonRdpSkippedBody, ToolTipIcon.Info);
                }
                return;
            }

            if (usePassthrough)
            {
                if (!NativeMethods.IsExcludeFromCaptureSupported())
                {
                    ResetIdleBaseline();
                    _trayIcon.ShowBalloonTip(5000, Strings.BalloonPassthroughUnsupportedTitle, Strings.BalloonPassthroughUnsupportedBody, ToolTipIcon.Warning);
                    return;
                }
                if (!_hotkeyRegistered)
                {
                    ResetIdleBaseline();
                    _trayIcon.ShowBalloonTip(5000, Strings.BalloonPassthroughNeedsHotkeyTitle, Strings.BalloonPassthroughNeedsHotkeyBody, ToolTipIcon.Warning);
                    return;
                }
            }

            HashSet<string> excludedDevices = _physicalMonitorsOnly
                ? DisplayTopologyHelper.GetExcludedWirelessOrVirtualDevices()
                : null;

            bool affinityFailed;
            List<Form> newForms = CreateBlackFormsForAllMonitors(excludedDevices, usePassthrough, out affinityFailed);
            if (affinityFailed)
            {
                ResetIdleBaseline();
                _trayIcon.ShowBalloonTip(5000, Strings.BalloonPassthroughUnsupportedTitle, Strings.BalloonPassthroughUnsupportedBody, ToolTipIcon.Warning);
                return;
            }
            if (newForms.Count == 0)
            {
                ResetIdleBaseline();
                if (!triggeredByAutoIdle && _physicalMonitorsOnly)
                {
                    _trayIcon.ShowBalloonTip(4000, Strings.BalloonNoPhysicalTitle, Strings.BalloonNoPhysicalBody, ToolTipIcon.Info);
                }
                return;
            }

            _blackForms.AddRange(newForms);
            _activeExcludedDevices = excludedDevices != null
                ? new HashSet<string>(excludedDevices, StringComparer.OrdinalIgnoreCase)
                : null;
            _isBlackedOut = true;
            _enteredByAutoIdle = triggeredByAutoIdle;
            _enteredInPassthrough = usePassthrough;
            _mouseWakeOriginCaptured = false;
            _enteredMs = _clock.ElapsedMilliseconds;
            _enteredTick = unchecked((uint)Environment.TickCount);

            ApplyExecutionState(keepAwake);

            if (_enteredInPassthrough)
            {
                _passthroughTopMostTimer.Start();
                if (_hideCursorPassthroughEnabled)
                {
                    _cursorRetryTimer.Stop();
                    if (!_cursorHider.Hide())
                    {
                        _trayIcon.ShowBalloonTip(4000, Strings.BalloonHideCursorFailedTitle, Strings.BalloonHideCursorFailedBody, ToolTipIcon.Warning);
                    }
                }
            }
            else
            {
                _wakeWatchTimer.Start();
            }

            UpdateTrayLabels();
            _brightness.RequestDimAsync(_dimInternalWmiEnabled, _dimExternalDdcEnabled, excludedDevices);
        }

        private static void ApplyExecutionState(bool keepAwake)
        {
            try
            {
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
            }
            catch { }
        }

        public void ExitBlackScreen()
        {
            // Always attempt cursor restoration first so unlock/resume/reconnect self-heals even if
            // a previous Restore() failed while on the Winlogon lock desktop
            EnsureCursorRestored();

            if (!_isBlackedOut) return;
            _isBlackedOut = false;
            _activeExcludedDevices = null;
            _enteredByAutoIdle = false;
            _enteredInPassthrough = false;
            _wakeWatchTimer.Stop();
            _passthroughTopMostTimer.Stop();
            _displayChangeTimer.Stop();
            ResetIdleBaseline();

            CloseFormsList(_blackForms);
            EnsureCursorRestored();
            UpdateTrayLabels();

            ApplyExecutionState(false);
            _brightness.RequestRestoreAsync();
        }

        private void EnsureCursorRestored()
        {
            if (!_cursorHider.NeedsRestore)
            {
                _cursorRetryTimer.Stop();
                return;
            }

            if (_cursorHider.Restore())
            {
                _cursorRetryTimer.Stop();
            }
            else if (!_cleanedUp && !_cursorRetryTimer.Enabled)
            {
                _cursorRetryTimer.Start();
            }
        }

        private void OnCursorRetryTick(object sender, EventArgs e)
        {
            if (_cleanedUp || !_cursorHider.NeedsRestore ||
                (_isBlackedOut && _enteredInPassthrough && _hideCursorPassthroughEnabled))
            {
                _cursorRetryTimer.Stop();
                return;
            }

            if (_cursorHider.Restore())
            {
                _cursorRetryTimer.Stop();
            }
        }

        public void EmergencyRestore()
        {
            try
            {
                if (_cursorHider.NeedsRestore)
                {
                    bool restoredOnUi = false;
                    try
                    {
                        if (_invoker != null && !_invoker.IsDisposed && _invoker.IsHandleCreated && _invoker.InvokeRequired)
                        {
                            // Bounded wait on STA UI thread to respect Magnification.dll thread affinity without risking deadlock
                            IAsyncResult ar = _invoker.BeginInvoke((Action)(() => _cursorHider.Restore()));
                            if (ar.AsyncWaitHandle.WaitOne(500))
                            {
                                restoredOnUi = !_cursorHider.NeedsRestore;
                            }
                        }
                    }
                    catch { }

                    if (!restoredOnUi && _cursorHider.NeedsRestore)
                    {
                        _cursorHider.Restore();
                    }
                }
            }
            catch { }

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

        private List<Form> CreateBlackFormsForAllMonitors(HashSet<string> excludedDevices, bool passthroughMode, out bool affinityFailed)
        {
            affinityFailed = false;
            var createdForms = new List<Form>();
            var rects = new List<NativeMethods.RECT>();
            NativeMethods.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr hMon, IntPtr hdc, ref NativeMethods.RECT rect, IntPtr data) =>
            {
                var mi = new NativeMethods.MONITORINFOEX();
                mi.cbSize = Marshal.SizeOf(typeof(NativeMethods.MONITORINFOEX));
                if (NativeMethods.GetMonitorInfo(hMon, ref mi))
                {
                    if (excludedDevices != null && !string.IsNullOrEmpty(mi.szDevice) && excludedDevices.Contains(mi.szDevice))
                    {
                        return true;
                    }
                    rects.Add(mi.rcMonitor);
                }
                else
                {
                    rects.Add(rect);
                }
                return true;
            }, IntPtr.Zero);

            if (rects.Count == 0)
            {
                return createdForms;
            }

            uint swpFlags = passthroughMode
                ? (NativeMethods.SWP_SHOWWINDOW | NativeMethods.SWP_NOACTIVATE)
                : NativeMethods.SWP_SHOWWINDOW;

            try
            {
                foreach (var r in rects)
                {
                    int w = r.Right - r.Left;
                    int h = r.Bottom - r.Top;
                    var bounds = new Rectangle(r.Left, r.Top, w, h);

                    var f = new BlackOverlayForm(bounds, _blankCursor, OnWakeRequested, passthroughMode);
                    f.FormClosed += (s, e) =>
                    {
                        if (_isBlackedOut && !_rebuildingForms)
                        {
                            ExitBlackScreen();
                        }
                    };

                    createdForms.Add(f);
                    f.Show();

                    if (passthroughMode)
                    {
                        if (!f.FinalizePassthroughReveal())
                        {
                            affinityFailed = true;
                            CloseFormsList(createdForms);
                            return createdForms;
                        }
                    }

                    NativeMethods.SetWindowPos(f.Handle, NativeMethods.HWND_TOPMOST, r.Left, r.Top, w, h, swpFlags);
                }

                if (!passthroughMode && createdForms.Count > 0)
                {
                    createdForms[0].Activate();
                    NativeMethods.SetForegroundWindow(createdForms[0].Handle);
                }
            }
            catch
            {
                CloseFormsList(createdForms);
                throw;
            }

            return createdForms;
        }

        private static void CloseFormsList(List<Form> forms)
        {
            var formsCopy = new List<Form>(forms);
            forms.Clear();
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
            if (_hotkeyDialogOpen || _idleDialogOpen || _isBlackedOut) return;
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
                ResetIdleBaseline();
            }
        }

        private void OnDisplaySettingsChanged(object sender, EventArgs e)
        {
            _brightness.ProbeCapabilitiesAsync();

            BeginInvokeOnUi(() =>
            {
                if (_cleanedUp || !_isBlackedOut) return;
                // Debounce rapid burst of DisplaySettingsChanged events (hotplug / resolution / HDR switches)
                _displayChangeTimer.Stop();
                _displayChangeTimer.Start();
            });
        }

        private void OnDisplayChangeDebounceTick(object sender, EventArgs e)
        {
            _displayChangeTimer.Stop();
            if (_cleanedUp || !_isBlackedOut) return;

            if ((_physicalMonitorsOnly || _enteredInPassthrough) && SystemInformation.TerminalServerSession)
            {
                ExitBlackScreen();
                return;
            }

            bool affinityFailed = false;
            List<Form> newForms = null;
            _rebuildingForms = true;
            try
            {
                HashSet<string> excluded = _physicalMonitorsOnly
                    ? DisplayTopologyHelper.GetExcludedWirelessOrVirtualDevices()
                    : null;

                // Create new overlays BEFORE closing old overlays so local desktop never flashes exposed
                newForms = CreateBlackFormsForAllMonitors(excluded, _enteredInPassthrough, out affinityFailed);
                if (newForms.Count > 0 && !affinityFailed)
                {
                    var oldForms = new List<Form>(_blackForms);
                    _blackForms.Clear();
                    _blackForms.AddRange(newForms);
                    _activeExcludedDevices = excluded != null
                        ? new HashSet<string>(excluded, StringComparer.OrdinalIgnoreCase)
                        : null;
                    CloseFormsList(oldForms);
                }
            }
            catch (Exception ex)
            {
                Trace.WriteLine("Display rebuild failed: " + ex.Message);
                _rebuildingForms = false;
                ExitBlackScreen();
                return;
            }
            finally
            {
                _rebuildingForms = false;
            }

            if (affinityFailed)
            {
                ExitBlackScreen();
                _trayIcon.ShowBalloonTip(5000, Strings.BalloonPassthroughUnsupportedTitle, Strings.BalloonPassthroughUnsupportedBody, ToolTipIcon.Warning);
            }
            else if (newForms == null || newForms.Count == 0)
            {
                ExitBlackScreen();
            }
        }

        private void OnPassthroughTopMostTick(object sender, EventArgs e)
        {
            if (_cleanedUp || !_isBlackedOut || !_enteredInPassthrough)
            {
                _passthroughTopMostTimer.Stop();
                return;
            }

            for (int i = 0; i < _blackForms.Count; i++)
            {
                var f = _blackForms[i];
                if (!f.IsDisposed && f.IsHandleCreated)
                {
                    NativeMethods.SetWindowPos(
                        f.Handle,
                        NativeMethods.HWND_TOPMOST,
                        0, 0, 0, 0,
                        NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
                }
            }
        }

        private void OnSessionEnding(object sender, SessionEndingEventArgs e)
        {
            InvokeOnUi(() =>
            {
                ExitBlackScreen();
                _cursorHider.Restore();
                _brightness.RestoreSyncForShutdown();
            });
        }

        private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
        {
            if (e.Reason == SessionSwitchReason.SessionLock ||
                e.Reason == SessionSwitchReason.SessionUnlock ||
                e.Reason == SessionSwitchReason.ConsoleDisconnect ||
                e.Reason == SessionSwitchReason.RemoteDisconnect)
            {
                BeginInvokeOnUi(() =>
                {
                    ResetIdleBaseline();
                    ExitBlackScreen();
                });
            }
            else if (e.Reason == SessionSwitchReason.RemoteConnect ||
                     e.Reason == SessionSwitchReason.ConsoleConnect)
            {
                BeginInvokeOnUi(() =>
                {
                    ResetIdleBaseline();
                    if (!_isBlackedOut)
                    {
                        EnsureCursorRestored();
                    }
                    else if (SystemInformation.TerminalServerSession &&
                             (_physicalMonitorsOnly || _enteredInPassthrough))
                    {
                        ExitBlackScreen();
                    }
                });
            }
        }

        private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode == PowerModes.Resume || e.Mode == PowerModes.Suspend)
            {
                BeginInvokeOnUi(() =>
                {
                    ResetIdleBaseline();
                    ExitBlackScreen();
                });
            }
            else if (e.Mode == PowerModes.StatusChange)
            {
                BeginInvokeOnUi(() =>
                {
                    // If AC is unplugged during an auto-blackout, release keep-awake so battery won't drain overnight
                    if (_isBlackedOut && _enteredByAutoIdle &&
                        SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Offline)
                    {
                        try { NativeMethods.SetThreadExecutionState(NativeMethods.ES_CONTINUOUS); } catch { }
                    }
                });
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
            if (_isBlackedOut)
            {
                bool allowKeepAwake = _keepAwakeEnabled &&
                    (!_enteredByAutoIdle || SystemInformation.PowerStatus.PowerLineStatus != PowerLineStatus.Offline);
                ApplyExecutionState(allowKeepAwake);
            }
            UpdateTrayLabels();
        }

        private void OnToggleWakeOnMouseMove(object sender, EventArgs e)
        {
            _wakeOnMouseMoveEnabled = !_wakeOnMouseMoveEnabled;
            _wakeOnMouseMoveItem.Checked = _wakeOnMouseMoveEnabled;
            SaveBoolSetting(WakeOnMouseMoveRegValue, _wakeOnMouseMoveEnabled);
        }

        private void OnTogglePhysicalOnly(object sender, EventArgs e)
        {
            _physicalMonitorsOnly = !_physicalMonitorsOnly;
            _physicalOnlyItem.Checked = _physicalMonitorsOnly;
            SaveBoolSetting(PhysicalMonitorsOnlyRegValue, _physicalMonitorsOnly);
            if (_isBlackedOut)
            {
                ExitBlackScreen();
            }
        }

        private void OnToggleRemotePassthrough(object sender, EventArgs e)
        {
            if (!NativeMethods.IsExcludeFromCaptureSupported()) return;
            _remotePassthroughEnabled = !_remotePassthroughEnabled;
            _remotePassthroughItem.Checked = _remotePassthroughEnabled;
            SaveBoolSetting(RemotePassthroughRegValue, _remotePassthroughEnabled);
            RefreshPassthroughMenuItem();
            if (_isBlackedOut)
            {
                ExitBlackScreen();
            }
        }

        private void OnToggleHideCursorPassthrough(object sender, EventArgs e)
        {
            if (!NativeMethods.IsExcludeFromCaptureSupported() || !_remotePassthroughEnabled) return;
            _hideCursorPassthroughEnabled = !_hideCursorPassthroughEnabled;
            _hideCursorPassthroughItem.Checked = _hideCursorPassthroughEnabled;
            SaveBoolSetting(HideCursorPassthroughRegValue, _hideCursorPassthroughEnabled);

            if (_isBlackedOut && _enteredInPassthrough)
            {
                if (_hideCursorPassthroughEnabled)
                {
                    // Exit blackout before enabling cursor hiding so remote users without hotkey forwarding aren't trapped blind
                    ExitBlackScreen();
                }
                else
                {
                    EnsureCursorRestored();
                }
            }
        }

        private void RefreshPassthroughMenuItem()
        {
            bool supported = NativeMethods.IsExcludeFromCaptureSupported();
            if (supported)
            {
                _remotePassthroughItem.Text = Strings.MenuRemotePassthrough;
                _remotePassthroughItem.Enabled = true;
                _remotePassthroughItem.Checked = _remotePassthroughEnabled;
                _remotePassthroughItem.ToolTipText = Strings.TipRemotePassthrough;
            }
            else
            {
                _remotePassthroughItem.Text = Strings.MenuRemotePassthroughUnsupported;
                _remotePassthroughItem.Enabled = false;
                _remotePassthroughItem.Checked = false;
                _remotePassthroughItem.ToolTipText = Strings.TipRemotePassthroughUnsupported;
            }

            _hideCursorPassthroughItem.Text = Strings.MenuHideCursorPassthrough;
            if (supported && _remotePassthroughEnabled)
            {
                _hideCursorPassthroughItem.Enabled = true;
                _hideCursorPassthroughItem.Checked = _hideCursorPassthroughEnabled;
                _hideCursorPassthroughItem.ToolTipText = Strings.TipHideCursorPassthrough;
            }
            else
            {
                _hideCursorPassthroughItem.Enabled = false;
                _hideCursorPassthroughItem.Checked = false;
                _hideCursorPassthroughItem.ToolTipText = supported
                    ? Strings.TipHideCursorPassthroughDisabled
                    : Strings.TipRemotePassthroughUnsupported;
            }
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

        private void OnSelectIdleMinutes(int minutes)
        {
            if (_cleanedUp) return;
            if (minutes < 0) minutes = 0;
            if (minutes > MaxIdleMinutes) minutes = MaxIdleMinutes;
            _idleMinutes = minutes;
            SaveIntSetting(IdleMinutesRegValue, _idleMinutes);
            ResetIdleBaseline();
            UpdateIdleTimerState();
            RefreshIdleMenuItems();
            UpdateTrayLabels();
        }

        private void OnOpenIdleCustomDialog(object sender, EventArgs e)
        {
            if (_idleDialogOpen || _hotkeyDialogOpen || _isBlackedOut) return;
            _idleDialogOpen = true;
            try
            {
                using (var dlg = new IdleMinutesDialog(_idleMinutes > 0 ? _idleMinutes : 5))
                {
                    if (dlg.ShowDialog() == DialogResult.OK)
                    {
                        OnSelectIdleMinutes(dlg.SelectedMinutes);
                    }
                }
            }
            finally
            {
                _idleDialogOpen = false;
                ResetIdleBaseline();
            }
        }

        private void OnTogglePauseFullscreen(object sender, EventArgs e)
        {
            _pauseInFullscreen = !_pauseInFullscreen;
            _pauseFullscreenItem.Checked = _pauseInFullscreen;
            SaveBoolSetting(PauseFullscreenRegValue, _pauseInFullscreen);
            ResetIdleBaseline();
        }

        private void RefreshIdleMenuItems()
        {
            _idleMenu.Text = Strings.MenuAutoBlackout(_idleMinutes);
            bool matchedPreset = false;
            foreach (var kv in _idlePresetItems)
            {
                kv.Value.Text = kv.Key == 0 ? Strings.MenuIdleOff : Strings.MenuIdleMinutes(kv.Key);
                bool isSel = (kv.Key == _idleMinutes);
                kv.Value.Checked = isSel;
                if (isSel) matchedPreset = true;
            }
            bool isCustom = (_idleMinutes > 0 && !matchedPreset);
            _idleCustomItem.Text = Strings.MenuIdleCustom(_idleMinutes, isCustom);
            _idleCustomItem.Checked = isCustom;
            _idleCustomItem.Enabled = !_isBlackedOut;
            _pauseFullscreenItem.Text = Strings.MenuPauseFullscreen;
            _pauseFullscreenItem.Checked = _pauseInFullscreen;
        }

        private void ResetIdleBaseline()
        {
            _idleBaseTick = unchecked((uint)Environment.TickCount);
        }

        private void UpdateIdleTimerState()
        {
            if (_idleMinutes > 0 && !_cleanedUp)
            {
                if (!_idleTimer.Enabled) _idleTimer.Start();
            }
            else
            {
                if (_idleTimer.Enabled) _idleTimer.Stop();
            }
        }

        private void OnWakeWatchTick(object sender, EventArgs e)
        {
            if (_cleanedUp || !_isBlackedOut)
            {
                _wakeWatchTimer.Stop();
                return;
            }

            long elapsed = _clock.ElapsedMilliseconds - _enteredMs;
            if (elapsed < WakeGraceMs)
            {
                return;
            }

            if (_wakeOnMouseMoveEnabled)
            {
                Point curPos = Cursor.Position;
                if (!_mouseWakeOriginCaptured)
                {
                    _mouseWakeOrigin = curPos;
                    _mouseWakeOriginCaptured = true;
                }
                else
                {
                    long dx = (long)curPos.X - _mouseWakeOrigin.X;
                    long dy = (long)curPos.Y - _mouseWakeOrigin.Y;
                    if (dx * dx + dy * dy >= MouseWakeThresholdSq)
                    {
                        ExitBlackScreen();
                        return;
                    }
                }
            }

            // Only fall back to GetLastInputInfo wake if none of our overlay forms currently holds foreground focus
            // (e.g. SetForegroundWindow blocked by ForegroundLockTimeout, UIPI elevated window, or stolen focus)
            IntPtr fg = NativeMethods.GetForegroundWindow();
            for (int i = 0; i < _blackForms.Count; i++)
            {
                if (!_blackForms[i].IsDisposed && _blackForms[i].Handle == fg)
                {
                    return;
                }
            }

            var lii = new NativeMethods.LASTINPUTINFO();
            lii.cbSize = (uint)Marshal.SizeOf(typeof(NativeMethods.LASTINPUTINFO));
            if (NativeMethods.GetLastInputInfo(ref lii))
            {
                uint sinceEnter = unchecked(lii.dwTime - _enteredTick);
                // Ignore inputs that occurred before (or within WakeGraceMs of) entering blackout
                if (sinceEnter >= (uint)WakeGraceMs && sinceEnter < 0x80000000u)
                {
                    ExitBlackScreen();
                }
            }
        }

        private void OnIdleTimerTick(object sender, EventArgs e)
        {
            if (_cleanedUp || _idleMinutes <= 0) return;

            if (_isBlackedOut || _hotkeyDialogOpen || _idleDialogOpen || _trayMenu.Visible)
            {
                ResetIdleBaseline();
                return;
            }

            var lii = new NativeMethods.LASTINPUTINFO();
            lii.cbSize = (uint)Marshal.SizeOf(typeof(NativeMethods.LASTINPUTINFO));
            if (!NativeMethods.GetLastInputInfo(ref lii))
            {
                return;
            }

            uint now = unchecked((uint)Environment.TickCount);
            uint inputIdleMs = unchecked(now - lii.dwTime);

            // Skip Shell IPC while user is actively using keyboard/mouse
            if (inputIdleMs < 5000u)
            {
                return;
            }

            if (ShouldPauseAutoBlackout())
            {
                ResetIdleBaseline();
                return;
            }

            uint baseIdleMs = unchecked(now - _idleBaseTick);
            uint effectiveIdleMs = Math.Min(inputIdleMs, baseIdleMs);
            uint thresholdMs = (uint)_idleMinutes * 60000u;

            if (effectiveIdleMs >= thresholdMs)
            {
                // On battery power, never hold keep-awake during unattended auto-blackout to prevent battery drain
                bool allowKeepAwake = _keepAwakeEnabled &&
                    (SystemInformation.PowerStatus.PowerLineStatus != PowerLineStatus.Offline);
                EnterBlackScreen(allowKeepAwake, true);
                if (!_isBlackedOut)
                {
                    // Prevent 1 Hz retry loop if blackout was skipped (e.g. RDP or no physical monitors)
                    ResetIdleBaseline();
                }
            }
        }

        private bool ShouldPauseAutoBlackout()
        {
            try
            {
                NativeMethods.QUERY_USER_NOTIFICATION_STATE state;
                if (NativeMethods.SHQueryUserNotificationState(out state) != 0)
                {
                    // Fail-closed if Shell/Explorer is unavailable or on secure desktop
                    return true;
                }

                if (state == NativeMethods.QUERY_USER_NOTIFICATION_STATE.QUNS_NOT_PRESENT)
                {
                    return true;
                }
                if (_pauseInFullscreen &&
                    (state == NativeMethods.QUERY_USER_NOTIFICATION_STATE.QUNS_BUSY ||
                     state == NativeMethods.QUERY_USER_NOTIFICATION_STATE.QUNS_RUNNING_D3D_FULL_SCREEN ||
                     state == NativeMethods.QUERY_USER_NOTIFICATION_STATE.QUNS_PRESENTATION_MODE ||
                     state == NativeMethods.QUERY_USER_NOTIFICATION_STATE.QUNS_APP))
                {
                    return true;
                }
                return false;
            }
            catch
            {
                return true;
            }
        }

        private void RefreshCapabilityMenuItems()
        {
            bool probed;
            bool wmiSupported;
            string[] ddcNames;
            _brightness.GetCapabilities(out probed, out wmiSupported, out ddcNames);

            if (!probed)
            {
                _dimInternalWmiItem.Text = Strings.WmiProbing;
                _dimInternalWmiItem.Enabled = false;
                _dimInternalWmiItem.Checked = false;
                _dimInternalWmiItem.ToolTipText = Strings.WmiTipProbing;

                _dimExternalDdcItem.Text = Strings.DdcProbing;
                _dimExternalDdcItem.Enabled = false;
                _dimExternalDdcItem.Checked = false;
                _dimExternalDdcItem.ToolTipText = Strings.DdcTipProbing;
                return;
            }

            if (wmiSupported)
            {
                _dimInternalWmiItem.Text = Strings.WmiSupported;
                _dimInternalWmiItem.Enabled = true;
                _dimInternalWmiItem.Checked = _dimInternalWmiEnabled;
                _dimInternalWmiItem.ToolTipText = Strings.WmiTipSupported;
            }
            else
            {
                _dimInternalWmiItem.Text = Strings.WmiUnsupported;
                _dimInternalWmiItem.Enabled = false;
                _dimInternalWmiItem.Checked = false;
                _dimInternalWmiItem.ToolTipText = Strings.WmiTipUnsupported;
            }

            if (ddcNames != null && ddcNames.Length > 0)
            {
                _dimExternalDdcItem.Text = Strings.DdcSupported;
                _dimExternalDdcItem.Enabled = true;
                _dimExternalDdcItem.Checked = _dimExternalDdcEnabled;
                _dimExternalDdcItem.ToolTipText = Strings.DdcTipSupported(ddcNames);
            }
            else
            {
                _dimExternalDdcItem.Text = Strings.DdcUnsupported;
                _dimExternalDdcItem.Enabled = false;
                _dimExternalDdcItem.Checked = false;
                _dimExternalDdcItem.ToolTipText = Strings.DdcTipUnsupported;
            }
        }

        private void OnTrayIconMouseClick(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || _cleanedUp) return;

            if (_statusPopup != null && !_statusPopup.IsDisposed)
            {
                _statusPopup.Close();
                _statusPopup = null;
                return;
            }

            var displayInfos = DisplayTopologyHelper.GetActiveDisplayInfos();
            bool wmiDimmed;
            HashSet<string> ddcDimmed;
            _brightness.GetDimmedSnapshot(out wmiDimmed, out ddcDimmed);

            var rows = new List<StatusPopupForm.MonitorRowData>();
            int index = 1;
            NativeMethods.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr hMon, IntPtr hdc, ref NativeMethods.RECT rect, IntPtr data) =>
            {
                string devName = string.Empty;
                var mi = new NativeMethods.MONITORINFOEX();
                mi.cbSize = Marshal.SizeOf(typeof(NativeMethods.MONITORINFOEX));
                if (NativeMethods.GetMonitorInfo(hMon, ref mi) && !string.IsNullOrEmpty(mi.szDevice))
                {
                    devName = mi.szDevice;
                }

                DisplayInfo info = null;
                if (!string.IsNullOrEmpty(devName))
                {
                    displayInfos.TryGetValue(devName, out info);
                }

                DisplayKind kind = info != null ? info.Kind : DisplayKind.Other;
                string kindText = FormatDisplayKind(kind);
                string friendly = (info != null && !string.IsNullOrEmpty(info.FriendlyName))
                    ? info.FriendlyName
                    : (string.IsNullOrEmpty(devName) ? kindText : devName);

                bool isSkipped = _isBlackedOut && _activeExcludedDevices != null &&
                                 !string.IsNullOrEmpty(devName) && _activeExcludedDevices.Contains(devName);

                string stateText;
                Color stateColor;
                if (!_isBlackedOut)
                {
                    stateText = Strings.MonStateActive;
                    stateColor = Color.FromArgb(88, 196, 130);
                }
                else if (isSkipped)
                {
                    stateText = Strings.MonStateSkipped;
                    stateColor = Color.FromArgb(150, 158, 172);
                }
                else
                {
                    string dimSuffix = string.Empty;
                    if (kind == DisplayKind.Internal && wmiDimmed)
                        dimSuffix = " (WMI 0)";
                    else if (!string.IsNullOrEmpty(devName) && ddcDimmed != null && ddcDimmed.Contains(devName))
                        dimSuffix = " (DDC 0)";

                    if (_enteredInPassthrough)
                    {
                        stateText = Strings.MonStatePassthrough + dimSuffix;
                        stateColor = Color.FromArgb(100, 180, 255);
                    }
                    else
                    {
                        stateText = Strings.MonStateBlackedOut + dimSuffix;
                        stateColor = Color.FromArgb(255, 168, 76);
                    }
                }

                rows.Add(new StatusPopupForm.MonitorRowData
                {
                    Label = index + ". " + friendly + " [" + kindText + "]",
                    StateText = stateText,
                    StateColor = stateColor
                });
                index++;
                return true;
            }, IntPtr.Zero);

            string hk = HotkeyFormatter.Format(_hotkeyModifiers, _hotkeyKey);
            _statusPopup = new StatusPopupForm(
                _isBlackedOut,
                _enteredInPassthrough,
                hk,
                _keepAwakeEnabled,
                _idleMinutes,
                _physicalMonitorsOnly,
                _hideCursorPassthroughEnabled,
                rows);
            _statusPopup.FormClosed += (s, args) =>
            {
                if (_statusPopup == s) _statusPopup = null;
            };
            _statusPopup.Show();
        }

        private static string FormatDisplayKind(DisplayKind kind)
        {
            switch (kind)
            {
                case DisplayKind.Internal: return Strings.KindInternal;
                case DisplayKind.Wired: return Strings.KindWired;
                case DisplayKind.Miracast: return Strings.KindMiracast;
                case DisplayKind.Virtual: return Strings.KindVirtual;
                case DisplayKind.Rdp: return Strings.KindRdp;
                default: return Strings.KindOther;
            }
        }

        private void UpdateTrayLabels()
        {
            string hk = HotkeyFormatter.Format(_hotkeyModifiers, _hotkeyKey);
            _blackoutItem.Text = _isBlackedOut ? Strings.MenuExitBlackout(hk) : Strings.MenuBlackout(hk);
            _trayIcon.Text = Strings.TrayTooltip(hk, _keepAwakeEnabled, _idleMinutes);
        }

        private static UiLanguage LoadLanguageSetting()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(SettingsRegPath, false))
                {
                    if (key == null) return UiLanguage.Auto;
                    return Strings.ParseMode(Convert.ToString(key.GetValue(LanguageRegValue)));
                }
            }
            catch
            {
                return UiLanguage.Auto;
            }
        }

        private static void SaveLanguageSetting(UiLanguage mode)
        {
            try
            {
                using (var key = Registry.CurrentUser.CreateSubKey(SettingsRegPath))
                {
                    if (key != null)
                    {
                        key.SetValue(LanguageRegValue, Strings.SerializeMode(mode), RegistryValueKind.String);
                    }
                }
            }
            catch { }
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

        private static int LoadIntSetting(string valueName, int defaultValue, int min, int max)
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(SettingsRegPath, false))
                {
                    if (key == null) return defaultValue;
                    object val = key.GetValue(valueName);
                    if (val == null) return defaultValue;
                    int n = Convert.ToInt32(val);
                    if (n < min) return min;
                    if (n > max) return max;
                    return n;
                }
            }
            catch
            {
                return defaultValue;
            }
        }

        private static void SaveIntSetting(string valueName, int value)
        {
            try
            {
                using (var key = Registry.CurrentUser.CreateSubKey(SettingsRegPath))
                {
                    if (key != null)
                    {
                        key.SetValue(valueName, value, RegistryValueKind.DWord);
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
            try
            {
                if (_statusPopup != null && !_statusPopup.IsDisposed)
                {
                    _statusPopup.Close();
                    _statusPopup.Dispose();
                }
                _statusPopup = null;
            }
            catch { }

            SystemEvents.SessionEnding -= OnSessionEnding;
            SystemEvents.SessionSwitch -= OnSessionSwitch;
            SystemEvents.PowerModeChanged -= OnPowerModeChanged;
            SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;

            try { _wakeWatchTimer.Stop(); _wakeWatchTimer.Dispose(); } catch { }
            try { _passthroughTopMostTimer.Stop(); _passthroughTopMostTimer.Dispose(); } catch { }
            try { _displayChangeTimer.Stop(); _displayChangeTimer.Dispose(); } catch { }
            try { _cursorRetryTimer.Stop(); _cursorRetryTimer.Dispose(); } catch { }
            try { _idleTimer.Stop(); _idleTimer.Dispose(); } catch { }
            try { _messageWindow.Dispose(); } catch { }
            try { _cursorHider.Dispose(); } catch { }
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
