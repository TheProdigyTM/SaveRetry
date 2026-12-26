# SaveRetry

**Fixes the SPT 4.1.7 server error `SaveCallbacks failed ... Access to the path is denied` (random profile saves failing).**

If your server console keeps throwing this, your profile saves are silently failing and getting thrown away. This tiny server mod makes them stop failing.

> Tested on one PC (Windows, SPT 4.1.7 + Fika). Works for me. If it works (or doesn't) for you, open an issue and tell me.

## What was going on

SPT saves a profile in two steps: it writes `<id>.json.bak`, then renames that file over `<id>.json`.
On some PCs the rename sometimes comes back **ACCESS DENIED**. When that happens, SPT deletes the `.bak`, so that save is gone. Your old `.json` is untouched (no corruption), but you lose that save, and the next one is only a few seconds to a minute away. A crash or power cut in that gap costs you progress.

For me it went from "once in a blue moon" to "every few minutes" after updating to 4.1.7.

### What I checked (with a Procmon capture)

- Windows Defender (real-time off, still failed)
- Fika Hub / server manager
- Google Drive and backup tools
- Third-party filter drivers (none, only Microsoft ones)

Only SPT itself and the Windows `System` process touched the file around the failures.

### My best explanation (not proven)

SPT renames the file about 3 ms after writing it. Sometimes Windows' file cache still holds the file at that moment, and the rename is refused. This mod writes the file, forces it to disk, closes it fully, and only then moves it.

### Numbers from my machine

| | saves | failed moves |
|---|---|---|
| Before the mod | 85 | 7 (about 8%) |
| After the mod (~12 h) | 736 | 0 |

The retry logic never had to kick in.

## What it does

- Swaps SPT's `FileUtil.WriteFileAsync(string, byte[], CancellationToken)` (via Harmony) for one that flushes and closes the temp file before the move.
- If the move still fails, retries up to 8 times (25 ms up to 3 s) and logs what the target file looks like (read-only? open by something else?).
- One writer per profile file at a time.
- If the hook can't be found (SPT changed), it logs an error and the server runs as normal without it.

It never edits your profile data. It only changes how the file is written to disk.

## Install

1. Stop the server.
2. Download the zip from the Releases page and extract it into your SPT folder, so you get: `SPT_Runtime/user/mods/SaveRetry/SaveRetry.dll`
3. Start the server. Look for `[SaveRetry] Active` in the console.

## Uninstall

Stop the server and delete the `SaveRetry` folder from `SPT_Runtime/user/mods/`.

## Log lines

- `[SaveRetry] Active...`: it's loaded.
- `[SaveRetry] Saved '<id>.json' on retry #N`: a move failed once and the retry rescued it.
- `[SaveRetry] Gave up on ...`: all retries failed. Your old file is untouched. Please open an issue with that line and the `Target attrs` text next to it.

## Build it yourself

You need the .NET SDK. Double-click `BUILD.bat`. The DLL ends up in `READY-TO-INSTALL\SaveRetry\`.

## Compatibility

- SPT 4.1.x server (built and tested against 4.1.7).
- Works with or without Fika.
- Server-side only. Nothing for clients or friends to install.

## 💬 Join the Discord

Found a bug? Got an idea? Want to yell at the bots? Come hang out in Goob's Workshop, where I take requests and break things on purpose: https://discord.gg/S4J2jrF7q2

## Credits

Written by TheProdigalGoob with Claude (AI assistant), after a few days of chasing this bug together.

MIT license.

