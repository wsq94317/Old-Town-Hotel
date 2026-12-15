using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public class StaffAgentSpawner : MonoBehaviour
{
    [SerializeField] private EconomySystem economy;
    [SerializeField] private Vector3 lobbySpawn = new Vector3(2f, 0f, 0f);
    [SerializeField] private Vector3 receptionPost = new Vector3(0f, 0f, 3.9f);

    private readonly List<StaffAgent> _agents = new List<StaffAgent>();
    private readonly Dictionary<StaffMember, GameObject> _byMember = new Dictionary<StaffMember, GameObject>();
    private static Material _matHsk;
    private static Material _matInsp;
    private static Material _matReception;
    private StaffBreakRoom _breakRoom;
    private StaffFacilitySystem _facilities;

    public IReadOnlyList<StaffAgent> Agents => _agents;

    private readonly StaffAgent[] _deskPosts = new StaffAgent[ServiceCapacityModel.MaxDeskPosts];

    // 与柜台的中、左、右三块面板对齐。替班者在柜台后排候命。
    private Vector3 ReceptionAnchor(int index)
    {
        int column = index % _deskPosts.Length;
        float x = column == 0 ? 0f : (column == 1 ? -1.03f : 1.03f);
        if (index >= 2 * _deskPosts.Length && _breakRoom != null)
        {
            int row = index / _deskPosts.Length - 2;
            if (_breakRoom.InServiceWing)
                return _breakRoom.transform.TransformPoint(new Vector3(3.1f + x * .69f, 0, (row % 3 - 1) * .81f));
            return _breakRoom.transform.position + new Vector3(x, 0f, -1.3f - row * 0.85f);
        }
        return receptionPost + new Vector3(x, 0f, index >= _deskPosts.Length ? 0.95f : 0f);
    }

    internal void CapturePosts(WorldState world,HotelSimSceneBridge bridge)
    {
        world.dutyPosts=new List<StaffPostEntry>();
        foreach (var actor in _agents)
        {
            if (actor==null || !actor.isActiveAndEnabled || !bridge.TryGetStaffEntry(actor.Member,out var staff)) continue;
            var saved=actor.CapturePost(staff,bridge.Clock.CurrentDay,bridge.Sim.Scale,System.Array.IndexOf(_deskPosts,actor));
            if (saved!=null) world.dutyPosts.Add(saved);
        }
    }

    internal void ResumePosts(WorldState world, HotelSimSceneBridge bridge)
    {
        if (world?.dutyPosts==null || bridge.Clock.DayEndReached) return;
        var dispatcher=FindFirstObjectByType<TaskDispatcher>();
        foreach (var saved in world.dutyPosts)
        {
            if (saved==null || saved.day!=bridge.Clock.CurrentDay ||
                saved.scale!=(int)bridge.Sim.Scale || saved.staffId<=0) continue;
            foreach (var agent in _agents)
            {
                if (agent==null || !agent.isActiveAndEnabled || !bridge.TryGetStaffEntry(agent.Member,out var staff) ||
                    staff.staffId!=saved.staffId || !staff.IsOnDuty || !agent.ResumePost(saved)) continue;
                if (saved.routine==StaffPostRoutine.RoomVisit)
                    dispatcher?.ResumeRoomVisit(agent,saved,bridge.Sim);
                if (agent.Member.Role==StaffRole.Reception && saved.desk>=0 && saved.desk<_deskPosts.Length &&
                    _deskPosts[saved.desk]==null && System.Array.IndexOf(_deskPosts,agent)<0)
                    _deskPosts[saved.desk]=agent;
                break;
            }
        }
    }

    private static bool CanTakePost(HotelSimSceneBridge bridge, StaffAgent agent)
    {
        return agent != null && agent.isActiveAndEnabled && agent.CanTakeDeskPost
            && bridge.TryGetStaffEntry(agent.Member, out var entry)
            && (entry.IsProductive || entry.state == StaffOperationalState.Available);
    }

    internal void RefreshReceptionPosts(HotelSimSceneBridge bridge, HashSet<StaffMember> atPost)
    {
        // 只补空缺，避免一人休息导致整排换位、全柜台停工。
        for (int i = 0; i < _deskPosts.Length; i++)
            if (!CanTakePost(bridge, _deskPosts[i])) _deskPosts[i] = null;

        int standby = _deskPosts.Length;
        foreach (var agent in _agents)
        {
            if (agent == null || !agent.isActiveAndEnabled || agent.Member == null || agent.Member.Role != StaffRole.Reception) continue;
            int post = System.Array.IndexOf(_deskPosts, agent);
            if (post < 0 && CanTakePost(bridge, agent))
            {
                post = System.Array.IndexOf(_deskPosts, null);
                if (post >= 0) _deskPosts[post] = agent;
            }
            if (post < 0 && (!bridge.TryGetStaffEntry(agent.Member, out var entry) || !entry.IsOnDuty)) continue;
            agent.AssignReceptionAnchor(ReceptionAnchor(post >= 0 ? post : standby++), post >= 0);
            if (post >= 0 && agent.ProvidesFrontDeskCoverage) atPost.Add(agent.Member);
        }
    }

    private void OnEnable() => RegisterFloorLinks();

    public static void RegisterFloorLinks()
    {
        var pads = new Vector3[FloorMath.FloorCount];
        var exits = new Vector3[FloorMath.FloorCount];
        for (int i = 0; i < FloorMath.FloorCount; i++)
        {
            pads[i] = new Vector3(HotelFloorPlan.LiftX, FloorMath.BaseYFor(i), 0f);
            exits[i] = new Vector3(HotelFloorPlan.LandingX, FloorMath.BaseYFor(i), 0f);
        }

        FloorNavigator.RegisterStairs(pads, exits);
    }

    private void Start()
    {
        if (economy == null) economy = FindFirstObjectByType<EconomySystem>();
        if (economy == null || economy.Payroll == null) return;

        _breakRoom = StaffBreakRoom.EnsureInScene();
        _facilities = StaffFacilitySystem.EnsureInScene();
        GeneratedPlaceholderArt.EnsureLobbyDecor();

        bool hasInspector = false;
        foreach (var member in economy.Payroll.Roster)
        {
            if (member.Role == StaffRole.Inspector)
            {
                hasInspector = true;
                break;
            }
        }

        if (!hasInspector && economy.Config != null)
            economy.HireCandidate(new StaffMember(StaffRole.Inspector, "Inspector", economy.Config.WageFor(StaffRole.Inspector)));

        foreach (var member in economy.Payroll.Roster)
            SpawnFor(member);

        economy.Payroll.OnHired += SpawnFor;
        economy.Payroll.OnFired += DespawnFor;
    }

    private void OnDestroy()
    {
        if (economy != null && economy.Payroll != null)
        {
            economy.Payroll.OnHired -= SpawnFor;
            economy.Payroll.OnFired -= DespawnFor;
        }
    }

    private void SpawnFor(StaffMember member)
    {
        if (member == null || member.Role == StaffRole.Manager) return;
        if (_byMember.ContainsKey(member)) return;

        Vector3 idleAnchor = IdleAnchorFor(member);

        var go = new GameObject("Staff_" + member.Role + "_" + member.DisplayName);
        go.transform.position = lobbySpawn;

        var nav = go.AddComponent<NavMeshAgent>();
        nav.speed = 3f;
        nav.radius = 0.3f;
        nav.height = 1.6f;
        nav.angularSpeed = 720f;
        nav.acceleration = 16f;

        var cap = go.AddComponent<CapsuleCollider>();
        cap.height = 1.6f;
        cap.radius = 0.35f;
        cap.center = new Vector3(0f, 0.8f, 0f);

        HotelCharacterArt.Employee(go.transform,member);

        var label = new GameObject("Label");
        label.transform.SetParent(go.transform, false);
        var worldLabel = label.AddComponent<StaffAgentWorldLabel>();
        worldLabel.SetLabel(BuildWorldLabel(member), Color.white);

        var agent = go.AddComponent<StaffAgent>();
        agent.Init(member, new System.Random(_agents.Count * 7919 + 12345));
        agent.SetIdleAnchor(idleAnchor);
        var visibility = go.AddComponent<AgentFloorVisibility>();
        if (member.Role == StaffRole.Reception) visibility.SetForceHidden(true);
        go.AddComponent<WorkerTaskFeedback>();

        _agents.Add(agent);
        _byMember[member] = go;
    }

    private void DespawnFor(StaffMember member)
    {
        if (member == null || !_byMember.TryGetValue(member, out GameObject go)) return;

        _byMember.Remove(member);
        var agent = go.GetComponent<StaffAgent>();
        if (agent != null)
        {
            _agents.Remove(agent);
            agent.AbortTask();
            Destroy(agent);
        }

        var walker = go.GetComponent<GuestAgent>();
        if (walker == null) walker = go.AddComponent<GuestAgent>();
        var walkerRef = walker;
        walker.ExitVia(HotelFloorPlan.Entrance, () => Destroy(walkerRef.gameObject));
    }

    private Vector3 IdleAnchorFor(StaffMember member)
    {
        if (member == null) return lobbySpawn;
        if (member.Role == StaffRole.Reception) return ReceptionAnchor(ExistingRoleCount(member.Role));

        if (member.Role == StaffRole.Housekeeper || member.Role == StaffRole.Inspector)
        {
            if (_breakRoom == null) _breakRoom = StaffBreakRoom.EnsureInScene();
            if (_breakRoom != null)
                return _breakRoom.GetIdleAnchorForRole(member.Role, ExistingRoleCount(member.Role));
        }

        return lobbySpawn;
    }

    private int ExistingRoleCount(StaffRole role)
    {
        int count = 0;
        for (int i = 0; i < _agents.Count; i++)
        {
            var agent = _agents[i];
            if (agent != null && agent.Member != null && agent.Member.Role == role)
                count++;
        }

        return count;
    }

    private static Material MaterialFor(StaffRole role)
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        switch (role)
        {
            case StaffRole.Housekeeper:
                if (_matHsk == null) _matHsk = new Material(shader) { color = RoleColor(role) };
                return _matHsk;
            case StaffRole.Inspector:
                if (_matInsp == null) _matInsp = new Material(shader) { color = RoleColor(role) };
                return _matInsp;
            default:
                if (_matReception == null) _matReception = new Material(shader) { color = RoleColor(role) };
                return _matReception;
        }
    }

    public static Color RoleColor(StaffRole role)
    {
        switch (role)
        {
            case StaffRole.Housekeeper:
                return new Color(0.25f, 0.75f, 0.3f);
            case StaffRole.Inspector:
                return new Color(0.25f, 0.45f, 0.9f);
            case StaffRole.Reception:
                return new Color(0.7f, 0.4f, 0.85f);
            default:
                return new Color(0.75f, 0.65f, 0.3f);
        }
    }

    public static string RoleDisplayName(StaffRole role)
    {
        switch (role)
        {
            case StaffRole.Housekeeper:
                return "Housekeeper";
            case StaffRole.Inspector:
                return "Inspector";
            case StaffRole.Reception:
                return "Reception";
            case StaffRole.Manager:
                return "Manager";
            default:
                return role.ToString();
        }
    }

    // Early saves used the role as a placeholder name. Keep the serialized ID
    // and face while giving that same starter a name on every public surface.
    internal static string GivenName(StaffMember member)
    {
        if (member == null) return "";
        if (member.DisplayName != RoleDisplayName(member.Role)) return member.DisplayName;
        return member.Role switch {
            StaffRole.Reception => "Theo",
            StaffRole.Housekeeper => "Mabel",
            StaffRole.Inspector => "Iris",
            _ => member.DisplayName
        };
    }

    public static string BuildWorldLabel(StaffMember member)
    {
        if (member == null) return "Unknown\nStaff";
        return $"{member.DisplayName}\n{RoleDisplayName(member.Role)}";
    }
}

