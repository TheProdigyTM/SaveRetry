# Changelog

## 0.1.0
- First release.
- Replaces SPT 4.1.7's `FileUtil.WriteFileAsync(string, byte[], CancellationToken)` with a version that flushes the `.bak` to disk, fully closes it, then moves it over the real profile.
- If the move fails, retries up to 8 times (25 ms, 50, 100, 200, 400, 800, 1500, 3000) and logs what the target file looks like.
- One writer per file at a time, in case two saves of the same profile ever overlap.
- Tested on one PC, SPT 4.1.7 + Fika: 0 failed moves in 736 saves over ~12 hours (before: 7 failed in 85).
