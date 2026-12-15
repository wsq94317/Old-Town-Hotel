using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using Order = HotelSim.FloorOrder;

public sealed partial class WorldManagementHud
{
    private int _batchFloor = 1, _batchSize = 2, _restoreBatchSize;
    private RenovationPlanKind _batchPlan;
    private Order _floorReview, _floorReceipt;
    private bool _paidRestore, _faultsOnly;

    private void ResetFloorOrder()
    {
        _floorReview = _floorReceipt = null;
        _paidRestore = _faultsOnly = _batchRelist = false;
        _restoreBatchSize = 0;
        _batchSize = 2;
        _batchPlan = RenovationPlanKind.Economy;
        _batchFloor = _roomFloor;
    }

    private void OpenExpansion(int floor)
    {
        ResetReview();
        _tab = DeskTab.Rooms;
        _roomPage = 2;
        _roomFloor = Mathf.Clamp(floor, 1, HotelFloorPlan.GuestFloors);
        SetDrawerOpen(true);
    }

    private static string NumberOfRooms(int n) =>
        n + L(n == 1 ? " room" : " rooms", " 间");

    private static string RoomRanges(IList<int> rooms)
    {
        var text = new StringBuilder();
        for (int i = 0; i < rooms.Count; i++)
        {
            if (i > 0) text.Append(", ");
            int first = rooms[i];
            text.Append(first);
            while (i+1 < rooms.Count && rooms[i+1] == rooms[i]+1) i++;
            if (rooms[i] != first) text.Append("–").Append(rooms[i]);
        }
        return text.ToString();
    }

    private void BatchButton(string id, string title, Action action, Color tone, bool enabled = true)
    {
        AddActionButton(title, action, tone, enabled);
        _drawerContent.GetChild(_drawerContent.childCount-1).name = id;
    }

    private void BatchChoice(Transform row, string id, string title, Action action, bool active = false, bool enabled = true)
    {
        AddEmployeeAction(row, title, () => { action(); ForceDrawerRefresh(); }, active ? Teal : Paper, enabled);
        row.GetChild(row.childCount-1).name = id;
    }

    private void FloorSelection(bool restore)
    {
        if (HotelFloorPlan.GuestFloors == 1) return;
        var floors = CreateEmployeeActionRow();
        for (int i = 1; i <= HotelFloorPlan.GuestFloors; i++)
        {
            int f = i;
            BatchChoice(floors, "BatchFloor" + (f+1), (f+1) + "F", () =>
            {
                if (restore) { _roomFloor = f; _restoreBatchSize = 0; _roomListPage = 0; }
                else _batchFloor = f;
            }, (restore ? _roomFloor : _batchFloor) == f);
        }
    }

    private void SelectVolume(Order order)
    {
        bool restore = !order.renovation.HasValue;
        int count = order.numbers.Count;
        void Select(int n)
        {
            if (restore) _restoreBatchSize = n;
            else _batchSize = n;
        }
        var row = CreateEmployeeActionRow();
        int gap = restore ? Mathf.Min(Sim.ExpansionGap, order.eligible) : 0;
        BatchChoice(row, "BatchOne", L("One","只选 1 间"), () => Select(1), count == 1);
        BatchChoice(row, "BatchLess", "− 1", () => Select(count-1), false, count > 1);
        if (gap > 1 && gap < order.eligible)
            BatchChoice(row, "BatchGap", L("Goal ","补齐 ") + gap, () => Select(gap), count == gap);
        BatchChoice(row, "BatchMore", "+ 1", () => Select(count+1), false, count < order.eligible);
        BatchChoice(row, "BatchAll", L("All ","全部 ") + order.eligible,
            () => Select(order.eligible), count == order.eligible && count > 1);
    }

