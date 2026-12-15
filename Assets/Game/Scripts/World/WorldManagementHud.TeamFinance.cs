using System.Collections.Generic;
using UnityEngine;

public sealed partial class WorldManagementHud
{
    // A signed amount is a preview only. Morning scheduled repayments have
    // their own receipt and are independent of these optional transactions.
    private void BuildFinanceActions()
    {
        var bank = FindFirstObjectByType<EconomySystem>();
        if (bank == null || bank.Loan == null)
        {
            AddInfoCard(L("Bank unavailable", "贷款账户不可用"), L("Try again later.", "请稍后再试。"), Coral, 72);
            return;
        }
        var loan = bank.Loan;
        int debt = loan.Balance;
        int available = Sim.Cash + Sim.Safebox.Balance;
        int owed = Sim.Payroll.Owed;
        var offer = bank.CurrentOffer();
        int credit = offer.Total;
        string wages = L("Wages ", "待发工资 ") + BookAmount(owed);
        string afterPay = available >= owed ? L("   ·   After payroll ", "   ·   预留后剩 ") + BookAmount(available-owed)
            : L("   ·   Short ", "   ·   发薪还缺 ") + BookAmount(owed-available);
        AddInfoCard(L("Debt  ", "贷款余额  ") + BookAmount(debt) + L("   ·   Daily interest ", "   ·   每日利息 ") + BookAmount(loan.InterestFor(debt)),
            L("Cash + safe ", "现金和保险箱 ") + BookAmount(available) + "\n" + wages + afterPay,
            owed > available ? Coral : BookInk, 94);
        int preview = _reviewLoan;
        if (preview != 0 && preview <= credit && -preview <= Mathf.Min(available,debt) && preview <= int.MaxValue-debt)
        {
            int next = debt+preview;
            int funds = available+preview;
            bool draw = preview > 0;
            AddInfoCard((draw ? L("Borrow ", "新增借款 ") : L("Repay early ", "提前还款 ")) + BookAmount(Mathf.Abs(preview)),
                L("New balance  ", "操作后债务  ") + BookAmount(next) + L("   ·   Daily interest ", "   ·   每日利息 ") + BookAmount(loan.InterestFor(next))
                + "\n" + L("Funds  ", "可用资金  ") + BookAmount(available) + " → " + BookAmount(funds)
                + "\n" + (funds < owed ? L("Payroll still short ", "发薪仍缺 ") + BookAmount(owed-funds)
                    : L("After payroll ", "预留工资后剩余 ") + BookAmount(funds-owed)),
                funds < owed || draw ? Coral : Teal, 120);
            BatchButton("CreditAccept", (draw ? L("Confirm borrowing ", "确认借款 ") : L("Confirm payment ", "确认提前偿还 "))
                + BookAmount(Mathf.Abs(preview)), () =>
            {
                if (!_drawerOpen || _tab != DeskTab.Overview || _hotelPage != 2 || _reviewLoan != preview) return;
                _reviewLoan = 0;
                bool same = bank.Loan == loan && loan.Balance == debt && owed == Sim.Payroll.Owed
                    && Sim.Cash + Sim.Safebox.Balance == available;
                if (same && (draw ? bank.Borrow(preview) == preview : bank.RepayLoan(-preview) == -preview))
                {
                    ShowToast((draw ? L("Loan deposited  ", "借款已到账  ") : L("Repaid  ", "已提前偿还  ")) + BookAmount(Mathf.Abs(preview)));
                    SaveRevival();
                }
                else
                {
                    ShowToast(L("Terms changed. Please review.", "条件有变，请重新核对。"));
                    ForceDrawerRefresh();
                }
            }, draw || funds < owed ? Coral : Teal);
            BatchButton("CreditCancel", L("Cancel  ·  Keep funds unchanged", "取消  ·  保持原状"),
                () => { _reviewLoan = 0; ForceDrawerRefresh(); }, Ink);
            return;
        }
        _reviewLoan = 0;

        if (debt == 0)
        {
            int day = Sim.Journal.debtClearedDay;
            AddInfoCard(day > 0 ? L("Loan paid off    ·    ", "还清贷款    ·    ") + JournalDate(day)
                : L("Debt free", "已无贷款"),
                day > 0 ? L("The brass key on the till marks your first payoff. No loan interest is due.",
                    "前台收银机挂上了首次还清贷款的金钥匙。现在每天无需支付贷款利息。")
                : L("No loan interest is due.", "现在每天无需支付贷款利息。"),Teal,80);
        }

        string detail = Sim.RecoveryCreditLocked
            ? L("Rescue advance included in debt. Repay ", "复业合约已计入贷款，还需归还 ") + BookAmount(Sim.Journey.State.recoveryPrincipal)
                + L(" to unlock borrowing.", " 才能恢复授信。")
            : L("Operating value ", "在营估值 ") + BookAmount(bank.OperatingValue()) + L("   ·   Credit ", "   ·   信用 ") + Sim.Credit.Score + "/100"
                + "\n" + L("Standard ", "普通 ") + BookAmount(offer.ordinary) + L("   ·   Working capital ", "   ·   周转 ") + BookAmount(offer.workingCapital)
                + L("\nWorking rooms back loans. Bridge credit is capped at $10,000.",
                    "\n普通额度按可运营房间算。周转额度随信用变化，最高 $10,000。");
        AddInfoCard(L("Available credit  ", "当前可借  ") + BookAmount(credit), detail, Gold, 108);
        if (credit > 0) Amounts(true, credit, new[] {500,2000,10000});
        if (debt > 0 && available > 0) Amounts(false, debt, new[] {100,500,2000});
        if (debt > 2000 && available - owed >= debt)
            BatchButton("ReviewPayoff",L("Review full repayment   ·   ", "核对全部还清   ·   ") + BookAmount(debt),
                () => {
                    if (!_drawerOpen || _tab != DeskTab.Overview || _hotelPage != 2 || _reviewLoan != 0 ||
                        bank.Loan != loan || loan.Balance != debt || Sim.Cash + Sim.Safebox.Balance - Sim.Payroll.Owed < debt) return;
                    _reviewLoan = -debt;
                    _drawerScrollReset = true;
                    ForceDrawerRefresh();
                },Teal);
        if (debt > 0) AddFinancePlan();
        if (Sim.NeedsRecovery)
            BatchButton("ReturnToRecovery", L("Back to recovery", "返回复业方案"), () => ChangePage(0), Ink);

        void Amounts(bool borrow, int cap, int[] options)
        {
            AddSection(borrow ? L("Borrow", "借款") : L("Early repayment", "提前还款"),
                borrow ? L("Preview interest before borrowing.", "先核对利息和借后余额，确认才到账。")
                    : L("Preview remaining funds. Cash first, then safe.", "先看还款后余额。先用现金，不足时用保险箱。"));
            var row = CreateEmployeeActionRow();
            var offered = new HashSet<int>();
            foreach (int amount in options)
            {
                int sum = Mathf.Min(amount,cap);
                if (!offered.Add(sum)) continue;
                int change = borrow ? sum : -sum;
                BatchChoice(row,(borrow ? "Borrow" : "Repay") + sum,BookAmount(sum), () =>
                {
                    _reviewLoan = change;
                    _drawerScrollReset = true;
                },false, borrow ? sum <= int.MaxValue-debt && sum <= int.MaxValue-available : available >= sum);
            }
        }
    }
}
