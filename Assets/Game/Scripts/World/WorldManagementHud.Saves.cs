using System;
using System.IO;
using System.Globalization;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed partial class WorldManagementHud
{
    private int _menuSlot, _archivePage;
    private string _selectedBackup, _slotWarning;
    private bool _slotsFromSettings;

    private void ShowHotelFiles(bool settings)
    {
        _slotsFromSettings = settings;
        _slotWarning = null;
        ShowSessionMenu("slots");
    }

    private static string SlotName(int slot) => L("Slot ", "槽位 ") + slot;
    private static string FileDescription(GameState state)
    {
        if (state == null) return L("Cannot read this file", "无法读取存档");
        var scale = HotelGrowth.FromSave(state.sim);
        return PropertyTitle(scale) + "   ·   " + NumberOfRooms(HotelGrowth.RoomCount(scale));
    }

    private static string FileProgress(int slot, GameState state)
    {
        var details = SaveSlotSummary.From(slot, state);
        int minute = state.sim?.minute ?? 0;
        string time = state.resumeWorld && minute > 0 ? "   " + (minute / 60).ToString("00")
            + ":" + (minute % 60).ToString("00") : "";
        return L("Day ", "第 ") + details.day + L("", " 天") + time + "   ·   " + BookAmount(details.cash)
            + (details.stars > 0 ? "    ·    " + details.stars.ToString("0.0") + L(" stars", " 星") : "");
    }

    private void FileButton(string name, string label, Action action, bool enabled = true)
    {
        MenuButton(label, action, enabled);
        _sessionContent.GetChild(_sessionContent.childCount - 1).name = name;
    }

    private void SlotAction(RectTransform row, int col, int count, string name, string label,
        Action action, bool enabled, bool primary)
    {
        var button = CreateButton(name, row, out var rect, out var caption, label,
            primary ? Teal : BookPaper, action);
        SetAnchors(rect, new Vector2((float)col/count, 0), new Vector2((col+1f)/count, 0),
            new Vector2(3, 8), new Vector2(-3, 52));
        caption.color = primary ? BookPaper : BookInk;
        FitLine(caption, 10, 14);
        button.interactable = enabled;
    }

    private void BuildHotels()
    {
        MenuText(L("HOTELS & BACKUPS", "存档与新酒店"), 21, BookInk, 32);
        MenuText(_slotWarning ?? L("Save before switching. Loading another file discards unsaved changes.",
            "切换酒店会放弃未保存的进度。如有需要，请先保存。"), 14, _slotWarning == null ? BookMuted : Teal, 44);
        for (int i = 1; i <= SaveSlots.Count; ++i)
        {
            int slot = i;
            bool current = SaveSlots.ActiveSlot == slot;
            var state = SaveService.LoadSlot(slot);
            bool exists = SaveSlots.Exists(slot);
            int copies = SaveService.Archives(slot).Length;
            var row = GuideRow("Slot" + slot, 114);
            string status = SlotName(slot) + (current ? L("   ·   Current", "   ·   当前") : "");
            string desc = exists ? FileDescription(state) : L("Empty", "空槽位");
            BookLine(row, "SlotTitle", status, 0, 27, 3, 230, 15, current ? Teal : BookMuted, true);
            BookLine(row, "Property", desc, 0, 27, 152, 3, 16, BookInk, true, true);
            string note = state != null ? FileProgress(slot, state)
                : exists ? L("Original file preserved.", "原始文件已保留。")
                : L("Start a ten-room inn or a classic hotel.", "可新开十间旅店或经典酒店。");
            BookLine(row, "Progress", note, 26, 26, 3, 3, 14, BookMuted);
            SlotAction(row, 0, 3, "LoadHotel" + slot, L("Load", "读取"), () => LoadHotel(slot),
                state != null, state != null);
            SlotAction(row, 1, 3, "NewHotel" + slot, L("New hotel", "新开酒店"), () =>
            {
                _menuSlot = slot;
                ShowSessionMenu("new");
            }, true, !exists);
            SlotAction(row, 2, 3, "Archives" + slot, L("Backups ", "备份 ") + copies, () =>
            {
                _menuSlot = slot;
                _archivePage = 0;
                ShowSessionMenu("archives");
            }, copies > 0, false);
            BookDivider(row);
        }
        var footer = GuideRow("SlotTools", 54);
        var save = FindFirstObjectByType<SaveCoordinator>();
        SlotAction(footer, 0, 2, "SaveCurrent", L("Save to ", "保存至") + SlotName(SaveSlots.ActiveSlot),
            () =>
            {
                save.SaveGame();
                _slotWarning = save.StatusText;
                ShowSessionMenu("slots");
            }, save != null && save.CanWriteActiveSlot, true);
        SlotAction(footer, 1, 2, "LeaveSlots", _slotsFromSettings ? L("Back to settings", "返回设置")
            : L("Back to menu", "返回菜单"), () => ShowSessionMenu(_slotsFromSettings ? "settings" : "main"), true, false);
    }

    private void FileError()
    {
        _slotWarning = L("Cannot open or back up the file. Your hotel is unchanged.",
            "暂时无法读取或备份文件，酒店保持原状。");
        ShowSessionMenu("slots");
    }

    private void LoadHotel(int slot)
    {
        if (SaveService.LoadSlot(slot) == null) { FileError(); return; }
        FindFirstObjectByType<SaveCoordinator>()?.BeginHotelSwitch();
        SaveSlots.RequestLoad(slot);
        SceneManager.LoadScene(SceneManager.GetActiveScene().path);
    }

    private void BuildNewHotel()
    {
        int slot = _menuSlot;
        bool exists = SaveSlots.Exists(slot);
        MenuText(SlotName(slot) + L("   ·   New hotel", "   ·   新开酒店"), 21, BookInk, 36);
        MenuText(exists ? L("This replaces ", "将替换  ") + FileDescription(SaveService.LoadSlot(slot)) + "\n"
            + L("The old save will stay under Backups. Unsaved play is not included.",
                "原存档会保留在本槽位的「备份」里。未保存的操作不会保留。")
            : L("This empty slot keeps your other hotels separate.", "这是空槽位，不影响其他酒店。"), 14, BookMuted, exists ? 84 : 42);
        MenuText(L("Recommended   ·   Lane Inn", "推荐   ·   巷口旅店"), 18, Teal, 30);
        MenuText(L("Six rooms in service and four to restore. Earn new floors as you grow to 20, 40 and 100 rooms.",
            "6 间可运营，4 间待复原。完成章节，依次扩建到 20、40、100 间。"), 14, BookInk, 56);
        FileButton("StartInn", exists ? L("Back up and start with 10 rooms", "备份原档并新开 10 间旅店")
            : L("Start with 10 rooms", "新开 10 间旅店"), () => StartNewHotel(slot, HotelScale.LaneInn));
        MenuText(L("Classic   ·   Seven floors", "经典   ·   七层老酒店"), 17, BookInk, 30);
        MenuText(L("Take over the full property with eight open rooms and the original debt.",
            "直接接手百房老店，8 间已开放，沿用原版贷款和任务。"), 14, BookMuted, 50);
        FileButton("StartClassic", exists ? L("Back up and start classic", "备份原档并新开经典酒店")
            : L("Start classic hotel", "新开经典酒店"), () => StartNewHotel(slot, HotelScale.Classic));
        FileButton("CancelNewHotel", L("Cancel", "取消"), () => ShowSessionMenu("slots"));
    }

    private void StartNewHotel(int slot, HotelScale size)
    {
        if (!SaveService.TryArchive(slot)) { FileError(); return; }
        FindFirstObjectByType<SaveCoordinator>()?.BeginHotelSwitch();
        SaveSlots.RequestNewHotel(slot, size);
        SceneManager.LoadScene(SceneManager.GetActiveScene().path);
    }

    private static string ArchiveDate(string file)
    {
        var name = Path.GetFileName(file);
        int i = name.LastIndexOf(".backup-", StringComparison.Ordinal);
        if (i < 0 || name.Length < i + 23) return "";
        return DateTime.TryParseExact(name.Substring(i + 8, 15), "yyyyMMdd-HHmmss",
            CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var date)
            ? date.ToLocalTime().ToString("yyyy-MM-dd   HH:mm:ss", CultureInfo.InvariantCulture) : "";
    }

    private void BuildArchives()
    {
        int slot = _menuSlot;
        string[] archives = SaveService.Archives(slot);
        const int pageSize = 3;
        int pages = Mathf.Max(1, (archives.Length + pageSize - 1) / pageSize);
        _archivePage = Mathf.Clamp(_archivePage, 0, pages - 1);
        MenuText(SlotName(slot) + L("   ·   Backup history", "   ·   历史备份"), 20, BookInk, 36);
        MenuText(L("Choose a snapshot to review. Your file stays unchanged until you confirm.",
            "选择备份可查看还原信息，确认后才会替换当前存档。"), 14, BookMuted, 48);
        for (int i = _archivePage * pageSize; i < Mathf.Min(archives.Length, (_archivePage + 1) * pageSize); ++i)
        {
            string source = archives[i];
            var state = SaveService.LoadFrom(source);
            var row = GuideRow("Snapshot" + i, 116);
            BookLine(row, "Captured", ArchiveDate(source), 0, 26, 4, 4, 15, BookInk, true);
            BookLine(row, "Details", FileDescription(state) + (state == null ? "" : "    ·    " + FileProgress(slot, state)),
                26, 26, 4, 4, 14, BookMuted);
            SlotAction(row, 0, 1, "ReviewBackup" + i, L("Review this backup", "查看此备份"), () =>
            {
                _selectedBackup = source;
                ShowSessionMenu("restore");
            }, state != null, true);
            BookDivider(row);
        }
        if (pages > 1)
        {
            var row = GuideRow("ArchivePages", 54);
            SlotAction(row, 0, 3, "PreviousBackup", L("Newer", "较新"),
                () => { --_archivePage; ShowSessionMenu("archives"); }, _archivePage > 0, false);
            BookLine(row, "Page", (_archivePage+1) + " / " + pages, 3, 38, 162, 132, 15, BookInk, true);
            SlotAction(row, 2, 3, "NextBackup", L("Older", "较早"),
                () => { ++_archivePage; ShowSessionMenu("archives"); }, _archivePage + 1 < pages, false);
        }
        FileButton("LeaveBackups", L("Back to hotels", "返回存档"), () => ShowSessionMenu("slots"));
    }

    private void BuildRestore()
    {
        int slot = _menuSlot;
        string source = _selectedBackup;
        var state = SaveService.LoadFrom(source);
        MenuText(SlotName(slot) + L("   ·   Restore", "   ·   还原备份"), 21, BookInk, 38);
        MenuText(ArchiveDate(source), 16, BookMuted, 30);
        MenuText(FileDescription(state), 19, Teal, 36);
        if (state != null) MenuText(FileProgress(slot, state), 15, BookInk, 32);
        MenuText(L("Replaces this slot and opens the backup. Your current file is archived first. Unsaved play will be lost.",
            "还原后会读取这份备份。当前槽位已有存档会先备份，未保存的操作不会保留。"), 15, BookMuted, 86);
        FileButton("RestoreBackup", L("Restore and load", "确认还原并读取"), () =>
        {
            if (!SaveService.TryRestoreArchive(slot, source)) { FileError(); return; }
            LoadHotel(slot);
        }, state != null);
        FileButton("CancelRestore", L("Cancel", "取消"), () => ShowSessionMenu("archives"));
    }
}