    private string ExpansionSummary(int count)
    {
        int open = Sim.ServiceableRooms, queued = Sim.PendingOpenings;
        int future = open + queued + count;
        bool chapter = Sim.Journey.Stage >= 5 && !Sim.AllChaptersDone && !Sim.CanClaimChapter && !Sim.ExpansionSafeClaimed;
        string target = chapter ? "/" + Sim.NextWingSize : "";
        string title = L("Operating ", "可运营 ") + open + L("   +   Jobs ", "   +   已派 ") + queued;
        if (count > 0) title += L("   +   New ", "   +   本批 ") + count;
        return title + "   →   " + future + target;
    }

    private void BuildReclaimBatch()
    {
        if (ShowBatchDecision()) return;
        FloorSelection(true);
        int gap = Sim.ExpansionGap;
        if (_restoreBatchSize == 0 && gap == 0 && Sim.PendingOpenings > 0)
        {
            ShowPendingPlan();
            return;
        }
        int count = _restoreBatchSize > 0 ? _restoreBatchSize : gap > 0 ? Mathf.Min(8,gap) : 1;
        var order = Sim.PlanRestoration(_roomFloor, count);
        int n = order.numbers.Count;
        if (n == 0)
        {
            AddInfoCard(ExpansionSummary(0), L("No unassigned ruins on this floor.", "本层已没有未安排的破败房。"), Teal, 68);
            return;
        }
        SelectVolume(order);
        AddSection(L("Selected  ", "已选 ") + NumberOfRooms(n) + "    ·    " + (_roomFloor+1) + "F",
            RoomRanges(order.numbers));
        string status = gap > n ? L("Still need ", "完成后还差 ") + NumberOfRooms(gap-n) + L(".", "。")
            : gap > 0 && n == gap ? L("Enough when complete.", "全部完工可达标，日结验收。")
            : gap > 0 ? L("Above target by ", "比目标多派 ") + NumberOfRooms(n-gap) + L(".", "。")
            : Sim.Journey.Stage >= 5 && !Sim.AllChaptersDone ? L("No extra rooms required.", "当前目标无需再派新房。")
            : _paidRestore ? L("Operating count after handover.", "按完工后可运营的房间估算。")
            : L("After clearing, clean and inspect to sell.", "清废完成计入运营，清洁验房后可售。");
        AddInfoCard(ExpansionSummary(n), status + L(" If other rooms stay open.", " 假设其他房态不变。"), Teal, 76);
        var options = CreateEmployeeActionRow();
        BatchChoice(options,"ChooseFree",L("Staff · free","保洁免费清废"),()=> _paidRestore=false,!_paidRestore);
        BatchChoice(options,"ChoosePaid",L("Compare quotes","比较付费复原"),()=> _paidRestore=true,_paidRestore);
        if (_paidRestore)
        {
            foreach (ReclaimPlanKind kind in Enum.GetValues(typeof(ReclaimPlanKind)))
            {
                var paid = Sim.PlanRestoration(_roomFloor, n, kind);
                var plan = Sim.RestorationTerms(kind);
                string result = paid.workshopDue > 0 ? L("Clean & inspected", "含清洁验收")
                    : plan.keepsOldFurniture ? L("Repair old furniture","修好旧家具")
                    : plan.fitsOptionalSlots ? L("Full set","换全套家具") : L("New bed and bath","更换床和卫浴");
                ShowBatchQuote(paid, paid.workshopDue > 0 ? L("Express repair", "加急修旧") : ReclaimName(kind), result);
            }
            return;
        }
        AddInfoCard(NumberOfRooms(n) + " × " + JunkClearingModel.VisitsForOneRoom
            + L(" trips = ", " 趟 = ") + order.visits + L(" trips", " 趟清废"),
            (Sim.ClearRuinsFirst ? L("Clearing takes priority.", "目前优先清废。")
                : L("Checkouts first.", "目前优先打扫退房。"))
            + L(" May take several shifts.", " 可能跨天完成。")
            + "\n" + L("Keeps old furniture. Cleaning and inspection still needed. No materials.",
                "保留旧家具，不花材料。清洁验房后按原档出售。"), Gold, 90);
        DispatchComparison(order.numbers, 0);
        BatchButton("AssignBatch", L("Assign ", "免费派工  ·  ") + NumberOfRooms(n) + "  ·  $0",
            () =>
            {
                if (n <= 8) { PlaceOrder(order); return; }
                _floorReview = order;
                _drawerScrollReset = true;
                ForceDrawerRefresh();
            }, Teal);
    }

