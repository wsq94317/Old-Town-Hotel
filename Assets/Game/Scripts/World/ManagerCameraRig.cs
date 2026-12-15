using UnityEngine;

/// <summary>Orbit, pan and zoom around the selected floor. Following the manager is explicit.</summary>
[DefaultExecutionOrder(100)]
public class ManagerCameraRig : MonoBehaviour
{
    [SerializeField] private Transform target;
    [SerializeField] private FloorVisibilityController floors;
    [SerializeField] private float followLerp = 8f;
    [SerializeField] private Vector3 cameraOffset = new Vector3(-8, 10, -8);
    [SerializeField] private Vector2 worldMinXZ = new Vector2(-42, -19), worldMaxXZ = new Vector2(42, 19);

    private enum Framing { Free, Room, RoomAbove, Floor, Above, Visit }
    private Framing _framing;
    private Camera _cam;
    private Vector3 _focusPoint, _renderFocus, _roomCentre;
    private Rect _usablePixels;
    private bool _focusInitialized, _followingTarget, _dragging, _snapNextFrame, _rendered;
    private float _yaw = 45, _pitch = 50, _renderYaw = 45, _renderPitch = 50, _zoom = 7.5f;
    private float _subjectHeight;
    private bool _doorwayMargin;
    private Vector3 _visitSize;
    public bool ShowingGuestView => _framing == Framing.Visit;
    private int _roomNumber;

    public bool IsFollowingTarget => _followingTarget;
    // Screen-space annotations need the interpolated pose, including the
    // camera shift used to keep rooms clear of a newly opened card.
    public event System.Action<Camera, Rect> ViewComposed;

    public Vector3 FocusPoint => _focusPoint;
    public int ViewedFloor => floors != null ? floors.CurrentFloor : FloorMath.FloorIndexForY(_focusPoint.y);
    public float Yaw => _yaw;
    public float Pitch => _pitch;
    public float Zoom => _zoom;
    public const float MinimumZoom = 3.5f, MaximumZoom = 68f;
    public bool IsAbove => _framing == Framing.RoomAbove || _framing == Framing.Above;
    public bool IsFloorOverview => _framing == Framing.Floor;
    public bool IsRoomFramed => _framing == Framing.Room || _framing == Framing.RoomAbove;

    private Rect ScreenPixels
    {
        get
        {
            if (_cam == null) _cam = GetComponent<Camera>();
            Rect pixels = _cam != null ? _cam.pixelRect : default;
            return pixels.width > 1 && pixels.height > 1 ? pixels
                : new Rect(0, 0, Mathf.Max(1, Screen.width), Mathf.Max(1, Screen.height));
        }
    }

    private void Awake()
    {
        _cam = GetComponent<Camera>();
        if (floors == null) floors = FindFirstObjectByType<FloorVisibilityController>();
        if (floors != null) floors.OnFloorChanged += HandleFloorChanged;
        if (Application.isPlaying && GetComponent<HotelAdaptiveCutaway>() == null)
            gameObject.AddComponent<HotelAdaptiveCutaway>();
    }

    private void Start() { EnsureFocusInitialized(); _snapNextFrame = true; }
    private void OnDestroy() { if (floors != null) floors.OnFloorChanged -= HandleFloorChanged; }

    public void SetWorldBounds(Vector2 minXZ, Vector2 maxXZ)
    {
        worldMinXZ = Vector2.Min(minXZ, maxXZ);
        worldMaxXZ = Vector2.Max(minXZ, maxXZ);
        if (_focusInitialized) _focusPoint = ClampFocus(_focusPoint);
    }

    /// <summary>HUD-provided safe rectangle in absolute bottom-left screen pixels, never canvas units.</summary>
    public void SetSceneViewport(Rect screenPixels)
    {
        if (_usablePixels == screenPixels) return;
        _usablePixels = screenPixels;
        FitCurrentFraming();
    }

    public void FocusRoom(int roomNumber, bool instant = false) =>
        FocusRoom(roomNumber, HotelFloorPlan.Room(roomNumber).Centre, instant);

