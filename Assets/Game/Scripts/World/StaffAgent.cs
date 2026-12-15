using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Random = System.Random;

[RequireComponent(typeof(NavMeshAgent))]
public class StaffAgent : MonoBehaviour
{
    public enum AgentState
    {
        Idle,
        Traverse,
        WalkToRoom,
        Working,
        RoutineTravel,
        OffShift
    }

    private enum RoutineTravelPurpose
    {
        None,
        Arrival,
        ReturnIdle,
        Patrol,
        BreakRoom,
        Toilet,
        Restock,
        Exit
    }

    [SerializeField] private float cleanSeconds = 5f;
    [SerializeField] private float inspectSeconds = 4f;
    [Tooltip("破败房清垃圾一趟耗时（一趟清不完，要来好几趟）")]
    [SerializeField] private float clearJunkSeconds = 6f;

    private NavMeshAgent _agent;
    private AgentState _state = AgentState.OffShift;
    private StaffShiftState _shiftState = StaffShiftState.OffShift;
    private StaffActivityState _activityState = StaffActivityState.Leaving;
    private StaffTask _task;
    private bool _hasTask;
    private List<(int from, int to)> _hops;
    private int _hopIndex;
    private float _wallTimer;
    private float _speedBuffUntil;
    private float _baseSpeed;
    private float _activityUntil;
    private float _nextRoutineAt;
    private float _nextPersonalNeedAt;
    private int _patrolIndex;
    private int _observedDay = -1;

    private SlackFsm _slack;
    private Random _rng;
    private ManagerController _manager;
    private Room2DDemoDayController _dayController;
    private StaffFacilitySystem _facilities;
    private EmoteBubble _emote;
    private Vector3 _idleAnchor;
    private bool _hasIdleAnchor;
    private Vector3 _routineTarget;
    private RoutineTravelPurpose _routinePurpose;
    private bool _toiletHiding;
    private bool _toiletSlackRecord;

    private float _visibleWorkProgress;
    public float WorkProgress => _state == AgentState.Working && _hasTask ? _visibleWorkProgress : 0f;
    public bool IsClearingDebris => _hasTask && _task.Kind == StaffTaskKind.ClearJunk;
    public int AssignedRoomNumber => _hasTask && _task.Room != null ? _task.Room.roomNumber : 0;
    public StaffMember Member { get; private set; }
    public AgentState State => _state;
    public StaffShiftState ShiftState => _shiftState;
    public StaffActivityState ActivityState => _activityState;
    public bool IsIdle => StaffRoutineLogic.CanAutoAcceptRoomTask(
        Member != null ? Member.Role : StaffRole.Manager,
        _shiftState,
        _activityState,
        _hasTask);
    public bool HasDelayMark { get; private set; }
    public bool IsSlacking => _activityState == StaffActivityState.HidingInToilet
        || (_slack != null && _slack.Current == SlackFsm.State.Slacking);
    internal bool CanTakeDeskPost => _state == AgentState.OffShift
        || _routinePurpose == RoutineTravelPurpose.Arrival
        || _routinePurpose == RoutineTravelPurpose.ReturnIdle
        || (_state == AgentState.Idle && _activityState == StaffActivityState.AtPost);

    private const float DeskPostRadius = 0.8f;
    private bool _assignedDeskPost;
    public bool ProvidesFrontDeskCoverage => Member != null
        && Member.Role == StaffRole.Reception
        && _assignedDeskPost && _state == AgentState.Idle
        && _agent != null && _agent.enabled && _agent.isOnNavMesh
        && _shiftState == StaffShiftState.OnDuty
        && _activityState == StaffActivityState.AtPost
        && FlatDistance(transform.position, _idleAnchor) <= DeskPostRadius;

    private float _grudgeUntil;
    public bool IsGrudging => Time.time < _grudgeUntil;
    public Room2DEntity CurrentTaskRoom => _hasTask ? _task.Room : null;

    public event Action<StaffAgent, Room2DEntity> OnTaskFinished;
    public static event Action<StaffAgent> OnAnyCaught;

    public void Init(StaffMember member, Random rng)
    {
        Member = member;
        _rng = rng ?? new Random();
        if (member != null && (member.Role == StaffRole.Housekeeper || member.Role == StaffRole.Inspector))
        {
            _slack = new SlackFsm(_rng, member.HasTrait(StaffTrait.Lazy), () => member.Morale);
            _slack.OnCaught += HandleCaught;
        }

        _nextPersonalNeedAt = Time.time + StaffRoutineLogic.NextPersonalNeedDelaySeconds(member.Role, _rng);
        _emote = EmoteBubble.Attach(transform);
    }

    public void SetIdleAnchor(Vector3 worldPosition)
    {
        _idleAnchor = worldPosition;
        _hasIdleAnchor = true;
    }

