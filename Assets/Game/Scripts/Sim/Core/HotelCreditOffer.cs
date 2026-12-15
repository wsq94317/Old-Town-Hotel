using System;

// Both allowances are subject to the same property ceiling. Only the unused
// part of the working-capital line can be secured against non-operating rooms.
public readonly struct HotelCreditOffer
{
    public readonly int ordinary, workingCapital;
    public int Total => ordinary + workingCapital;

    internal HotelCreditOffer(int ordinary, int workingCapital)
    {
        this.ordinary = ordinary;
        this.workingCapital = workingCapital;
    }
}

public sealed partial class HotelSim
{
    public const int WorkingCapitalCeiling = 10000;

    public const int InstallmentCap = 150;
    public const int GrowthCashReserve = 6000;

    // A move from the ledger must keep the bank terms of the day just closed.
    // Older reports with no property record retain the original ceiling.
    public HotelScale InstallmentProperty => _payrollDay > 0 ? Journey.State.settledProperty : Scale;
    public bool CanChooseInstallments => HotelGrowth.IsCampaign(Scale) && Scale != HotelScale.LaneInn;
    public bool KeepSmallInstallments => CanChooseInstallments && Journey.State.keepSmallInstallments;

    public int GrowthInstallmentLimit
    {
        get
        {
            var property = InstallmentProperty;
            if (!CanChooseInstallments || property <= HotelScale.LaneInn || property > Scale) return InstallmentCap;
            return HotelGrowth.RoomCount(property) * InstallmentCap / HotelGrowth.RoomCount(HotelScale.LaneInn);
        }
    }

    public bool SetSmallInstallments(bool enabled)
    {
        if (!CanChooseInstallments || KeepSmallInstallments == enabled) return false;
        Journey.State.keepSmallInstallments = enabled;
        return true;
    }


    public int OperatingProfit(int capitalisedInterest) =>
        LastSettlement.NetProfit - WagesAccruedToday - Math.Max(0,capitalisedInterest);

    // The clock already shows the next day. Always use the settlement on the
    // ledger, not the amount left in the safe after the player collected it.
    public int SuggestedInstallment(int balance, int capitalisedInterest,
        bool delegated = false, bool afterRecovery = false, bool? previewSmall = null)
    {
        if (balance <= 0 || _payrollDay <= 0 || Credit.PaidToday) return 0;
        int funds = Cash + Safebox.Balance;
        if (!HotelGrowth.IsCampaign(Scale))
        {
            int basis = delegated ? LastSettlement.NetProfit - WagesAccruedToday : LastSettlement.netToSafebox;
            return Math.Min(funds, DebtPolicy.ScheduledRepaymentFor(balance,basis,funds,InstallmentCap));
        }

        // Changing payroll frequency or paying first cannot increase the
        // recommendation. The forecast may include recoverable overflow, but
        // an actual payment must never draw on uncollected overflow.
        if (afterRecovery) funds += Overflow.Recoverable;
        int spare = Math.Max(0,funds - Payroll.Owed);
        // The normal small installment still applies when cash is low. Only
        // extra principal may draw on the surplus above the working reserve.
        int cap = InstallmentCap;
        if (!(previewSmall ?? KeepSmallInstallments))
            cap = Math.Min(GrowthInstallmentLimit, Math.Max(cap, spare - GrowthCashReserve));
        return Math.Min(spare, DebtPolicy.ScheduledRepaymentFor(balance,
            OperatingProfit(capitalisedInterest), spare, cap));
    }

    public HotelCreditOffer CreditOffer(int propertyLimit, int operatingLimit)
    {
        if (RecoveryCreditLocked || propertyLimit <= 0) return default;
        int maximum = Credit.BorrowingLimitFor(propertyLimit);
        int ordinary = Math.Min(maximum, Credit.BorrowingLimitFor(operatingLimit));
        int unspent = Math.Max(0, Credit.BorrowingLimitFor(WorkingCapitalCeiling)
            - Math.Max(0, Journey.State.workingCapitalDrawn));
        return new HotelCreditOffer(ordinary, Math.Min(maximum - ordinary, unspent));
    }

    public bool RecordCreditDraw(HotelCreditOffer offer, int amount)
    {
        if (amount <= 0 || amount > offer.Total || RecoveryCreditLocked) return false;
        int bridge = Math.Max(0, amount - offer.ordinary);
        if (bridge > Math.Max(0, Credit.BorrowingLimitFor(WorkingCapitalCeiling) - Journey.State.workingCapitalDrawn))
            return false;
        Journey.State.workingCapitalDrawn += bridge;
        return true;
    }

    public void RecordPrincipalPayment(int paid)
    {
        if (paid <= 0) return;
        int first = Math.Min(Math.Max(0, Journey.State.recoveryPrincipal), paid);
        OffsetRecoveryPrincipal(first);
        Journey.State.workingCapitalDrawn = Math.Max(0, Journey.State.workingCapitalDrawn - (paid - first));
    }
}
