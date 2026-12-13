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
        int baseLimit = economy.CreditLimit(Sim.Rooms.OpenRoomCount, Sim.Journey.State.renovated.Count);
        int available = Sim.Credit.BorrowingLimitFor(baseLimit);
        AddInfoCard(L("BANK CREDIT LINE", "银行授信 · 扩张资金"),
            L("Hotel value $", "酒店估值 $") + economy.ComputeHotelValue(Sim.Rooms.OpenRoomCount, Sim.Journey.State.renovated.Count)
            + L(" · available new credit $", " · 可新增借款 $") + available
            + "\n" + L("Credit ", "信用 ") + Sim.Credit.Score + "/100"
            + L(". Loans add cash and debt; interest accrues daily.", "。借款同时增加现金和债务，利息按日累计。"), Gold, 110);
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
                        int current = Sim.Credit.BorrowingLimitFor(economy.CreditLimit(Sim.Rooms.OpenRoomCount, Sim.Journey.State.renovated.Count));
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
