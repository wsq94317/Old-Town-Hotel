using UnityEngine;

public sealed partial class WorldManagementHud
{
    private string SignatureName(int number)
    {
        var plan = Sim.RoomDesigns.For(number);
        if (plan == null) return "";
        if (!string.IsNullOrWhiteSpace(plan.name))
        {
            var title = plan.name.Replace('<','‹').Replace('>','›').Trim();
            int length = GameText.UseChinese ? 7 : 14;
            var elements = new System.Globalization.StringInfo(title);
            return elements.LengthInTextElements > length ? elements.SubstringByTextElements(0,length) + "…" : title;
        }
        if (RoomDesignCommissions.Meets(2,plan)) return L("Garden", "花园客房");
        if (RoomDesignCommissions.Meets(4,plan)) return L("Gallery", "老城艺廊");
        if (plan.pieces.Exists(p=>p.kindId==RoomDecorCatalog.Bookcase) && plan.pieces.Exists(p=>p.kindId==RoomDecorCatalog.Lamp))
            return L("Reader", "阅读之夜");
        return L("Signature", "特色房");
    }

    private string DesignLabel(int number) => SignatureName(number) + L("  ·  Design ", "  ·  设计 ")
        + Sim.RoomDesignScore(number) + L(" pts", " 分");

    private int CommissionFor(int number, bool pay = false)
    {
        int sum = 0;
        foreach (var c in RoomDesignCommissions.All)
        {
            if (Sim.DesignCommissionClaimed(c.id) || Sim.EligibleDesignRoom(c.id) != number) continue;
            if (!pay || Sim.TryClaimDesignCommission(c.id,out _)) sum += c.reward;
        }
        return sum;
    }

    private int _designPaymentRoom, _designPaymentDay, _designPaymentAmount;

    private string DesignBalanceLine(int room)
    {
        bool known = Sim.TryDesignBalance(room, out long spend, out int paid);
        string receipts = L("Paid $", "委托已领 $") + paid;
        if (!known) return receipts + L("  ·  Earlier costs unknown", "  ·  早期布置费未记录");
        decimal net = paid - (decimal)spend;
        return (spend >= 0 ? L("Spent $","布置 $") + spend : L("Resale +$","回收净得 +$") + (-(decimal)spend))
            + "  ·  " + receipts + L("  ·  Net ","  ·  净额 ") + (net > 0 ? "+$" : net < 0 ? "−$" : "$") + System.Math.Abs(net);
    }

    private void CollectRoomCommissions(int number)
    {
        int amount = CommissionFor(number,true);
        if (amount == 0) return;
        _designPaymentRoom = number;
        _designPaymentDay = Sim.Clock.CurrentDay;
        _designPaymentAmount = amount;
        _lastCash = Sim.Cash;
        FindFirstObjectByType<SaveCoordinator>()?.RequestProgressAutosave();
        ForceAllRefresh();
        ShowMoneyBurst(number + L("   ·   Commissions +$", " 房   ·   委托到账 +$") + amount, Gold);
        HotelRewardEffects.Play(_safeRoot, new Vector2(.5f,.46f), new Vector2(.24f,.9f), 12, true);
    }

    private string SignatureStep(int number)
    {
        if (Sim.HasActiveStay(number))
            return L("Guest in  ·  Settle at close", "已入住，等今晚结账");
        var state = Sim.Rooms.At(number).state;
        if (state == RoomSimState.Ready) return L("Ready  ·  Find a guest", "已验收，等客人入住");
        if (state == RoomSimState.Blocked) return L("Repairs needed", "先修好故障家具");
        return state == RoomSimState.AwaitingInspection ? L("Needs inspection", "还差验房")
            : L("Clean and inspect", "先清洁验房");
    }

    private void SetSignatureGoal(int number)
    {
        _goalTitleLabel.text = number + "   ·   " + DesignLabel(number);
        int due = CommissionFor(number);
        string action = due > 0 ? L("  ·  Claim $", "   ·   可领委托 $") + due
            : _speed == 0 ? L("  ·  Paused", "   ·   时间已暂停") : "";
        _goalBenefitLabel.text = SignatureStep(number) + action;
        float progress = Sim.HasActiveStay(number) ? .92f : Sim.Rooms.At(number).state == RoomSimState.Ready ? .68f : .33f;
        _goalProgressFill.rectTransform.anchorMax = new Vector2(progress,1);
    }

    private void AddRoomHandover(RoomRecord room)
    {
        int n = room.number;
        if (Sim.RoomDesigns.For(n) == null) return;
        int due = CommissionFor(n);
        bool signed = Sim.RoomDesignScore(n) >= HotelSim.SignatureScore;
        if (signed && !ListedForReturn(n))
        {
            _roomTitle.text = n + "  ·  " + SignatureName(n) + "  ·  " + GameText.T(RoomStatePalette.WordOf(room.state));
            if (!Sim.TryGetActiveStay(n,out var stay) || !GuestLifeDirector.IsPostcardStay(Sim.Postcard,n,stay.reservationId))
            {
                string next = Sim.Journey.State.firstSignatureStay == 0
                    ? (Sim.HasActiveStay(n) ? L("First night settles at close.", "今晚结算房费后完成特色房首住。")
                        : L("First stay needs a paying guest.", "有客入住并结一晚房费，即完成特色房首住。"))
                    : L("Guest-ready design", "已达到特色房标准");
                _roomDetail.text = L("Design ", "设计 ") + Sim.RoomDesignScore(n) + "/20   ·   " + next
                    + (room.state == RoomSimState.Ready ? "\n" + L("Listed $","挂牌 $") + Sim.Pricing.PriceFor(Sim.Clock.CurrentDay, room.tier)
                        + L(" / night. Vacant nights pay nothing.", " / 晚，空置不收房费。") : "");
            }
        }
        if (due <= 0)
        {
            if (_designPaymentRoom == n && room.state == RoomSimState.Ready && !Sim.HasActiveStay(n))
            {
                _roomHeadline.text = L("Commission received   +$", "委托金到账   +$") + _designPaymentAmount;
                _roomDetail.text = DesignBalanceLine(n) + "\n"
                    + (ListedForReturn(n) ? L("Ms Lin   ·   ", "林女士回访   ·   ") + LetterHint()
                        : L("Room sales start with the first paying guest.", "接待客人后，房费另算。"));
            }
            return;
        }
        string reward = "";
        foreach (var c in RoomDesignCommissions.All)
            if (!Sim.DesignCommissionClaimed(c.id) && Sim.EligibleDesignRoom(c.id) == n)
                reward += (reward.Length > 0 ? "   +   " : "") + L(c.en,c.cn) + " $" + c.reward;
        _roomDetail.text = (signed ? SignatureStep(n) : L("Design accepted", "设计已验收")) + "\n" + reward;
        SetRoomButton(_roomSecondary, _roomSecondaryLabel, L("Collect +$", "收委托金 +$") + due,
            () => CollectRoomCommissions(n), true, Walnut);
    }
}
