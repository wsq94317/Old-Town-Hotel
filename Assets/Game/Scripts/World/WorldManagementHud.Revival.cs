using UnityEngine;

public sealed partial class WorldManagementHud
{
    private RecoveryQuote _reviewRecovery;
    private int _reviewLoan;
    private bool _reviewBatch;

    private string ChapterName() => ChapterName(Sim.AwaitingRoomSales ? (int)Sim.Scale : Sim.Safebox.Level);

    private string ChapterName(int level)
    {
        switch (level)
        {
            case 1: return L("A thriving corridor", "点亮一条走廊");
            case 2: return L("The neighbourhood inn", "街坊熟悉的旅店");
            case 3: return L("A landmark in town", "成为老城地标");
            case 4: return L("The grand hotel", "重现百房盛景");
            default: return L("The grand reopening", "老酒店正式重开");
        }
    }

    private string ChapterCounts()
    {
        if (Sim.AwaitingRoomSales) return RoomSalesBalance();
        return L("Operating ", "可运营 ") + Sim.ServiceableRooms + "/" + Sim.NextWingSize
            + L(" or renovated ", " 或 翻新在营 ") + Sim.ServiceableRenovations + "/" + Sim.NextWorkshopSize;
    }

    private string ChapterReward()
    {
        if (Sim.PropertySales.Remaining>0)
            return L("Safe to ", "保险箱升至 ") + BookAmount(Sim.NextSafeCapacity)
                + L("   ·   Room sales left ", "   ·   房费还差 ") + BookAmount(Sim.PropertySales.Remaining);
        if (HotelFloorPlan.Compact)
            return L("Expand to ", "扩建至 ") + NumberOfRooms(HotelGrowth.RoomCount(Sim.NextHotel))
                + L("   ·   Safe ", "   ·   保险箱 ") + BookAmount(Sim.NextSafeCapacity);
        return L("Safe limit ", "保险箱上限 ") + BookAmount(Sim.Safebox.Capacity) + " → " + BookAmount(Sim.NextSafeCapacity);
    }

