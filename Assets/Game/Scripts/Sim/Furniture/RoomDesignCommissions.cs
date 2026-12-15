using System;
using System.Collections.Generic;

public readonly struct RoomDesignCommission
{
    public readonly int id,reward;
    public readonly string en,cn,briefEn,briefCn;
    public RoomDesignCommission(int id,int reward,string en,string cn,string briefEn,string briefCn){this.id=id;this.reward=reward;this.en=en;this.cn=cn;this.briefEn=briefEn;this.briefCn=briefCn;}
}
public static class RoomDesignCommissions
{
    public static readonly RoomDesignCommission[] All={
        new RoomDesignCommission(1,150,"First signature room","第一间特色客房","Design score 8; clean, inspected and ready.","设计评分达到 8；清洁验房并可接待。"),
        new RoomDesignCommission(2,180,"Garden escape","花园小憩","Garden green walls, fern and botanical print; ready.","花园绿墙面、盆栽蕨叶、植物画作；可接待。"),
        new RoomDesignCommission(3,220,"Business retreat","商务阅读角","Work desk, bookcase and reading lamp; ready.","办公桌、橡木书架、阅读落地灯；可接待。"),
        new RoomDesignCommission(4,250,"Old town gallery","老城私人艺廊","Jade walls, gallery painting and brass mirror; ready.","玉绿墙面、艺廊画作、黄铜圆镜；可接待。")
    };
    public static bool Meets(int id,RoomDesignPlan plan)
    {
        if(plan==null)return false;
        bool Has(int kind)=>plan.pieces.Exists(x=>x.kindId==kind);
        switch(id){case 1:return RoomDesignLedger.Score(plan)>=8;
            case 2:return plan.wallStyle==1&&Has(RoomDecorCatalog.Fern)&&Has(RoomDecorCatalog.BotanicalArt);
            case 3:return Has(FurnitureCatalog.WorkDesk)&&Has(RoomDecorCatalog.Bookcase)&&Has(RoomDecorCatalog.Lamp);
            case 4:return plan.wallStyle==5&&Has(RoomDecorCatalog.AbstractArt)&&Has(RoomDecorCatalog.Mirror);
            default:return false;}
    }
}

// A commission is earned once, on handover. Its room may have new guests or a
// different layout when the player later opens the catalogue to collect payment.
[Serializable]
public struct DesignCommissionReceipt
{
    public int commissionId;
    public int roomNumber;
}

public sealed partial class HotelSim
{
    private readonly HashSet<int> _claimedDesignCommissions = new HashSet<int>();
    private readonly Dictionary<int, int> _acceptedDesignRooms = new Dictionary<int, int>();

    // Only committed designs matching an open brief wait for inspection. Keep
    // the fixed ledger indices so the minute tick can use read-only Peek instead
    // of invalidating every room aggregate via At, or cloning all plans.
    private readonly List<int> _designInspectionIndices = new List<int>();

    public bool DesignCommissionClaimed(int id) => _claimedDesignCommissions.Contains(id);

    public int PaidDesignRewards(int room)
    {
        int total = 0;
        foreach (var c in RoomDesignCommissions.All)
            if (_claimedDesignCommissions.Contains(c.id) && _acceptedDesignRooms.TryGetValue(c.id,out var n) && n==room)
                total+=c.reward;
        return total;
    }

    public bool TryDesignBalance(int room, out long invested, out int paid)
    {
        var plan=RoomDesigns.For(room);
        paid=PaidDesignRewards(room);
        invested=plan?.designSpend ?? 0;
        return plan!=null && plan.designSpendKnown;
    }

    public int EligibleDesignRoom(int id)
    {
        RecordDesignInspections();
        return _acceptedDesignRooms.TryGetValue(id, out int room) ? room : 0;
    }

    public int ClaimableDesignCommissionCount
    {
        get
        {
            RecordDesignInspections();
            int count = 0;
            foreach (int id in _acceptedDesignRooms.Keys)
                if (!DesignCommissionClaimed(id)) count++;
            return count;
        }
    }

    public int ClaimableDesignCommissionReward
    {
        get
        {
            RecordDesignInspections();
            int reward = 0;
            foreach (var c in RoomDesignCommissions.All)
                if (_acceptedDesignRooms.ContainsKey(c.id) && !DesignCommissionClaimed(c.id)) reward += c.reward;
            return reward;
        }
    }

    private bool OpenDesignBrief(int id) =>
        !_acceptedDesignRooms.ContainsKey(id) && !DesignCommissionClaimed(id);

    private void TrackDesignInspection(int roomNumber)
    {
        for (int i = 0; i < Rooms.Count; i++)
        {
            if (Rooms.Peek(i).number != roomNumber) continue;
            _designInspectionIndices.Remove(i);
            TrackDesignAt(i);
            return;
        }
    }

