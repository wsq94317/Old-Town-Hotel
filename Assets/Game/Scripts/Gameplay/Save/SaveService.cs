using System.IO;
using UnityEngine;

// JSON 存档，写到 Application.persistentDataPath。
// **三个槽位**（SaveSlots）：Save()/Load() 走当前槽位，SaveToSlot/LoadSlot 指定槽位。
// 基于路径的重载留着，测试靠它在临时文件里往返而不碰玩家的真档。
public static class SaveService
{
    /// <summary>老的单槽文件名。保留常量是为了迁移（SaveSlots.MigrateLegacySlotIfNeeded）。</summary>
    private const string LegacyFileName = "slot0.json";

    /// <summary>当前槽位的路径。加槽位之前这里是 slot0.json，
    /// 老档由 MigrateLegacySlotIfNeeded 搬进 1 号槽。</summary>
    public static bool ValidationMode => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "--hotel-validation") >= 0;
#if UNITY_EDITOR
    // Scene tests run against their own hotel, independently of the player's current day/report.
    public static string EditorValidationPath { get; set; }
#endif
    // Keep all three save slots and the options file inside the same test sandbox.
    public static string ValidationFile
    {
        get
        {
#if UNITY_EDITOR
            if (!string.IsNullOrEmpty(EditorValidationPath)) return EditorValidationPath;
#endif
            return ValidationMode ? Path.GetFullPath(Path.Combine(Application.dataPath, "..", "ValidationSlot.json")) : null;
        }
    }

    public static string DefaultPath => SaveSlots.PathOf(SaveSlots.ActiveSlot);
    public static string LegacyPath => ValidationFile ?? Path.Combine(Application.persistentDataPath, LegacyFileName);

    private static bool CanReadLegacy => SaveSlots.ActiveSlot == 1 && ValidationFile == null;
    public static bool HasSave() => File.Exists(DefaultPath) || (CanReadLegacy && File.Exists(LegacyPath));

    public static void Save(GameState state) => SaveTo(DefaultPath, state);

    /// <summary>读当前槽位。槽位文件不存在时回落到老的单槽档
    /// （老玩家第一次进新版本，进度不能凭空消失）。</summary>
    public static GameState Load()
    {
        if (File.Exists(DefaultPath)) return LoadFrom(DefaultPath);
        return CanReadLegacy ? LoadFrom(LegacyPath) : null;
    }

    public static void Delete()
    {
        if (File.Exists(DefaultPath)) File.Delete(DefaultPath);
    }

    // ── 槽位 ─────────────────────────────────────────────────────────────────

    public static void SaveToSlot(int slot, GameState state)
    {
        if (!SaveSlots.IsValid(slot)) return;
        SaveTo(SaveSlots.PathOf(slot), state);
    }

    public static GameState LoadSlot(int slot) =>
        SaveSlots.IsValid(slot) ? LoadFrom(SaveSlots.PathOf(slot)) : null;

    public static void DeleteSlot(int slot)
    {
        if (!SaveSlots.IsValid(slot)) return;
        string path = SaveSlots.PathOf(slot);
        if (File.Exists(path)) File.Delete(path);
    }

    /// <summary>槽位摘要（UI 用）。**读不出来就当空槽**，不要让一个坏文件
    /// 把整个存档界面炸掉——玩家至少还能存到别的槽位自救。</summary>
    public static SaveSlotSummary SummaryOf(int slot)
    {
        if (!SaveSlots.IsValid(slot)) return SaveSlotSummary.Empty(slot);
        GameState state = LoadSlot(slot);
        return state == null ? SaveSlotSummary.Empty(slot)
                             : SaveSlotSummary.From(slot, state);
    }

    public static string ArchivePath(int slot) => SaveSlots.PathOf(slot) + ".backup-"
        + System.DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fffffff", System.Globalization.CultureInfo.InvariantCulture);

    // Keep backups next to the three slots. The original snapshot remains
    // readable even after a later expansion or after restoring another backup.
    public static string[] Archives(int slot)
    {
        if (!SaveSlots.IsValid(slot)) return System.Array.Empty<string>();
        try
        {
            string path = SaveSlots.PathOf(slot);
            string prefix = Path.GetFileName(path) + ".backup-";
            var items = Directory.GetFiles(Path.GetDirectoryName(path), prefix + "*");
            items = System.Array.FindAll(items, x =>
            {
                string name = Path.GetFileName(x);
                return name.StartsWith(prefix, System.StringComparison.Ordinal)
                    && name.Length > prefix.Length && !name.EndsWith(".tmp", System.StringComparison.Ordinal);
            });
            System.Array.Sort(items, System.StringComparer.Ordinal);
            System.Array.Reverse(items);
            return items;
        }
        catch (System.Exception) { return System.Array.Empty<string>(); }
    }

    public static bool TryArchive(int slot)
    {
        if (!SaveSlots.IsValid(slot)) return false;
        string path = SaveSlots.PathOf(slot);
        try
        {
            if (File.Exists(path)) File.Copy(path, ArchivePath(slot), false);
            return true;
        }
        catch (System.Exception) { return false; }
    }

    public static bool TryRestoreArchive(int slot, string source)
    {
        if (!SaveSlots.IsValid(slot) || System.Array.IndexOf(Archives(slot), source) < 0) return false;
        if (LoadFrom(source) == null || !TryArchive(slot)) return false;
        string path = SaveSlots.PathOf(slot);
        string temp = path + ".restore.tmp";
        try
        {
            // Restore the exact bytes. The usual migration runs on scene load.
            File.Copy(source, temp, true);
            if (LoadFrom(temp) == null) return false;
            PublishTemporaryFile(temp, path);
            return true;
        }
        catch (System.Exception) { return false; }
    }

    public static void SaveTo(string path, GameState state)
    {
        if (state == null || string.IsNullOrEmpty(path)) return;
        // 原子写：先写临时文件再替换——移动端进程被杀在写一半时，旧档还在
        string tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonUtility.ToJson(state, true));
        PublishTemporaryFile(tmp, path);
    }

    internal static void PublishTemporaryFile(string temp, string path)
    {
        if (!File.Exists(path))
        {
            File.Move(temp, path);
            return;
        }

        // A recently written slot can be briefly held by a Windows reader.
        // Retry only the atomic replace, never delete the last successful save.
        for (int attempt = 0; ; attempt++)
        {
            try
            {
                File.Replace(temp, path, null);
                return;
            }
            catch (IOException) when (attempt < 2 && File.Exists(temp) && File.Exists(path))
            {
                System.Threading.Thread.Sleep(attempt == 0 ? 5 : 15);
            }
        }
    }

    public static GameState LoadFrom(string path)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
        try
        {
            string json = File.ReadAllText(path);
            // JsonUtility accepts an empty object as a default-initialized hotel.
            // Every supported format includes an economy or a simulation section.
            if (!json.Contains("\"economy\"") && !json.Contains("\"sim\"")) return null;
            var state = JsonUtility.FromJson<GameState>(json);
            // A newer client or an incomplete inventory must never be overwritten
            // after silently picking a different world layout.
            if (state == null || state.version > GameState.CurrentVersion
                || state.sim != null && state.sim.hotelScale != HotelGrowth.FromSave(state.sim)) return null;
            // 旧档补齐（v2/v3 → v4）：只补默认值，不丢任何已有数据
            state?.MigrateToCurrentVersion();
            return state;
        }
        catch { return null; }
    }
}