    public void FocusRoom(int roomNumber, Vector3 worldCenter, bool instant = false)
    {
        if (roomNumber <= 0 || !Finite(worldCenter.x) || !Finite(worldCenter.y) || !Finite(worldCenter.z)) return;
        // Don't zoom into an empty part of the plan and then travel through several unrelated rooms.
        bool distant = IsFloorOverview || (_renderFocus - worldCenter).sqrMagnitude > 14f * 14f;
        FocusOnPoint(worldCenter, instant || distant);
        _roomNumber = roomNumber;
        _roomCentre = worldCenter;
        SetRoomView(false);
    }

    // A guest's view uses the same unobscured area as a whole-room shot.
    // Any normal camera gesture releases it. Keep the room as the next frame.
    public void ShowGuestView(int number, Vector3 centre, Vector3 size, float yaw, float pitch)
    {
        if (number <= 0 || RoomSelection.Selected != number) return;
        var room = HotelFloorPlan.Room(number);
        FocusOnPoint(new Vector3(centre.x, room.Centre.y, centre.z), true);
        _framing = Framing.Visit;
        _roomNumber = number;
        _roomCentre = room.Centre;
        _visitSize = size;
        _subjectHeight = Mathf.Clamp(centre.y - room.Centre.y, 0, 2);
        _pitch = Mathf.Clamp(pitch, 28, 85);
        _yaw = Mathf.Repeat(yaw, 360);
        FitCurrentFraming();
    }

    public float RoomTurn => IsRoomFramed
        ? Mathf.DeltaAngle(HotelCameraFraming.RoomYaw(_roomNumber) + (IsAbove ? 0f : 12f), _yaw)
        : 0f;

    private void SetRoomView(bool above)
    {
        _doorwayMargin = true;
        _framing = above ? Framing.RoomAbove : Framing.Room;
        _yaw = Mathf.Repeat(HotelCameraFraming.RoomYaw(_roomNumber) + (above ? 0f : 12f), 360);
        _pitch = above ? HotelCameraFraming.OverviewPitch : 54f;
        _subjectHeight = HotelCameraFraming.RoomSize.y * .5f;
        FitCurrentFraming();
    }

    public void FocusPreferredRoom(int number)
    {
        FocusRoom(number);
        if (HotelPreferences.RoomsFromAbove) SetRoomView(true);
    }

    public void SetRoomAngle(bool above)
    {
        if (!IsRoomFramed || above == IsAbove) return;
        float turn = RoomTurn;
        SetRoomView(above);
        if (Mathf.Abs(turn) > .01f) RotateStep(turn);
    }

    public void CycleCameraView()
    {
        if (_framing == Framing.Room)
        {
            SetRoomAngle(true);
            return;
        }
        if (_framing == Framing.RoomAbove || _framing == Framing.Above) { ViewEntireFloor(); return; }
        int selected = _roomNumber > 0 ? _roomNumber : RoomSelection.Selected;
        if (selected > 0)
        {
            if (_roomNumber == selected) FocusRoom(selected, _roomCentre);
            else FocusRoom(selected);
            return;
        }
        if (IsFloorOverview) { ResetView(); return; }
        SetOverhead(true);
    }

    // A quarter-turn is relative to the current room, including in plan view.
    public void RotateStep(float degrees)
    {
        if (IsRoomFramed)
        {
            _yaw = Mathf.Repeat(_yaw + degrees, 360);
            FitCurrentFraming();
            return;
        }
        if (IsFloorOverview)
        {
            _overviewOffset = Mathf.Repeat(_overviewOffset + degrees, 360);
            FitCurrentFraming();
            return;
        }
        OrbitBy(degrees);
    }

    private float _overviewOffset;
    private Vector3 _beforePlan;
    private float _beforePlanPitch, _beforePlanYaw, _beforePlanSize;
    private bool _canReturn;
    private bool _grabbingPlan, _firstPan;
    private float _planDragSize;
    private Vector2 _planFinger;
    private Vector3 _planAnchor;
    private int _lastPlanRoom;
    public int PreviousRoom => _lastPlanRoom > 0 && _lastPlanRoom / 100 == ViewedFloor + 1
        && RoomSelection.Selected == 0 ? _lastPlanRoom : 0;