[DisallowMultipleComponent]
public sealed class StaffBreakRoom : MonoBehaviour
{
    [SerializeField] private bool autoBuildVisuals = true;

    private static readonly Vector3[] HousekeeperOffsets =
    {
        new Vector3(-0.95f, 0f, -0.45f),
        new Vector3(-0.35f, 0f, 0.1f),
        new Vector3(-1.1f, 0f, 0.75f),
        new Vector3(-0.2f, 0f, 0.85f),
    };

    private static readonly Vector3[] InspectorOffsets =
    {
        new Vector3(0.45f, 0f, -0.45f),
        new Vector3(1.05f, 0f, 0.1f),
        new Vector3(0.3f, 0f, 0.75f),
        new Vector3(1.2f, 0f, 0.85f),
    };

    public static StaffBreakRoom EnsureInScene()
    {
        // Include inactive：休息室挂在楼层树里，玩家在楼上时 Floor1 是隐藏的——
        // 不带这个参数会找不到然后重复造一间
        var existing = FindFirstObjectByType<StaffBreakRoom>(FindObjectsInactive.Include);
        if (existing != null) return existing;

        var go = new GameObject("StaffBreakRoom");
        // 出生位置优先读场景锚点（布局由锚点驱动；StaffFacilitySystem 还会再对齐一次）
        var world = GameObject.Find("World");
        Transform anchor = null;
        if (world != null)
            foreach (var t in world.GetComponentsInChildren<Transform>(true))
                if (t.name == "LobbyStaffBreakRoomAnchor") { anchor = t; break; }
        if (anchor != null) go.transform.SetParent(anchor.parent, false);
        go.transform.position = anchor != null ? anchor.position : new Vector3(-7.4f, FloorMath.BaseYFor(0), -3.7f);
        return go.AddComponent<StaffBreakRoom>();
    }

