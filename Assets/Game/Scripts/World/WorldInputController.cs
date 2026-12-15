using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;

// A gesture belongs to its original surface until release. Director taps select rooms,
// Walk taps request navigation, and a pan never turns into a tap.
public partial class WorldInputController : MonoBehaviour
{
    [SerializeField] private ManagerController manager;
    [SerializeField] private ManagerCameraRig cameraRig;
    [SerializeField] private float dragThresholdPixels = 10f;

    private TapDragClassifier _classifier;
    private Vector2 _pressPos;
    private Vector2 _lastPos;
    private bool _pressedLastFrame;
    private bool _pressStartedOverUi;
    private Camera _cam;

    /// <summary>输入管线探针：最近一次 release 的判定链（诊断用，可随时删）。</summary>
    public static string TapDebug = "no input yet";

    private void Awake()
    {
        // 阈值按 DPI 缩放：高分屏上手指点击的自然抖动远超 30 物理像素
        _classifier = new TapDragClassifier(dragThresholdPixels * GuiScale.Factor);
        _cam = Camera.main;
        if (manager == null) manager = FindFirstObjectByType<ManagerController>();
        if (cameraRig == null) cameraRig = FindFirstObjectByType<ManagerCameraRig>();
    }

    private float _heldStillSeconds;
    private Vector2 _heldStillPos = new Vector2(-9999f, -9999f);
    private bool _ignoreTouchUntilRelease;

    private void Update()
    {
        if(TickCameraInput()) return;
        (bool pressed, Vector2 pos) = ReadPointer();

        // ── 模拟触屏"卡指"看门狗 ──
        // Device Simulator 偶发吞掉抬起事件：primaryTouch 从此永远 isPressed，
        // 新点击不再产生按下事件，点击+拖动全聋（2026-07-18 实测抓到 phase=Moved 卡死）。
        // 按住且指针纹丝不动超过 3 秒判定卡指：强制取消本次按压（不判 Tap），
        // 并忽略触屏直到它真的报告松开。真人按住 3 秒不动的场景几乎不存在，误伤=白点一下。
        if (pressed && _touchPointer && !_pressStartedOverUi && (_classifier == null || !_classifier.IsDragging))
        {
            if ((pos - _heldStillPos).sqrMagnitude > 25f) { _heldStillPos = pos; _heldStillSeconds = 0f; }
            else _heldStillSeconds += Time.unscaledDeltaTime;
            if (_heldStillSeconds >= 3f)
            {
                _heldStillSeconds = 0f;
                _ignoreTouchUntilRelease = true;
                if (cameraRig != null) cameraRig.EndFreeLook();
                _pressedLastFrame = false;
                TapDebug = "stuck touch force-cancelled";
                return;
            }
        }
        else
        {
            _heldStillSeconds = 0f;
        }

        if (pressed && !_pressedLastFrame)
        {
            _classifier = new TapDragClassifier(dragThresholdPixels * (_touchPointer ? GuiScale.Factor : 1f));
            _pressStartedOverImGui = GuiInput.IsInReservedZone(pos);
            _pressStartedOverUi = _pressStartedOverImGui || OverControls(pos);
            if (!_pressStartedOverUi || _pressStartedOverImGui) _classifier.Press(pos);
            _pressPos = pos;
            _lastPos = pos;
        }
        else if (pressed && _pressedLastFrame && (!_pressStartedOverUi || _pressStartedOverImGui))
        {
            if (_classifier == null) return; // 热重载发生在按压中途：这次按压作废
            bool wasDragging = _classifier.IsDragging;
            _classifier.Move(pos);
            if (!_pressStartedOverUi && _classifier.IsDragging && cameraRig != null)
            {
                if (!wasDragging)
                {
                    cameraRig.BeginFreeLook();
                    cameraRig.ApplyScreenDrag(_pressPos, pos);
                }
                else
                {
                    cameraRig.ApplyScreenDrag(_lastPos, pos);
                }
            }
            _lastPos = pos;
        }
        else if (!pressed && _pressedLastFrame)
        {
            bool dragged = _classifier != null && _classifier.IsDragging;
            var result = _classifier != null ? _classifier.Release(pos) : TapDragClassifier.Result.None;
            if (cameraRig != null)
            {
                if (!_pressStartedOverUi && result == TapDragClassifier.Result.Drag && pos != _lastPos)
                    cameraRig.ApplyScreenDrag(dragged ? _lastPos : _pressPos, pos);
                cameraRig.EndFreeLook();
            }
            TapDebug = $"release@{pos} result={result}";
            if (result == TapDragClassifier.Result.Tap)
            {
                if (_pressStartedOverImGui && GuiInput.IsInReservedZone(pos)) GuiInput.PublishTap(pos);
                else if (!_pressStartedOverUi && !OverControls(pos)) HandleTap(pos);
            }
        }
        _pressedLastFrame = pressed;
    }

