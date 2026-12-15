/// <summary>单房工程的交付预测。挂牌由玩家设置，建议档只针对完工后新签的订单。</summary>
public readonly struct RenovationPreview
{
    public readonly float qualityBefore;
    public readonly float qualityAfter;
    public readonly RoomTier retainedBand;
    public readonly RoomTier recommendedBand;
    public readonly bool hasEssentials;

    // 与挂牌页一致。标准翻新的继承房为 15/43，百分比显示为 35%。
    public static bool MeetsQuality(float quality, RoomTier band) =>
        quality + 0.01f >= DemandModel.ExpectedQualityOf(band);

    public bool MeetsRetainedBand => hasEssentials && MeetsQuality(qualityAfter, retainedBand);
    public bool CanRaiseBand => hasEssentials && (int)recommendedBand > (int)retainedBand;

    internal RenovationPreview(float before, float after, RoomTier currentBand, bool essentials)
    {
        qualityBefore = before;
        qualityAfter = after;
        retainedBand = currentBand;
        hasEssentials = essentials;
        recommendedBand = essentials ? RecommendFor(after) : RoomTier.Old;
    }

    public static RoomTier RecommendFor(float quality) =>
        MeetsQuality(quality, RoomTier.Better) ? RoomTier.Better
        : MeetsQuality(quality, RoomTier.Basic) ? RoomTier.Basic : RoomTier.Old;
}

public sealed partial class HotelSim
{
    /// <summary>按当前家具、施工期间的手选项和室内设计预估交付。开工资格另查 CanRenovateRoom。</summary>
    public RenovationPreview PreviewRenovation(int roomNumber, RenovationPlanKind kind)
    {
        if (!Rooms.Contains(roomNumber)) return default;
        float after = Furniture.QualityAfterRenovation(roomNumber, kind, out bool essentials);
        return new RenovationPreview(DeliveredQualityOf(roomNumber), after, Rooms.At(roomNumber).tier, essentials);
    }
}
