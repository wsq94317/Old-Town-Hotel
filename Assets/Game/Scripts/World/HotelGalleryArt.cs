using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static HotelDetailMesh.Finish;
using Finish = HotelDetailMesh.Finish;

/// <summary>
/// Permanent decorative joinery for the courtyard plan. Each floor owns a switchable
/// root, but the light wells belong to the shared garden. No lights, colliders or probes.
/// </summary>
[DisallowMultipleComponent]
public sealed partial class HotelGalleryArt : MonoBehaviour
{
    private const string Gallery = "HotelGallery";
    private readonly List<GameObject> _roots = new List<GameObject>();
    private readonly List<Mesh> _meshes = new List<Mesh>();
    private readonly Dictionary<string, (Mesh mesh, Material[] surfaces)> _repeat =
        new Dictionary<string, (Mesh, Material[])>();
    private static HotelGalleryArt _hotel;

    public static void Install()
    {
        var world = GameObject.Find("World");
        if (world == null || (!HotelFloorPlan.Compact && world.transform.Find("Floor1/CourtyardLayout_v1") == null) ||
            world.TryGetComponent<HotelGalleryArt>(out _)) return;
        world.AddComponent<HotelGalleryArt>();
    }

    private void Awake()
    {
        _hotel = this;
        if (HotelFloorPlan.Compact) { Inn(); return; }
        var garden = Root("CourtyardGround");
        if (garden != null)
        {
            Gardens(garden);
            Batch(garden, "ReadingGarden", ReadingGarden, shadows:true);
            Batch(garden, "TeaTerrace", TeaTerrace, shadows:true);
            Batch(garden, "OldTownPromenade", Town);
            Batch(garden, "MarketSquare", MarketSquare);
            OpenStreet(garden);
        }
        for (int level = 1; level <= 3; level++)
        {
            var floor = Root("Floor" + level);
            if (floor == null) continue;
            Batch(floor, "GalleryTrim", Envelope, reuse: true);
            Batch(floor, "Marquetry", InlaidAisles, reuse: true);
            if (level == 1)
            {
                Lobby(floor);
                PublicRooms(floor);
            }
            else GuestHall(floor, level);
        }
    }

    private Transform Root(string path)
    {
        var host = transform.Find(path);
        if (host == null) return null;
        var root = Child(host, Gallery);
        _roots.Add(root.gameObject);
        return root;
    }

    private static Transform Child(Transform parent, string name)
    {
        var node = new GameObject(name) { layer = 2 };
        node.transform.SetParent(parent, false);
        return node.transform;
    }

    // Identical rooms, garden paths and repeated architectural sections share vertex
    // buffers and materials. Never cache scene object references across slot reloads.
    private MeshRenderer Batch(Transform parent, string name, Action<HotelDetailMesh> draw,
        float x = 0, float z = 0, float yaw = 0, bool reuse = false, bool shadows = false)
    {
        var node = Child(parent, name);
        node.localPosition = new Vector3(x, 0, z);
        node.localRotation = Quaternion.Euler(0, yaw, 0);
        var go = node.gameObject;
        if (reuse && _repeat.TryGetValue(name, out var source))
        {
            go.AddComponent<MeshFilter>().sharedMesh = source.mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = source.surfaces;
            renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            return renderer;
        }
        var b = new HotelDetailMesh();
        draw(b);
        var mesh = b.Build(go, shadows);
        _meshes.Add(mesh);
        var result = go.GetComponent<MeshRenderer>();
        if (reuse) _repeat.Add(name, (mesh, result.sharedMaterials));
        return result;
    }

    internal static Transform ServiceLetter(Transform parent) =>
        ReusableScene(parent, "LetterWithSeal", b =>
        {
            b.Box(Green,0,0,0,.86f,.616f,.09f,bevel:true);
            b.Box(Brass,0,0,-.046f,.792f,.541f,.052f,bevel:true);
            b.Box(Paper,0,0,-.076f,.735f,.489f,.042f,bevel:true);
            for (int side=-1; side<=1; side+=2)
            {
                b.Box(Oak,.18f*side,.103f,-.103f,.424f,.037f,.014f,roll:32*side);
                b.Box(Brass,.217f*side,-.127f,-.103f,.304f,.021f,.015f,roll:-33*side);
            }
            b.Oval(Claret,0,-.036f,-.125f,.192f,.201f,.074f,sides:12);
            b.Oval(Red,0,-.036f,-.147f,.166f,.167f,.056f,sides:12);
            b.Box(Brass,0,-.032f,-.179f,.058f,.058f,.012f,roll:45);
            b.Box(Green,0,-.293f,.02f,.205f,.205f,.046f,roll:45);
        });

