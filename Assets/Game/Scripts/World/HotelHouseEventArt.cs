using System.Collections.Generic;
using UnityEngine;
using static HotelDetailMesh.Finish;
using Finish = HotelDetailMesh.Finish;

/// <summary>
/// Temporary 1F event dressing. The host is at the hotel origin and controls all floor
/// visibility. Only this layer owns its geometry. The original pergola, furniture and
/// piano remain untouched, including their raycasts, lighting and navigation.
/// </summary>
[DisallowMultipleComponent]
public sealed class HotelHouseEventArt : MonoBehaviour
{
    private const string RootName = "HouseEventAtelier";
    private const int Tea = 1, Recital = 2;
    private static readonly int Emission = Shader.PropertyToID("_EmissionColor");
    private static readonly int Tint = Shader.PropertyToID("_BaseColor");
    private readonly List<Mesh> _meshes = new List<Mesh>(5);
    private MaterialPropertyBlock _light;
    private int _kind, _covers;
    private bool _live, _honoured;
    private MeshRenderer _bulbs, _rearBulbs;
    private GameObject _servings, _back;
    private Transform _pendants;
    private Camera _camera;
    private float _phase, _elapsed;

    /// <summary>0 removes the booking, 1 dresses the garden for tea, 2 prepares the music room.</summary>
    public static void Configure(Transform host, int kind, bool live, int covers, bool honoured = false)
    {
        if (host == null) return;
        if (kind != Tea && kind != Recital) kind = 0;
        covers = Mathf.Clamp(covers, 0, 8);
        var child = host.Find(RootName);
        if (child != null)
        {
            if (!child.TryGetComponent<HotelHouseEventArt>(out var previous)) return;
            if (previous._kind == kind && previous._covers == covers && previous._honoured == honoured)
            {
                if (previous._live != live) previous.SetLive(live);
                return;
            }
            // Release the name immediately even when a second booking starts this frame.
            child.gameObject.SetActive(false);
            child.SetParent(null, false);
            Release(child.gameObject);
        }
        if (kind == 0) return;
        var root = new GameObject(RootName) { layer = 2 };
        var art = root.AddComponent<HotelHouseEventArt>();
        root.transform.SetParent(host, false);
        art._kind = kind;
        art._covers = covers;
        art._honoured = honoured;
        art.Build();
        art.SetLive(live);
    }

    private static void Release(Object item)
    {
        if (item == null) return;
        if (Application.isPlaying) Destroy(item);
        else DestroyImmediate(item);
    }

    private void OnDestroy()
    {
        foreach (var mesh in _meshes) Release(mesh);
        _meshes.Clear();
    }

    private MeshRenderer Batch(string title, HotelDetailMesh geometry, Vector3 position)
    {
        var part = new GameObject(title) { layer = 2 };
        part.transform.SetParent(transform, false);
        part.transform.localPosition = position;
        _meshes.Add(geometry.Build(part));
        return part.GetComponent<MeshRenderer>();
    }

