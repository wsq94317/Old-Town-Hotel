using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public sealed partial class WorldManagementHud
{
    private RectTransform _frontDeskBadge, _deskOverlay, _deskCard;
    private TextMeshProUGUI _deskBadgeLabel, _deskHeading, _deskClock, _deskOrder,
        _deskRate, _deskServiceLabel, _deskNotice, _deskConfirmLabel;
    private Button _deskConfirm, _deskService;
    private bool _frontDeskOpen;
    private HotelSimSceneBridge _deskHost;
    private int _deskOrderId, _deskRoom, _deskServiceRoom;
    private OverbookingResolution? _deskChoice;

    // Selecting a row never commits the order. The separate confirmation
    // button starts disabled again after every guest, including in a queue.
    private sealed class DeskOption
    {
        public Button button;
        public TextMeshProUGUI title, detail;
        public Image marker;
    }

    private DeskOption _seatGuest, _payGuest, _declineGuest;

    private void RefreshFrontDeskBadge()
    {
        var pending = Sim.PendingOverbookings;
        if (pending.Count == 0 || !_sceneTimeControls.gameObject.activeInHierarchy || UiLayout.ModalOpen)
        {
            if (_frontDeskBadge != null) _frontDeskBadge.gameObject.SetActive(false);
            return;
        }

        _alertStrip.gameObject.SetActive(false);
        if (_frontDeskBadge == null)
        {
            // Share the toolbar's visibility. Menus, the map and the morning
            // report all hide this row, even if the next HUD tick is delayed.
            CreateButton("FrontDeskAlert", _sceneTimeControls, out _frontDeskBadge, out _deskBadgeLabel,
                "", Coral, OpenFrontDeskRecovery);
            FitDeskLabel(_deskBadgeLabel, 13);
        }

        float left = 10f - _safeRoot.rect.width - _sceneTimeControls.offsetMin.x;
        SetAnchors(_frontDeskBadge, Vector2.zero, Vector2.up, new Vector2(left + (Walking ? 114 : 0), 0), new Vector2(-8, 0));
        _frontDeskBadge.gameObject.SetActive(true);
        bool ready = Sim.Rooms.CountOf(RoomSimState.Ready) > 0 && Sim.CanUpgradeOverbooking(pending[0].incidentId);
        int remaining = Sim.Clock.MinutesRemainingToday;
        _frontDeskBadge.GetComponent<Image>().color = ready ? Teal : Coral;
        string prompt = ready ? L("Room ready", "有空房") : L("Review", "待安置");
        if (remaining <= 60)
            prompt += L(" · " + remaining + "m left", " · 距打烊 " + remaining + " 分");
        _deskBadgeLabel.text = Walking ? L("Desk  ", "前台待处理 ") + pending.Count + "  ›"
            : L("Desk · ", "前台 ") + pending.Count + L(" · ", " 单 · ") + prompt + "  >";
    }

    private void OpenFrontDeskRecovery()
    {
        var host = HotelSimSceneBridge.Instance;
        if (_frontDeskOpen || host == null || host.IsSuspended || host.AwaitingMorningReport
            || _hudMode != WorldHudMode.Operations || _drawerOpen || _studioOpen
            || !_sceneTimeControls.gameObject.activeInHierarchy
            || Sim == null || Sim.PendingOverbookings.Count == 0) return;

        if (_deskOverlay == null) BuildFrontDeskCard();
        if (!UiLayout.TryOpenModal(this)) return;

        _frontDeskOpen = true;
        _deskHost = host;
        _deskHost.IsSuspended = true;
        _skipTargetMinute = -1;
        Time.timeScale = 0;
        _deskOverlay.SetAsLastSibling();
        _deskOverlay.gameObject.SetActive(true);
        FitFrontDeskCard();
        PresentDeskOrder();
    }

    private bool TickFrontDeskRecovery()
    {
        if (_deskHost == null || _deskHost != HotelSimSceneBridge.Instance || _deskHost.AwaitingMorningReport
            || Sim == null || Sim.PendingOverbookings.Count == 0)
        {
            CloseFrontDeskRecovery();
            return false;
        }
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            CloseFrontDeskRecovery();
            return true;
        }
        Time.timeScale = 0;
        FitFrontDeskCard();
        if (_deskOrderId != Sim.PendingOverbookings[0].incidentId) PresentDeskOrder();
        return true;
    }

    private void CloseFrontDeskRecovery()
    {
        if (!_frontDeskOpen) return;
        _frontDeskOpen = false;
        _deskChoice = null;
        UiLayout.CloseModal(this);
        if (_deskHost != null) _deskHost.IsSuspended = false;
        _deskHost = null;
        if (_deskOverlay != null) _deskOverlay.gameObject.SetActive(false);
        if (_frontDeskBadge != null) _frontDeskBadge.gameObject.SetActive(false);
        Time.timeScale = _speed;
        ForceAllRefresh();
    }

    private static void FitDeskLabel(TextMeshProUGUI text, float size)
    {
        text.fontSize = size;
        text.enableAutoSizing = true;
        text.fontSizeMin = 10;
        text.fontSizeMax = size;
    }

    private static TextMeshProUGUI DeskLine(string name, RectTransform parent, float top, float height,
        float size, Color color, bool bold, float left = 16, float right = 16)
    {
        var label = CreateText(name, parent, size, color, TextAlignmentOptions.MidlineLeft, bold);
        SetAnchors(label.rectTransform, Vector2.up, Vector2.one,
            new Vector2(left, -top - height), new Vector2(-right, -top));
        FitDeskLabel(label, size);
        return label;
    }

    private void FitFrontDeskCard()
    {
        // Use a compact portrait card. Keep the same order of controls when
        // space is tight, without covering a button with a scrolling region.
        float width = Mathf.Clamp(_safeRoot.rect.width - 24, 360, 448);
        _deskCard.sizeDelta = new Vector2(width, 504);
        float scale = Mathf.Clamp01(Mathf.Min((_safeRoot.rect.width - 16) / width,
            (_safeRoot.rect.height - 16) / 504f));
        _deskCard.localScale = Vector3.one * scale;
    }

    private void BuildFrontDeskCard()
    {
        _deskOverlay = CreatePanel("FrontDeskRecovery", _safeRoot, new Color(.08f, .14f, .12f, .76f));
        Stretch(_deskOverlay);
        _deskOverlay.gameObject.SetActive(false);
        _deskCard = CreatePanel("OrderCard", _deskOverlay, RevivalPaper);
        _deskCard.anchorMin = _deskCard.anchorMax = new Vector2(.5f, .5f);
        _deskCard.anchoredPosition = Vector2.zero;
        AddOutline(_deskCard, BrassLine, 1.4f);

        var header = CreatePanel("Counter", _deskCard, Walnut);
        SetAnchors(header, Vector2.up, Vector2.one, new Vector2(0, -56), Vector2.zero);
        _deskHeading = DeskLine("Queue", header, 0, 56, 18, White, true, right: 135);
        _deskClock = DeskLine("Clock", header, 0, 56, 13, Cream, true);
        _deskClock.alignment = TextAlignmentOptions.MidlineRight;
        _deskOrder = DeskLine("Reservation", _deskCard, 62, 32, 17, RevivalInk, true);
        _deskRate = DeskLine("Terms", _deskCard, 93, 26, 14, Slate, false);

        _seatGuest = BuildDeskOption("SeatGuest", "key", 126, OverbookingResolution.Upgrade);
        _payGuest = BuildDeskOption("CompensateGuest", "coin", 198, OverbookingResolution.Compensate);
        _declineGuest = BuildDeskOption("DeclineGuest", "case", 270, OverbookingResolution.WalkAway);

        _deskService = CreateButton("DeskRoomService", _deskCard, out var service, out _deskServiceLabel,
            "", Walnut, RequestDeskRoom);
        SetAnchors(service, Vector2.up, Vector2.one, new Vector2(14, -386), new Vector2(-14, -344));
        FitDeskLabel(_deskServiceLabel, 14);
        _deskNotice = DeskLine("Notice", _deskCard, 392, 44, 13, Slate, false);
        _deskNotice.textWrappingMode = TextWrappingModes.Normal;

        CreateButton("DeskLater", _deskCard, out var later, out var laterLabel,
            L("BACK TO HOTEL", "返回酒店"), Ledger, CloseFrontDeskRecovery);
        SetAnchors(later, Vector2.zero, new Vector2(.39f, 0), new Vector2(14, 14), new Vector2(-4, 60));
        FitDeskLabel(laterLabel, 14);
        _deskConfirm = CreateButton("DeskConfirm", _deskCard, out var confirm, out _deskConfirmLabel,
            "", Teal, ConfirmDeskChoice);
        SetAnchors(confirm, new Vector2(.39f, 0), Vector2.right, new Vector2(4, 14), new Vector2(-14, 60));
        FitDeskLabel(_deskConfirmLabel, 15);
    }

    private DeskOption BuildDeskOption(string name, string glyph, float top, OverbookingResolution choice)
    {
        var row = new DeskOption();
        row.button = CreateButton(name, _deskCard, out var rect, out var unused, "", Ledger, () => SelectDeskChoice(choice));
        unused.gameObject.SetActive(false);
        SetAnchors(rect, Vector2.up, Vector2.one, new Vector2(14, -top - 64), new Vector2(-14, -top));
        Glyph(rect, glyph, Teal, new Vector2(.025f, .27f), new Vector2(.11f, .73f));
        row.title = DeskLine("Action", rect, 5, 29, 16, RevivalInk, true, left: 54);
        row.detail = DeskLine("Outcome", rect, 32, 26, 13, Slate, false, left: 54);
        row.marker = CreatePanel("Selected", rect, Teal).GetComponent<Image>();
        SetAnchors(row.marker.rectTransform, Vector2.zero, Vector2.up, new Vector2(0, 5), new Vector2(5, -5));
        row.marker.raycastTarget = false;
        return row;
    }

    private static string RecoverySegment(GuestSegment segment)
    {
        switch (segment)
        {
            case GuestSegment.Business: return L("Business", "商务客");
            case GuestSegment.Party: return L("Party", "派对客");
            case GuestSegment.Vip: return "VIP";
            default: return L("Budget", "预算客");
        }
    }

    private void PresentDeskOrder(string receipt = null)
    {
        var queue = Sim.PendingOverbookings;
        var order = queue[0];
        _deskOrderId = order.incidentId;
        bool ready = Sim.TryPreviewOverbookingRoom(_deskOrderId, out _deskRoom);
        int nights = Sim.Bookings.Find(order.reservationId)?.nights ?? 1;
        int cost = order.CompensationCost;

        _deskHeading.text = L("Front desk · ", "前台安置 · ") + queue.Count + L(" waiting", " 单待处理");
        _deskClock.text = Sim.Clock.TimeFormatted + L(" · Paused", " · 已暂停");
        _deskOrder.text = "#" + order.reservationId + "   " + RecoverySegment(order.segment)
            + L("  ·  Booked ", "  ·  预订") + GameText.T(order.bookedBand.ToString())
            + L("  ·  waited ", "  ·  已等 ") + Sim.OverbookingWaitMinutes(order) + L("m", " 分钟");
        _deskRate.text = L("Locked $", "锁价 $") + order.lockedPrice + L("/night × ", "/晚 × ") + nights
            + L("   ·   Cash $", " 晚   ·   可用现金 $") + Sim.Cash;

        _seatGuest.button.interactable = ready;
        if (ready)
        {
            RoomTier offered = Sim.Rooms.At(_deskRoom).tier;
            _seatGuest.title.text = L("Check in · ", "原价入住 · ") + _deskRoom + " " + GameText.T(offered.ToString());
            _seatGuest.detail.text = (int)offered < (int)order.bookedBand
                ? L("Lower tier than booked. Risk of a poor review.", "低于预订档次，按原价计费，有差评风险")
                : L("Keep the locked rate. Satisfaction affects receipts.", "保住订单，按原价计费，实收受满意度影响");
        }
        else
        {
            _seatGuest.title.text = L("No room available", "原价入住 · 暂无可售房");
            _seatGuest.detail.text = L("Return here when a room is ready.", "等客房清洁验收后，再点前台安排入住");
        }

        _payGuest.button.interactable = Sim.Cash >= cost;
        _payGuest.title.text = L("Rehouse elsewhere  -$", "赔付并转住他店  -$") + cost;
        _payGuest.detail.text = Sim.Cash >= cost
            ? L("Softer rating hit · cash left $", "客人离店，口碑损失较小 · 余款 $") + (Sim.Cash - cost)
            : L("Not enough cash · short $", "现金不足 · 还差 $") + (cost - Sim.Cash);

        _declineGuest.title.text = L("Decline without payment", "致歉拒单 · 无需付费");
        _declineGuest.detail.text = L("Lose the booking and receive the lowest rating.", "流失这笔预订，客人留下最低评价");

        _deskServiceRoom = ready ? _deskRoom : NextServiceRoom();
        _deskService.interactable = _deskServiceRoom > 0;
        if (_deskServiceRoom == 0)
            _deskServiceLabel.text = L("No room awaiting service", "暂无可加急清洁或验收的房间");
        else if (ready || _sceneDispatcher.IsPriority(_deskServiceRoom))
            _deskServiceLabel.text = L("View room ", "查看 ") + _deskServiceRoom + L("  >", " 房  >");
        else
        {
            bool inspect = Sim.Rooms.At(_deskServiceRoom).state == RoomSimState.AwaitingInspection;
            _deskServiceLabel.text = (inspect ? L("Prioritise inspection · ", "优先验房 · ") : L("Prioritise service · ", "优先整理 · "))
                + _deskServiceRoom + L("  >", " 房  >");
        }
        _deskNotice.text = (receipt == null ? "" : receipt + "\n")
            + L("At 22:00 the desk seats guests or declines for free.",
                "22:00 前台按原价安排空房，没房则致歉拒单。");
        _deskNotice.color = receipt == null ? Slate : Teal;
        SelectDeskChoice(null);
    }

    // An inspection can unlock stock immediately. Prefer work already close
    // to completion over starting another dirty room. Never promise a hold.
    private int NextServiceRoom()
    {
        if (_sceneDispatcher == null) return 0;
        int candidate = 0, rank = 0;
        for (int i = 0; i < Sim.Rooms.Count; i++)
        {
            var room = Sim.Rooms.Peek(i);
            int priority = room.state == RoomSimState.AwaitingInspection ? 3
                : room.state == RoomSimState.Cleaning ? 2
                : room.state == RoomSimState.Dirty ? 1 : 0;
            if (priority <= rank || Sim.HasActiveStay(room.number) || Sim.Renovations.IsRenovating(room.number)) continue;
            rank = priority;
            candidate = room.number;
        }
        return candidate;
    }

    private void RequestDeskRoom()
    {
        if (!_frontDeskOpen || _deskServiceRoom == 0 || Sim == null) return;
        int room = _deskServiceRoom;
        bool prioritize = _deskRoom == 0 && _sceneDispatcher != null && !_sceneDispatcher.IsPriority(room);
        CloseFrontDeskRecovery();
        SelectRoom(room);
        FocusRoom(room);
        if (prioritize) PrioritizeRoomService(room);
    }

    private void SelectDeskChoice(OverbookingResolution? choice)
    {
        if (!_frontDeskOpen || Sim == null || Sim.PendingOverbookings.Count == 0) return;
        if (choice == OverbookingResolution.Upgrade && !_seatGuest.button.interactable) return;
        if (choice == OverbookingResolution.Compensate && !_payGuest.button.interactable) return;

        _deskChoice = choice;
        MarkDeskChoice(_seatGuest, choice == OverbookingResolution.Upgrade);
        MarkDeskChoice(_payGuest, choice == OverbookingResolution.Compensate);
        MarkDeskChoice(_declineGuest, choice == OverbookingResolution.WalkAway);

        _deskConfirm.interactable = choice.HasValue;
        _deskConfirm.image.color = choice == OverbookingResolution.WalkAway ? Coral : Teal;
        switch (choice)
        {
            case OverbookingResolution.Upgrade:
                _deskConfirmLabel.text = L("Check in · ", "确认入住 ") + _deskRoom;
                break;
            case OverbookingResolution.Compensate:
                _deskConfirmLabel.text = L("Pay $", "确认赔付 $") + Sim.PendingOverbookings[0].CompensationCost;
                break;
            case OverbookingResolution.WalkAway:
                _deskConfirmLabel.text = L("Confirm rejection", "确认拒单");
                break;
            default:
                _deskConfirmLabel.text = L("Select an option", "请先选择处理方式");
                break;
        }
    }

    private static void MarkDeskChoice(DeskOption option, bool selected)
    {
        option.marker.gameObject.SetActive(selected);
        option.button.image.color = selected ? Hex("#CDE8CF") : Ledger;
    }

    private void ConfirmDeskChoice()
    {
        if (!_frontDeskOpen || !_deskChoice.HasValue || Sim == null || Sim.PendingOverbookings.Count == 0) return;
        var order = Sim.PendingOverbookings[0];
        OverbookingResolution choice = _deskChoice.Value;
        _deskChoice = null;
        // Revalidate the displayed guest and room at the point of commitment.
        // Never replace the player's selection with an unconfirmed alternative.
        if (order.incidentId != _deskOrderId ||
            (choice == OverbookingResolution.Upgrade &&
                (!Sim.TryPreviewOverbookingRoom(_deskOrderId, out int room) || room != _deskRoom))
            || !Sim.TryResolveOverbooking(_deskOrderId, choice, out _))
        {
            PresentDeskOrder(L("Availability changed. Please choose again.", "房态或订单已变化，请重新选择。"));
            return;
        }

        string receipt = "#" + order.reservationId + "  ";
        if (choice == OverbookingResolution.Upgrade)
            receipt += L("Room ", "入住 ") + _deskRoom + " · $" + order.lockedPrice + L("/night", "/晚");
        else if (choice == OverbookingResolution.Compensate)
            receipt += L("Rehoused · paid $", "转住他店 · 已付 $") + order.CompensationCost;
        else
            receipt += L("Declined · rating hit", "已拒单 · 口碑受损");

        FindFirstObjectByType<SaveCoordinator>()?.RequestProgressAutosave();
        if (Sim.PendingOverbookings.Count > 0)
        {
            PresentDeskOrder(receipt);
            return;
        }
        CloseFrontDeskRecovery();
        ShowToast(receipt);
    }

    private void AddMorningFrontDesk()
    {
        if (Sim.OverbookingsToday <= 0) return;
        int automatic = HotelSimSceneBridge.Instance.LastAutoHandledAtDesk;
        string outcomes = L("Seated ", "原价入住 ") + Sim.OverbookingsUpgradedToday
            + L("  ·  Rehoused ", "  ·  转住 ") + Sim.OverbookingsCompensatedToday
            + L("  ·  Declined ", "  ·  拒单 ") + Sim.OverbookingsWalkedToday;
        string cost = L("Compensation $", "现金赔付 $") + Sim.OverbookingCompensationToday;
        if (automatic > 0)
            cost += L("  ·  Handled at close ", "  ·  打烊代办 ") + automatic + L("", " 单");
        AddMorningInfo(L("Front desk · ", "前台安置 · 超售 ") + Sim.OverbookingsToday + L(" overbooked", " 单"),
            outcomes + "\n" + cost, Sim.OverbookingsWalkedToday > 0 ? Coral : Teal, 84f);
    }
}