    internal static MeshRenderer SignBand(Transform sign)
    {
        if (_hotel == null) return null;
        var band = _hotel.Batch(sign, "InlaidSign", b =>
        {
            b.Inlay(GoldThread, 0, -.006f, 0, 1, 1);
            b.Inlay(Malachite, 0, 0, 0, .976f, .928f);
        }, reuse: true);
        band.transform.localRotation = Quaternion.Euler(-90, 0, 0);
        return band;
    }

    private void OnEnable() => Show(true);
    private void OnDisable() => Show(false);
    private void Show(bool visible)
    {
        foreach (var root in _roots)
            if (root != null && root.activeSelf != visible) root.SetActive(visible);
    }

    private void OnDestroy()
    {
        if (_hotel == this) _hotel = null;
        foreach (var root in _roots) if (root != null) Destroy(root);
        foreach (var mesh in _meshes) if (mesh != null) Destroy(mesh);
    }

    // A quiet model-town base below all five floors. The near pavement stops short of
    // the cutaway and the tree-lined avenue frames the hotel in a top-down overview.
    private static void Town(HotelDetailMesh b)
    {
        b.Inlay(Laurel, 0, -1.15f, 0, 400, 400);
        b.Inlay(Malachite, 0, -1.1f, 0, 122, 74);
        b.Inlay(Stone, 0, -1.05f, 0, 104, 58);
        b.Inlay(Travertine, 0, -.98f, 0, 96, 50);
        for (int s = -1; s <= 1; s += 2)
        {
            for (int i = -9; i <= 9; i++)
            {
                if (i == 0 && s == -1) continue;
                StreetTree(b, i * 5, 23 * s, i * s);
            }
            for (int i = -3; i <= 3; i++) StreetTree(b, 46 * s, 5 * i, i * s);
            for (int i = -12; i <= 12; i++)
            {
                b.Inlay(Travertine, i * 4, -.987f, s * 27, 1.83f, .092f);
                b.Inlay(Laurel, i * 4, -.965f, s * 23, .06f, 4);
            }
            for (int i = -6; i <= 6; i++) b.Inlay(Travertine, s * 50, -.987f, i * 4, .092f, 1.83f);
        }
        for (int i = -3; i <= 3; i++) b.Inlay(Limestone, i * .61f, -.951f, -27, .37f, 3.17f);
        // Splay the inner kerbs so the linen van clears each corner.
        for (int u = -1; u <= 1; u += 2)
        for (int v = -1; v <= 1; v += 2)
        {
            var corner = new Vector3(u*48,-.954f,v*25);
            var a = corner - u*Vector3.right*1.94f;
            var c = corner - v*Vector3.forward*1.94f;
            if (u == v) b.Face(Stone,corner,c,a);
            else b.Face(Stone,corner,a,c);
        }
        for (int i = 0; i < 5; i++) b.Box(Travertine, 0, -.12f - i * .2f, -20.51f - i * .41f, 4.52f, .24f, .41f);
    }

