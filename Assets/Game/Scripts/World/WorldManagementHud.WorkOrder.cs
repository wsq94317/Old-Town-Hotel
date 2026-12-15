using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class WorldManagementHud
{
    private int _workOrderRoom;
    private TextMeshProUGUI _orderStatus, _orderHint, _orderClock;
    private RectTransform _orderFill;
    private TextMeshProUGUI _orderForecast, _orderReturn;

    private void GoBackToDesk(bool greet)
    {
        if (_drawerOpen) SetDrawerOpen(false);
        FocusReception();
        if (greet && Sim.HasPersonalCheckIn()) OpenKeyService();
    }

    private static bool HasTurnoverJob(RoomSimState state) => state == RoomSimState.Dirty
        || state == RoomSimState.Cleaning || state == RoomSimState.AwaitingInspection;

    private void ShowServiceOrder(int number)
    {
        if (!Sim.Rooms.Contains(number)) return;
        if (RoomSelection.Selected != number) SelectRoom(number);
        _leadWithRates = false;
        _workReview = null;
        OpenRoomDesk(true);
    }

    private string DispatchKey(int number)
    {
        int onDuty = 0, busy = 0;
        bool arriving = false;
        var staff = Sim.Rooms.At(number).state == RoomSimState.AwaitingInspection
            ? StaffRole.Inspector : StaffRole.Housekeeper;
        _sceneDispatcher?.ReadCoverage(staff, out onDuty, out busy, out arriving);
        var agent = _sceneDispatcher?.StaffAtRoom(number);
        return "|" + _speed + "|" + onDuty + "|" + busy + "|" + arriving + "|" + Sim.HasPersonalCheckIn()
            + "|" + Sim.ClearRuinsFirst + "|" + agent?.State + "|" + Sim.Rooms.DirtyBacklog
            + "|" + Sim.Clock.CurrentMinute / 10;
    }

    // A trip is credited only by the simulation when the worker finishes.
    // Show the current trip separately so a moving bar never implies saved work.
    private string DispatchHeadline(int number, out float progress, out string detail)
    {
        var room = Sim.Rooms.At(number);
        bool debris = Sim.Clearing.IsClearing(number);
        bool inspect = room.state == RoomSimState.AwaitingInspection;
        var actor = _sceneDispatcher?.StaffAtRoom(number);
        int completed = debris ? JunkClearingModel.VisitsForOneRoom -
            JunkClearingModel.VisitsRemaining(Sim.Clearing.WorkDoneOn(number)) : 0;
        string trips = debris ? "  ·  " + completed + "/" + JunkClearingModel.VisitsForOneRoom + L(" trips", " 趟") : "";
        progress = debris ? Sim.Clearing.ProgressOf(number) : 0;
        bool priority = _sceneDispatcher != null && _sceneDispatcher.IsPriority(number);
        string task = debris ? L("Clearing", "清废") : inspect ? L("Inspection", "验房") : L("Cleaning", "清洁");
        string queued = (priority ? L("Priority", "优先队列") : L("Queued", "已排队")) + trips;
        if (!debris && (room.state == RoomSimState.Ready || room.state == RoomSimState.Occupied))
        {
            progress = 1;
            detail = room.state == RoomSimState.Occupied ? L("Already in use.", "已有客人入住。")
                : L("Ready for a new booking.", "已验房，可接新订单。");
            return L("Reopened", "已恢复营业");
        }
        if (!debris && room.state == RoomSimState.Blocked)
        {
            detail = L("Review the fault before reopening.", "查看故障，修复后再安排清洁。");
            return L("Repairs needed", "待维修");
        }
        string retained = "";
        if (!debris && (actor==null || actor.State!=StaffAgent.AgentState.Working))
        {
            progress = _sceneDispatcher?.PendingServiceProgress(number) ?? 0f;
            int percent = Mathf.FloorToInt(progress*100f);
            if (percent>0)
                retained="  ·  "+task+L(" kept ","已完成 ")+percent+"%";
        }
        if (actor != null)
        {
            if (actor.State == StaffAgent.AgentState.Working)
            {
                int percent = Mathf.FloorToInt(100 * actor.WorkProgress);
                progress += actor.WorkProgress * (debris
                    ? (float)JunkClearingModel.WorkUnitsPerVisit / JunkClearingModel.WorkUnitsPerRoom : 1f);
                detail = actor.HasDelayMark ? L("Taking longer than normal. Check your team.", "进度偏慢，可以查看员工状态。")
                    : debris ? L("Each completed trip counts toward the room.", "本趟搬完后计入已清进度。")
                    : inspect ? L("Checking the room before opening.", "验房完成即可接待新客。")
                    : L("Inspection follows cleaning.", "清洁完成后交给验房员。");
                return task + (debris ? L("  ·  trip ", "  ·  第 ") + (completed+1) + "/" +
                    JunkClearingModel.VisitsForOneRoom + L("", " 趟") : "") + "  ·  " + percent + "%";
            }
            detail = (inspect ? L("Inspector heading to ", "验房员正赶往 ") : L("Housekeeper heading to ", "保洁正赶往 "))
                + number + L(".", " 房。");
            return L("On the way", "员工在路上") + trips + retained;
        }
        var role = inspect ? StaffRole.Inspector : StaffRole.Housekeeper;
        int onDuty = 0, busy = 0;
        bool arriving = false;
        _sceneDispatcher?.ReadCoverage(role, out onDuty, out busy, out arriving);
        string team = inspect ? L("Inspector", "验房员") : L("Housekeeping", "保洁");
        if (onDuty == 0)
            detail = team + (arriving ? L(" on the way to work.", "正在到岗。") : L(" off duty. Review shifts.", "暂未到岗，可查看排班。"));
        else if (busy > 0)
            detail = team + L(" busy in ", "正在处理 ") + busy + L(". Current work continues.", " 房，等手头工作结束。");
        else if (priority) detail = L("Next available worker takes priority orders.", "员工空闲后优先处理已标记的房间。");
        else if (debris && !Sim.ClearRuinsFirst && Sim.Rooms.DirtyBacklog > 0)
            detail = L("Checkouts go first. Waiting to clean: ", "退房周转优先，尚有 ") + Sim.Rooms.DirtyBacklog + L("", " 间待打扫。");
        else detail = L("Waiting for the next available worker.", "已登记，等下一位空闲员工接单。");
        return queued + retained;
    }

    private void BuildOpeningOrder(RoomRecord room)
    {
        int number = room.number;
        bool debris = Sim.Clearing.IsClearing(number);
        bool finished = room.state == RoomSimState.Ready || room.state == RoomSimState.Occupied;
        bool service = debris || HasTurnoverJob(room.state);
        int phase = debris ? 0 : finished ? 3 : room.state == RoomSimState.AwaitingInspection ? 2 : 1;
        var card = CreatePanel("ReopeningStatus", _drawerContent, BookInk);
        card.gameObject.AddComponent<LayoutElement>().preferredHeight = 245;
        _orderStatus = BookLine(card, "DispatchStatus", "", 9, 32, 14, 14, 19, Hex("#FFD188"), true);
        _orderHint = BookLine(card, "DispatchHint", "", 43, 24, 14, 14, 14, RevivalPaper);
        var track = CreatePanel("TaskTrack", card, Hex("#42685B"));
        SetAnchors(track, Vector2.up, Vector2.one, new Vector2(14,-85),new Vector2(-14,-75));
        _orderFill = CreatePanel("TaskProgress", track, Hex("#EBC06D"));
        Stretch(_orderFill);
        string start = debris ? L("Clear", "清废") : L("Queue", "登记");
        string[] steps = {start,L("Clean","清洁"),L("Inspect","验房"),L("Open","可入住")};
        for (int i = 0; i < 4; ++i)
        {
            var state = CreatePanel("Phase"+i, card, i == phase ? RevivalPaper : i < phase ? Teal : Hex("#34574C"));
            SetAnchors(state, new Vector2(.03f+i*.235f,1),new Vector2(.03f+(i+1)*.235f,1),
                new Vector2(1,-133), new Vector2(-1,-99));
            var label = CreateText("Step", state, 14, i == phase ? BookInk : RevivalPaper, TextAlignmentOptions.Center, true);
            Stretch(label.rectTransform, 2);
            FitLine(label, 10, 14);
            label.text = (i < phase ? L("Done  ", "已") : "") + steps[i];
        }
        _orderForecast = BookLine(card, "ReadyWindow", "", 141, 31, 14, 14, 17, Hex("#FFD188"), true);
        _orderReturn = BookLine(card, "ReturnWindow", "", 175, 26, 14, 14, 14, RevivalPaper);
        _orderClock = BookLine(card, "OrderTime", "", 204, 29, 14, 14, 13, Hex("#DCEDE0"));
        RefreshOpeningOrder();
        if (service)
        {
            bool priority = _sceneDispatcher != null && _sceneDispatcher.IsPriority(number);
            AddPlanButton(priority ? L("Release priority", "恢复普通顺序") : L("Prioritize room ", "优先处理 ") + number + L("", " 房"),
                priority ? L("Already ahead of normal jobs. Tap to release.", "优先于排班页的常规任务。点此取消优先，不打断本趟工作。")
                    : L("After current jobs. Other rooms may wait.", "不打断正在进行的任务。其他退房客房可能多等一会。"),
                () => ChangeOrderPriority(number, priority), priority ? Walnut : Teal, true, true);
        }
        if (debris && Sim.CanRecoverKeepsake(number))
            AddPlanButton(L("Find a keepsake  ·  save one trip", "找回旧物  ·  抵 1 趟清废"),
                L("Free. No supplies used. Find one exhibit a day for a permanent tip bonus.",
                    "清废不耗材料。每天找一件，永久增加接待小费。"),
                () => BeginSearch(number), GoldDark, true, true);
        else if (debris)
            AddInfoCard(L("Free clearing  ·  No supplies used", "免费清废  ·  不消耗材料"),
                L("Keep your supplies for future renovations. The team will clean and inspect this room automatically.",
                    "材料留给以后翻新。保洁清完后会自动打扫，再交给验房员。"), Gold, 75);
        if (finished)
            AddInfoCard(L("Opening estimate", "重新接客后的收入试算"),
                ReopeningEstimate(room.tier, 0) + L("\nNo room charges while empty.", "\n空置不产生房费。"), Teal, 84);
        bool greet = Sim.HasPersonalCheckIn();
        AddActionButton(greet ? L("Welcome a guest", "先去接待") : L("See room ", "回到 ") + number + L("", " 房"),
            () => { if (greet) GoBackToDesk(true); else VisitLetterRoom(number); }, Teal, true);
        if (service) AddActionButton(L("Team and shifts", "查看人员与排班"), ShowRota, Ink, true);
        if (debris) AddActionButton(L("Cancel clearing…", "取消清理…"),
            () => ReviewWork(new WorkQuote { room = number, cancel = true }), Ink, true);
    }

    private void RefreshOpeningOrder()
    {
        if (_orderStatus == null || _workOrderRoom < 1 || !Sim.Rooms.Contains(_workOrderRoom)) return;
        _orderStatus.text = DispatchHeadline(_workOrderRoom, out float progress, out string hint);
        _orderHint.text = hint;
        _orderFill.anchorMax = new Vector2(Mathf.Clamp01(progress), 1f);
        var state = Sim.Rooms.At(_workOrderRoom).state;
        _orderForecast.text = OpeningWindow(_workOrderRoom, state);
        _orderReturn.text = ReturnWindow(_workOrderRoom);
        _orderClock.text = Sim.Clock.TimeFormatted + (state == RoomSimState.Ready || state == RoomSimState.Occupied
            ? L("   ·   Order complete", "   ·   工单已完成")
            : _speed == 0
            ? L("   ·   Paused. Resume in the hotel to continue.", "   ·   营业暂停，回到实景点「继续」才会推进。")
            : L("   ·   Live. You can leave this page.", "   ·   实时更新，可以离开去做别的事。"));
    }

    private static string OrderHour(int minute) => (minute / 60).ToString("00") + ":" + (minute % 60).ToString("00");

    private string OpeningWindow(int number, RoomSimState state)
    {
        if (state == RoomSimState.Ready) return L("Ready now", "现在即可入住");
        if (state == RoomSimState.Occupied) return L("In use", "客人已入住");
        if (state == RoomSimState.Blocked) return L("Repair first", "完成维修后再估时");
        bool urgent = _sceneDispatcher != null && _sceneDispatcher.IsPriority(number);
        string rank = urgent ? L("Priority  ·  ", "优先  ·  ") : "";
        if (_sceneDispatcher == null || !_sceneDispatcher.TryForecastReady(number, out int start, out int end))
            return rank + L("Check shifts for an estimate", "等待人手到岗，暂时无法估时");
        if (start >= SimClock.DayEndMinute)
            return rank + L("Likely to continue tomorrow", "预计今日来不及，明天接着做");
        if (end >= SimClock.DayEndMinute)
            return rank + L("From ", "预计最早 ") + OrderHour(start) + L(" · may run into tomorrow", "，可能顺延至明天");
        return rank + L("Est. ready ", "预计可住 ") + OrderHour(start) + " – " + OrderHour(end);
    }

    private string ReturnWindow(int number)
    {
        var p = Sim.Postcard;
        if (p.visitDay > 0 && p.targetRoom == number) return LetterHint();
        if (!p.invited || p.targetRoom != number)
            return L("Estimates change with breaks and new orders.", "路程、休息和新工单会影响预计时间。");
        if (p.firstDay == 0)
            return L("Ms Lin  ·  first stay required", "林女士回访  ·  要先办理初住");
        int earliest = p.departedOn > 0 ? p.departedOn + 1 : Sim.Clock.CurrentDay + 1;
        if (p.departedOn == 0 && Sim.TryGetActiveStay(p.firstRoom, out var stay))
            earliest = Sim.Clock.CurrentDay + Mathf.Max(1, stay.nightsLeft);
        int today = Sim.Clock.CurrentDay;
        if (Sim.Clock.CurrentMinute >= 21 * 60) ++today;
        int day = Mathf.Max(earliest, today);
        return L("Ms Lin  ·  day ", "回访  ·  第 ") + day + L("  10–21 if free", " 天 10–21 点有余房才接待")
            + (p.signature ? L("  ·  design 8+", "  ·  设计需达 8 分") : "");
    }

    private void ChangeOrderPriority(int number, bool already)
    {
        if (RoomSelection.Selected != number || _sceneDispatcher == null || !Sim.Rooms.Contains(number)) return;
        if (!already)
        {
            PrioritizeRoomService(number);
            return;
        }
        _sceneDispatcher.RemovePriority(number);
        ShowToast(L("Restored normal service order.", "已恢复普通顺序。"));
        FindFirstObjectByType<SaveCoordinator>()?.RequestProgressAutosave();
        ForceAllRefresh();
    }
}
