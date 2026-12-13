using System.Collections.Generic;
using UnityEngine;

public sealed partial class WorldManagementHud
{
    private StaffMember _confirmDismiss;

    private void BuildEmployeeActions()
    {
        AddSection(L("PEOPLE & MORALE", "员工管理 · 士气与去留"),
            L("Raises increase future payroll. Keep at least one employee in each service role.",
                "加薪将增加之后的工资；每个服务岗位至少保留一名员工。"));
        var economy = FindFirstObjectByType<EconomySystem>();
        if (economy == null) return;
        foreach (var member in new List<StaffMember>(economy.Payroll.Roster))
        {
            if (member.Role == StaffRole.Manager) continue;
            var captured = member;
            AddEmployeeVisualCard(captured);
            var actions = CreateEmployeeActionRow();
            AddEmployeeAction(actions, L("LOCATE", "定位"), () => {
                var agents = FindObjectsByType<StaffAgent>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                foreach (var agent in agents) if (ReferenceEquals(agent.Member, captured)) {
                    SetDrawerOpen(false); FocusWorldPoint(agent.transform.position); return;
                }
                ShowToast(L("Off shift: this employee has left the hotel.", "该员工已下班离场。"));
            }, Ink, true);
            AddEmployeeAction(actions, L("RAISE +$5", "加薪 +$5"), () => {
                economy.GiveRaise(captured, captured.DailyWage + 5);
                ShowToast(L("Raise agreed. Morale improved; future payroll is higher.", "加薪已执行，士气提升，之后工资支出增加。"));
                ForceDrawerRefresh();
            }, Ink, true);
            AddEmployeeAction(actions, _confirmDismiss == captured ? L("CONFIRM", "确认解雇") : L("DISMISS", "解雇"), () => {
                if (_confirmDismiss != captured) { _confirmDismiss = captured; ForceDrawerRefresh(); return; }
                if (CountStaff(captured.Role) <= 1) return;
                economy.FireStaff(captured); _confirmDismiss = null;
                ShowToast(L("Employee dismissed. They will leave through the lobby.", "已解除雇佣，员工将从大堂离场。"));
                ForceDrawerRefresh();
            }, Coral, CountStaff(captured.Role) > 1);
        }
    }

    private void BuildBorrowingActions()
    {
        var economy = FindFirstObjectByType<EconomySystem>();
        if (economy == null || economy.Loan == null) return;
        if (Sim.RecoveryCreditLocked)
        {
            AddInfoCard(L("RECOVERY ADVANCE", "复业合约还款中"),
                L("Repay $", "再偿还 $") + Sim.Journey.State.recoveryPrincipal
                + L(" to unlock normal borrowing. This is included in total debt.", " 后恢复普通借款。该金额已计入总债务。"), Gold, 86);
            return;
        }
        var offer = economy.CurrentOffer();
        int available = offer.Total;
        AddInfoCard(L("BANK CREDIT · AVAILABLE $", "银行授信 · 可新增借款 $") + available,
            L("Operating value $", "在营估值 $") + economy.OperatingValue()
            + L(" · credit ", " · 信用 ") + Sim.Credit.Score + "/100"
            + "\n" + L("Normal $", "普通 $") + offer.ordinary + L(" · working capital $", " · 周转 $") + offer.workingCapital
            + "\n" + L("Only working rooms back normal loans. The credit-adjusted bridge is capped at $10,000.",
                "普通额度按可运营房间核算。故障和在建房仅支持周转，周转上限 $10,000，受信用影响。"), Gold, 130);
        var amounts = new HashSet<int>();
        foreach (int target in new[] { 500, 2000, 10000 })
        {
            int amount = Mathf.Min(target, available);
            if (amount <= 0 || !amounts.Add(amount)) continue;
            int captured = amount;
            if (_reviewLoan == amount)
            {
                int extra = Mathf.CeilToInt(amount * (float)economy.Loan.DailyInterestRate);
                AddPlanButton(L("CONFIRM LOAN $", "确认新增借款 $") + amount,
                    L("Debt after $", "借后总债务 $") + (economy.Loan.Balance + amount)
                    + L(" · added daily interest about $", " · 每日新增利息约 $") + extra,
                    () => {
                        if (_reviewLoan != captured) return;
                        _reviewLoan = 0;
                        int current = economy.CurrentOffer().Total;
                        if (captured > current || economy.Borrow(captured) != captured)
                        {
                            ShowToast(L("Terms changed. Please review.", "额度有变，请重新查看。"));
                            ForceDrawerRefresh();
                            return;
                        }
                        ShowToast(L("Loan deposited. Interest accrues daily.", "借款已到账，利息按日累计。"));
                        SaveRevival();
                    }, Coral, true);
                AddActionButton(L("CANCEL LOAN", "取消借款"), () => { _reviewLoan = 0; ForceDrawerRefresh(); }, Ink, true);
            }
            else AddActionButton(L("REVIEW LOAN $", "查看借款 $") + amount, () => {
                _reviewLoan = captured;
                ForceDrawerRefresh();
            }, Ink, true);
        }
    }
}
