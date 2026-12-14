using UnityEngine;
using static HotelDetailMesh.Finish;

public sealed partial class HotelGalleryArt
{
    private void PublicRooms(Transform root)
    {
        for (int side = -1; side <= 1; side += 2)
        {
            Batch(root, side < 0 ? "Wall_W" : "Wall_E", b =>
            {
                for (int k = -5; k <= 5; k++) Fanlight(b, k * 3.2f, 0, 0);
            }, side * 42.65f, 0, side * 90);
            Batch(root, "EndGallery", b =>
            {
                for (int i = -1; i <= 1; i += 2)
                {
                    Carpet(b, Malachite, 37.53f, i * 3.1f, 3.65f, 3.5f);
                    Banquette(b, 37.54f, i * 4.13f, i > 0 ? 0 : 180, Green);
                    TeaTable(b, 37.54f, i * 2.54f);
                    Lamp(b, 39.2f, i * 4.1f);
                    Citrus(b, 38.83f, i * 17.14f, 1.87f);
                }
            }, yaw: side > 0 ? 0 : 180, reuse: true);
        }
        Batch(root, "ReadingRoom", b =>
        {
            for (int i = 0; i < 4; i++)
            {
                float x = -34 + i * 6;
                Library(b, x, 6.2f);
                Library(b, x, 18.67f);
                b.Box(Walnut, x, 1, 18.95f, 3, 2, .44f);
                for (int s = -1; s <= 1; s += 2)
                {
                    Carpet(b, Claret, x, 12 + s * 2.71f, 4, 3.21f);
                    Lamp(b, x - 1.63f, 12 + s * 3.28f, 1.35f);
                    b.Box(Green, x, .51f, 12 + s * 1.7f, .51f, .065f, .37f, 14);
                    b.Box(Paper, x, .55f, 12 + s * 1.7f, .45f, .018f, .29f, 14);
                    Tea(b, x + .46f, .48f, 12 + s * 1.7f);
                }
            }
        });
        Batch(root, "BreakfastRoom", b =>
        {
            for (int i = 0; i < 5; i++)
            {
                float x = 15 + i * 5;
                for (int s = -1; s <= 1; s += 2)
                {
                    float z = 12 + s * 3;
                    Carpet(b, Green, x, z, 4.03f, 2.72f);
                    b.Box(Ivory, x, .496f, z, 1.33f, .034f, 1.04f);
                    b.Box(Red, x, .526f, z, .27f, .031f, 1.05f);
                    Tea(b, x + .36f, .52f, z + .19f);
                    Tea(b, x - .39f, .52f, z - .19f);
                }
                if (i == 0 || i == 4) { Citrus(b, x, 18, 1.68f); continue; }
                b.Box(Walnut, x, .57f, 18, 5, 1.14f, 1.16f);
                b.Box(Limestone, x, 1.14f, 18, 5, .15f, 1.22f);
                for (int k = -1; k <= 1; k++)
                {
                    b.Box(Malachite, x + k * 1.59f, .56f, 17.39f, 1.46f, .79f, .08f);
                    b.Box(Brass, x + k * 1.59f, .79f, 17.32f, .29f, .061f, .08f);
                    var p = new Vector3(x + k * 1.19f, 1.21f, 18);
                    b.Turn(Brass, p, Vector3.up, 14, .4f, 0, .43f, .11f, .38f, .34f, .22f, .42f, .067f, .44f, .067f, .53f, 0, .53f);
                }
            }
        });
        Batch(root, "PortersStore", b =>
        {
            for (int i = 0; i < 4; i++)
            {
                float x = -35 + i * 5;
                b.Box(Brass, x, 1.61f, -8, 3.13f, .09f, .74f);
                for (int s = -1; s <= 1; s += 2)
                {
                    b.Box(Walnut, x + s * 1.47f, .85f, -8.31f, .12f, 1.63f, .18f);
                    for (int k = 0; k < 4; k++)
                        b.Box(k % 2 == 0 ? Ivory : Green, x + s * 1.07f, .22f + k * .34f, -8.53f, .58f, .29f, .59f);
                }
            }
            // Stay along the back wall; leave the office, break room and warehouse usable.
            for (int x = -35; x <= -15; x += 5)
            {
                b.Box(Oak, x, .74f, -18.49f, 3.76f, 1.43f, .7f);
                b.Box(Walnut, x, 1.48f, -18.49f, 3.96f, .12f, .83f);
                for (int i = -2; i <= 2; i++)
                {
                    b.Box(Green, x + i * .73f, .76f, -18.1f, .62f, 1.26f, .084f);
                    b.Box(Brass, x + i * .73f, 1.26f, -18.034f, .27f, .088f, .052f);
                }
            }
        });
        Batch(root, "PortersLounge", b =>
        {
            for (int i = 0; i < 4; i++)
            {
                float x = 16 + i * 6;
                for (int s = -1; s <= 1; s += 2)
                {
                    Carpet(b, Green, x, -12 + s * 2.74f, 4.4f, 3.24f);
                    Lamp(b, x - 1.68f, -12 + s * 3.11f);
                    b.Box(Paper, x, .5f, -12 + s * 1.7f, .54f, .024f, .34f, -13);
                    b.Box(Blue, x + .1f, .53f, -12 + s * 1.73f, .29f, .032f, .34f, 7);
                    Case(b, x + 1.62f, .07f, -12 + s * 2.81f, i % 2 == 0 ? Claret : Oak);
                }
                Banquette(b, x, -18.33f, 180, Green);
            }
        });
    }