    private void ShowPendingPlan()
    {
        var jobs = new List<int>();
        int visits = 0, first = 0;
        for (int i = 0; i < Sim.Rooms.Count; i++)
        {
            var room = Sim.Rooms.Peek(i);
            int n = room.number;
            if (room.floor != _roomFloor || Bucket(Sim,room) != 6) continue;
            jobs.Add(n);
            if (!Sim.Clearing.IsClearing(n)) continue;
            visits += JunkClearingModel.VisitsRemaining(Sim.Clearing.WorkDoneOn(n));
            if (first == 0) first = n;
        }
        jobs.Sort();
        AddInfoCard(ExpansionSummary(0), L("All floors. Counts assume all work finishes and no new faults.",
            "全店合计。按已派任务全部完成、无新增故障估算。"), Teal, 76);
        AddSection((_roomFloor+1) + L("F   ·   Jobs ", "F   ·   已派 ") + jobs.Count +
            L("   ·   Trips left ", " 间   ·   清废还需 ") + visits + L("", " 趟"),
            jobs.Count > 0 ? RoomRanges(jobs) : L("No jobs on this floor.", "本层暂无工程。"));
        if (first > 0)
            AddInfoCard(first + L("  ·  Opening estimate"," 房  ·  可售时间参考"),
                OpeningWindow(first, Sim.Rooms.At(first).state) + "\n" +
                L("Other rooms may need more shifts.", "仅此房。其他房间可能需要多个班次。"), Gold, 86);
        if (jobs.Count > 0)
            BatchButton("ViewFloorJobs", L("View all jobs on this floor", "查看本层每间房的进度"), () =>
            {
                _roomFilter = 2;
                _roomTypeFilter = -1;
                ChangePage(_roomFloor-1);
            }, Teal);
        BatchButton("ExtraRooms", L("Choose extra rooms", "另外加派房间"), () =>
        {
            _restoreBatchSize = 1;
            ForceDrawerRefresh();
        }, Ink);
    }

    private void BuildBatchRenovation()
    {
        if (ShowBatchDecision()) return;
        FloorSelection(false);
        if (!_reviewBatch)
        {
            var mode = CreateEmployeeActionRow();
            BatchChoice(mode,"FaultsFirst",L("Faults first","故障优先"),()=>_faultsOnly=false,!_faultsOnly);
            BatchChoice(mode,"OnlyFaults",L("Only faults","只选故障房"),()=>_faultsOnly=true,_faultsOnly);
        }
        var plans = CreateEmployeeActionRow();
        foreach (RenovationPlanKind kind in Enum.GetValues(typeof(RenovationPlanKind)))
        {
            var option = kind;
            BatchChoice(plans,"Batch"+kind,RenovationName(kind),()=>_batchPlan=option,_batchPlan==kind);
        }
        bool faults = _reviewBatch || _faultsOnly;
        var order = Sim.PlanRenovation(_batchFloor, _batchSize, _batchPlan, faults);
        int n = order.numbers.Count;
        if (n == 0)
        {
            AddInfoCard(faults ? L("No eligible fault", "本层没有适合该方案的故障房")
                : L("No eligible rooms", "本层暂无适合该方案的客房"),
                L("Try another plan or floor. Occupied rooms, sites and cleaning are excluded.",
                    "可换楼层或方案。跳过在住、施工、正在打扫和不能再提升的房间。"), Gold, 84);
            return;
        }
        SelectVolume(order);
        AddSection(L("Selected ", "已选 ") + NumberOfRooms(n) + L("   ·   Faults ", "   ·   故障 ") + (n-order.operating)
            + L("   ·   In service ", "   ·   可运营 ") + order.operating, RoomRanges(order.numbers));
        AddInfoCard(L("When work begins  ·  Ready ", "开工后  ·  现在可住 ") + Sim.Rooms.SellableCount
            + " → " + (Sim.Rooms.SellableCount-order.ready), BatchRisk(order)
            + "\n" + L("On completion, refitted rooms in service +", "交付后翻新在营净增 ") + order.newRefits
            + L(". Review rates before payment.", " 间，付款前核对挂牌。"), order.risk > 0 || order.ready > 0 ? Coral : Teal, 86);
        ShowBatchQuote(order, RenovationName(_batchPlan), L("Batch quote", "装修报价"));
    }