    public void ShowReception()
    {
        _yaw = 14;
        _pitch = 36;
        SetZoom(6.5f);
        FocusOnPoint(new Vector3(.18f, FloorMath.BaseYFor(0), 4.15f), true);
    }

    public void ShowFloorOrReturn()
    {
        if (PreviousRoom > 0)
        {
            WorldManagementHud.SelectRoom(PreviousRoom);
            return;
        }
        if (IsRoomFramed)
        {
            if (IsAbove == HotelPreferences.RoomsFromAbove) SetRoomAngle(!IsAbove);
            else ViewEntireFloor();
            return;
        }
        if (RoomSelection.Selected > 0) { FocusPreferredRoom(RoomSelection.Selected); return; }
        if (!IsFloorOverview) { ViewEntireFloor(); return; }
        if (!_canReturn || FloorMath.FloorIndexForY(_beforePlan.y) != ViewedFloor)
        {
            if (ViewedFloor == 0) ShowReception();
            else ResetView();
            return;
        }
        _yaw = _beforePlanYaw;
        _pitch = _beforePlanPitch;
        SetZoom(_beforePlanSize);
        FocusOnPoint(_beforePlan,true);
    }

    public void ViewEntireFloor()
    {
        if (!IsFloorOverview)
        {
            if (RoomSelection.Selected > 0) _lastPlanRoom = RoomSelection.Selected;
            else if (IsRoomFramed) _lastPlanRoom = _roomNumber;
            _beforePlan = _focusPoint;
            _beforePlanPitch = _pitch;
            _beforePlanYaw = _yaw;
            _beforePlanSize = _zoom;
            _canReturn = _zoom < 38;
        }
        _overviewOffset = 0;
        EnsureFocusInitialized();
        _doorwayMargin = false;
        _followingTarget = _dragging = false;
        _framing = Framing.Floor;
        _focusPoint = new Vector3(0, FloorMath.BaseYFor(ViewedFloor), 0);
        _subjectHeight = HotelCameraFraming.FloorSize.y * .5f;
        _snapNextFrame = true;
        FitCurrentFraming();
    }

    private Rect CompositionArea(Rect screen)
    {
        var visible = HotelCameraFraming.VisibleArea(screen, _usablePixels);
        return _doorwayMargin ? HotelCameraFraming.RoomArea(visible) : visible;
    }

    private void FitCurrentFraming()
    {
        if (!IsRoomFramed && !IsFloorOverview && !ShowingGuestView) return;
        Rect screen = ScreenPixels;
        Rect visible = CompositionArea(screen);
        if (IsFloorOverview)
        {
            _yaw = Mathf.Repeat(HotelCameraFraming.OverviewYaw(visible) + _overviewOffset, 360);
            _pitch = HotelCameraFraming.OverviewPitch;
        }
        var box = ShowingGuestView ? _visitSize : IsFloorOverview ? HotelCameraFraming.FloorSize : HotelCameraFraming.RoomSize;
        _zoom = Mathf.Clamp(HotelCameraFraming.SizeFor(box, Quaternion.Euler(_pitch, _yaw, 0),
                                                       screen.height, visible), MinimumZoom, 320f);
    }

    // Narrow play areas can require more than the legacy 68-unit limit to show a whole storey.
    private float ZoomLimit()
    {
        if (_usablePixels.width < 2 || _usablePixels.height < 2) return Mathf.Max(MaximumZoom, _zoom);
        Rect screen = ScreenPixels;
        var visible = HotelCameraFraming.VisibleArea(screen, _usablePixels);
        var rotation = Quaternion.Euler(HotelCameraFraming.OverviewPitch, HotelCameraFraming.OverviewYaw(visible), 0);
        float fit = HotelCameraFraming.SizeFor(HotelCameraFraming.FloorSize, rotation, screen.height, visible);
        return Mathf.Clamp(fit * 1.15f, MaximumZoom, 320f);
    }

