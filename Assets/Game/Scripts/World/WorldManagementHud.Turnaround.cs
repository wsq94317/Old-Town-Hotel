using TMPro;
using UnityEngine;
using UnityEngine.UI;

// One hands-on turnaround per day. The work belongs to the manager only while
// the business is paused. Leaving the inspection keeps both room ledgers intact.
public sealed partial class WorldManagementHud
{
    private int _suggestedService;
    private bool _followReturnRoom;
    private RectTransform _turnPage;
    private TextMeshProUGUI _turnTitle, _turnProgress, _turnHelp, _turnExitLabel;
    private readonly RectTransform[] _workSpots = new RectTransform[3];
    private Room2DEntity _workRoom;
    private Transform _turnInterior;
    private RoomFurnitureView _turnFurniture;
    private bool _wasRoomCardVisible;
    private int _turnBits, _turnStaffStart;
    private HotelRoomAtmosphere _turnAppearance;

    private bool CanTurn(RoomRecord room)
    {
        return Sim.Journey.State.lastTurnDay != Sim.Clock.CurrentDay
            && (room.state == RoomSimState.Dirty || room.state == RoomSimState.AwaitingInspection)
            && !Sim.HasActiveStay(room.number) && !Sim.Renovations.IsRenovating(room.number)
            && !Sim.Clearing.IsClearing(room.number)
            && (Sim.Furniture.InRoom(room.number).Count == 0 || Sim.Furniture.RequiredFurnitureWorking(room.number));
    }