    private bool _touchPointer;
    private (bool, Vector2) ReadPointer()
    {
        var touch = Touchscreen.current?.primaryTouch;
        if (touch == null || !touch.press.isPressed) _ignoreTouchUntilRelease = false;
        if (_pressedLastFrame && _touchPointer && (touch == null ||
            touch.phase.ReadValue() == UnityEngine.InputSystem.TouchPhase.Canceled))
        {
            CancelUntilRelease();
            return (false, _lastPos);
        }
        // Keep mouse and touch ownership separate. Include movement reported only on the release frame.
        if (!_pressedLastFrame) _touchPointer = touch != null && touch.press.isPressed && !_ignoreTouchUntilRelease;
        if (_touchPointer && touch != null)
            return (touch.press.isPressed, touch.position.ReadValue());
        var mouse = Mouse.current;
        if (mouse != null) return (mouse.leftButton.isPressed, mouse.position.ReadValue());
        if (_pressedLastFrame) CancelUntilRelease();
        return (false, _lastPos);
    }

    private readonly System.Collections.Generic.List<RaycastResult> _uiHits =
        new System.Collections.Generic.List<RaycastResult>();
    private bool OverControls(Vector2 pos)
    {
        if (WorldManagementHud.ContainsScreenPoint(pos) || GuiInput.IsInReservedZone(pos)) return true;
        var events = EventSystem.current;
        if (events == null) return false;
        // Pointer-over state in Update can still describe the previous frame. Raycast the actual position.
        events.RaycastAll(new PointerEventData(events) { position = pos }, _uiHits);
        foreach (var hit in _uiHits)
            if (hit.module is UnityEngine.UI.GraphicRaycaster) return true;
        return false;
    }

    private bool _pressStartedOverImGui;

    private ManagerInteraction _interaction;
    private ComplaintInteraction _complaint;
    private DailyEventInteraction _events;
    private HiringInteraction _hiring;
    private FireAlarmIncident _fire;
    private BreakdownSystem _breakdowns;