    // The town beyond the avenue is a single, non-interactive backdrop.
    // Low eaves keep every hotel room visible at the minimum camera pitch.
    private static void MarketSquare(HotelDetailMesh b)
    {
        for (int side = 0; side < 4; side++)
        {
            bool longStreet = side % 2 == 0;
            float edge = longStreet ? 32 : 55;
            int end = longStreet ? 6 : 3;
            float yaw = 90 * side;
            var basis = Quaternion.Euler(0, yaw, 0);
            for (int i = -end; i <= end; i++)
            {
                var centre = basis * new Vector3(i * 8, -1.04f, edge);
                b.At(centre.x, centre.y, centre.z, yaw);
                b.Box(Travertine, 0, 0, .95f, 8, .16f, 7.9f);
                b.Box(Limestone, 0, .095f, -2.86f, 7.93f, .03f, .25f);
                for (int joint = -2; joint < 2; joint++)
                    b.Inlay(Stone, 2 * joint, .083f, -1.37f, .03f, 2.71f);
                int style = i + 6 + side * 3;
                if ((i + side * 2) % 5 == 3 || i == -3 && side == 0)
                {
                    b.Box(Malachite, 0, .26f, 1.95f, 6.6f, .41f, 3.31f);
                    for (int p = -1; p <= 1; p++)
                    {
                        b.Box(Walnut, p * 2.2f, 1, 1.95f, .21f, 1.24f, .21f);
                        b.Oval(Fern, p * 2.2f, 2.2f, 1.95f, 2.14f, p == 0 ? 3.6f : 2.68f, 2, sides: 8);
                    }
                    continue;
                }
                Shop(b, style);
            }
        }
    }

    private static void Shop(HotelDetailMesh b, int style)
    {
        float h = 2.85f + .24f * (style % 3);
        var accent = style % 3 == 0 ? Red : style % 3 == 1 ? Malachite : Oak;
        var roof = style % 2 == 0 ? Red : Stone;
        b.Box(style % 3 == 0 ? Travertine : Limestone, 0, h * .5f, 2.4f, 7.91f, h, 4.8f);
        b.Box(Walnut, 0, h, 2.4f, 7.99f, .18f, 5.24f);
        // Two roof slopes and closed gable ends.
        for (int s = -1; s <= 1; s += 2)
        {
            b.Box(roof, 0, h + .5f, 2.4f + s * 1.32f, 2.85f, .14f, 7.97f, 90, s * 19);
            b.Face(roof, new Vector3(s * 3.94f,h,2.4f - s * 2.61f),
                new Vector3(s * 3.94f,h + .95f,2.4f), new Vector3(s * 3.94f,h,2.4f + s * 2.61f));
            b.Box(Walnut, 2.23f * s, 1.28f, -.05f, 2.34f, 1.89f, .15f);
            b.Box(Sky, 2.23f * s, 1.31f, -.14f, 2.09f, 1.62f, .06f);
            b.Box(Walnut, 2.23f * s, 1.31f, -.19f, .09f, 1.62f, .05f);
            b.Box(accent, 2.23f * s, .49f, -.26f, 2.49f, .27f, .47f);
            for (int j = -1; j <= 1; j++)
                b.Oval(Fern, 2.23f * s + j * .72f, .77f, -.31f, .87f, .51f, .49f, sides: 6);
        }
        b.Box(roof, 0, h + 1.017f, 2.4f, 7.99f, .13f, .26f);
        float x = style % 2 == 0 ? -2.55f : 2.55f;
        b.Box(Travertine, x, h + .91f, 3.32f, .51f, 1.32f, .52f);
        b.Box(Walnut, x, h + 1.61f, 3.32f, .64f, .16f, .64f);
        b.Box(accent, 0, 1.14f, -.08f, 1.39f, 2.19f, .21f);
        b.Box(Sky, 0, 1.55f, -.2f, 1.01f, 1.04f, .065f);
        b.Inlay(accent, 0, .09f, -.57f, 1.67f, .76f);
        for (int j = -4; j <= 4; j++)
        {
            var stripe = j % 2 == 0 ? accent : Limestone;
            b.Box(stripe, j * .79f, 2.35f, -.58f, 1.26f, .095f, .79f, 90, -16);
            b.Box(stripe, j * .79f, 2.075f, -1.176f, .79f, .21f, .072f);
        }
    }

