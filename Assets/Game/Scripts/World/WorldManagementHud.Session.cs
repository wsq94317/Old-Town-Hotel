using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class WorldManagementHud
{
    private RectTransform _sessionMenu, _sessionContent, _sessionMenuButton;
    private bool _sessionInitialized, _sessionWasSuspended, _enteringHotel;
    private bool PauseAtEntry => _enteringHotel && HotelPreferences.PauseOnEntry
        && HotelSimSceneBridge.Instance != null && !HotelSimSceneBridge.Instance.AwaitingMorningReport;
    private float _sessionTimeScale = 1f;
    private int _roomFloor = 1, _roomFilter, _roomTypeFilter = -1;

    private void BuildSessionButton()
    {
        RectTransform rect; TextMeshProUGUI text;
        CreateButton("SessionMenu", _topPanel, out rect, out text, L("Menu","菜单"), BookInk,
            () => { CloseScenePanels(); ShowSessionMenu("main"); });
        SetAnchors(rect, Vector2.up, Vector2.up, new Vector2(7,-58),new Vector2(53,-6));
        var hamburger = Glyph(rect,"menu",BookPaper,Vector2.up,Vector2.one);
        SetAnchors(hamburger.rectTransform,Vector2.up,Vector2.one,new Vector2(8,-28),new Vector2(-8,-4));
        SetAnchors(text.rectTransform,Vector2.zero,Vector2.right,new Vector2(1,3),new Vector2(-1,24));
        FitLine(text,10,12.5f);
        _sessionMenuButton = rect;
    }

    private bool TickSessionMenu()
    {
        if (!_sessionInitialized)
        {
            _sessionInitialized = true;
            bool arrival = HotelSessionState.Arrival == Sim.Scale && HotelGrowth.FurnishedOnArrival(Sim.Scale) > 0;
            _enteringHotel = !arrival;
            HotelSessionState.Arrival = null;
            if (arrival)
            {
                _speed = HotelSessionState.ArrivalSpeed;
                HotelAudio.RingBell();
            }
            ShowSessionMenu(arrival ? "arrival" : "main");
            if (arrival) _sessionTimeScale = _speed;
        }
        if (_sessionMenu != null && _sessionMenu.gameObject.activeSelf) return true;
        if (!HotelSessionState.Current.reopeningCelebrated && CanCelebrateReopening())
        {
            HotelSessionState.Current.reopeningCelebrated = true;
            ShowSessionMenu("victory");
            FindFirstObjectByType<SaveCoordinator>()?.SaveGame();
            return true;
        }
        return false;
    }

    private void ShowSessionMenu(string page)
    {
        if (_sessionMenu == null)
        {
            _sessionMenu = CreatePanel("SessionMenuOverlay", _safeRoot, Glass);
            Stretch(_sessionMenu, 0);
            AddMenuArtwork();
            var panel = CreatePanel("MenuCard", _sessionMenu, Ledger);
            _menuCard = panel;
            SetAnchors(panel, new Vector2(.04f, .10f), new Vector2(.96f, .90f), Vector2.zero, Vector2.zero);
            AddOutline(panel, BrassLine, 1.5f);
            var scroll = panel.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            var viewport = CreatePanel("Viewport", panel, Color.clear);
            Stretch(viewport, 16);
            viewport.gameObject.AddComponent<RectMask2D>();
            _sessionContent = CreatePanel("MenuContent", viewport, Color.clear);
            _sessionContent.anchorMin = new Vector2(0, 1); _sessionContent.anchorMax = Vector2.one;
            _sessionContent.pivot = new Vector2(.5f, 1); _sessionContent.sizeDelta = Vector2.zero;
            var layout = _sessionContent.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 10; layout.childControlWidth = true; layout.childControlHeight = true;
            layout.childForceExpandHeight = false;
            _sessionContent.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = viewport; scroll.content = _sessionContent;
        }
        if (!_sessionMenu.gameObject.activeSelf || Time.timeScale > 0)
        {
            _sessionTimeScale = Time.timeScale > 0 ? Time.timeScale : _hudMode == WorldHudMode.MorningReport ? 0 : _speed;
            _sessionWasSuspended = HotelSimSceneBridge.Instance != null && HotelSimSceneBridge.Instance.IsSuspended;
        }
        _safeRoot.gameObject.SetActive(true);
        Time.timeScale = 0;
        if (HotelSimSceneBridge.Instance != null) HotelSimSceneBridge.Instance.IsSuspended = true;
        _sessionMenu.gameObject.SetActive(true); _sessionMenu.SetAsLastSibling();
        foreach (Transform child in _sessionContent) { child.gameObject.SetActive(false); Destroy(child.gameObject); }
        bool compact = page == "main";
        SetAnchors(_menuCard, new Vector2(.04f, .035f), new Vector2(.96f, .75f), Vector2.zero, Vector2.zero);
        bool files = page == "slots" || page == "new" || page == "archives" || page == "restore";
        if (files || page == "help" || page == "settings" || page == "growth" || page == "arrival")
        {
            if (page == "slots") BuildHotels();
            else if (page == "new") BuildNewHotel();
            else if (page == "archives") BuildArchives();
            else if (page == "restore") BuildRestore();
            else if (page == "arrival") BuildArrival();
            else if (page == "growth") BuildGrowthReview();
            else if (page == "settings") BuildSettings();
            else BuildGuide();
            Canvas.ForceUpdateCanvases();
            if (files || page == "arrival" || page == "growth")
            {
                float maxHeight = _safeRoot.rect.height * .71f;
                float cardHeight = Mathf.Min(maxHeight, _sessionContent.rect.height + 46);
                SetAnchors(_menuCard, new Vector2(.04f, .04f), new Vector2(.96f, .04f),
                    Vector2.zero, new Vector2(0, cardHeight));
                Canvas.ForceUpdateCanvases();
            }
            _menuCard.GetComponent<ScrollRect>().verticalNormalizedPosition = 1;
            return;
        }
        if (!compact) MenuText("OLD TOWN HOTEL", 24, Gold, 36);
        MenuText(page == "victory" ? L("THE GRAND REOPENING", "老酒店，正式重开！") : L("A HOTEL WORTH SAVING", "让老酒店重获新生"), 18, Cream, 30);
        BuildTitleActions(page, compact);
        Canvas.ForceUpdateCanvases();
        _menuCard.GetComponent<ScrollRect>().verticalNormalizedPosition = 1;
    }

    private void BuildTitleActions(string page, bool compact)
    {
        bool showSlots = HotelFloorPlan.Scale == HotelScale.Classic
            || (FindFirstObjectByType<SaveCoordinator>()?.CanWriteActiveSlot == false);
        if (page == "victory")
            MenuText(L("Debt cleared. Every room restored and renovated. Wages paid. Guests rate the hotel at least three stars. Your grand old hotel is back. Keep building your empire in endless play.",
                "债务已还清，100间房全部恢复并翻新，工资已结清，评分达到三星。老酒店正式重开！你可以继续经营，收购更多酒店。"), 16, Cream, 108);
        else if (HotelFloorPlan.Compact)
        {
            int rooms = HotelFloorPlan.GuestFloors * HotelFloorPlan.KeysPerFloor;
            int next = HotelGrowth.RoomCount(HotelFloorPlan.Scale + 1);
            MenuText(rooms + L(" rooms. Restore the inn and earn the keys to ", " 间客房。修复老店，完成章节可扩建到 ") + next
                + L(" rooms.\nTime stops in the menu.", " 间。\n打开菜单时，酒店暂停营业。"), 13, Cream, 48);
        }
        else MenuText(L("100 rooms. One inherited debt. Your decisions turn ruins into a hotel empire. The hotel is paused while this menu is open.",
            "修复客房，照顾员工，迎接下一位客人。\n打开菜单时，酒店暂停营业。"), 13, Cream, 48);
        var coordinator = FindFirstObjectByType<SaveCoordinator>();
        bool showStatus = coordinator != null && coordinator.HasSaveStatus;
        if (showStatus) MenuText(coordinator.StatusText, 12, Teal, 32);
        if (compact)
        {
            // Leave the lobby and its two hosts visible. Keep all primary actions in view.
            float height = (showStatus ? 284 : 242) + (showSlots ? 56 : 0);
            SetAnchors(_menuCard, new Vector2(.04f, .03f), new Vector2(.96f, .03f),
                Vector2.zero, new Vector2(0, height));
        }
        string enter = HotelSessionState.Current.tutorialCompleted ? L("CONTINUE HOTEL", "继续经营")
            : PauseAtEntry ? L("ENTER HOTEL", "进入酒店") : L("ENTER / DIRECTOR MODE", "进入酒店 · 经营指挥");
        if (PauseAtEntry) enter += L("   ·   PAUSED", "   ·   先暂停");
        MenuButton(enter, () => {
            HotelSessionState.Current.tutorialCompleted = true; CloseSessionMenu();
        });
        if (showSlots)
            FileButton("ChooseHotel", L("Saves  /  Start a ten-room inn", "存档管理  ·  新开十间小旅店"), () => ShowHotelFiles(false));
        var row = CreateRect("MenuTools", _sessionContent);
        row.gameObject.AddComponent<LayoutElement>().preferredHeight = 44;
        var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 8;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = layout.childForceExpandHeight = true;
        MenuButton(L("HOW TO PLAY", "经营手册"), () => ShowGuide(Guide.Welcome), row: row);
        row.GetChild(0).name = "OpenGuide";
        MenuButton(L("SAVE", "保存进度"), () => {
            var save = FindFirstObjectByType<SaveCoordinator>(); save?.SaveGame();
            ShowSessionMenu("main");
        }, coordinator == null || coordinator.CanWriteActiveSlot, row: row);
        MenuButton(L("Settings · 设置", "设置 · Settings"), () => ShowSessionMenu("settings"), row: row);
    }

    private void CloseSessionMenu()
    {
        if (_sessionMenu != null) _sessionMenu.gameObject.SetActive(false);
        var bridge = HotelSimSceneBridge.Instance;
        // Only the first entry to a loaded hotel consumes this preference.
        // Reopening settings during a shift must keep the current play speed.
        if (PauseAtEntry)
        {
            if (_speed > 0) _sceneResumeSpeed = _speed;
            _speed = _sessionTimeScale = 0;
        }
        _enteringHotel = false;
        Time.timeScale = bridge != null && bridge.AwaitingMorningReport ? 0f : _sessionTimeScale;
        if (bridge != null) bridge.IsSuspended = _sessionWasSuspended;
        ForceAllRefresh();
    }

    private void MenuText(string message, float size, Color color, float height)
    {
        var text = CreateText("MenuText", _sessionContent, size, color, TextAlignmentOptions.TopLeft, true);
        text.text = message; text.textWrappingMode = TMPro.TextWrappingModes.Normal;
        text.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
    }

    private void MenuButton(string message, Action action, bool enabled = true, RectTransform row = null)
    {
        RectTransform rect; TextMeshProUGUI text;
        var button = CreateButton("MenuAction", row != null ? row : _sessionContent,
            out rect, out text, message, row != null ? RevivalPaper : Teal, action);
        var size = rect.gameObject.AddComponent<LayoutElement>();
        size.preferredHeight = 46;
        button.interactable = enabled;
        if (row != null)
        {
            size.flexibleWidth = 1;
            text.color = RevivalInk;
            FitLine(text, 9, 13);
        }
        else FitLine(text, 11, 15);
    }

    private string RoomTypeName(Room2DRoomCategory category) => category == Room2DRoomCategory.Single ? L("SINGLE", "单人房")
        : category == Room2DRoomCategory.Twin ? L("TWIN", "双床房") : L("FAMILY", "家庭房");

    private void BuildWarehouseExpansion()
    {
        int current = Sim.Warehouse.Capacity;
        int next = WarehouseExpansion.NextCapacity(current);
        if (next == 0) return;
        int cost = WarehouseExpansion.Cost(current);
        AddPlanButton(L("EXPAND WAREHOUSE ", "扩建材料仓库 ") + current + " -> " + next + " · $" + cost,
            L("More stock supports larger floor projects. The lobby rack grows with capacity; the upgrade is saved.",
                "提高仓容以支持更大批量施工；大堂货架随扩建增加层数，升级会保存。"), () => {
                bool ok = Sim.TryExpandWarehouse(out string reason);
                ShowToast(ok ? L("Warehouse expanded. Inspect the new rack in the lobby.", "仓库扩建完成，可在大堂查看新货架。") : GameText.T(reason));
                ForceAllRefresh();
            }, Gold, Sim.Cash >= cost);
    }

    private bool CanCelebrateReopening()
    {
        var economy = FindFirstObjectByType<EconomySystem>();
        return economy != null && HotelCampaign.CanReopen(economy.Loan.Balance, Sim.Rooms.Count,
            Sim.Rooms.CountOf(RoomSimState.Ruined), Sim.Rooms.CountOf(RoomSimState.Blocked),
            Sim.Renovations.RoomsUnderRenovation, Sim.Journey.State.renovated.Count, Sim.Payroll.Owed, Sim.Reputation.Stars);
    }

    private void BuildCampaignStatus()
    {
        var economy = FindFirstObjectByType<EconomySystem>();
        AddSection(L("THE GRAND REOPENING", "最终目标 · 老酒店正式重开"),
            L("Clear the debt, restore and renovate every room, pay wages, reach three stars. Continue expanding afterward.",
                "还清债务，恢复并翻新全部客房，结清工资，达到三星。完成后可继续扩张。"));
        AddInfoCard(L("YOUR LEGACY", "翻身进度"),
            L("Debt $", "待还债务 $") + (economy != null ? economy.Loan.Balance : 0)
            + "\n" + L("Open rooms ", "已开放 ") + Sim.Rooms.OpenRoomCount + "/" + Sim.Rooms.Count
            + L(" · renovated ", " · 已翻新 ") + Sim.Journey.State.renovated.Count + "/" + Sim.Rooms.Count
            + "\n" + L("Rating ", "评分 ") + Sim.Reputation.Stars.ToString("0.0") + "/3.0"
            + L(" · unpaid wages $", " · 待付工资 $") + Sim.Payroll.Owed, Gold, 114);
    }

    private void BuildRoomOperations()
    {
        bool singleFloor = HotelFloorPlan.GuestFloors == 1;
        if (singleFloor)
        {
            if (_roomPage == 1) _roomPage = 0;
            _roomFloor = 1;
            _batchFloor = 1;
        }
        SetPages(_roomPage, L("2F rooms", "2F 客房"), singleFloor ? null : L("3F rooms","3F 客房"),
            L("Restore", "批量修复"), L("Renovate", "批量装修"));
        if (_roomPage == 2) { BuildReclaimBatch(); return; }
        if (_roomPage == 3) { BuildBatchRenovation(); return; }
        BuildRoomFilterPills();
        var rooms = new System.Collections.Generic.List<RoomRecord>();
        for (int i = 0; i < Sim.Rooms.Count; i++)
        {
            var room = Sim.Rooms.Peek(i);
            int state = Bucket(Sim, room);
            if (room.floor != _roomFloor || (_roomTypeFilter >= 0 && (int)room.category != _roomTypeFilter)
                || (_roomFilter == 1 && state != 5) || (_roomFilter == 2 && state != 6)
                || (_roomFilter == 3 && state != 3) || (_roomFilter == 4 && state != 1)
                || (_roomFilter == 5 && state != 4)) continue;
            rooms.Add(room);
        }
        rooms.Sort((a,b) => a.number.CompareTo(b.number));
        int pageSize = singleFloor ? HotelFloorPlan.KeysPerFloor : _safeRoot.rect.height >= 827 ? 8 : 6;
        int pages = Mathf.Max(1, Mathf.CeilToInt((float)rooms.Count / pageSize));
        _roomListPage = Mathf.Clamp(_roomListPage, 0, pages - 1);
        if (rooms.Count > 0 && !singleFloor)
        {
            var bar = CreateEmployeeActionRow();
            AddEmployeeAction(bar, L("Previous","上一页"), () => {
                _roomListPage--; _drawerScrollReset = true; ForceDrawerRefresh();
            }, Paper, _roomListPage > 0);
            AddEmployeeAction(bar, (_roomListPage + 1) + "/" + pages + "  ·  " + rooms.Count
                + L(" rms"," 间"), null, Paper, false);
            AddEmployeeAction(bar, L("Next","下一页"), () => {
                _roomListPage++; _drawerScrollReset = true; ForceDrawerRefresh();
            }, Paper, _roomListPage + 1 < pages);
        }
        int first = pageSize * _roomListPage;
        for (int start = first; start < Mathf.Min(first + pageSize, rooms.Count); start += 2)
        {
            var row = CreatePanel("RoomGridRow", _drawerContent, Color.clear);
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = 90;
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 8; layout.childControlWidth=true;layout.childForceExpandWidth = true;
            for (int j = start; j < Mathf.Min(start + 2, rooms.Count); j++) AddRoomVisualCard(row,rooms[j]);
        }
        if (rooms.Count == 0) AddInfoCard(L("NO ROOMS", "没有符合条件的房间"), L("Try another filter.", "请切换筛选条件。"), Slate, 68);
    }
}