    private static void Library(HotelDetailMesh b, float x, float z)
    {
        b.Box(Walnut, x, 2.04f, z + .16f, 3.19f, .14f, .87f);
        b.Box(Brass, x, 1.94f, z - .21f, 3.14f, .049f, .09f);
        for (int s = -1; s <= 1; s += 2)
            b.Box(Walnut, x + 1.45f * s, 1, z, .11f, 1.96f, .43f);
        for (int row = 0; row < 3; row++)
        {
            float y = .18f + row * .58f;
            b.Box(Walnut, x, y, z, 3, .074f, .42f);
            for (int i = 0; i < 11; i++)
            {
                float h = .29f + .059f * ((i * 7 + row) % 4);
                var finish = ((i + row * 2) % 4) switch { 1 => Green, 2 => Blue, 3 => Claret, _ => GoldThread };
                b.Box(finish, x - 1.21f + i * .24f, y + .04f + .5f * h, z, .208f, h, .32f);
                b.Box(Brass, x - 1.21f + i * .24f, y + .12f, z - .17f, .164f, .031f, .024f);
            }
        }
    }

    private static void Case(HotelDetailMesh b, float x, float y, float z, HotelDetailMesh.Finish leather)
    {
        b.Oval(leather, x, y + .34f, z, .85f, .69f, .47f, exponent: .34f, sides: 12);
        b.Loop(Walnut, new Vector3(x, y + .67f, z), .17f, .13f, .03f, arch: true, steps: 8);
        for (int s = -1; s <= 1; s += 2)
        {
            b.Box(Walnut, x + s * .26f, y + .34f, z, .061f, .71f, .463f);
            b.Box(Brass, x + s * .26f, y + .52f, z - .24f, .095f, .098f, .044f);
        }
    }

    private void Gardens(Transform root)
    {
        for (int s = -1; s <= 1; s += 2)
        {
            float centre = 22.5f * s;
            Batch(root, "GardenPromenade", PathGarden, centre, reuse: true);
            if (s < 0) Batch(root, "StillWater", Fountain, centre + 3.5f, 2.83f);
            else Batch(root, "TeaPergola", Pergola, centre + 3.5f, 2.83f, shadows: true);
        }
    }