    internal void AssignReceptionAnchor(Vector3 position, bool atDesk)
    {
        if (_assignedDeskPost == atDesk && _hasIdleAnchor && _idleAnchor == position) return;
        _assignedDeskPost = atDesk;
        SetIdleAnchor(position);
        // 改班或替班时调整进行中的到岗路线，不打断如厕、休息或离场。
        if (_routinePurpose == RoutineTravelPurpose.Arrival || _routinePurpose == RoutineTravelPurpose.ReturnIdle)
            StartRoutineTravel(position, _routinePurpose);
        else if (_state == AgentState.Idle && _activityState == StaffActivityState.AtPost
            && FlatDistance(transform.position,position)>DeskPostRadius)
            ReturnToRoleIdle();
    }

    private void Awake()
    {
        _agent = GetComponent<NavMeshAgent>();
        _manager = FindFirstObjectByType<ManagerController>();
        _dayController = FindFirstObjectByType<Room2DDemoDayController>();
        _facilities = StaffFacilitySystem.EnsureInScene();
        _baseSpeed = 3f;
    }

    private void OnDestroy()
    {
        if (_slack != null) _slack.OnCaught -= HandleCaught;
        _facilities?.ReleaseToilet(this);
    }

    public int CurrentFloor => FloorMath.FloorIndexForY(transform.position.y);

    public bool AssignTask(StaffTask task)
    {
        if (task.Room == null || IsGrudging || !IsIdle) return false;

        CancelRoutineTravel();
        _task = task;
        _hasTask = true;
        _slack?.ResetShiftRecord();
        _toiletSlackRecord = false;
        HasDelayMark = false;
        _activityState = StaffActivityState.Travel;

        int targetFloor = FloorMath.FloorIndexForY(task.Room.transform.position.y);
        _hops = FloorNavigator.PlanHops(CurrentFloor, targetFloor);
        _hopIndex = 0;

        if (_hops.Count > 0)
        {
            _state = AgentState.Traverse;
            SetAgentDestination(FloorNavigator.StairPadOf(CurrentFloor));
        }
        else
        {
            _state = AgentState.WalkToRoom;
            SetAgentDestination(task.Room.transform.position);
        }

        return true;
    }

    private void Update()
    {
        var worldHost = HotelSimSceneBridge.Instance;
        if (worldHost != null && (worldHost.IsSuspended || worldHost.AwaitingMorningReport)) return;
        if (HotelSimSceneBridge.Instance != null && HotelSimSceneBridge.Instance.IsSuspended) return;
        ResolveReferences();
        SyncShiftWithClock();

        if (_shiftState == StaffShiftState.OffShift)
        {
            UpdateEmote();
            return;
        }

        if (_state != AgentState.Idle && _state != AgentState.RoutineTravel
            && _state != AgentState.OffShift && _task.Room == null)
        {
            FinishTask();
            return;
        }

        if (IsClearingDebris && worldHost?.Sim != null && !worldHost.Sim.Clearing.IsClearing(AssignedRoomNumber))
        {
            FinishTask();
            return;
        }

        if (_agent != null)
            _agent.speed = Time.time < _speedBuffUntil ? _baseSpeed * 1.35f : _baseSpeed;

        switch (_state)
        {
            case AgentState.Traverse:
                TickTaskTraverse();
                break;
            case AgentState.WalkToRoom:
                TickWalkToRoom();
                break;
            case AgentState.Working:
                TickWork();
                break;
            case AgentState.RoutineTravel:
                TickRoutineTravel();
                break;
            case AgentState.Idle:
                TickRoutineActivity();
                break;
        }

        UpdateEmote();
    }

    private void ResolveReferences()
    {
        if (_manager == null) _manager = FindFirstObjectByType<ManagerController>();
        if (_dayController == null) _dayController = FindFirstObjectByType<Room2DDemoDayController>();
        if (_facilities == null) _facilities = StaffFacilitySystem.EnsureInScene();
    }

    private void SyncShiftWithClock()
    {
        if (_dayController == null || Member == null) return;

        var bridge = HotelSimSceneBridge.Instance;
        if (bridge != null && bridge.TryGetStaffEntry(Member, out StaffSimEntry entry))
        {
            if (!entry.IsOnDuty)
            {
                if (_shiftState != StaffShiftState.OffShift
                    && _shiftState != StaffShiftState.LeavingMap)
                {
                    AbortTask();
                    FloatingTextFx.Spawn(transform.position, "OFF DUTY", Color.gray);
                    BeginLeavingMap();
                }
                _observedDay = _dayController.CurrentDay;
                return;
            }
            if (_shiftState == StaffShiftState.OffShift
                && !_dayController.Clock.DayEndReached)
            {
                _observedDay = _dayController.CurrentDay;
                BeginShift();
                return;
            }
        }

        if (_observedDay != _dayController.CurrentDay)
        {
            _observedDay = _dayController.CurrentDay;
            BeginShift();
            return;
        }

        if (_dayController.Clock.DayEndReached
            && _shiftState != StaffShiftState.EndShift
            && _shiftState != StaffShiftState.LeavingMap
            && _shiftState != StaffShiftState.OffShift)
        {
            _shiftState = StaffShiftState.EndShift;
            if (!_hasTask) BeginLeavingMap();
        }
    }