    private void Build()
    {
        _light = new MaterialPropertyBlock();
        var room = new HotelDetailMesh();
        var service = new HotelDetailMesh();
        var lights = new HotelDetailMesh();
        var hanging = new HotelDetailMesh();
        bool tea = _kind == Tea;
        var anchor = tea ? new Vector3(26, 0, 2.83f) : new Vector3(0, 0, 16.25f);
        var pivot = tea ? new Vector3(0, 2.58f, -1.25f) : new Vector3(0, 2.28f, 2.68f);
        if (HotelFloorPlan.Compact)
        {
            anchor = tea ? HotelLobbyPlan.InnTea : HotelLobbyPlan.InnPiano;
            pivot = new Vector3(0, 2.4f, 1.93f);
            SmallEvent(room, lights, service, hanging, tea);
        }
        else if (tea)
        {
            Garden(room, lights, service, hanging);
        }
        else
        {
            var drapes = new HotelDetailMesh();
            MusicRoom(room, lights, service, hanging, drapes);
            _back = Batch("VelvetAndLyre", drapes, anchor).gameObject;
        }
        Batch(tea ? "GardenPatisserie" : "CandleArc", room, anchor);
        _bulbs = Batch("OpalLanterns", lights, anchor);
        _servings = Batch(tea ? "TeaService" : "RecitalService", service, anchor).gameObject;
        _pendants = Batch("SilkTassels", hanging, anchor + pivot).transform;
        if (_honoured)
        {
            var blooms = new HotelDetailMesh();
            float dx = HotelFloorPlan.Compact ? 2.05f : tea ? 1.7f : 1.795f;
            float dy = HotelFloorPlan.Compact ? -.41f : tea ? .23f : -.03f;
            for (int sign = -1; sign <= 1; sign += 2)
                Rosette(blooms, sign*dx, dy, tea ? Claret : Green);
            var ribbons = Batch("RegularsRosettes", blooms, anchor + pivot);
            // In the grand music room the rear curtain folds away with the wall.
            if (_back != null) ribbons.transform.SetParent(_back.transform, true);
        }
    }

    private static void Rosette(HotelDetailMesh b, float x, float y, Finish colour)
    {
        for (int side = -1; side <= 1; side += 2)
        {
            b.Box(colour, x + side*.125f, y-.363f, -.117f, .165f, .589f, .05f, roll:side*16);
            b.Box(Brass, x + side*.188f, y-.586f, -.154f, .164f, .035f, .029f, roll:side*16);
        }
        for (int i = 0; i < 12; ++i)
        {
            float angle = i*Mathf.PI/6;
            b.Oval((i&1)==0 ? GoldThread : Brass, x+.235f*Mathf.Sin(angle),y+.235f*Mathf.Cos(angle),-.196f,
                .178f,.178f,.105f,sides:8);
        }
        b.Turn(Brass,new Vector3(x,y,-.197f),Vector3.back,20,0,0,.222f,0,.222f,.065f,.2f,.087f,0,.087f);
        b.Oval(colour,x,y,-.279f,.346f,.346f,.056f,sides:16);
        b.Box(GoldThread,x,y,-.321f,.152f,.152f,.04f,roll:45);
        b.Box(Opal,x,y,-.346f,.08f,.08f,.03f,roll:45);
    }

    private static void SmallEvent(HotelDetailMesh b, HotelDetailMesh lights,
        HotelDetailMesh service, HotelDetailMesh hanging, bool tea)
    {
        Finish accent = tea ? Green : Claret;
        for (int s = -1; s <= 1; s += 2)
        {
            var p = new Vector3(s * 2.05f, .046f, 1.93f);
            b.Turn(Brass, p, Vector3.up, 10, .185f, 0, .162f, .089f, .045f, .24f, .041f, 2.59f);
            lights.Oval(Opal, p.x, 2.67f, p.z, .22f, .285f, .22f);
            b.Box(accent, p.x, 1.67f, p.z, .41f, 1.38f, .085f);
            b.Box(Brass, p.x, 1.094f, p.z, .42f, .044f, .091f);
            Tassel(hanging, s * 1.34f, accent);
            if (tea) PetitFour(service, new Vector3(s * .24f, .756f, .35f), s < 0 ? 1 : 2);
            else
            {
                service.Turn(Brass, new Vector3(s * 1.48f, .044f, 1.36f), Vector3.up, 8,
                    .21f, 0, .083f, .12f, .055f, .54f, .122f, .741f);
                service.Oval(Opal, s * 1.48f, .902f, 1.36f, .17f, .28f, .17f);
            }
        }
        Festoon(b, lights, new Vector3(-2.05f, 2.61f, 1.93f), new Vector3(2.05f, 2.61f, 1.93f), 10, .36f, .072f);
    }

    private void SetLive(bool live)
    {
        _live = live;
        _servings.SetActive(live);
        _phase = _elapsed = 0;
        Animate();
    }

