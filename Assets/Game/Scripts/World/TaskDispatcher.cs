using System.Collections.Generic;
using UnityEngine;

// 自动派活宿主：节拍扫描房态，把任务派给空闲的 HSK/INSP 纸片人。
// 决策在 TaskDispatchLogic（纯逻辑，有测试）；本组件只管节拍、claim 表和回收。
public class TaskDispatcher : MonoBehaviour
{
    [SerializeField] private StaffAgentSpawner spawner;
    [SerializeField] private Room2DPrototypeDemandLoop demandLoop;
    [SerializeField] private float scanIntervalSeconds = 0.5f;

    private readonly HashSet<Room2DEntity> _claimed = new HashSet<Room2DEntity>();
    private readonly HashSet<StaffAgent> _subscribed = new HashSet<StaffAgent>();
    private float _timer;
    private readonly List<int> _priorityRooms=new List<int>();
    public IReadOnlyList<int> PriorityRooms => _priorityRooms;
    public int PriorityRevision { get; private set; }
    public bool IsPriority(int roomNumber)=>_priorityRooms.Contains(roomNumber);
    public void CaptureTo(WorldState world) { if(world!=null)world.servicePriorityRooms=new List<int>(_priorityRooms); }
    public void RestoreFrom(WorldState world)
    {
        _priorityRooms.Clear();
        if(world?.servicePriorityRooms!=null)foreach(int room in world.servicePriorityRooms)if(!_priorityRooms.Contains(room))_priorityRooms.Add(room);
        PriorityRevision++;
    }
    public void RemovePriority(int room)
    {
        if (_priorityRooms.Remove(room)) PriorityRevision++;
    }

    // A shift change can happen within the same simulation minute, notably
    // during the first frames after opening. Forecasting never dispatches work.
    internal int StaffingKey
    {
        get
        {
            int key = 1;
            if (spawner == null) return key;
            unchecked
            {
                foreach (var agent in spawner.Agents)
                {
                    if (agent == null || agent.Member == null || !agent.isActiveAndEnabled) continue;
                    key = key * 31 + (int)agent.Member.Role;
                    key = key * 31 + (int)agent.ShiftState;
                    key = key * 31 + agent.AssignedRoomNumber;
                }
            }
            return key;
        }
    }

    internal void CaptureServiceWorkers(RoomsState saved,HotelSimSceneBridge bridge)
    {
        if (saved?.partialService==null || bridge?.Sim==null) return;
        foreach (var work in saved.partialService)
        {
            var actor=StaffAtRoom(work.room);
            if (actor==null || actor.IsClearingDebris || actor.State!=StaffAgent.AgentState.Working ||
                actor.ShiftState!=StaffShiftState.OnDuty || !bridge.TryGetStaffEntry(actor.Member,out var entry) ||
                !entry.IsOnDuty) continue;
            actor.CaptureRoomWork(work);
            work.staffId=entry.staffId;
            work.serviceDay=bridge.Clock.CurrentDay;
        }
    }

    internal void ResumeServiceWorkers(RoomsState saved,HotelSimSceneBridge bridge)
    {
        if (saved?.partialService==null || bridge?.Sim==null || spawner==null ||
            demandLoop?.rooms==null || bridge.Clock.DayEndReached) return;
        foreach (var work in saved.partialService)
        {
            if (work==null || work.staffId<=0 || work.serviceDay!=bridge.Clock.CurrentDay ||
                !bridge.Rooms.Contains(work.room) || bridge.Sim.HasActiveStay(work.room)) continue;
            var room=FindRoom(work.room);
            if (room==null || _claimed.Contains(room) || !(work.fraction>0 && work.fraction<1) ||
                !Mathf.Approximately(room.ServiceProgress,work.fraction)) continue;
            foreach (var actor in spawner.Agents)
            {
                if (actor==null || !bridge.TryGetStaffEntry(actor.Member,out var staff) ||
                    !staff.IsOnDuty || staff.staffId!=work.staffId ||
                    !actor.ResumeOnSite(room,work)) continue;
                EnsureSubscribed(actor);
                _claimed.Add(room);
                if (!work.inspection) bridge.Rooms.SetState(work.room,RoomSimState.Cleaning);
                break;
            }
        }
    }

