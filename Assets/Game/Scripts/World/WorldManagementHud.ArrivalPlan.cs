using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class WorldManagementHud
{
    private RectTransform _readinessHit, _readyList;
    private TextMeshProUGUI _readinessTitle;
    private readonly List<RoomOpening> _openings = new List<RoomOpening>(100);
    private readonly List<RoomOpening> _turnovers = new List<RoomOpening>(100);
    private HotelSim.ArrivalPlan _arrivals;
    private int _readinessKey, _byClose, _byPeak;
    private int _planPage;
    private const int RoomsPerPlan = 5;

    private void BuildReadinessLink()
    {
        var button = CreateButton("ArrivalOutlook", _topPanel, out _readinessHit, out var empty, "",
            Color.clear, OpenReadiness);
        empty.gameObject.SetActive(false);
        button.GetComponent<Outline>().enabled = false;
        _readinessTitle = CreateText("NextOpening", _readinessHit, 14, Teal, TextAlignmentOptions.MidlineRight, true);
        SetAnchors(_readinessTitle.rectTransform, Vector2.up, Vector2.one, new Vector2(3,-28), new Vector2(-6,-1));
        FitLine(_readinessTitle, 10, 14);
    }

    // The header shares its right column with uncollected receipts. Keep
    // collecting a distinct action from opening the read-only work queue.
    private void RefreshReadiness(bool safe)
    {
        if (_readinessHit == null) return;
        ReadOpenings(false);
        SetAnchors(_readinessHit, new Vector2(.49f,1), Vector2.one,
            new Vector2(0,-64), new Vector2(-7, safe ? -48 : -18));
        _readinessTitle.gameObject.SetActive(!safe);
        var next = _openings.Count > 0 ? _openings[0] : default;
        var nextBill = _economySnapshot.Tonight.NextBill;
        _readinessTitle.text = _openings.Count > 0 && next.Known && next.first < SimClock.DayEndMinute
            ? next.room + (next.Today && next.last > next.first
                ? L(" ETA ", " 约 ") + OrderHour(next.first) + "–" + OrderHour(next.last)
                : L(" from ", " 最早 ") + OrderHour(next.first)) + "  ›"
            : _openings.Count > 0 ? L("Check service queue  ›", "查看整备队列  ›")
            : _arrivals.shortOfRooms > 0 ? L("Need a room  ", "缺房待处理 ") + _arrivals.shortOfRooms + "  ›"
            : _arrivals.waiting > 0 ? L("At reception  ", "前台排队 ") + _arrivals.waiting + "  ›"
            : _arrivals.nextMinute >= 0 ? (nextBill.room>0 ? RecoverySegment(nextBill.segment)+"    " :
                L("Desk schedule  ", "到店预报  ")) + OrderHour(_arrivals.nextMinute) + "  ›"
            : L("Today's arrivals  ›", "今日接待情况  ›");
        _todayProgressLabel.text = L("In ", "已接 ") + Sim.ArrivalsCheckedInToday
            + L("  ·  Due ", "  ·  待接 ") + _arrivals.Remaining
            + (_openings.Count > 0 ? L("  ·  Est. +", "  ·  预计再开 ") + _byClose
                : L("  ·  Stays ", "  ·  待结房费 ") + BookAmount(Sim.UnsettledRoomRevenue)) + (safe ? " ›" : "");
    }

    internal static IReadOnlyList<RoomOpening> RoomOpeningsFor(HotelSim sim)
    {
        var hud=ActiveInstance;
        if (hud==null || !hud.isActiveAndEnabled || hud.Sim!=sim) return null;
        hud.ReadOpenings(false);
        return hud._turnovers;
    }

    private void ReadOpenings(bool force)
    {
        if (_sceneDispatcher == null) _sceneDispatcher = FindFirstObjectByType<TaskDispatcher>();
        _arrivals = Sim.ReadArrivalPlan();
        int key = Sim.Clock.CurrentDay;
        unchecked
        {
            void Mix(int n) => key = 31 * key + n;
            Mix(Sim.Clock.CurrentMinute / 4);
            Mix(Sim.ArrivalsCheckedInToday); Mix(Sim.ArrivalsTurnedAwayToday); Mix(Sim.ArrivalsPlannedToday);
            Mix(Sim.DeskQueueLength); Mix(Sim.PendingOverbookings.Count);
            Mix(_sceneDispatcher == null ? -1 : _sceneDispatcher.StaffingKey);
            Mix(Sim.Staff.OnDutyCount); Mix(Sim.ClearRuinsFirst ? 1 : 0); Mix(ServicePriorityRevision);
            for (int i = 0; i < Sim.Rooms.Count; i++)
            {
                var room = Sim.Rooms.Peek(i);
                Mix((int)room.state);
                if (Sim.Clearing.Count > 0 && room.state == RoomSimState.Ruined)
                    Mix(Sim.Clearing.IsClearing(room.number) ? 1 + Sim.Clearing.WorkDoneOn(room.number) : 0);
            }
            Mix(Sim.Clearing.Count);
            foreach (var contract in Sim.Renovations.Active)
                if (contract.Express) Mix(contract.workshopDue);
        }
        if (!force && key == _readinessKey) return;
        _readinessKey = key;
        _openings.Clear();
        _turnovers.Clear();
        _byClose = _byPeak = 0;
        for (int i = 0; i < Sim.Rooms.Count; i++)
        {
            var room = Sim.Rooms.Peek(i);
            var contract = room.state == RoomSimState.Ruined ? Sim.Renovations.JobFor(room.number) : null;
            if (contract?.Express == true)
            {
                int due = contract.workshopDue;
                _openings.Add(new RoomOpening(room.number, due, due));
                if (HotelSim.OpensToday(due)) ++_byClose;
                if (due <= PhaseScheduler.CheckInPeakStart) ++_byPeak;
                // The forecast already reads workshop contracts directly.
                continue;
            }
            bool departure = room.state == RoomSimState.Occupied && !Sim.HasActiveStay(room.number)
                && HotelSimSceneBridge.Instance.CanCheckOutDeparture(room.number);
            if (!departure && !HasTurnoverJob(room.state) && !Sim.Clearing.IsClearing(room.number)) continue;
            if (_sceneDispatcher != null && _sceneDispatcher.TryForecastReady(room.number, out int a, out int b))
            {
                var job = new RoomOpening(room.number, a, b, departure);
                _openings.Add(job);
                if (job.Today) _turnovers.Add(job);
                if (b < SimClock.DayEndMinute) ++_byClose;
                if (b <= PhaseScheduler.CheckInPeakStart) ++_byPeak;
            }
            else _openings.Add(new RoomOpening(room.number, int.MaxValue, int.MaxValue, departure));
        }
        _turnovers.Sort((x, y) => x.last != y.last ? x.last.CompareTo(y.last) : x.room.CompareTo(y.room));
        _openings.Sort((x, y) => x.first != y.first ? x.first.CompareTo(y.first) : x.room.CompareTo(y.room));
    }

    private void HideReadyList()
    {
        if (_readyList == null) return;
        _readyList.gameObject.SetActive(false);
        Destroy(_readyList.gameObject);
        _readyList = null;
    }

    private void OpenReadiness()
    {
        if (!BeginLedger()) return;
        ReadOpenings(true);
        RefreshRoomSummary();
        _planPage = 0;
        PaintReadiness();
    }

    private readonly List<int> _arrivalTimes = new List<int>(12);

    private string ScheduledGuests()
    {
        if (_arrivalTimes.Count == 0) return L("No later arrivals scheduled", "今天没有其他到店安排");
        if (_arrivalTimes.Count <= 5)
        {
            string line = L("Desk schedule", "前台排期");
            foreach (int minute in _arrivalTimes) line += "   " + OrderHour(minute);
            return line;
        }
        int a = 0, b = 0, c = 0, d = 0;
        foreach (int time in _arrivalTimes)
        {
            if (time <= PhaseScheduler.CheckInPeakStart) ++a;
            else if (time <= 18 * 60) ++b;
            else if (time <= 20 * 60) ++c;
            else ++d;
        }
        return L("Due by 16h ", "16点前 ") + a + "    16–18  " + b + "    18–20  " + c + L("    Later ", "    20点后 ") + d;
    }

    private void PaintReadiness()
    {
        HideReadyList();
        _readyList = CreateRect("ArrivalPlan", _ledgerPaper);
        Stretch(_readyList, 0);
        var page = _readyList;
        _arrivals = Sim.ReadArrivalPlan(_arrivalTimes);
        bool greet = Sim.HasPersonalCheckIn();
        int operating = Sim.ServiceableRooms;
        int open = Sim.Rooms.OpenRoomCount;
        int building = Mathf.Max(0, open - operating - _counts[4]);
        LedgerLine(page,"ArrivalTitle", L("Today's arrivals", "今日到店预报"), 22, BookInk, 16, 9, 222, 44);
        CreateButton("OutlookMap",page,out var map,out var caption,L("All rooms  ›","全店房态  ›"),
            Teal, () => { CloseLedger(); OpenHotelBoard(); });
        LedgerBox(map,252,10,141,44);
        FitLine(caption, 12,15);

        var panel = CreatePanel("ArrivalTotals", page, Hex("#1D4D40"));
        LedgerBox(panel,12,63,438,144);
        LedgerLine(panel,"Need",L("Still due  ", "待接待  ") + _arrivals.Remaining + L("     Ready  ", "  组     现在可住  ")
            + _counts[1] + L("     Est. more today  ", "  间     预计再开  ") + _byClose + L("", "  间"),
            18, Hex("#FFDA94"), 13, 5, 413, 30);
        string next = _arrivals.shortOfRooms > 0 ? L("Need a room now  ", "缺房待处理  ") + _arrivals.shortOfRooms
            : _arrivals.waiting > 0 ? L("Waiting at reception  ", "正在排队  ") + _arrivals.waiting
            : greet && _arrivals.nextMinute >= 0 ? OrderHour(_arrivals.nextMinute) + L(" guest can check in now", " 这组可提前办理")
            : _arrivals.nextMinute >= 0 ? L("Next guest around ", "下组预计 ") + OrderHour(_arrivals.nextMinute) + L("", " 到店")
            : L("No more guests expected", "暂无其他客人预计到店");
        LedgerLine(panel,"NextGuest", next + L("   ·   Checked in ", "   ·   已接待 ") + Sim.ArrivalsCheckedInToday
            + L("   ·   Lost ", "  组   ·   流失 ") + Sim.ArrivalsTurnedAwayToday + L("", " 组"),
            15,RevivalPaper,13,35,413,24);
        bool morning = Sim.Clock.CurrentMinute < PhaseScheduler.CheckInPeakStart;
        string compare = morning ? L("By 16:00  ·  New arrivals ", "16:00 前  ·  预计新到 ") + _arrivals.dueByPeak
            + L("   ·   More ready ", " 组   ·   可再备好 ") + _byPeak + L("", " 间")
            : L("Upcoming  ", "尚未到店  ") + _arrivals.upcoming + L("   ·   Waiting ", " 组   ·   正在排队 ") + _arrivals.waiting
            + L("   ·   Need a room ", " 组   ·   缺房 ") + _arrivals.shortOfRooms;
        LedgerLine(panel, "Wave", compare, 15,RevivalPaper,13,60,413,24);
        LedgerLine(panel,"Scheduled",ScheduledGuests(),15,Hex("#FFDA94"),13,85,413,24);
        LedgerLine(panel,"ForecastRule", L("Includes scheduled checkouts and cleaning. Uses the later estimate.",
            "含已排定的退房和清洁，按较晚时刻估算。休息和故障会影响进度。"),12,Hex("#D1E6DA"),13,112,413,24,false);

        LedgerLine(page,"Capacity", L("Open ", "已开放 ") + open + L("   =   Operating ", "   =   可运营 ") + operating
            + L("  +  Faults ", "  +  故障 ") + _counts[4] + L("  +  Refits ", "  +  翻新施工 ") + building,
            16,BookInk,16,214,428,26);
        LedgerLine(page,"Turnover", L("Operating  =  Ready ", "可运营  =  可住 ") + _counts[1]
            + "  +  " + ResidentsSummary() + L("   +   Housekeeping ", "  +  清洁验房 ") + _counts[3],
            14, BookMuted,16,240,428,23,false);

        LedgerLine(page,"OrderRoom",L("Room","房间"),14,Teal,24,274,65,25);
        LedgerLine(page,"OrderPhase",L("Task","整备进度"),14,Teal,97,274,144,25);
        LedgerLine(page,"OrderTime",L("Est. ready","预计可入住"),14,Teal,245,274,174,25);
        int pages = Mathf.Max(1, (_openings.Count + RoomsPerPlan - 1) / RoomsPerPlan);
        int count = Mathf.Min(RoomsPerPlan,_openings.Count - _planPage * RoomsPerPlan);
        for (int i = 0; i < count; ++i)
            AddOpeningRow(_openings[_planPage * RoomsPerPlan + i], 302 + i * 51);
        float y = 302 + count * 51;
        if (count == 0)
        {
            LedgerLine(page,"NoOrders", L("No rooms in service. Tap All rooms to plan work.", "暂无整备工单。可在全店房态选择要修复的客房。"),
                15,BookMuted,20,y,420,46,false);
            y += 51;
        }
        if (pages > 1)
        {
            CreateButton("PreviousOrders",page,out var prev,out _,L("Previous","上一页"),Ink,
                () => { --_planPage; PaintReadiness(); }).interactable = _planPage > 0;
            LedgerBox(prev,12,y,142,43);
            LedgerLine(page,"Sheet",(_planPage+1)+" / "+pages,15,BookInk,164,y,134,43).alignment = TextAlignmentOptions.Center;
            CreateButton("MoreOrders",page,out var more,out _,L("Next","下一页"),Ink,
                () => { ++_planPage; PaintReadiness(); }).interactable = _planPage+1 < pages;
            LedgerBox(more,308,y,142,43);
            y += 51;
        }
        if (_counts[4] > 0)
        {
            string numbers = "";
            int faults = 0;
            for (int i = 0; i < Sim.Rooms.Count && faults < 5; ++i)
            {
                var room = Sim.Rooms.Peek(i);
                if (Bucket(Sim, room) != 4) continue;
                numbers += (faults++ == 0 ? "" : "  ") + room.number;
            }
            CreateButton("ViewFaults",page,out var fault,out var label,L("Faults  ·  ", "故障停卖  ·  ")
                + numbers + (_counts[4] > faults ? " …" : "") + L("   View  ›","   查看  ›"), Walnut,
                () => { CloseLedger(); OpenHotelBoard(); if (_ledgerOpen) PaintBoard(4); });
            LedgerBox(fault,12,y,438,45);
            FitLine(label,12,15);
            y += 53;
        }
        var bill = Sim.PreviewTonight(_turnovers).NextBill;
        if (bill.room>0)
        {
            var sample = CreatePanel("UpcomingStay",page,Hex("#E7ECDC"));
            LedgerBox(sample,12,y,438,120);
            bool vip = bill.segment==GuestSegment.Vip;
            string guest = vip ? L("VIP","贵宾") : RecoverySegment(bill.segment);
            LedgerLine(sample,"UpcomingRoom",guest + L("    ·    Likely room ", "    ·    预计分房 ") + bill.room
                + (vip ? L("    ·    Review counts twice","    ·    双倍评价权重") : ""),
                17,Teal,12,2,414,29);
            LedgerLine(sample,"UpcomingQuality",L("Quality ", "房间品质 ") + (bill.delivered*100).ToString("0.#")+"%"
                + L("   ·   Expects ", "   ·   期望 ") + (bill.QualityExpected*100).ToString("0")+"%"
                + L("   ·   Wait ≈ ", "   ·   预计等候 ")+bill.waitMinutes+L(" min", " 分钟"),14,BookInk,12,31,414,27);
            LedgerLine(sample,"UpcomingNet",L("Rate ", "锁价 ") + BookAmount(bill.locked) + " → " + BookAmount(bill.paid)
                + L("    Fee ", "    佣金 ") + BookAmount(bill.commission) + L("    Net ", "    预计实收 ") + BookAmount(bill.Net),
                16,bill.Adjustment<0 ? Hex("#923D26") : Teal,12,58,414,28);
            bool availableNow = Sim.Rooms.At(bill.room).state==RoomSimState.Ready;
            LedgerLine(sample,"UpcomingRule",!availableNow
                ? L("Still in service. Early check-in uses ready rooms only.", "这间还在整备，提前接待只能选现在可入住的房间。")
                : greet
                ? L("Match their request for a better first night and a tip.", "亲自选房合心意，可提高首晚满意度，另得小费。")
                : L("No key held. The room can change before arrival.", "仅按当前排班和房态试算，到店前仍可能变动。"),
                13,BookMuted,12,87,414,28,false);
            y+=129;
        }
        CreateButton("OutlookDesk",page,out var desk,out var action,greet
            ? L("Choose a key for the next guest", "亲自接待 · 为下一位客人选房") : L("Go to reception", "查看前台"),
            Teal, () => { CloseLedger(); GoBackToDesk(greet); });
        LedgerBox(desk,12,y,438,50);
        FitLine(action,12,16);
        _ledgerPaper.sizeDelta = new Vector2(462,y+64);
        FitLedger();
    }

    private void AddOpeningRow(RoomOpening job, float top)
    {
        int n = job.room;
        CreateButton("Opening" + n,_readyList,out var row,out var label, "",BookPaper,
            () => { CloseLedger(); VisitLetterRoom(n); });
        label.gameObject.SetActive(false);
        LedgerBox(row,12,top,438,45);
        var state = Sim.Rooms.At(n).state;
        bool workshop = Sim.Renovations.JobFor(n)?.Express == true;
        string stage = job.afterDeparture ? L("Checkout + clean", "退房后整备")
            : workshop ? L("Express repair", "加急修旧")
            : Sim.Clearing.IsClearing(n) ? L("Clearing", "清废")
            : state == RoomSimState.AwaitingInspection ? L("Inspection","验房")
            : state == RoomSimState.Cleaning ? L("Cleaning", "清洁中") : L("To clean", "待打扫");
        if (_sceneDispatcher != null && _sceneDispatcher.IsPriority(n)) stage += L(" · Priority"," · 优先");
        string time = workshop ? WorkshopTime(job.first) : !job.Known ? L("Check shifts", "等待人手") : job.Today
            ? OrderHour(job.first) + " – " + OrderHour(job.last)
            : job.first >= SimClock.DayEndMinute ? L("Tomorrow or later","预计要到明天")
            : L("From ", "最早 ") + OrderHour(job.first);
        LedgerLine(row,"Number", n.ToString(),18,BookInk,12,0,65,45);
        LedgerLine(row,"Phase",stage,15,BookMuted,85,0,145,45,false);
        LedgerLine(row,"Window",time,16,job.Today ? Teal : Walnut,233,0,173,45);
        LedgerLine(row,"Visit","›",23,Teal,413,0,21,45);
    }
}
