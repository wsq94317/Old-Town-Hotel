using System.Collections.Generic;
using UnityEngine;
using static HotelDetailMesh.Finish;

/// <summary>
/// A reversible, decorative layer on Floor1. Its movable key set reads the same sellable
/// inventory as the front desk. The original sign, lighting positions and simple cart
/// return when zoomed out to a district view. Navigation and collisions are untouched.
/// </summary>
[DisallowMultipleComponent]
public sealed partial class HotelLobbyAtelier : MonoBehaviour
{
    private const string RootName = "HotelLobbyAtelier";
    private const int Hooks = 12;
    private static int HookRoom(int i) => HotelGrowth.RoomNumber(HotelFloorPlan.Scale,i);
    private readonly List<Mesh> _owned = new List<Mesh>();
    private readonly List<Renderer> _originals = new List<Renderer>();
    private readonly List<int> _visibleKeys = new List<int>();
    private readonly List<(Transform lamp, Vector3 home)> _sconces = new List<(Transform, Vector3)>();
    private TextMesh _lettering;
    private Renderer _nameplate;
    private Vector3 _signHome;
    private float _typeSize, _lineSpacing;
    private Transform _trim;
    private Mesh _keys;
    private int[] _allKeys;
    private int _mask = -1;
    private Transform _display;
    private readonly Transform[] _exhibits = new Transform[HotelSim.CollectionSize];
    internal static readonly Bounds DisplayBox = new Bounds(new Vector3(0,.53f,2.235f), new Vector3(2.87f,.72f,.29f));
    private float _next;
    private Camera _camera;

    public static void Install()
    {
        var world = GameObject.Find("World");
        if (world == null) return;
        var floor = world.transform.Find("Floor1");
        if (floor == null || floor.Find(RootName) != null || floor.Find("RevivalArchitecture") == null) return;
        HotelCharacterArt.Joint(floor, RootName, Vector3.zero).gameObject.AddComponent<HotelLobbyAtelier>();
    }

    private void Awake()
    {
        _trim = HotelCharacterArt.Joint(transform, "Atelier", Vector3.zero);
        _trim.gameObject.SetActive(false);
        var sign = transform.parent.Find("RevivalArchitecture/HotelName");
        if (sign != null && sign.TryGetComponent(out _lettering))
        {
            _nameplate = sign.GetComponent<Renderer>();
            _signHome = sign.localPosition;
            _typeSize = _lettering.characterSize;
            _lineSpacing = _lettering.lineSpacing;
        }
        var fixtures = transform.parent.Find("InteriorFixtures");
        if (fixtures != null)
            foreach (Transform fixture in fixtures)
                if (fixture.name == "WallSconce" && fixture.TryGetComponent<Light>(out _))
                    _sconces.Add((fixture, fixture.localPosition));
        var legacy = transform.parent.Find("ArtPass_LowPoly");
        if (legacy != null)
        {
            // The current worktop is higher than the first desk. Its old monitor protrudes through it.
            Remember(legacy.Find("ReceptionDesk_LP/Monitor"));
            Remember(legacy.Find("ReceptionDesk_LP/MonitorScreen"));
            var cart = legacy.Find("LuggageCart");
            if (cart != null)
            {
                Remember(cart);
                Place("PorterTrolley", Trolley(), transform.InverseTransformPoint(cart.position), true);
            }
        }
        Place("RegisterAndBell", Register(), new Vector3(0, 1.10f, 2.90f), true);
        Place("WalnutPigeonholes", Cabinet(), new Vector3(0, 0, 5.56f));
        Place("CarpetAndTerrazzo", Inlays(), Vector3.zero);
        _keys = Place("AvailableRoomKeys", Keys(), new Vector3(0, 0, 5.56f));
        _allKeys = _keys.GetTriangles(0);
    }

    private void Remember(Transform original)
    {
        if (original == null) return;
        foreach (var r in original.GetComponentsInChildren<Renderer>(true))
            if (!r.forceRenderingOff) _originals.Add(r);
    }

    private Mesh Place(string title, HotelDetailMesh parts, Vector3 position, bool castShadow = false)
    {
        var model = HotelCharacterArt.Joint(_trim, title, position);
        var mesh = parts.Build(model.gameObject, castShadow);
        _owned.Add(mesh);
        return mesh;
    }

    private void OnEnable() => Refresh();
    private void Update()
    {
        if (Time.unscaledTime >= _next) Refresh();
    }

