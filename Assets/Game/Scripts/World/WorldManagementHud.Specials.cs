using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class WorldManagementHud
{
    private const int SpecialPageSize = 4;
    private readonly List<WindowSpecial> _windowRooms = new List<WindowSpecial>();
    private int _windowIndex, _windowRoom, _lastWindowSale;

    internal static bool TryOpenWindow()
    {
        var hud = ActiveInstance;
        if (hud == null || SceneCameraInputBlocked || hud.Sim == null ||
            hud._hudMode != WorldHudMode.Operations || hud.Walking) return false;
        hud.OpenWindowSpecials();
        return hud._drawerOpen;
    }

    private void OpenWindowSpecials(int room = 0)
    {
        if (Sim == null || _hudMode != WorldHudMode.Operations) return;
        _tab = DeskTab.Pricing;
        ChangePage(3);
        _windowRoom = room;
        _empireMapOpen = false;
        SetDrawerOpen(true);
    }

    private void ShowSpecial(int room)
    {
        _windowRoom = room;
        _drawerScrollReset = true;
        ForceDrawerRefresh();
    }

    private void SpecialLink(int number)
    {
        if (!Sim.QuoteSpecial(number,out var card)) return;
        string text = card.Equals(Sim.Special) ? L("On the window board", "已在橱窗推荐")
            : L("Offer to walk-ins", "向散客推荐这间房");
        BatchButton("RoomSpecial",text + "    " + BookAmount(card.price) + "   ›",
            () => OpenWindowSpecials(number), Teal);
    }

    private string SpecialKey()
    {
        var f = _economySnapshot.Tonight;
        return Sim.ReadSpecialStatus() + "|" + Sim.RemainingWalkIns + "|" + Sim.Special.room
            + "|" + Sim.Rooms.SellableCount + "|" + Sim.Rooms.BlockedCount + "|"
            + Sim.ProjectReceipts.Count + "|" + f.SpecialRoom + "|" + f.SpecialPrice
            + "|" + (Sim.NextWalkInMinute() == Sim.Clock.CurrentMinute);
    }

    private string WalkInHeadline()
    {
        int next = Sim.NextWalkInMinute();
        if (next < 0) return L("No more walk-ins today", "今天已无待接散客");
        return (next <= Sim.Clock.CurrentMinute ? L("Walk-in at reception", "散客正在等候")
            : L("Next walk-in  ", "下一位散客  ") + EventTime(next))
            + L("   ·   Left ", "   ·   待接 ") + Sim.RemainingWalkIns + L("", " 组");
    }

    private static string SpecialLabel(WindowSpecial card)
    {
        return card.tier == RoomTier.Old ? L("First sale · full rate", "首晚原价推荐")
            : card.tier == RoomTier.Basic ? L("8% off", "九二折") : L("15% off", "八五折");
    }

    private static string SpecialRates(WindowSpecial card) => card.listed == card.price
        ? BookAmount(card.price) + L("/night", "/晚")
        : BookAmount(card.listed) + "  →  " + BookAmount(card.price);

    private void SpecialPoster(WindowSpecial card, string status)
    {
        var panel = CreatePanel("WindowPoster", _drawerContent, BookInk);
        panel.gameObject.AddComponent<LayoutElement>().preferredHeight = 128;
        var gold = Hex("#FFD98F");
        BookLine(panel, "Day", L("DAY ", "第 ") + card.day + L("    /    FRONT WINDOW", " 天     /     今日推荐房"),
            7, 22, 14, 115, 12, gold, true);
        BookLine(panel, "State", status, 7, 22, 168, 14, 13, BookPaper, true, true);
        BookLine(panel, "Key", card.room + "   " + GameText.T(card.tier.ToString()), 30, 50, 14, 156, 23, BookPaper, true);
        BookLine(panel, "Price", SpecialRates(card), 30, 50, 132, 14, 21, gold, true, true);
        var rule = CreatePanel("Rule", panel, new Color(1,1,1,.28f));
        SetAnchors(rule,Vector2.up,Vector2.one,new Vector2(14,-81),new Vector2(-14,-80));
        BookLine(panel,"Deal",SpecialLabel(card) + L("   ·   One night   ·   No commission",
            "    ·    限一晚    ·    直营免佣"),85,33,14,14,14,BookPaper,true);
    }

    private void RefreshSpecial(bool changed, string message)
    {
        if (changed)
        {
            HotelAudio.RingBell();
            FindFirstObjectByType<SaveCoordinator>()?.RequestProgressAutosave();
        }
        ShowToast(changed ? message : L("Availability changed. Check the latest quote.", "房况或报价有变化，请重新查看。"));
        _windowRoom = 0;
        _drawerScrollReset = true;
        ForceAllRefresh();
    }

    private void BuildSpecialDesk()
    {
        var active = Sim.Special;
        var state = Sim.ReadSpecialStatus();
        if (state == SpecialStatus.Sold)
        {
            SpecialPoster(active,L("SOLD","已经入住"));
            if (Sim.PreviewRoomBill(active.room,out var bill))
                AddInfoCard(L("Estimated bill  ", "今晚预计房费  ") + BookAmount(bill.paid),
                    L("Already in tonight's forecast. The final amount depends on satisfaction. Check the statement after close.",
                      "已计入今晚预估，按满意度结算。打烊后可核对逐房账单。"), Teal, 92);
            else AddInfoCard(L("Posted once today","今天已成交"), L("Choose again tomorrow.", "明天可重新推荐。"),Teal,64);
            BatchButton("WindowBill",L("Open money book","查看酒店收支"),OpenFinancials,Teal);
            BatchButton("WindowVisit",L("Visit room ","前往房间 ") + active.room, () => VisitLetterRoom(active.room),Ink);
            return;
        }
        AddSection(WalkInHeadline(), L("One direct sale per day. Reservations come first. Posting is free and does not hold the room.",
            "每天最多推荐成交一间。预订优先。挂牌免费，不会锁房。"));
        if (_windowRoom != 0 && Sim.QuoteSpecial(_windowRoom,out var chosen) && !chosen.Equals(active))
        {
            SpecialPoster(chosen,L("PREVIEW","报价预览"));
            bool ready = Sim.Rooms.At(chosen.room).state == RoomSimState.Ready;
            AddInfoCard(ready ? L("Ready to sell","可立即接客") : L("Waiting for room service","等待清洁验收"),
                (ready ? L("If still ready, this is the first offer to the next walk-in.",
                     "前台办理时仍可入住，就按推荐价接待下一位散客。")
                    : L("Finish cleaning and inspection before check-in or the desk will use another room.",
                      "前台办完入住前需清洁验房，来不及会正常安排其他房间。"))
                + "\n" + (chosen.price == chosen.listed ? L("Only until this restored room's first sale.",
                     "只在复原或翻新后首次售出前可用。")
                    : L("You give up ", "若客人愿付原价，将少收 ") + BookAmount(chosen.listed-chosen.price)
                      + L(" if they would pay full price.", "。")), ready ? Teal : GoldDark,100);
            AddInfoCard(L("Before close","打烊前有效"),
                L("Final bill reflects satisfaction. Changing the tier or price can void this offer. You can change rooms until the sale.",
                    "最终房费按满意度结算。调价、改档会影响报价，成交前可撤下或换房。"),Ink,80);
            string post = active.room == 0 ? L("Post room ","推荐 ") + chosen.room
                : L("Replace ","换房  ") + active.room + " → " + chosen.room;
            BatchButton("PostSpecial", post + "   ·   " + BookAmount(chosen.price), () =>
            {
                if (_windowRoom != chosen.room || !active.Equals(Sim.Special)) return;
                RefreshSpecial(Sim.TryPostSpecial(chosen), L("Now in the window  ", "已挂上今日推荐  ") + chosen.room);
            }, Gold);
            BatchButton("LeaveQuote", L("Back to rooms","返回选房"), () => ShowSpecial(0), Teal);
            return;
        }
        _windowRoom = 0;
        if (active.room != 0)
        {
            bool valid = state == SpecialStatus.OnBoard || state == SpecialStatus.Turnover;
            string status = state == SpecialStatus.OnBoard ? L("POSTED","推荐中")
                : state == SpecialStatus.Turnover ? L("SERVICING","备房中")
                : state == SpecialStatus.NoWalkIns ? L("NO GUESTS","已无散客") : L("OFF SALE","暂停推荐");
            SpecialPoster(active,status);
            string reason = state == SpecialStatus.NoWalkIns ? L("No walk-ins left. Try again tomorrow.",
                "没有待接散客。明天开门后再试。")
                : !valid ? L("Room or price changed. Check the new quote or switch rooms.",
                    "房间已占用、报价或品质有变化。可重新核价或改推其他房。")
                : _economySnapshot.Tonight.SpecialRoom == active.room
                    ? L("Included in tonight's estimate. The room must be ready when the guest checks in.",
                        "已计入今晚预计收入。客人办理入住时，房间必须仍可入住。")
                    : L("Not in the estimate yet. Check housekeeping, the desk and existing reservations.",
                        "暂未计入预计收入。请检查清洁进度、前台排班和已有预订。");
            if (Sim.PreviewRoomBill(active.room,out var taken))
                AddInfoCard(L("Taken at ", "其他订单已入住   ·   锁价 ") + BookAmount(taken.locked),
                    L("The guest keeps their own rate. You can offer another room if a walk-in is still due.",
                        "客人按原订单计价。如有待接散客，可以更换推荐房。"),GoldDark,86);
            else AddInfoCard(L("Tonight","今晚"),reason,valid ? Teal : GoldDark,72);
            var row = CreateEmployeeActionRow();
            BatchChoice(row, "WindowVisit",L("View room","查看房间"), () => VisitLetterRoom(active.room),true);
            BatchChoice(row, "RemoveSpecial",L("Take down","撤下推荐"),
                () => RefreshSpecial(Sim.WithdrawSpecial(active), L("Offer removed","已撤下推荐")));
        }
        ListSpecials(active);
    }

    private void ListSpecials(WindowSpecial active)
    {
        if (Sim.RemainingWalkIns == 0)
        {
            if (active.room == 0)
                AddInfoCard(L("Check again tomorrow","明天再来看看"),
                    L("This board routes an existing walk-in. There are no more today.",
                        "橱窗只向当天实际到店的散客推荐房间。今天已没有待接散客。"),Ink,74);
            return;
        }
        Sim.ReadSpecials(_windowRooms);
        _windowRooms.RemoveAll(c => c.Equals(active));
        if (_windowRooms.Count == 0)
        {
            if (active.room == 0)
            {
                AddInfoCard(L("Make a room stand out","先准备一间推荐房"),
                    L("Restore an old room for its first sale, or fit out a Basic or Better room to match its listing. You can post it while staff clean.",
                        "复原或翻新后还没售出的老房可以原价推荐首晚。标准房和优质房需符合挂牌品质。清洁期间即可挂牌。"),Teal,116);
                BatchButton("WindowWork",L("View rooms","查看客房"),() => SelectTab(DeskTab.Rooms),Teal);
            }
            return;
        }
        int pages = (_windowRooms.Count + SpecialPageSize - 1) / SpecialPageSize;
        _windowIndex = Mathf.Clamp(_windowIndex,0,pages-1);
        if (active.room != 0) AddSection(L("Change the offer","更换推荐房"),
            L("The current offer stays up until you confirm.", "确认前保留当前推荐。"));
        int from = _windowIndex * SpecialPageSize;
        for (int i = from; i < Mathf.Min(from + SpecialPageSize,_windowRooms.Count); ++i)
        {
            var card = _windowRooms[i];
            var room = Sim.Rooms.At(card.room);
            string tier = GameText.T(card.tier.ToString());
            AddPlanButton(card.room + "   ·   " + tier + "   " + SpecialRates(card),
                SpecialLabel(card) + "   ·   " + GameText.T(RoomStatePalette.WordOf(room.state))
                + L("   ·   View offer","   ·   查看报价"), () => ShowSpecial(card.room),
                room.state == RoomSimState.Ready ? Teal : GoldDark, true,true,"ReviewSpecial"+card.room);
        }
        if (pages > 1)
        {
            var row = CreateEmployeeActionRow();
            BatchChoice(row, "OlderOffers", L("Prev","上一页"), () => { --_windowIndex; _drawerScrollReset=true; },false,_windowIndex>0);
            BatchChoice(row, "MoreOffers", L("Next","下一页") + "   " + (_windowIndex+1) + "/" + pages,
                () => { ++_windowIndex; _drawerScrollReset=true; },true,_windowIndex+1<pages);
        }
    }

    private void SpecialStatement()
    {
        var card = Sim.Special;
        if (card.room == 0 || card.day != Sim.Clock.CurrentDay - 1) return;
        foreach (var bill in Sim.LastRoomBills)
        {
            if (bill.room != card.room || bill.day != card.day) continue;
            if (bill.specialListPrice == 0)
            {
                AddMorningInfo(L("Other booking   ","其他订单入住   ") + card.room
                    + L("   ·   Net ", "   ·   扣佣后 ") + BookAmount(bill.Net),
                    L("Locked ", "原锁价 ") + BookAmount(bill.locked) + L("   Billed ", "   房费 ")
                    + BookAmount(bill.paid) + L("   Fee ", "   佣金 ") + BookAmount(bill.commission)
                    + L("\nThe window offer was unused.", "\n未使用橱窗推荐价。"),GoldDark,94);
                return;
            }
            AddMorningInfo(L("Window sale   ","推荐房成交   ") + card.room + "    ·    " + BookAmount(bill.paid),
                L("Listed ","挂牌 ") + BookAmount(bill.specialListPrice) + L("   Offer ","   推荐 ")
                + BookAmount(bill.locked) + L("   Fee $0\nIncluded in room sales. See Room bills.",
                    "   免佣\n已计入房费，可在逐房账单核对。"),Teal,94);
            return;
        }
        if (!card.sold) AddMorningInfo(L("No window sale   ","推荐未成交   ") + card.room,
            L("No extra fee. Check availability before the next walk-in.",
                "未收取费用。下次推荐前可先检查散客到店时间和备房进度。"),GoldDark,85);
    }

    private void AnnounceWindowSale()
    {
        var card = Sim.Special;
        if (!card.sold || _lastWindowSale == card.day || card.day != Sim.Clock.CurrentDay) return;
        _lastWindowSale = card.day;
        FindRoomBinder(card.room)?.Pulse(1.5f);
        HotelAudio.RingBell();
        ShowToast(L("Window sale  ", "推荐成交  ") + card.room + L("    Locked ", "    锁价 ") + BookAmount(card.price));
    }
}
