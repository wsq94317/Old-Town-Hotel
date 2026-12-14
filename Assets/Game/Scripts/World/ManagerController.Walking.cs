using UnityEngine;
using UnityEngine.AI;

public partial class ManagerController
{
    public enum WalkStage { Idle, ToLift, Riding, Walking, Arrived, Blocked }
    public WalkStage Stage { get; private set; }
    public int WalkFloor { get; private set; }
    public int WalkRoom { get; private set; }
    public bool GoingToDesk { get; private set; }
    public Vector3 WalkPoint { get; private set; }
    public bool HasWalk => Stage == WalkStage.ToLift || Stage == WalkStage.Riding || Stage == WalkStage.Walking;

    private Vector3 _finalStop, _lastStep;
    private float _noProgress;
    private bool _retried;
    private readonly Vector3[] _routeCorners = new Vector3[64];
    public float WalkMetres => _agent != null && _agent.isOnNavMesh && _agent.hasPath
        && !float.IsInfinity(_agent.remainingDistance) ? _agent.remainingDistance : Vector3.Distance(transform.position, WalkPoint);

    // Keep the path already checked by TryRoute. It is safe to read when
    // paused, before NavMeshAgent has run its first simulation step.
    public int ReadWalkPath(Vector3[] result)
    {
        if (!HasWalk || Stage == WalkStage.Riding || _path == null || result == null || result.Length < 2) return 0;
        int n = _path.GetCornersNonAlloc(_routeCorners);
        if (n < 2) return 0;
        int next = 1;
        float best = float.PositiveInfinity;
        Vector3 point = transform.position;
        for (int i = 1; i < n; i++)
        {
            Vector3 from = _routeCorners[i-1], line = _routeCorners[i] - from;
            float t = Mathf.Clamp01(Vector3.Dot(point-from,line)/Mathf.Max(.0001f,line.sqrMagnitude));
            float d = (from + line*t - point).sqrMagnitude;
            if (d < best) { best = d; next = i; }
        }
        result[0] = point;
        int size = Mathf.Min(n-next,result.Length-1);
        System.Array.Copy(_routeCorners,next,result,1,size);
        return 1 + size;
    }

    public void CancelWalk(bool stop)
    {
        if (stop && HasWalk && Stage != WalkStage.Riding && _agent != null && _agent.isOnNavMesh)
            _agent.ResetPath();
        Stage = WalkStage.Idle;
        WalkRoom = 0;
        GoingToDesk = false;
        WalkFloor = -1;
    }

    public bool PlanWalk(Vector3 target, int room = 0, bool desk = false)
    {
        var lift = ElevatorController.Instance;
        int floor = NavigationFloor(target.y);
        if (lift != null && lift.IsTraveling || floor < 0 || floor >= FloorMath.FloorCount
            || !FacilitySystem.FloorAccessible(floor)) return false;
        bool crossFloor = floor != NavigationFloor(transform.position.y);
        if (crossFloor && lift == null) return false;

        // Resolve the first leg before replacing a valid previous destination.
        if (!BeginLeg(crossFloor ? lift.CabWorldPos(NavigationFloor(transform.position.y)) : target, crossFloor))
            return false;
        WalkFloor = floor;
        WalkRoom = room;
        GoingToDesk = desk;
        _finalStop = target;
        return true;
    }

    private bool BeginLeg(Vector3 target, bool toLift)
    {
        if (!TryMoveTo(target,out var resolved)) return false;
        Stage = toLift ? WalkStage.ToLift : WalkStage.Walking;
        WalkPoint = resolved;
        _noProgress = 0;
        _lastStep = transform.position;
        _retried = false;
        return true;
    }

    private void FailWalk()
    {
        CancelWalk(true);
        Stage = WalkStage.Blocked;
    }

    private void Update()
    {
        if (!HasWalk || Time.deltaTime <= 0) return;
        var lift = ElevatorController.Instance;
        if (Stage == WalkStage.Riding)
        {
            if (lift != null && lift.IsTraveling) return;
            if (NavigationFloor(transform.position.y) != WalkFloor || !BeginLeg(_finalStop,false)) FailWalk();
            return;
        }
        if (_agent == null || !_agent.isOnNavMesh) { FailWalk(); return; }
        if (_agent.hasPath && (_agent.destination-WalkPoint).sqrMagnitude > .25f)
        {
            // Another interaction, e.g. a staff call, has taken control.
            CancelWalk(false);
            return;
        }
        float distance = Vector3.Distance(transform.position, WalkPoint);
        if (Stage == WalkStage.ToLift && distance < .48f)
        {
            if (lift == null || !lift.RideForWalk(WalkFloor)) { FailWalk(); return; }
            Stage = WalkStage.Riding;
        }
        else if (Stage == WalkStage.Walking && distance < .34f)
        {
            Stage = WalkStage.Arrived;
        }
        else if ((transform.position - _lastStep).sqrMagnitude > .012f)
        {
            _lastStep = transform.position;
            _noProgress = 0;
        }
        else if ((_noProgress += Time.deltaTime) > 5f)
        {
            if (distance < .6f && Stage == WalkStage.Walking) { Stage = WalkStage.Arrived; return; }
            if (_retried || !TryMoveTo(WalkPoint, out var next)) { FailWalk(); return; }
            WalkPoint = next;
            _retried = true;
            _noProgress = 0;
        }
    }
}