    private static void StreetTree(HotelDetailMesh b, float x, float z, int index)
    {
        b.Box(Malachite, x, -.82f, z, 2.41f, .39f, 2.41f);
        if (index % 4 == 0)
        {
            b.Oval(Fern, x, -.36f, z, 2.36f, .97f, 2.36f, exponent: .56f);
            b.Turn(Walnut, new Vector3(x, 0, z), Vector3.up, 8, .24f, -.12f, .1f, .51f, .062f, 1.32f, .29f, 1.46f);
            b.Oval(Travertine, x, 1.75f, z, .54f, .83f, .54f, exponent: .6f);
            b.Turn(Malachite, new Vector3(x, 0, z), Vector3.up, 8, .42f, 2.08f, .08f, 2.33f, 0, 2.42f);
            return;
        }
        b.Box(Walnut, x, -.12f, z, .22f, 1.2f, .22f);
        var r = index % 2 == 0 ? 1.15f : .92f;
        b.Oval(Laurel, x, .62f, z, 3.23f * r, 2.44f, 3.21f * r, sides: 8);
        b.Oval(Fern, x - .29f, 1.09f, z + .28f, 2.82f * r, 1.95f, 2.57f * r, sides: 8);
        b.Oval(index % 3 == 0 ? Lime : Fern, x + .62f, 1.22f, z - .49f, 1.83f, 1.62f, 1.93f, sides: 8);
    }

    private static void Envelope(HotelDetailMesh b)
    {
        for (int s = -1; s <= 1; s += 2)
        {
            // A stepped model plinth remains visible on the cut side of the building.
            b.Box(Walnut, 0, -.14f, s * 20.14f, 86.6f, .38f, .32f);
            b.Box(Brass, 0, .058f, s * 20.17f, 86.6f, .03f, .09f);
            b.Box(Walnut, s * 43.14f, -.14f, 0, .32f, .38f, 40);
            b.Box(Brass, s * 43.17f, .058f, 0, .09f, .03f, 40);
            for (int i = -1; i <= 1; i += 2)
            {
                float x = i * 9.4f, z = s * 11;
                b.Box(Malachite, x, .52f, z, .56f, .58f, .56f);
                b.Box(Brass, x, .83f, z, .61f, .08f, .61f);
                b.Box(Brass, x, 2.76f, z, .53f, .09f, .53f);
                b.Box(Malachite, x, 2.96f, z, .7f, .31f, .7f);
                b.Box(Brass, x, 3.13f, z, .8f, .055f, .8f);
            }
            // Shadow line on either side of the open air wells.
            b.Box(Walnut, s * 22.5f, -.1f, 5.48f, 25, .24f, .13f);
            b.Box(Walnut, s * 22.5f, -.1f, -5.48f, 25, .24f, .13f);
            for (int i = -4; i <= 4; i++)
            {
                b.Box(Walnut, s * 10, .57f, i * 1.3f, .19f, 1.08f, .14f);
                b.Box(Walnut, s * 35, .57f, i * 1.3f, .19f, 1.08f, .14f);
            }
        }
    }

    private static void InlaidAisles(HotelDetailMesh b)
    {
        for (int s = -1; s <= 1; s += 2)
        {
            for (int d = -1; d <= 1; d += 2)
            {
                float z = d * HotelFloorPlan.WingCorridorZ;
                for (int edge = -1; edge <= 1; edge += 2)
                {
                    b.Inlay(GoldThread, s * 25, .076f, z + edge * .84f, 31.7f, .045f);
                    b.Inlay(GoldThread, s * 25, .076f, z + edge * .72f, 31.7f, .023f);
                }
                for (int i = 0; i < 6; i++)
                {
                    float x = s * (12.5f + 5 * i);
                    b.Inlay(GoldThread, x, .075f, z, .44f, .44f, 45);
                    for (int k = -1; k <= 1; k += 2)
                        b.Inlay(GoldThread, x + k * .53f, .075f, z, .18f, .18f, 45);
                }
                b.Inlay(GoldThread, s * 41 + d * .84f, .073f, 0, .06f, 26.5f);
            }
            for (int i = -3; i <= 3; i++)
                b.Inlay(GoldThread, s * 41, .073f, 3 * i, .42f, .42f, 45);
        }
    }

    private static void Tiles(HotelDetailMesh b, int firstRow, int endRow)
    {
        for (int x = -10; x < 10; x++)
        for (int z = firstRow; z < endRow; z++)
        {
            b.Inlay(((x + z) & 1) == 0 ? Limestone : Travertine, x + .5f, .012f, z + .5f, .99f, .99f);
            if (x > -10 && z > firstRow) b.Inlay(Stone, x, .016f, z, .13f, .13f, 45);
        }
        for (int side = -1; side <= 1; side += 2)
        {
            float length = endRow - firstRow, centre = (firstRow + endRow) * .5f;
            b.Inlay(Malachite, side * 9.75f, .02f, centre, .13f, length);
            b.Inlay(Malachite, 0, .02f, centre + side * (length * .5f - .27f), 19.36f, .13f);
        }
    }

