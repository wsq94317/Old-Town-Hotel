using System.Collections.Generic;
using UnityEngine;

public class LobbyLife : MonoBehaviour
{
    [SerializeField] private Room2DPrototypeDemandLoop demandLoop;
    [SerializeField] private Vector3 rackBase = new Vector3(2.4f, 0f, 3.3f);

    private const int RackCapacity = 6;

    private readonly List<GameObject> _luggage = new List<GameObject>();
    private readonly List<GuestAgent> _loiterers = new List<GuestAgent>();
    private readonly Dictionary<GuestAgent,int> _destinations = new Dictionary<GuestAgent,int>();
    private float _wanderTimer;
    private StaffFacilitySystem _facilities;
    private static Material _luggageMat;

    private static readonly Vector3[] LobbySpots =
    {
        // Leave a clear sightline between the player, reception and the early arrival.
        new Vector3(-4.6f, 0f, .9f), new Vector3(4.1f, 0f, .05f),
        new Vector3(-3.8f, 0f, -3.5f), new Vector3(3.6f, 0f, -3.1f),
        new Vector3(-5.5f, 0f, -6f), new Vector3(5.8f, 0f, -6f),
        new Vector3(6.7f, 0f, -8.9f), new Vector3(-7.4f, 0f, -2.7f),
    };

    private void Start()
    {
        if (demandLoop == null) demandLoop = FindFirstObjectByType<Room2DPrototypeDemandLoop>();
        // 行李架位置跟随场景锚点（一楼分区由锚点驱动，序列化默认值只是兜底）
        var world = GameObject.Find("World");
        if (world != null)
        {
            foreach (var t in world.GetComponentsInChildren<Transform>(true))
            {
                if (t.name != "LuggageStorageAnchor") continue;
                rackBase = t.position + new Vector3(-0.35f, 0f, -0.1f); // 架子中心偏进区域内
                break;
            }
        }
        if (_luggageMat == null)
        {
            _luggageMat = new Material(Shader.Find("Universal Render Pipeline/Lit"))
            {
                color = new Color(0.55f, 0.35f, 0.5f)
            };
        }
    }

    private void Update()
    {
        var worldHost = HotelSimSceneBridge.Instance;
        if (worldHost != null && (worldHost.IsSuspended || worldHost.AwaitingMorningReport)) return;
        UpdateLuggage();
        _wanderTimer -= Time.deltaTime;
        if (_wanderTimer <= 0f)
        {
            _wanderTimer = Random.Range(4f, 8f);
            UpdateLoiterers();
        }
    }

    private void UpdateLuggage()
    {
        if (demandLoop == null) return;

        int waiting = demandLoop.UpcomingQueueCount
                    + (demandLoop.activeDemandWaitingForManualAssignment ? 1 : 0);
        int want = Mathf.Min(waiting, RackCapacity + 2);

        while (_luggage.Count < want)
        {
            var luggage = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(luggage.GetComponent<Collider>());
            luggage.name = "Luggage";
            luggage.transform.SetParent(transform);

            int index = _luggage.Count;
            int row = (index % RackCapacity) / 3;
            int col = (index % RackCapacity) % 3;
            int layer = index / RackCapacity;

            luggage.transform.position = rackBase + new Vector3(col * 0.5f, 0.36f + layer * 0.56f, row * 0.54f);

            var renderer = luggage.GetComponent<Renderer>();
            if (!GeneratedPlaceholderArt.ApplyLuggageSprite(luggage.transform, renderer, index))
            {
                luggage.transform.localScale = new Vector3(0.35f, 0.38f, 0.42f);
                renderer.sharedMaterial = _luggageMat;
            }

            luggage.AddComponent<BillboardSprite>();
            luggage.AddComponent<AgentFloorVisibility>();
            _luggage.Add(luggage);
        }

        while (_luggage.Count > want)
        {
            var last = _luggage[_luggage.Count - 1];
            _luggage.RemoveAt(_luggage.Count - 1);
            if (last != null) Destroy(last);
        }
    }

    private bool TryPickSpot(out int spot, out Vector3 target)
    {
        if (_facilities == null) _facilities = FindFirstObjectByType<StaffFacilitySystem>();
        int start = Random.Range(0, LobbySpots.Length);
        for (int i = 0; i < LobbySpots.Length; ++i)
        {
            spot = (start+i) % LobbySpots.Length;
            if (_destinations.ContainsValue(spot)) continue;
            if (!UnityEngine.AI.NavMesh.SamplePosition(LobbySpots[spot], out var hit, 1.1f,
                UnityEngine.AI.NavMesh.AllAreas)) continue;
            // A path between two spots beyond the counter crosses the staff
            // strip between the key rack and the receptionist.
            if (hit.position.z > 1.25f) continue;
            if (_facilities != null && _facilities.PublicToilet != null &&
                (_facilities.PublicToilet.Anchor - hit.position).sqrMagnitude < 2.25f) continue;
            bool occupied = false;
            foreach (var person in GuestAgent.All)
                if (person != null && (person.transform.position-hit.position).sqrMagnitude < 2.25f)
                { occupied = true; break; }
            if (occupied) continue;
            target = hit.position;
            return true;
        }
        spot = -1;
        target = default;
        return false;
    }

    private void UpdateLoiterers()
    {
        if (demandLoop == null || demandLoop.rooms == null) return;

        int occupied = 0;
        foreach (var room in demandLoop.rooms)
        {
            if (room != null && room.currentState == Room2DState.Occupied)
                occupied++;
        }

        int want = Mathf.Min(3, occupied);

        for (int i = _loiterers.Count-1; i >= 0; --i)
        {
            if (_loiterers[i] != null) continue;
            _destinations.Remove(_loiterers[i]);
            _loiterers.RemoveAt(i);
        }
        while (_loiterers.Count < want)
        {
            if (!TryPickSpot(out var spot, out var point)) break;
            var guest = GuestAgent.Spawn(point, "loiterer");
            _destinations[guest] = spot;
            _loiterers.Add(guest);
        }

        while (_loiterers.Count > want)
        {
            var guest = _loiterers[_loiterers.Count - 1];
            _loiterers.RemoveAt(_loiterers.Count - 1);
            _destinations.Remove(guest);
            if (guest != null)
            {
                var leavingGuest = guest;
                leavingGuest.ExitVia(HotelFloorPlan.Entrance, () =>
                {
                    if (leavingGuest != null) Destroy(leavingGuest.gameObject);
                });
            }
        }

        if (_loiterers.Count > 0)
        {
            var mover = _loiterers[Random.Range(0, _loiterers.Count)];
            if (mover != null && !mover.IsTraveling && TryPickSpot(out var next, out var destination))
            {
                _destinations[mover] = next;
                mover.TravelTo(destination, null);
            }
        }
    }
}