    private void Refresh()
    {
        _next = Time.unscaledTime + .25f;
        if (_camera == null) _camera = Camera.main;
        bool near = _camera == null || !_camera.orthographic || _camera.orthographicSize < 34f;
        SetVisible(near);
        if (!near) return;

        var bridge = HotelSimSceneBridge.Instance;
        var rooms = bridge != null ? bridge.Rooms : null;
        var sim = bridge != null ? bridge.Sim : null;
        RefreshDisplay(sim);
        RefreshTill(sim);
        RefreshGuestNote(sim);
        // TextMeshPro applies its defaults on first activation. Build under
        // the active trim so the world-space font sizes survive that step.
        if (_chalk[0] == null) MakeWindowBoard();
        RefreshWindowBoard(sim);
        int mask = 0;
        for (int i = 0; i < Hooks; i++)
        {
            int number = HookRoom(i);
            if (number > 0 && rooms != null && rooms.Contains(number) && rooms.At(number).IsSellable) mask |= 1 << i;
        }
        if (mask == _mask) return;
        _mask = mask;
        // Each key has identical topology. Change only the index buffer when availability changes.
        int length = _allKeys.Length / Hooks;
        _visibleKeys.Clear();
        for (int i = 0; i < Hooks; ++i)
            if ((mask & (1 << i)) != 0)
                for (int j = 0; j < length; j++) _visibleKeys.Add(_allKeys[i * length + j]);
        _keys.SetTriangles(_visibleKeys, 0, false);
    }

    private void RefreshDisplay(HotelSim sim)
    {
        if (sim == null || sim.DisplayCount == 0)
        {
            if (_display != null) _display.gameObject.SetActive(false);
            return;
        }
        if (_display == null)
        {
            var b = new HotelDetailMesh();
            for (int i = -1; i <= 1; i += 2)
            {
                b.Box(Walnut,0,i*.312f,0,2.82f,.069f,.275f);
                b.Box(Brass,0,i*.312f,-.14f,2.80f,.023f,.018f);
            }
            for (int i = 0; i <= HotelSim.CollectionSize; i++)
            {
                float x = (i - 2.5f) * .55f;
                b.Box(Oak,x,0,0,.044f,.60f,.231f);
                b.Box(Brass,x,0,-.119f,.018f,.565f,.022f);
                if (i == HotelSim.CollectionSize) continue;
                b.Box(Claret,x + .275f,-.269f,0,.492f,.027f,.209f);
            }
            Place("KeepsakeDisplay", b, DisplayBox.center);
            _display = _trim.Find("KeepsakeDisplay");
        }
        if (!_display.gameObject.activeSelf) _display.gameObject.SetActive(true);
        for (int i = 0; i < _exhibits.Length; ++i)
        {
            var item = (HotelKeepsake)i;
            bool owned = sim.HasKeepsake(item);
            if (owned && _exhibits[i] == null)
            {
                var model = HotelGalleryArt.CreateKeepsake(_display, item);
                if (model == null) continue;
                _exhibits[i] = model;
                model.localPosition = new Vector3((i - 2) * .55f, -.256f, -.004f);
                model.localScale = Vector3.one * .50f;
            }
            if (_exhibits[i] != null && _exhibits[i].gameObject.activeSelf != owned)
                _exhibits[i].gameObject.SetActive(owned);
        }
    }

    private void SetVisible(bool visible)
    {
        if (_trim == null || _trim.gameObject.activeSelf == visible) return;
        foreach (var r in _originals) if (r != null) r.forceRenderingOff = visible;
        if (_lettering != null)
        {
            // Both lines fit inside the 0.90 m green inset, including at steep camera pitches.
            _lettering.characterSize = visible ? .056f : _typeSize;
            _lettering.lineSpacing = visible ? .88f : _lineSpacing;
            _lettering.transform.localPosition = visible ? _signHome + new Vector3(0, .03f, .017f) : _signHome;
        }
        // The original spot cones start just 6 cm off the plaque. Pull the light
        // sources away from the wall so the existing lamps wash the desk below it.
        foreach (var (lamp, home) in _sconces)
            if (lamp != null) lamp.localPosition = visible ? new Vector3(home.x, home.y, 4.81f) : home;
        _trim.gameObject.SetActive(visible);
    }

    private void LateUpdate()
    {
        if (_nameplate == null || _camera == null) return;
        _nameplate.forceRenderingOff = Vector3.Dot(_camera.transform.forward, _nameplate.transform.forward) < .13f;
    }

