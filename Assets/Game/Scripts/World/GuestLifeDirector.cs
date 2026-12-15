using System.Collections.Generic;
using UnityEngine;

// 住客的一天（表现层，B1b 之后客人的唯一来源是 Sim 台账）。
//
// 以前客人视觉挂在 v1 需求循环上，B1b 把收客权交给 Sim 之后就没人演了——
// 玩家的原话是"怎么好像没看到客人下楼退房的动画"。这个导演补上那一段，
// 而且比原来多演一整天：
//
//   办入住：大门 → 前台（排队） → 房间（放行李，进屋消失）
//   白天：  按 GuestOutingPlan 出去吃饭/办事 → 房间 → 大门（离店一段时间）
//           回来：大门 → 前台（拿钥匙，短暂停留） → 房间
//   退房：  房间 → 前台（结账） → 大门 → 销毁
//
// 关键设计：**这里一行都不改模拟状态**。客人在不在房里只影响看得见的东西，
// 房费、评价、清洁全部照旧走 Sim/v1——表现层出 bug 也不会弄坏存档。
public class GuestLifeDirector : MonoBehaviour
{
    [SerializeField] private Room2DPrototypeDemandLoop demandLoop;
    private Vector3 doorPoint => HotelFloorPlan.Entrance;
    [SerializeField] private Vector3 deskPoint = new Vector3(0.9f, 0f, 2.2f);

    [Tooltip("每位客人在柜台办理入住或退房的真实秒数。")]
    [SerializeField] private float deskDwellSeconds = 4.8f;
    [Tooltip("队伍从柜台向外延伸的世界方向。")]
    [SerializeField] private Vector3 deskQueueDirection = new Vector3(0.85f, 0f, -0.35f);
    [SerializeField] private float deskQueueSpacing = 1.05f;

    /// <summary>一位住客的表现状态。模拟层只知道"这间房有人"，
    /// 这一层知道他此刻是在房里、在前台，还是压根不在酒店。</summary>
    private enum Presence { WalkingToDesk, AtDesk, WalkingToRoom, InRoom, GoingOut, OutOfHotel, CheckingOut }

    private sealed class Resident
    {
        public int roomNumber;
        public GuestSegment segment;
        public int reservationId;
        public bool postcardGuest;            // 入住时按真实房间和订单确认，外出或退房时仍是同一人
        public GuestAgent agent;              // 不在场时为 null（省掉一堆看不见的 NavMeshAgent）
        public Presence presence;
        public float dwellUntil;              // 前台停留到几点（真实秒）
        public List<GuestOuting> outings;
        public int outingIndex;               // 下一趟还没演的行程
        public bool luggageDropped;           // 放过行李了（回来就不必再去前台排长队）
        public int planDay;                   // 这份行程是哪一天排的（连住客每天要重排）
    }

    private readonly Dictionary<int, Resident> _residents = new Dictionary<int, Resident>();
    private readonly List<int> _scratchGone = new List<int>();
    private readonly List<DeskQueueEntry> _deskQueue = new List<DeskQueueEntry>();
    private readonly HashSet<GuestAgent> _departures = new HashSet<GuestAgent>();
    private GuestAgent _departingPostcardGuest;
    public GuestAgent FirstArrival { get; private set; }

    private sealed class DeskQueueEntry
    {
        public GuestAgent agent;
        public System.Action onServed;
        public float serviceEndsAt;
        public bool serviceStarted;
    }

    private void OnEnable()
    {
        if (demandLoop == null) demandLoop = FindFirstObjectByType<Room2DPrototypeDemandLoop>();
    }

    private void Update()
    {
        var bridge = HotelSimSceneBridge.Instance;
        if (bridge == null || bridge.Sim == null || bridge.IsSuspended || bridge.AwaitingMorningReport) return;

        SyncResidentsWithLedger(bridge.Sim, false);
        StageFirstArrival(bridge.Sim);
        RefreshPlansForNewDay(bridge.Sim.Clock.CurrentDay);
        TickDeskQueue();
        TickPresence(bridge.Sim.Clock.CurrentMinute);
    }

    // One early arrival is visible beside the counter before the first
    // booking is admitted. She only becomes a resident on the real check-in.
    private void StageFirstArrival(HotelSim sim)
    {
        if (sim.Postcard.firstDay != 0 || !sim.HasPersonalCheckIn())
        {
            if (FirstArrival != null) RetireActor(FirstArrival);
            FirstArrival = null;
            return;
        }
        if (FirstArrival != null || !WorldManagementHud.IsReceptionOpen) return;
        var position = new Vector3(-1.55f, FloorMath.BaseYFor(0), 1.72f);
        if (!UnityEngine.AI.NavMesh.SamplePosition(position, out var point, 1f, UnityEngine.AI.NavMesh.AllAreas))
            return;
        FirstArrival = GuestAgent.SpawnResident(point.position, "Lin", true);
    }

