using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class WorldManagementHud
{
    private bool _letterOpen;
    private int _featuredRoom;
    private int _seenVisitDay = -1;

    private bool LetterPinned => !Sim.Postcard.quiet && !Sim.Postcard.collected
        && (Sim.Postcard.invited || Sim.Postcard.visitDay > 0 || Sim.Journey.Stage <= 2);

    private string PostcardTitle()
    {
        var p = Sim.Postcard;
        if (p.collected) return L("TWO STAYS · ONE ROOM KEY", "两次入住 · 一把钥匙");
        if (p.settled) return L("A POSTCARD FOR YOU", "林女士的回信 · 领取纪念金");
        if (p.visitDay > 0) return L("WELCOME BACK · ", "林女士回来了 · ") + p.targetRoom;
        if (!p.invited) return L("A LETTER FROM MS LIN", "林女士的来信 · 选一间房");
        return L("MS LIN · ", "林女士的约定 · ") + p.targetRoom
            + (p.signature ? L(" · SIGNATURE", " 特色房") : L(" · REOPENING", " 重开夜"));
    }

    private string LetterHint()
    {
        var p = Sim.Postcard;
        if (p.invited && Sim.Clearing.IsClearing(p.targetRoom)) return ClearingProgress(p.targetRoom);
        if (p.invited && Sim.Renovations.IsRenovating(p.targetRoom))
            return Sim.Renovations.DaysRemainingFor(p.targetRoom) + L(" days to handover", " 天后交付，再安排验房");
        if (p.invited && Sim.HasOpeningWarranty(p.targetRoom))
            return L("Use the free opening warranty.", "家具故障 · 首间房可免费保修一次");
        if (p.invited && p.departedOn > 0 && Sim.HasActiveStay(p.targetRoom))
            return L("Guest staying over · invitation postponed", "已有住客续住，回访自动顺延");
        switch (Sim.PostcardProgress())
        {
            case PostcardStatus.FirstGuest: return L("Keep rooms ready for today's arrivals.", "准备首单，留意前台和空房");
            case PostcardStatus.FirstStay: return L("First stay · room ", "首住 ") + p.firstRoom + L(" · collect at close", " 房 · 日结后记得收款");
            case PostcardStatus.NeedsWork: return L("Check room condition before inviting her.", "房间还未开放，查看清废或维修");
            case PostcardStatus.NeedsService: return L("The room needs to be ready and empty.", "等候空房 · 可安排优先清洁验房");
            case PostcardStatus.NeedsDesign: return L("Studio · design score ", "进入工作室 · 设计评分 ") + Sim.RoomDesignScore(p.targetRoom) + "/8";
            case PostcardStatus.TooEarly: return L("From 10:00 · earlier bookings first", "10 点后接待 · 优先履行原有预订");
            case PostcardStatus.NextDay: return L("Try again after 10:00 tomorrow.", "明天 10 点起继续等候空房");
            case PostcardStatus.DeskBusy: return L("Waiting for a free receptionist.", "等候前台空闲，检查排班");
            case PostcardStatus.OtherBookings: return L("Honor bookings first. The invite stays open.", "先兑现预订 · 有余房再接待");
            case PostcardStatus.Expected: return L("She is coming to the front desk.", "已确认空房，即将办理入住");
            case PostcardStatus.InResidence: return L("Direct booking · read her review at close", "本次直营免佣 · 打烊后收回信");
            case PostcardStatus.Letter: return L("Read her note · +$", "查看两次住宿记录 · +$") + p.Grant;
            case PostcardStatus.Album: return L("Filed in your guest book.", "已收进酒店纪念册");
            default: return L("Choose a room. Invite your first guest back.", "为第一位客人留一间重开的房");
        }
    }

    private void SetPostcardGoal()
    {
        var p = Sim.Postcard;
        _goalTitleLabel.text = PostcardTitle();
        _goalBenefitLabel.text = LetterHint();
        _goalProgressFill.rectTransform.anchorMax = new Vector2(p.settled ? 1f : p.visitDay > 0 ? .82f
            : p.departedOn > 0 && p.invited ? .60f : p.invited ? .32f : .08f, 1f);
    }

    private string LetterStateKey()
    {
        int n = LetterRoom();
        if (n == 0) return "";
        return n + "|" + Sim.Rooms.At(n).state + "|" + Sim.Clearing.WorkDoneOn(n)
            + "|" + Sim.PostcardProgress() + "|" + Sim.Postcard.invited + "|" + Sim.Postcard.quiet;
    }

    private int LetterRoom() => _featuredRoom > 0 && Sim.CanFeatureRoom(_featuredRoom)
        ? _featuredRoom : Sim.SuggestedPostcardRoom();

    private void OpenLetter()
    {
        _letterOpen = true;
        _featuredRoom = Sim.Postcard.targetRoom;
        if (!Sim.Postcard.invited && Sim.Postcard.visitDay == 0 && Sim.CanFeatureRoom(RoomSelection.Selected))
            _featuredRoom = RoomSelection.Selected;
        _tab = DeskTab.Overview;
        _drawerScrollReset = true;
        _empireMapOpen = false;
        SetDrawerOpen(true);
    }

    private void CycleLetterRoom()
    {
        int current = LetterRoom();
        int first = 0, next = 0;
        for (int i = 0; i < Sim.Rooms.Count; i++)
        {
            int room = Sim.Rooms.Peek(i).number;
            if (!Sim.CanFeatureRoom(room)) continue;
            if (first == 0 || room < first) first = room;
            if (room > current && (next == 0 || room < next)) next = room;
        }
        _featuredRoom = next > 0 ? next : first;
        ForceDrawerRefresh();
    }

    private void VisitLetterRoom(int number)
    {
        if (!Sim.Rooms.Contains(number)) return;
        SetDrawerOpen(false);
        int floor = Sim.Rooms.At(number).floor;
        if (_sceneRig != null && _sceneRig.ViewedFloor != floor) ViewSceneFloor(floor);
        RoomSelection.Clear();
        SelectRoom(number);
        FocusRoom(number);
        if (_sceneRig != null) _sceneRig.SetZoom(6.2f);
        ForceAllRefresh();
    }

    private void ReplyToLetter(int number, bool signature, bool clear)
    {
        if (!Sim.InvitePostcardGuest(number, signature)) { ForceAllRefresh(); return; }
        if (clear && Sim.CanReclaimRoom(number)) Sim.TryStartJunkClearing(number, out _);
        VisitLetterRoom(number);
        FindFirstObjectByType<SaveCoordinator>()?.RequestProgressAutosave();
        ShowToast(L("Invitation sent · room ", "已寄出回信 · ") + number + L("", " 房"));
    }

    private void CollectLetter()
    {
        int amount = Sim.CollectPostcardGrant();
        if (amount <= 0) return;
        FindFirstObjectByType<SaveCoordinator>()?.RequestProgressAutosave();
        ShowMoneyBurst(L("POSTCARD +$", "老城纪念金 +$") + amount, Gold);
        ForceAllRefresh();
    }

    private string ReturnNote()
    {
        var p = Sim.Postcard;
        if (p.returnSatisfaction < .65f)
            return L("“I found the old courtyard. The room needs a bit more care for that price.”",
                "“院子还是记忆里的样子。按这次的房价，屋里的陈设还可以再用点心。”");
        if (p.returnScore >= HotelSim.SignatureScore)
            return L("“You gave this room a life of its own. I sketched it on the back.”",
                "“你把这间房布置得真有意思。我把它画在了明信片背面。”");
        return L("“I used to count the lit windows on my way home. One more tonight.”",
            "“从前我回家，总爱数数这里亮着几扇窗。今晚又多了一扇。”");
    }

    private void LetterPaper(string heading, string note)
    {
        var paper = CreatePanel("CourtyardPostcard", _drawerContent, RevivalPaper);
        paper.gameObject.AddComponent<LayoutElement>().preferredHeight = 128f;
        AddOutline(paper, BrassLine, 1.2f);
        var mark = CreatePanel("Postage", paper, Walnut);
        SetAnchors(mark, Vector2.one, Vector2.one, new Vector2(-66,-62), new Vector2(-14,-10));
        Glyph(mark, "key", Gold, new Vector2(.14f,.14f), new Vector2(.86f,.86f));
        var subject = CreateText("PostcardSubject", paper, 16, RevivalInk, TextAlignmentOptions.MidlineLeft, true);
        SetAnchors(subject.rectTransform, Vector2.up, Vector2.one, new Vector2(16,-36), new Vector2(-75,-6));
        subject.text = heading;
        var body = CreateText("PostcardBody", paper, 13, RevivalInk, TextAlignmentOptions.TopLeft, false);
        SetAnchors(body.rectTransform, Vector2.zero, Vector2.one, new Vector2(16,12), new Vector2(-75,-43));
        body.textWrappingMode = TextWrappingModes.Normal;
        body.text = note;
    }

    private void BuildLetterDesk()
    {
        var p = Sim.Postcard;
        int room = LetterRoom();
        _drawerTitle.text = L("THE GUEST BOOK", "老城来信");
        string first = p.firstDay == 0
            ? L("First arrival · waiting for the desk", "首位客人 · 等候前台接待")
            : L("Day ", "第 ") + p.firstDay + L(" · room ", " 天 · 初住 ") + p.firstRoom
                + L(" · agreed $", " 房 · 锁价 $") + p.firstRate + L("/night", "/晚");
        LetterPaper(p.settled ? L("MS LIN · A WINDOW LIT AGAIN", "林女士 · 又一扇窗亮了")
                : L("MS LIN · A STAMP FROM OLD TOWN", "林女士 · 一枚老城邮戳"),
            p.settled ? ReturnNote() : p.visitDay > 0
                ? L("“I'm back. I still remember the sound of that brass bell.”", "“我回来了。几条街外，我就想起了前台那只铜铃的声音。”")
                : L("“I grew up opposite the hotel. When a room comes back to life, may I stay a night?”",
                    "“小时候我住在酒店对面。等你们收拾好一间老房，我想再回来住一晚。”"));
        if (p.visitDay > 0)
        {
            AddInfoCard(first,
                L("First stay paid $", "初住实收 $") + p.firstPaid + L(" · back on day ", " · 回访第 ") + p.visitDay
                + L(" · room ", " 天 · ") + p.targetRoom + L("", " 房")
                + "\n" + L("Direct rate $", "直营锁价 $") + p.returnRate + L(" · no commission", " · 免佣金")
                + (p.settled ? L(" · paid $", " · 实收 $") + p.returnPaid : L(" · settles tonight", " · 今晚结算")),
                Gold, 98f);
            if (p.settled && !p.collected)
                AddActionButton(L("FILE THE CARD  +$", "收藏明信片 · 领取纪念金 +$") + p.Grant, CollectLetter, Gold, true);
            if (p.collected)
                AddInfoCard(L("CARD FILED", "纪念册已收录"),
                    L("Town heritage grant received $", "已领老城纪念金 $") + p.Grant, Teal, 70f);
            AddActionButton(L("VISIT ROOM ", "前往房间 ") + p.targetRoom, () => VisitLetterRoom(p.targetRoom), Teal,
                Sim.Rooms.Contains(p.targetRoom));
        }
        else if (room > 0 && !p.invited)
        {
            bool clear = Sim.CanReclaimRoom(room);
            AddActionButton(L("ROOM ", "房间 ") + room + " · " + GameText.T(RoomStatePalette.WordOf(Sim.Rooms.At(room).state))
                + L(" · CHANGE", " · 换一间"), CycleLetterRoom, Walnut, true);
            string start = clear ? L(" · queue clearing", " · 同时免费清废") : "";
            AddPlanButton(L("A SIMPLE RETURN", "重开夜") + start,
                L("One room ready · town grant $60\nNo design required. Funds arrive after her stay.",
                    "可售即可 · 老城纪念金 $60\n尽快接待，回访结算后领取。"),
                () => ReplyToLetter(room, false, clear), Teal, true, true);
            AddPlanButton(L("A ROOM TO REMEMBER", "特色夜") + start,
                L("Design score 8 · town grant $180\nUse the studio after reopening. A garden plan works.",
                    "设计评分达到 8 · 老城纪念金 $180\n清废后再用工作室布置，可试花园方案。"),
                () => ReplyToLetter(room, true, clear), GoldDark, true, true);
            AddInfoCard(first, L("She'll visit once after check-out, 10–21. Earlier bookings have priority. You can change plans until then.",
                "初住退房后，10 至 21 点有余房时回访一次，原有预订优先。回访前可改约。"), Gold, 95f);
        }
        else if (room > 0)
        {
            AddInfoCard(PostcardTitle(), first + "\n" + LetterHint() + "\n"
                + L("After checkout · 10–21 · grant $", "退房后 10 至 21 点 · 回访后可领 $") + p.Grant, Teal, 110f);
            AddActionButton(L("CHECK ROOM ", "查看房间 ") + room, () => VisitLetterRoom(room), Teal, true);
            if (p.signature)
                AddActionButton(L("OPEN STUDIO · ", "进入工作室 · 设计评分 ") + Sim.RoomDesignScore(room) + "/8",
                    () => OpenRoomStudio(room), Walnut, Sim.Rooms.At(room).state != RoomSimState.Ruined
                        && !Sim.Renovations.IsRenovating(room));
            AddActionButton(L("CHANGE INVITATION", "重新选房或改约 · 保留已有工程"), () =>
            {
                if (Sim.WithdrawPostcardInvitation()) SaveLetterState();
            }, GoldDark, true);
            AddInfoCard(L("STANDING INVITATION", "前台常驻邀请"),
                L("We check every five minutes. A free desk and a spare room are required. If the hotel is full, she tries the next day.",
                    "每五分钟查看一次。有余房且前台空闲才会接待。客满就顺延，不收罚金，不替你消费。"), Gold, 92f);
        }
        if (!p.collected)
            AddActionButton(p.quiet ? L("TRACK THIS LETTER", "追踪这封来信") : L("FOLLOW THE HOTEL GOAL", "先追踪酒店目标 · 来信保留"),
                () => { p.quiet = !p.quiet; SaveLetterState(); SetDrawerOpen(false); }, Teal, true);
        AddActionButton(L("HOTEL OVERVIEW", "返回经营总览"), () => {
            _letterOpen = false; _drawerScrollReset = true; ForceDrawerRefresh();
        }, Walnut, true);
    }

    private void SaveLetterState()
    {
        FindFirstObjectByType<SaveCoordinator>()?.RequestProgressAutosave();
        ForceAllRefresh();
    }

    private void TickLetter()
    {
        int day = Sim.Postcard.visitDay;
        if (_seenVisitDay == 0 && day > 0)
        {
            int room = Sim.Postcard.targetRoom;
            FindRoomBinder(room)?.Pulse(3f);
            ShowToast(L("Ms Lin returned to room ", "林女士回来了 · 入住 ") + room + L("", " 房"));
            FindFirstObjectByType<SaveCoordinator>()?.RequestProgressAutosave();
        }
        _seenVisitDay = day;
    }

    private void AddMorningLetter()
    {
        var p = Sim.Postcard;
        if (p.settled && !p.collected)
        {
            AddMorningInfo(L("A LETTER · ROOM ", "林女士的回信 · ") + p.targetRoom, ReturnNote()
                + "\n" + L("Agreed $", "本晚锁价 $") + p.returnRate
                + L(" · paid $", " · 实收 $") + p.returnPaid + L(" · direct, no fee", " · 直营免佣"), Teal, 110f);
            AddMorningAction(L("FILE POSTCARD +$", "收藏明信片 · 领取纪念金 +$") + p.Grant, CollectLetter, Gold, true);
        }
        else if (p.firstDay > 0 && p.firstDay == Sim.Clock.CurrentDay - 1 && !p.quiet)
            AddMorningInfo(L("FIRST GUEST · MS LIN", "首位客人 · 林女士"),
                L("Room ", "房间 ") + p.firstRoom + L(" · agreed $", " · 锁价 $") + p.firstRate
                + L(" · collected $", " · 实收 $") + p.firstPaid + "\n"
                + (p.invited ? L("Return invitation · ", "已约回访 · ") + p.targetRoom
                    : L("Open her letter in the hotel overview.", "打开经营总览，给她寄一封回访邀请。")), Gold, 88f);
        foreach (var c in RoomDesignCommissions.All)
        {
            if (Sim.DesignCommissionClaimed(c.id)) continue;
            int n = Sim.EligibleDesignRoom(c.id);
            if (n == 0) continue;
            int id = c.id;
            AddMorningAction(n + " · " + L(c.en, c.cn) + "  +$" + c.reward, () =>
            {
                if (Sim.TryClaimDesignCommission(id, out string reason)) SaveLetterState();
                ShowToast(reason);
            }, Teal, true);
        }
    }
}
