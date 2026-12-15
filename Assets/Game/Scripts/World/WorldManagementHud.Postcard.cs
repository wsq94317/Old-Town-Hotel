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
        if (p.collected) return L("GUEST BOOK · MS LIN", "纪念册 · 林女士的回信");
        if (p.settled) return L("A POSTCARD FOR YOU", "林女士的回信 · 领取纪念金");
        if (p.visitDay > 0) return L("WELCOME BACK · ", "林女士回来了 · ") + p.targetRoom;
        if (!p.invited) return p.firstDay > 0
            ? L("Invite Ms Lin back  ·  first room ", "邀请林女士回访  ·  初住 ") + p.firstRoom
            : L("Ms Lin's return visit", "林女士的回访邀请");
        return L("MS LIN · ", "林女士的约定 · ") + p.targetRoom
            + (p.signature ? L(" · SIGNATURE", " 特色房") : L(" · REOPENING", " 普通回访"));
    }

    private string LetterHint()
    {
        var p = Sim.Postcard;
        if (p.firstDay == 0)
            return L("Check in first. The invitation is for her next stay.", "先办初住，回访时才安排她住进复原房");
        if (!p.invited && p.visitDay == 0)
            return L("Reopen one room for her next visit. Earn $60 or $180.", "选一间旧房，回访结算可领 $60 或 $180 纪念金");
        if (p.invited && Sim.Clearing.IsClearing(p.targetRoom)) return ClearingProgress(p.targetRoom);
        if (p.invited && Sim.Renovations.IsRenovating(p.targetRoom))
        {
            var job = Sim.Renovations.JobFor(p.targetRoom);
            return job.Express ? WorkshopNotice(job.workshopDue)
                : WorkDays(job.daysRemaining) + L(" to handover", "后交付，再安排验房");
        }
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
            case PostcardStatus.OtherBookings:
                return Sim.PendingOverbookings.Count > 0
                    ? L("Desk cases to resolve · ", "先处理前台安置 · 尚有 ") + Sim.PendingOverbookings.Count + L("", " 单")
                    : L("Ready ", "可住 ") + Sim.Rooms.SellableCount + L(" · booked arrivals ", " 间，待到店预订 ")
                        + Sim.Bookings.ArrivalsFor(Sim.Clock.CurrentDay).Count + L(" · spare room needed", " 单，需有余房");
            case PostcardStatus.Expected: return L("She is coming to the front desk.", "已确认空房，即将办理入住");
            case PostcardStatus.InResidence: return L("Direct · grant after close +$", "直营免佣 · 打烊后领纪念金 +$") + p.Grant;
            case PostcardStatus.Letter: return L("Read her note · +$", "查看两次住宿记录 · +$") + p.Grant;
            case PostcardStatus.Album: return L("Filed in your guest book.", "已收进酒店纪念册");
            default: return L("Choose a room. Invite your first guest back.", "为第一位客人留一间重开的房");
        }
    }

    private void SetPostcardGoal()
    {
        var p = Sim.Postcard;
        _goalTitleLabel.text = p.invited ? L("Invitation details  ·  ", "林女士的回访详情  ·  ") + p.targetRoom
            + (p.signature ? L(" signature", " 特色房") : L("", " 房")) : PostcardTitle();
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
        if (_hudMode != WorldHudMode.MorningReport) ShowMoneyBurst(L("POSTCARD +$", "老城纪念金 +$") + amount, Gold);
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
        _drawerTitle.text = p.visitDay > 0 ? L("Guest book", "老城来信") : L("Ms Lin's return", "林女士的第二次入住");
        string first = p.firstDay == 0
            ? L("First arrival · waiting for the desk", "首位客人 · 等候前台接待")
            : L("First stay · Day ", "第 ") + p.firstDay + L(" · room ", " 天 · 初住 ") + p.firstRoom
                + L(" · $", " 房 · 锁价 $") + p.firstRate + L("/night", "/晚");
        if (!p.settled) LetterPaper(L("MS LIN · A STAMP FROM OLD TOWN", "林女士 · 一枚老城邮戳"),
            p.visitDay > 0
                ? L("“I'm back. I still remember the sound of that brass bell.”", "“我回来了。几条街外，我就想起了前台那只铜铃的声音。”")
                : p.firstDay == 0
                    ? L("“I have a booking today. I grew up opposite this hotel. When you reopen a room, may I stay again?”",
                        "“今天我已经有预订了。小时候我住在酒店对面。等你修好一间旧房，我能再回来住一晚吗？”")
                    : L("“I grew up opposite this hotel. I still remember those windows lighting up. Could I be your guest again?”",
                        "“小时候我住在酒店对面。傍晚一到，窗户一扇一扇亮起来。等你修好一间旧房，我能再来住一晚吗？”"));
        if (p.visitDay > 0)
        {
            if (p.settled) AddStayReceipt(_drawerContent);
            else AddInfoCard(first,
                L("First stay paid $", "初住实收 $") + p.firstPaid + L(" · back on day ", " · 回访第 ") + p.visitDay
                + L(" · room ", " 天 · ") + p.targetRoom + L("", " 房")
                + "\n" + L("Direct rate $", "直营锁价 $") + p.returnRate
                + L(" · no commission", " · 免佣金")
                + "\n" + L("Grant after close +$", "今晚结算后可领纪念金 +$") + p.Grant,
                Gold, 113f);
            AddActionButton(L("VISIT ROOM ", "前往房间 ") + p.targetRoom, () => VisitLetterRoom(p.targetRoom), Teal,
                Sim.Rooms.Contains(p.targetRoom));
        }
        else if (room > 0 && !p.invited)
        {
            bool clear = Sim.CanReclaimRoom(room);
            AddActionButton(L("NEXT STAY · ", "回访房 · ") + room + " · " + GameText.T(RoomStatePalette.WordOf(Sim.Rooms.At(room).state))
                + L(" · CHANGE", " · 换一间"), CycleLetterRoom, Walnut, true);
            string work = clear
                ? L("Staff will clear ", "员工免费清理 ") + room + L(" for free.", " 房。")
                : L("When room ", "等 ") + room + L(" is ready.", " 房可入住。");
            AddPlanButton(L("A SIMPLE RETURN · $60", "普通回访 · $60"),
                work + "\n" + L("No design needed. Collect after her stay.",
                    "无需设计，回访结算后领取纪念金。"),
                () => ReplyToLetter(room, false, clear), Teal, true, true);
            AddPlanButton(L("A ROOM TO REMEMBER · $180", "特色房回访 · $180"),
                work + "\n" + L("Design score 8 required. Try the garden plan.",
                    "再到工作室把设计评分提到 8，可试花园方案。"),
                () => ReplyToLetter(room, true, clear), GoldDark, true, true);
            AddInfoCard(first, L("Return to ", "下次入住 ") + room
                + L(" from the day after checkout, 10am–9pm. Existing bookings come first.",
                    " 房。初住退房次日起每天 10 至 21 点，已有预订优先。"), Gold, 95f);
        }
        else if (room > 0)
        {
            bool clearing = Sim.Clearing.IsClearing(room);
            string progress = clearing
                ? L("Clearing · trips left ", "免费清废 · 还需 ") + JunkClearingModel.VisitsRemaining(Sim.Clearing.WorkDoneOn(room)) + L("", " 趟")
                : LetterHint();
            AddInfoCard(PostcardTitle(), first + "\n" + progress + "\n"
                + L("From day after checkout · 10–21 · grant $", "退房次日起 10 至 21 点 · 回访后可领 $") + p.Grant, Teal, 110f);
            if (clearing || HasTurnoverJob(Sim.Rooms.At(room).state))
                AddActionButton(L("Live work order · ", "工单进度与优先级 · ") + room, () => ShowServiceOrder(room), Teal, true);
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

    // Share the same keepsake in the morning ledger and the permanent guest book.
    // The first stay can span several nights. Older saves have no first-stay score.
    private void AddStayReceipt(Transform parent)
    {
        var p = Sim.Postcard;
        var paper = CreatePanel("StayReceipt", parent, Hex("#F8EBCF"));
        paper.gameObject.AddComponent<LayoutElement>().preferredHeight = 320;
        AddOutline(paper, BrassLine, .9f);
        BookLine(paper, "LetterName", L("From Ms Lin", "林女士的回信"), 7, 31, 16, 129, 19, BookInk, true);
        BookLine(paper, "Postmark", L("Old Town  /  Day ", "老城邮局    ·    第 ") + p.visitDay + L("", " 天"),
            7, 31, 0, 16, 14, BookMuted, false, true);
        var note = BookLine(paper, "ReturnNote", ReturnNote(), 36, 49, 16, 16, 14.5f, BookInk);
        note.textWrappingMode = TextWrappingModes.Normal;
        var ribbon = CreatePanel("Bill", paper, BookPaper);
        SetAnchors(ribbon, Vector2.up, Vector2.one, new Vector2(12,-228), new Vector2(-12,-90));
        int nights = Mathf.Max(1, p.departedOn - p.firstDay + 1);
        void Row(bool first)
        {
            int y = first ? 3 : 70;
            string id = first ? "First" : "Return";
            var room = first ? L("First  ", "初住   ") + p.firstRoom : L("Return  ", "回访   ") + p.targetRoom;
            string rate = L("Rate ", "锁价 ") + BookAmount(first ? p.firstRate : p.returnRate)
                + (first && nights > 1 ? " × " + nights + L(" nights", " 晚") : "");
            string paid = L("Paid ", "实收 ") + BookAmount(first ? p.firstPaid : p.returnPaid);
            var roomText = BookLine(ribbon, id + "Room", room, y, 33, 11, 0, 15, BookInk, true);
            roomText.rectTransform.anchorMax = new Vector2(.31f,1);
            var price = BookLine(ribbon, id + "Rate", rate, y, 33, 2, 2, 14, BookMuted);
            price.rectTransform.anchorMin = new Vector2(.32f,1);
            price.rectTransform.anchorMax = new Vector2(.71f,1);
            var value = BookLine(ribbon, id + "Paid", paid, y, 33, 0, 11, 16, Teal, true, true);
            value.rectTransform.anchorMin = new Vector2(.71f,1);
        }
        Row(true);
        Row(false);
        string firstBill;
        if (p.scoredFirstNights == 1 && nights == 1)
            firstBill = BookAmount(p.firstRate) + L(" × satisfaction ", " × 满意度 ") + (p.firstSatisfactionTotal * 100).ToString("0.0")
                + "% ≈ " + BookAmount(p.firstPaid);
        else
        {
            int adjustment = p.firstPaid - p.firstRate * nights;
            firstBill = L("Each night adjusted for satisfaction   ", "逐晚按满意度结算    ")
                + (adjustment == 0 ? L("No change", "与锁价相同")
                    : L("Net change ", "合计调整 ") + BookSigned(adjustment));
        }
        BookLine(ribbon, "FirstBill", firstBill, 34, 28, 11, 11, 13.5f, BookMuted);
        var rule = CreatePanel("Split", ribbon, BookRule);
        SetAnchors(rule, Vector2.up, Vector2.one, new Vector2(10,-68), new Vector2(-10,-67));
        string formula = L("No return fee · ", "回访免佣    ") + BookAmount(p.returnRate)
            + L(" × satisfaction ", " × 满意度 ") + (p.returnSatisfaction * 100).ToString("0.0")
            + "% ≈ " + BookAmount(p.returnPaid);
        BookLine(ribbon, "ReturnBill", formula, 101, 28, 11, 11, 13.5f, BookMuted);
        if (!p.collected)
        {
            BookLine(paper, "GrantHint", L("Grant goes to cash, separate from profit", "纪念金直接入现金，单独结算，不计入营业利润"),
                229, 32, 13, 13, 13, BookMuted).alignment = TextAlignmentOptions.Center;
            CreateButton("CollectPostcard", paper, out var rect, out var label,
                L("File postcard   +$", "收藏明信片    ·    领纪念金 +$") + p.Grant, Teal, CollectLetter);
            SetAnchors(rect, Vector2.zero, Vector2.right, new Vector2(12,11), new Vector2(-12,58));
            label.color = BookPaper;
            FitLine(label, 12, 16);
        }
        else
        {
            BookLine(paper, "GrantPaid", L("Postcard filed   ·   Grant received +$", "已收藏    ·    纪念金到账 +$") + p.Grant,
                236, 36, 13, 13, 17, Teal, true).alignment = TextAlignmentOptions.Center;
            string receipt = p.grantDay > 0 ? L("Cash at claim   ", "领取时现金  ") + BookAmount(p.cashBeforeGrant)
                + " → " + BookAmount(p.cashBeforeGrant + p.Grant) + L("   ·   Outside profit", "   ·   未计入营业利润")
                : L("Included in cash, separate from profit", "已计入现金，未计入营业利润");
            BookLine(paper, "GrantReceipt", receipt, 272, 33, 12, 12, 14, BookMuted).alignment = TextAlignmentOptions.Center;
        }
    }

    private void AddMorningLetter()
    {
        var p = Sim.Postcard;
        if (p.settled && (!p.collected || p.grantDay == Sim.Clock.CurrentDay || p.visitDay == Sim.Clock.CurrentDay - 1))
            AddStayReceipt(_morningContent);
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
                if (Sim.TryClaimDesignCommission(id, out string reason))
                {
                    SaveLetterState();
                    ShowToast(n + L("  ·  Commission received +$", " 房  ·  委托金到账 +$") + c.reward);
                }
                else ShowToast(L("Check the brief and inspection status.", reason));
            }, Teal, true);
        }
    }
}