    public Vector3 GetIdleAnchorForRole(StaffRole role, int roleIndex)
    {
        if (InServiceWing && (role == StaffRole.Housekeeper || role == StaffRole.Inspector))
        {
            // Eight waiting places flank the free lane from the door to the lockers.
            int i = Mathf.Abs(roleIndex % 4);
            float x = (role == StaffRole.Housekeeper ? -.72f : .8f) + (i % 2) * .76f;
            return transform.TransformPoint(new Vector3(x, 0, i < 2 ? -.81f : .81f));
        }
        switch (role)
        {
            case StaffRole.Housekeeper:
                return AnchorFromOffsets(HousekeeperOffsets, roleIndex);
            case StaffRole.Inspector:
                return AnchorFromOffsets(InspectorOffsets, roleIndex);
            default:
                return transform.position;
        }
    }

    private Mesh _lounge;
    internal bool InServiceWing => transform.parent != null && transform.parent.Find(HotelLobbyPlan.RootName) != null;

    private void OnDestroy()
    {
        if (_lounge != null) Destroy(_lounge);
    }

    private void Awake()
    {
        if (transform.parent == null && GetComponent<AgentFloorVisibility>() == null)
            gameObject.AddComponent<AgentFloorVisibility>();

        if (autoBuildVisuals)
            BuildVisualsIfNeeded();
    }

