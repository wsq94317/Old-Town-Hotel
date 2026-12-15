using UnityEngine;

public sealed partial class WorldManagementHud
{
    private string SafeBenefit()
    {
        int pct = Mathf.RoundToInt(OverflowLedger.RecoveryRate * 100);
        return L("Over capacity? Recover only ", "超出容量的回款只能取回 ") + pct
            + L("% and risk theft.", "%，还有失窃风险。");
    }

    private void BuildHotelChapter()
    {
        if (Sim.CanExpandHotel) { AddGrowthOffer(); return; }
        if (Sim.AwaitingRoomSales)
        {
            SalesProgress(false);
            SalesActions();
            return;
        }
        if (Sim.AllChaptersDone)
        {
            AddInfoCard(ChapterName(), L("All four upgrades earned. Check your opening requirements.",
                "四次扩容全部完成，核对下方的重开条件。"), Gold, 82);
            BuildCampaignStatus();
            return;
        }
        int chapter = Sim.Safebox.Level;
        bool claim = Sim.CanClaimChapter;
        bool ready = Sim.MeetsCurrentTargets;
        string heading = L("Chapter ", "第 ") + chapter + L("  ·  ", " 章  ·  ") + ChapterName();
        string opening = claim ? L("Passed inspection", "日结验收已通过") : ready
            ? L("At target. Allow for overnight faults.", "暂时达标。夜间故障会影响验收，可多留一间。")
            : L("Meet either target at close", "日结时达成任一目标");
        AddInfoCard(heading, opening + (claim ? "" : "\n" + ChapterCounts())
            + "\n" + ChapterReward() + "\n" + SafeBenefit(), claim || ready ? Teal : Gold, 125);
        if (claim)
            BatchButton("ClaimAward", HotelFloorPlan.Compact && Sim.PropertySales.Remaining==0
                ? L("Claim the keys and safe upgrade", "领取新楼钥匙和保险箱扩容")
                : L("Upgrade safe for free", "领取保险箱扩容 · 免费"), () => ClaimSafe(chapter), Teal);
        SalesProgress(false);
        if (!claim && !Sim.NeedsRecovery) GroupLink();
        if (!claim && !Sim.NeedsRecovery)
        {
            if (ready)
                AddActionButton(L("Review today's accounts", "核对今日收支"), OpenFinancials, Teal, true);
            else BuildChapterChoices();
        }
    }

    // Keep the two routes comparable. Clearing counts on handover, revenue
    // is a separate estimate which presupposes cleaning and inspection.
    private void BuildChapterChoices()
    {
        int next = 0, improve = 0, best = -1;
        for (int i = 0; i < Sim.Rooms.Count; i++)
        {
            var room = Sim.Rooms.Peek(i);
            int n = room.number;
            if (next == 0 && Sim.CanReclaimRoom(n)) next = n;
            bool warranty = Sim.HasOpeningWarranty(n);
            bool fault = room.state == RoomSimState.Blocked && !Sim.Renovations.IsRenovating(n);
            bool refit = Sim.CanRenovateRoom(n, RenovationPlanKind.Standard);
            if (!fault && !refit && !warranty) continue;
            bool newRoom = !Sim.Journey.State.renovated.Contains(n);
            int weight = (warranty ? 12 : 0) + (fault ? 6 : 0) + (newRoom && refit ? 2 : 0);
            if (weight > best) { best = weight; improve = n; }
        }

        bool running = Sim.Clearing.Count > 0;
        int target = running ? Sim.RoomsBeingCleared()[0] : next;
        if (Sim.PendingOpenings > 0)
        {
            int active = running ? target : Sim.Renovations.Active[0].roomNumbers[0];
            AddPlanButton(active + L("  ·  Review progress", " 房  ·  查看进度"), ExpansionSummary(0) + "\n"
                + (Sim.ExpansionGap > 0
                    ? L("Extra rooms still required after completion: ", "全部完工后还差 ") + Sim.ExpansionGap + L("", " 间")
                    : L("Enough work assigned. Inspect at close once complete.", "已派足够房间。完工后看日结验收。")),
                () => VisitLetterRoom(active), Teal, true, true);
        }
        else if (target > 0)
        {
            int left = Sim.NextWingSize - Sim.ServiceableRooms;
            var value = Sim.ReviewInvestment(RoomTier.Old);
            string title = target + L(" · Free clearing", " 房 · 免费清废")
                + L("  ·  Need ", "  ·  扩张还差 ") + left + L(" more", " 间");
            string impact = L("After clearing ", "清完即计入 ") + (Sim.ServiceableRooms + 1) + "/" + Sim.NextWingSize
                + L(". Clean and inspect before sale.", "。打扫验房后才能卖。")
                + "\n" + L("Per sale ≈ $", "售出一晚约收 $") + value.NetPerSale
                + L(" after ", "，已按 ") + value.fee.ToString("P0") + L(" fee. Empty earns $0.", " 扣佣。空置无收入。");
            AddPlanButton(title, impact, () => VisitLetterRoom(target), Teal, true, true);
        }
        if (improve > 0)
        {
            bool fault = Sim.Rooms.At(improve).state == RoomSimState.Blocked;
            bool renovated = Sim.Journey.State.renovated.Contains(improve);
            string title = improve + (Sim.HasOpeningWarranty(improve) ? L(" · Free warranty", " 房 · 免费保修")
                : fault ? L(" · Repair options", " 房 · 检查故障") : L(" · Get a quote", " 房 · 查看翻新报价"))
                + L("  ·  Need ", "  ·  翻新还差 ") + (Sim.NextWorkshopSize - Sim.ServiceableRenovations) + L(" more", " 间");
            string impact = fault ? renovated ? L("Restore service to gain one room on both routes.", "已翻新过。修好全部故障，两条路线各加一间。")
                : L("Repairs add an operating room. A refit adds one to both.", "修好可运营 +1。整间翻新完工，两项各加一间。")
                : renovated ? L("Already counted. Repeating a refit won't add a room.", "已计入，重复翻新不增加间数。")
                : L("Finish a refit for +1. Studio decoration alone doesn't count.", "整间翻新完工 +1。只做特色设计不计入翻新。");
            AddPlanButton(title, impact, () => VisitLetterRoom(improve), Walnut, true, true);
        }
        if (next > 0 && Sim.ExpansionGap > 0)
        {
            int floor = Sim.Rooms.At(next).floor;
            BatchButton("ExpandByFloor", L("Plan clearing   ·   Need ", "按层安排清废   ·   还需 ") + Sim.ExpansionGap
                + L(" more"," 间"), () => OpenExpansion(floor), Ink);
        }
    }