    private void TrackDesignAt(int index)
    {
        var plan = RoomDesigns.For(Rooms.Peek(index).number);
        if (plan == null) return;
        foreach (var c in RoomDesignCommissions.All)
        {
            if (!OpenDesignBrief(c.id) || !RoomDesignCommissions.Meets(c.id, plan)) continue;
            _designInspectionIndices.Add(index);
            return;
        }
    }

    private void RecordDesignInspections()
    {
        for (int i = 0; i < _designInspectionIndices.Count;)
        {
            var room = Rooms.Peek(_designInspectionIndices[i]);
            if (TryAcceptDesign(room)) _designInspectionIndices.RemoveAt(i);
            else i++;
        }
    }

    // Direct check-in and replacement designs can occur between minute ticks.
    private void RecordDesignInspection(int roomNumber)
    {
        for (int i = 0; i < _designInspectionIndices.Count; i++)
        {
            var room = Rooms.Peek(_designInspectionIndices[i]);
            if (room.number != roomNumber) continue;
            if (TryAcceptDesign(room)) _designInspectionIndices.RemoveAt(i);
            return;
        }
    }

    private bool TryAcceptDesign(RoomRecord room, bool previousStayProvesHandover = false)
    {
        if (!previousStayProvesHandover && (room.state != RoomSimState.Ready || HasActiveStay(room.number)))
            return false;
        if (Renovations.IsRenovating(room.number) || !Furniture.RequiredFurnitureWorking(room.number))
            return false;

        var plan = RoomDesigns.For(room.number);
        bool waitForRepair = false;
        foreach (var c in RoomDesignCommissions.All)
        {
            if (!OpenDesignBrief(c.id) || !RoomDesignCommissions.Meets(c.id, plan)) continue;
            // A stamped plan may outlive a removed or broken desk. The business
            // brief needs the actual desk as well as the saved furniture pose.
            if (c.id == 3 && !HasWorkingDesignDesk(room.number))
            {
                waitForRepair = true;
                continue;
            }
            _acceptedDesignRooms.Add(c.id, room.number);
        }
        return !waitForRepair;
    }

    private bool HasWorkingDesignDesk(int roomNumber)
    {
        foreach (var item in Furniture.InRoom(roomNumber))
            if (item.kindId == FurnitureCatalog.WorkDesk && item.IsUsable) return true;
        return false;
    }

    private void CaptureDesignCommissionReceipts(SimState state)
    {
        RecordDesignInspections();
        state.designCommissionReceipts = new List<DesignCommissionReceipt>(_acceptedDesignRooms.Count);
        foreach (var c in RoomDesignCommissions.All)
            if (_acceptedDesignRooms.TryGetValue(c.id, out int room))
                state.designCommissionReceipts.Add(new DesignCommissionReceipt { commissionId = c.id, roomNumber = room });
    }

    private void RestoreDesignCommissionReceipts(SimState state)
    {
        _acceptedDesignRooms.Clear();
        _designInspectionIndices.Clear();
        var receipts = state.designCommissionReceipts;
        if (receipts != null)
        {
            foreach (var receipt in receipts)
            {
                if (!Rooms.Contains(receipt.roomNumber) || _acceptedDesignRooms.ContainsKey(receipt.commissionId)) continue;
                foreach (var c in RoomDesignCommissions.All)
                    if (c.id == receipt.commissionId) _acceptedDesignRooms.Add(c.id, receipt.roomNumber);
            }
        }

        for (int i = 0; i < Rooms.Count; i++)
        {
            var room = Rooms.Peek(i);
            if (RoomDesigns.For(room.number) == null) continue;
            // Older saves lack receipts. A real stay proves the room was sold.
            // A legacy Occupied placeholder without a stay proves nothing.
            bool soldBeforeUpgrade = (receipts == null || receipts.Count == 0)
                && room.state == RoomSimState.Occupied && HasActiveStay(room.number);
            if (!TryAcceptDesign(room, soldBeforeUpgrade)) TrackDesignAt(i);
        }
    }

    public bool TryClaimDesignCommission(int id, out string reason)
    {
        if (DesignCommissionClaimed(id))
        {
            reason = "这份委托已领取。";
            return false;
        }
        foreach (var c in RoomDesignCommissions.All)
        {
            if (c.id != id) continue;
            int room = EligibleDesignRoom(id);
            if (room == 0)
            {
                reason = "先应用符合要求的设计，再完成清洁验房。";
                return false;
            }
            _claimedDesignCommissions.Add(id);
            RecordCashCredit(c.reward);
            reason = room + " 房已验收，领取委托报酬 $" + c.reward + "。";
            return true;
        }
        reason = "委托不存在。";
        return false;
    }
}