    private void RefreshHotelChapter()
    {
        float progress;
        if (Sim.NeedsRecovery)
        {
            _goalTitleLabel.text = L("Rescue the hotel · check options", "先救店 · 查看复业方案");
            _goalBenefitLabel.text = L("Operating ", "可运营 ") + Sim.ServiceableRooms
                + L("  ·  blocked ", "  ·  故障 ") + Sim.Rooms.BlockedCount + L("  ·  payroll $", "  ·  待发工资 $") + Sim.Payroll.Owed;
            progress = Sim.ServiceableRooms / 8f;
        }
        else if (Sim.CanExpandHotel)
        {
            _goalTitleLabel.text = ExtensionTitle();
            _goalBenefitLabel.text = ExtensionPromise();
            progress = 1f;
        }
        else if (Sim.AwaitingRoomSales)
        {
            var sales = Sim.PropertySales;
            int projected = OccupiedRoomSales();
            _goalTitleLabel.text = projected >= sales.Remaining
                ? L("On track · confirm after closing","今晚预计达标 · 打烊核对房费") : SalesObjective();
            _goalBenefitLabel.text = BookAmount(sales.total) + " / " + BookAmount(sales.Goal)
                + L("   ·   Current guests est. ", "   ·   在住预计 ") + BookSigned(projected);
            progress = sales.total/(float)sales.Goal;
        }
        else if (Sim.CanClaimChapter)
        {
            _goalTitleLabel.text = HotelFloorPlan.Compact && Sim.PropertySales.Remaining==0
                ? L("Town award · collect your keys", "验收通过 · 领取新楼钥匙")
                : L("Town award · collect", "老城嘉奖 · 领取扩容");
            _goalBenefitLabel.text = ChapterReward();
            progress = 1f;
        }
        else if (!Sim.AllChaptersDone)
        {
            _goalTitleLabel.text = ChapterName() + (Sim.MeetsCurrentTargets ? L(" · checked after night wear", " · 夜间检修后验收")
                : HotelFloorPlan.Compact && Sim.PropertySales.Remaining==0
                ? L(" · grow to ", " · 解锁 ") + NumberOfRooms(HotelGrowth.RoomCount(Sim.NextHotel))
                : L(" · safe to ", " · 保险箱升至 ") + BookAmount(Sim.NextSafeCapacity));
            _goalBenefitLabel.text = Sim.PendingOpenings > 0 && !Sim.MeetsCurrentTargets
                ? L("Operating ", "可运营 ") + Sim.ServiceableRooms + "/" + Sim.NextWingSize
                    + L("   ·   Jobs ", "   ·   已派 ") + Sim.PendingOpenings
                    + L("   ·   Refit ", "   ·   翻新在营 ") + Sim.ServiceableRenovations + "/" + Sim.NextWorkshopSize
                : ChapterCounts();
            progress = Mathf.Max((float)Sim.ServiceableRooms / Sim.NextWingSize,
                (float)Sim.ServiceableRenovations / Sim.NextWorkshopSize);
        }
        else
        {
            _goalTitleLabel.text = ChapterName();
            _goalBenefitLabel.text = L("Renovated ", "已翻新 ") + Sim.Journey.State.renovated.Count
                + "/" + Sim.Rooms.Count + L(" · check debt and stars", " · 查看债务与星级");
            progress = Sim.Journey.State.renovated.Count / (float)Mathf.Max(1, Sim.Rooms.Count);
        }
        _goalProgressFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(progress), 1f);
    }

    private void ClaimSafe(int current)
    {
        if (!Sim.ClaimChapterUpgrade(current)) return;
        if (_hudMode == WorldHudMode.MorningReport)
            _reportReceipt.text = L("Safe upgraded   ·   No change to cash", "已扩容，保险箱余额和手头现金不变");
        else ShowMoneyBurst(L("SAFE CAPACITY $", "保险箱容量升至 $") + Sim.Safebox.Capacity, Gold);
        SaveRevival();
    }

    private void SaveRevival()
    {
        FindFirstObjectByType<SaveCoordinator>()?.RequestProgressAutosave();
        ForceAllRefresh();
    }

    private void AddChapterMorning()
    {
        int current = Sim.Safebox.Level;
        var check = Sim.Inspection;
        if (check.day == Sim.Clock.CurrentDay-1 && check.chapter > 0)
        {
            if (check.MissedOvernight) AddInspectionSetback(check);
            else if (check.Passed) AddInspectionSeal(check);
        }
        if (Sim.CanClaimChapter)
            AddMorningAction(L("Upgrade free   ·   ", "免费扩容   ·   ") + ChapterReward(), () => ClaimSafe(current), Teal, true, "ClaimCapacity");
        if (Sim.CanExpandHotel)
            AddMorningAction(L("Free expansion  ·  ", "免费扩建  ·  ") + ExtensionTitle(), OfferGrowth, Teal, true, "ReviewGrowth");
        SalesProgress(true);
        if (Sim.NeedsRecovery)
            AddMorningInfo(L("FEW WORKING ROOMS", "能接客的房间快没了"),
                L("Operating ", "可运营 ") + Sim.ServiceableRooms + L(" · blocked ", " 间 · 故障 ") + Sim.Rooms.BlockedCount
                + L("\nKeep payroll and repair cash. Open the rescue plan after opening.",
                    "\n先留工资和修房钱。开门后点顶部「先救店」，查看保修、清废或周转方案。"), Coral, 104);
    }

    private void ShowRecovery(GoalPage page)
    {
        ResetReview();
        ShowGoalPage(page);
    }

    private void RecoveryBack()
    {
        BatchButton("RecoveryBack", L("Back to recovery", "返回复业方案"),
            () => ShowRecovery(GoalPage.Today), Ink);
    }

    private void BuildRecoveryOptions()
    {
        if (_reviewBatch)
        {
            RecoveryBack();
            if (_floorReview == null && _floorReceipt == null)
                AddActionButton(L("Buy 10 materials ", "买 10 份材料 ") + BookAmount(Sim.Materials.PriceFor(10))
                    + L(" · stock ", " · 库存 ") + Sim.Materials.Stock, BuyMaterials, Teal,
                    Sim.Cash >= Sim.Materials.PriceFor(10) && Sim.MaterialsThatFit(10) >= 10);
            BuildBatchRenovation();
            return;
        }
        if (_goalPage == GoalPage.Payroll) { BuildRecoveryPayroll(); return; }
        var bank = FindFirstObjectByType<EconomySystem>();
        int line = bank == null ? 0 : bank.CurrentOffer().Total;
        RecoveryQuote quote = null;
        if (bank != null && bank.Loan != null) Sim.TryQuoteRecovery(line, out quote);
        if (_goalPage == GoalPage.Contract && quote != null)
        {
            BuildRecoveryContract(bank, quote);
            return;
        }
        _reviewRecovery = null;
        int available = Sim.Safebox.Balance + Sim.Cash;
        int gap = Mathf.Max(0, Sim.Payroll.Owed - available);
        string balances = L("Cash + safe ", "现金和保险箱 ") + BookAmount(available)
            + L("    ·    Credit left ", "   ·   可借 ") + BookAmount(line)
            + "\n" + L("Wages ", "待付工资 ") + BookAmount(Sim.Payroll.Owed)
            + (gap > 0 ? L("    ·    Short ", "   ·   发薪还缺 ") + BookAmount(gap)
                : L("    ·    After wages ", "   ·   预留后剩 ") + BookAmount(available-Sim.Payroll.Owed));
        AddInfoCard(L("Operating ", "可运营 ") + Sim.ServiceableRooms
            + L("    ·    Ready ", "    ·    可入住 ") + Sim.Rooms.SellableCount
            + L("    ·    Faults ", "    ·    故障 ") + Sim.Rooms.BlockedCount,
            balances, gap > 0 ? Coral : BookInk, 98);

        if (Sim.CanExpandHotel) AddGrowthOffer();
        else if (Sim.AwaitingRoomSales) SalesProgress(false);
        BuildRecoveryRooms();
        if (quote != null)
            BatchButton("ContractOffer",L("Rescue offer   ·   View debt ", "仅一次复业合约   ·   查看新增债务 ")
                + BookAmount(quote.principal), () => ShowRecovery(GoalPage.Contract), Ink);

        var row = CreateEmployeeActionRow();
        BatchChoice(row,"RecoveryPay",L("Receipts & wages", "回款与工资"),()=>ShowRecovery(GoalPage.Payroll));
        BatchChoice(row,"RecoveryCredit",L("Credit", "借还款"),()=>ChangePage(2));
        BatchChoice(row,"RecoveryGoals",Sim.CanClaimChapter ? L("Claim", "领取扩容") : L("My goals", "主线目标"),
            ()=>ShowRecovery(GoalPage.Journey), Sim.CanClaimChapter);
    }

    private void BuildRecoveryRooms()
    {
        int warranty = 0, ruined = 0, fault = 0, batchFloor = -1, dirty = 0;
        for (int i = 0; i < Sim.Rooms.Count; i++)
        {
            var r = Sim.Rooms.Peek(i);
            int n = r.number;
            if (ruined == 0 && r.state == RoomSimState.Ruined && Sim.CanReclaimRoom(n)) ruined = n;
            if (dirty == 0 && HasTurnoverJob(r.state)) dirty = n;
            if (r.state != RoomSimState.Blocked || Sim.Renovations.IsRenovating(n)) continue;
            if (Sim.HasOpeningWarranty(n)) { warranty = n; continue; }
            if (fault == 0) fault = n;
            if (batchFloor < 0 && Sim.CanRenovateRoom(n, RenovationPlanKind.Standard)) batchFloor = r.floor;
        }

        if (warranty != 0)
            AddPlanButton(warranty + L("  ·  Free service   /   1 left", " 房  ·  免费保修   /   剩 1 次"),
                L("Restore one room now, no materials. Clean and inspect to sell.",
                    "免费排除故障，不用材料。还需打扫验房才能入住。"),
                () => VisitLetterRoom(warranty), Teal, true, true);
        else if (dirty != 0 && Sim.Rooms.SellableCount == 0)
            AddPlanButton(dirty + L("  ·  Prepare for sale", " 房  ·  已计入运营，等待整备"),
                OpeningWindow(dirty, Sim.Rooms.At(dirty).state) + L("\nReview priorities or help in person.", "\n可查看工单和整备顺序。"),
                () => VisitLetterRoom(dirty), Teal, true, true);

        if (Sim.Clearing.Count > 0)
        {
            int number = Sim.RoomsBeingCleared()[0];
            BatchButton("RescueInProgress",number + L("  ·  View clearing    /   Trips left ", " 房  ·  查看清废   /   全店还剩 ")
                + Sim.Clearing.RemainingVisits + L("", " 趟"), ()=>VisitLetterRoom(number), Ink);
        }
        else if (ruined > 0)
            AddPlanButton(ruined + L("  ·  Free clearing", " 房  ·  免费清废"),
                L("Needs ", "需要员工搬运 ") + JunkClearingModel.VisitsRemaining(0) +
                L(" trips, then clean and inspect.", " 趟，再打扫验房。"),
                () => VisitLetterRoom(ruined), Teal, true, true);

        if (Sim.Renovations.Active.Count > 0)
        {
            int n = Sim.Renovations.Active[0].roomNumbers[0];
            BatchButton("RecoveryWork", L("Work sites  ", "在建 ") + Sim.Renovations.RoomsUnderRenovation
                + L("    ·    Review ", " 间   ·   查看 ") + n, () => VisitLetterRoom(n), Ink);
        }

        if (fault != 0)
            BatchButton("RecoveryRepair", fault + L("  ·  Check fault & quotes", " 房  ·  查看故障和维修报价"),
                () => VisitLetterRoom(fault), Ink);
        if (batchFloor >= 0 && Sim.Rooms.BlockedCount >= 4)
            BatchButton("RecoveryBatch", L("Compare group repairs", "比较故障房批量翻新报价"), () =>
            {
                ResetFloorOrder();
                _reviewBatch = true;
                _batchPlan = RenovationPlanKind.Standard;
                _batchSize = 4;
                _batchFloor = batchFloor;
                _drawerScrollReset = true;
                ForceDrawerRefresh();
            }, Ink);
    }

    private void BuildRecoveryPayroll()
    {
        RecoveryBack();
        int available = Sim.Cash + Sim.Safebox.Balance;
        int owed = Sim.Payroll.Owed;
        int pay = Mathf.Min(owed, available);
        AddInfoCard(L("Wages owed  ", "待付工资  ") + BookAmount(owed),
            L("Cash ", "现金 ") + BookAmount(Sim.Cash) + L("   ·   Safe ", "   ·   保险箱 ") + BookAmount(Sim.Safebox.Balance)
                + L("\nWages draw on cash first, then receipts in the safe.", "\n先用手头现金发薪，不足时自动动用保险箱。"), BookInk, 94);
        if (Sim.Safebox.Balance > 0)
            AddActionButton(L("Collect ", "收取保险箱回款 ") + BookAmount(Sim.Safebox.Balance), CollectSafebox, Teal, true);
        if (Sim.Overflow.Balance > 0)
            AddActionButton(OverflowText(), RecoverOverflowForReport, Teal, true);
        if (owed == 0) return;
        if (pay == 0)
        {
            AddInfoCard(L("No funds yet", "当前暂无资金可以发薪"), L("Check credit or prepare more rooms.",
                "查看可借额度，或回到复业方案增加可售房间。"), Coral, 72);
            return;
        }
        bool drain = available == pay;
        AddInfoCard(drain ? L("This uses all liquid funds", "本次会用完可动用资金") : L("After payment", "发薪后"),
            L("Funds left ", "可动用资金剩余 ") + BookAmount(available-pay)
            + L("    ·    Still owed ", "   ·   仍欠工资 ") + BookAmount(owed-pay)
            + (owed > pay ? L("\nUnpaid wages can hurt morale.", "\n工资未付清，可能影响员工士气。") : ""), drain ? Coral : Teal, 84);
        BatchButton("RecoveryPayNow", (owed == pay ? L("Confirm payroll ", "确认结清工资 ") : L("Confirm partial payment ", "确认部分发薪 "))
            + BookAmount(pay), () =>
        {
            if (!_drawerOpen || _tab != DeskTab.Overview || _hotelPage != 0 || _goalPage != GoalPage.Payroll) return;
            if (owed != Sim.Payroll.Owed || available != Sim.Cash + Sim.Safebox.Balance)
            {
                ShowToast(L("Funds changed. Review again.", "资金已变动，请重新核对。"));
                ForceDrawerRefresh();
                return;
            }
            _goalPage = GoalPage.Today;
            PayWagesForReport();
            SaveRevival();
        }, drain ? Coral : Teal);
    }

    private void BuildRecoveryContract(EconomySystem bank, RecoveryQuote quote)
    {
        RecoveryBack();
        AddInfoCard(L("ONE RESCUE CONTRACT", "仅一次 · 复业合约"),
            L("Rooms ", "标准翻新 ") + string.Join(", ", quote.rooms)
            + "\n" + quote.days + L(" days · work $", " 天 · 工程 $") + quote.worksCost
            + L(" · stock ", " · 用库存 ") + quote.materialsUsed
            + L(" · supplies $", " · 补料 $") + quote.materialsCost
            + "\n" + L("Payroll $", "代发欠薪 $") + quote.wages + L(" · 15% fee $", " · 加价 15% 共 $") + quote.surcharge
            + "\n" + L("Debt +$", "新增计息债务 $") + quote.principal
            + L(". No cash. No further borrowing until repaid. Clean and inspect before sale.",
                "，不发现金。还足这笔款后按信用恢复授信。完工仍需清洁验房。"), Gold, 176);
        if (_reviewRecovery == null)
            AddActionButton(L("REVIEW OFFER", "核对签约 · 暂不执行"), () =>
                { _reviewRecovery = quote; ForceDrawerRefresh(); }, Ink, true);
        else
        {
            var accepted = _reviewRecovery;
            AddActionButton(L("SIGN · DEBT +$", "确认签约 · 债务增加 $") + accepted.principal, () =>
            {
                if (_reviewRecovery != accepted || _goalPage != GoalPage.Contract || !_drawerOpen) return;
                _reviewRecovery = null;
                bool ok = bank.SignRecovery(accepted);
                ShowToast(ok ? L("Wages paid. Six rooms under renovation.", "工资已代发，六间客房开始翻新。")
                    : L("Offer expired. Review again.", "条件有变，请重新核对报价。"));
                if (ok) { ShowRecovery(GoalPage.Today); SaveRevival(); } else ForceDrawerRefresh();
            }, Coral, true);
            AddActionButton(L("DECLINE", "暂不签约"), () =>
                { _reviewRecovery = null; ForceDrawerRefresh(); }, Ink, true);
        }
    }

    private string OverflowText() => L("Recover 65% of overflow +$", "抢救溢出款 65% · 实收 +$")
        + Sim.Overflow.Recoverable;
}
