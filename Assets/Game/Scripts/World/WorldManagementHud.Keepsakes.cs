using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class WorldManagementHud
{
    private RectTransform _findPage;
    private HotelKeepsakeBench _findBench;
    private TextMeshProUGUI _findHeading, _findAnswer, _findReward, _findBottom, _findExit;
    private bool _itemRecovered;

    private static string KeepsakeName(HotelKeepsake item) => item switch
    {
        HotelKeepsake.Register => L("Guest book", "烫金登记簿"),
        HotelKeepsake.Ewer => L("Water jug", "白瓷水壶"),
        HotelKeepsake.BrassKey => L("Room key", "黄铜钥匙"),
        HotelKeepsake.AlarmClock => L("Alarm clock", "双铃闹钟"),
        _ => L("Rose window", "玫瑰花窗")
    };

    private static string KeepsakeClue(HotelKeepsake item) => item switch
    {
        HotelKeepsake.Register => L("Which one holds our very first guest’s signature?", "第一位客人曾在上面签了名。能帮我找回来吗？"),
        HotelKeepsake.Ewer => L("Before running water, what did we fill for the washstand?", "客房还没装水管时，我们用它给住客送洗脸水。"),
        HotelKeepsake.BrassKey => L("The porter used to tuck this under the mat to let late arrivals in.", "晚归的客人知道，掀开门垫就能找到它，打开房门。"),
        HotelKeepsake.AlarmClock => L("What used to wake the guests taking the first train?", "从前，坐头班火车的客人全靠它叫醒。"),
        _ => L("The afternoon sun used to cast a flower on the floor. What made it?", "傍晚阳光穿过它，走廊的地板上就会开出一朵花。")
    };

    private static string KeepsakeStory(HotelKeepsake item) => item switch
    {
        HotelKeepsake.Register => L("The first name is written in violet ink.", "翻开第一页，紫色墨水还留在纸上。"),
        HotelKeepsake.Ewer => L("There’s a maker's mark from the kiln across the river.", "壶底有枚印章，出自河对岸的老瓷窑。"),
        HotelKeepsake.BrassKey => L("The edges are smooth from a thousand turns.", "匙柄被一代代客人磨得光亮。"),
        HotelKeepsake.AlarmClock => L("Wind it twice. It still ticks.", "把发条拧上两圈，滴答声又响起来了。"),
        _ => L("One ruby pane still catches the evening light.", "擦去积尘，红玻璃里映出了晚霞。")
    };

    private void BeginSearch(int number)
    {
        if (_ledgerOpen || number != RoomSelection.Selected || !Sim.CanRecoverKeepsake(number)) return;
        if (_drawerOpen) SetDrawerOpen(false);
        if (!BeginLedger()) return;
        _ledgerPaper.sizeDelta = new Vector2(462, 524);
        FitLedger();
        _itemRecovered = false;
        var page = _findPage = CreateRect("KeepsakeSearch", _ledgerPaper);
        Stretch(page, 0);
        var item = HotelSim.KeepsakeFor(number);
        _findHeading = LedgerLine(page, "SearchTitle", number + L("  ·  Lost and found", " 房   ·   找回旧物"), 21,
            BookInk, 19, 10, 357, 44);
        var note = CreatePanel("NoteFromInnkeeper",page,BookInk);
        LedgerBox(note, 12, 67, 438, 93);
        LedgerLine(note, "ClueSource", L("THE FORMER KEEPER’S NOTE", "老店主的字条"), 14,
            Hex("#F6C370"), 15, 9, 396, 27);
        var hint = LedgerLine(note, "Clue", KeepsakeClue(item), 16, RevivalPaper, 15, 36, 402, 49, false);
        hint.textWrappingMode = TextWrappingModes.Normal;
        hint.fontSizeMin = 13;
        var items = new HotelKeepsake[3];
        int correct = (number * 7 + number / 10) % 3;
        items[correct] = item;
        items[(correct + 1) % 3] = (HotelKeepsake)(((int)item + 1 + number % 2) % HotelSim.CollectionSize);
        items[(correct + 2) % 3] = (HotelKeepsake)(((int)item + 3 + number / 2 % 2) % HotelSim.CollectionSize);
        _findBench = page.gameObject.AddComponent<HotelKeepsakeBench>();
        var preview = CreateRect("Finds",page);
        LedgerBox(preview,12,155,438,166);
        var image = preview.gameObject.AddComponent<RawImage>();
        image.raycastTarget = false;
        image.texture = _findBench.Show(items);
        for (int i = 0; i < items.Length; ++i)
        {
            int index = i;
            var button = CreateButton("FindObject" + i, page, out var rect, out var caption,
                "", Color.clear, () => PickKeepsake(page, number, items[index], index));
            caption.gameObject.SetActive(false);
            button.transition = Selectable.Transition.None;
            button.GetComponent<Image>().sprite = null;
            button.GetComponent<Image>().color = Color.clear;
            LedgerBox(rect, 12 + i * 146, 157, 146, 210);
            var tile = CreatePanel("Nameplate", rect, Teal);
            LedgerBox(tile, 3, 168, 140, 42);
            var title = LedgerLine(tile,"Object",KeepsakeName(items[index]),16,RevivalPaper,3,1,134,40);
            title.alignment = TextAlignmentOptions.Center;
        }
        _findAnswer = LedgerLine(page, "Answer", L("Pick the object that matches the note. Try as often as you like.",
            "点选字条里提到的物件，选错可重试。"), 15, BookInk, 16, 376, 430, 27);
        _findReward = LedgerLine(page,"Reward", L("Save one trip   ·   +$1 per future matching key", "抵 1 趟清废   ·   今后亲自选对房，小费每单多 $1"),
            15, Hex("#844719"),16,403,430,27);
        _findBottom = LedgerLine(page,"SearchLimit", L("One find per day. Work pauses while you look.", "一天可找回一件。寻找时暂停营业，离开不扣次数。"),
            13, Slate, 16, 430, 430, 24, false);
        CreateButton("LeaveSearch", page, out var back, out _findExit, L("Later", "稍后再找"), Teal, CloseLedger);
        LedgerBox(back, 14, 462, 434, 49);
    }

    private void PickKeepsake(RectTransform page, int number, HotelKeepsake picked, int index)
    {
        if (_findPage == null || _findPage != page || _itemRecovered || !_ledgerOpen) return;
        if (picked != HotelSim.KeepsakeFor(number))
        {
            _findBench.Pick(index, false);
            _findAnswer.text = KeepsakeName(picked) + L(" doesn’t match the clue. Try another.", "和字条的线索对不上，再找找。");
            _findAnswer.color = Hex("#9A4526");
            return;
        }
        if (RoomSelection.Selected != number || !Sim.TryRecoverKeepsake(number, picked, out bool finished))
        {
            CloseLedger();
            return;
        }
        _findBench.Pick(index, true);
        _itemRecovered = true;
        if (finished)
        {
            var agent = _sceneDispatcher?.StaffAtRoom(number);
            if (agent != null && agent.IsClearingDebris) agent.AbortTask();
            HotelSimSceneBridge.Instance.FinishClearingInScene(FindRoomEntity(number));
        }
        foreach (var button in page.GetComponentsInChildren<Button>())
            if (button.name.StartsWith("FindObject"))
            {
                button.interactable = false;
                var tile = button.transform.Find("Nameplate").GetComponent<Image>();
                tile.color = button.name == "FindObject" + index ? Hex("#96581A") : Slate;
            }
        // The ledger pauses the ordinary HUD refresh loop. The player can
        // still see both labels behind the search and immediately open the
        // display, so publish the same committed work there in this frame.
        ForceAllRefresh();
        RefreshEconomySnapshot();
        RefreshTop();
        RefreshRoomCard();
        FindRoomBinder(number)?.GetComponent<HotelRoomAtmosphere>()?.RefreshNow();
        _findHeading.text = KeepsakeName(picked) + L("  ·  On display ", "  ·  已陈列 ") + Sim.DisplayCount + " / 5";
        _findAnswer.text = KeepsakeStory(picked);
        _findAnswer.color = BookInk;
        _findReward.text = L("Display  ·  bonus for each matched key +$", "前台展柜  ·  亲自选对房，每单小费额外 +$") + Sim.DisplayCount;
        _findBottom.text = finished ? L("Cleared. Housekeeping and inspection are next.", "最后一趟已清完，接下来清洁验房。")
            : L("One trip saved. Trips left  ", "已抵 1 趟清废。保洁还需 ") +
                JunkClearingModel.VisitsRemaining(Sim.Clearing.WorkDoneOn(number)) + L("", " 趟。");
        _findExit.text = L("Return to room ", "回到 ") + number + L("", " 房");
        LedgerBox(_findExit.transform.parent.GetComponent<RectTransform>(), 14, 462, 258, 49);
        CreateButton("SeeDisplay", page, out var gallery, out var label, L("View display", "查看展柜"), Walnut, () => {
            CloseLedger();
            OpenDisplay();
        });
        LedgerBox(gallery, 280, 462, 168, 49);
        FitLine(label, 11, 15);
        HotelRewardEffects.Play(page, new Vector2(.18f + index * .32f, .49f), new Vector2(.74f,.91f), 6, false);
        FindFirstObjectByType<SaveCoordinator>()?.RequestProgressAutosave();
    }

    internal static bool TryOpenDisplay()
    {
        var hud = ActiveInstance;
        if (hud == null || SceneCameraInputBlocked || hud.Sim == null || hud.Sim.DisplayCount == 0) return false;
        hud.OpenDisplay();
        return hud._findPage != null;
    }

    private int HintRoom(HotelKeepsake item)
    {
        int found = Sim.FoundIn(item);
        if (found > 0) return found;
        int first = 0;
        for (int i = 0; i < Sim.Rooms.Count; i++)
        {
            var room = Sim.Rooms.Peek(i);
            if (room.state != RoomSimState.Ruined || HotelSim.KeepsakeFor(room.number) != item
                || Sim.Renovations.IsRenovating(room.number)) continue;
            if (Sim.Clearing.IsClearing(room.number)) return room.number;
            if (first == 0 || room.number < first) first = room.number;
        }
        return first;
    }

    private void OpenDisplay()
    {
        if (_ledgerOpen || Sim.DisplayCount == 0) return;
        if (_drawerOpen) SetDrawerOpen(false);
        if (!BeginLedger()) return;
        _ledgerPaper.sizeDelta = new Vector2(462, 442);
        FitLedger();
        var page = _findPage = CreateRect("FrontDeskCollection", _ledgerPaper);
        Stretch(page,0);
        LedgerLine(page, "Title", L("Hotel collection  ·  ", "前台展柜  ·  ") + Sim.DisplayCount + " / 5",
            21, BookInk, 18, 11, 360, 42);
        LedgerLine(page, "Bonus", L("Each matched key earns an extra $", "亲自选对房，每单小费多 $") + Sim.DisplayCount +
            L("   ·   Select a stand", "   ·   点展位查看出处"), 15, BookInk, 17, 60, 428, 31, false);
        var items = new HotelKeepsake[HotelSim.CollectionSize];
        for (int i = 0; i < items.Length; i++) items[i] = (HotelKeepsake)i;
        var bench = _findBench = page.gameObject.AddComponent<HotelKeepsakeBench>();
        var preview = CreateRect("Museum",page);
        LedgerBox(preview,12,102,438,100);
        var image = preview.gameObject.AddComponent<RawImage>();
        image.raycastTarget = false;
        image.texture = bench.Show(items, Sim);
        var tabs = new Image[items.Length];
        var title = LedgerLine(page,"Provenance","",18,BookInk,17,263,428,36);
        var note = LedgerLine(page,"Story","",15,Slate,17,300,428,57,false);
        note.textWrappingMode = TextWrappingModes.Normal;
        note.fontSizeMin = 13;
        int room = 0;
        var visit = CreateButton("VisitKeepsakeRoom",page,out var rect,out var action,"",Teal,() => {
            CloseLedger();
            VisitLetterRoom(room);
        });
        LedgerBox(rect, 13, 374, 436, 53);
        void Page(int index)
        {
            var current = items[index];
            room = HintRoom(current);
            bool found = Sim.HasKeepsake(current);
            for (int i = 0; i < tabs.Length; i++)
                tabs[i].color = i == index ? Hex("#945012") : Sim.HasKeepsake(items[i]) ? Teal : Slate;
            title.text = (found ? KeepsakeName(current) : L("Still missing", "尚未寻回")) + (room > 0
                ? L("   ·   Room ", "   ·   ") + room + L("", " 房") : "");
            note.text = found ? KeepsakeStory(current) : room == 0 ? L("No matching ruins remain.", "已没有同类破败房。")
                : Sim.Journey.State.lastSearchDay == Sim.Clock.CurrentDay
                    ? L("You found today's exhibit. Start clearing tomorrow and search before work ends.",
                        "今天已经找回一件。建议明天再安排这间房免费清废，完工前可在工单里寻找。")
                : L("Choose free clearing in that room, then look for its keepsake. One per day.",
                    "为这间房安排免费清废，在工单里找回旧物。每天一次，前往查看不会自动开工。");
            action.text = L("Visit room ", "前往 ") + room + L("", " 房");
            visit.gameObject.SetActive(room > 0);
            if (found) bench.Pick(index, true);
            else bench.Pick(index, false);
        }
        for (int i = 0; i < items.Length; i++)
        {
            int index = i;
            var button = CreateButton("Exhibit" + i,page,out var tile,out var caption,"",Color.clear,() => Page(index));
            button.transition = Selectable.Transition.None;
            button.GetComponent<Image>().color = Color.clear;
            caption.gameObject.SetActive(false);
            LedgerBox(tile, 12 + i * 87.6f, 102, 87.6f, 150);
            var panel = CreatePanel("Stand",tile,Teal);
            LedgerBox(panel,1,103,85,45);
            tabs[i] = panel.GetComponent<Image>();
            var label = LedgerLine(panel,"Item", Sim.HasKeepsake(items[i]) ? KeepsakeName(items[i]) : L("Hint","找线索"),
                14,RevivalPaper,4,0,77,44);
            label.alignment = TextAlignmentOptions.Center;
        }
        Page(System.Array.FindIndex(items, Sim.HasKeepsake));
    }

    private void HideSearch()
    {
        if (_findPage == null) return;
        _findPage.gameObject.SetActive(false);
        Destroy(_findPage.gameObject);
        _findPage = null;
        _findBench = null;
    }
}