    private void LateUpdate()
    {
        // Fold away the tall rear drape on the same side as the existing cutaway wall.
        if (_back != null)
        {
            if (_camera == null) _camera = Camera.main;
            bool show = _camera == null || _camera.transform.forward.z > -.06f;
            if (_back.activeSelf != show)
            {
                _back.SetActive(show);
                _pendants.gameObject.SetActive(show);
                _rearBulbs.gameObject.SetActive(show);
            }
        }
        if (!_live) return;
        _elapsed += Mathf.Min(Time.deltaTime, Time.unscaledDeltaTime);
        if (_elapsed < 1f / 24f) return;
        _phase += _elapsed;
        _elapsed = 0;
        Animate();
    }

    private void Animate()
    {
        // Animate a single shared bulb batch. No material instances or real-time lights.
        float flicker = HotelPreferences.ReduceMotion ? 0 : .09f * Mathf.Sin(_phase * 2.1f) + .043f * Mathf.Sin(_phase * 5.6f);
        _light.SetColor(Emission, _live ? new Color(1f, .54f, .16f) * (2.08f + flicker) : Color.black);
        _light.SetColor(Tint, _live ? new Color(1, .85f, .51f) : new Color(.72f, .55f, .34f));
        _bulbs.SetPropertyBlock(_light);
        if (_rearBulbs != null) _rearBulbs.SetPropertyBlock(_light);
        _pendants.localRotation = Quaternion.Euler(_live && !HotelPreferences.ReduceMotion ? 4.3f * Mathf.Sin(_phase * 1.8f) : 0, 0, 0);
    }

    private static void Stem(HotelDetailMesh b, Finish finish, Vector3 a, Vector3 end, float radius)
    {
        var d = end - a;
        b.Turn(finish, a, d.normalized, 6, radius, 0, radius, d.magnitude);
    }

    private static void Festoon(HotelDetailMesh rig, HotelDetailMesh lights, Vector3 start, Vector3 end,
        int intervals, float sag, float r)
    {
        Vector3 last = start;
        for (int i = 1; i <= intervals; i++)
        {
            float t = i / (float)intervals;
            var p = Vector3.Lerp(start, end, t) - Vector3.up * (4 * sag * t * (1 - t));
            Stem(rig, Walnut, last, p, .015f);
            last = p;
            if (i == intervals) continue;
            rig.Box(Brass, p.x, p.y - .045f, p.z, .066f, .105f, .066f);
            lights.Oval(Opal, p.x, p.y - r - .075f, p.z, r * 2, r * 2.21f, r * 2, sides: 8);
        }
    }

    // Flowers are built into the same mesh as the supporting joinery.
    private static void Garland(HotelDetailMesh b, Vector3 centre, float width, int count)
    {
        for (int i = 0; i < count; i++)
        {
            float x = centre.x - width * .5f + i * width / (count - 1);
            float y = centre.y + .051f * Mathf.Sin(i * 1.78f);
            int s = i % 2 == 0 ? 1 : -1;
            b.Oval(s > 0 ? Fern : Laurel, x, y, centre.z, .37f, .2f, .31f, s * 43, sides: 8);
            if (i % 3 == 1) continue;
            var hue = i % 3 == 0 ? Red : Paper;
            b.Oval(hue, x, y + .045f, centre.z - .101f, .206f, .195f, .157f, sides: 8);
            b.Oval(GoldThread, x, y + .071f, centre.z - .182f, .086f, .074f, .052f, sides: 8);
        }
    }

    private static void Tassel(HotelDetailMesh b, float x, Finish colour)
    {
        Vector3 p = new Vector3(x, 0, 0);
        b.Turn(Brass, p, Vector3.up, 8, .042f, -.29f, .015f, 0);
        b.Oval(Brass, x, -.26f, 0, .135f, .155f, .135f, sides: 8);
        b.Turn(colour, p, Vector3.up, 10, .086f, -.57f, .045f, -.347f, .075f, -.308f, .03f, -.28f);
        b.Turn(Brass, p, Vector3.up, 10, .083f, -.535f, .086f, -.505f);
    }

