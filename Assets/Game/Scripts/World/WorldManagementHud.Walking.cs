using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class WorldManagementHud
{
    private ManagerController _walker;
    private ManagerTrail _walkTrail;
    private RectTransform _walkTag;
    private Rect _walkBounds;
    private RoomDoor _walkDoor;
    private TextMeshProUGUI _walkReception, _walkRooms;
    private bool Walking => _sceneInput != null && !_sceneInput.IsDirectorMode;
    private ManagerController Walker => _walker != null ? _walker : _walker = FindFirstObjectByType<ManagerController>();

    private void GoToRoomNumber(int room)
    {
        if (!Walking) { VisitLetterRoom(room); return; }
        if (!Sim.Rooms.Contains(room)) return;
        var pose = HotelFloorPlan.Room(room);
        // Stop on the public side. The guest-room door retains control of entry.
        StartWalk(pose.Door - pose.Outward * .7f, room);
    }

    private void GoToDeskOrView()
    {
        if (Walking) StartWalk(new Vector3(.05f, FloorMath.BaseYFor(0), .25f), desk: true);
        else FocusReception();
    }

    private void ChooseStorey(int floor)
    {
        if (!Walking || !FacilitySystem.FloorAccessible(floor)) { ViewSceneFloor(floor); return; }
        if (floor == 0) { GoToDeskOrView(); return; }
        var lift = ElevatorController.Instance;
        if (lift == null) { ShowToast(L("Lift unavailable.", "电梯暂时无法使用。")); return; }
        StartWalk(lift.CabWorldPos(floor) - Vector3.right*1.6f);
    }

    private bool StartWalk(Vector3 point, int room = 0, bool desk = false)
    {
        CloseScenePanels();
        if (Walker == null || !Walker.PlanWalk(point, room, desk))
        {
            ShowToast(ElevatorController.Instance != null && ElevatorController.Instance.IsTraveling
                ? L("Please wait for the lift doors.", "乘梯中，开门后可以改道。")
                : L("No path here. Try the corridor.", "这里走不到，请点走廊或空地。"));
            return false;
        }
        if (RoomDoor.ActivePrompt != null && RoomDoor.ActivePrompt.Room?.roomNumber != room)
            RoomDoor.ActivePrompt.DeclineEntry();
        ClearWorldSelection();
        _sceneRig?.ReturnToTarget();
        ForceAllRefresh();
        return true;
    }

    internal static bool WalkToPoint(Vector3 point)
    {
        var hud = ActiveInstance;
        return hud != null && hud.Walking && hud.StartWalk(point);
    }

    internal static void WalkToDoor(int room)
    {
        var hud = ActiveInstance;
        if (hud != null && hud.Walking) hud.GoToRoomNumber(room);
    }

    private void WalkingAction()
    {
        if (Walker == null) return;
        if (!Walker.HasWalk) { OpenSceneNavigator(); return; }
        if (Walker.Stage == ManagerController.WalkStage.Riding)
        {
            ShowToast(L("Please wait for the lift doors.", "乘梯中，开门后可以改道。"));
            return;
        }
        Walker.CancelWalk(true);
        ForceAllRefresh();
    }

    private void ShowWalkingHint()
    {
        var actor = Walker;
        _offerKeys = false;
        _suggestedService = 0;
        bool visible = actor != null && !_drawerOpen && !_opportunityCardOpen
            && RoomSelection.Selected <= 0 && _selectedBusiness == null;
        _opportunityBar.gameObject.SetActive(visible);
        if (!visible) return;
        _opportunityButton.targetGraphic.color = Teal;
        _opportunityTitle.color = BookPaper;
        _opportunityDetail.color = Hex("#FFDF9C");
        _inviteIcon.color = _inviteArrow.color = Gold;
        var stage = actor.Stage;
        bool riding = stage == ManagerController.WalkStage.Riding;
        bool lift = stage == ManagerController.WalkStage.ToLift;
        bool paused = _speed == 0;
        string destination = actor.WalkRoom > 0 ? L("Door ", "房门 ") + actor.WalkRoom
            : actor.GoingToDesk ? L("Reception", "前台")
            : (actor.WalkFloor+1) + L("F", " 楼");
        if (actor.HasWalk)
        {
            string distance = Mathf.CeilToInt(actor.WalkMetres) + L(" m", " 米");
            _opportunityTitle.text = riding ? L("Lift to ", "乘电梯去 ") + destination
                : lift ? destination + L("   /   Lift in ", "   ·   距电梯 ") + distance
                : destination + L("   /   ", "   ·   还要走 ") + distance;
            _opportunityDetail.text = paused
                ? L("Paused. Tap Play to walk.", "已标记落点，点「继续」后行走。")
                : riding ? L("Walking resumes on arrival.", "到站后自动继续行走。")
                : L("Tap here to stop or tap ground to reroute.", "点这里停下，点地面可改道。");
            return;
        }
        _opportunityTitle.text = stage == ManagerController.WalkStage.Blocked
            ? L("Route blocked  ·  Choose a door", "路线受阻  ·  按房号带路")
            : stage == ManagerController.WalkStage.Arrived && (actor.WalkRoom > 0 || actor.GoingToDesk)
            ? L("At ", "已到 ") + destination + L("    ·    Pick another door", "    ·    另选房间")
            : L("Walk to a room  ›", "按房号带路  ·  自动乘梯到门口");
        _opportunityDetail.text = paused
            ? L("Tap ground to plan. Play to walk.", "暂停中，点地面选落点，点「继续」行走。")
            : L("Tap ground to walk. Drag to look around.", "点地面行走，拖动画面看周围。");
    }

    private void SetWalkDoor(RoomDoor door)
    {
        if (_walkDoor == door) return;
        if (_walkDoor != null) _walkDoor.ShowWalkCutaway(false);
        _walkDoor = door;
    }

    private void RefreshWalker(Camera cam, bool clear, Rect visible)
    {
        _walkBounds = default;
        if (!clear || !Walking || Walker == null ||
            ManagerController.NavigationFloor(_walker.transform.position.y) != _guideRig.ViewedFloor)
        {
            SetWalkDoor(null);
            if (_walkTrail != null && _walkTrail.gameObject.activeSelf) _walkTrail.gameObject.SetActive(false);
            if (_walkTag != null && _walkTag.gameObject.activeSelf) _walkTag.gameObject.SetActive(false);
            return;
        }

        if (_walkTrail == null)
        {
            var trail = CreateRect("WalkPath",_safeRoot);
            Stretch(trail);
            trail.SetAsFirstSibling();
            _walkTrail = trail.gameObject.AddComponent<ManagerTrail>();
            _walkTrail.raycastTarget = false;
            _walkTag = CreatePanel("ManagerPin", _safeRoot, BookInk);
            _walkTag.SetAsFirstSibling();
            _walkTag.GetComponent<Image>().raycastTarget = false;
            AddOutline(_walkTag,Gold,1.2f);
            _walkTag.anchorMin = _walkTag.anchorMax = Vector2.zero;
            _walkTag.sizeDelta = new Vector2(62,23);
            var title = CreateText("You",_walkTag,13,BookPaper,TextAlignmentOptions.Center,true);
            title.text = L("You", "经理");
            Stretch(title.rectTransform);
        }
        if (RoomDoor.ActivePrompt != null) SetWalkDoor(RoomDoor.ActivePrompt);
        if (_walkDoor != null)
        {
            var fromDoor = _walker.transform.position - _walkDoor.transform.position;
            if (fromDoor.sqrMagnitude > 1.75f) SetWalkDoor(null);
            else _walkDoor.ShowWalkCutaway(!_walkDoor.IsOpen && Vector3.Dot(cam.transform.forward,fromDoor) > .18f);
        }
        _walkTrail.Track(_walker,cam,visible);
        var head = _walker.transform.position + Vector3.up*1.82f;
        float scale = _canvas.scaleFactor;
        Vector2 point = (Vector2)cam.WorldToScreenPoint(head) + Vector2.up*scale*17;
        Vector2 half = _walkTag.sizeDelta*(scale*.5f);
        bool inside = visible.Contains(point-half) && visible.Contains(point+half);
        if (inside != _walkTag.gameObject.activeSelf) _walkTag.gameObject.SetActive(inside);
        if (inside)
        {
            _walkTag.anchoredPosition = (point - (Vector2)_safeRoot.TransformPoint(_safeRoot.rect.min))/scale;
            float baseY = cam.WorldToScreenPoint(_walker.transform.position).y;
            _walkBounds = Rect.MinMaxRect(point.x - half.x - 4*scale,baseY - 7*scale,
                point.x + half.x + 4*scale, point.y + half.y + 6*scale);
        }
    }
}