    internal StaffPostEntry CapturePost(StaffSimEntry staff, int day, HotelScale scale, int desk)
    {
        if (Member==null || _shiftState!=StaffShiftState.OnDuty || !staff.IsOnDuty ||
            _state==AgentState.Working || _state==AgentState.OffShift) return null;
        var routine=StaffPostRoutine.Available;
        if (_hasTask) routine=StaffPostRoutine.RoomVisit;
        else if (_state==AgentState.RoutineTravel)
        {
            switch (_routinePurpose)
            {
                case RoutineTravelPurpose.ReturnIdle: routine=StaffPostRoutine.Return; break;
                case RoutineTravelPurpose.Patrol: routine=StaffPostRoutine.Patrol; break;
                case RoutineTravelPurpose.Restock: routine=StaffPostRoutine.Restock; break;
                case RoutineTravelPurpose.BreakRoom: routine=StaffPostRoutine.Break; break;
                case RoutineTravelPurpose.Toilet: routine=StaffPostRoutine.Toilet; break;
                default: return null;
            }
        }
        else if (_activityState==StaffActivityState.BreakRoom) routine=StaffPostRoutine.Break;
        else if (_activityState==StaffActivityState.Restock) routine=StaffPostRoutine.Restock;
        else if (_activityState==StaffActivityState.PublicToilet || _activityState==StaffActivityState.HidingInToilet)
            routine=StaffPostRoutine.Toilet;
        else if (_activityState!=StaffRoutineLogic.DefaultActivityFor(Member.Role)) return null;
        var p=transform.position;
        return new StaffPostEntry {
            staffId=staff.staffId, role=(int)Member.Role, day=day, scale=(int)scale,
            x=p.x, y=p.y, z=p.z, yaw=transform.eulerAngles.y, desk=desk,
            routine=routine, patrolIndex=_patrolIndex,
            task=_hasTask ? (int)_task.Kind : 0, room=AssignedRoomNumber,
            walking=_state==AgentState.RoutineTravel, hiding=_toiletHiding,
            remaining=Mathf.Max(0,_activityUntil-Time.time),
            routineIn=Mathf.Max(0,_nextRoutineAt-Time.time),
            needIn=Mathf.Max(0,_nextPersonalNeedAt-Time.time)
        };
    }

    internal bool ResumePost(StaffPostEntry post)
    {
        if (_hasTask || Member==null || post.role!=(int)Member.Role || _agent==null ||
            !_agent.isActiveAndEnabled || _shiftState==StaffShiftState.OnDuty) return false;
        // Coordinates only apply to this map. Require an actual nearby floor,
        // replan any movement and let the reception distance check decide cover.
        if (!(Mathf.Abs(post.x)<100 && Mathf.Abs(post.z)<100 && post.y>=-1 && post.y<=32 &&
              post.yaw>=0 && post.yaw<=360 && post.needIn>=0 && post.needIn<=65 &&
              post.routineIn>=0 && post.routineIn<=12 && post.remaining>=0 && post.remaining<=90))
            return false;
        var p=new Vector3(post.x,post.y,post.z);
        if (!NavMesh.SamplePosition(p,out var hit,.8f,_agent.areaMask) ||
            !_agent.Warp(hit.position)) return false;
        CancelRoutineTravel();
        _observedDay=post.day;
        _shiftState=StaffShiftState.OnDuty;
        _state=AgentState.Idle;
        _activityState=StaffRoutineLogic.DefaultActivityFor(Member.Role);
        _nextPersonalNeedAt=Time.time+post.needIn;
        _nextRoutineAt=Time.time+post.routineIn;
        _patrolIndex=Mathf.Clamp(post.patrolIndex,0,100000);
        SetVisible(true);
        transform.rotation=Quaternion.Euler(0,post.yaw,0);
        if (_facilities==null) return true;
        switch (post.routine)
        {
            case StaffPostRoutine.Return: ReturnToRoleIdle(); break;
            case StaffPostRoutine.Patrol:
                if (Member.Role!=StaffRole.Inspector) break;
                int floor=1+Mathf.Max(0,_patrolIndex-1)%Mathf.Max(1,HotelFloorPlan.Floors-1);
                StartRoutineTravel(_facilities.PatrolAnchor(floor,_patrolIndex),RoutineTravelPurpose.Patrol);
                break;
            case StaffPostRoutine.Restock:
                if (Member.Role!=StaffRole.Housekeeper) break;
                if (post.walking)
                    StartRoutineTravel(_facilities.SupportAnchorForFloor(Mathf.Clamp(CurrentFloor,1,2),
                        GetInstanceID()),RoutineTravelPurpose.Restock);
                else ResumeTimedActivity(StaffActivityState.Restock,post);
                break;
            case StaffPostRoutine.Break:
                if (post.walking) StartRoutineTravel(_facilities.BreakRoomAnchor,RoutineTravelPurpose.BreakRoom);
                else ResumeTimedActivity(StaffActivityState.BreakRoom,post);
                break;
            case StaffPostRoutine.Toilet:
                if (!_facilities.TryReserveToilet(this)) { ReturnToRoleIdle(); break; }
                _toiletHiding=post.hiding;
                if (post.walking)
                    StartRoutineTravel(_facilities.PublicToilet.Anchor,RoutineTravelPurpose.Toilet);
                else if (_facilities.BeginStaffToiletUse(this,_toiletHiding))
                {
                    _toiletSlackRecord=_toiletHiding;
                    ResumeTimedActivity(_toiletHiding ? StaffActivityState.HidingInToilet :
                        StaffActivityState.PublicToilet,post);
                }
                else { _facilities.ReleaseToilet(this); ReturnToRoleIdle(); }
                break;
        }
        return true;
    }