    internal bool ResumeRoomVisit(StaffAgent agent, StaffPostEntry post, HotelSim sim)
    {
        if (demandLoop?.rooms==null || agent.Member==null || !sim.Rooms.Contains(post.room) ||
            sim.HasActiveStay(post.room)) return false;
        var room=FindRoom(post.room);
        if (room==null || _claimed.Contains(room)) return false;
        var kind=(StaffTaskKind)post.task;
        switch (kind)
        {
            case StaffTaskKind.ClearJunk:
                if (agent.Member.Role!=StaffRole.Housekeeper || !sim.Clearing.IsClearing(post.room)) return false;
                break;
            case StaffTaskKind.Clean:
                if (agent.Member.Role!=StaffRole.Housekeeper || !room.CanStartCleaning()) return false;
                break;
            case StaffTaskKind.Inspect:
                if (agent.Member.Role!=StaffRole.Inspector || !room.CanApproveInspection()) return false;
                break;
            default: return false;
        }
        if (!agent.AssignTask(new StaffTask(room,kind))) return false;
        EnsureSubscribed(agent);
        _claimed.Add(room);
        return true;
    }

    public float PendingServiceProgress(int room)
    {
        if (demandLoop == null || demandLoop.rooms == null || room <= 0) return 0;
        var target=FindRoom(room);
        return target!=null ? target.ServiceProgress : 0f;
    }

    public StaffAgent StaffAtRoom(int room)
    {
        if (spawner == null || room <= 0) return null;
        var agents = spawner.Agents;
        for (int i = 0; i < agents.Count; ++i)
        {
            var agent = agents[i];
            if (agent != null && agent.AssignedRoomNumber == room) return agent;
        }
        return null;
    }

    // Describe the actual dispatch queue without assigning anything. A
    // different room is only reported when every on-duty worker is occupied.
    public void ReadCoverage(StaffRole role, out int onDuty, out int busyAt, out bool arriving)
    {
        onDuty = busyAt = 0;
        arriving = false;
        if (spawner == null) return;
        int busy = 0;
        var agents = spawner.Agents;
        for (int i = 0; i < agents.Count; ++i)
        {
            var agent = agents[i];
            if (agent == null || agent.Member == null || agent.Member.Role != role) continue;
            if (agent.ShiftState == StaffShiftState.Arriving) arriving = true;
            if (agent.ShiftState != StaffShiftState.OnDuty) continue;
            ++onDuty;
            if (agent.AssignedRoomNumber > 0)
            {
                ++busy;
                busyAt = agent.AssignedRoomNumber;
            }
        }
        if (busy != onDuty) busyAt = 0;
    }