    private static void Carpet(HotelDetailMesh b, Finish finish, float x, float z, float w, float d)
    {
        b.Inlay(finish, x, .039f, z, w, d);
        for (int side = -1; side <= 1; side += 2)
        {
            b.Inlay(GoldThread, x + side * (w / 2 - .16f), .047f, z, .05f, d - .28f);
            b.Inlay(GoldThread, x, .047f, z + side * (d / 2 - .16f), w - .38f, .05f);
            for (int i = -1; i <= 1; i += 2)
                b.Inlay(GoldThread, x + side * (w / 2 - .42f), .048f, z + i * (d / 2 - .42f), .22f, .22f, 45);
        }
    }

    private static void Lamp(HotelDetailMesh b, float x, float z, float h = 1.75f)
    {
        var p = new Vector3(x, 0, z);
        b.Turn(Brass, p, Vector3.up, 10, .3f, .035f, .29f, .12f, .07f, .22f, .045f, h, .17f, h + .1f);
        b.Turn(Opal, p, Vector3.up, 12, .4f, h, .26f, h + .42f, 0, h + .42f);
        b.Turn(Brass, p, Vector3.up, 12, .41f, h - .03f, .41f, h + .025f, .35f, h + .025f);
        b.Oval(Brass, x, h + .45f, z, .12f, .15f, .12f);
    }

    private static void Banquette(HotelDetailMesh b, float x, float z, float yaw, Finish fabric)
    {
        b.At(x, 0, z, yaw);
        b.Box(Walnut, 0, .26f, 0, 2.53f, .27f, .92f);
        b.Box(Brass, 0, .38f, 0, 2.56f, .04f, .94f);
        b.Oval(fabric, 0, .85f, .39f, 2.62f, .98f, .36f, exponent: .56f, sides: 16);
        for (int i = -1; i <= 1; i++)
        {
            b.Oval(fabric, i * .73f, .51f, -.07f, .76f, .31f, .92f, exponent: .49f, sides: 12);
            b.Oval(GoldThread, i * .68f, .98f, .206f, .077f, .077f, .053f);
        }
        for (int s = -1; s <= 1; s += 2)
        {
            b.Oval(fabric, s * 1.22f, .7f, -.03f, .39f, .69f, 1.13f, exponent: .65f, sides: 12);
            b.Oval(s > 0 ? GoldThread : Ivory, s * .85f, .91f, .06f, .45f, .51f, .25f, -s * 14, 12, .54f, 12);
            for (int d = -1; d <= 1; d += 2)
                b.Box(Brass, s * 1.07f, .12f, d * .34f, .13f, .22f, .13f);
        }
        b.At(0, 0, 0);
    }

    private static void Citrus(HotelDetailMesh b, float x, float z, float h)
    {
        var p = new Vector3(x, 0, z);
        b.Turn(Clay, p, Vector3.up, 12, .31f, .025f, .47f, .65f, .5f, .65f, .5f, .78f, 0, .78f);
        b.Turn(Brass, p, Vector3.up, 12, .48f, .58f, .5f, .63f);
        b.Turn(Walnut, p, Vector3.up, 8, .09f, .73f, .05f, h);
        b.Oval(Laurel, x, h, z, 1.53f, 1.33f, 1.46f, sides: 12);
        b.Oval(Fern, x - .23f, h + .3f, z, 1.12f, 1.05f, 1.29f);
        b.Oval(Fern, x + .39f, h + .12f, z - .17f, 1, .94f, 1.23f);
        for (int i = 0; i < 8; i++)
        {
            float a = i * 2.4f, r = .76f - i * .035f;
            b.Oval(GoldThread, x + r * Mathf.Cos(a), h + (i - 1) * .12f, z + r * Mathf.Sin(a), .19f, .21f, .19f, sides: 8);
        }
    }
}