    public void ReleaseFraming()
    {
        _framing = Framing.Free;
        _roomNumber = 0;
    }

    private void HandleFloorChanged(int floor)
    {
        EnsureFocusInitialized();
        if (!IsFloorOverview) ReleaseFraming();
        if (_followingTarget && target != null) _focusPoint = ClampFocus(target.position);
        else _focusPoint.y = FloorMath.BaseYFor(floor);
        _snapNextFrame = true;
    }

    public void BeginFreeLook()
    {
        EnsureFocusInitialized();
        _grabbingPlan = IsFloorOverview;
        _firstPan = true;
        _planDragSize = _zoom;
        // Pick up the rendered position if the player grabs a moving transition.
        if (_rendered && !_snapNextFrame && !_dragging)
        {
            _focusPoint = ClampFocus(_renderFocus);
            if (IsRoomFramed)
            {
                _yaw = Mathf.Repeat(_renderYaw, 360);
                _pitch = _renderPitch;
            }
        }
        ReleaseFraming();
        _followingTarget = false;
        _dragging = true;
    }

    public void EndFreeLook() { _dragging = _grabbingPlan = false; }

    public void ApplyScreenDrag(Vector2 from, Vector2 to)
    {
        if (!_dragging) BeginFreeLook();
        if (_grabbingPlan)
        {
            // At full fit both axes can already be against their limits. Ease
            // into the grabbed part of the plan, retaining the point under the
            // finger when the zoom changes. Multi-touch owns its own zoom.
            var screen = ScreenPixels;
            var visible = CompositionArea(screen);
            if (_firstPan)
            {
                _firstPan = false;
                _planFinger = from;
                _planAnchor = _focusPoint + HotelCameraFraming.FloorOffset(from, visible.center,
                    screen.height, _planDragSize, _renderYaw, _renderPitch);
            }
            float travel = (to - _planFinger).magnitude / Mathf.Max(1, Mathf.Min(visible.width,visible.height));
            _zoom = Mathf.Min(_zoom,_planDragSize * Mathf.Lerp(1,.57f,travel * 3.5f));
            MoveFocus(_planAnchor - HotelCameraFraming.FloorOffset(to, visible.center,
                screen.height, _zoom, _renderYaw, _renderPitch));
            return;
        }
        var delta = HotelCameraFraming.FloorOffset(from, to, ScreenPixels.height, _zoom, _renderYaw, _renderPitch);
        MoveFocus(_focusPoint + delta);
    }

    // At wide zoom a pan should stop at the last wing. Keep a little street
    // visible, while preventing empty terrain from occupying most of the view.
    private void MoveFocus(Vector3 target)
    {
        if (_zoom > 14)
        {
            Rect screen = ScreenPixels;
            Rect visible = CompositionArea(screen);
            float unit = _zoom / Mathf.Max(1,screen.height);
            float w = visible.width * unit;
            float d = visible.height * unit / Mathf.Max(.3f,Mathf.Sin(_renderPitch*Mathf.Deg2Rad));
            float c = Mathf.Abs(Mathf.Cos(_renderYaw * Mathf.Deg2Rad));
            float s = Mathf.Abs(Mathf.Sin(_renderYaw * Mathf.Deg2Rad));
            var margin = new Vector2(c*w+s*d,s*w+c*d) * (.87f*Mathf.InverseLerp(14,40,_zoom));
            margin = Vector2.Min(margin,(worldMaxXZ - worldMinXZ)*.5f);
            target.x = Mathf.Clamp(target.x, worldMinXZ.x+margin.x,worldMaxXZ.x-margin.x);
            target.z = Mathf.Clamp(target.z, worldMinXZ.y+margin.y,worldMaxXZ.y-margin.y);
        }
        _focusPoint = ClampFocus(target);
        _renderFocus = _focusPoint;
        int room = RoomSelection.Selected;
        if (room <= 0) return;
        var centre = HotelFloorPlan.Room(room).Centre;
        if (Mathf.Abs(centre.x - _focusPoint.x) <= 3.3f && Mathf.Abs(centre.z - _focusPoint.z) <= 3.3f
            && room / 100 == ViewedFloor + 1) return;
        WorldManagementHud.ClearWorldSelection();
        _doorwayMargin = false;
        _subjectHeight = 0;
    }

