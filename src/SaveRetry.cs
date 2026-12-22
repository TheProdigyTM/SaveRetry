using HarmonyLib;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Helpers.Server;
using SPTarkov.Server.Core.Models.Spt.Mod;
using System.Collections.Concurrent;
using System.Reflection;
using Path = System.IO.Path;

namespace SaveRetry;

public record ModMetadata : IModMetadata
{
    public string ModGuid { get; init; } = "com.theprodigalgoob.saveretry";
    public string Name { get; init; } = "SaveRetry";
    public string Author { get; init; } = "TheProdigalGoob";
    public List<string>? Contributors { get; init; }
    public SemanticVersioning.Version Version { get; init; } = new("0.1.0");
    public SemanticVersioning.Range SptVersion { get; init; } = new("~4.1.0");
    public List<string>? Incompatibilities { get; init; }
    public Dictionary<string, SemanticVersioning.Range>? ModDependencies { get; init; }
    public string? Url { get; init; }
    public bool? IsBundleMod { get; init; }
    public bool HasPrepatcher { get; init; } = false;
    public string License { get; init; } = "MIT";
}

// SPT saves a profile by writing "<id>.json.bak" and then moving it over "<id>.json".
// On my PC that final move sometimes fails with "Access to the path is denied" for no
// visible reason, and SPT then throws the freshly written data away. This mod redoes that
// one step with retries (and logs what it sees), so one hiccup no longer costs a save.
[Injectable(TypePriority = OnLoadOrder.PostLoad + 50)]
public class SaveRetryMod(ISptLogger<SaveRetryMod> logger) : IOnLoad
{
    private static ISptLogger<SaveRetryMod> Log = null!;

    // Wait this long (ms) after each failed move, then try again. About 6 seconds in total.
    private static readonly int[] BackoffMs = { 25, 50, 100, 200, 400, 800, 1500, 3000 };

    // One writer at a time per file, in case two saves of the same profile ever overlap.
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> Locks =
        new(StringComparer.OrdinalIgnoreCase);

    private static int _saved, _firstTryFail, _rescued, _lost;

    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        Log = logger;
        try
        {
            var fileUtil = typeof(ModHelper).Assembly.GetType("SPTarkov.Server.Core.Utils.FileUtil");
            var target = fileUtil == null ? null : AccessTools.Method(
                fileUtil, "WriteFileAsync",
                new[] { typeof(string), typeof(byte[]), typeof(CancellationToken) });
            if (target == null)
            {
                logger.Error("[SaveRetry] Could not find FileUtil.WriteFileAsync(string, byte[], CancellationToken). Not active. SPT version changed?");
                return Task.CompletedTask;
            }

            var harmony = new Harmony("com.theprodigalgoob.saveretry");
            harmony.Patch(target, prefix: new HarmonyMethod(typeof(SaveRetryMod), nameof(WritePrefix)));
            logger.Success("[SaveRetry] Active. A failed profile save move will be retried up to " + BackoffMs.Length + " times.");
        }
        catch (Exception e)
        {
            logger.Error("[SaveRetry] Failed to hook the save. Server runs as normal without it. " + e);
        }
        return Task.CompletedTask;
    }

    // Replaces FileUtil.WriteFileAsync(byte[]). Same steps as SPT's own, plus the retries.
    public static bool WritePrefix(string filePath, byte[] fileContent, CancellationToken cancellationToken, ref Task __result)
    {
        __result = WriteWithRetryAsync(filePath, fileContent, cancellationToken);
        return false; // skip the original
    }

    private static async Task WriteWithRetryAsync(string filePath, byte[] content, CancellationToken ct)
    {
        var dir = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var tempPath = filePath + ".bak"; // same temp name SPT uses
        var gate = Locks.GetOrAdd(filePath, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            try
            {
                await using (var fs = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true))
                {
                    await fs.WriteAsync(content, ct).ConfigureAwait(false);
                    await fs.FlushAsync(ct).ConfigureAwait(false);
                    fs.Flush(true);
                }

                Exception? first = null;
                for (var attempt = 0; attempt <= BackoffMs.Length; attempt++)
                {
                    try
                    {
                        File.Move(tempPath, filePath, true);
                        var n = Interlocked.Increment(ref _saved);
                        if (first != null)
                        {
                            var r = Interlocked.Increment(ref _rescued);
                            Log?.Warning($"[SaveRetry] Saved '{Path.GetFileName(filePath)}' on retry #{attempt} (rescued {r} so far, of {_firstTryFail} first-try failures, {n} saves total).");
                        }
                        return;
                    }
                    catch (Exception e) when (e is UnauthorizedAccessException || e is IOException)
                    {
                        if (first == null)
                        {
                            first = e;
                            Interlocked.Increment(ref _firstTryFail);
                            Log?.Warning($"[SaveRetry] Move onto '{Path.GetFileName(filePath)}' failed ({e.GetType().Name}: {e.Message}). {Describe(filePath)} Retrying...");
                        }

                        if (attempt == BackoffMs.Length)
                        {
                            Interlocked.Increment(ref _lost);
                            Log?.Error($"[SaveRetry] Gave up on '{Path.GetFileName(filePath)}' after {BackoffMs.Length} retries (total lost: {_lost}). Old file is untouched. {Describe(filePath)}");
                            throw;
                        }

                        await Task.Delay(BackoffMs[attempt], ct).ConfigureAwait(false);
                    }
                }
            }
            finally
            {
                // Same cleanup as SPT: never leave the temp file lying around.
                try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { /* ignore */ }
            }
        }
        finally
        {
            gate.Release();
        }
    }

    // What does the target look like right now? Helps find out who is in the way.
    private static string Describe(string path)
    {
        try
        {
            if (!File.Exists(path)) return "Target missing.";
            var attr = File.GetAttributes(path);
            string open;
            try
            {
                using var f = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
                open = "free (nobody else has it open)";
            }
            catch (Exception e)
            {
                open = "busy: " + e.GetType().Name;
            }
            return $"Target attrs={attr}, exclusive-open test: {open}.";
        }
        catch (Exception e)
        {
            return "Could not inspect target: " + e.GetType().Name + ".";
        }
    }
}