    // 首住有可能是 0 号散客。只认这一次在住记录，不能把房号当成永久身份。
    public static bool IsPostcardStay(InnPostcard p, int room, int ticket)
    {
        if (p == null || room <= 0) return false;
        return (p.firstDay > 0 && p.departedOn == 0 && p.firstRoom == room && p.firstTicket == ticket)
            || (p.visitDay > 0 && !p.settled && p.visitTicket > 0 && p.targetRoom == room && p.visitTicket == ticket);
    }

    private static GuestAgent SpawnActor(Resident resident, Vector3 start) =>
        GuestAgent.SpawnResident(start, LabelFor(resident.segment), resident.postcardGuest);

    // A fast-forward can replace an occupant before the previous actor finishes
    // queuing. Remove its callback as well so it cannot commandeer the new stay.
    private void RetireActor(GuestAgent actor)
    {
        if (actor == null) return;
        if (_deskQueue.RemoveAll(entry => entry.agent == actor) > 0) ReflowDeskQueue();
        actor.gameObject.SetActive(false);
        Destroy(actor.gameObject);
    }

    private static List<GuestOuting> Outings(Resident guest, int from)
    {
        // Independent of dictionary order, scene reloads and the simulation's economic RNG.
        int seed = unchecked((guest.planDay * 73856093) ^ (guest.roomNumber * 19349663)
            ^ (guest.reservationId * 83492791));
        var random = new System.Random(seed);
        return GuestOutingPlan.For(guest.segment, from, SimClock.DayEndMinute, random.NextDouble);
    }

    // The manager has already served these guests. Skip elapsed arrivals, desk
    // callbacks and outings, including departures now outside the resident map.
    public void ResumeResidents(HotelSim sim)
    {
        if (sim == null) return;
        _deskQueue.Clear();
        foreach (var resident in _residents.Values) RetireActor(resident.agent);
        foreach (var actor in _departures) RetireActor(actor);
        _departures.Clear();
        _residents.Clear();
        _departingPostcardGuest = null;
        RetireActor(FirstArrival);
        FirstArrival = null;
        SyncResidentsWithLedger(sim, true);
    }

    /// <summary>台账是唯一的真相：新住客要有人演，退房的住客要送走。</summary>
    private void SyncResidentsWithLedger(HotelSim sim, bool resume)
    {
        var stays = sim.ActiveStays();

        foreach (var stay in stays)
        {
            if (!sim.TryGetActiveStay(stay.roomNumber, out var record)) continue;
            bool postcard = IsPostcardStay(sim.Postcard, stay.roomNumber, record.reservationId);
            if (_residents.TryGetValue(stay.roomNumber, out var existing))
            {
                if (existing.reservationId == record.reservationId && existing.postcardGuest == postcard) continue;
                RetireActor(existing.agent);
            }
            if (postcard && _departingPostcardGuest != null)
            {
                _departures.Remove(_departingPostcardGuest);
                RetireActor(_departingPostcardGuest);
            }

            var resident = new Resident
            {
                roomNumber = stay.roomNumber,
                segment = stay.segment,
                reservationId = record.reservationId,
                postcardGuest = postcard,
                presence = Presence.WalkingToDesk,
                planDay = sim.Clock.CurrentDay,
            };
            _residents[stay.roomNumber] = resident;
            resident.outings = Outings(resident,record.nightsBilled > 0 ? SimClock.DayStartMinute : stay.checkInMinute);
            if (resume)
            {
                int now = sim.Clock.CurrentMinute;
                while (resident.outingIndex < resident.outings.Count &&
                    resident.outings[resident.outingIndex].returnMinute <= now) resident.outingIndex++;
                resident.luggageDropped = true;
                resident.presence = GuestOutingPlan.IsOutAt(resident.outings,now)
                    ? Presence.OutOfHotel : Presence.InRoom;
                continue;
            }
            if (postcard && FirstArrival != null && sim.Postcard.visitDay == 0)
            {
                resident.agent = FirstArrival;
                FirstArrival = null;
                FinishDeskVisit(resident);
            }
            else
            {
                resident.agent = SpawnActor(resident, doorPoint);
                var captured = resident;
                JoinDeskQueue(resident.agent, () => FinishDeskVisit(captured));
            }
        }

        // 台账里没了 = 退房了：从房间走到前台结账，再出大门
        _scratchGone.Clear();
        foreach (var pair in _residents)
        {
            bool stillStaying = false;
            foreach (var stay in stays)
                if (stay.roomNumber == pair.Key) { stillStaying = true; break; }
            if (!stillStaying) _scratchGone.Add(pair.Key);
        }

        foreach (int roomNumber in _scratchGone)
        {
            Resident resident = _residents[roomNumber];
            _residents.Remove(roomNumber);
            // The return may already be on the ledger when resuming at high speed.
            if (resident.postcardGuest && sim.Postcard.visitDay > 0
                && resident.reservationId != sim.Postcard.visitTicket)
                RetireActor(resident.agent);
            else SendHome(resident);
        }
    }

