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
