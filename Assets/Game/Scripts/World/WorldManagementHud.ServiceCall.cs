using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class WorldManagementHud
{
    private RectTransform _callPage;

    private void HideCallPage()
    {
        if (_callPage == null) return;
        _callPage.gameObject.SetActive(false);
        Destroy(_callPage.gameObject);
        _callPage = null;
    }

    private static string CallImpact(DailyEventInteraction.Offer offer)
    {
        var result = new List<string>();
        var effect = offer.effect;
        if (effect.Cash < 0) result.Add(L("Cash now  ","立即支付  ") + BookSigned(effect.Cash));
        else if (effect.Cash > 0) result.Add(L("Revenue at close  ","打烊计营收  ") + BookSigned(effect.Cash));
        else result.Add(L("No cash due","无需付款"));
        if (effect.Prestige != 0)
            result.Add(L("Prestige ","威望 ") + effect.Prestige.ToString("+#;-#"));
        if (effect.StaffMorale != 0)
            result.Add(L("Team morale ","全员士气 ") + effect.StaffMorale.ToString("+#;-#"));
        if (offer.applicant != null)
        {
            var person = offer.applicant;
            if (offer.option.Special == EventSpecial.RaiseRandomStaff)
                result.Add(person.DisplayName + "    " + BookAmount(person.DailyWage) + " → " +
                    BookAmount(person.DailyWage+5) + L("/day","/天"));
            else result.Add(person.DisplayName + L(" morale −10 extra"," 另减 10 士气"));
        }
        if (offer.call.id=="health_inspector" && offer.index==1)
            result.Add(effect.Prestige > 0 ? L("Will pass now","当前可通过") : L("Fix faults and clean first","先排除故障并打扫"));
        string terms=string.Join("   ·   ",result);
        if (offer.HostsWriter) terms+=L("\nUp to 3 ticket buyers for one event today or tomorrow.",
            "\n今明任选一场活动，最多带来 3 位购票者。");
        return terms;
    }

    private static string HeardBy(ServiceDecision d)
    {
        if (d.Count==0) return L("No room bills affected", "没有受影响的在住房");
        string rooms = d.first + (d.Count>1 ? ", " + d.second : "") + (d.Count>2 ? ", " + d.third : "");
        return L("Tonight    /    ", "今晚    /    ") + rooms;
    }

    private static string DecisionBalance(ServiceDecision d)
    {
        if (d.Count==0) return HeardBy(d);
        return L("Rooms after fees  ", "扣佣后房费  ") + BookSigned(d.estimate)
            + L("    ·    Combined  ", "    ·    合计影响  ") + BookSigned(d.NetChange);
    }

    private TMP_Text CallLine(RectTransform card, string name, string text, Color color,
        int size, int top, int height, bool strong=false)
    {
        var t=LedgerLine(card,name,text,size,color,14,top,408,height,strong);
        t.textWrappingMode = TextWrappingModes.Normal;
        return t;
    }

    internal static bool ReadLetter(DailyEventInteraction events)
    {
        var hud = ActiveInstance;
        return hud != null && !SceneCameraInputBlocked && hud.OpenCall(events);
    }

    private bool OpenCall(DailyEventInteraction events)
    {
        if (events == null || !events.HasActiveEvent || !events.Quote(0,out var a)
            || !events.Quote(1,out var b) || !BeginLedger()) return false;
        FocusWorldPoint(events.ActiveEventAnchor);
        DrawCall(events,a,b);
        return true;
    }

    private RectTransform CallPaper(int height, string title)
    {
        HideCallPage();
        RefreshEconomySnapshot();
        RefreshTop();
        RefreshSceneControls();
        _ledgerPaper.sizeDelta = new Vector2(462,height);
        FitLedger();
        var page = _callPage = CreateRect("ServiceCall",_ledgerPaper);
        Stretch(page);
        LedgerLine(page,"CallTitle",title,21,BookInk,16,12,376,41);
        return page;
    }

    private void DrawCall(DailyEventInteraction events,DailyEventInteraction.Offer a,DailyEventInteraction.Offer b)
    {
        bool compare=a.HostsWriter && Sim.CanHostEvent && Sim.CanHostWriter;
        bool service = a.decision.day>0 || b.decision.day>0;
        int extra=service ? 39 : 0;
        int shift=compare ? 146 : service ? 73 : 0;
        var page=CallPaper(601+shift+2*extra,GameText.T(events.ActiveEventTitle));
        var panel=CreatePanel("Letter",page,BookInk);
        LedgerBox(panel,13,65,436,126);
        int floor=1+FloorMath.FloorIndexForY(events.ActiveEventAnchor.y);
        string where=a.call.room>0 ? L("Room ","房间 ")+a.call.room : floor+"F";
        CallLine(panel,"Deadline",where+L("    ·    Paused until you leave    ·    Due ",
            "    ·    已暂停    ·    截至 ")+EventTime(a.call.Deadline),Hex("#FFDB91"),15,8,31,true);
        CallLine(panel,"Question",GameText.T(events.ActiveEventBlurb),BookPaper,19,41,76);
        LedgerLine(page,"Funds",L("Available cash  ","手头现金  ")+BookAmount(Sim.Cash),16,BookInk,17,197,424,32);
        if (service)
        {
            var decision = a.decision.Count>0 ? a.decision : b.decision;
            var audience = CreatePanel("GuestImpact",page,Hex("#E1ECE2"));
            LedgerBox(audience,13,236,436,65);
            CallLine(audience,"Rooms",HeardBy(decision),Teal,17,2,29,true);
            string explanation = a.call.room>0 ? L("Only the guest in this room.", "仅影响事发房间的客人。")
                : L("Up to 3 recent arrivals. Estimates include any fees.", "影响最近入住的至多 3 间房，按当前房费试算。");
            CallLine(audience,"How",explanation,BookInk,14,31,31);
        }
        void Action(DailyEventInteraction.Offer quote,int y,Color tint)
        {
            var card=CreatePanel("Choice"+quote.index,page,Hex("#F1E4CA"));
            LedgerBox(card,13,y,436,135+extra);
            bool affordable=Sim.Cash >= -quote.effect.Cash || quote.effect.Cash >= 0;
            CallLine(card,"Cost",CallImpact(quote),BookInk,16,3,64);
            string label=GameText.T(quote.option.Label);
            if (!affordable) label+=L("    ·    Not enough cash","    ·    现金不足");
            if (quote.HostsWriter && !Sim.CanHostWriter)
            {
                label=L("A feature is already booked","已经安排了宣传");
                affordable=false;
            }
            var button=CreateButton("CallOption"+quote.index,card,out var line,out var text,label,tint,() =>
            {
                if (!_ledgerOpen || page!=_callPage) return;
                int cash=Sim.Cash, morale=quote.applicant?.Morale??0, wage=quote.applicant?.DailyWage??0;
                int prestige=ManagerReputation.Prestige, misc=Sim.MiscIncomeToday;
                if (events==null || !events.Respond(quote))
                {
                    CloseLedger();
                    ShowToast(L("Situation changed. Review the call.","情况有变化，请重新查看。"));
                    return;
                }
                CallReceipt(quote,cash,prestige,misc,wage,morale);
            });
            button.interactable=affordable;
            FitLine(text,13,18);
            if (service)
                CallLine(card,"GuestNet",DecisionBalance(quote.decision),
                    quote.decision.NetChange<0 ? Hex("#963D22") : Teal,16,64,40,true);
            LedgerBox(line,9,70+extra,418,55);
        }
        if (compare)
        {
            var regular=Sim.BestProgram(false);
            var advertised=Sim.BestProgram(true);
            var box=CreatePanel("CurrentOffers",page,Hex("#E1ECE2"));
            LedgerBox(box,13,236,436,136);
            string Program(HouseEventQuote q) => VenueName(q.venue)
                +(q.premium ? L(" premium","贵宾票") : L(" standard","普通票"));
            CallLine(box,"Today",L("Best now by ticket sales less costs", "按当前客源，各方案净额最高的场次"),Teal,16,6,28,true);
            CallLine(box,"Regular",L("No feature   ","照常接待   ")+Program(regular)+"    "+BookSigned(regular.Margin),BookInk,16,33,30);
            CallLine(box,"Advertised",L("Feature   ","宣传   ")+Program(advertised)+"    "+BookSigned(advertised.Margin)
                +" − $50 = "+BookSigned(advertised.Margin-HotelSim.FeatureCost),BookInk,15,57,40,true);
            CallLine(box,"Later",L("You can hold the readers for tomorrow's show.", "今天也能正常办活动，把推荐留到明天。"),Teal,15,95,34);
        }
        Action(a,236+shift,Teal);
        Action(b,381+shift+extra,Ink);
        CreateButton("CallLater",page,out var later,out _,L("Decide later","稍后处理"),Walnut,CloseLedger);
        LedgerBox(later,13,531+shift+2*extra,436,54);
    }

    private void CallReceipt(DailyEventInteraction.Offer quote,int cash,int prestige,int misc,int wage,int morale)
    {
        bool writer=quote.HostsWriter;
        bool plan=writer && Sim.CanHostEvent;
        int extra=quote.decision.Count>0 ? 70 : 0;
        var page=CallPaper(writer ? 585 : 468+extra,L("Service report","事件回执"));
        var letter=CreatePanel("Letter",page,BookInk);
        LedgerBox(letter,13,65,436,152);
        CallLine(letter,"Decision",GameText.T(quote.option.Label),Hex("#FFDB91"),17,8,38,true);
        CallLine(letter,"Reply",GameText.T(quote.story),BookPaper,18,45,99);
        var result=CreatePanel("Actual",page,Hex("#F1E4CA"));
        LedgerBox(result,13,230,436,writer ? 196 : 150+extra);
        CallLine(result,"Cash",L("Cash  ","现金  ")+ BookAmount(cash) + " → " + BookAmount(Sim.Cash)
            + L("    ·    Prestige  ","    ·    威望  ")+prestige+" → "+ManagerReputation.Prestige,BookInk,17,5,43,true);
        var lines=new List<string>();
        if (Sim.MiscIncomeToday != misc)
            lines.Add(L("Revenue at close  ","打烊计入营收  ")+BookSigned(Sim.MiscIncomeToday-misc));
        if (quote.applicant != null)
        {
            var who=quote.applicant;
            lines.Add(who.DisplayName+L("    ·    Daily pay  ","    ·    日薪  ")+BookAmount(wage)+" → "+BookAmount(who.DailyWage)
                +L("    ·    Morale  ","    ·    士气  ")+morale+" → "+who.Morale);
        }
        else if (quote.effect.StaffMorale != 0)
            lines.Add(L("Team morale ","全员士气 ")+quote.effect.StaffMorale.ToString("+#;-#")+L("  (0–100)","（范围 0–100）"));
        if (quote.decision.Count>0)
        {
            lines.Add(HeardBy(quote.decision));
            lines.Add(DecisionBalance(quote.decision));
        }
        lines.Add(L("Forecast profit  ","今晚预计利润  ")+BookSigned(_economySnapshot.ExpectedDailyNet));
        if (writer)
            lines.Add(L("Up to 3 readers can fill empty seats at one event today or tomorrow. The $50 was paid separately.",
                "今明任选一场活动，最多 3 名读者购买余票。已从现金付过 $50，单独记账。"));
        CallLine(result,"Impact",string.Join("\n",lines),BookInk,16,47,writer ? 140 : 94+extra);
        if (plan)
        {
            CreateButton("PlanForReaders",page,out var next,out _,L("Compare ticket sales","对比售票方案"),Gold,() =>
            {
                if (!_ledgerOpen || page!=_callPage) return;
                CloseLedger();
                OpenHouseProgram();
            });
            LedgerBox(next,13,441,436,56);
        }
        else if (writer)
            LedgerLine(page,"NextShow",L("Plan tomorrow's event after opening.","明天开门后再安排活动。"),16,Teal,18,447,420,42);
        CreateButton("CallDone",page,out var done,out _,L("Back to hotel","返回经营"),Teal,CloseLedger);
        LedgerBox(done,13,writer ? 512 : 395+extra,436,56);
    }
}
