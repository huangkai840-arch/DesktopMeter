# DesktopMeter v1.6.0

[简体中文使用说明](README.md) · [English](#english)

## 繁體中文

在已安裝 .NET Framework 4.8 的 Windows x64 電腦上解壓縮後，按兩下 **DesktopMeter.exe**。若舊版正在執行，請先從通知區域結束舊版。初次使用時會沿用舊版設定，保留舊設定檔。

按一下監控視窗，再按 **Ctrl + E**，或按右鍵選擇 **外觀與語言 / EN**。點選「繁體中文」即可立即切換。日常使用建議選「輕盈玻璃」。選用遊戲配置或使用電池時，會暫時切換至極簡效果。系統毛玻璃需要支援透明效果的 Windows 11 22H2 或更新版本。

按 **Ctrl + Enter** 或點選「最大化概覽」，開啟即時儀表板。使用 Ctrl + 1 查看即時概覽、Ctrl + 2 查看硬體與磁碟。Ctrl + P 凍結畫面，警示仍會運作。按 Ctrl + S 匯出最近 15 分鐘內的 CSV 資料。按 Esc 回到原來的小視窗。

![繁體中文面板，使用示範資料](docs/panel-zh-TW.png)

| 操作 | 快捷鍵 |
| --- | --- |
| 切換顯示配置 | Ctrl + P |
| 自訂面板及迷你列 | Ctrl + D |
| 切換迷你列 | Ctrl + M |
| 移至主螢幕或優先使用副螢幕 | Ctrl + 1 或 Ctrl + 2 |
| 設定警示及查看記錄 | Ctrl + A |
| 查看主機板及感測器來源 | Ctrl + S |
| 查看歷史曲線 | Ctrl + L |
| 隱藏至通知區域 | Ctrl + H |

溫度及轉速是否可用取決於機型、驅動程式及權限。「—」表示無法取得有效讀數。程式只提供警示，不會控制風扇。裝置名稱與第三方感測器原始名稱會保留原文。

## English

Extract the archive on Windows x64 with .NET Framework 4.8. Quit any older copy from the system tray and open **DesktopMeter.exe**. The first launch imports your earlier settings and keeps the old files.

Click the panel and press **Ctrl + E**. Pick **English**, or choose **System** to follow the Windows display language. The right-click menu also opens this page under **Language & style**. Your selection takes effect immediately and is saved locally.

Press **Ctrl + Enter** or choose **Dashboard** to maximize the hardware overview. Use Ctrl + 1 for the overview and Ctrl + 2 for specifications and disk space. Ctrl + P freezes the view while alerts stay active. Ctrl + S exports up to 15 minutes of readings as CSV. Press Esc to return to your previous widget. The shortcuts below apply to the widget.

![English panel with sample readings](docs/panel-en.png)

| Action | Shortcut |
| --- | --- |
| Choose a profile | Ctrl + P |
| Customize the panel and mini bar | Ctrl + D |
| Toggle the mini bar | Ctrl + M |
| Move to the primary or secondary display | Ctrl + 1 or Ctrl + 2 |
| Set thresholds or review alerts | Ctrl + A |
| Inspect sensors and map readings | Ctrl + S |
| View temperature and load history | Ctrl + L |
| Hide in the system tray | Ctrl + H |

**Light glass** uses a static gradient. **Minimal** disables motion. **Acrylic** blurs the background on compatible Windows 11 22H2 or later desktops with Windows transparency enabled. Battery power, energy saver and the Gaming profile temporarily switch to Minimal. A single click on the tray icon brings the panel back.

Temperature and fan readings depend on the hardware, drivers and access rights. A dash indicates an unavailable reading. Alerts need valid readings and do not change fan speeds. Device names and raw third-party sensor labels stay in their original language. See [the full Chinese manual](README.md) for data sources, keyboard controls and build instructions.
