using System;
using System.Collections.Generic;

/// <summary>一次性复业合约。工程含批量折扣，库存先抵用，供应商直接补足缺料及代发工资。</summary>
public sealed class RecoveryQuote
{
    public readonly IReadOnlyList<int> rooms;
    public readonly int days, materialsUsed, materialsMissing, worksCost, materialsCost;
    public readonly int wages, surcharge, principal;
    private readonly int _day;

    internal RecoveryQuote(int day, List<int> targets, int days, int used, int missing,
                           int works, int materials, int wages, int principal)
    {
        _day = day;
        rooms = targets.AsReadOnly();
        this.days = days;
        materialsUsed = used;
        materialsMissing = missing;
        worksCost = works;
        materialsCost = materials;
        this.wages = wages;
        this.principal = principal;
        surcharge = principal - works - materials - wages;
    }

    internal bool Matches(RecoveryQuote other)
    {
        if (other == null || _day != other._day || days != other.days || rooms.Count != other.rooms.Count
            || materialsUsed != other.materialsUsed || materialsMissing != other.materialsMissing
            || worksCost != other.worksCost || materialsCost != other.materialsCost
            || wages != other.wages || principal != other.principal) return false;
        for (int i = 0; i < rooms.Count; i++)
            if (rooms[i] != other.rooms[i]) return false;
        return true;
    }
}

public sealed partial class HotelSim
{
    public const int RecoveryRoomCount = 6;
    private const RenovationPlanKind RecoveryPlan = RenovationPlanKind.Standard;

    // 工程款和代发工资分开加 15%，分项向上取整。长时间欠薪也不允许总额溢出。
    private static long RecoveryInvoice(long amount) => (amount * 115 + 99) / 100;

    /// <summary>传入按实时估值和信用计算的普通借款可用额。报价不占用材料、不结薪、不派工。</summary>
    public bool TryQuoteRecovery(int availableCredit, out RecoveryQuote quote)
    {
        quote = null;
        if (Journey.State.recoverySigned || Journey.State.recoveryPrincipal != 0
            || availableCredit != 0 || Cash != 0 || Safebox.Balance != 0 || Overflow.Balance != 0
            || Payroll.Owed <= 0 || ActiveStayCount != 0 || Clearing.Count != 0
            || Renovations.Active.Count != 0 || Rooms.BlockedCount != Rooms.Count) return false;
        // 周付尚未到期的预提工资不能单独触发复业。
        if (Payroll.Cycle == PayrollCycle.Weekly && Payroll.DaysAccrued < PayrollAccount.DaysPerPayCycle
            && !PayrollWasDueToday && !Payroll.IsPaydayOn(Clock.CurrentDay)) return false;
        foreach (var item in Furniture.All)
            if (item.IsUnderRepair) return false;

        // 全部封房才允许签约，废房、在住房以及仍能周转的脏房都不符合。
        var targets = new List<int>();
        for (int i = 0; i < Rooms.Count; i++)
        {
            int number = Rooms.Peek(i).number;
            if (HasOpeningWarranty(number) || !CanRenovateRoom(number, RecoveryPlan)
                || !PreviewRenovation(number, RecoveryPlan).hasEssentials) continue;
            targets.Add(number);
        }
        if (targets.Count < RecoveryRoomCount) return false;
        targets.Sort();
        targets.RemoveRange(RecoveryRoomCount, targets.Count - RecoveryRoomCount);

        var plan = RenovationPlan.For(RecoveryPlan);
        int required = RenovationPricing.MaterialCostFor(plan, RecoveryRoomCount);
        int used = Math.Min(Materials.Stock, required);
        int missing = required - used;
        int works = QuoteRenovation(RecoveryPlan, RecoveryRoomCount);
        long materials = (long)missing * Materials.UnitPrice;
        if (materials < 0 || materials > int.MaxValue) return false;
        long total = RecoveryInvoice(works + materials) + RecoveryInvoice(Payroll.Owed);
        if (total > int.MaxValue) return false;
        quote = new RecoveryQuote(Clock.CurrentDay, targets, RenovationPricing.BlockDaysFor(plan, RecoveryRoomCount),
                                  used, missing, works, (int)materials, Payroll.Owed, (int)total);
        return true;
    }

    /// <summary>成功时调用方必须立即把 addedPrincipal 记入贷款余额一次，不发放现金。失败无副作用。</summary>
    public bool TrySignRecovery(int availableCredit, RecoveryQuote quote, out int addedPrincipal)
    {
        addedPrincipal = 0;
        if (quote == null || !TryQuoteRecovery(availableCredit, out var current) || !current.Matches(quote))
            return false;
        if (!Materials.TryConsume(current.materialsUsed)) return false;

        WagesPaidLastTime = Payroll.Pay(current.wages, Payroll.IsPaydayOn(Clock.CurrentDay)).paid;
        Renovations.Enqueue(RenovationPlan.For(RecoveryPlan), new List<int>(current.rooms));
        foreach (int number in current.rooms) Rooms.AddFlags(number, RoomFlags.Renovating);
        Journey.State.recoverySigned = true;
        Journey.State.recoveryPrincipal = addedPrincipal = current.principal;
        RefreshCapacityForHorizon();
        return true;
    }
}