    private static string BatchRisk(Order q) => L("New risk ", "新增缺房风险 ") + q.risk
        + L(q.risk == 1 ? " booked night. Bookings stay." : " booked nights. Bookings stay.", " 间夜。原预订保留。");

    private void ShowBatchQuote(Order q, string title, string summary)
    {
        string reason = q.buy > 0 && Sim.MaterialsThatFit(q.buy) < q.buy ? L("Storage full","仓库放不下")
            : q.total > Sim.Cash ? L("Short $","还差 $") + (q.total-Sim.Cash) : L("Review","核对报价");
        string terms = summary + "   ·   " + (q.workshopDue > 0 ? WorkshopWait(q.workshopDue) : WorkDays(q.days))
            + "   ·   " + WorkStock(q.supplies)
            + (q.buy > 0 ? L(" incl. buying ", "，含补购 ") + q.buy : "");
        AddPlanButton(title + "   " + BookAmount(q.total) + "   ·   " + reason, terms, () =>
        {
            _floorReview = q;
            _batchRelist = HotelGrowth.IsCampaign(Sim.Scale) && EligibleForRaise(q) > 0;
            _drawerScrollReset = true;
            ForceDrawerRefresh();
        }, q.total > Sim.Cash ? Coral : Gold, true, true);
        _drawerContent.GetChild(_drawerContent.childCount-1).name = "Review" + (q.renovation?.ToString() ?? q.restoration.ToString());
    }

    private void EditBatch()
    {
        _floorReview = _floorReceipt = null;
        _drawerScrollReset = true;
        ForceDrawerRefresh();
    }

