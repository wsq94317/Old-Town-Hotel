using UnityEngine;

public sealed partial class WorldManagementHud
{
    private string InstallmentTerms(int limit, bool small)
    {
        if (small || limit <= HotelSim.InstallmentCap)
            return L("Keep wages in reserve. Pay 35% of profit after wages and interest, up to $150. Allow $10 on a loss if funds permit.",
                "先留待付工资，再按扣除工资和利息后的净利还 35%，最多 $150。亏损时有余款仍建议还 $10。");
        return L("Reserve wages. Pay 35% of profit up to ", "预留工资后，按净利还 35%，最多 ") + BookAmount(limit)
            + L(". Above $150, keep ", "。多还时（超过 $150）须留 ") + BookAmount(HotelSim.GrowthCashReserve)
            + L(". Allow $10 on a loss when possible.", " 周转金。亏损时有余款仍建议还 $10。");
    }

    private static string PlanName(bool small) =>
        small ? L("Small payments", "小额还款") : L("Scale with hotel", "随规模还款");

    private void SwitchPaymentLimit(bool small, bool morning)
    {
        if (Sim == null || !Sim.CanChooseInstallments || Sim.KeepSmallInstallments == small) return;
        if (morning)
        {
            if (_hudMode != WorldHudMode.MorningReport || _morningPage != MorningPage.Payments) return;
        }
        else if (_hudMode != WorldHudMode.Operations || !_drawerOpen || _tab != DeskTab.Overview ||
                 _hotelPage != 2 || _reviewLoan != 0) return;
        if (!Sim.SetSmallInstallments(small)) return;
        ShowToast(PlanName(small) + L("    ·    No money moved", "    ·    未扣款"));
        SaveRevival();
    }

    private void AddInstallmentChoice(int loan, int interest, int pay)
    {
        int limit = Sim.GrowthInstallmentLimit;
        if (limit <= HotelSim.InstallmentCap || Sim.Credit.PaidToday || loan <= 0) return;
        bool small = Sim.KeepSmallInstallments;
        int alt = Sim.SuggestedInstallment(loan,interest,previewSmall:!small);
        if (!_reportSettings && alt == pay) return;
        var row = ReportRow("InstallmentChoice",64);
        BookLine(row,"Limit",PlanName(small) + "   ·   " + BookAmount(pay),0,26,3,166,14,BookInk,true);
        BookLine(row,"Auto",L("Also applies while away", "同时用于托管期间"),26,25,3,165,13,BookMuted);
        CreateButton("BankPlan",row,out var rect,out var text, alt != pay
            ? L("Switch to ", "改为 ") + BookAmount(alt)
            : L("Use ", "改用 ") + PlanName(!small),Teal,() => SwitchPaymentLimit(!small,true));
        SetAnchors(rect,Vector2.one,Vector2.one,new Vector2(-158,-50),new Vector2(-2,-2));
        FitLine(text,11,15);
        BookDivider(row);
    }

    private void AddFinancePlan()
    {
        if (!Sim.CanChooseInstallments) return;
        bool small = Sim.KeepSmallInstallments;
        int limit = Sim.GrowthInstallmentLimit;
        AddInfoCard(PlanName(small) + L("    ·    Ledger and auto pay", "    ·    晨报与托管"),
            InstallmentTerms(limit,small), BookInk, 104);
        BatchButton("FinancePlan",L("Switch to ", "改用 ") + PlanName(!small)
            + L("    ·    Cap ", "    ·    上限 ") + BookAmount(small ? limit : HotelSim.InstallmentCap),
            () => SwitchPaymentLimit(!small,false), Teal);
    }

    private static string BankReceipt(int paid, int interest, int remaining)
    {
        if (remaining <= 0) return L("Debt cleared    ·    Final payment ", "已还清贷款    ·    最后一笔 ") + BookAmount(paid);
        int reduction = paid - interest;
        return L("Paid ", "已还 ") + BookAmount(paid)
            + L("    ·    Interest ", "    ·    利息 ") + BookAmount(interest)
            + (reduction >= 0 ? L("    ·    Debt down ", "    ·    债务减少 ")
                              : L("    ·    Debt up ", "    ·    债务增加 ")) + BookAmount(Mathf.Abs(reduction));
    }
}
