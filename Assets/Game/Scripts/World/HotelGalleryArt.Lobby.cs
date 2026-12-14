using UnityEngine;
using static HotelDetailMesh.Finish;

public sealed partial class HotelGalleryArt
{
    private void Lobby(Transform root)
    {
        // The original perimeter and these window banks follow the same camera cutaway:
        // HotelAdaptiveCutaway recognises the four Wall_* renderer names.
        Batch(root, "Wall_N", b =>
        {
            for (int i = 0; i < 26; i++) Fanlight(b, (i - 12.5f) * 3.2f, 19.62f, 0);
        });
        Batch(root, "Wall_S", b =>
        {
            for (int side = -1; side <= 1; side += 2)
            for (int i = 0; i < 12; i++)
                Fanlight(b, side * (3.73f + i * 3.2f), -19.62f, 180);
        });
        Batch(root, "SalonFloor", b =>
        {
            Tiles(b, 6, 20);
            Tiles(b, -20, -6);
            for (int side = -1; side <= 1; side += 2)
            {
                b.Inlay(GoldThread, 0, .062f, 12 + side * .8f, 18.14f, .085f);
                b.Inlay(GoldThread, side * 1.4f, .071f, -12.5f, .066f, 13.82f);
                for (int i = 0; i < 12; i++)
                    b.Inlay(GoldThread, side * 1.06f, .073f, -7 - i, .18f, .18f, 45);
            }
            for (int i = -4; i <= 4; i++)
                b.Inlay(Travertine, i * 2, .06f, 12, .41f, .41f, 45);
            // Four banquet bays frame a central music rug. The 2 m aisle stays clear.
            Roundel(b, 0, 16.25f, 2.78f, Claret);
            Roundel(b, 0, 8.25f, 2.1f, Malachite);
            for (int side = -1; side <= 1; side += 2)
            {
                Carpet(b, Green, side * 6.25f, 16.4f, 4.52f, 4.81f);
                Carpet(b, Claret, side * 5.88f, -15.7f, 4.92f, 4.88f);
                Carpet(b, Green, side * 5.88f, -8.52f, 4.92f, 3.96f);
            }
        });
        Batch(root, "MusicRoom", b =>
        {
            for (int side = -1; side <= 1; side += 2)
            {
                Citrus(b, side * 8.86f, 18.45f, 1.94f);
                Banquette(b, side * 7.6f, 16.37f, side * 90, Red);
                Banquette(b, side * 5.7f, 18.05f, 0, Red);
                Lamp(b, side * 7.84f, 18.36f);
                TeaTable(b, side * 5.8f, 16.2f);
                Banquette(b, side * 3.14f, 6.72f, 180, Green);
                Lamp(b, side * 4.96f, 6.89f, 1.42f);
            }
            // A bouquet on a pedestal is visible above the rear of the concierge wall.
            var stem = new Vector3(0, 0, 8.23f);
            b.Turn(Walnut, stem, Vector3.up, 18, .64f, .06f, .6f, .2f, .35f, .31f, .2f, .69f, .56f, .87f);
            b.Turn(Brass, stem, Vector3.up, 20, .93f, .87f, .98f, .93f, .93f, .97f);
            b.Turn(Limestone, stem, Vector3.up, 20, .93f, .97f, 0, .97f);
            Bouquet(b, stem + Vector3.up * .97f, 1);
        }, shadows: true);
        Batch(root, "SalonGrand", GrandPiano, .1f, 16.47f, -27, shadows: true);
        Batch(root, "ArrivalLounge", b =>
        {
            for (int side = -1; side <= 1; side += 2)
            {
                Banquette(b, side * 6.86f, -8.54f, side * 90, Red);
                TeaTable(b, side * 5.16f, -8.54f);
                Lamp(b, side * 7.03f, -10.18f);
                Banquette(b, side * 7.43f, -15.55f, side * 90, Green);
                Banquette(b, side * 5.47f, -17.43f, 180, Green);
                Lamp(b, side * 7.46f, -17.38f);
                TeaTable(b, side * 5.66f, -15.54f);
                Citrus(b, side * 8.91f, -17.79f, 1.68f);
                Citrus(b, side * 8.21f, -13.42f, 1.57f);
            }
        }, shadows: true);
    }