    private void ResumeTimedActivity(StaffActivityState state,StaffPostEntry post)
    {
        _activityState=state;
        _activityUntil=Time.time+post.remaining;
    }

    private void BeginShift()
    {
        _facilities?.ReleaseToilet(this);
        _hasTask = false;
        _shiftState = StaffShiftState.Arriving;
        _activityState = StaffActivityState.Travel;
        _toiletSlackRecord = false;
        HasDelayMark = false;
        SetVisible(true);

        Vector3 entry = _facilities != null ? _facilities.ExitPoint : HotelFloorPlan.Entrance;
        if (_agent != null && _agent.enabled && _agent.isOnNavMesh
            && NavMesh.SamplePosition(entry, out NavMeshHit entryHit, 2.5f, NavMesh.AllAreas))
            _agent.Warp(entryHit.position);
        else
            transform.position = entry;

        StartRoutineTravel(_hasIdleAnchor ? _idleAnchor : transform.position, RoutineTravelPurpose.Arrival);
        _nextPersonalNeedAt = Time.time + StaffRoutineLogic.NextPersonalNeedDelaySeconds(Member.Role, _rng);
    }

    private void CompleteArrival()
    {
        _shiftState = StaffShiftState.OnDuty;
        if (Member.Role == StaffRole.Housekeeper && _facilities != null)
        {
            // Housekeeping supplies belong in the guest-floor linen room, not the restaurant kitchen.
            StartRoutineTravel(_facilities.SupportAnchorForFloor(Mathf.Clamp(CurrentFloor,1,2),GetInstanceID()), RoutineTravelPurpose.Restock);
            return;
        }

        EnterDefaultActivity();
    }

    private void BeginLeavingMap()
    {
        _facilities?.ReleaseToilet(this);
        _shiftState = StaffShiftState.LeavingMap;
        _activityState = StaffActivityState.Leaving;
        Vector3 exit = _facilities != null ? _facilities.ExitPoint : HotelFloorPlan.Entrance;
        StartRoutineTravel(exit, RoutineTravelPurpose.Exit);
    }

    private bool Arrived()
    {
        if (_agent == null || !_agent.enabled || !_agent.isOnNavMesh) return true;
        // The body can reach a counter or doorway without its centre hitting
        // the exact waypoint. Two agents avoiding each other can stop 20–30 cm away.
        return !_agent.pathPending && _agent.remainingDistance <=
            Mathf.Max(_agent.stoppingDistance + .15f, _agent.radius + .08f);
    }

    private void TickTaskTraverse()
    {
        if (!Arrived()) return;

        var hop = _hops[_hopIndex];
        _agent.Warp(FloorNavigator.StairExitOf(hop.to));
        _hopIndex++;

        if (_hopIndex < _hops.Count)
            SetAgentDestination(FloorNavigator.StairPadOf(CurrentFloor));
        else
        {
            _state = AgentState.WalkToRoom;
            SetAgentDestination(_task.Room.transform.position);
        }
    }

    private void TickWalkToRoom()
    {
        if (!Arrived()) return;

        if (_task.Kind == StaffTaskKind.Clean && !_task.Room.StartCleaning())
        {
            FinishTask();
            return;
        }

        if (_task.Kind == StaffTaskKind.Inspect && !_task.Room.CanApproveInspection())
        {
            FinishTask();
            return;
        }

        // 走到门口才发现这活没了（玩家取消了清理，或者别人先干完了）——白跑一趟，
        // 但不能站在那儿对着一间正常房间扬灰
        if (_task.Kind == StaffTaskKind.ClearJunk)
        {
            var bridge = HotelSimSceneBridge.Instance;
            if (bridge == null || bridge.Sim == null
                || !bridge.Sim.Clearing.IsClearing(_task.Room.roomNumber))
            {
                FinishTask();
                return;
            }
        }

        StartRoomWork();
    }