    private Vector3 AnchorFromOffsets(Vector3[] offsets, int roleIndex)
    {
        if (offsets == null || offsets.Length == 0) return transform.position;
        int safeIndex = Mathf.Abs(roleIndex) % offsets.Length;
        return transform.TransformPoint(offsets[safeIndex]);
    }

    private void BuildVisualsIfNeeded()
    {
        if (transform.Find("Floor") != null) return;
        if (InServiceWing) _lounge = HotelGalleryArt.StaffLounge(transform);
        else LowPolyHotelKit.BuildBreakRoom(transform);
        HotelLobbyPlaque.Create(transform, "Sign", new Vector3(0, 1.78f, InServiceWing ? 2.26f : 1.1f),
            "员工休息室", "Staff lounge");
    }
}

public static class GeneratedPlaceholderArt
{
    private const string UiRoot = "GeneratedPlaceholders/UI/";
    private const string WorldRoot = "GeneratedPlaceholders/World/";

    private static readonly Dictionary<string, Sprite> SpriteCache = new Dictionary<string, Sprite>();
    private static readonly Dictionary<string, Material> MaterialCache = new Dictionary<string, Material>();

    public static Sprite LoadUiSprite(string name) => LoadSprite(UiRoot + name);
    public static Sprite LoadWorldSprite(string name) => LoadSprite(WorldRoot + name);

    public static Sprite GuestPortrait(Room2DGuestType type)
    {
        switch (type)
        {
            case Room2DGuestType.Family:
                return LoadUiSprite("guest_family");
            case Room2DGuestType.VIP:
                return LoadUiSprite("guest_vip");
            default:
                return LoadUiSprite("guest_business");
        }
    }

    public static Sprite WorkerPortrait(StaffRole role)
    {
        switch (role)
        {
            case StaffRole.Housekeeper:
                return LoadUiSprite("worker_housekeeper");
            case StaffRole.Inspector:
                return LoadUiSprite("worker_inspector");
            case StaffRole.Reception:
                return LoadUiSprite("worker_reception");
            case StaffRole.Manager:
                return LoadUiSprite("worker_manager");
            default:
                return null;
        }
    }

    public static Sprite RoomInterior(Room2DRoomCategory category)
    {
        switch (category)
        {
            case Room2DRoomCategory.Single:
                return LoadUiSprite("room_single");
            case Room2DRoomCategory.Twin:
                return LoadUiSprite("room_twin");
            case Room2DRoomCategory.Family:
                return LoadUiSprite("room_family");
            default:
                return LoadUiSprite("room_king") ?? LoadUiSprite("room_single");
        }
    }

    public static bool ApplyStaffSprite(Transform quadTransform, Renderer renderer, StaffRole role)
    {
        string spriteName;
        switch (role)
        {
            case StaffRole.Housekeeper:
                spriteName = "staff_housekeeper";
                break;
            case StaffRole.Inspector:
                spriteName = "staff_inspector";
                break;
            case StaffRole.Reception:
                spriteName = "staff_reception";
                break;
            case StaffRole.Manager: spriteName = "staff_manager"; break;
            default: return false;
        }

        return ApplySpriteToQuad(quadTransform, renderer, LoadWorldSprite(spriteName), 1.75f);
    }

