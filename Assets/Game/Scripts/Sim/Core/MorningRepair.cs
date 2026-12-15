using System;
using System.Collections.Generic;

public enum MorningRepairKind { Warranty, Repair, Replace, NewBed, NewBath, ReplaceBoth }

public readonly struct FixtureQuote
{
    public readonly FaultExchange? swap;
    public readonly int fee, days;
    public readonly bool repairable, inProgress;

    internal FixtureQuote(FurnitureInstance item, FurnitureKind type, FaultExchange? exchange)
    {
        swap = exchange;
        inProgress = item.IsUnderRepair;
        repairable = item.IsRepairable;
        fee = repairable ? type.repairCost : 0;
        days = inProgress ? item.repairDaysRemaining : type.repairDays;
    }

    internal bool Available(bool replace) => replace ? swap.HasValue : repairable || inProgress;
    public int Cost(bool replace) => replace ? swap.Value.Due : fee;
}

public readonly struct MorningRepair
{
    public readonly int day, room, bed, bath, cost, days, listing;
    public readonly bool warranty, recheck, canRepair, requiresReplacement;
    public readonly FaultExchange? exchange;
    public readonly FixtureQuote sleep, wash;
    public int Count => (bed != 0 ? 1 : 0) + (bath != 0 ? 1 : 0);

    internal MorningRepair(int day, int room, int bed, int bath, int cost, int days, int listing,
        bool warranty, bool recheck, bool repairable, FaultExchange? exchange, FixtureQuote sleep, FixtureQuote wash)
    {
        this.day = day;
        this.room = room;
        this.bed = bed;
        this.bath = bath;
        this.cost = cost;
        this.days = days;
        this.listing = listing;
        this.warranty = warranty;
        this.recheck = recheck;
        canRepair = repairable && cost > 0;
        requiresReplacement = !repairable;
        this.exchange = exchange;
        this.sleep = sleep;
        this.wash = wash;
    }

    // Both fittings must have a path to reopening. A repair already in
    // progress contributes time, never a second fee or a replacement.
    public bool TryOrder(MorningRepairKind choice, out int total, out int wait)
    {
        total = wait = 0;
        if (recheck) return false;
        if (warranty || choice == MorningRepairKind.Warranty)
            return warranty && choice == MorningRepairKind.Warranty;
        if (choice == MorningRepairKind.Repair)
        {
            total = cost;
            wait = days;
            return canRepair;
        }
        if (choice == MorningRepairKind.Replace)
        {
            if (!exchange.HasValue) return false;
            total = exchange.Value.Due;
            return true;
        }
        if (Count != 2 || choice < MorningRepairKind.NewBed || choice > MorningRepairKind.ReplaceBoth)
            return false;
        bool newBed = choice != MorningRepairKind.NewBath;
        bool newBath = choice != MorningRepairKind.NewBed;
        if (!sleep.Available(newBed) || !wash.Available(newBath)) return false;
        total = sleep.Cost(newBed) + wash.Cost(newBath);
        wait = Math.Max(newBed ? 0 : sleep.days, newBath ? 0 : wash.days);
        return true;
    }
}

public sealed partial class HotelSim
{
    // Only the essential fittings that prevent a sale. Decorative pieces,
    // occupied rooms and buildings under construction never enter this queue.
    public void ReadMorningRepairs(List<MorningRepair> jobs)
    {
        jobs.Clear();
        for (int i = 0; i < Rooms.Count; ++i)
        {
            var r = Rooms.Peek(i);
            if (r.state == RoomSimState.Blocked && QuoteMorningRepair(r.number, out var job)) jobs.Add(job);
        }
        jobs.Sort((a,b) => {
            if (a.recheck != b.recheck) return a.recheck ? -1 : 1;
            if (a.warranty != b.warranty) return a.warranty ? -1 : 1;
            if (a.canRepair != b.canRepair) return a.canRepair ? -1 : 1;
            if (a.listing != b.listing) return b.listing.CompareTo(a.listing);
            return a.room.CompareTo(b.room);
        });
    }

    public bool QuoteMorningRepair(int n, out MorningRepair quote)
    {
        quote = default;
        if (_payrollDay <= 0 || !Rooms.Contains(n) || Rooms.At(n).state != RoomSimState.Blocked ||
            Renovations.IsRenovating(n) || HasActiveStay(n) || Furniture.RequiredFurnitureWorking(n)) return false;
        int bed = 0, bath = 0, cost = 0, days = 0;
        bool repairable = true;
        FixtureQuote sleep = default, wash = default;
        foreach (var item in Furniture.InRoom(n))
        {
            var kind = FurnitureCatalog.Get(item.kindId);
            if (!kind.IsRequired) continue;
            // Custom rooms with duplicate slots are better handled one item at a time.
            bool sleeping = kind.slot == FurnitureSlot.Bed;
            if ((sleeping ? bed : bath) != 0) return false;
            int id = item.IsUsable ? -1 : item.instanceId;
            if (sleeping) bed = id;
            else bath = id;
            if (item.IsUsable) continue;
            var fixture = new FixtureQuote(item,kind,
                QuoteFaultExchange(n,item.instanceId,out var part) ? part : (FaultExchange?)null);
            if (sleeping) sleep = fixture;
            else wash = fixture;
            if (item.wrecked) repairable = false;
            if (item.IsRepairable) cost += kind.repairCost;
            days = Math.Max(days, item.IsUnderRepair ? item.repairDaysRemaining : kind.repairDays);
        }
        if (bed == 0 || bath == 0) return false;
        bed = Math.Max(0,bed);
        bath = Math.Max(0,bath);
        bool warranty = HasOpeningWarranty(n);
        bool review = CanRecheck && Inspection.recheckRoom == n && (warranty || Materials.Stock >= RecheckMaterials);
        FaultExchange? exchange = null;
        var single = bed > 0 ? sleep.swap : wash.swap;
        if (!warranty && (bed == 0 || bath == 0) && single.HasValue && single.Value.reopens)
            exchange = single;
        int day = Clock.CurrentDay;
        quote = new MorningRepair(day, n, bed, bath, cost, days, Pricing.PriceFor(day, Rooms.At(n).tier),
            warranty, review, repairable, exchange, sleep, wash);
        return true;
    }

    public bool ConfirmMorningRepair(MorningRepair original, MorningRepairKind kind)
    {
        if (!QuoteMorningRepair(original.room, out var q) || !q.Equals(original) || q.recheck) return false;
        if (!q.TryOrder(kind,out int cost,out _)) return false;
        if (kind == MorningRepairKind.Warranty) return UseOpeningWarranty(q.room);
        if (kind == MorningRepairKind.Replace) return TryExchangeFault(q.exchange.Value);

        // Revalidate and pay for the complete order before touching either item.
        // Repair work runs in parallel. The last successful installation can
        // release the room for cleaning only when both fixtures are usable.
        if (!TrySpendCash(cost)) return false;
        void Start(int id, FixtureQuote part, bool replace)
        {
            if (id <= 0 || !Furniture.TryGet(id,out var item)) return;
            if (replace) InstallExchange(part.swap.Value,item);
            else if (item.IsRepairable) Furniture.StartPaidRepair(item,FurnitureCatalog.Get(item.kindId));
        }
        Start(q.bed, q.sleep, kind == MorningRepairKind.NewBed || kind == MorningRepairKind.ReplaceBoth);
        Start(q.bath, q.wash, kind == MorningRepairKind.NewBath || kind == MorningRepairKind.ReplaceBoth);
        return true;
    }
}