    private void OnDisable()
    {
        if (_nameplate != null) _nameplate.forceRenderingOff = false;
        SetVisible(false);
    }
    private void OnDestroy()
    {
        if (_trim != null) Destroy(_trim.gameObject);
        foreach (var mesh in _owned) if (mesh != null) Destroy(mesh);
    }

    private static HotelDetailMesh Register()
    {
        var m = new HotelDetailMesh();
        // Brass hotel bell with a turned wooden plinth, beaded rim and spring button.
        m.At(-.635f, 0, -.19f);
        m.Turn(Walnut, Vector3.zero, Vector3.up, 24,
            0, 0, .195f, 0, .194f, .028f, .175f, .05f, 0, .05f);
        m.Turn(Brass, Vector3.zero, Vector3.up, 24,
            .156f, .046f, .17f, .06f, .17f, .073f, .15f, .081f, .143f, .128f,
            .124f, .165f, .091f, .192f, .051f, .204f, .018f, .208f,
            .018f, .238f, .044f, .24f, .044f, .253f, .036f, .262f, 0, .264f);
        m.Loop(Brass, new Vector3(0, .025f, 0), .19f, .19f, .009f, flat: true, steps: 24);

        // Two facing pages, gilt corners, ruled entries, ribbon marker and a capped pen.
        m.At(.099f, 0, -.054f, -9);
        m.Box(Green, 0, .018f, 0, 1.03f, .032f, .699f, bevel: true);
        m.Box(Claret, -.029f, .05f, 0, .808f, .037f, .547f, bevel: true);
        for (int side = -1; side <= 1; side += 2)
        {
            float x = side * .197f - .029f;
            m.Box(Paper, x, .079f, 0, .381f, .048f, .503f, roll: side * 3);
            m.Box(Red, x, .106f, -.17f, .267f, .004f, .026f, roll: side * 3);
            for (int i = 0; i < 5; ++i)
                m.Box(Ink, x, .106f, -.092f + i * .059f, i == 4 ? .18f : .27f, .003f, .007f, roll: side * 3);
            for (int z = -1; z <= 1; z += 2)
                m.Box(Brass, x + side * .184f, .075f, z * .261f, .045f, .012f, .027f);
        }
        m.Box(Red, -.029f, .098f, -.191f, .027f, .008f, .311f);
        m.Box(Ink, .44f, .052f, -.01f, .033f, .034f, .429f, yaw: 5);
        m.Box(Brass, .452f, .054f, .115f, .036f, .037f, .033f, yaw: 5);

        // The inkwell sits behind the bell, clear of the till on the right.
        m.At(-.705f, 0, .208f);
        m.Turn(Ink, Vector3.zero, Vector3.up, 8, .079f, 0, .084f, .02f, .074f, .094f, .048f, .111f, 0, .111f);
        m.Turn(Brass, Vector3.zero, Vector3.up, 12, .05f, .108f, .05f, .137f, 0, .143f);
        return m;
    }

    // The end bay follows the inventory. In the townhouse it includes 301 and 302.
    private static Vector3 Hook(int i) => i < 8
        ? new Vector3(-1.6f + i * .40f, 1.176f, -.137f)
        : new Vector3(2.546f, 2.317f - (i - 8) * .384f, -.137f);

    private static HotelDetailMesh Keys()
    {
        var m = new HotelDetailMesh();
        for (int i = 0; i < Hooks; i++)
        {
            Vector3 p = Hook(i);
            m.At(p.x, p.y, p.z, 0, (i % 3 - 1) * 6);
            m.Loop(Brass, new Vector3(0, .03f, -.03f), .04f, .04f, .011f, steps: 12);
            m.Box(Brass, 0, -.072f, -.03f, .025f, .136f, .024f);
            m.Box(Brass, .025f, -.127f, -.03f, .052f, .025f, .023f);
            m.Box(Brass, .019f, -.087f, -.03f, .046f, .017f, .023f);
        }
        return m;
    }