    // Forecast today's queue, not tomorrow's staffing or future breaks.
    // Inspection and housekeeping run concurrently but the last inspection
    // must wait until this room is clean. No mutation of the live queue.
    public bool TryForecastReady(int number, out int fromMinute, out int untilMinute)
    {
        fromMinute = untilMinute = 0;
        var bridge = HotelSimSceneBridge.Instance;
        var sim = bridge?.Sim;
        if (sim == null || spawner == null || demandLoop?.rooms == null || !sim.Rooms.Contains(number)) return false;
        var target = FindRoom(number);
        if (target == null) return false;
        var state = sim.Rooms.At(number).state;
        bool debris = sim.Clearing.IsClearing(number);
        bool inspection = state == RoomSimState.AwaitingInspection;
        bool departure = state == RoomSimState.Occupied && bridge.CanCheckOutDeparture(number);
        if (!departure && !debris && !inspection && state != RoomSimState.Dirty && state != RoomSimState.Cleaning) return false;
        float departureWait = departure ? Mathf.Max(0, demandLoop.occupiedDurationSeconds - target.stateElapsedSeconds) : 0;

        var assigned = StaffAtRoom(number);
        int rank = _priorityRooms.IndexOf(number);
        int ahead = 0, inspections = 0, hauling = 0, sameQueue = 0;
        int remaining = debris ? JunkClearingModel.VisitsRemaining(sim.Clearing.WorkDoneOn(number)) : 0;
        foreach (var other in demandLoop.rooms)
        {
            if (other == null || other == target || _claimed.Contains(other)) continue;
            int n = other.roomNumber;
            int otherRank = _priorityRooms.IndexOf(n);
            bool earlier = otherRank >= 0 && (rank < 0 || otherRank < rank);
            bool before = rank < 0 && (otherRank >= 0 || TaskDispatchLogic.WaitedLonger(other, target));
            if (other.currentState == Room2DState.AwaitingInspection &&
                (earlier || (rank < 0 && (!inspection || before)))) ++inspections;
            if (inspection) continue;
            if (sim.Clearing.IsClearing(n))
            {
                int trips = JunkClearingModel.VisitsRemaining(sim.Clearing.WorkDoneOn(n));
                if (earlier || (rank < 0 && (sim.ClearRuinsFirst || debris) &&
                    (!debris || trips < remaining || (trips == remaining && n < number)))) hauling += trips;
            }
            else if (other.currentState == Room2DState.Dirty && (earlier || (rank < 0 && !sim.ClearRuinsFirst && debris)))
                ++ahead;
            else if (other.currentState == Room2DState.Dirty && !debris && (departure || before)) ++sameQueue;
            else if (departure && other.currentState == Room2DState.Occupied && bridge.CanCheckOutDeparture(n)
                && (other.stateElapsedSeconds > target.stateElapsedSeconds ||
                    (other.stateElapsedSeconds == target.stateElapsedSeconds && n < number))) ++sameQueue;
        }

        int crew = 0, inspectors = 0;
        StaffAgent keeper = null, inspector = null;
        float toClean = float.PositiveInfinity, toInspect = float.PositiveInfinity;
        foreach (var a in spawner.Agents)
        {
            if (a == null || a.Member == null || !a.isActiveAndEnabled ||
                (a.ShiftState != StaffShiftState.Arriving && a.ShiftState != StaffShiftState.OnDuty)) continue;
            if (a.Member.Role == StaffRole.Housekeeper && !inspection)
            {
                ++crew;
                if (assigned != null && assigned != a) continue;
                float seconds = a.TravelAndWaitSeconds(target);
                if (seconds < toClean) { keeper = a; toClean = seconds; }
            }
            else if (a.Member.Role == StaffRole.Inspector)
            {
                ++inspectors;
                if (inspection && assigned != null && assigned != a) continue;
                float seconds = a.TravelAndWaitSeconds(target);
                if (seconds < toInspect) { inspector = a; toInspect = seconds; }
            }
        }
        if (inspector == null || (!inspection && keeper == null)) return false;
        // The opening wave is scheduled before the first housekeeper is on
        // the guest floor. Count only guests due to leave before service starts.
        if (debris && assigned == null && rank < 0 && !sim.ClearRuinsFirst)
        {
            for (int i = 0; i < demandLoop.DepartureCount; ++i)
            {
                var leaving = demandLoop.GetDepartureRoom(i);
                if (leaving != null && leaving.currentState == Room2DState.Occupied &&
                    !sim.HasActiveStay(leaving.roomNumber) &&
                    demandLoop.occupiedDurationSeconds - leaving.stateElapsedSeconds <= toClean) ++ahead;
            }
        }
        float clean = 0;
        if (!inspection)
        {
            float trip = keeper.WorkSeconds(StaffTaskKind.ClearJunk);
            float wash = keeper.WorkSeconds(StaffTaskKind.Clean);
            // A room cannot be claimed, even by idle staff, until the key is back.
            clean = departureWait + toClean + (trip + scanIntervalSeconds) * remaining + wash;
            if (assigned == null || debris)
                clean += ((wash + 7f) * ahead + trip * hauling + (wash + 3f) * sameQueue) / crew;
            if (debris && assigned==keeper) clean-=keeper.WorkProgress*trip;
            if (!debris && !departure && !inspection) clean-=target.ServiceProgress*wash;
        }
        float check = inspector.WorkSeconds(StaffTaskKind.Inspect);
        float wait = assigned == inspector ? 0 : (check + 7f) * inspections / inspectors;
        float estimate = Mathf.Max(clean, wait) + toInspect + check * (1f - (inspection ? target.ServiceProgress : 0f));
        float minutes = estimate * bridge.GameMinutesPerSecond;
        int now = sim.Clock.CurrentMinute;
        // Use a window. Routing, time off, flaws and interruptions can change
        // it. Near the finish use five-minute increments instead of half-hours.
        int step = minutes < 35 ? 5 : 15;
        // Unassigned work may move up when another keeper takes an earlier job.
        float earliest = assigned == null && sameQueue > 0 ? .80f : .90f;
        fromMinute = Mathf.Max(now + 1, Mathf.FloorToInt((now + earliest * minutes) / step) * step);
        untilMinute = Mathf.CeilToInt((now + 1.30f * minutes + step) / step) * step;
        return true;
    }

