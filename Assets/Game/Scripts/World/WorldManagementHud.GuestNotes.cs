using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class WorldManagementHud
{
    private const int VisitPageSize = 4;
    private readonly List<VisitOffer> _guestNotes = new List<VisitOffer>();
    private bool _visitsOpen, _eveningVisit, _visitFromKey;
    private int _visitRoom, _visitPage;
    private GuestComfort _chosenComfort;

    private void OpenGuestNotes(int number = 0, bool fromKey = false)
    {
        if (Sim == null || _hudMode != WorldHudMode.Operations) return;
        _tab = DeskTab.Overview;
        ChangePage(1);
        _visitsOpen = true;
        _visitFromKey = fromKey;
        if (fromKey) Time.timeScale = 0;
        _visitPage = 0;
        _visitRoom = number;
        _chosenComfort = GuestComfort.None;
        SetDrawerOpen(true);
    }

    private void ReadGuestNote(int room)
    {
        _visitRoom = room;
        _chosenComfort = GuestComfort.None;
        _drawerScrollReset = true;
        ForceDrawerRefresh();
    }

    private static string GestureName(GuestComfort choice) => choice switch
    {
        GuestComfort.Tea => L("Bring tea", "送一壶热茶"),
        GuestComfort.Linen => L("Refresh bedding", "换枕头和床单"),
        GuestComfort.Desk => L("Set up a desk", "布置工作台"),
        GuestComfort.Towels => L("Bring towels", "补干净浴巾"),
        _ => ""
    };

    private static string MissedRequest(GuestComfort need) => need switch
    {
        GuestComfort.Desk => L("They needed space to work.", "客人更需要一张工作台。"),
        GuestComfort.Linen => L("They hoped for fresh bedding.", "客人更想换套寝具。"),
        GuestComfort.Towels => L("They needed fresh towels.", "客人更需要干净的浴巾。"),
        _ => L("They hoped for a hot drink.", "客人更想喝杯热茶。")
    };

    private static string GuestNote(VisitOffer offer)
    {
        var bill = offer.before;
        if (bill.main == ReputationCause.QueueWait)
            return L("I waited " + bill.waitMinutes + " minutes downstairs. Could I have something warm to drink?",
                "我在楼下等了 " + bill.waitMinutes + " 分钟。能给我来点热的喝吗？");
        if (bill.main == ReputationCause.FlawedRoom)
            return L("The bath linens look used. Could you bring a clean set?",
                "浴室里那套像是有人用过，洗完澡想有干净的擦身。");
        if (bill.main == ReputationCause.BandVsDelivered)
            return L("I expected a more comfortable bed for this price. My pillow is flat.",
                "这个价位，原以为床会舒服些。枕头有点扁，睡着不踏实。");
        switch (offer.wish)
        {
            case GuestComfort.Linen:
                return bill.night > 1 ? L("I kept turning over last night. Is there a firmer pillow?",
                        "昨晚翻来覆去睡不实，有没有支撑好一点的枕头？")
                    : L("I've been travelling all day. I'd love crisp sheets and a softer pillow.",
                        "今天坐了一整天车，就想换套清爽的被褥，再有个软枕头。");
            case GuestComfort.Desk:
                return L("I have a meeting in the morning. Is there a quiet spot to spread out my papers?",
                    "我明早有个会，还得改几页材料。哪儿能把文件摊开写？");
            case GuestComfort.Towels:
                return L("We came back soaked. Could we get something dry to wrap up in?",
                    "我们回来时全身都淋透了，有没有干的东西能披一下？");
            default:
                return L("It was a long trip. Anything hot to drink before bed?",
                    "一路奔波，睡前想喝杯热的，暖暖胃。");
        }
    }

    private static string GuestReply(GuestVisit visit)
    {
        if (!visit.Matched) return L("That's kind of you. I was hoping for something else, though.",
            "谢谢你还惦记着我。要是能解决刚才那件事就更好了。");
        return visit.given switch
        {
            GuestComfort.Linen => L("This pillow feels just right. I'll sleep well tonight.",
                "这个枕头正合适。今晚能睡个好觉了。"),
            GuestComfort.Desk => L("Perfect. I can finish my notes before the meeting.",
                "太好了，开会前能把最后几页写完了。"),
            GuestComfort.Towels => L("Fresh and dry. Thanks for coming so quickly.",
                "摸着干爽又蓬松，谢谢你这么快就送来。"),
            _ => L("That tea hit the spot. Thank you for checking on me.",
                "这杯茶来得正好，喝下去整个人都暖和了。")
        };
    }

    private bool SuggestVisit()
    {
        if (_offerKeys || _opportunity?.Kind == OpportunityKind.StopLoss || _drawerOpen ||
            RoomSelection.Selected > 0 || Sim.Clock.CurrentMinute < 18*60 || !Sim.CanVisit) return false;
        if (_suggestedService > 0 && Sim.Rooms.At(_suggestedService).state != RoomSimState.Ruined) return false;
        Sim.ReadVisits(_guestNotes);
        return _guestNotes.Count > 0;
    }

    private void ShowVisitHint()
    {
        var first = _guestNotes[0];
        _opportunityTitle.text = L("Guest requests    ·    " + _guestNotes.Count + " pending",
            "收到 " + _guestNotes.Count + " 条留言    ·    今晚可回访一间");
        _opportunityDetail.text = first.before.room + L("   ·   Recover up to ", " 房   ·   最多挽回 ")
            + BookAmount(first.bestNet-first.before.Net) + L(" after fees   /   Until 22:00", "   ·   扣佣后    22 点前");
        _opportunityButton.GetComponent<Image>().color = Paper;
    }

    private void VisitLink(int room = 0)
    {
        bool done = Sim.TodaysVisit.day == Sim.Clock.CurrentDay;
        if (room > 0)
        {
            if ((done && Sim.TodaysVisit.room != room) || (!done && !Sim.PreviewVisit(room,out _))) return;
        }
        else if (!done)
        {
            Sim.ReadVisits(_guestNotes);
            if (_guestNotes.Count == 0) return;
        }
        string text = done ? L("Guest reply    ·    ","查看住客回复    ·    ") + Sim.TodaysVisit.room
            : room > 0 ? L("Check on room ", "回访住客  ") + room
                : L("Guest requests    ·    ", "住客回访    ·    ") + NumberOfRooms(_guestNotes.Count);
        BatchButton("GuestFollowUp",text + "    ›",() => OpenGuestNotes(room),Teal);
    }

    private void BuildGuestNotes()
    {
        if (Sim.TodaysVisit.day == Sim.Clock.CurrentDay &&
            Sim.PreviewRoomBill(Sim.TodaysVisit.room,out var result))
        {
            VisitReply(result);
            return;
        }
        if (_visitRoom != 0 && Sim.PreviewVisit(_visitRoom,out var offer))
        {
            BuildRequest(offer);
            return;
        }
        _visitRoom = 0;
        Sim.ReadVisits(_guestNotes);
        if (_guestNotes.Count == 0)
        {
            AddInfoCard(AtGuestPause ? Sim.Clock.TimeFormatted + L("    ·    No requests", "    ·    暂停中，没有留言")
                : L("No requests right now","目前没有待回访的房间"),
                L("A guest with a lower bill may have a request later. Check again before close.",
                    "如果有住客因为体验不佳而少付房费，这里会出现回访机会。"),Teal,84);
        }
        else
        {
            AddSection(AtGuestPause ? Sim.Clock.TimeFormatted + L("   ·   Paused for guest requests", "   ·   已暂停，选一间回访")
                : L("Guest requests   ·   Pick one", "住客回访   ·   今晚选一间"),
                L("Once per stay. Help by 22:00 to recover part of the bill. Values are after commission.",
                "每次住宿限一次。22 点前回应，能挽回部分房费。下列金额已扣佣。"));
            int pages = (_guestNotes.Count+VisitPageSize-1) / VisitPageSize;
            _visitPage = Mathf.Clamp(_visitPage,0,pages-1);
            int start = _visitPage*VisitPageSize;
            for (int i=start;i<Mathf.Min(start+VisitPageSize,_guestNotes.Count);i++)
            {
                var note = _guestNotes[i];
                var b = note.before;
                AddPlanButton(b.room + "    " + RecoverySegment(b.segment) + L("    up to ", "    最多 ")
                    + BookSigned(note.bestNet-b.Net),
                    (b.ReviewWeight > 1 ? L("Rating counts twice", "评价双倍权重") : BillReason(b))
                        + "   ·   " + (100 * b.satisfaction).ToString("0.#") + "%" + L("   ·   Read request", "   ·   读留言"),
                    () => ReadGuestNote(b.room),Teal,true,true,"ReadRequest"+b.room);
            }
            if (pages > 1)
            {
                var row = CreateEmployeeActionRow();
                BatchChoice(row,"PriorRequests",L("Prev","上一页"),
                    () => { _visitPage--; _drawerScrollReset = true; },false,_visitPage>0);
                BatchChoice(row,"MoreRequests",L("Next","下一页")+"  "+(_visitPage+1)+"/"+pages,
                    () => { _visitPage++; _drawerScrollReset = true; },true,_visitPage+1<pages);
            }
            AddInfoCard(L("What counts", "回访能做什么"),
                L("One room per day. A thoughtful gesture improves the guest's rating. Room faults and refund requests still need attention.",
                    "每天只回访一间，用心回应能改善评价。房间瑕疵和退款申请仍需单独处理。"),Ink,99);
        }
        VisitCloseButton(_guestNotes.Count > 0);
        BatchButton("FollowUpBack",L("Back to money","返回收支"),OpenFinancials,Ink);
    }

    private static Texture2D GuestPicture(GuestSegment segment, bool lin, bool alternate)
    {
        string portrait = lin ? "business_woman" : segment == GuestSegment.Vip ? (alternate ? "vip_man" : "vip") :
            segment == GuestSegment.Business ? "business" : alternate ? "family" : "family_dad";
        return Resources.Load<Texture2D>("GeneratedPlaceholders/UI/guest_" + portrait);
    }

    private static string VisitSatisfaction(RoomNightBill bill)
    {
        string start = bill.HasVisitComparison ? (100 * bill.satisfactionBeforeVisit).ToString("0.#") + "% → " : "";
        return L("Satisfaction  ", "满意度  ") + start + (100 * bill.satisfaction).ToString("0.#") + "%";
    }

    private void VisitCard(RoomNightBill bill, string text, bool reply)
    {
        var panel = CreatePanel("GuestMessage",_drawerContent,BookInk);
        bool narrow = _safeRoot.rect.width < 408;
        panel.gameObject.AddComponent<LayoutElement>().preferredHeight = narrow ? 165 : 147;
        Sim.TryGetActiveStay(bill.room, out var stay);
        bool lin = GuestLifeDirector.IsPostcardStay(Sim.Postcard, bill.room, stay.reservationId);
        bool alt = stay.greetingVariant > 0 ? stay.greetingVariant == 2 : ((stay.reservationId + bill.room) & 1) != 0;
        var art = CreatePanel("Photo",panel,Hex("#EAD5A4"));
        SetAnchors(art,Vector2.up,Vector2.up,new Vector2(11,narrow ? -61 : -125),new Vector2(narrow ? 58 : 103,narrow ? -9 : -22));
        SetArtwork(art,"GuestPhoto",GuestPicture(bill.segment,lin,alt));
        string who = lin ? L("Ms Lin","林女士") : bill.segment == GuestSegment.Vip ? L("VIP","贵宾") : RecoverySegment(bill.segment);
        float left = narrow ? 69 : 117;
        BookLine(panel,"Guest",bill.room + "    ·    " + who,
            narrow ? 18 : 10,29,left,91,16,Hex("#FFDB91"),true);
        BookLine(panel,"Status",reply ? L("REPLY","住客回复") : L("REQUEST","住客留言"),
            narrow ? 18 : 10,29,174,13,13,BookPaper,true,true);
        var message = BookLine(panel,"Note",text,narrow ? 65 : 39,narrow ? 91 : 96,narrow ? 14 : left,14,17,BookPaper);
        message.textWrappingMode = TMPro.TextWrappingModes.Normal;
    }

    private void ResumeWelcomeButton()
    {
        if (!_visitFromKey || !Sim.HasPersonalCheckIn()) return;
        BatchButton("ResumeWelcome", L("Welcome the next guest", "返回前台  ·  接下一位"), () =>
        {
            if (_drawerOpen && _visitsOpen && _visitFromKey) GoBackToDesk(true);
        },Teal);
    }

    private void BuildRequest(VisitOffer offer)
    {
        var b = offer.before;
        VisitCard(b,GuestNote(offer),false);
        AddInfoCard(L("Net tonight  ","今晚扣佣后  ") + BookAmount(b.Net)
            + L("   ·   Up to ", "   ·   最多挽回 ") + BookSigned(offer.bestNet-b.Net),
            BillReason(b) + L("   ·   Rate ","   ·   锁价 ") + BookAmount(b.locked)
            + L("   ·   Bill ","   ·   预计房费 ") + BookAmount(b.paid)
            + L("\nPick a gesture that suits the guest.","\n从客人的留言里找线索，选一项贴心服务。"),Ink,94);
        var row = CreateEmployeeActionRow();
        void Option(GuestComfort choice) => BatchChoice(row,"Comfort"+choice,GestureName(choice),
            () => _chosenComfort=choice,_chosenComfort==choice);
        Option(GuestComfort.Tea);
        Option(GuestComfort.Desk);
        row = CreateEmployeeActionRow();
        Option(GuestComfort.Linen);
        Option(GuestComfort.Towels);
        var pick = _chosenComfort;
        bool ready = pick != GuestComfort.None;
        AddSection(L("One room today   ·   Free", "今天限一间   ·   免费"),
            L("Confirm by 22:00. No second visit during this stay. The bill settles at close.",
                "22 点前确认。同一笔住宿只能回访一次，房费在打烊时结算。"));
        BatchButton("ConfirmVisit", ready ? L("Send to ","确认送到 ") + b.room + "    ·    " + GestureName(pick)
            : L("Choose a gesture","请选择一项服务"), () => SendComfort(offer,pick),Gold,ready);
        ResumeWelcomeButton();
        BatchButton("OtherRequests", L("Read other requests","返回回访名单"), () => ReadGuestNote(0),Teal);
        BatchButton("VisitRoomRates", L("Review room rates","查看这间房的挂牌价"), () => ShowRoomPlans(b.room,true),Ink);
    }

    private void SendComfort(VisitOffer offer,GuestComfort pick)
    {
        if (!_visitsOpen || _chosenComfort != pick || offer.before.room != _visitRoom) return;
        if (!Sim.TryVisitGuest(offer,pick,out var actual))
        {
            ReadGuestNote(0);
            ShowToast(L("The request changed. Please check again.","住客情况有变化，请重新查看。"));
            return;
        }
        _drawerScrollReset = true;
        _chosenComfort = GuestComfort.None;
        HotelAudio.RingBell();
        FindRoomBinder(actual.room)?.Pulse(1.4f);
        FindFirstObjectByType<SaveCoordinator>()?.RequestProgressAutosave();
        ForceAllRefresh();
        ShowToast(actual.room + L("   ·   Tonight after fees  "," 房   ·   今晚预计多收  ") + BookSigned(actual.Recovered));
    }

    private static string RecoveryLine(RoomNightBill bill)
    {
        return L("Net ", "扣佣后 ") + BookAmount(bill.beforeVisit-bill.priorFees)
            + " → " + BookAmount(bill.Net) + "    ·    " + BookSigned(bill.Recovered);
    }

    private void VisitReply(RoomNightBill result)
    {
        VisitCard(result,GuestReply(result.visit),true);
        string gesture = GestureName(result.visit.given);
        AddInfoCard(result.visit.Matched ? L("Just right   ·   ", "正合心意   ·   ") + gesture
            : L("A kind thought   ·   ", "心意已收到   ·   ") + gesture,
            VisitSatisfaction(result) + (result.ReviewWeight > 1 ? L("    ·    Counts twice", "    ·    双倍权重") : "")
            + "\n" + RecoveryLine(result) + "\n" + L("Room bill ", "预计房费 ") + BookAmount(result.paid)
                + L("   ·   Fee ", "   ·   佣金 ") + BookAmount(result.commission),Teal,111);
        AddInfoCard(L("Today's visit is complete", "今天已完成回访"),
            (result.visit.Matched ? BillAdvice(result) : MissedRequest(result.visit.asked))
            + L("\nAlready in tonight's forecast. Check the bill after close.",
                "\n已计入今晚预估。打烊后可看逐房账单。"),Ink,116);
        VisitCloseButton(false);
        ResumeWelcomeButton();
        BatchButton("FollowUpRoom",L("Visit room ","去看看 ") + result.room,
            () => SeeDelivery(result),Gold);
        BatchButton("FollowUpBack",L("Check today's finances","查看今日收支"),OpenFinancials,Teal);
        BatchButton("VisitRoomRates", L("Review room rates","查看这间房的挂牌价"),
            () => ShowRoomPlans(result.room,true),Ink);
    }

    private void SeeDelivery(RoomNightBill bill)
    {
        int n = bill.room;
        VisitLetterRoom(n);
        if (_sceneRig == null || RoomSelection.Selected != n) return;
        var room = FindRoomBinder(n);
        if (room == null) return;
        room.GetComponent<HotelRoomAtmosphere>()?.RefreshNow();
        var bed = room.GetComponent<RoomFurnitureView>()?.FindModel(FurnitureSlot.Bed);
        if (bed == null) return;
        var visual = bed.Find("Visual") ?? bed;
        var delivery = visual.Find(HotelGalleryArt.VisitPropName(bill.visit.given));
        if (delivery == null || !delivery.gameObject.activeInHierarchy) return;
        var bounds = VisitBounds(delivery);
        var forward = bed.forward;
        float yaw = Mathf.Atan2(forward.x,forward.z) * Mathf.Rad2Deg;
        _sceneRig.ShowGuestView(n,bounds.center + forward*.18f,new Vector3(2.4f,1.84f,2.4f),yaw-14,49);
        BeginVisitLabels(n,bill.visit.day);
        AddVisitTag(0, n + "   ·   " + BookSigned(bill.Recovered),bounds.center+Vector3.up*.46f);
    }

    private void VisitStatement()
    {
        foreach (var b in Sim.LastRoomBills)
        {
            if (b.visit.day != Sim.Clock.CurrentDay-1 || b.visit.room != b.room) continue;
            AddMorningInfo(L("Guest follow-up   ", "住客回访   ") + b.room + "   ·   " + BookSigned(b.Recovered),
                GestureName(b.visit.given) + L("    ·    ", "    ·    ") + (b.visit.Matched
                    ? L("Just right", "正合心意") : L("Partial relief","略有改善"))
                + (b.HasVisitComparison ? "\n" + VisitSatisfaction(b) : "")
                + "\n" + RecoveryLine(b) + L("   ·   In room sales","   ·   已计入房费"),Teal,b.HasVisitComparison ? 116 : 96);
            return;
        }
    }
}
