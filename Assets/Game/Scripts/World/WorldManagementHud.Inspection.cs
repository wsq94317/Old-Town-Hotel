using UnityEngine;

public sealed partial class WorldManagementHud
{
    private bool RecheckAffordable => Sim.CanRecheck &&
        (Sim.HasOpeningWarranty(Sim.Inspection.recheckRoom) || Sim.Materials.Stock >= HotelSim.RecheckMaterials);

    private void AddInspectionSetback(ChapterInspection check)
    {
        int n = check.recheckRoom != 0 ? check.recheckRoom : check.blockedRoom;
        bool wing = check.openBefore >= Sim.OperatingTarget(check.chapter);
        int before = wing ? check.openBefore : check.refitBefore;
        int after = wing ? check.openAfter : check.refitAfter;
        int target = wing ? Sim.OperatingTarget(check.chapter) : Sim.RefitTarget(check.chapter);
        string result = (wing ? L("Operating ", "可运营 ") : L("Active refits ", "翻新在营 "))
            + before + " → " + after + L("   /   Need ", "   ·   验收需要 ") + target + L("", " 间");
        string problem = n + (check.lostCount == 1 ? L("  ·  Overnight fault", " 房  ·  夜间故障")
            : L(" and others off sale overnight  ·  ", " 等房间夜间故障  ·  共 ") + check.lostCount + L("", " 间"));
        if (!Sim.CanRecheck)
        {
            AddMorningInfo(problem, result + L("\nRepair or open more rooms. Next check tonight.",
                "\n开门后检查故障或多清理几间，今晚再次验收。"), Coral, 94);
            return;
        }
        bool warranty = Sim.HasOpeningWarranty(n);
        int cost = warranty ? 0 : HotelSim.RecheckMaterials;
        int stock = Sim.Materials.Stock;
        if (stock < cost)
        {
            AddMorningInfo(problem, result + "\n" + L("Need ", "抢修需 ") + cost + L(" materials. In stock ", " 份材料，库存 ") + stock
                + L(". Try again tonight.", " 份。今晚可再验收。"), Coral, 96);
            return;
        }
        string offer = warranty ? L("Use one free warranty", "使用一次首间房免费保修")
            : L("Materials  ", "材料库存  ") + stock + " → " + (stock-cost) + L("   ·   Cash $0", "   ·   无需现金");
        string line = _reviewRecheck ? L("Age unchanged. Clean and inspect before sale.", "保留家具磨损，修好后打扫验房才能卖。")
            : L("Pass to raise safe limit ", "复验通过可提高保险箱上限  ") + BookAmount(Sim.Safebox.Capacity)
                + " → " + BookAmount(Sim.NextSafeCapacity);
        AddMorningInfo(problem, result + "\n" + offer + "\n" + line, Coral, 111);
        if (!_reviewRecheck)
        {
            AddMorningAction(L("Review repair  ·  ", "查看抢修方案  ·  ") + n + L("", " 房"), () =>
            {
                if (check != Sim.Inspection || !RecheckAffordable) return;
                _reviewRecheck = true;
                ForceAllRefresh();
            }, Teal, true, "ReviewRepair");
            return;
        }

        AddMorningAction(warranty ? L("Use warranty and reinspect","确认使用保修并复验")
            : L("Confirm repair and recheck  ·  Use ", "确认抢修并复验  ·  消耗材料 ") + cost, () =>
        {
            if (!_reviewRecheck || _morningPage != MorningPage.Review || _hudMode != WorldHudMode.MorningReport
                || HotelSimSceneBridge.Instance == null || !HotelSimSceneBridge.Instance.AwaitingMorningReport
                || !Sim.TryRecheck(check, warranty)) return;
            HotelSimSceneBridge.Instance.FinishClearingInScene(FindRoomEntity(n));
            _reviewRecheck = false;
            _reportReceipt.text = n + L(" repaired. ", " 房已修好，") + (warranty ? L("Warranty used.", "已使用免费保修。")
                : L("Materials left  ", "剩余材料 ") + Sim.Materials.Stock + L("", " 份。"));
            SaveRevival();
        }, Teal, true, "ConfirmRepair");
        AddMorningAction(L("Back  ·  Keep supplies", "返回  ·  暂不抢修"),
            () => { _reviewRecheck = false; ForceAllRefresh(); }, Ink, true, "CancelRepair");
    }

    private void AddInspectionSeal(ChapterInspection check)
    {
        int level = check.chapter;
        bool claimed = Sim.Safebox.Level > level;
        int open = check.openAfter + (check.rechecked ? 1 : 0);
        int improved = check.refitAfter + (check.rechecked && Sim.Journey.State.renovated.Contains(check.recheckRoom) ? 1 : 0);
        string verdict = check.rechecked ? L("Recheck passed", "复验通过") : L("Passed", "验收通过");
        string title = L("Chapter ", "第 ") + level + L("  ·  ", " 章  ·  ") + ChapterName(level);
        string progress = open >= Sim.OperatingTarget(level)
            ? L("Operating  ", "可运营  ") + open + "/" + Sim.OperatingTarget(level)
            : L("Active refits  ", "翻新在营  ") + improved + "/" + Sim.RefitTarget(level);
        bool note = check.rechecked && claimed;
        var seal = ReportRow("ChapterAward", note ? 152 : 125);
        var plate = CreatePanel("Plate", seal, BookInk);
        Stretch(plate);
        BookLine(plate,"Chapter",title,6,26,15,14,15,BookPaper,true);
        BookLine(plate,"Verdict",verdict + "    ·    " + progress,33,35,15,14,21,Hex("#FFDD93"),true);
        string benefit = claimed ? L("Safe now holds ", "保险箱容量已升至 ") + BookAmount(Sim.Safebox.Capacity)
            : L("Claim extra space before tonight's receipts.", "领取扩容后，今晚能存下更多回款。");
        if (claimed) benefit += L("   ·   Keys on display  ", "   ·   前台金钥匙  ") + (Sim.Safebox.Level-1) + "/" + HotelSim.ChapterCount;
        BookLine(plate,"Benefit",benefit,70,23,15,15,14,BookPaper,true);
        string next = check.rechecked && !claimed ? check.recheckRoom + L(" repaired. Still needs housekeeping.", " 房已修好，等待打扫验房。")
            : claimed && Sim.CanExpandHotel ? ExtensionPromise()
            : claimed && Sim.AwaitingRoomSales ? SalesObjective()
            : claimed && !Sim.AllChaptersDone ? L("Next   ·   ", "下一章  ·  ") + ChapterName() + L("   ·   Operate ", "  ·  运营 ") + Sim.NextWingSize
                + L(" or refit ", " 或翻新 ") + Sim.NextWorkshopSize + L("", " 间")
            : claimed ? L("Check the grand reopening goals.", "开门后查看正式重开条件。") : SafeBenefit();
        BookLine(plate,"NextChapter",next,94,23,15,14,14,Hex("#D9EDD9"));
        if (note) BookLine(plate,"StillDirty",check.recheckRoom + L(" counts. Clean and inspect before sale.",
            " 房计入验收，打扫验房后才可售。"),119,23,15,14,14,Hex("#FFDD93"));
    }
}
