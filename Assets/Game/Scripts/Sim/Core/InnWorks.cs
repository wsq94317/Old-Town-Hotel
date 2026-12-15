// The neighbourhood workshop supplies the same fit-out at each chapter.
// The campaign discount only applies to labour. Bulk orders must never
// cost less than stripping the finished furniture and selling it back.
public sealed partial class HotelSim
{
    // One repair team serves the four shuttered rooms of the inn. Each
    // contract hands over the complete order, including cleaning and checks.
    public const int WorkshopMinutes = 90;

    public int WorkshopDue(ReclaimPlanKind? kind, int count = 1)
    {
        if (Scale != HotelScale.LaneInn || kind != ReclaimPlanKind.PatchUp || count < 1 || count > 4)
            return 0;
        int start = Clock.CurrentMinute;
        foreach (var work in Renovations.Active)
            start = System.Math.Max(start, work.workshopDue);
        return start + WorkshopMinutes * count;
    }

    public static bool OpensToday(int due) => due > 0 && due < SimClock.DayEndMinute;

    private void AdvanceWorkshop()
    {
        while (Renovations.FinishWorkshop(Clock.CurrentMinute) is SimRenovationJob job)
        {
            CompleteReclaim(job, daytime: true);
            RefreshCapacityForHorizon();
        }
    }

    public ReclaimPlan RestorationTerms(ReclaimPlanKind kind)
    {
        if (!HotelGrowth.IsCampaign(Scale)) return ReclaimPlan.For(kind);
        return kind switch
        {
            ReclaimPlanKind.PatchUp => new ReclaimPlan(kind, 150, 1, Scale == HotelScale.LaneInn ? 1 : 3, true, false),
            ReclaimPlanKind.Refit => new ReclaimPlan(kind, 560, 3, 2, false, false),
            _ => new ReclaimPlan(kind, 1680, 5, 1, false, true)
        };
    }

    public RenovationPlan RenovationTerms(RenovationPlanKind kind)
    {
        if (!HotelGrowth.IsCampaign(Scale)) return RenovationPlan.For(kind);
        return kind switch
        {
            RenovationPlanKind.Economy => new RenovationPlan(kind, RoomTier.Basic, 210, 1, 2),
            RenovationPlanKind.Standard => new RenovationPlan(kind, RoomTier.Basic, 460, 2, 1),
            _ => new RenovationPlan(kind, RoomTier.Better, 1500, 5, 2)
        };
    }

    private int WorkshopPrice(int price, int count, int quote)
    {
        if (count <= 0 || !HotelGrowth.IsCampaign(Scale)) return quote;
        return System.Math.Max(quote, SimMath.RoundToInt(price * count * 0.70f));
    }

    public bool Refurnishes(ReclaimPlanKind kind) =>
        HotelGrowth.IsCampaign(Scale) && !RestorationTerms(kind).keepsOldFurniture;

    public RoomTier HandoverBand(int room, ReclaimPlanKind? restore, RenovationPlanKind renovation)
    {
        RoomTier current = Rooms.At(room).tier;
        RoomTier candidate = restore.HasValue
            ? restore.Value == ReclaimPlanKind.FullFit ? RoomTier.Better
              : restore.Value == ReclaimPlanKind.Refit ? RoomTier.Basic : RoomTier.Old
            : PreviewRenovation(room, renovation).recommendedBand;
        return candidate > current ? candidate : current;
    }

    public bool SetHandoverListing(int room, int jobId, bool raise)
    {
        var job = Renovations.JobFor(room);
        if (job == null || job.jobId != jobId || !Rooms.Contains(room)) return false;
        if (!raise) job.relist.Remove(room);
        else if (!job.relist.Contains(room)) job.relist.Add(room);
        return true;
    }

    private void ApplyHandoverRate(SimRenovationJob job, int room)
    {
        if (!job.relist.Contains(room) || !Furniture.RequiredFurnitureWorking(room)) return;
        var offered = RenovationPreview.RecommendFor(DeliveredQualityOf(room));
        if (offered > Rooms.At(room).tier) SetPriceBand(room, offered);
    }
}