    private static HotelDetailMesh Cabinet()
    {
        var m = new HotelDetailMesh();
        m.Box(Walnut, -.2f, 1.2f, .036f, 3.31f, .465f, .19f);
        m.Box(Walnut, 2.546f, 1.77f, .036f, .68f, 1.62f, .19f);
        for (int s = -1; s <= 1; s += 2)
        {
            m.Box(Oak, -.2f, 1.2f + .243f * s, -.05f, 3.42f, .058f, .206f);
            m.Box(Brass, -.2f, 1.2f + .244f * s, -.158f, 3.31f, .017f, .016f);
            m.Box(Oak, 2.546f + s * .335f, 1.77f, -.051f, .06f, 1.63f, .186f);
        }
        for (int i = 0; i <= 8; i++)
            m.Box(Oak, -1.8f + i * .4f, 1.2f, -.073f, .047f, .459f, .146f);
        for (int i = 0; i <= 4; i++)
            m.Box(Oak, 2.546f, 2.526f - i * .384f, -.072f, .694f, .048f, .162f);
        for (int i = 0; i < Hooks; i++)
        {
            Vector3 p = Hook(i);
            m.At(p.x, p.y, p.z);
            int room = HookRoom(i);
            if (room == 0)
            {
                m.Box(Paper,0,.016f,-.014f,.382f,.191f,.038f,roll:i==10 ? -7 : 5);
                m.Box(Red,0,.016f,-.04f,.072f,.072f,.024f,roll:45);
                continue;
            }
            m.Box(Brass, 0, .058f, .014f, .032f, .032f, .158f);
            // Put the number plates flush with the shelf lip so the upper edge
            // remains legible in the steeper overhead view.
            m.Box(Walnut, 0, .144f, .032f, .196f, .092f, .130f);
            m.At(p.x, p.y, p.z - .051f);
            m.Box(Paper, 0, .144f, .019f, .216f, .103f, .026f);
            Stamp(m,room);
        }
        // The wider left bay is the post office. Some pigeonholes are intentionally empty.
        m.At(-3.39f, 1.756f, .045f);
        m.Box(Walnut, 0, 0, 0, 1.64f, 1.54f, .24f);
        for (int i = 0; i < 5; i++)
        {
            m.Box(Oak, -.8f + i * .4f, 0, -.166f, .05f, 1.51f, .205f);
            m.Box(Oak, 0, -.75f + i * .375f, -.17f, 1.675f, .055f, .21f);
        }
        for (int i = 0; i < 16; ++i)
        {
            if (i % 5 == 1 || i == 12) continue;
            float x = -.60f + .4f * (i % 4), y = -.614f + .375f * (i / 4);
            m.Box(Paper, x, y, -.204f, .282f, .177f, .048f, roll: i % 2 == 0 ? 5 : -6);
            m.Box(i % 3 == 0 ? Green : Red, x, y, -.235f, .052f, .052f, .02f, roll: 45);
            m.Box(Brass, x, y - .121f, -.24f, .305f, .046f, .035f);
        }
        m.Box(Oak, 0, .845f, -.075f, 1.81f, .128f, .405f, bevel: true);
        m.Box(Brass, 0, .845f, -.281f, 1.745f, .032f, .014f);

        // Emissive opal shades use the existing room lighting budget. No extra lights.
        foreach (float x in new[] { -2.302f, 1.929f })
        {
            m.At(x, 1.86f, -.008f);
            m.Box(Brass, 0, 0, .101f, .147f, .415f, .088f, bevel: true);
            m.Box(Brass, 0, -.048f, -.065f, .051f, .048f, .282f);
            var p = new Vector3(0, 0, -.21f);
            m.Turn(Brass, p, Vector3.up, 14, .033f, -.073f, .031f, .086f, .121f, .151f, .127f, .175f);
            m.Turn(Opal, p, Vector3.up, 14, 0, .171f, .149f, .171f, .092f, .427f, 0, .427f);
            m.Loop(Brass, p + Vector3.up * .42f, .095f, .095f, .012f, flat: true);
        }
        return m;
    }

    // Raised enamel digits use one existing surface. No font atlas or per-tag renderers.
    private static readonly int[] Numerals = { 0x3f, 0x06, 0x5b, 0x4f, 0x66, 0x6d, 0x7d, 0x07, 0x7f, 0x6f };
    private static void Stamp(HotelDetailMesh m, int number)
    {
        for (int i = 1; i >= -1; i--, number /= 10)
        {
            int strokes = Numerals[number % 10];
            float x = i * .061f;
            for (int s = 0; s < 7; s++)
            {
                if ((strokes & (1 << s)) == 0) continue;
                if (s == 0 || s == 3 || s == 6)
                {
                    float y = s == 0 ? .178f : s == 3 ? .11f : .144f;
                    m.Box(Ink, x, y, .002f, .044f, .011f, .01f);
                }
                else
                {
                    float y = s == 1 || s == 5 ? .161f : .127f;
                    m.Box(Ink, x + (s <= 2 ? .018f : -.018f), y, .002f, .01f, .034f, .01f);
                }
            }
        }
    }