    private void HandleTap(Vector2 screenPos)
    {
        if (WorldManagementHud.ViewingRooms) return;
        // OnGUI 面板打开（或点中 HIRE 等常驻热区）时：点击不进世界，
        // 转发给 GuiInput 做按钮命中——纯新 Input System 下 IMGUI 收不到触摸，
        // 触屏设备全靠这条转发通道（编辑器鼠标则两条通道都通）。
        if (_interaction == null) _interaction = FindFirstObjectByType<ManagerInteraction>();
        if (_complaint == null) _complaint = FindFirstObjectByType<ComplaintInteraction>();
        if (_events == null) _events = FindFirstObjectByType<DailyEventInteraction>();
        if (_hiring == null) _hiring = FindFirstObjectByType<HiringInteraction>();
        if (_fire == null) _fire = FindFirstObjectByType<FireAlarmIncident>();
        if (_breakdowns == null) _breakdowns = FindFirstObjectByType<BreakdownSystem>();
        bool legacyWorldModal = !WorldManagementHud.IsActive;
        bool panelOpen =
            // 存档面板：静态查询，因为它是按需自动装的（场景文件里没有这个物体）
            legacyWorldModal && (
                SaveSlotPanel.AnyPanelOpen ||
                (_interaction != null && _interaction.PanelOpen) ||
                (_complaint != null && _complaint.PanelOpen) ||
                (_events != null && _events.PanelOpen) ||
                (_hiring != null && _hiring.PanelOpen) ||
                (_fire != null && _fire.PanelOpen) ||
                (_breakdowns != null && _breakdowns.PanelOpen) ||
                RoomDoor.AnyPanelOpen ||
                (ElevatorController.Instance != null && ElevatorController.Instance.PanelOpen) ||
                (ManagerPhone.Instance != null && ManagerPhone.Instance.PanelOpen));
        if (panelOpen || GuiInput.IsInReservedZone(screenPos))
        {
            GuiInput.PublishTap(screenPos);
            TapDebug += $" -> published(panelOpen={panelOpen})";
            return;
        }
        TapDebug += " -> world";

        if (_cam == null) { _cam = Camera.main; if (_cam == null) return; }
        Ray ray = _cam.ScreenPointToRay(screenPos);
        // A large overview can put the camera >200 units away. Interactions use visible colliders,
        // while room selection and floor navigation only need the projected tap on the viewed floor.
        bool hasHit = Physics.Raycast(ray, out RaycastHit hit, _cam.farClipPlane,
                                      Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        int viewedFloor = cameraRig != null ? cameraRig.ViewedFloor
            : FloorMath.FloorIndexForY(manager != null ? manager.transform.position.y : hit.point.y);
        if (!TryProjectRayToFloor(ray, FloorMath.BaseYFor(viewedFloor), out Vector3 movementTarget)) return;
        // 指挥模式：这次点击=指定房间
        if (_interaction != null && _interaction.InCommandMode)
        {
            _interaction.CommandTarget(movementTarget);
            return;
        }

        if (IsDirectorMode && _events != null && _events.TappedLetter(_cam,screenPos,viewedFloor)
            && WorldManagementHud.ReadLetter(_events)) return;

        // Guide labels have no UI raycast target. A drag beginning on a number
        // still pans, and a released tap selects that exact room even over staff.
        if (WorldManagementHud.TryVisitPin(screenPos, viewedFloor)) return;
        if (IsDirectorMode && viewedFloor == 0 && cameraRig != null && cameraRig.Zoom < 9f
            && WorldManagementHud.TryWelcomeFirstArrival(_cam, screenPos)) return;
        if (IsDirectorMode && viewedFloor == 0 && cameraRig != null && cameraRig.Zoom < 9f
            && HotelLobbyAtelier.NoteBox.IntersectRay(ray) && WorldManagementHud.TryReadLobbyNote()) return;
        if (IsDirectorMode && viewedFloor == 0 && cameraRig != null && cameraRig.Zoom < 9f
            && HotelLobbyAtelier.TillBox.IntersectRay(ray) && WorldManagementHud.TryCheckTill()) return;
        if (IsDirectorMode && viewedFloor == 0 && cameraRig != null && cameraRig.Zoom < 9f
            && HotelLobbyAtelier.DisplayBox.IntersectRay(ray) && WorldManagementHud.TryOpenDisplay()) return;
        if (IsDirectorMode && viewedFloor == 0 && cameraRig != null && cameraRig.Zoom < 10f
            && HotelLobbyAtelier.WindowBox.IntersectRay(ray) && WorldManagementHud.TryOpenWindow()) return;
        if (IsDirectorMode && viewedFloor == 0 && cameraRig != null && cameraRig.Zoom >= 9f
            && Mathf.Abs(movementTarget.x) <= 3.1f && movementTarget.z >= -1.4f && movementTarget.z <= 5.8f
            && WorldManagementHud.GoToReception()) return;
        // 点到员工 → 交给监督交互（近=开面板，远=走过去）
        var designDesk=hasHit ? hit.collider.GetComponentInParent<RoomDesignDesk>() : null;
        if(designDesk!=null) { WorldManagementHud.OpenRoomStudio(); return; }
        var business = hasHit ? hit.collider.GetComponentInParent<HotelBusinessHotspot>() : null;
        if (business != null)
        {
            WorldManagementHud.SelectBusiness(business);
            business.Pulse();
            return;
        }

        var facility = hasHit ? hit.collider.GetComponentInParent<StaffFacilityNode>() : null;
        if (facility != null)
        {
            if(IsDirectorMode) { WorldManagementHud.NotifyMessage(GameText.UseChinese ? "员工会自主使用设施；切换亲自巡视可进行现场检查。" : "Staff use these facilities themselves. Switch to Walk for a personal inspection."); return; }
            if (ReturnToManagerIfViewingOtherFloor()) return;
            StaffFacilitySystem.EnsureInScene().OnFacilityTapped(facility, manager);
            ClickMarkerFx.Spawn(facility.Anchor);
            return;
        }

        var staff = hasHit ? hit.collider.GetComponentInParent<StaffAgent>() : null;
        if (staff != null)
        {
            if(IsDirectorMode) { FindFirstObjectByType<ManagerInteraction>()?.InspectStaffRemotely(staff); return; }
            if (ReturnToManagerIfViewingOtherFloor()) return;
            var interaction = FindFirstObjectByType<ManagerInteraction>();
            if (interaction != null) { interaction.OnStaffTapped(staff); return; }
        }

        // The director can select a whole room. Walking keeps the corridor and room floors walkable.
        RoomSceneBinder room;
        if ((IsDirectorMode && TryFindDirectorRoom(ray, viewedFloor, out room)) || TryFindRoomTap(ray, out room))
        {
            if (!IsDirectorMode && WorldManagementHud.IsActive)
                WorldManagementHud.WalkToDoor(room.RoomNumber);
            else WorldManagementHud.SelectRoom(room.RoomNumber);
            return;
        }

        if(IsDirectorMode) { WorldManagementHud.ClearWorldSelection(); return; }
        if (ReturnToManagerIfViewingOtherFloor()) return;
        WorldManagementHud.ClearWorldSelection();
        if (WorldManagementHud.IsActive)
        {
            if (!WorldManagementHud.WalkToPoint(movementTarget)) ClickMarkerFx.SpawnRejected(movementTarget);
            return;
        }
        if (manager != null && manager.TryMoveTo(movementTarget, out Vector3 destination))
        {
            ClickMarkerFx.Spawn(destination);
        }
        else
        {
            ClickMarkerFx.SpawnRejected(movementTarget);
        }
    }

    /// <summary>Remote staff/room inspection never commands movement on a hidden floor.</summary>
    public bool ReturnToManagerIfViewingOtherFloor()
    {
        if (manager == null) manager = FindFirstObjectByType<ManagerController>();
        if (cameraRig == null) cameraRig = FindFirstObjectByType<ManagerCameraRig>();
        if (manager == null || cameraRig == null) return false;
        int actualFloor = ManagerController.NavigationFloor(manager.transform.position.y);
        if (actualFloor == cameraRig.ViewedFloor) return false;
        cameraRig.ReturnToTarget(instant: true);
        WorldManagementHud.ClearWorldSelection();
        WorldManagementHud.NotifyMessage(GameText.UseChinese
            ? "已返回 " + (actualFloor + 1) + " 楼经理身边，请再次点击地面移动。"
            : "Back at manager (floor " + (actualFloor + 1) + "). Tap again to move.");
        TapDebug += " -> returned to manager floor; movement cancelled";
        return true;
    }

    /// <summary>Selects the nearest visible doorway footprint intersected by the ray.</summary>
    public static bool TryFindRoomTap(Ray ray, out RoomSceneBinder selected)
    {
        selected = null;
        float nearestDistance = float.PositiveInfinity;
        RoomSceneBinder[] rooms = FindObjectsByType<RoomSceneBinder>(
            FindObjectsInactive.Exclude,
            FindObjectsSortMode.None);

        for (int i = 0; i < rooms.Length; i++)
        {
            RoomSceneBinder candidate = rooms[i];
            if (candidate == null || candidate.RoomNumber <= 0
                || !candidate.TryGetTapDistance(ray, out float distance)
                || distance >= nearestDistance)
                continue;

            nearestDistance = distance;
            selected = candidate;
        }

        return selected != null;
    }

    /// <summary>
    /// Projects a screen ray onto the manager's current floor. Object colliders
    /// remain useful for selection, but their height cannot move the destination.
    /// </summary>
    public static bool TryProjectRayToFloor(Ray ray, float floorY, out Vector3 point)
    {
        var floor = new Plane(Vector3.up, new Vector3(0f, floorY, 0f));
        if (floor.Raycast(ray, out float distance) && distance >= 0f)
        {
            point = ray.GetPoint(distance);
            point.y = floorY;
            return true;
        }

        point = default;
        return false;
    }
}