    public bool PrioritizeRoom(Room2DEntity room,out string message)
    {
        var sim = HotelSimSceneBridge.Instance?.Sim;
        bool clearing = room != null && sim != null && sim.Clearing.IsClearing(room.roomNumber);
        if(room==null || (!clearing && room.currentState!=Room2DState.Dirty && room.currentState!=Room2DState.Cleaning && room.currentState!=Room2DState.AwaitingInspection)) {
            message=GameText.UseChinese ? "这间房目前不需要清洁或验房。" : "This room does not need service.";return false;
        }
        StaffRole role=room.currentState==Room2DState.AwaitingInspection ? StaffRole.Inspector : StaffRole.Housekeeper;
        bool hasStaff=false;
        if(spawner!=null)foreach(var agent in spawner.Agents) if(agent!=null&&agent.Member!=null&&agent.Member.Role==role) { hasStaff=true;break; }
        if(!hasStaff) { message=GameText.UseChinese ? (role==StaffRole.Housekeeper ? "请先招聘一名管家。" : "请先招聘一名验房员。") : "Hire the required staff role first.";return false; }
        if(!_priorityRooms.Contains(room.roomNumber)){_priorityRooms.Add(room.roomNumber);PriorityRevision++;}
        Dispatch();
        message = GameText.UseChinese ? room.roomNumber + " 房已排入优先队列" : "Room " + room.roomNumber + " prioritized";
        return true;
    }

    private void Awake()
    {
        if (spawner == null) spawner = FindFirstObjectByType<StaffAgentSpawner>();
        if (demandLoop == null) demandLoop = FindFirstObjectByType<Room2DPrototypeDemandLoop>();
    }

    private void Update()
    {
        _timer += Time.deltaTime;
        if (_timer < scanIntervalSeconds) return;
        _timer = 0f;
        Dispatch();
    }

    private void Dispatch()
    {
        if (spawner == null || demandLoop == null || demandLoop.rooms == null) return;

        foreach (var agent in spawner.Agents)
        {
            if (agent == null || !agent.IsIdle || agent.Member == null) continue;
            EnsureSubscribed(agent);

            var sim = HotelSimSceneBridge.Instance != null ? HotelSimSceneBridge.Instance.Sim : null;
            StaffTask? task=NextPriorityTask(agent.Member.Role);
            if(!task.HasValue && sim != null && sim.ClearRuinsFirst) task=NextJunkClearingTask(agent.Member.Role);
            if (!task.HasValue) task = TaskDispatchLogic.NextTaskFor(agent.Member.Role, demandLoop.rooms, _claimed);
            // **脏房优先，清垃圾垫底**：客人在等今天的房，破败房不急一时。
            // 这就是"什么时候清破败房"的真代价——不是钱，是被挪走的工时。
            if (!task.HasValue) task = NextJunkClearingTask(agent.Member.Role);
            if (!task.HasValue) continue;
            if (agent.AssignTask(task.Value))
            {
                _claimed.Add(task.Value.Room);
            }
        }
    }