    // Only restore an employee who was already working in this room. No time
    // or path is skipped for staff still on their way to work when saved.
    internal bool ResumeOnSite(Room2DEntity room, RoomServiceEntry work)
    {
        bool inspection=work.inspection;
        if (_hasTask || room==null || room.ServiceProgress<=0 || Member==null || _agent==null ||
            !_agent.isActiveAndEnabled || Member.Role!=(inspection ? StaffRole.Inspector : StaffRole.Housekeeper))
            return false;
        if (inspection ? !room.CanApproveInspection() : !room.CanStartCleaning()) return false;
        if (!NavMesh.SamplePosition(room.transform.position,out var hit,1f,NavMesh.AllAreas) ||
            !_agent.Warp(hit.position)) return false;

        CancelRoutineTravel();
        _observedDay=work.serviceDay;
        _shiftState=StaffShiftState.OnDuty;
        _task=new StaffTask(room,inspection ? StaffTaskKind.Inspect : StaffTaskKind.Clean);
        _hasTask=true;
        SetVisible(true);
        transform.rotation=Quaternion.LookRotation(HotelFloorPlan.Room(room.roomNumber).Outward);
        if (!inspection) room.StartCleaning();
        StartRoomWork();
        _wallTimer=work.elapsed>0 && work.elapsed<3600 ? work.elapsed : 0f;
        HasDelayMark=work.delayed;
        _slack?.RestoreWork(work.slackState,work.slackRemaining,work.slackRecorded);
        return true;
    }

    internal void CaptureRoomWork(RoomServiceEntry work)
    {
        work.elapsed=_wallTimer;
        work.delayed=HasDelayMark;
        work.slackState=(int)(_slack?.Current ?? SlackFsm.State.Working);
        work.slackRemaining=_slack?.SecondsLeft ?? 0;
        work.slackRecorded=_slack?.HasRecentSlackRecord ?? false;
    }

    private void StartRoomWork()
    {
        _visibleWorkProgress = _task.Kind == StaffTaskKind.ClearJunk ? 0f : _task.Room.ServiceProgress;
        _wallTimer = 0f;
        _state = AgentState.Working;
        _activityState = StaffActivityState.Working;
    }

    internal float WorkSeconds(StaffTaskKind kind)
    {
        float duration;
        switch (kind)
        {
            case StaffTaskKind.Clean: duration = cleanSeconds; break;
            case StaffTaskKind.ClearJunk: duration = clearJunkSeconds; break;
            default: duration = inspectSeconds; break;
        }
        if (Member != null)
        {
            float speedMultiplier = Mathf.Lerp(0.8f, 1.3f, Member.Attributes.Speed / 100f);
            duration /= speedMultiplier;
        }

        // 团队规模与疲劳（v3 的 HousekeepingTeamModel）在这里变成**看得见的工时**：
        // 一个管家独自干，每间房磨得明显更久；第二个人到位后两人都快起来。
        // 世界场景里 agent 才是清洁模拟的本体（会走路、会摸鱼、会留瑕疵），
        // Sim 只负责"多快"——各管一段，一个关注点只有一个权威。
        if (kind == StaffTaskKind.Clean || kind == StaffTaskKind.ClearJunk)
            duration /= HousekeepingPaceMultiplier();

        return duration;
    }

    // A route estimate must not set a destination or reserve a task. Include
    // the current assignment and the stair route, but never roll staff RNG.
    internal float TravelAndWaitSeconds(Room2DEntity destination)
    {
        Vector3 from = transform.position;
        float delay = 0;
        float speed = Mathf.Max(1f, _baseSpeed);
        void Travel(Vector3 point)
        {
            int f = FloorMath.FloorIndexForY(from.y), t = FloorMath.FloorIndexForY(point.y);
            if (f != t)
            {
                delay += FlatDistance(from, FloorNavigator.StairPadOf(f)) / speed + 1.5f * Mathf.Abs(f - t);
                from = FloorNavigator.StairExitOf(t);
            }
            delay += FlatDistance(from, point) / speed;
            from = point;
        }
        if (_hasTask && _task.Room != null)
        {
            if (_state != AgentState.Working) Travel(_task.Room.transform.position);
            if (_task.Room == destination) return delay;
            delay += WorkSeconds(_task.Kind) * (1 - WorkProgress);
        }
        else if (!IsIdle)
        {
            if (_state == AgentState.RoutineTravel)
            {
                Travel(_routineTarget);
                if (_routinePurpose == RoutineTravelPurpose.Arrival && _facilities != null &&
                    Member != null && Member.Role == StaffRole.Housekeeper)
                {
                    Travel(_facilities.SupportAnchorForFloor(Mathf.Clamp(FloorMath.FloorIndexForY(from.y), 1, 2), GetInstanceID()));
                    delay += 3.5f;
                }
                if (_routinePurpose == RoutineTravelPurpose.Restock) delay += 3.5f;
            }
            else delay += Mathf.Max(0f, _activityUntil - Time.time);
        }
        Travel(destination.transform.position);
        return delay;
    }

