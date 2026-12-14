using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public partial class ManagerController : MonoBehaviour
{
    private const float MaxPlayerCommandSnapDistance = 0.75f;

    [SerializeField] private float sampleMaxDistance = 2f;

    private NavMeshAgent _agent;
    private NavMeshPath _path;

    public bool IsMoving =>
        _agent != null &&
        _agent.enabled &&
        _agent.isOnNavMesh &&
        _agent.hasPath &&
        _agent.remainingDistance > _agent.stoppingDistance;

    private void Awake()
    {
        if (GetComponent<AgentFloorVisibility>() == null) gameObject.AddComponent<AgentFloorVisibility>();
        _agent = GetComponent<NavMeshAgent>();
        _path = new NavMeshPath();
        // React to short correction taps in tight corridors without changing the walking speed.
        _agent.autoBraking = true;
        _agent.acceleration = Mathf.Max(_agent.acceleration, 14f);
        _agent.angularSpeed = Mathf.Max(_agent.angularSpeed, 420f);
        _agent.stoppingDistance = Mathf.Min(_agent.stoppingDistance, .18f);
    }

    public bool TryRestorePosition(Vector3 saved)
    {
        EnsureRuntimeReferences();
        if (_agent == null || !_agent.isActiveAndEnabled || !NavMesh.SamplePosition(saved, out NavMeshHit hit, .75f, _agent.areaMask)
            || Mathf.Abs(hit.position.y - saved.y) > .75f) return false;
        if (!_agent.Warp(hit.position)) return false;
        _agent.ResetPath();
        CancelWalk(false);
        if (HotelSessionState.Current.viewControlMode == 1)
            FindFirstObjectByType<ManagerCameraRig>()?.ReturnToTarget(true);
        return true;
    }

    public void MoveTo(Vector3 worldPos)
    {
        TryMoveTo(worldPos, out _);
    }

    public bool TryMoveTo(Vector3 worldPos, out Vector3 resolvedDestination)
    {
        resolvedDestination = ProjectToCurrentFloor(worldPos, transform.position.y);
        if (NavigationFloor(worldPos.y) != NavigationFloor(transform.position.y))
            return false;
        EnsureRuntimeReferences();
        if (_agent == null || !_agent.isActiveAndEnabled || !EnsureAgentOnNavMesh())
        {
            return false;
        }

        Vector3 requested = resolvedDestination;
        float radius = Mathf.Clamp(sampleMaxDistance, 0f, MaxPlayerCommandSnapDistance);
        if (TryRoute(requested, requested, radius, radius, out resolvedDestination)) return true;

        // The nearest NavMesh sample can be on the wrong side of a doorway. Try the approach
        // side and nearby edges, still enforcing the same snap limit relative to the actual tap.
        Vector3 toward = transform.position - requested;
        toward.y = 0;
        if (toward.sqrMagnitude < .0001f || radius < .01f) return false;
        toward = toward.normalized * (radius * .7f);
        for (int i = 0; i < 5; i++)
        {
            int side = (i + 1) / 2 * (i % 2 == 0 ? 1 : -1);
            Vector3 probe = requested + Quaternion.Euler(0, side * 45, 0) * toward;
            if (TryRoute(requested, probe, radius * .4f, radius, out resolvedDestination)) return true;
        }
        return false;
    }

    private bool TryRoute(Vector3 requested, Vector3 probe, float sampleRange, float snapLimit, out Vector3 destination)
    {
        destination = requested;
        var filter = new NavMeshQueryFilter { agentTypeID = _agent.agentTypeID, areaMask = _agent.areaMask };
        if (!NavMesh.SamplePosition(probe, out var hit, sampleRange, filter)
            || !IsAcceptableCommandSnap(requested, hit.position, snapLimit)
            || !_agent.CalculatePath(hit.position, _path) || _path.status != NavMeshPathStatus.PathComplete)
            return false;
        // Use the exact path we validated. A second asynchronous SetDestination could pick another point.
        if (!_agent.SetPath(_path)) return false;
        _agent.isStopped = false;
        destination = hit.position;
        return true;
    }

    public static bool IsAcceptableCommandSnap(
        Vector3 requested,
        Vector3 resolved,
        float maxDistance)
    {
        if (Mathf.Abs(requested.y - resolved.y) > Mathf.Max(0f, maxDistance)) return false;
        requested.y = 0f;
        resolved.y = 0f;
        return Vector3.Distance(requested, resolved) <= Mathf.Max(0f, maxDistance);
    }

    public static Vector3 ProjectToCurrentFloor(Vector3 worldPos, float managerY)
    {
        worldPos.y = FloorMath.BaseYFor(NavigationFloor(managerY));
        return worldPos;
    }

    // Mesh triangles may sit a few centimetres below the architectural floor.
    public static int NavigationFloor(float height) => FloorMath.FloorIndexForY(height + .08f);

    private bool EnsureAgentOnNavMesh()
    {
        if (_agent.isOnNavMesh) return true;

        Vector3 recoveryPoint = ProjectToCurrentFloor(transform.position, transform.position.y);
        if (!NavMesh.SamplePosition(
                recoveryPoint,
                out NavMeshHit navHit,
                Mathf.Clamp(sampleMaxDistance, 0f, MaxPlayerCommandSnapDistance),
                _agent.areaMask)
            || !IsAcceptableCommandSnap(recoveryPoint, navHit.position, MaxPlayerCommandSnapDistance))
        {
            return false;
        }

        return _agent.Warp(navHit.position);
    }

    private void EnsureRuntimeReferences()
    {
        if (_agent == null) _agent = GetComponent<NavMeshAgent>();
        if (_path == null) _path = new NavMeshPath();
    }
}