    public void OrbitBy(float yawDegrees, float pitchDegrees = 0)
    {
        if (!Finite(yawDegrees) || !Finite(pitchDegrees)) return;
        EnsureFocusInitialized();
        ReleaseFraming();
        // Orbit preserves the current pivot, including a moving manager.
        // Only panning or choosing a different subject leaves follow mode.
        _yaw = Mathf.Repeat(_yaw + yawDegrees, 360);
        _pitch = Mathf.Clamp(_pitch + pitchDegrees, 28, 85);
    }

    public void ZoomBy(float amount)
    {
        if (Finite(amount)) SetZoom(_zoom + amount * Mathf.Max(1, _zoom * .14f));
    }

    public void SetZoom(float value)
    {
        if (!Finite(value)) return;
        ReleaseFraming();
        _zoom = Mathf.Clamp(value, MinimumZoom, ZoomLimit());
        if (_cam == null) _cam = GetComponent<Camera>();
        if (_cam != null) _cam.orthographicSize = _zoom;
    }

    public void ZoomAt(float value, Vector2 screenPoint)
    {
        if (!Finite(value)) return;
        if (_followingTarget && !_dragging) { SetZoom(value); return; }
        Rect screen = ScreenPixels;
        float old = _zoom;
        float next = Mathf.Clamp(value, MinimumZoom, ZoomLimit());
        if (Mathf.Approximately(old, next)) return;
        bool dragging = _dragging;
        BeginFreeLook();
        _grabbingPlan = false;
        _zoom = next;
        var centre = CompositionArea(screen).center;
        MoveFocus(_focusPoint + HotelCameraFraming.FloorOffset(
            screenPoint, centre, screen.height, old - next, _renderYaw, _renderPitch));
        if (!dragging) EndFreeLook();
    }

    public void PanBy(Vector2 direction, float seconds)
    {
        BeginFreeLook();
        var axis = Vector2.ClampMagnitude(direction, 1);
        var delta = Quaternion.Euler(0, _yaw, 0) * new Vector3(axis.x, 0, axis.y);
        MoveFocus(_focusPoint + delta * (_zoom * 1.35f * seconds));
        EndFreeLook();
    }

    public void SetOverhead(bool overhead)
    {
        ReleaseFraming();
        _framing = overhead ? Framing.Above : Framing.Free;
        _pitch = overhead ? HotelCameraFraming.OverviewPitch : 50;
        _followingTarget = false;
    }

    public void ResetView()
    {
        ReleaseFraming();
        _doorwayMargin = false;
        _yaw = 45;
        _pitch = 50;
        _subjectHeight = 0;
        SetZoom(7.5f);
        _followingTarget = false;
    }

    public void ViewFloor(int floor)
    {
        EnsureFocusInitialized();
        _doorwayMargin = false;
        _followingTarget = _dragging = false;
        _lastPlanRoom = 0;
        _roomNumber = 0;
        if (!IsFloorOverview) ReleaseFraming();
        if (floors == null) floors = FindFirstObjectByType<FloorVisibilityController>();
        if (floors != null) floors.ShowFloor(floor);
        _focusPoint.y = FloorMath.BaseYFor(floor);
        _focusPoint = ClampFocus(_focusPoint);
        _snapNextFrame = true;
    }

    public void ReturnToTarget(bool instant = false)
    {
        if (target == null) return;
        bool reset = _zoom > 14 || IsFloorOverview || IsRoomFramed;
        if (RoomSelection.Selected > 0) WorldManagementHud.ClearWorldSelection();
        if (reset) ResetView();
        Vector3 position = target.position;
        position.y = Mathf.Max(position.y, FloorMath.BaseYFor(ManagerController.NavigationFloor(position.y)));
        FocusOnPoint(position, instant);
        _followingTarget = true;
        _subjectHeight = .8f;
    }