    private static void PathGarden(HotelDetailMesh b)
    {
        for (int i = -12; i <= 12; i++)
        {
            b.Inlay(Limestone, i, .123f, 0, .95f, 1.74f);
            if (i % 2 == 0) b.Inlay(Malachite, i, .131f, 0, .27f, .27f, 45);
        }
        for (int s = -1; s <= 1; s += 2)
        {
            b.Box(Travertine, 0, .155f, s * 4.55f, 22.7f, .31f, .96f);
            b.Box(Laurel, 0, .47f, s * 4.55f, 22.6f, .47f, .83f);
            b.Box(Walnut, 0, .12f, s * .99f, 22.76f, .16f, .14f);
            for (int i = -10; i <= 10; i++)
            {
                b.Oval(i % 3 == 0 ? Lime : Fern, i, .69f, s * 4.55f, 1.45f, .63f, .98f, sides: 8);
                if (i % 2 == 0) b.Oval(Red, i, 1, s * 4.5f, .31f, .26f, .32f, sides: 8);
            }
            for (int i = -1; i <= 1; i++)
            {
                float x = i * 7, z = s * 3.1f;
                b.Turn(Clay, new Vector3(x, .4f, z), Vector3.up, 12, .77f, -.05f, .77f, .061f, .38f, .061f);
                b.Oval(Laurel, x, 1.63f, z, 2.32f, 1.45f, 2.11f);
                b.Oval(Fern, x + .35f, 1.96f, z - .3f, 1.81f, 1.45f, 1.68f);
                b.Oval(Lime, x - .36f, 2.14f, z + .27f, 1.75f, 1.2f, 1.69f);
            }
            for (int i = -1; i <= 1; i += 2)
            {
                if (i > 0 && s > 0) continue;
                b.At(i * 3.5f, .07f, s * 2.94f, s > 0 ? 0 : 180);
                b.Inlay(Travertine, 0, .03f, -.38f, 3.24f, 2.89f);
                for (int j = -1; j <= 1; j += 2)
                    b.Box(Malachite, j * 1.06f, .21f, 0, .15f, .4f, .69f);
                for (int k = 0; k < 4; k++)
                {
                    b.Box(Oak, 0, .44f, -.31f + k * .19f, 2.68f, .11f, .16f);
                    b.Box(Oak, 0, .57f + k * .15f, .32f, 2.68f, .12f, .088f);
                }
                for (int j = -1; j <= 1; j += 2)
                    b.Box(Malachite, j * 1.06f, .78f, .39f, .09f, .66f, .09f);
                b.At(0, 0, 0);
            }
            for (int i = -1; i <= 1; i += 2)
                Citrus(b, i * 10.3f, s * 2.64f, 1.53f);
        }
    }

    private static void Fountain(HotelDetailMesh b)
    {
        var p = Vector3.zero;
        b.Turn(Travertine, p, Vector3.up, 24, 1.57f, .05f, 1.57f, .19f, 1.35f, .24f, 1.42f, .54f, 1.18f, .58f);
        b.Turn(Water, p, Vector3.up, 24, 1.27f, .485f, 0, .485f);
        b.Turn(Malachite, p, Vector3.up, 16, .41f, .47f, .18f, .78f, .25f, 1.01f, .76f, 1.27f, .73f, 1.37f);
        b.Turn(Brass, p, Vector3.up, 16, .757f, 1.32f, .76f, 1.38f, .58f, 1.38f);
        b.Turn(Water, p, Vector3.up, 16, .66f, 1.355f, 0, 1.355f);
        b.Turn(Brass, p, Vector3.up, 12, .17f, 1.32f, .088f, 1.68f, .23f, 1.79f, 0, 1.83f);
        b.Oval(Malachite, 0, 1.97f, 0, .38f, .46f, .38f);
        for (int i = 0; i < 8; i++)
        {
            b.At(0, 0, 0, i * 45);
            Vector3 start = new Vector3(.64f, 1.36f, 0);
            for (int j = 1; j <= 5; j++)
            {
                Vector3 end = new Vector3(.64f + j * .099f, 1.36f + .102f * j - .056f * j * j, 0);
                b.Turn(Sky, start, (end - start).normalized, 5, .03f, -.005f, .029f, (end - start).magnitude);
                start = end;
            }
            b.Loop(Sky, new Vector3(1.13f, .494f, 0), .12f, .16f, .015f, flat: true, steps: 8);
        }
    }

    private static void Pergola(HotelDetailMesh b)
    {
        b.Box(Oak, 0, .108f, 0, 3.9f, .12f, 2.9f);
        for (int s = -1; s <= 1; s += 2)
        {
            for (int k = -1; k <= 1; k += 2)
            {
                b.Box(Malachite, s * 1.7f, 1.32f, k * 1.19f, .18f, 2.54f, .18f);
                b.Box(Brass, s * 1.7f, 2.37f, k * 1.19f, .26f, .14f, .26f);
            }
            b.Box(Walnut, 0, 2.61f, s * 1.19f, 4.21f, .19f, .21f);
            b.Box(Oak, s * 1.14f, .32f, 0, .52f, .32f, 1.39f);
            b.Oval(Red, s * 1.14f, .53f, 0, .61f, .21f, 1.44f, exponent: .5f, sides: 12);
            b.Oval(Opal, s * 1.42f, 2.23f, -1.18f, .34f, .51f, .34f);
        }
        for (int i = -4; i <= 4; i++)
        {
            b.Box(Oak, i * .47f, 2.77f, 0, .13f, .14f, 3.08f);
            b.Oval(i % 2 == 0 ? Fern : Laurel, i * .47f, 2.84f, .94f, .87f, .47f, .71f, sides: 8);
        }
        TeaTable(b, 0, 0);
    }
}