    private bool ShowBatchDecision()
    {
        if (_floorReceipt != null) { ShowDispatchSlip(_floorReceipt); return true; }
        var q = _floorReview;
        if (q == null) return false;
        int n = q.numbers.Count;
        string title = q.Free ? L("Staff clearing","保洁清废")
            : q.workshopDue > 0 ? L("Express repair", "加急修旧")
            : q.restoration.HasValue ? ReclaimName(q.restoration.Value) : RenovationName(q.renovation.Value);
        AddSection((q.floor+1) + "F   ·   " + title + "   ·   " + NumberOfRooms(n), RoomRanges(q.numbers));
        if (!q.Matches(Sim))
        {
            AddInfoCard(L("Order changed", "房态或报价已变化"), L("Nothing charged. Review the rooms again.",
                "未扣款。请重新核对房号、材料和停业影响。"), Coral, 84);
            BatchButton("EditBatch", L("Check selection", "重新核对"), EditBatch, Teal);
            return true;
        }

        int reserve = Sim.Payroll.Owed + Sim.Shifts.DailyWageCost(Sim.Staff, Sim.Clock.CurrentDay);
        int after = Sim.Cash-q.total;
        bool space = q.buy == 0 || Sim.MaterialsThatFit(q.buy) == q.buy;
        if (q.Free)
            AddInfoCard(ExpansionSummary(n), L("Large order  ·  ", "大批派工  ·  ") + q.visits +
                L(" trips before cleaning and inspection. Expect multiple days.", " 趟清废，另需打扫验房。预计跨天占用保洁。"), Gold, 90);
        else
        {
            AddInfoCard(L("Total  ", "合计  ") + BookAmount(q.total) + L("   ·   Batch saving $", "   ·   批量已省 $") + q.discount,
                L("Work $","工程 $") + q.labor + L("   ·   Buy ", "   +   补购 ") + q.buy + L(" for $", " 份 $") + (q.total-q.labor)
                + "\n" + L("Stock ", "库存 ") + Sim.Materials.Stock + L("   ·   Use ", "   ·   本批消耗 ") + q.supplies
                + (space ? "" : L("   ·   Reduce order", "   ·   仓库不足，请减量")), space ? Gold : Coral, 100);
            AddInfoCard(L("After payment ", "开工后现金 ") + BookAmount(after),
                L("Wages due and today $", "欠薪和今日工资 $") + reserve + L("   ·   After reserve ", "   ·   预留后 ")
                + BookAmount(after-reserve), after < reserve ? Coral : Teal, 76);
            if (q.workshopDue > 0) ReviewWorkshop(q.numbers, q.total);
            else
                AddInfoCard(L("Handover after day ", "预计第 ") + (Sim.Clock.CurrentDay + q.days - 1) + L("", " 天打烊后交付"), (q.restoration.HasValue
                    ? q.newRefits > 0 ? L("Restored and refitted  +", "复原和翻新各 +") + q.newRefits
                        : L("Restored  +", "复原 +") + n
                    : L("Ready −", "可住减少 ") + q.ready + "   ·   " + BatchRisk(q))
                    + "\n" + L("Clean and inspect after handover.", "完工后需清洁验房。"),
                    q.risk > 0 ? Coral : Teal, 96);
            BatchListingChoice(q);
            int? nights = Sim.ReviewFloorWork(q, _batchRelist, out int gain);
            AddInfoCard(nights.HasValue
                    ? L("If full · $", "全批各售一晚 · 计 $") + gain
                        + L(" · ~", " · 每间约 ") + nights + L(" nights to cover", " 晚抵回")
                    : L("No rate increase to cover the work.", "保留挂牌，不能靠提价抵回投入。"),
                L("7-night average after a ", "按完工后七晚均价和 ") + Sim.CommissionRate.ToString("P0")
                    + (q.restoration.HasValue
                        ? L(" fee. Room sales only. Guests may switch rooms.",
                            " 佣金试算。这里只计本批房费，客人也可能从别间转来。")
                        : L(" fee. Only the price increase counts on rooms already open.",
                            " 佣金试算。在营房只计提价差额，未扣固定费。")), Teal, 85);
            _drawerContent.GetChild(_drawerContent.childCount-1).name = "BatchReturns";
        }
        string pay = q.Free ? L("Assign all · $0", "确认免费派工  ·  $0")
            : !space ? L("Insufficient storage","仓库空间不足") : after < 0 ? L("Short $","还差 $") + (-after)
            : L("Pay and start  ", "确认支付并开工  ") + BookAmount(q.total);
        BatchButton("ConfirmBatch", pay, () => PlaceOrder(q), q.risk > 0 || (!q.Free && after < reserve) ? Coral : Gold,
            q.Free || (space && after >= 0));
        if (q.workshopDue > 0)
        {
            var other = CreateEmployeeActionRow();
            BatchChoice(other, "ReviewFreeBatch", L("Free plan · Save ", "免费方案 · 可省 ") + BookAmount(q.total),
                () =>
                {
                    if (!_drawerOpen || _floorReview != q) return;
                    _paidRestore = false;
                    EditBatch();
                }, true);
            BatchChoice(other, "EditBatch", L("Edit selection", "返回修改"), EditBatch);
        }
        else BatchButton("EditBatch", L("Back to selection", "返回修改"), EditBatch, Ink);
        return true;
    }

