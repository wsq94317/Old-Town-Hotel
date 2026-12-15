using UnityEngine;
using UnityEngine.UI;

public sealed partial class WorldManagementHud
{

    private bool _praiseOpen;

    internal static bool TryReadLobbyNote()
    {
        var hud = ActiveInstance;
        if (hud == null || SceneCameraInputBlocked || hud.Sim == null || hud._hudMode != WorldHudMode.Operations)
            return false;
        int day = hud.Sim.Clock.CurrentDay;
        var note = hud.Sim.Recommendations;
        if (!(note.sourceDay > 0 && day <= note.LastEvening) && !hud.Sim.CanPostPraise(day-1)) return false;
        hud.OpenFinancials();
        hud.OpenPraiseBook();
        return hud._drawerOpen && hud._praiseOpen;
    }

    private void OpenPraiseBook()
    {
        if (Sim == null || _hudMode != WorldHudMode.Operations || !_drawerOpen || _hotelPage != 1) return;
        _praiseOpen = true;
        _drawerScrollReset = true;
        ForceDrawerRefresh();
    }

    private void AddPraiseLink()
    {
        int day = Sim.Clock.CurrentDay;
        var note = Sim.Recommendations;
        if (day < 2 && note.nights == 0) return;
        string status = Sim.CanPostPraise(day-1) ? L("Pin a review", "有好评可上墙")
            : note.WaitingOn(day) ? L("Expecting a friend", "等待朋友到店")
            : note.arrivalDay == day ? L("Friend in ", "朋友入住 ") + note.room
            : L("Referrals  ", "转介绍  ") + note.nights;
        BatchButton("OpenPraise", L("Guestbook    ·    ", "住客留言簿    ·    ") + status + "    ›", OpenPraiseBook, Teal);
    }

    private void BuildPraiseBook()
    {
        var note = Sim.Recommendations;
        int day = Sim.Clock.CurrentDay;
        BatchButton("BackFromPraise", L("‹   Back to finances", "‹   返回收支"), () => ChangePage(1), Ink);
        bool pending = note.WaitingOn(day);
        bool onWall = note.sourceDay > 0 && day <= note.LastEvening;
        if (Sim.TryReadPraise(day-1,out var b))
        {
            AddInfoCard(b.room + L("    ·    Guestbook    ", "    ·    住客好评    ")
                + (100*b.satisfaction).ToString("0.#")+"%", PraiseMessage(b)
                + "\n" + BillReason(b) + "    " + BookAmount(b.locked) + " → " + BookAmount(b.paid), Teal,94);
            if (Sim.CanPostPraise(b.day))
                BatchButton("LobbyPostPraise",L("Pin for 3 nights    ·    Free", "好评上墙三晚    ·    免费"), () => {
                    if (Sim == null || !_drawerOpen || !_praiseOpen || !Sim.TryPostPraise(b.day,b.room)) return;
                    FindFirstObjectByType<SaveCoordinator>()?.RequestProgressAutosave();
                    ForceDrawerRefresh();
                }, Teal);
        }
        if (pending)
        {
            int n = Sim.RecommendationRoom();
            string readiness = Sim.ReadArrivalPlan().Remaining > 0
                ? L("Booked guests and walk-ins go first.", "先接待当日的预订和散客。")
                : Sim.CurrentCheckInsPerHour <= 0
                    ? L("Needs a receptionist on duty.", "等待前台到岗。")
                    : L("Regular arrivals complete.", "今日正常来客已处理。");
            string rate = n == 0 ? L("No suitable room ready yet.", "现在还没有合适的空房。")
                : L("Possible room ", "当前可选 ") + n + L("    Rate ", " 房    牌价 ")
                    + BookAmount(Sim.Pricing.PriceFor(day,Sim.Rooms.At(n).tier));
            AddInfoCard(L("Pinned    ·    Room ", "已上墙    ·    ") + note.sourceRoom
                + L("    ·    Until Day ", " 房    ·    至第 ") + note.LastEvening + L("", " 天"),
                readiness + "\n" + rate
                + L("\nExcluded from profit until check-in.", "\n入住前不计入预计利润。"),Gold,115);
        }
        else if (note.arrivalDay == day && Sim.PreviewRoomBill(note.room,out var bill))
            AddInfoCard(L("Friend checked in    ·    ", "朋友已经入住    ·    ") + bill.room,
                L("Direct    ·    Estimated ", "直接预订    ·    预计 ") + BookAmount(bill.Net)
                + L("    ·    No commission\nIncluded in tonight’s estimate.", "    ·    免佣\n已计入今晚预计利润，打烊结账。"),Teal,91);
        else if (onWall && note.arrivalDay > 0)
            AddInfoCard(L("Referred from ", "来自 ") + note.sourceRoom + L("    ›    ", " 房的推荐    ›    ") + note.room,
                L("The next note can go up on Day ", "下一张好评可在第 ") + (note.LastEvening + 1) + L(".", " 天贴上。"),Teal,71);
        else if (!Sim.CanPostPraise(day-1))
            AddInfoCard(L("How to earn a review", "怎样获得好评"),
                L("Beat the booked rate and reach 103% satisfaction. Match a guest’s wish or improve a room. Pin yesterday’s best note before 21:00.",
                    "满意度达到 103% 且实付房费超过锁价。试着满足选房心愿，或改善客房品质。次日 21 点前可贴出最高分留言。"),Gold,120);

        AddInfoCard(L("One direct stay    ·    21:00–21:55", "最多一笔直订    ·    21:00–21:55"),
            L("If the desk is staffed, a friend can take a similar room after all arrivals. From the second night they also accept an old room at its own price. Normal cleaning and wear apply.",
                "有人值班时，朋友会在其他客人入住后找一间同档、品质相近的空房。第二晚起也接受旧房，按实际房型收费。照常磨损、清扫。"),Teal,139);
        if (note.nights > 0)
            AddInfoCard(L("Referrals so far", "累计转介绍"),note.nights + L(" room nights    ·    Paid ", " 间夜    ·    实收房费 ")
                + BookAmount(note.receipts), Teal,71);
    }

