# Responsive layout review — 2026-12-06

## Confirmed cause

MainWindow.xaml put the entire page inside a single vertical StackPanel with MaxWidth=720. That page-level cap remained when the window maximized. The ScrollViewer and window already stretched; there was no SizeToContent setting. Window Width=860/Height=800 were initial sizes, not resize limits. Fixed 110–240 DIP history columns also failed to distribute extra table width. The problem was the constrained page and single-column composition, not Windows/mobile support.

## Changes and thresholds

- Removed the page width cap. The page stretches with 20-DIP outer margins and a single vertical overview ScrollViewer; horizontal page scrolling stays disabled.
- A small WPF AdaptivePanel lays out the existing timer, activity, settings and camera cards in reading order. Below **760 DIPs of panel content width**, one column; at/above 760, two equal columns with a **16-DIP gap**. Each column starts at 372 DIPs, leaving about 338 DIPs inside a bordered card, enough for ordinary controls while button groups can wrap. No Viewbox, visual-tree replacement, duplicated views/services or state restoration on resize.
- History remains full-page width. Its two table groups stack below **1120 DIPs of their inner content width** and sit side by side above it (552 DIPs each at the threshold). These thresholds apply after margins, scrollbar and card padding, not to physical display pixels or the outer window width.
- Table columns now share available width with readable minimums and wrapping headers. Bounded table heights (160–300 DIPs) retain row scrolling for lists; horizontal scrolling is confined to a table when its column minimums cannot fit. No extra page/panel ScrollViewers were added.
- Inputs retain modest 160–320 DIP sizing and left alignment. Camera preview keeps Uniform aspect ratio, a 320×240 DIP ceiling and DownOnly scaling. Synthetic preview resizing is tested; no real camera was listed or started.
- Kept the existing **360×360 DIP outer window minimum**: a readable single column with wrapped buttons is usable there via vertical scrolling. Existing brushes/high-contrast resources, accessible names, access keys, validation and camera visibility/stop handlers are retained. Camera controls moving out of view still use the existing stop condition.

## Actual validation

Restore and Release build passed with **zero warnings/errors**. Full suite: **222 passed**, none failed/skipped (139 Core, 51 App, 16 Storage, 16 Camera). Sixteen new focused cases exercise row placement/full-width use/non-overlap, both sides of thresholds, collapsed children, repeated resize preserving controls/values/DataContext, generated preview aspect ratio, and the actual unshown XAML at **320×320, 800×600, 1024×768, 1366×768, 1920×1080 and 2560×1080 DIP client constraints**. The initial hosted run exposed DPI-dependent rounding of the preview element bounds (187.5 DIPs became 188); the regression now allows at most one physical pixel of layout rounding while checking the actual XAML image. Unshown layout tests create no App startup, monitoring, persistence or capture service. They are geometry regressions, not visual/OS-scaling qualification.

Live computer-use review used isolated temporary history and the built executable. Checked default 860×800 outer size, native minimum-width/minimum-height sizing, restored/maximized transitions, and maximized full-width cards/history. Tool captures were about 846×794, 346×354 and 1536×816 image pixels respectively; physical monitor resolution and OS scale were not independently established. In those views, cards did not overlap, ordinary controls/text wrapped, camera/history remained scroll-reachable, and history tables used both columns when wide. At minimum size, the invalid threshold message wrapped fully when scrolled into view. Entered 29 and input focus survived a narrow-to-maximized transition, then the isolated value was restored to 120. Alt+T/Alt+M, Tab/Shift+Tab and visible focus were exercised; this is limited keyboard review, not a complete assistive-technology pass. The camera stayed stopped/preview off. Isolated windows were closed afterward; owner history was not used or deleted.

No local release package, version change, installer, release/tag or 7B work. Packaging scripts/configuration are unchanged. The pre-existing push workflow automatically performs its existing packaging/upload step; hosted result is reported in the handoff.

## Remaining manual checks and launch

From the repository, run:

```powershell
dotnet run --project src/EyeCare4U.App/EyeCare4U.App.csproj --configuration Release --no-build
```

For temporary review data instead of normal owner history:

```powershell
./scripts/Start-IsolatedReview.ps1 -Executable './src/EyeCare4U.App/bin/Release/net10.0-windows/EyeCare4U.App.exe'
```

Confirm actual **800×600/1024×768 client areas**, a **1366×768 display**, maximized **1920×1080**, and a wider desktop. Repeat at real **125%, 150% and 200% display scaling**, plus increased text scaling/high contrast. These physical-resolution/scaling combinations were not visually verified; DIP tests do not substitute for them. Scroll through timer/settings/camera/history; check all buttons/errors, table-local horizontal scrolling, long statuses and database paths. Repeat threshold crossings with selections/custom text and keyboard focus; test all access keys, Tab order and a real screen reader. A short window may scroll vertically; actions must remain reachable. Camera preview was checked with generated pixels only; actual camera preview/lifecycle requires explicit owner Start. Preserve all outstanding Milestone 6/7A qualification and license blockers in their existing review records.