    private static void Fanlight(HotelDetailMesh b, float x, float z, float yaw)
    {
        b.At(x, 0, z, yaw);
        b.Box(Malachite, 0, 1.79f, .08f, 3.2f, 3.58f, .22f);
        b.Box(Walnut, 0, .43f, -.11f, 3.2f, .86f, .19f);
        b.Box(Oak, 0, .46f, -.22f, 2.51f, .53f, .07f);
        b.Box(Travertine, 0, .87f, -.23f, 3.13f, .11f, .37f);
        b.Box(Brass, 0, 3.39f, -.18f, 3.2f, .064f, .28f);
        b.Box(Walnut, 0, 3.55f, -.12f, 3.2f, .2f, .56f);
        // Arched daylight transom, fan ribs and leaded lower lights.
        b.Box(Sky, 0, 1.69f, -.09f, 2.49f, 1.58f, .056f);
        b.Oval(Sky, 0, 2.45f, -.086f, 2.5f, 1.65f, .081f, sides: 12);
        b.Loop(Brass, new Vector3(0, 2.45f, -.165f), 1.26f, .84f, .054f, arch: true);
        b.Box(Malachite, 0, 2.46f, -.152f, 2.52f, .078f, .08f);
        for (int k = -1; k <= 1; k++)
        {
            b.Box(Malachite, k * .62f, 1.7f, -.143f, .036f, 1.53f, .062f);
            float dx = k * .82f, dy = k == 0 ? .81f : .6f;
            b.Box(Brass, dx * .5f, 2.46f + dy * .5f, -.162f, .035f,
                Mathf.Sqrt(dx * dx + dy * dy), .044f, roll: -Mathf.Atan2(dx, dy) * Mathf.Rad2Deg);
        }
        b.Box(Brass, -1.26f, 1.68f, -.167f, .064f, 1.6f, .09f);
        b.Box(Brass, 1.26f, 1.68f, -.167f, .064f, 1.6f, .09f);
        b.Box(Travertine, -1.59f, 1.72f, -.14f, .29f, 3.45f, .37f);
        b.Box(Walnut, -1.59f, .45f, -.25f, .41f, .9f, .42f);
        b.Box(Brass, -1.59f, 2.16f, -.37f, .145f, .81f, .16f);
        b.Oval(Opal, -1.59f, 2.21f, -.5f, .29f, .44f, .29f);
        b.At(0, 0, 0);
    }

    private static void Roundel(HotelDetailMesh b, float x, float z, float r, HotelDetailMesh.Finish colour)
    {
        var p = new Vector3(x, .049f, z);
        b.Turn(colour, p, Vector3.up, 36, r, -.015f, r, 0, 0, 0);
        b.Turn(GoldThread, p, Vector3.up, 36, r - .09f, .006f, r - .16f, .006f);
        b.Turn(GoldThread, p, Vector3.up, 36, r - .54f, .006f, r - .59f, .006f);
        for (int i = 0; i < 20; i++)
        {
            float t = Mathf.PI * .1f * i;
            b.Inlay(GoldThread, x + Mathf.Sin(t) * (r - .35f), .056f, z + Mathf.Cos(t) * (r - .35f),
                .16f, .16f, 45 + 18 * i);
        }
    }