    // Local origin at the centre of the existing tea pavilion (26, 0, 2.83).
    private void Garden(HotelDetailMesh b, HotelDetailMesh bulbs, HotelDetailMesh serving, HotelDetailMesh tassels)
    {
        const float tableX = -.28f, tableZ = -2.8f;
        for (int s = -1; s <= 1; s += 2)
        {
            b.Box(Brass, s * 1.7f, 2.91f, -1.19f, .115f, .85f, .12f);
            b.Oval(Brass, s * 1.7f, 3.37f, -1.19f, .21f, .26f, .21f);
            Tassel(tassels, s * 1.73f, Claret);
            Garland(b, new Vector3(s * 1.54f, 2.83f, -1.27f), 1.03f, 7);
            // The chair centres are reserved for the two actors served outside.
            b.At(tableX + s, 0, tableZ, s * 90);
            for (int x = -1; x <= 1; x += 2)
            for (int z = -1; z <= 1; z += 2)
                b.Box(Walnut, x * .244f, .33f, z * .224f, .067f, .39f, .067f, roll: -x * 6);
            b.Box(Brass, 0, .45f, 0, .628f, .043f, .61f);
            b.Oval(Green, 0, .517f, 0, .688f, .148f, .674f, exponent: .49f, sides: 12);
            for (int k = -1; k <= 1; k += 2) b.Box(Walnut, k * .253f, .812f, .29f, .068f, .76f, .069f);
            b.Oval(Green, 0, 1.042f, .321f, .613f, .332f, .12f, exponent: .56f, sides: 12);
            b.Oval(Brass, 0, 1.045f, .386f, .095f, .1f, .052f, sides: 8);
        }
        b.At(0, 0, 0);
        Festoon(b, bulbs, new Vector3(-1.7f, 3.35f, -1.18f), new Vector3(1.7f, 3.35f, -1.18f), 10, .264f, .073f);
        // A striped silk valance suspended just below the front edge. Leave the top of
        // the pavilion open so that looking down through the slats still reveals tea.
        for (int i = -4; i <= 4; i++)
        {
            float x = i * .413f;
            var colour = i % 2 == 0 ? Green : Ivory;
            b.Box(colour, x, 2.565f, -1.354f, .412f, .235f, .084f);
            b.Oval(colour, x, 2.445f, -1.356f, .411f, .21f, .084f, sides: 8);
            b.Box(Brass, x, 2.642f, -1.397f, .414f, .035f, .026f);
        }

        var p = new Vector3(tableX, 0, tableZ);
        b.Turn(Brass, p, Vector3.up, 14, .36f, .145f, .31f, .215f, .058f, .279f, .057f, .7f, .57f, .792f);
        b.Turn(Ivory, p, Vector3.up, 20, .624f, .57f, .586f, .848f, .55f, .87f, 0, .87f);
        b.Turn(GoldThread, p, Vector3.up, 20, .621f, .613f, .618f, .643f);
        b.Inlay(Green, p.x, .877f, p.z, .32f, 1.072f);
        b.Inlay(GoldThread, p.x - .112f, .883f, p.z, .014f, 1.061f);
        b.Inlay(GoldThread, p.x + .112f, .883f, p.z, .014f, 1.061f);
        b.Turn(Paper, p, Vector3.up, 14, .19f, .886f, .233f, .92f, 0, .92f);
        for (int i = 0; i < 3; i++)
        {
            float a = i * Mathf.PI * 2 / 3;
            PetitFour(serving, p + new Vector3(.122f * Mathf.Cos(a), .922f, .122f * Mathf.Sin(a)), i);
        }
        serving.Turn(Paper, new Vector3(.19f, .733f, -.303f), Vector3.up, 10, .13f, 0, .174f, .025f, 0, .025f);
        PetitFour(serving, new Vector3(.15f, .759f, -.346f), 1);
        PetitFour(serving, new Vector3(.247f, .759f, -.242f), 2);

        // The wheeled patisserie sits east of the server, away from both pairs of seats.
        b.At(2.8f, .126f, -2.68f);
        serving.At(2.8f, .126f, -2.68f);
        for (int s = -1; s <= 1; s += 2)
        {
            for (int k = -1; k <= 1; k += 2)
            {
                var wheel = new Vector3(s * .49f, .168f, k * .521f);
                b.Turn(Walnut, wheel, Vector3.right, 12, 0, -.045f, .167f, -.045f, .167f, .045f, 0, .045f);
                b.Turn(Brass, wheel, Vector3.right, 8, 0, -.058f, .084f, -.058f, .084f, .058f, 0, .058f);
                b.Box(Brass, s * .45f, .714f, k * .589f, .056f, .855f, .056f);
                b.Oval(Brass, s * .45f, 1.14f, k * .589f, .097f, .12f, .097f, sides: 8);
            }
            b.Box(Brass, 0, 1.14f, s * .591f, .925f, .056f, .056f);
            b.Box(Brass, 0, .437f, s * .589f, .91f, .049f, .037f);
            b.Box(Brass, s * .45f, .437f, 0, .037f, .049f, 1.18f);
            b.Oval(Green, 0, .463f, s * .259f, .73f, .191f, .434f, exponent: .41f, sides: 12);
            b.Oval(Ivory, 0, .636f, s * .259f, .73f, .191f, .434f, exponent: .41f, sides: 12);
        }
        b.Box(Walnut, 0, .306f, 0, 1, .115f, 1.32f);
        b.Box(Walnut, 0, .884f, 0, 1.021f, .127f, 1.32f);
        b.Box(Brass, 0, .928f, 0, 1.041f, .041f, 1.34f);
        b.Box(Limestone, 0, .961f, 0, .988f, .027f, 1.29f);

        var stand = new Vector3(0, .976f, .269f);
        b.Turn(Brass, stand, Vector3.up, 10, .17f, 0, .04f, .088f, .018f, .639f);
        b.Loop(Brass, stand + Vector3.up * .69f, .083f, .082f, .02f, steps: 10);
        for (int tier = 0; tier < 2; tier++)
        {
            float r = tier == 0 ? .35f : .267f;
            float h = .107f + .287f * tier;
            b.Turn(Brass, stand, Vector3.up, 16, .037f, h - .045f, r, h - .024f, r, h, 0, h);
            b.Turn(Paper, stand, Vector3.up, 16, r - .02f, h, r - .02f, h + .009f, 0, h + .009f);
            int count = tier == 0 ? Mathf.Clamp(_covers, 2, 7) : Mathf.Clamp(_covers / 2, 2, 4);
            for (int i = 0; i < count; i++)
            {
                float a = i * Mathf.PI * 2 / count;
                PetitFour(serving, stand + new Vector3(r * .59f * Mathf.Cos(a), h + .01f, r * .59f * Mathf.Sin(a)), i + tier);
            }
        }

        var pot = new Vector3(.013f, .975f, -.306f);
        b.Turn(Malachite, pot, Vector3.up, 16, .115f, 0, .213f, .084f, .21f, .21f, .13f, .264f, .131f, .312f);
        b.Turn(Brass, pot, Vector3.up, 16, .15f, .3f, .139f, .33f, .034f, .382f, 0, .382f);
        b.Oval(Brass, .013f, 1.383f, -.306f, .096f, .096f, .096f, sides: 8);
        b.Loop(Brass, pot + new Vector3(.245f, .173f, 0), .109f, .131f, .028f);
        b.Turn(Malachite, pot + new Vector3(-.14f, .09f, 0), new Vector3(-.88f, .49f, 0).normalized,
            10, .084f, 0, .045f, .21f);
        b.Turn(Brass, pot + new Vector3(-.32f, .194f, 0), new Vector3(-.38f, .92f, 0).normalized,
            8, .044f, -.02f, .056f, .086f, 0, .086f);
    }