    private void TickWork()
    {
        float duration = WorkSeconds(_task.Kind);
        bool productive = true;
        if (_slack != null && _manager != null)
        {
            int managerFloor = FloorMath.FloorIndexForY(_manager.transform.position.y);
            bool onFloor = managerFloor == CurrentFloor;
            bool near = onFloor && FlatDistance(_manager.transform.position, transform.position) < SupervisionTuning.CatchRadius;
            _slack.Tick(Time.deltaTime, onFloor, near);
            productive = _slack.IsProductive;
        }

        _wallTimer += Time.deltaTime;
        // The work already completed belongs to the room. Only new labour
        // depends on today's pace and the worker now holding this task.
        if (productive)
            _visibleWorkProgress = Mathf.Min(1f,_visibleWorkProgress + Time.deltaTime / Mathf.Max(.01f, duration));
        if (_task.Kind!=StaffTaskKind.ClearJunk)
            _task.Room.RecordServiceProgress(_task.Kind==StaffTaskKind.Inspect,_visibleWorkProgress);

        if (!HasDelayMark && _wallTimer > duration * SupervisionTuning.DelayMarkThresholdMultiplier)
            HasDelayMark = true;

        if (_visibleWorkProgress < 1f) return;

        if (_task.Kind == StaffTaskKind.Clean)
        {
            if (_task.Room.CanFinishCleaning())
            {
                _task.Room.FinishCleaning();
                if (Member != null && FlawPolicy.RollFlaw(Member.Attributes.Quality, _rng))
                    RoomFlaw.Add(_task.Room, Member);
            }
        }
        else if (_task.Kind == StaffTaskKind.ClearJunk)
        {
            // 一趟的成果记进 Sim 的进度账。清满了 Sim 会把房转成脏房，
            // 桥的房态同步下一拍就把 v1 的 Blocked 推成 Dirty，客房部接着干。
            var bridge = HotelSimSceneBridge.Instance;
            if (bridge != null && bridge.Sim != null)
            {
                bool finished = bridge.Sim.ApplyJunkClearingVisit(
                    _task.Room.roomNumber, JunkClearingModel.WorkUnitsPerVisit);
                if (finished) bridge.FinishClearingInScene(_task.Room);
                FloatingTextFx.Spawn(transform.position,
                    finished ? GameText.UseChinese ? "清废完成" : "Cleared!"
                        : GameText.UseChinese ? "清废 +" + JunkClearingModel.WorkUnitsPerVisit + "%" : "-" + JunkClearingModel.WorkUnitsPerVisit + "% junk",
                    finished ? new Color(0.35f, 0.95f, 0.4f) : new Color(0.85f, 0.8f, 0.55f));
            }
        }
        else if (_task.Room.CanApproveInspection())
        {
            var flaw = RoomFlaw.Get(_task.Room);
            if (flaw != null && Member != null
                && !FlawPolicy.RollInspectorMiss(Member.Attributes.Quality, _rng))
                RoomFlaw.Clear(_task.Room);

            _task.Room.ApproveInspection();
        }

        FinishTask();
    }

    /// <summary>清洁节奏倍率：>1 表示比基准快。取自 v3 的客房部团队模型——
    /// 独自干 ×0.75、两三人 ×1.00、人多了走廊互相挤，再乘上当班的疲劳系数。
    /// 桥不在场（比如单独打开这个场景调试）时回落成 1，不影响原有手感。</summary>
    private float HousekeepingPaceMultiplier()
    {
        var bridge = HotelSimSceneBridge.Instance;
        if (bridge == null || bridge.Staff == null) return 1f;

        int crew = bridge.Staff.ProductiveCountOfRole(StaffRole.Housekeeper);
        if (crew <= 0) return 1f;

        float pace = HousekeepingTeamModel.PerPersonFactor(crew);
        foreach (var entry in bridge.Staff.Entries)
        {
            if (entry.member != Member) continue;
            pace *= StaffDayModel.FatigueFactor(entry.fatigue);
            break;
        }
        return pace < 0.2f ? 0.2f : pace;   // 再累也不能把一间房拖成无限长
    }

    private void FinishTask()
    {
        var room = _hasTask ? _task.Room : null;
        _hasTask = false;
        _state = AgentState.Idle;
        HasDelayMark = false;
        ResetAgentPath();
        OnTaskFinished?.Invoke(this, room);

        if (_shiftState == StaffShiftState.EndShift)
            BeginLeavingMap();
        else
            ReturnToRoleIdle();
    }

    private void TickRoutineActivity()
    {
        if (_shiftState != StaffShiftState.OnDuty) return;

        if (_activityState == StaffActivityState.BreakRoom
            || _activityState == StaffActivityState.PublicToilet
            || _activityState == StaffActivityState.HidingInToilet
            || _activityState == StaffActivityState.Restock)
        {
            if (Time.time < _activityUntil) return;
            FinishTimedActivity();
            return;
        }

        if (Time.time >= _nextPersonalNeedAt && TryStartPersonalNeed()) return;

        if (Member.Role == StaffRole.Reception)
        {
            if (_activityState != StaffActivityState.AtPost || FlatDistance(transform.position, _idleAnchor) > DeskPostRadius)
                StartRoutineTravel(_idleAnchor, RoutineTravelPurpose.ReturnIdle);
            return;
        }

        if (Member.Role == StaffRole.Inspector && Time.time >= _nextRoutineAt && _facilities != null)
        {
            int floor = 1 + (_patrolIndex % Mathf.Max(1, HotelFloorPlan.Floors - 1));
            Vector3 patrolPoint = _facilities.PatrolAnchor(floor, _patrolIndex++);
            StartRoutineTravel(patrolPoint, RoutineTravelPurpose.Patrol);
        }
    }