    /// <summary>连住客每天要重排行程。漏了这一步的话住三晚的客人只在第一天出门，
    /// 后面两天一直闷在房里——大堂第二天就冷清下来（表现层的静默退化：
    /// 不报错，只让人觉得"游戏越玩越死"）。</summary>
    private void RefreshPlansForNewDay(int currentDay)
    {
        foreach (var pair in _residents)
        {
            Resident resident = pair.Value;
            if (resident.planDay == currentDay) continue;   // 今天刚来的客人行程还新鲜

            // **跨天一律回到房里**：夜晚不模拟，时钟从 22:00 跳回 08:00。
            // 上一天出门在外的客人会拿着昨天的"22:00 回来"死等——新的分钟数
            // 永远小于它，于是整夜加半个白天都待在酒店外（实测抓到 202 房
            // 的客人 planDay=1、等着 1320 分钟回来，而现在才 761）。
            if (resident.agent != null)
            {
                RetireActor(resident.agent);
                resident.agent = null;
            }
            resident.presence = Presence.InRoom;

            resident.planDay = currentDay;
            resident.outingIndex = 0;
            // 新的一天从早上算起（行李早放好了）
            resident.outings = Outings(resident, SimClock.DayStartMinute);
        }
    }

    /// <summary>退房演出：人从房里出来，去前台结账，然后出大门。
    /// 不在酒店的客人（正好出门在外）直接从大门离开——不能从空房里冒人。</summary>
    private void SendHome(Resident resident)
    {
        Vector3 start = resident.agent != null
            ? resident.agent.transform.position
            : (resident.presence == Presence.OutOfHotel ? doorPoint : RoomPositionOf(resident.roomNumber));

        GuestAgent agent = resident.agent != null
            ? resident.agent
            : SpawnActor(resident, start);
        if (agent == null) return;
        _departures.Add(agent);
        if (resident.postcardGuest) _departingPostcardGuest = agent;
        _deskQueue.RemoveAll(entry => entry.agent == agent);

        // 先到前台结个账，再走——玩家要看得见"钱是从客人身上来的"
        JoinDeskQueue(agent, () =>
        {
            if (agent == null) return;
            agent.ExitVia(doorPoint, () =>
            {
                _departures.Remove(agent);
                if (agent != null) Destroy(agent.gameObject);
            });
        });
    }

    private void FinishDeskVisit(Resident resident)
    {
        if (resident == null || resident.agent == null) return;
        resident.presence = Presence.WalkingToRoom;
        var agent = resident.agent;
        var captured = resident;
        agent.TravelTo(RoomPositionOf(resident.roomNumber), () => EnterRoom(captured));
    }

    private void TickPresence(int currentMinute)
    {
        foreach (var pair in _residents)
        {
            Resident resident = pair.Value;

            switch (resident.presence)
            {
                case Presence.InRoom:
                    // 该出门了吗
                    if (resident.outingIndex >= resident.outings.Count) break;
                    if (currentMinute < resident.outings[resident.outingIndex].leaveMinute) break;
                    LeaveForOuting(resident);
                    break;

                case Presence.OutOfHotel:
                    // 该回来了吗
                    if (resident.outingIndex >= resident.outings.Count) break;
                    if (currentMinute < resident.outings[resident.outingIndex].returnMinute) break;
                    ComeBack(resident);
                    break;
            }
        }
    }

    /// <summary>进屋：纸片人收起来（房里的人看不见），省掉常驻的 NavMeshAgent。</summary>
    private void EnterRoom(Resident resident)
    {
        resident.presence = Presence.InRoom;
        resident.luggageDropped = true;
        if (resident.agent != null)
        {
            Destroy(resident.agent.gameObject);
            resident.agent = null;
        }
    }