    private void PlaceOrder(Order q)
    {
        if (_floorReceipt != null || !_drawerOpen) return;
        if (!q.Free || q.numbers.Count > 8)
        {
            if (_floorReview != q) return;
        }
        else if (_tab != DeskTab.Rooms || _roomPage != 2 || _roomFloor != q.floor || _paidRestore || _floorReview != null) return;
        if (!Sim.TryPlaceFloorOrder(q, !q.Free && _batchRelist))
        {
            ShowToast(L("Recheck rooms and stock", "未派工，请核对房态和库存"));
            EditBatch();
            return;
        }
        _floorReceipt = q;
        _floorReview = null;
        _drawerScrollReset = true;
        _restoreBatchSize = 0;
        _paidRestore = false;
        if (_sceneDispatcher == null) _sceneDispatcher = FindFirstObjectByType<TaskDispatcher>();
        foreach (int number in q.numbers)
        {
            if (q.renovation.HasValue)
            {
                _sceneDispatcher?.StaffAtRoom(number)?.AbortTask();
                _sceneDispatcher?.RemovePriority(number);
            }
            FindRoomBinder(number)?.Pulse(2f);
        }
        FindFirstObjectByType<SaveCoordinator>()?.RequestProgressAutosave();
        ForceAllRefresh();
    }

    private void ShowDispatchSlip(Order q)
    {
        int first = q.numbers[0];
        string status = q.Free ? L("Assigned  ·  ", "已免费派工  ·  ") : L("Started  ·  ", "已开工  ·  ");
        AddSection(status + (q.floor+1) + "F   ·   " + NumberOfRooms(q.numbers.Count), RoomRanges(q.numbers));
        if (q.Free)
        {
            int trips = 0, pending = 0, next = 0;
            foreach (int n in q.numbers)
            {
                if (!Sim.Clearing.IsClearing(n)) continue;
                if (next == 0) next = n;
                trips += JunkClearingModel.VisitsRemaining(Sim.Clearing.WorkDoneOn(n));
                pending++;
            }
            if (next > 0) first = next;
            AddInfoCard(ExpansionSummary(0),
                L("Remaining trips ", "本批剩余清废 ") + trips + " / " + q.visits + L("   ·   Still clearing ", " 趟   ·   清废中 ") + pending
                + "\n" + L("Counts on clearance. Sell after cleaning and inspection.", "清完计入运营，打扫验房后按原档出售。"), Teal, 94);
            AddInfoCard(first + L("  ·  Opening estimate"," 房  ·  可售时间参考"),
                OpeningWindow(first, Sim.Rooms.At(first).state)
                + "\n" + L("This room only. Other rooms may need more shifts.", "仅估算此房，其他房可能顺延。验收看日结时的实际房态。"), Gold, 94);
        }
        else if (q.workshopDue > 0)
        {
            var job = Sim.Renovations.JobFor(first);
            string when = job?.Express == true ? WorkshopNotice(job.workshopDue)
                : L("Delivered · cleaning & inspection included.", "已交付 · 含清洁验收。");
            AddInfoCard(L("Paid  ", "已支付  ") + BookAmount(q.total),
                WorkStock(q.supplies) + L(" used  ·  Stock ", " 已用  ·  剩余 ") + Sim.Materials.Stock
                + "\n" + when, Teal, 94);
        }
        else
            AddInfoCard(L("Paid  ", "已支付  ") + BookAmount(q.total),
                L("Used ", "消耗材料 ") + q.supplies + L("   ·   Stock ", " 份   ·   剩余 ") + Sim.Materials.Stock
                + "\n" + L("Planned ", "计划工期 ") + WorkDays(q.days) + L(". Clean and inspect at delivery.", "，交付后清洁验房。"), Teal, 94);
        BatchButton("BatchVisit", L("Visit room ", "查看 ") + first + L("", " 房进度"), () => VisitLetterRoom(first), Teal);
        BatchButton("EditBatch", L("Prepare another order", "安排下一批"), EditBatch, Ink);
    }
}