    private StaffTask? NextPriorityTask(StaffRole role)
    {
        var sim = HotelSimSceneBridge.Instance?.Sim;
        for (int i = 0; i < _priorityRooms.Count; ++i)
        {
            int number = _priorityRooms[i];
            var room = FindRoom(number);
            if (room != null && sim != null && sim.Clearing.IsClearing(number))
            {
                if (role == StaffRole.Housekeeper && !_claimed.Contains(room))
                    return new StaffTask(room, StaffTaskKind.ClearJunk);
                continue;
            }
            // The simulation changes Ruined to Dirty before the room entity
            // catches up. Preserve the priority through that one-frame handoff.
            if (room != null && room.currentState == Room2DState.Blocked && sim != null &&
                sim.Rooms.Contains(number) && sim.Rooms.At(number).state == RoomSimState.Dirty) continue;
            if (room == null || room.currentState == Room2DState.Ready ||
                room.currentState == Room2DState.Occupied || room.currentState == Room2DState.Blocked)
            {
                _priorityRooms.RemoveAt(i--);
                PriorityRevision++;
                continue;
            }
            if (_claimed.Contains(room)) continue;
            if (role == StaffRole.Housekeeper && room.currentState == Room2DState.Dirty)
                return new StaffTask(room, StaffTaskKind.Clean);
            if (role == StaffRole.Inspector && room.currentState == Room2DState.AwaitingInspection)
                return new StaffTask(room, StaffTaskKind.Inspect);
        }
        return null;
    }

    /// <summary>没有脏房要打扫时，客房部去清破败房的垃圾。
    ///
    /// 目标房从 **Sim 的清理清单**取（进度高的在前，先把快完的那间干完），
    /// 而不是看 v1 房态——破败房在 v1 里是 Blocked，房态里没有"玩家指派了清理"
    /// 这条信息，那是 Sim 的账。</summary>
    private StaffTask? NextJunkClearingTask(StaffRole role)
    {
        if (role != StaffRole.Housekeeper) return null;
        var bridge = HotelSimSceneBridge.Instance;
        if (bridge == null || bridge.Sim == null) return null;

        var queued = bridge.Sim.RoomsBeingCleared();
        for (int i = 0; i < queued.Count; i++)
        {
            Room2DEntity room = FindRoom(queued[i]);
            if (room == null || _claimed.Contains(room)) continue;
            return new StaffTask(room, StaffTaskKind.ClearJunk);
        }
        return null;
    }

    private Room2DEntity FindRoom(int roomNumber)
    {
        var rooms = demandLoop.rooms;
        if (rooms == null) return null;
        for (int i = 0; i < rooms.Length; i++)
            if (rooms[i] != null && rooms[i].roomNumber == roomNumber) return rooms[i];
        return null;
    }

    private void EnsureSubscribed(StaffAgent agent)
    {
        if (_subscribed.Contains(agent)) return;
        agent.OnTaskFinished += HandleTaskFinished;
        _subscribed.Add(agent);
    }

    private void HandleTaskFinished(StaffAgent agent, Room2DEntity room)
    {
        // 无条件释放：Unity 假 null（房被销毁）时更要把 claim 摘掉，否则永久占坑
        _claimed.Remove(room);
        if (room != null && room.currentState == Room2DState.Ready)
            RemovePriority(room.roomNumber);
    }

    /// <summary>经理指挥插队：把某间房强塞给指定员工（抢占双方的当前任务/认领）。</summary>
    public bool ForceAssign(StaffAgent agent, Room2DEntity room)
    {
        if (agent == null || room == null || agent.Member == null) return false;

        // 记仇中的员工反正会拒单——先问再拆：别把双方手头的活都撂了才发现指挥失败
        if (agent.IsGrudging) return false;

        StaffTaskKind kind;
        if (room.currentState == Room2DState.Dirty && agent.Member.Role == StaffRole.Housekeeper)
            kind = StaffTaskKind.Clean;
        else if (room.currentState == Room2DState.AwaitingInspection && agent.Member.Role == StaffRole.Inspector)
            kind = StaffTaskKind.Inspect;
        else
            return false; // 房态与角色不匹配

        // 目标房已被别人认领 → 只让占用该房的那位撂下
        if (_claimed.Contains(room) && spawner != null)
        {
            foreach (var other in spawner.Agents)
            {
                if (other != null && other != agent && other.CurrentTaskRoom == room)
                {
                    other.AbortTask();
                    break;
                }
            }
        }
        // 该员工手头有活 → 撂下（AbortTask 触发 OnTaskFinished 释放旧 claim）
        if (!agent.IsIdle) agent.AbortTask();

        EnsureSubscribed(agent);
        if (agent.AssignTask(new StaffTask(room, kind)))
        {
            _claimed.Add(room);
            return true;
        }
        return false;
    }
}