    public void FocusOnPoint(Vector3 point, bool instant = false)
    {
        if (!Finite(point.x) || !Finite(point.y) || !Finite(point.z)) return;
        EnsureFocusInitialized();
        ReleaseFraming();
        _doorwayMargin = false;
        _followingTarget = _dragging = false;
        _lastPlanRoom = 0;
        _subjectHeight = 0;
        if (floors == null) floors = FindFirstObjectByType<FloorVisibilityController>();
        int floor = FloorMath.FloorIndexForY(point.y);
        bool changed = ViewedFloor != floor;
        if (floors != null) floors.ShowFloor(floor);
        _focusPoint = ClampFocus(point);
        _snapNextFrame = _snapNextFrame || instant || changed;
    }

    // A temporary venue close-up should never replace the player's hotel
    // viewpoint in an autosave, including when the app goes to the background.
    internal HotelPresentationState ViewBeforePreview { get; set; }

    public void CaptureView(HotelPresentationState state)
    {
        if (state == null) return;
        var view = ViewBeforePreview;
        state.hasCameraView = true;
        state.cameraView = view?.cameraView ?? (IsFloorOverview ? HotelCameraView.Floor
            : ShowingGuestView ? HotelCameraView.Room
            : IsRoomFramed ? IsAbove ? HotelCameraView.RoomAbove : HotelCameraView.Room
            : IsAbove ? HotelCameraView.Above : HotelCameraView.Free);
        state.cameraRoom = view?.cameraRoom ?? (IsFloorOverview ? _lastPlanRoom
            : IsRoomFramed || ShowingGuestView ? _roomNumber : 0);
        state.cameraTurn = view?.cameraTurn ?? (IsFloorOverview ? _overviewOffset : RoomTurn);
        state.cameraX = view?.cameraX ?? _focusPoint.x;
        state.cameraY = view?.cameraY ?? _focusPoint.y;
        state.cameraZ = view?.cameraZ ?? _focusPoint.z;
        state.cameraYaw = view?.cameraYaw ?? _yaw;
        state.cameraPitch = view?.cameraPitch ?? _pitch;
        state.cameraZoom = view?.cameraZoom ?? _zoom;
        if (view == null && ShowingGuestView)
        {
            // Re-enter on the whole room instead of a close-up without its caption.
            state.cameraX = _roomCentre.x;
            state.cameraY = _roomCentre.y;
            state.cameraZ = _roomCentre.z;
            state.cameraYaw = HotelCameraFraming.RoomYaw(_roomNumber);
            state.cameraPitch = 54;
            state.cameraZoom = Mathf.Max(7.5f, _zoom);
        }
    }