    private static void PetitFour(HotelDetailMesh b, Vector3 p, int kind)
    {
        Finish jam = kind % 3 == 0 ? Red : kind % 3 == 1 ? Fern : Claret;
        b.Turn(GoldThread, p, Vector3.up, 8, .075f, 0, .083f, .063f);
        b.Turn(Ivory, p, Vector3.up, 8, .083f, .063f, .081f, .092f, 0, .096f);
        b.Oval(jam, p.x, p.y + .112f, p.z, .112f, .073f, .101f, sides: 8);
    }

    // Local origin at the centre of the north salon rug. The bench, keyboard and
    // performers' sight lines stay clear. The low arc follows the existing gold braid.
    private void MusicRoom(HotelDetailMesh b, HotelDetailMesh bulbs, HotelDetailMesh service,
        HotelDetailMesh tassels, HotelDetailMesh back)
    {
        var backBulbs = new HotelDetailMesh();
        for (int s = -1; s <= 1; s += 2)
        {
            // Gathered velvet and a turned post on either side of the hotel lyre.
            float x = s * 3.37f;
            var post = new Vector3(x, 0, 2.56f);
            back.Turn(Brass, post, Vector3.up, 10, .253f, .021f, .238f, .13f, .083f, .253f,
                .073f, 3.312f, .16f, 3.431f, .15f, 3.52f, .066f, 3.57f);
            back.Oval(Brass, x, 3.649f, 2.56f, .214f, .247f, .214f);
            for (int i = 0; i < 6; i++)
            {
                float cx = s * (2.026f + i * .209f);
                back.Oval(i % 2 == 0 ? Claret : Red, cx, 1.766f, 2.73f, .313f, 3.381f, .378f,
                    exponent: .48f, sides: 12);
                back.Box(Brass, cx, .178f, 2.556f, .208f, .059f, .056f);
            }
            back.Box(GoldThread, s * 2.544f, 1.337f, 2.508f, 1.307f, .109f, .106f);
            back.Box(Brass, s * 2.568f, 3.474f, 2.704f, 1.677f, .153f, .337f);
            Tassel(tassels, s * 1.792f, GoldThread);
            Stem(back, Brass, new Vector3(s * 1.792f, 2.262f, 2.68f), new Vector3(s * 1.92f, 2.58f, 2.69f), .026f);

            // Low urns mark the outer edge without occluding either of the standing pairs.
            var vase = new Vector3(s * 2.82f, 0, .872f);
            b.Turn(Brass, vase, Vector3.up, 12, .308f, .021f, .266f, .159f, .16f, .19f, .092f, .702f,
                .389f, .853f, .392f, .945f, .25f, .992f);
            b.Turn(Malachite, vase, Vector3.up, 12, .301f, .916f, .382f, 1.224f, 0, 1.224f);
            Garland(b, vase + new Vector3(0, 1.27f, -.051f), .831f, 6);
            Garland(b, vase + new Vector3(0, 1.391f, .087f), .521f, 4);

            // Programs and refreshments at the original side tables. Avoid their
            // standing lamp, existing cup and little red guidebook.
            var table = new Vector3(s * 5.8f, .73f, -.05f);
            b.Box(Ivory, table.x + .278f, table.y + .014f, table.z - .286f, .38f, .025f, .264f, -17);
            b.Box(Claret, table.x + .278f, table.y + .032f, table.z - .286f, .275f, .019f, .187f, -17);
            b.Inlay(GoldThread, table.x + .278f, table.y + .046f, table.z - .286f, .093f, .093f, 28);
            for (int i = 0; i < Mathf.Clamp((_covers + (s > 0 ? 1 : 0)) / 2, 1, 4); i++)
            {
                float a = i * .595f;
                var p = table + new Vector3(-.496f * Mathf.Cos(a), 0, .482f * Mathf.Sin(a));
                service.Turn(Brass, p, Vector3.up, 8, .082f, 0, .081f, .02f, .019f, .05f,
                    .014f, .158f, .103f, .247f, .102f, .314f, 0, .314f);
                service.Turn(Claret, p, Vector3.up, 8, .089f, .315f, 0, .315f);
            }
        }

        // Fan-headed screen, gilt sunburst and sculpted lyre, all clear of the keyboard.
        back.Box(Malachite, 0, 1.044f, 2.834f, 4.032f, 2.008f, .148f);
        var centre = new Vector3(0, 1.972f, 2.702f);
        for (int i = 0; i < 16; i++)
        {
            float t = i * Mathf.PI / 16;
            float u = (i + 1) * Mathf.PI / 16;
            Vector3 a = centre + new Vector3(2.01f * Mathf.Cos(t), 1.61f * Mathf.Sin(t), 0);
            Vector3 c = centre + new Vector3(2.01f * Mathf.Cos(u), 1.61f * Mathf.Sin(u), 0);
            back.Face(i % 2 == 0 ? Malachite : Green, centre, c, a);
            if (i % 2 == 0) Stem(back, Brass, centre - Vector3.forward * .027f, a - Vector3.forward * .027f, .025f);
        }
        back.Loop(Brass, centre, 2.012f, 1.61f, .064f, arch: true, steps: 26);
        var lyre = new Vector3(0, 2.104f, 2.57f);
        back.Turn(Claret, lyre, Vector3.back, 24, 1.011f, -.062f, 1.011f, .042f, 0, .042f);
        back.Loop(Brass, lyre - Vector3.forward * .049f, 1, 1, .053f, steps: 24);
        back.Box(Brass, 0, 1.471f, 2.451f, .718f, .113f, .093f);
        back.Box(Brass, 0, 2.525f, 2.451f, .834f, .08f, .091f);
        for (int side = -1; side <= 1; side += 2)
        {
            Vector3 v = new Vector3(side * .22f, 1.491f, 2.454f);
            for (int i = 1; i <= 10; i++)
            {
                float t = i / 10f;
                float radius = .22f + .219f * t + .245f * Mathf.Sin(1.47f * Mathf.PI * t) + .197f * t * t;
                var p = new Vector3(side * radius, 1.49f + t * 1.165f, 2.454f);
                Stem(back, GoldThread, v, p, .049f);
                v = p;
            }
            back.Oval(Brass, v.x, v.y, v.z, .188f, .179f, .131f);
        }
        for (int i = -2; i <= 2; i++) back.Box(GoldThread, i * .093f, 1.998f, 2.455f, .018f, .983f, .022f);

        Festoon(back, backBulbs, new Vector3(-3.36f, 3.52f, 2.442f), new Vector3(0, 3.61f, 2.442f), 10, .313f, .069f);
        Festoon(back, backBulbs, new Vector3(0, 3.61f, 2.442f), new Vector3(3.36f, 3.52f, 2.442f), 10, .313f, .069f);
        _rearBulbs = Batch("LyreBulbs", backBulbs, new Vector3(0, 0, 16.25f));

        // Warm cups of candlelight behind the piano. Each candle is three profiles,
        // yet all the flames share just one draw with their live emission.
        for (int i = 0; i < 15; i++)
        {
            float t = .075f * Mathf.PI + i * .85f * Mathf.PI / 14;
            var p = new Vector3(2.544f * Mathf.Cos(t), .061f, 2.246f * Mathf.Sin(t));
            float h = .205f + (i % 3) * .096f;
            b.Turn(Brass, p, Vector3.up, 10, .138f, 0, .129f, .047f, .092f, .086f, .09f, h);
            b.Turn(Ivory, p, Vector3.up, 10, .097f, h - .065f, .098f, h + .063f, 0, h + .063f);
            bulbs.Oval(Opal, p.x, p.y + h + .132f, p.z, .114f, .209f, .114f, sides: 8);
        }
    }
}