    private static string PraiseMessage(RoomNightBill bill)
    {
        switch (bill.main)
        {
            case ReputationCause.PersonalService:
                return L("“You picked just the room I wanted.”", "“那把钥匙，正好是我想住的房。”");
            case ReputationCause.ServiceResponse when bill.serviceScore > 0:
                return L("“You took care of it before I even asked.”", "“我还没开口，你就把事情处理好了。”");
            case ReputationCause.FurnitureAppeal:
                return L("“I wish I could take that room home.”", "“真想把这间房的布置搬回家呀。”");
            case ReputationCause.FacilityComfort:
                return L("“There was always something to do downstairs.”", "“这家店有好多地方值得逛逛。”");
            case ReputationCause.BandVsDelivered:
                return L("“I got more than I expected for the price.”", "“没想到这个价钱能住到这么好的房间。”");
            default:
                return L("“A friend of mine would love it here.”", "“我有个朋友，一定也会喜欢这里。”");
        }
    }

    private void PinGuestNote(int day, int room)
    {
        if (_hudMode != WorldHudMode.MorningReport || _morningPage != MorningPage.Review
            || Sim == null || !Sim.TryPostPraise(day, room)) return;
        FindFirstObjectByType<SaveCoordinator>()?.RequestProgressAutosave();
        _reportReceipt.text = L("Pinned at reception until the end of Day ", "好评已贴在前台，展示至第 ")
            + Sim.Recommendations.LastEvening + L("", " 天打烊");
        ForceAllRefresh();
    }

    private void AddPraiseReview(int day)
    {
        var note = Sim.Recommendations;
        int today = Sim.Clock.CurrentDay;
        bool posted = note.sourceDay == day && day > 0;
        bool waiting = note.WaitingOn(today);
        bool arrived = note.arrivalDay == day && day > 0;
        bool has = Sim.TryReadPraise(day, out var b);
        bool offer = has && Sim.CanPostPraise(day);

        if (has)
        {
            bool large = offer || posted;
            var row = ReportRow("GuestNote", large ? 128 : 66);
            var paper = CreatePanel("Paper",row,large ? Hex("#154B40") : Hex("#E1EDDF"));
            Stretch(paper,1);
            paper.GetComponent<Image>().raycastTarget = false;
            var light = large ? Hex("#FFE1A3") : Teal;
            string title = L("Guestbook    ", "住客好评    ") + b.room + "   ·   "
                + RecoverySegment(b.segment) + "   " + (100f*b.satisfaction).ToString("0.#") + "%";
            BookLine(paper,"PraiseTitle",title,4,26,13,100,15,light,true);
            BookLine(paper,"PraisePaid",BookAmount(b.locked)+" → "+BookAmount(b.paid),
                4,26,235,13,15,light,true,true);
            BookLine(paper,"PraiseQuote",PraiseMessage(b),31,28,12,10,16,large ? BookPaper : BookInk,true);
            if (large)
            {
                string terms = posted
                    ? L("One friend may arrive after 21:00.", "21 点后，朋友等其他客人入住再来。")
                    : L("3 nights on display. Up to 1 new stay.", "展示三晚，最多带来一笔直订。");
                BookLine(paper,"PraiseTerms",terms,64,24,13,122,13,BookPaper);
                BookLine(paper,"PraiseCost",L("Needs a spare room. Normal wear.", "只用空房，照常磨损和清扫。"),
                    89,24,13,122,13,BookPaper);
                if (offer)
                {
                    CreateButton("PostPraise",paper,out var pin,out var text,L("Pin review","好评上墙"),
                        Hex("#F7D18A"), () => PinGuestNote(day,b.room));
                    SetAnchors(pin,Vector2.one,Vector2.one,new Vector2(-116,-114),new Vector2(-10,-65));
                    text.color=BookInk;
                    FitLine(text,12,15);
                }
                else
                    BookLine(paper,"Pinned",L("Up to Day ","展示至第 ")+note.LastEvening+L("", " 天"),
                        66,47,242,15,14,light,true,true);
            }
        }

        if (arrived)
        {
            foreach (var bill in Sim.LastRoomBills)
            {
                if (!bill.fromReview || bill.day != day || bill.room != note.room) continue;
                AddMorningInfo(L("A friend stayed in ", "好评带来直订   ·   ") + bill.room
                    + L("   ·   ", " 房   ·   ") + BookSigned(bill.Net),
                    L("Thanks to the guest in ", "来自 ") + note.sourceRoom
                    + L(". Fee $0. Included in room sales.", " 房的推荐。免佣，已计入房费。")
                    + L("\nAll referrals   ", "\n累计转介绍   ") + note.nights + L(" nights    ", " 晚    ")
                    + BookAmount(note.receipts), Teal, 88);
                break;
            }
        }
        else if (waiting && !posted)
            AddMorningInfo(L("A friend is still interested", "朋友还想来住一晚"),
                L("No spare match last night. They'll also take an old room until Day ", "昨晚未能入住。朋友也愿意住旧房，会等到第 ")
                + note.LastEvening + L(".", " 天打烊。"), Gold,76);
        else if (note.sourceDay > 0 && note.LastEvening == day && note.arrivalDay == 0)
            AddMorningInfo(L("The note came down", "留言已取下"),
                L("No stay in three nights. No charge or penalty.", "三晚没有合适的空房或前台接待机会，没有费用或扣分。"), Gold,68);
    }
}