    public void RestoreView(HotelPresentationState state)
    {
        if (state == null || !state.hasCameraView)
        {
            if (state != null && state.viewControlMode == 1) { ReturnToTarget(true); return; }
            if (ViewedFloor == 0) ShowReception();
            else { BeginFreeLook(); EndFreeLook(); }
            return;
        }
        if (!Finite(state.cameraX) || !Finite(state.cameraY) || !Finite(state.cameraZ)
            || !Finite(state.cameraYaw) || !Finite(state.cameraPitch) || !Finite(state.cameraZoom)) return;
        _yaw = Mathf.Repeat(state.cameraYaw, 360);
        _pitch = Mathf.Clamp(state.cameraPitch, 28, 85);
        SetZoom(state.cameraZoom);
        FocusOnPoint(new Vector3(state.cameraX, state.cameraY, state.cameraZ), true);
        if (state.viewControlMode == 1) { ReturnToTarget(true); return; }
        float turn = Finite(state.cameraTurn) ? Mathf.Repeat(state.cameraTurn, 360) : 0;
        bool roomHere = HotelFloorPlan.HasRoom(state.cameraRoom) && state.cameraRoom / 100 == ViewedFloor + 1;
        switch (state.cameraView)
        {
            case HotelCameraView.Legacy:
                // Compact hotels fit inside the old forty-unit cutoff. Recover the
                // old centred plan only when no explicit framing was recorded.
                if (!Mathf.Approximately(_pitch, HotelCameraFraming.OverviewPitch)
                    || Mathf.Abs(state.cameraX) + Mathf.Abs(state.cameraZ) >= .01f
                    || state.cameraZoom < Mathf.Min(40, .51f * HotelFloorPlan.Width)) return;
                turn = Mathf.DeltaAngle(HotelCameraFraming.OverviewYaw(CompositionArea(ScreenPixels)), _yaw);
                goto case HotelCameraView.Floor;
            case HotelCameraView.Floor:
                ViewEntireFloor();
                _canReturn = false;
                _lastPlanRoom = roomHere ? state.cameraRoom : 0;
                RotateStep(turn);
                break;
            case HotelCameraView.Room:
            case HotelCameraView.RoomAbove:
                if (!roomHere) return;
                FocusRoom(state.cameraRoom, true);
                if (state.cameraView == HotelCameraView.RoomAbove) SetRoomView(true);
                RotateStep(turn);
                break;
            case HotelCameraView.Above:
                SetOverhead(true);
                break;
        }
    }

    private void LateUpdate()
    {
        EnsureFocusInitialized();
        FitCurrentFraming();
        if (_followingTarget && target != null) _focusPoint = ClampFocus(target.position);
        bool snap = !_rendered || _snapNextFrame || HotelPreferences.ReduceMotion;
        float blend = 1 - Mathf.Exp(-Mathf.Max(1, followLerp) * Time.unscaledDeltaTime);
        _renderYaw = snap ? _yaw : Mathf.LerpAngle(_renderYaw, _yaw, blend * 1.6f);
        _renderPitch = snap ? _pitch : Mathf.Lerp(_renderPitch, _pitch, blend * 1.6f);
        _renderFocus = snap || _dragging ? _focusPoint : Vector3.Lerp(_renderFocus, _focusPoint, blend);
        var rotation = Quaternion.Euler(_renderPitch, _renderYaw, 0);
        var screen = ScreenPixels;
        var visible = CompositionArea(screen);
        if (IsRoomFramed || IsFloorOverview)
        {
            // During a turn the room can be wider than either endpoint. Keep the silhouette inside the card gap.
            float intermediate = HotelCameraFraming.SizeFor(IsFloorOverview ? HotelCameraFraming.FloorSize : HotelCameraFraming.RoomSize, rotation, screen.height, visible);
            _zoom = Mathf.Clamp(intermediate, _zoom, 320f);
        }
        cameraOffset = HotelCameraFraming.CameraOffset(rotation, _zoom, screen, visible);
        // Interpolate the subject, never the camera's position on the orbit. This keeps rotations centred.
        transform.SetPositionAndRotation(_renderFocus + Vector3.up * _subjectHeight + cameraOffset, rotation);
        if (_cam != null)
        {
            _cam.orthographic = true;
            _cam.orthographicSize = _zoom;
            _cam.farClipPlane = Mathf.Max(_cam.farClipPlane, Mathf.Max(400, _zoom * 3f));
            ViewComposed?.Invoke(_cam, visible);
        }
        _snapNextFrame = false;
        _rendered = true;
    }

    private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

    private void EnsureFocusInitialized()
    {
        if (_focusInitialized) return;
        _focusPoint = target != null ? ClampFocus(target.position) : ClampFocus(transform.position - cameraOffset);
        _focusInitialized = true;
    }

    private Vector3 ClampFocus(Vector3 focus)
    {
        focus.x = Mathf.Clamp(focus.x, worldMinXZ.x, worldMaxXZ.x);
        focus.z = Mathf.Clamp(focus.z, worldMinXZ.y, worldMaxXZ.y);
        return focus;
    }
}
