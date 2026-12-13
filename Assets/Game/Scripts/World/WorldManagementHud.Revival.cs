using UnityEngine;

public sealed partial class WorldManagementHud
{
    private RecoveryQuote _reviewRecovery;
    private int _reviewLoan;
    private bool _reviewBatch;

    private string ChapterName()
    {
        switch (Sim.Safebox.Level)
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
        return L("Operating ", "可运营 ") + Sim.ServiceableRooms + "/" + Sim.NextWingSize
            + L(" or renovated ", " 或 翻新在营 ") + Sim.ServiceableRenovations + "/" + Sim.NextWorkshopSize;
    }

    private string ChapterReward()
    {
        return L("Upgrade safe $", "保险箱扩容 $") + Sim.Safebox.Capacity + " → $" + Sim.NextSafeCapacity;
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
        else if (Sim.CanClaimChapter)
        {
            _goalTitleLabel.text = L("Town award · collect", "老城嘉奖 · 领取扩容");
            _goalBenefitLabel.text = ChapterReward();
            progress = 1f;
        }
        else if (!Sim.AllChaptersDone)
        {
            _goalTitleLabel.text = ChapterName() + L(" · safe $", " · 解锁保险箱 $") + Sim.NextSafeCapacity;
            _goalBenefitLabel.text = ChapterCounts();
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
        ShowMoneyBurst(L("SAFE CAPACITY $", "保险箱容量升至 $") + Sim.Safebox.Capacity, Gold);
        SaveRevival();
    }

    private void SaveRevival()
    {
        FindFirstObjectByType<SaveCoordinator>()?.RequestProgressAutosave();
        ForceAllRefresh();
    }

    private void AddNextRoom(bool free)
    {
        if (free && Sim.Clearing.Count > 0)
        {
            int n = Sim.RoomsBeingCleared()[0];
            AddActionButton(L("VIEW CLEARING · ", "查看清废进度 · ") + n, () => VisitLetterRoom(n), Ink, true);
        }
        if (free)
        {
            for (int i = 0; i < Sim.Rooms.Count; i++)
            {
                int number = Sim.Rooms.Peek(i).number;
                if (!Sim.CanReclaimRoom(number)) continue;
                AddActionButton(L("FREE CLEARING · REVIEW ", "免费清废 · 查看 ") + number,
                    () => VisitLetterRoom(number), Teal, true);
                break;
            }
        }
        if (!free)
        {
            for (int i = 0; i < Sim.Rooms.Count; i++)
            {
                int n = Sim.Rooms.Peek(i).number;
                if (!Sim.HasOpeningWarranty(n)) continue;
                AddActionButton(L("ONE FREE SERVICE · ", "一次免费保修 · 查看 ") + n,
                    () => VisitLetterRoom(n), Teal, true);
                break;
            }
            int first = 0;
            for (int i = 0; i < Sim.Rooms.Count; i++)
            {
                var room = Sim.Rooms.Peek(i);
                if (!Sim.CanRenovateRoom(room.number, RenovationPlanKind.Standard)) continue;
                if (first == 0) first = room.number;
                if (room.state == RoomSimState.Blocked) { first = room.number; break; }
            }
            if (first > 0)
            {
                int n = first;
                AddActionButton(L("REPAIR OR RENOVATE · ", "检查房况与翻新报价 · ") + n,
                    () => VisitLetterRoom(n), Walnut, true);
            }
        }
    }

    private void BuildHotelChapter()
    {
        if (!Sim.AllChaptersDone)
        {
            int current = Sim.Safebox.Level;
            AddInfoCard(ChapterName() + " · " + current + "/4",
                ChapterCounts() + "\n" + L("Meet either target at close. Excludes faults and building work.",
                    "日结时任选一项目标达标。故障和在建房不计，待清洁房计入。")
                + "\n" + ChapterReward(), Gold, 124);
            if (Sim.CanClaimChapter)
                AddActionButton(L("CLAIM SAFE UPGRADE", "领取保险箱扩容 · 免费"), () => ClaimSafe(current), Teal, true);
            else if (!Sim.NeedsRecovery)
            {
                AddNextRoom(true);
                AddNextRoom(false);
            }
        }
        else AddInfoCard(ChapterName(), L("All four upgrades earned. Finish the checklist below.",
            "四次扩容已完成，最后核对下方的重开清单。"), Gold, 82);
        AddActionButton(L("DISTRICT MAP · OPTIONAL", "分店经营 · 查看街区地图"), OpenEmpireMap, Ink, true);
    }

    private void AddChapterMorning()
    {
        int current = Sim.Safebox.Level;
        if (Sim.CanClaimChapter)
            AddMorningAction(ChapterReward(), () => ClaimSafe(current), Teal, true);
        if (Sim.NeedsRecovery)
            AddMorningInfo(L("FEW WORKING ROOMS", "能接客的房间快没了"),
                L("Operating ", "可运营 ") + Sim.ServiceableRooms + L(" · blocked ", " 间 · 故障 ") + Sim.Rooms.BlockedCount
                + L("\nKeep payroll and repair cash. Open the rescue plan after opening.",
                    "\n先留工资和修房钱。开门后点顶部「先救店」，查看保修、清废或周转方案。"), Coral, 104);
    }

    private void BuildRecoveryOptions()
    {
        if (!Sim.NeedsRecovery) { _reviewRecovery = null; _reviewBatch = false; return; }
        var bank = FindFirstObjectByType<EconomySystem>();
        int line = bank == null ? 0 : bank.CurrentOffer().Total;
        AddInfoCard(L("KEEP THE DOORS OPEN", "先救店 · 先恢复能接客的房间"),
            L("Operating ", "可运营 ") + Sim.ServiceableRooms + L(" · blocked ", " 间 · 故障 ") + Sim.Rooms.BlockedCount
            + L(" · credit $", " 间 · 可借 $") + line + "\n"
            + L("Collect receipts and pay staff. Protect a repair budget before making extra repayments.",
              "收款后优先补薪，预留维修款再考虑额外还债。借款会增加利息。"), Coral, 112);
        if (Sim.Safebox.Balance > 0)
            AddActionButton(L("COLLECT $", "收取保险箱回款 $") + Sim.Safebox.Balance, CollectSafebox, Teal, true);
        if (Sim.Overflow.Balance > 0)
            AddActionButton(OverflowText(), RecoverOverflowForReport, Teal, true);
        if (Sim.Payroll.Owed > 0 && Sim.Cash + Sim.Safebox.Balance > 0)
            AddActionButton(L("PAY WAGES · UP TO $", "补发工资 · 本次最多 $")
                + Mathf.Min(Sim.Payroll.Owed, Sim.Cash + Sim.Safebox.Balance),
                () => { PayWagesForReport(); SaveRevival(); }, Gold, Sim.Cash + Sim.Safebox.Balance > 0);
        if (bank != null && bank.Loan != null && Sim.TryQuoteRecovery(line, out var quote))
        {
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
                    if (_reviewRecovery != accepted) return;
                    _reviewRecovery = null;
                    bool ok = bank.SignRecovery(accepted);
                    ShowToast(ok ? L("Wages paid. Six rooms under renovation.", "工资已代发，六间客房开始翻新。")
                        : L("Offer expired. Review again.", "条件有变，请重新核对报价。"));
                    if (ok) SaveRevival(); else ForceDrawerRefresh();
                }, Coral, true);
                AddActionButton(L("DECLINE", "暂不签约"), () =>
                    { _reviewRecovery = null; ForceDrawerRefresh(); }, Ink, true);
            }
        }
        else _reviewRecovery = null;
        AddNextRoom(true);
        AddNextRoom(false);
        if (Sim.Renovations.Active.Count > 0)
            AddInfoCard(L("WORK IN PROGRESS", "工程进行中"),
                L("Rooms under construction ", "在建房间 ") + Sim.Renovations.RoomsUnderRenovation
                + L(" · keep cash for payroll.", " 间 · 预留工资，安排交付后的清洁。"), Teal, 76);
        if (line > 0) BuildBorrowingActions();
        if (Sim.Rooms.BlockedCount >= 4)
        {
            AddActionButton(_reviewBatch ? L("HIDE GROUP QUOTE", "收起批量报价")
                : L("COMPARE FOUR ROOMS", "批量翻新报价 · 查看四间"), () =>
            {
                _reviewBatch = !_reviewBatch;
                if (_reviewBatch)
                {
                    _batchPlan = RenovationPlanKind.Standard;
                    _batchSize = 4;
                    for (int i = 0; i < Sim.Rooms.Count; i++)
                    {
                        var r = Sim.Rooms.Peek(i);
                        if (r.state != RoomSimState.Blocked || !Sim.CanRenovateRoom(r.number, _batchPlan)) continue;
                        _batchFloor = r.floor;
                        break;
                    }
                }
                ForceDrawerRefresh();
            }, Ink, true);
            if (_reviewBatch)
            {
                AddActionButton(L("BUY 10 MATERIALS $", "买 10 份材料 $") + Sim.Materials.PriceFor(10)
                    + L(" · stock ", " · 库存 ") + Sim.Materials.Stock,
                    BuyMaterials, Teal, Sim.Cash >= Sim.Materials.PriceFor(10) && Sim.MaterialsThatFit(10) >= 10);
                BuildBatchRenovation();
            }
        }
    }

    private string OverflowText() => L("Recover 65% of overflow +$", "抢救溢出款 65% · 实收 +$")
        + Mathf.FloorToInt(Sim.Overflow.Balance * OverflowLedger.RecoveryRate);
}
