using System;
using System.Collections.Generic;

// One receipt per room, for the most recently handed over project. Sales
// are a breakdown of the existing ledger, never a second deposit or bonus.
[Serializable]
public sealed class RoomReceipts
{
    public int room, finishedDay;
    public bool restored, staffCleared;
    public bool paidKnown;
    public int workPaid;
    public RoomTier previous, listed;
    public int beforeRate, listedRate;
    public int firstDay, firstBill, firstFees, firstRefund;
    public int nights, sales, fees, refunds, coveredDay;
    public int lastDay, lastBill, lastFees, lastRefund;
    public int Received => sales - fees - refunds;
    public int FirstReceipt => firstBill - firstFees - firstRefund;
    public int LatestReceipt => lastBill - lastFees - lastRefund;
    public int Left => Math.Max(0, workPaid - Received);
    public bool Covered => paidKnown && workPaid > 0 && Left == 0;
    public RoomReceipts Copy() => (RoomReceipts)MemberwiseClone();

    internal void Record(int day, int amount, int commission)
    {
        if (day < finishedDay || day <= lastDay || amount <= 0) return;
        lastDay = day;
        lastBill = amount;
        lastFees = commission;
        lastRefund = 0;
        if (nights == 0)
        {
            firstDay = day;
            firstBill = amount;
            firstFees = commission;
        }
        nights++;
        sales += amount;
        fees += commission;
        if (Covered && coveredDay == 0) coveredDay = day;
    }

    internal void Refund(int day, int amount)
    {
        if (day != lastDay || amount <= 0 || lastRefund > 0) return;
        lastRefund = Math.Min(lastBill, amount);
        refunds += lastRefund;
        if (firstDay == day) firstRefund = lastRefund;
        if (!Covered) coveredDay = 0;
    }
}

public sealed partial class HotelSim
{
    public IReadOnlyList<RoomReceipts> ProjectReceipts => Journey.State.receipts;

    public RoomReceipts ReceiptsFor(int room)
    {
        var list = Journey.State.receipts;
        for (int i = list.Count - 1; i >= 0; i--)
            if (list[i].room == room) return list[i];
        return null;
    }

    // A modest tie-break for the inn's first sale, never a blocked room,
    // a rate change or an extra arrival. A paid night ends it on this project.
    public bool FirstSalePriority(int number)
    {
        if (Scale != HotelScale.LaneInn || !Rooms.Contains(number)
            || Rooms.At(number).tier != RoomTier.Old || !GuestRoomReady(Rooms.At(number))
            || (Special.room == number && RemainingWalkIns > 0 && SpecialStillValid())
            || (Postcard.invited && Postcard.visitDay == 0 && Postcard.targetRoom == number))
            return false;
        var receipt = ReceiptsFor(number);
        return receipt != null && receipt.restored && receipt.nights == 0
            && DeliveredQualityOf(number) >= DemandModel.ExpectedQualityOf(RoomTier.Old);
    }

    private void RecordHandover(int room, RoomTier previous, SimRenovationJob job = null, int index = 0, bool daytime = false)
    {
        // Attribute batch rounding to the first keys in the same order the
        // player reviewed. The room receipts always add up to the amount paid.
        int paid = 0;
        if (job != null && job.invoice > 0)
        {
            int count = job.roomNumbers.Count;
            paid = job.invoice / count + (index < job.invoice % count ? 1 : 0);
        }
        var band = Rooms.At(room).tier;
        int day = Clock.CurrentDay;
        int pricedDay = job == null || daytime ? day : day + 1;
        var list = Journey.State.receipts;
        for (int i = list.Count - 1; i >= 0; --i)
            if (list[i].room == room) list.RemoveAt(i);
        list.Add(new RoomReceipts
        {
            room = room, finishedDay = day, restored = job == null || job.isReclaim,
            staffCleared = job == null, workPaid = paid, paidKnown = job == null || job.invoice > 0,
            previous = previous, listed = band, beforeRate = Pricing.PriceFor(pricedDay, previous),
            listedRate = Pricing.PriceFor(pricedDay, band)
        });
    }

    private bool TryFundWork(int labor, int units, bool buyMissing, out int invoice, out string reason)
    {
        reason = "";
        int extra = Math.Max(0, units - Materials.Stock);
        invoice = labor + Materials.PriceFor(extra);
        if (extra > 0 && !buyMissing)
        {
            reason = "Not enough materials (" + Materials.Stock + "/" + units + "). Buy some first.";
            return false;
        }
        if (Cash < invoice)
        {
            reason = "That costs $" + invoice + " and you have $" + Cash + ".";
            return false;
        }
        if (!TryBuyMaterials(extra))
        {
            reason = "The warehouse is full.";
            return false;
        }
        Cash -= labor;
        Materials.TryConsume(units);
        return true;
    }
}