    private bool TryStartPersonalNeed()
    {
        _nextPersonalNeedAt = Time.time + StaffRoutineLogic.NextPersonalNeedDelaySeconds(Member.Role, _rng);
        if (_facilities == null) return false;

        bool preferToilet = _rng.NextDouble() < 0.72d;
        if (preferToilet && _facilities.TryReserveToilet(this))
        {
            _toiletHiding = StaffRoutineLogic.ShouldHideInToilet(Member, _rng);
            StartRoutineTravel(_facilities.PublicToilet.Anchor, RoutineTravelPurpose.Toilet);
            return true;
        }

        StartRoutineTravel(_facilities.BreakRoomAnchor, RoutineTravelPurpose.BreakRoom);
        return true;
    }

    private void FinishTimedActivity()
    {
        if (_activityState == StaffActivityState.PublicToilet || _activityState == StaffActivityState.HidingInToilet)
            _facilities?.ReleaseToilet(this);

        ReturnToRoleIdle();
    }

    private void ReturnToRoleIdle()
    {
        if (_shiftState != StaffShiftState.OnDuty) return;

        Vector3 target = _idleAnchor;
        if (Member != null && Member.Role == StaffRole.Housekeeper && _facilities != null)
            target = _facilities.SupportAnchorForFloor(CurrentFloor, GetInstanceID());

        StartRoutineTravel(target, RoutineTravelPurpose.ReturnIdle);
    }

    private void EnterDefaultActivity()
    {
        _state = AgentState.Idle;
        _activityState = StaffRoutineLogic.DefaultActivityFor(Member.Role);
        _nextRoutineAt = Time.time + RandomRange(5f, 10f);
        // A longer return trip must not immediately send the worker on another personal break.
        _nextPersonalNeedAt = Time.time + StaffRoutineLogic.NextPersonalNeedDelaySeconds(Member.Role, _rng);
        ResetAgentPath();
    }

    private void StartRoutineTravel(Vector3 target, RoutineTravelPurpose purpose)
    {
        _routineTarget = SampleDestination(target);
        _routinePurpose = purpose;
        _hops = FloorNavigator.PlanHops(CurrentFloor, FloorMath.FloorIndexForY(_routineTarget.y));
        _hopIndex = 0;
        _state = AgentState.RoutineTravel;

        if (purpose == RoutineTravelPurpose.ReturnIdle)
            _activityState = StaffRoutineLogic.DefaultActivityFor(Member.Role);
        else if (purpose == RoutineTravelPurpose.Patrol)
            _activityState = StaffActivityState.Patrol;
        else if (purpose == RoutineTravelPurpose.Exit)
            _activityState = StaffActivityState.Leaving;
        else
            _activityState = StaffActivityState.Travel;

        SetAgentDestination(_hops.Count > 0 ? FloorNavigator.StairPadOf(CurrentFloor) : _routineTarget);
    }

    private void TickRoutineTravel()
    {
        if (!Arrived()) return;

        if (_hops != null && _hopIndex < _hops.Count)
        {
            var hop = _hops[_hopIndex];
            _agent.Warp(FloorNavigator.StairExitOf(hop.to));
            _hopIndex++;
            SetAgentDestination(_hopIndex < _hops.Count
                ? FloorNavigator.StairPadOf(CurrentFloor)
                : _routineTarget);
            return;
        }

        RoutineTravelPurpose completed = _routinePurpose;
        _routinePurpose = RoutineTravelPurpose.None;
        _state = AgentState.Idle;
        ResetAgentPath();

        switch (completed)
        {
            case RoutineTravelPurpose.Arrival:
                CompleteArrival();
                break;
            case RoutineTravelPurpose.ReturnIdle:
                EnterDefaultActivity();
                break;
            case RoutineTravelPurpose.Patrol:
                _activityState = StaffActivityState.Patrol;
                _nextRoutineAt = Time.time + RandomRange(5f, 9f);
                break;
            case RoutineTravelPurpose.BreakRoom:
                _activityState = StaffActivityState.BreakRoom;
                _activityUntil = Time.time + RandomRange(5f, 9f);
                break;
            case RoutineTravelPurpose.Toilet:
                BeginToiletActivity();
                break;
            case RoutineTravelPurpose.Restock:
                _activityState = StaffActivityState.Restock;
                _activityUntil = Time.time + RandomRange(2.5f, 4.5f);
                break;
            case RoutineTravelPurpose.Exit:
                _shiftState = StaffShiftState.OffShift;
                _activityState = StaffActivityState.Leaving;
                _state = AgentState.OffShift;
                SetVisible(false);
                break;
        }
    }

