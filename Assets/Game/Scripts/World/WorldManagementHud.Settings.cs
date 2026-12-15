using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class WorldManagementHud
{
    private void BuildSettings()
    {
        var title = GuideRow("SettingsHeading", 38);
        BookLine(title, "SettingsTitle", L("Settings", "设置"), 0, 35, 3, 196, 23, BookInk, true);
        bool failed = HotelPreferences.WriteFailed;
        BookLine(title, "SaveOptionsStatus", failed
                ? L("Save failed · session only", "保存失败 · 仅本次有效")
                : L("Saved on this device", "自动保存在此设备"),
            0, 35, 140, 3, 13, failed ? Coral : BookMuted, false, true);
        BookDivider(title, 0);

        var languages = SettingRow("Language", L("Language", "语言"));
        Option(languages, "Chinese", "简体中文", 0, 2, GameText.UseChinese, () => ChangeLanguage(true));
        Option(languages, "English", "English", 1, 2, !GameText.UseChinese, () => ChangeLanguage(false));
        VolumeRow("Music", L("Music", "背景音乐"), HotelPreferences.Music, HotelPreferences.SetMusic);
        VolumeRow("Effects", L("Effects", "游戏音效"), HotelPreferences.Effects, HotelPreferences.SetEffects);

        var clock = SettingRow("EntryClock", L("On load", "进店时钟"));
        Option(clock, "RunOnEntry", L("Play", "正常营业"), 0, 2, !HotelPreferences.PauseOnEntry,
            () => HotelPreferences.SetPauseOnEntry(false));
        Option(clock, "PlanOnEntry", L("Pause", "先暂停"), 1, 2, HotelPreferences.PauseOnEntry,
            () => HotelPreferences.SetPauseOnEntry(true));
        var rooms = SettingRow("RoomView", L("Room view", "看房视角"));
        Option(rooms, "AngledRooms", L("Angled", "斜视"), 0, 2, !HotelPreferences.RoomsFromAbove,
            () => HotelPreferences.SetRoomsFromAbove(false));
        Option(rooms, "TopDownRooms", L("Top down", "俯视"), 1, 2, HotelPreferences.RoomsFromAbove,
            () => HotelPreferences.SetRoomsFromAbove(true));

        var camera = SettingRow("CameraSpeed", L("Sensitivity", "镜头灵敏度"));
        string[] speeds = { L("Slow", "低"), L("Normal", "中"), L("Fast", "高") };
        for (int i = 0; i < speeds.Length; i++)
        {
            int speed = i;
            Option(camera, "Speed" + i, speeds[i], i, 3, i == HotelPreferences.CameraSpeed,
                () => HotelPreferences.SetCamera(speed));
        }
        var motion = SettingRow("ReducedMotion", L("Motion", "动态效果"));
        Option(motion, "FullMotion", L("Full", "标准"), 0, 2, !HotelPreferences.ReduceMotion,
            () => HotelPreferences.SetReduceMotion(false));
        Option(motion, "LessMotion", L("Reduced", "减少"), 1, 2, HotelPreferences.ReduceMotion,
            () => HotelPreferences.SetReduceMotion(true));

        var hint = GuideRow("SettingsHint", 32);
        BookLine(hint, "MotionHint", L("Reduced motion skips glides, shakes and reward effects.",
            "减少动态效果会关闭镜头滑动、震屏和奖励特效。"), 0, 30, 3, 3, 13, BookMuted);
        BookDivider(hint, 0);

        var footer = GuideRow("SettingsActions", 50);
        CreateButton("SaveSlots", footer, out var slots, out var label, L("Saves & new hotel", "存档与新开酒店"),
            BookPaper, () => ShowHotelFiles(true));
        SetAnchors(slots, Vector2.zero, new Vector2(.49f, 1), Vector2.zero, new Vector2(-3, 0));
        label.color = BookInk;
        FitLine(label, 11, 16);
        CreateButton("SettingsBack", footer, out var back, out var caption, L("Back to menu", "返回菜单"),
            Teal, () => ShowSessionMenu("main"));
        SetAnchors(back, new Vector2(.49f, 0), Vector2.one, new Vector2(5, 0), Vector2.zero);
        FitLine(caption, 12, 16);
        SetAnchors(_menuCard, new Vector2(.04f, .035f), new Vector2(.96f, .035f),
            Vector2.zero, new Vector2(0, 604));
    }

    private RectTransform SettingRow(string id, string title)
    {
        var row = GuideRow(id, 50);
        var caption = CreateText("SettingName", row, 16, BookInk, TextAlignmentOptions.MidlineLeft, true);
        caption.text = title;
        FitLine(caption, 11, 16);
        SetAnchors(caption.rectTransform, Vector2.zero, new Vector2(.31f, 1), new Vector2(3, 0), new Vector2(-4, 0));
        var choices = CreateRect("Options", row);
        SetAnchors(choices, new Vector2(.31f, 0), Vector2.one, Vector2.zero, Vector2.zero);
        return choices;
    }

    private Button Option(RectTransform row, string id, string title, int index, int count, bool selected, Action apply)
    {
        var button = CreateButton(id, row, out var box, out var text, title, selected ? Teal : BookPaper,
            () => { apply(); ShowSessionMenu("settings"); });
        SetAnchors(box, new Vector2((float)index / count, 0), new Vector2((index + 1f) / count, 1),
            new Vector2(3, 1), new Vector2(-3, -1));
        text.color = selected ? BookPaper : BookInk;
        FitLine(text, 10, 16);
        button.GetComponent<Outline>().enabled = !selected;
        return button;
    }

    private void VolumeRow(string id, string title, int level, Action<int> adjust)
    {
        var row = SettingRow(id, title);
        Option(row, id + "Down", "−", 0, 4, false, () => adjust(level - 1)).interactable = level > 0;
        Option(row, id + "Up", "+", 3, 4, false, () => adjust(level + 1)).interactable = level < 4;
        var value = CreateText("Level", row, 16, level == 0 ? BookMuted : BookInk, TextAlignmentOptions.Center, true);
        value.text = level == 0 ? L("Muted", "静音") : (25 * level) + "%";
        SetAnchors(value.rectTransform, new Vector2(.25f, .25f), new Vector2(.75f, .99f), Vector2.zero, Vector2.zero);
        for (int i = 0; i < 4; i++)
        {
            var bar = CreatePanel("Bar", row, i < level ? Teal : BrassLine);
            SetAnchors(bar, new Vector2(.3f + i * .1f, .14f), new Vector2(.4f + i * .1f, .22f),
                new Vector2(1.5f, 0), new Vector2(-1.5f, 0));
            bar.GetComponent<Image>().raycastTarget = false;
        }
    }

    private void ChangeLanguage(bool chinese)
    {
        bool changed = GameText.UseChinese != chinese;
        HotelPreferences.Language(chinese);
        if (!changed) return;
        HotelSignText.RefreshAll();
        foreach (var binder in FindObjectsByType<RoomSceneBinder>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            binder.RefreshLanguage(Sim);
        var warehouse = FindFirstObjectByType<WarehouseWorldView>(FindObjectsInactive.Include);
        if (warehouse != null) warehouse.RefreshStock();

        // Only the presentation owns translated strings. Keep the live simulation,
        // its clock, selection and active camera, even when progress is unsaved.
        StopAllCoroutines();
        _toastRoutine = _moneyBurstRoutine = null;
        UnbindFloorGuide();
        _studioPreview?.Dispose();
        _studioPreview = null;
        _canvas.gameObject.SetActive(false);
        Destroy(_canvas.gameObject);
        _navButtons.Clear();
        _navLabels.Clear();
        _sceneRoomButtons.Clear();
        _empireMarkers.Clear();
        _studioTabButtons.Clear();
        _guideFloor = -1;
        _deskPin = null;
        Array.Clear(_floorPins, 0, _floorPins.Length);
        Array.Clear(_legendPins, 0, _legendPins.Length);
        Array.Clear(_salons, 0, _salons.Length);
        _menuBackdrop = _studioBackdrop = _sessionMenu = _guideLayer = null;
        _hudMode = WorldHudMode.Hidden;
        _opportunity = _pinnedOpportunity = null;
        BuildUi();
        ForceAllRefresh();
    }
}