    private static void GrandPiano(HotelDetailMesh b)
    {
        // Cross-sections follow the bass spine and curved treble side of the case.
        var outline = new Vector2[] {
            new(-1,-.84f), new(-1,1.11f), new(-.94f,1.34f), new(-.82f,1.5f), new(-.63f,1.6f),
            new(-.31f,1.59f), new(-.1f,1.49f), new(.08f,1.29f), new(.2f,.91f),
            new(.35f,.63f), new(.55f,.48f), new(.83f,.37f), new(1,.14f), new(1,-.84f)
        };
        for (int i = 1; i < outline.Length; i++)
        {
            Vector2 p = outline[i - 1], q = outline[i], mid = (p + q) * .5f;
            float length = (p - q).magnitude, angle = Mathf.Atan2(q.x - p.x, q.y - p.y) * Mathf.Rad2Deg;
            b.Box(Ink, mid.x, 1.01f, mid.y, .119f, .55f, length + .037f, angle);
            b.Box(Brass, mid.x, 1.232f, mid.y, .128f, .026f, length + .03f, angle);
        }
        var pivot = new Vector3(-.64f, 1.153f, -.68f);
        for (int i = 0; i < outline.Length; i++)
        {
            Vector2 p = outline[i], q = outline[(i + 1) % outline.Length];
            b.Face(Oak, pivot, new Vector3(p.x, pivot.y, p.y), new Vector3(q.x, pivot.y, q.y));
        }
        for (int i = 0; i < 22; i++)
        {
            float x = -.86f + .08f * i;
            float len = 1.14f - .54f * (float)System.Math.Tanh((x - .12f) * 4);
            b.Box(Brass, x, 1.17f, len * .5f - .25f, .016f, .023f, len);
        }
        b.Box(Ink, 0, .78f, -.97f, 2.09f, .14f, .64f);
        b.Box(Ink, 0, .985f, -.745f, 1.98f, .41f, .22f);
        b.Box(Ink, 0, 1.211f, -.57f, 2, .13f, .55f);
        b.Box(Brass, 0, 1.03f, -.86f, .42f, .07f, .026f);
        for (int i = 0; i < 35; i++)
        {
            float x = (i - 17) * .052f;
            b.Box(Paper, x, .89f, -1.073f, .05f, .076f, .39f);
            if (i % 7 != 2 && i % 7 != 6) b.Box(Ink, x + .026f, .958f, -.99f, .03f, .067f, .24f);
        }
        for (int s = -1; s <= 1; s += 2)
        {
            b.Box(Ink, s * .974f, .925f, -1.035f, .13f, .21f, .49f);
            b.Box(Paper, s * .171f, 1.407f, -.53f, .35f, .3f, .039f, s * 12);
            for (int k = -1; k <= 1; k++)
                b.Box(Ink, s * .171f, 1.41f + .043f * k, -.553f, .22f, .012f, .02f, s * 12);
            for (int i = -1; i <= 1; i += 2)
                b.Box(Walnut, s * .33f, .285f, -1.77f + i * .17f, .06f, .5f, .055f);
        }
        b.Oval(Ink, 0, .559f, -1.77f, .91f, .18f, .54f, exponent: .47f, sides: 12);
        foreach (var p in new[] { new Vector3(-.85f, 0, -.71f), new Vector3(.85f, 0, -.71f), new Vector3(-.59f, 0, 1.28f) })
        {
            b.Turn(Brass, p, Vector3.up, 8, .08f, .047f, .08f, .16f, .053f, .24f);
            b.Turn(Ink, p, Vector3.up, 8, .059f, .17f, .12f, .68f, .155f, .7f, .155f, 1);
        }
    }

    private static void Bouquet(HotelDetailMesh b, Vector3 p, float h)
    {
        b.Turn(Malachite, p, Vector3.up, 12, h * .24f, 0, h * .32f, h * .33f, h * .17f, h * .68f);
        b.Turn(Brass, p, Vector3.up, 12, h * .18f, h * .63f, h * .19f, h * .71f);
        for (int i = 0; i <= 8; i++)
        {
            float r = i == 8 ? 0 : .45f;
            Vector3 t = p + new Vector3(r * Mathf.Cos(i * 2.4f), i == 8 ? 1.54f : 1.2f + .09f * (i % 3), r * Mathf.Sin(i * 2.4f)) * h;
            var stem = p + Vector3.up * (h * .65f);
            b.Turn(Laurel, stem, (t - stem).normalized, 5, .026f * h, 0, .03f * h, (t - stem).magnitude);
            b.Oval(Fern, t.x, t.y - .18f * h, t.z, .55f * h, .2f * h, .34f * h, i * 15, sides: 8);
            b.Oval(i % 3 == 0 ? Ivory : Red, t.x, t.y, t.z, .33f * h, .37f * h, .33f * h, sides: 8);
        }
    }

    private static void TeaTable(HotelDetailMesh b, float x, float z)
    {
        var p = new Vector3(x, 0, z);
        b.Turn(Brass, p, Vector3.up, 14, .42f, .03f, .34f, .14f, .074f, .21f, .07f, .59f, .68f, .68f, .68f, .73f);
        b.Turn(Limestone, p, Vector3.up, 14, .66f, .73f, 0, .73f);
        Tea(b, x - .2f, .73f, z - .21f);
        b.Box(Claret, x + .13f, .755f, z + .13f, .32f, .073f, .43f, -12);
        b.Box(Paper, x + .13f, .8f, z + .13f, .21f, .012f, .15f, -12);
    }

    private static void Tea(HotelDetailMesh b, float x, float y, float z)
    {
        var p = new Vector3(x, y, z);
        b.Turn(Paper, p, Vector3.up, 10, .19f, 0, .19f, .03f, .09f, .031f, .118f, .18f);
        b.Turn(Brass, p, Vector3.up, 10, .12f, .164f, .122f, .19f, .091f, .19f);
        b.Turn(Walnut, p, Vector3.up, 10, .1f, .171f, 0, .171f);
        b.Loop(Paper, p + new Vector3(.137f, .114f, 0), .054f, .049f, .016f, steps: 7);
    }
}