    private void BeginToiletActivity()
    {
        if (_facilities == null || !_facilities.BeginStaffToiletUse(this, _toiletHiding))
        {
            ReturnToRoleIdle();
            return;
        }

        _activityState = _toiletHiding
            ? StaffActivityState.HidingInToilet
            : StaffActivityState.PublicToilet;
        if (_toiletHiding) _toiletSlackRecord = true;
        _activityUntil = Time.time + StaffRoutineLogic.ToiletDurationSeconds(_toiletHiding, _rng);
    }

    private void CancelRoutineTravel()
    {
        if (_routinePurpose == RoutineTravelPurpose.Toilet) _facilities?.ReleaseToilet(this);
        _routinePurpose = RoutineTravelPurpose.None;
        ResetAgentPath();
    }

    public void HandleToiletInspection(bool caughtHiding)
    {
        _toiletHiding = false;
        _state = AgentState.Idle;
        _activityState = StaffActivityState.Idle;

        if (caughtHiding)
        {
            _toiletSlackRecord = true;
            HasDelayMark = true;
            OnAnyCaught?.Invoke(this);
        }
        else
        {
            Member?.AdjustMorale(StaffRoutineLogic.LegitimateToiletInspectionMoralePenalty);
        }

        if (_shiftState == StaffShiftState.EndShift)
            BeginLeavingMap();
        else
            ReturnToRoleIdle();
    }

    private void HandleCaught() => OnAnyCaught?.Invoke(this);

    public void ApplyCatchChoice(CatchChoice choice)
    {
        var outcome = CatchResolutionLogic.Resolve(choice, Member);
        Member?.AdjustMorale(outcome.MoraleDelta);
        if (outcome.SpeedBuff) _speedBuffUntil = Time.time + 20f;

        if (outcome.GrudgeTriggered)
        {
            _grudgeUntil = Time.time + 30f;
            AbortTask();
            FloatingTextFx.Spawn(transform.position, "HMPH!", new Color(0.85f, 0.2f, 0.55f));
        }

        _slack?.ResetShiftRecord();
        _toiletSlackRecord = false;
        HasDelayMark = false;
    }

    public void AbortTask()
    {
        if (!_hasTask)
        {
            if (_activityState == StaffActivityState.PublicToilet
                || _activityState == StaffActivityState.HidingInToilet)
                _facilities?.ReleaseToilet(this);
            CancelRoutineTravel();
            if (_shiftState == StaffShiftState.OnDuty) ReturnToRoleIdle();
            return;
        }

        if (_state == AgentState.Working
            && _task.Kind == StaffTaskKind.Clean
            && _task.Room != null
            && _task.Room.currentState == Room2DState.Cleaning)
            _task.Room.SetState(Room2DState.Dirty);

        FinishTask();
    }

    public InterrogationVerdict Interrogate()
    {
        bool hasSlackRecord = _toiletSlackRecord || (_slack != null && _slack.HasRecentSlackRecord);
        var verdict = InterrogateLogic.Verdict(hasSlackRecord);
        if (verdict == InterrogationVerdict.WrongAccusation)
        {
            Member?.AdjustMorale(SupervisionTuning.WrongAccusationMoraleDelta);
            HasDelayMark = false;
        }

        return verdict;
    }

    public void Hurry()
    {
        _speedBuffUntil = Time.time + 15f;
        Member?.AdjustMorale(-3);
    }

    private void UpdateEmote()
    {
        if (_emote == null) return;
        if (IsSlacking) _emote.Show(EmoteBubble.Emote.Sleep);
        else if (IsGrudging) _emote.Show(EmoteBubble.Emote.Grudge);
        else if (HasDelayMark) _emote.Show(EmoteBubble.Emote.Delay);
        else _emote.Show(EmoteBubble.Emote.None);
    }

    private void SetAgentDestination(Vector3 target)
    {
        if (_agent == null || !_agent.enabled || !_agent.isOnNavMesh) return;
        _agent.SetDestination(SampleDestination(target));
    }

    private static Vector3 SampleDestination(Vector3 target)
    {
        return NavMesh.SamplePosition(target, out NavMeshHit hit, 2.5f, NavMesh.AllAreas)
            ? hit.position
            : target;
    }

    private void ResetAgentPath()
    {
        if (_agent != null && _agent.enabled && _agent.isOnNavMesh) _agent.ResetPath();
    }

    private void SetVisible(bool visible)
    {
        var floorVisibility = GetComponent<AgentFloorVisibility>();
        if (floorVisibility != null)
        {
            floorVisibility.SetForceHidden(!visible);
            return;
        }
        foreach (var renderer in GetComponentsInChildren<Renderer>(true)) renderer.enabled = visible;
        foreach (var collider in GetComponentsInChildren<Collider>(true)) collider.enabled = visible;
    }

    private float RandomRange(float min, float max)
    {
        if (_rng == null) return min;
        return min + (float)_rng.NextDouble() * (max - min);
    }

    private static float FlatDistance(Vector3 left, Vector3 right)
    {
        Vector3 delta = left - right;
        delta.y = 0f;
        return delta.magnitude;
    }
}