    public static bool ApplyGuestSprite(Transform quadTransform, Renderer renderer, string label)
    {
        string spriteName = StableHash(label) % 2 == 0 ? "guest_male" : "guest_female";
        return ApplySpriteToQuad(quadTransform, renderer, LoadWorldSprite(spriteName), 1.7f);
    }

    public static bool ApplyLuggageSprite(Transform quadTransform, Renderer renderer, int index)
    {
        string spriteName = index % 2 == 0 ? "furniture_luggage_beige" : "furniture_luggage_blue";
        return ApplyNamedWorldSprite(quadTransform, renderer, spriteName, 0.72f);
    }

    public static bool ApplyNamedWorldSprite(Transform quadTransform, Renderer renderer, string spriteName, float targetHeight)
    {
        return ApplySpriteToQuad(quadTransform, renderer, LoadWorldSprite(spriteName), targetHeight);
    }

    public static bool TryDecorateBreakRoom(Transform root)
    {
        if (root == null) return false;
        var roomSprite = LoadWorldSprite("env_break_room");
        if (roomSprite == null) return false;

        CreateDecorQuad(root, "Backdrop", roomSprite, new Vector3(0f, 0.92f, 0.28f), 2.6f, false);
        CreateDecorQuad(root, "Sign", LoadWorldSprite("env_wall_short"), new Vector3(0f, 1.55f, 1.3f), 1.2f, true);
        return true;
    }

    public static void EnsureLobbyDecor()
    {
        if (Object.FindFirstObjectByType<GeneratedPlaceholderDecorTag>() != null) return;
        var world = GameObject.Find("World");
        if (world != null && world.transform.Find("Floor1/ArtPass_LowPoly") != null) return;

        var root = new GameObject("RuntimeLowPolyLobbyDecor");
        root.layer = LowPolyHotelKit.ArtLayer;
        root.AddComponent<GeneratedPlaceholderDecorTag>();
        root.AddComponent<AgentFloorVisibility>();
        root.transform.position = Vector3.zero;
        LowPolyHotelKit.BuildLobbyDecor(root.transform);
    }

    private static void CreateDecorQuad(Transform parent, string name, Sprite sprite, Vector3 localPosition, float targetHeight, bool billboard)
    {
        if (parent == null || sprite == null) return;

        var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        var collider = quad.GetComponent<Collider>();
        if (collider != null) Object.Destroy(collider);

        quad.name = name;
        quad.transform.SetParent(parent, false);
        quad.transform.localPosition = localPosition;
        if (billboard) quad.AddComponent<BillboardSprite>();

        var renderer = quad.GetComponent<Renderer>();
        ApplySpriteToQuad(quad.transform, renderer, sprite, targetHeight);
    }

    private static bool ApplySpriteToQuad(Transform quadTransform, Renderer renderer, Sprite sprite, float targetHeight)
    {
        if (quadTransform == null || renderer == null || sprite == null) return false;

        renderer.sharedMaterial = MaterialForSprite(sprite);
        float aspect = Mathf.Max(0.01f, sprite.rect.width / sprite.rect.height);
        quadTransform.localScale = new Vector3(targetHeight * aspect, targetHeight, 1f);
        return true;
    }

    private static Material MaterialForSprite(Sprite sprite)
    {
        string key = sprite.name;
        if (MaterialCache.TryGetValue(key, out Material cached) && cached != null) return cached;

        Shader shader = Shader.Find("OldTownHotel/Paper");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Unlit/Transparent");
        if (shader == null) shader = Shader.Find("Standard");

        var material = new Material(shader) { color = Color.white };
        if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", sprite.texture);
        if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", sprite.texture);
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.white);
        MaterialCache[key] = material;
        return material;
    }

    private static Sprite LoadSprite(string path)
    {
        if (string.IsNullOrEmpty(path)) return null;
        if (SpriteCache.TryGetValue(path, out Sprite cached)) return cached;

        var sprite = Resources.Load<Sprite>(path);
        if (sprite == null)
        {
            var texture = Resources.Load<Texture2D>(path);
            if (texture != null) {
                sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(.5f, .5f), 100f);
                sprite.name = path;
            }
        }
        SpriteCache[path] = sprite;
        return sprite;
    }

    private static int StableHash(string value)
    {
        if (string.IsNullOrEmpty(value)) return 0;
        unchecked
        {
            int hash = 23;
            for (int i = 0; i < value.Length; i++)
                hash = hash * 31 + value[i];
            return Mathf.Abs(hash);
        }
    }
}

public sealed class GeneratedPlaceholderDecorTag : MonoBehaviour
{
}