    private void BuildChapterRoute()
    {
        AddActionButton(L("Back to today's goal", "返回今日目标"), () => ShowGoalPage(GoalPage.Today), Ink, true);
        AddSection(L("Four closing inspections", "四次日结验收"),
            L("Complete the opening goals, including 3 profitable days in a row. Meet either room target at close. Rooms awaiting cleaning count. Faults and work sites do not. Decor is not a refit.",
            "开业目标包括连续盈利三天，完成后日结验收。房间条件二选一。待打扫计入，故障、在建不计。特色设计不算翻新。"));
        for (int chapter = 1; chapter <= HotelSim.ChapterCount; chapter++)
        {
            bool done = chapter < Sim.Safebox.Level;
            bool now = !done && !Sim.ExpansionSafeClaimed && chapter == Sim.Safebox.Level && Sim.Journey.Stage >= 5;
            bool claim = !done && Sim.Journey.State.earnedSafeLevel > chapter;
            int goal = chapter == (int)Sim.Scale ? Sim.PropertySales.Goal :
                chapter > (int)Sim.Scale ? ExpansionSales.GoalFor((HotelScale)chapter) : 0;
            string status = Sim.AwaitingRoomSales && chapter == (int)Sim.Scale ? L("Collect sales","累计房费")
                : done ? L("Claimed", "已领取") : claim ? L("Earned", "可领取") :
                now ? L("Now", "当前") : chapter == Sim.Safebox.Level && Sim.Journey.Stage < 5
                    ? L("In progress", "筹备中") : L("Later", "后续");
            AddInfoCard(chapter + "   " + ChapterName(chapter) + "    ·    " + status,
                L("Operate ", "可运营 ") + Sim.OperatingTarget(chapter) + L(" or refit ", " 或 翻新在营 ")
                + Sim.RefitTarget(chapter) + L("    ·    safe $", "    ·    保险箱 $")
                + SafeboxLevels.CapacityFor(chapter+1)
                + (HotelGrowth.IsCampaign(Sim.Scale) && chapter < HotelSim.ChapterCount
                    ? "\n" + (goal > 0 ? L("After fees ", "扣佣房费 ") + BookAmount(goal) + "  →  " : L("Unlock ", "解锁 ")) + PropertyTitle((HotelScale)(chapter+1)) + "   ·   "
                        + NumberOfRooms(HotelGrowth.RoomCount((HotelScale)(chapter+1))) : ""),
                done ? Teal : claim || now ? Gold : Slate, HotelGrowth.IsCampaign(Sim.Scale) ? 94 : 72);
        }
        BuildCampaignStatus();
        AddActionButton(L("District map", "分店经营 · 查看街区地图"), OpenEmpireMap, Ink, true);
    }
}
