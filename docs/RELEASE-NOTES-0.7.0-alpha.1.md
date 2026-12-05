# EyeCare4U 0.7.0-alpha.1 — Milestone 7A owner-review experiment

Adds an optional local frontal-face detection prototype, off by default, with explicit device selection/Start, Stop, cautious observations and optional in-memory preview. Capture stops on lock/suspend, hide/minimize/scroll out of view and exit, with explicit restart. Camera observations never affect activity totals, reminders, holds, snooze, breaks or SQLite.

Ships pinned FlashCap/OpenCvSharp native dependencies, the permitted OpenCV Haar cascade and upstream notices. Native/model operation is checked with generated pixels, without opening a webcam. Fake-adapter tests cover lifecycle, stale/error states, cancellation, bounded processing and production isolation. Real camera quality, CPU/memory and hardware release still require owner-controlled evaluation. Orientation/gaze/identity are not implemented.

The project license remains unselected. All Milestone 6 Windows qualification blockers remain, including tray, actual scaling/high contrast, screen reader, lock/sleep, notification/audio/fullscreen and clean-machine checks. No installer, signing, autostart, Release or tag. This alpha is for owner review only; no medical or accuracy claim.