    private void LeaveForOuting(Resident resident)
    {
        resident.presence = Presence.GoingOut;
        var agent = SpawnActor(resident, RoomPositionOf(resident.roomNumber));
        resident.agent = agent;
        var captured = resident;
        agent.ExitVia(doorPoint, () =>
        {
            captured.presence = Presence.OutOfHotel;
            if (agent != null) Destroy(agent.gameObject);
            captured.agent = null;
        });
    }

    private void ComeBack(Resident resident)
    {
        resident.outingIndex++;
        var agent = SpawnActor(resident, doorPoint);
        resident.agent = agent;
        var captured = resident;

        // 回来先去前台拿钥匙（大堂因此一整天都有人），再上楼
        resident.presence = Presence.WalkingToDesk;
        JoinDeskQueue(agent, () => FinishDeskVisit(captured));
    }

    private void JoinDeskQueue(GuestAgent agent, System.Action onServed)
    {
        if (agent == null) return;
        _deskQueue.Add(new DeskQueueEntry
        {
            agent = agent,
            onServed = onServed,
        });
        ReflowDeskQueue();
    }

    private void TickDeskQueue()
    {
        for (int i = _deskQueue.Count - 1; i >= 0; i--)
        {
            if (_deskQueue[i].agent != null) continue;
            _deskQueue.RemoveAt(i);
            ReflowDeskQueue();
        }
        if (_deskQueue.Count == 0) return;

        DeskQueueEntry front = _deskQueue[0];
        Vector3 delta = front.agent.transform.position - deskPoint;
        delta.y = 0f;
        if (front.agent.IsTraveling || delta.magnitude > 0.45f) return;

        if (!front.serviceStarted)
        {
            front.serviceStarted = true;
            front.serviceEndsAt = Time.time + Mathf.Max(2.5f, deskDwellSeconds);
            FloatingTextFx.Spawn(
                deskPoint,
                GameText.UseChinese ? "正在核对订单" : "Checking the booking…",
                new Color(0.95f, 0.78f, 0.35f),
                Mathf.Max(1.5f, deskDwellSeconds - 0.5f));
            return;
        }

        if (Time.time < front.serviceEndsAt) return;
        _deskQueue.RemoveAt(0);
        System.Action callback = front.onServed;
        front.onServed = null;
        callback?.Invoke();
        ReflowDeskQueue();
    }

    private void ReflowDeskQueue()
    {
        for (int i = 0; i < _deskQueue.Count; i++)
        {
            DeskQueueEntry entry = _deskQueue[i];
            if (entry.agent == null) continue;
            if (i == 0 && entry.serviceStarted) continue;
            entry.serviceStarted = false;
            entry.agent.TravelTo(
                DeskQueuePosition(
                    deskPoint,
                    deskQueueDirection,
                    deskQueueSpacing,
                    i),
                null);
        }
    }

    public static Vector3 DeskQueuePosition(
        Vector3 counter,
        Vector3 direction,
        float spacing,
        int index)
    {
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.001f) direction = Vector3.back;
        return counter + direction.normalized * Mathf.Max(0f, spacing) * Mathf.Max(0, index);
    }

    /// <summary>房间的世界坐标。找不到那间房（场景房号不匹配）时退回大门，
    /// 让客人安静地走掉而不是站在原点发呆。</summary>
    private Vector3 RoomPositionOf(int roomNumber)
    {
        if (demandLoop != null && demandLoop.rooms != null)
            foreach (var room in demandLoop.rooms)
                if (room != null && room.roomNumber == roomNumber) return room.transform.position;
        return doorPoint;
    }

    /// <summary>纸片人贴图标签：四类客人长得不一样，玩家能看出今晚住的是谁。</summary>
    private static string LabelFor(GuestSegment segment)
    {
        switch (segment)
        {
            case GuestSegment.Business: return "business";
            case GuestSegment.Party: return "party";
            case GuestSegment.Vip: return "vip";
            default: return "budget";
        }
    }

    /// <summary>此刻不在酒店里的住客数（调试/验收用：白天该有人出门）。</summary>
    public int GuestsOutOfHotel
    {
        get
        {
            int count = 0;
            foreach (var pair in _residents)
                if (pair.Value.presence == Presence.OutOfHotel) count++;
            return count;
        }
    }

    /// <summary>此刻在大堂/走廊上走着的住客数（"热闹感"的量化指标）。</summary>
    public int GuestsOnTheMove
    {
        get
        {
            int count = 0;
            foreach (var pair in _residents)
            {
                var p = pair.Value.presence;
                if (p == Presence.WalkingToDesk || p == Presence.AtDesk
                    || p == Presence.WalkingToRoom || p == Presence.GoingOut) count++;
            }
            return count;
        }
    }

    public int TrackedResidents => _residents.Count;
}