    private bool AvailableForManager(Room2DEntity room)
    {
        if (room == null || !Sim.Rooms.Contains(room.roomNumber)) return false;
        var current = Sim.Rooms.At(room.roomNumber);
        if (!CanTurn(current)) return false;
        if (current.state == RoomSimState.Dirty ? !room.CanStartCleaning() : !room.CanApproveInspection()) return false;
        foreach (var agent in FindObjectsByType<StaffAgent>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (agent.AssignedRoomNumber == room.roomNumber) return false;
        return true;
    }

    private int ServiceSuggestion()
    {
        _followReturnRoom = false;
        if (_offerKeys || _opportunity?.Kind == OpportunityKind.StopLoss || _drawerOpen || RoomSelection.Selected > 0)
            return 0;
        if (Sim.Rooms.SellableCount <= 1 && Sim.Journey.State.lastTurnDay != Sim.Clock.CurrentDay)
        {
            // Let staff finish the rooms already near the front of the queue.
            // The owner's once-a-day action saves the wait on a later room.
            for (int i = _openings.Count - 1; i >= 0; --i)
            {
                int n = _openings[i].room;
                if (!Sim.Rooms.Contains(n)) continue;
                var room = Sim.Rooms.At(n);
                if (CanTurn(room) && AvailableForManager(FindRoomEntity(room.number))) return room.number;
            }
        }
        if (Sim.NeedsRecovery && Sim.Journey.State.restored.Count > 0)
        {
            int n = Sim.Journey.State.restored[0];
            if (Sim.HasOpeningWarranty(n)) return n;
        }
        // Keep the player's chosen room in view after the welcoming streak.
        // Having enough money for a facility is not a cue to abandon that job.
        var p = Sim.Postcard;
        if (LetterPinned && p.invited && p.visitDay == 0 && Sim.Rooms.Contains(p.targetRoom))
        {
            _followReturnRoom = true;
            return p.targetRoom;
        }
        if (Sim.Journey.State.restored.Count == 0 && Sim.Clearing.Count > 0)
            return Sim.RoomsBeingCleared()[0];
        // After the opening shift give the player a reachable expansion target.
        if (Sim.Journey.State.restored.Count == 0 && Sim.PersonalDesk.served > 0 && Sim.RoomsBeingCleared().Count == 0 && Sim.Renovations.RoomsUnderRenovation == 0
            && Sim.TryFindRuinedRoom(out int ruined) && Sim.CanReclaimRoom(ruined)) return ruined;
        return 0;
    }

    private void ShowServiceSuggestion()
    {
        var room = Sim.Rooms.At(_suggestedService);
        bool ruin = room.state == RoomSimState.Ruined;
        _opportunityButton.targetGraphic.color = Paper;
        if (Sim.HasOpeningWarranty(room.number))
        {
            _opportunityTitle.text = room.number + L("   ·   Free warranty service", " 房   ·   可用一次免费保修");
            _opportunityDetail.text = L("No materials needed. Clean and inspect after repair.", "无需现金或材料，修好后打扫验房才能卖。");
            return;
        }
        if (_followReturnRoom || Sim.Clearing.IsClearing(room.number))
        {
            var p = Sim.Postcard;
            _opportunityTitle.text = (_followReturnRoom ? L("Return room  ·  ", "回访房  ·  ") : L("Opening  ·  ", "首间复原  ·  "))
                + room.number + L("   /   View room", " 房  ·  看进度");
            _opportunityDetail.text = Sim.Clearing.IsClearing(room.number) ? ClearingProgress(room.number)
                : room.state == RoomSimState.Ready && p.signature && Sim.RoomDesignScore(room.number) < HotelSim.SignatureScore
                    ? L("Design score ", "设计评分 ") + Sim.RoomDesignScore(room.number) + "/8  ·  " + L("Prepare the room", "布置特色房")
                : room.state == RoomSimState.Ready && p.departedOn == 0
                    ? L("Ready for her return after check-out. Grant $", "已备好，等初住退房后回访  ·  纪念金 $") + p.Grant
                : room.state == RoomSimState.Ready ? LetterHint()
                : GameText.T(RoomStatePalette.WordOf(room.state)) + L("   ·   Check the room", "  ·  查看房间");
            return;
        }
        _opportunityTitle.text = ruin ? L("Reopen the next room    /    ", "扩出下一间客房    /    ") + _suggestedService
            : L("Low stock    /    Turn over room ", "空房紧张    /    亲自整备 ") + _suggestedService;
        _opportunityDetail.text = ruin ? L("Send your crew for free or invest in restoration.", "派保洁免费清废，或投入资金复原。修好后可多接一单。")
            : _openings.Count > 1 && _openings[0].room != _suggestedService
                ? L("Staff can take the earlier rooms. Finish this one now.", "前面的房间留给员工。这间你来做，马上可卖。")
                : L("Check three spots to return it to sale. Once per day.", "完成三处整备即可重新出售，每天一次。");
    }

    private void OpenServiceSuggestion()
    {
        int n = _suggestedService;
        VisitLetterRoom(n);
        if (!_followReturnRoom && CanTurn(Sim.Rooms.At(n))) BeginTurn(n);
    }

    private void BeginTurn(int number)
    {
        var target = FindRoomEntity(number);
        if (_sceneRig == null || !AvailableForManager(target))
        {
            ShowToast(L("Your team has taken this job. Pick another room.", "房态已变化或员工已接手，请换一间房。"));
            ForceAllRefresh();
            return;
        }
        if (!BeginLedger()) return;
        _workRoom = target;
        _turnInterior = FindRoomBinder(number)?.transform ?? target.transform;
        _turnFurniture = _turnInterior.GetComponentInChildren<RoomFurnitureView>(true);
        _turnFurniture?.RefreshNow();
        _wasRoomCardVisible = _roomCard.gameObject.activeSelf;
        _roomCard.gameObject.SetActive(false);
        _opportunityBar.gameObject.SetActive(false);
        _turnBits = 0;
        _turnAppearance = _turnInterior.GetComponent<HotelRoomAtmosphere>();
        _turnAppearance?.PreviewTurn(_turnBits);
        if (_sceneDispatcher == null || !_sceneDispatcher.TryForecastReady(number, out _turnStaffStart, out _))
            _turnStaffStart = -1;
        _ledgerPaper.gameObject.SetActive(false);
        _ledgerShade.GetComponent<Image>().color = new Color(.03f, .07f, .06f, .18f);
        _turnPage = CreateRect("ManagerTurnaround", _ledgerShade);
        Stretch(_turnPage);
        var card = CreatePanel("TurnCard", _turnPage, RevivalPaper);
        SetAnchors(card, Vector2.zero, Vector2.right, new Vector2(8, 73), new Vector2(-8, 251));
        _turnTitle = CreateText("TurnTitle", card, 20, RevivalInk, TextAlignmentOptions.MidlineLeft, true);
        SetAnchors(_turnTitle.rectTransform, Vector2.up, new Vector2(.73f, 1), new Vector2(16,-44), new Vector2(0,-7));
        _turnTitle.text = number + L("    /    Manager's round", "    /    经理亲自整备");
        FitLine(_turnTitle, 12, 20);
        _turnProgress = CreateText("TurnProgress", card, 19, Teal, TextAlignmentOptions.MidlineRight, true);
        SetAnchors(_turnProgress.rectTransform, new Vector2(.73f, 1), Vector2.one, new Vector2(0,-44), new Vector2(-15,-7));
        _turnProgress.text = "0 / 3";
        _turnHelp = CreateText("TurnHelp", card, 14, Slate, TextAlignmentOptions.MidlineLeft, false);
        SetAnchors(_turnHelp.rectTransform, Vector2.up, Vector2.one, new Vector2(16,-103), new Vector2(-16,-44));
        _turnHelp.textWrappingMode = TextWrappingModes.Normal;
        _turnHelp.text = L("Tap all three room markers. The room returns to sale immediately. Leave early to keep today's turn.",
            "点房间里的三个标记完成整备，当场恢复可售。每天一次，中途退出不消耗次数。");
        CreateButton("EndTurnaround", card, out var end, out _turnExitLabel, L("Back to team", "交回团队"), Walnut, FinishRound);
        SetAnchors(end, Vector2.zero, Vector2.right, new Vector2(13, 12), new Vector2(-13, 66));
        string[] labels = { L("Linen","换床品"), L("Bath","清洁卫浴"), L("Floor","清地面") };
        if (target.CanApproveInspection()) labels = new[] { L("Bed","查床品"), L("Bath","查卫浴"), L("Floor","查地面") };
        for (int i = 0; i < 3; i++)
        {
            int slot = i;
            CreateButton("TurnPoint" + i, _turnPage, out var spot, out var caption, labels[i], Hex("#985221"), () => TurnSpot(slot));
            spot.anchorMin = spot.anchorMax = new Vector2(.5f,.5f);
            spot.sizeDelta = new Vector2(79, 45);
            _workSpots[i] = spot;
            FitLine(caption, 10, 15);
        }
        _sceneRig.FocusRoom(number, true);
        _sceneRig.CycleCameraView();
        LayoutTurn();
    }

    private void LayoutTurn()
    {
        if (_turnPage == null) return;
        if (_workRoom == null || _sceneRig == null) { CloseLedger(); return; }
        Vector2 low = _turnPage.TransformPoint(new Vector2(_turnPage.rect.xMin, _turnPage.rect.yMin + 251));
        Vector2 high = _turnPage.TransformPoint(new Vector2(_turnPage.rect.xMax, _turnPage.rect.yMax - 252));
        _sceneRig.SetSceneViewport(Rect.MinMaxRect(low.x, low.y, high.x, high.y));
        var camera = _sceneRig.GetComponent<Camera>();
        float side = HotelFloorPlan.LocalDoorSide(_turnInterior);
        for (int i = 0; i < 3; i++)
        {
            var local = i == 0 ? new Vector3(-.84f,.7f,-1.08f*side) :
                i == 1 ? new Vector3(1.41f,.6f,-1.38f*side) : new Vector3(0,.2f,1.01f*side);
            var model = _turnFurniture == null || i == 2 ? null :
                _turnFurniture.FindModel(i == 0 ? FurnitureSlot.Bed : FurnitureSlot.Bathroom);
            Vector3 world = model != null ? model.position + Vector3.up * local.y : _turnInterior.TransformPoint(local);
            Vector3 pos = camera.WorldToScreenPoint(world);
            pos.x = Mathf.Clamp(pos.x, low.x + 43 * _canvas.scaleFactor, high.x - 43 * _canvas.scaleFactor);
            pos.y = Mathf.Clamp(pos.y, low.y + 25 * _canvas.scaleFactor, high.y - 25 * _canvas.scaleFactor);
            pos.z = 0;
            _workSpots[i].position = pos;
        }
    }

    private string TurnFeedback(int spot)
    {
        bool inspect = _workRoom.CanApproveInspection();
        if (spot == 0) return inspect ? L("Linen checked", "床品干净，检查通过") : L("Fresh linen on the bed", "床铺收拾好了");
        if (spot == 1) return inspect ? L("Bathroom checked", "卫浴检查通过") : L("Bathroom clean, towels collected", "卫浴洗净，旧浴巾已收走");
        return inspect ? L("Floor checked", "地面检查通过") : L("Floor clean, slippers put away", "地面已擦净，拖鞋已收好");
    }

    private string TurnTimeBenefit()
    {
        if (_turnStaffStart >= SimClock.DayEndMinute)
            return L("Ready today. The crew expected tomorrow.", "今天就能住，原本预计要等到明天。");
        if (_turnStaffStart > Sim.Clock.CurrentMinute)
            return L("Ready ", "已于 ") + Sim.Clock.TimeFormatted
                + L("    ·    Team estimate from ", " 可售    ·    员工原预计最早 ") + OrderHour(_turnStaffStart);
        return L("Ready now. Only a paying stay earns rent.", "现在可以接客，入住后结算房费。");
    }

    private void OfferTurnPayment(int room, int payment)
    {
        var exit = (RectTransform)_turnExitLabel.transform.parent;
        SetAnchors(exit, new Vector2(.5f,0), Vector2.right, new Vector2(4,12), new Vector2(-13,66));
        FitLine(_turnExitLabel, 11, 14);
        CreateButton("TurnPayment", exit.parent, out var area, out var label,
            L("Collect  +$", "领取委托金  +$") + payment, Teal, () => TakeTurnPayment(room));
        SetAnchors(area, Vector2.zero, new Vector2(.5f,0), new Vector2(13,12), new Vector2(-4,66));
        FitLine(label, 11, 15);
    }

    private void TakeTurnPayment(int room)
    {
        if (_turnPage == null || _turnBits != 7 || _workRoom == null || _workRoom.roomNumber != room) return;
        int before = Sim.Cash;
        CollectRoomCommissions(room);
        int received = Sim.Cash - before;
        if (received <= 0) return;
        var exit = (RectTransform)_turnExitLabel.transform.parent;
        exit.parent.Find("TurnPayment").gameObject.SetActive(false);
        SetAnchors(exit, Vector2.zero, Vector2.right, new Vector2(13,12), new Vector2(-13,66));
        _turnTitle.text = room + L("   /   Commission +$", "   /   委托金到账 +$") + received;
        _turnHelp.text = DesignBalanceLine(room) + "\n" + L("Room sales are separate.", "房费另算，接待客人后按满意度结算。");
        RefreshTop();
        HotelRewardEffects.Play(_turnPage, new Vector2(.27f,.29f), new Vector2(.24f,.88f), 10, true);
    }

    private void TurnSpot(int i)
    {
        if (_turnPage == null || (_turnBits & 1 << i) != 0) return;
        _turnBits |= 1 << i;
        var spot = _workSpots[i];
        spot.GetComponent<Button>().enabled = false;
        var hidden = spot.gameObject.AddComponent<CanvasGroup>();
        hidden.alpha = 0;
        hidden.blocksRaycasts = false;
        hidden.interactable = false;
        int count = 0;
        for (int j = 0; j < 3; j++) if ((_turnBits & 1 << j) != 0) count++;
        _turnProgress.text = count + " / 3";
        if (count < 3)
        {
            _turnAppearance?.PreviewTurn(_turnBits);
            _turnHelp.text = TurnFeedback(i) + "\n" + (count == 1
                ? L("Two more. Leave early to keep today's turn.", "还剩两处。中途退出不消耗今天的机会。")
                : L("One more and the room is ready to sell.", "还差最后一处，完成后就能接客。"));
            return;
        }
        if (!AvailableForManager(_workRoom)) { CloseLedger(); return; }
        int n = _workRoom.roomNumber;
        if (_workRoom.CanStartCleaning())
        {
            _workRoom.StartCleaning();
            _workRoom.FinishCleaning();
        }
        if (!_workRoom.ApproveInspection()) { CloseLedger(); return; }
        RoomFlaw.Clear(_workRoom);
        Sim.Rooms.SetState(n, RoomSimState.Ready);
        Sim.Journey.State.lastTurnDay = Sim.Clock.CurrentDay;
        _workRoom.GetComponent<Room2DController>()?.ApplyStateVisual();
        _turnAppearance?.PreviewTurn(-1);
        HotelAudio.RingBell();
        RefreshEconomySnapshot();
        RefreshTop();
        _turnTitle.text = n + L("    /    Ready to sell", "    /    已恢复可售");
        int rate = Sim.Pricing.PriceFor(Sim.Clock.CurrentDay, Sim.Rooms.At(n).tier);
        _turnHelp.text = L("Available rooms +1    ·    Listed $", "可入住房间 +1    ·    挂牌 $") + rate
            + L(" / night\n", " / 晚\n") + TurnTimeBenefit();
        int payment = CommissionFor(n);
        if (payment > 0)
        {
            _turnHelp.text = (Sim.RoomDesignScore(n) >= HotelSim.SignatureScore ? DesignLabel(n) : L("Accepted", "已验收"))
                + L("   ·   Ready +1", "   ·   可入住 +1") + "\n" + TurnTimeBenefit();
            OfferTurnPayment(n, payment);
        }
        _turnExitLabel.text = Sim.HasPersonalCheckIn() ? L("Welcome a guest  >", "接待下一位客人  >")
            : L("Return to hotel", "返回酒店");
        FindFirstObjectByType<SaveCoordinator>()?.RequestProgressAutosave();
    }

    private void FinishRound()
    {
        bool checkedRoom = _turnBits == 7;
        CloseLedger();
        if (!checkedRoom) return;
        ClearWorldSelection();
        if (Sim.HasPersonalCheckIn()) OpenKeyService();
    }

    private void HideTurn()
    {
        if (_turnPage == null) return;
        _turnPage.gameObject.SetActive(false);
        Destroy(_turnPage.gameObject);
        _turnPage = null;
        if (_turnAppearance != null) _turnAppearance.PreviewTurn(-1);
        _turnAppearance = null;
        _workRoom = null;
        _turnInterior = null;
        _turnFurniture = null;
        _roomCard.gameObject.SetActive(_wasRoomCardVisible);
        _ledgerPaper.gameObject.SetActive(true);
        _ledgerShade.GetComponent<Image>().color = new Color(.03f, .09f, .08f, .84f);
    }
}
