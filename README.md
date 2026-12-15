# BlackScreen-NoSleep

[English](#english) | [繁體中文](#繁體中文) | [User Guide (線上說明書)](https://jazzerliu.github.io/BlackScreen-NoSleep/BlackScreen_User_Guide.html)

---

## English

A lightweight (~40 KB), standalone, zero-dependency Windows 10/11 utility that blacks out all monitors and dims physical backlights to zero — without triggering Modern Standby (S0) sleep.

Built specifically for **Modern Standby (S0 Low Power Idle)** devices (modern laptops, tablets, mini-PCs, and OEM desktops) that **cannot turn off displays independently without entering sleep, dropping network connections, locking the screen, or triggering Advanced Optimus / MUX GPU switching**. Also works seamlessly on legacy **S3** desktops (preventing DisplayPort disconnect window rearrangement and slow wake-up flicker).

### Features
* **Native Global Hotkey (`RegisterHotKey`)**: Uses zero persistent keyboard hooks (minimizing antivirus false positives). Default hotkey is **`Ctrl + Alt + F7`**, customizable anytime from the system tray.
* **Multi-Monitor Blackout + Physical Backlight Dimming**:
  * Per-Monitor DPI v2 aware (pixel-exact coverage across mixed scaling setups, covers taskbar, hides cursor).
  * Automatically dims internal laptop panels to `0%` via **WMI** (`WmiMonitorBrightness`).
  * Automatically dims external monitors to minimum brightness via **DDC/CI** (`dxva2.dll`).
  * Background auto-detection on startup and display hotplug: unsupported options (e.g., WMI on desktops, or when no DDC/CI monitor is attached) are automatically grayed out with clear status tooltips while preserving your saved preferences.
* **Optional Anti-Sleep Mode**: Check **"Keep Awake While Blacked Out" (`黑屏時防止睡眠`)** in the tray menu to hold `SetThreadExecutionState` during blackout and release it immediately on wake — no need to permanently disable Windows sleep settings.
* **Crash / Force-Kill Brightness Recovery**: Atomically saves original brightness values to `%LOCALAPPDATA%\BlackScreenTool\recovery.dat` before dimming. If force-killed or interrupted, the next launch automatically restores your screen brightness.
* **Physical Monitors Only (Skip Wireless / Virtual / RDP)**: Optional tray toggle that uses `QueryDisplayConfig` to black out only internal and wired displays while leaving Miracast wireless displays and virtual indirect displays (`INDIRECT_VIRTUAL`) untouched, and automatically skips native Windows RDP sessions.
* **Remote Passthrough / Privacy Curtain (Win10 2004+ / Win11)**: Optional tray toggle (`WDA_EXCLUDEFROMCAPTURE` + click-through `WS_EX_LAYERED | WS_EX_TRANSPARENT`) that keeps local physical screens pitch black and dimmed while remote desktop capture tools (Chrome Remote Desktop, RustDesk, Parsec, ASUS GlideX, Sunshine/Moonlight, etc.) see and interact with the normal desktop underneath. Requires a working hotkey and exits via hotkey or tray menu (not applied to Auto Blackout to prevent blind input).
  * **Optional Hide Cursor in Passthrough Mode** (off by default): Uses Windows `Magnification.dll` (`MagShowSystemCursor`) to hide the hardware cursor globally for a 100% pure black screen, with automatic crash recovery (`cursor_hidden.flag`) and lock/resume retry.
* **Auto Blackout on Idle**: Optional tray submenu (`Off`, `1 / 3 / 5 / 10 / 15 / 30 min`, or `Custom 1–1440 min`) using `GetLastInputInfo`, with automatic pause during fullscreen videos/games/presentations (`SHQueryUserNotificationState`) and automatic battery safety (never blocks sleep on battery power during unattended auto-blackout).
* **Optional Wake on Mouse Move**: Configurable tray toggle (`Wake on Mouse Move`) with an 80 px deadzone so normal mouse movement wakes screens while optical sensor jitter or desk vibrations are ignored.
* **Bilingual UI (English / 繁體中文)**: Automatically follows Windows UI language (Traditional Chinese for `zh-TW/HK/MO/Hant`, English for all other locales), with manual switching anytime via the tray `Language` submenu.
* **Hotplug & S0 Wake Protection**: Automatically rebuilds overlays on monitor hotplug/MUX switches, and automatically exits blackout with DDC/CI retry logic if the system wakes from sleep.

### Usage
1. Download the latest `BlackScreen-v*.zip` from [Releases](https://github.com/JazzerLiu/BlackScreen-NoSleep/releases) (or view the [Online User Guide](https://jazzerliu.github.io/BlackScreen-NoSleep/BlackScreen_User_Guide.html)).
2. **Extract the ZIP to a permanent folder** (e.g., `C:\Tools\BlackScreen\`) before running `BlackScreen.exe`. Do **not** launch directly from inside a ZIP preview window if you plan to enable "Run at Startup".
3. Press **`Ctrl + Alt + F7`** (or right-click the tray icon → `黑屏`) to black out all screens.
4. **Wake up**: Press any key, click the mouse, move the mouse (when `Wake on Mouse Move` is enabled), or press the hotkey again to restore screens and brightness instantly.
5. Right-click the tray icon to configure hotkey, auto blackout timeout, anti-sleep, wake on mouse move, WMI/DDC-CI dimming toggles, language, and startup.

### Notes
* **Not a physical power-off**: This tool renders a pure black overlay and lowers hardware backlights to `0`. IPS panels may still emit a faint glow in pitch-dark rooms, in exchange for 100% no-sleep, no-disconnect, instant-wake stability.
* **Auto Blackout & Windowed Video**: Fullscreen apps/games/videos are automatically detected via `SHQueryUserNotificationState`; windowed browser videos or video calls may still count as idle, so disable Auto Blackout or set a longer timeout when watching windowed media.
* **Physical Monitors Only & Remote Passthrough Boundaries**:
  * Wired USB/DisplayLink docks (`INDIRECT_WIRED`) are treated as physical displays; in **Duplicate/Clone** mode a Miracast display sharing the same GDI source as a physical display cannot be separated independently.
  * In **Remote Passthrough** mode, Windows system-band UI (Start Menu, Taskbar flyouts, UAC prompts) sits above non-`uiAccess` windows and the local hardware mouse cursor remains visible by default — enable **Hide Cursor in Passthrough Mode** if you want a 100% pure black local screen. Note that `MagShowSystemCursor` hides the cursor **globally across all displays** (including wireless extended screens such as GlideX/Miracast and some remote apps that mirror the host cursor) and conflicts with Windows Magnifier (`Magnify.exe`). If force-killed while the cursor is hidden, press `Win` and re-launch `BlackScreen.exe` (keyboard-only) to auto-restore the cursor, or sign out/reboot. Locking the screen (`Win+L`) or sleeping automatically exits passthrough blackout as a safety escape.
  * If you want to interact with an un-blacked wireless extended display while keeping local screens black, enable both **Physical Monitors Only** and **Remote Passthrough**.
* **Elevated Windows (UIPI)**: Running as a standard user means global hotkeys may be blocked while an Administrator window (e.g., Task Manager) has focus; click the desktop or a normal window to trigger.

### Uninstall
1. Right-click the tray icon, uncheck `開機自動啟動` (Run at Startup), and click `退出` (Exit).
2. Delete the extracted folder (`BlackScreen.exe`, `README.md`, `SHA256.txt`).
3. *(Optional)* Delete registry key `HKCU\Software\BlackScreenTool` and folder `%LOCALAPPDATA%\BlackScreenTool`.

### Checksum Verification
Run `Get-FileHash .\BlackScreen.exe -Algorithm SHA256` in PowerShell and compare with the included `SHA256.txt`.

---

## 繁體中文

極輕量（約 40 KB）Windows 10/11 多螢幕純黑遮蔽與背光歸零工具（單一 `.exe`，零外部相依）。

專為採用 **Modern Standby（S0 新式待命）** 架構、**無法單獨關閉螢幕而不連帶進入睡眠／斷網** 的 Windows 10/11 機種（筆電、平板、迷你主機、部分品牌桌機）打造：一鍵讓所有螢幕瞬間變黑並將實體背光壓到最低，同時避免觸發系統睡眠、斷網、帳號鎖定或雙顯卡（Advanced Optimus / MUX）重切閃爍。傳統 S3 架構電腦亦可正常使用（並可避免 DisplayPort 斷訊造成的多螢幕視窗亂跑）。

### 功能特色
* **原生全域熱鍵（`RegisterHotKey`）**：不使用常駐鍵盤鉤子（大幅降低防毒誤報），預設熱鍵 **`Ctrl + Alt + F7`**，可從系統匣隨時自訂組合鍵。
* **多螢幕滿版純黑 + 實體背光歸零**：
  * 支援 Per-Monitor DPI v2（雙螢幕不同縮放比依然精準滿版、覆蓋工作列、隱藏滑鼠游標）。
  * 透過 WMI 自動將筆電內建面板亮度降至 `0%`。
  * 透過 DDC/CI（`dxva2.dll`）同步將外接螢幕實體背光降至最低。
  * 啟動與螢幕插拔時於背景自動偵測支援度：不支援的項目（如桌機無 WMI，或未接支援 DDC/CI 的螢幕）會自動反灰並提示原因，同時保留原本勾選偏好。
* **可選防睡眠模式**：系統匣勾選 **「黑屏時防止睡眠」** 後，黑屏期間自動呼叫 `SetThreadExecutionState` 阻止螢幕關閉與系統睡眠，解除即釋放，無須永久更改 Windows 電源計畫。
* **異常退出亮度救援**：進入黑屏前自動記錄原始亮度至 `%LOCALAPPDATA%\BlackScreenTool\recovery.dat`；即使在黑屏期間遭強制結束或斷電，下次啟動程式也會自動還原螢幕亮度。
* **僅黑屏實體螢幕（略過無線／虛擬／RDP）**：可選開關，透過 `QueryDisplayConfig` 只針對筆電內建與實體接線螢幕黑屏與降背光，略過 Miracast 無線延伸螢幕、虛擬延伸螢幕（`INDIRECT_VIRTUAL`）與 Windows 原生 RDP 工作階段。
* **遠端穿透模式／隱私黑幕（需 Win10 2004+ / Win11）**：可選開關，結合 `WDA_EXCLUDEFROMCAPTURE` 與點擊穿透（`WS_EX_LAYERED | WS_EX_TRANSPARENT`），讓本機實體螢幕維持純黑＋背光歸零，而 Chrome 遠端、RustDesk、Parsec、ASUS GlideX、Sunshine/Moonlight 等遠端畫面仍可清晰瀏覽並自由操作；需具備有效熱鍵，解除請按熱鍵或點系統匣「解除黑屏」（自動黑屏不套用穿透以防盲打）。
  * **可選「穿透模式隱藏系統游標」**（預設關閉）：使用 `Magnification.dll`（`MagShowSystemCursor`）全域隱藏硬體游標以達成 100% 純黑，內建異常退出自動救援（`cursor_hidden.flag`）與解鎖／喚醒重試。
* **閒置自動黑屏（Auto Blackout）**：系統匣提供 `關閉 / 1 / 3 / 5 / 10 / 15 / 30 分鐘` 與 `自訂 1～1440 分鐘` 選項；預設於全螢幕影片／遊戲／簡報與鎖定畫面時自動暫停，且筆電使用電池供電時自動黑屏不會阻擋系統睡眠，避免耗乾電量。
* **可選滑鼠移動喚醒**：系統匣可勾選「滑鼠移動喚醒」，內建 80px 死區，正常移動滑鼠即可喚醒並過濾光學感測器雜訊或桌面微震。
* **雙語介面（English / 繁體中文）**：預設自動跟隨 Windows 系統語系（繁體中文系統顯示正體中文，其餘語系一律顯示英文），亦可於系統匣 `語言 (Language)` 子選單隨時手動切換。
* **多螢幕熱插拔與 S0 喚醒保護**：黑屏期間螢幕熱插拔自動重對齊；若未勾選防睡眠且電腦進入睡眠，喚醒後自動解除黑屏並重試還原外接螢幕亮度。

### 使用方式
1. 從 [Releases](https://github.com/JazzerLiu/BlackScreen-NoSleep/releases) 下載最新版本的 `BlackScreen-v*.zip`（或線上瀏覽 [圖文使用說明書](https://jazzerliu.github.io/BlackScreen-NoSleep/BlackScreen_User_Guide.html)）。
2. **請先將壓縮檔完整解壓縮到固定資料夾**（例如 `C:\Tools\BlackScreen\`）再雙擊執行 `BlackScreen.exe`；**切勿**直接在壓縮檔預覽視窗內點開，否則勾選「開機自動啟動」後重開機會因暫存路徑失效而無法啟動。
3. 執行後程式會常駐於右下角系統匣，按 **`Ctrl + Alt + F7`**（或右鍵系統匣選「黑屏」）即可進入黑屏。
4. **喚醒解除**：按任意鍵、點擊滑鼠、移動滑鼠（有勾選「滑鼠移動喚醒」時）、或再按一次熱鍵即可瞬間恢復畫面與原本亮度。
5. 右鍵系統匣圖示可設定：
   * `設定熱鍵...`：自訂任意 `Ctrl / Alt / Shift + 按鍵` 組合。
   * `自動黑屏`：選擇閒置時間（預設清單或自訂 1～1440 分鐘）與「全螢幕／遊戲時暫停」。
   * `黑屏時防止睡眠`：開／關防睡眠（自動記憶設定）。
   * `滑鼠移動喚醒`：開／關滑鼠移動超過 80px 時自動喚醒。
   * `僅黑屏實體螢幕（略過無線／虛擬／RDP）`：只黑屏本機與實體接線螢幕，無線／虛擬延伸螢幕不受影響。
   * `遠端穿透模式（本機黑屏、遠端可操作）`：本機黑屏防偷看，遠端擷取與操作不受影響（僅手動黑屏套用）。
   * `穿透模式隱藏系統游標`：需先開啟遠端穿透模式，可讓本機達到 100% 純黑無游標（全域生效）。
   * `降低內建螢幕背光 (WMI)`：啟動與螢幕變動時自動偵測支援度；不支援的電腦（如桌機）會自動反灰並提示原因。
   * `降低外接螢幕背光 (DDC/CI)`：啟動與插拔外接螢幕時自動偵測支援度；無支援螢幕時自動反灰並提示，接上支援螢幕後自動恢復可用（保留原本勾選偏好）。
   * `開機自動啟動`：開／關登入自動啟動。

### 注意事項
* **非物理斷電**：本工具是「純黑畫面 + 實體背光降到 0」，IPS 面板在全暗環境下仍可能有極微弱底光，但可換取 100% 不斷網、不睡眠與零延遲秒醒。
* **視窗化影片與自動黑屏**：全螢幕影片／遊戲／簡報會自動暫停閒置倒數；若以非全螢幕視窗看影片或視訊會議，系統可能仍判定為無鍵鼠輸入，可先關閉自動黑屏或調長分鐘數。
* **實體螢幕過濾與遠端穿透邊界說明**：
  * USB／DisplayLink 實體擴充底座（`INDIRECT_WIRED`）保留視為實體螢幕；若使用「同步顯示（複製）」模式，與實體螢幕共用同一個 GDI 畫面的無線螢幕無法單獨分離。
  * 遠端穿透模式下，Windows 系統高層級介面（開始選單、工作列彈窗、UAC）位於非 `uiAccess` 程式之上，且預設本機黑幕上仍可見硬體游標；若希望本機 100% 純黑可勾選「穿透模式隱藏系統游標」。請注意 `MagShowSystemCursor` 為**全工作階段全域隱藏**（會同步隱藏 GlideX／Miracast 無線延伸螢幕及部分仰賴主機游標的遠端軟體游標），且與 Windows 內建放大鏡（`Magnify.exe`）互斥。若於隱藏游標期間遭強制結束程式，可純用鍵盤按 `Win` 鍵重新執行 `BlackScreen.exe` 自動觸發游標救援（或登出／重新開機）。鎖定畫面（`Win+L`）或休眠會自動解除穿透黑屏作為安全逃生機制。
  * 若想一邊操作未黑屏的無線延伸螢幕、一邊保持本機螢幕全黑不喚醒，請同時勾選「僅黑屏實體螢幕」與「遠端穿透模式」。
* **管理員視窗（UIPI）**：程式以一般使用者權限執行，若當下焦點在系統管理員視窗（如工作管理員），一般熱鍵可能被 Windows 安全機制略過，點擊桌面或一般視窗即可觸發。

### 完整移除方式
1. 於系統匣右鍵取消勾選 `開機自動啟動`，並點 `退出`。
2. 刪除整個解壓縮資料夾（`BlackScreen.exe`、`README.md`、`SHA256.txt`）。
3. （選用）刪除登錄檔設定機碼 `HKCU\Software\BlackScreenTool` 與暫存資料夾 `%LOCALAPPDATA%\BlackScreenTool`。

### 檔案完整性核對
可於 PowerShell 執行 `Get-FileHash .\BlackScreen.exe -Algorithm SHA256`，確認雜湊值與隨附之 `SHA256.txt` 一致。