    private static HotelDetailMesh Trolley()
    {
        var m = new HotelDetailMesh();
        m.Box(Brass, 0, .187f, 0, .904f, .082f, .56f, bevel: true);
        m.Box(Claret, 0, .238f, 0, .864f, .046f, .515f, bevel: true);
        for (int side = -1; side <= 1; side += 2)
        {
            var basePoint = new Vector3(side * .411f, 0, 0);
            m.Turn(Brass, basePoint, Vector3.up, 10,
                .045f, .24f, .042f, .31f, .023f, .326f, .023f, 1.12f);
            for (int end = -1; end <= 1; end += 2)
            {
                var centre = new Vector3(side * .34f, .099f, end * .217f);
                Vector3 axis = Vector3.forward * end;
                m.Turn(Ink, centre, axis, 12, 0, -.039f, .076f, -.039f, .076f, .039f, 0, .039f);
                m.Turn(Brass, centre, axis, 12, .029f, .038f, .029f, .05f, 0, .05f);
            }
        }
        m.Loop(Brass, Vector3.up * 1.12f, .411f, .354f, .024f, arch: true, steps: 20);
        m.Turn(Brass, Vector3.zero, Vector3.up, 14, .037f, 1.46f, .064f, 1.53f, .043f, 1.58f, 0, 1.60f);
        for (int i = 0; i < 3; i++)
        {
            float w = .707f - i * .089f, d = .46f - i * .044f;
            m.At(i == 2 ? -.054f : 0, .381f + i * .238f, 0, i == 1 ? 4 : i == 2 ? -6 : 0);
            m.Box(i == 0 ? Oak : i == 1 ? Green : Red, 0, 0, 0, w, .237f, d, bevel: true);
            for (int side = -1; side <= 1; side += 2)
            {
                m.Box(Walnut, side * w * .305f, 0, 0, .049f, .242f, d + .013f, bevel: true);
                m.Box(Brass, side * w * .305f, .021f, -.5f * d - .011f, .052f, .051f, .016f);
            }
            m.Box(Brass, 0, .023f, -.5f * d, w - .041f, .01f, .011f);
            m.Box(Walnut, 0, -.017f, -.5f * d - .011f, .177f, .036f, .048f, bevel: true);
        }
        m.Box(Paper, .105f, -.051f, -.23f, .077f, .132f, .016f, roll: 16);
        return m;
    }

    private static HotelDetailMesh Inlays()
    {
        var m = new HotelDetailMesh();
        for (int s = -1; s <= 1; s += 2)
        {
            m.Box(Claret, 1.25f * s, .081f, -1.8f, .205f, .01f, 6.1f);
            m.Box(GoldThread, 1.31f * s, .089f, -1.8f, .029f, .007f, 6.1f);
            m.Box(GoldThread, 1.18f * s, .089f, -1.8f, .021f, .007f, 6.1f);
            // Flat stone fillets frame both routes to the courtyard. Leave the entry lane clear.
            m.Box(Stone, s * 5.64f, .027f, -3.93f, 7.437f, .01f, .193f);
            m.Box(Brass, s * 5.64f, .035f, -3.93f, 7.437f, .009f, .025f);
            m.Box(Stone, s * 2.018f, .027f, -1.054f, .193f, .011f, 5.77f);
            m.Box(Brass, s * 2.018f, .035f, -1.054f, .026f, .009f, 5.77f);
            for (int i = 0; i < 3; i++)
            {
                float x = s * (2.018f + i * 3.42f);
                m.Box(Stone, x, .039f, -3.93f, .41f, .009f, .41f, yaw: 45);
                m.Box(Brass, x, .045f, -3.93f, .265f, .008f, .265f, yaw: 45);
                m.Box(Green, x, .05f, -3.93f, .183f, .008f, .183f, yaw: 45);
            }
        }
        // Woven compass medallion. It stays flat so the existing runner is fully walkable.
        m.At(0, .084f, -2.299f);
        m.Loop(GoldThread, Vector3.zero, .735f, .735f, .015f, flat: true, steps: 40);
        m.Loop(GoldThread, Vector3.zero, .646f, .646f, .009f, flat: true, steps: 40);
        for (int i = 0; i < 8; i++)
        {
            float a = i * Mathf.PI / 4;
            m.Box(GoldThread, .386f * Mathf.Sin(a), .003f, .386f * Mathf.Cos(a),
                .185f, .011f, .185f, i * 45 + 45);
        }
        m.Box(Claret, 0, 0, 0, .324f, .012f, .324f, yaw: 45);
        m.Box(GoldThread, 0, .01f, 0, .215f, .012f, .215f, yaw: 45);
        return m;
    }
}
