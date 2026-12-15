using UnityEngine;
using static HotelDetailMesh.Finish;

public sealed partial class HotelGalleryArt
{
    private void ServiceWing(Transform root)
    {
        // Follow the same camera-side cutaway as the south bank of windows.
        Batch(root, "Wall_S", StreetPortal, z: -20.39f);
        Batch(root, "ConciergeRoute", ConciergeRoute);
        Batch(root, "ServiceJoinery", Joinery, shadows: true);
        Batch(root, "OfficeAndDispatch", OfficeAndDispatch, shadows: true);
    }

    private static void StreetPortal(HotelDetailMesh b)
    {
        for (int s = -1; s <= 1; s += 2)
        {
            float x = s * 1.54f;
            b.Box(Malachite, x, 1.22f, 0, .38f, 2.54f, .51f);
            b.Box(Walnut, x, .21f, 0, .51f, .42f, .6f);
            b.Box(Brass, x, .445f, 0, .54f, .068f, .61f);
            b.Box(Brass, x, 2.39f, 0, .51f, .12f, .59f);
            b.Box(Brass, x, 1.65f, -.31f, .22f, .81f, .126f);
            b.Oval(Opal, x, 1.73f, -.436f, .34f, .54f, .34f);
        }
        b.Box(Oak, 0, 2.57f, 0, 3.9f, .28f, .66f);
        b.Box(Brass, 0, 2.74f, 0, 4.01f, .065f, .68f);
        b.Loop(Brass, Vector3.up * 2.77f, 1.51f, .74f, .064f, arch: true, steps: 28);
        for (int i = -2; i <= 2; ++i)
        {
            Vector3 rib = new Vector3(i * .582f, .74f * Mathf.Sqrt(1 - i * i * .15f), 0);
            b.Turn(Brass, Vector3.up * 2.77f, rib.normalized, 8, .045f, 0, .028f, rib.magnitude);
        }
    }

    // Continue the existing aisle pattern in the gaps between the diamond motifs.
    // Both sides converge on the red runner, then lead north to the desk bell.
    private static void ConciergeRoute(HotelDetailMesh b)
    {
        for (int s = -1; s <= 1; s += 2)
        {
            b.Inlay(Claret, s * 5.34f, .078f, -12, 7.44f, 1.91f);
            foreach (int d in new[] { -1, 1 })
            {
                b.Inlay(GoldThread, s * 5.34f, .083f, -12 + d * .82f, 7.44f, .059f);
                b.Inlay(GoldThread, s * 5.34f, .083f, -12 + d * .72f, 7.44f, .024f);
            }
            for (int x = 5; x <= 40; x += 5) Chevron(b, s * x, -12, -90 * s);
        }
        foreach (float z in new[] { -17.7f, -14.8f, -12, -9.2f, -6.7f }) Chevron(b, 0, z, 0);
        b.At(0, 0, -5.24f);
        b.Inlay(Claret, 0, .084f, 0, 2.83f, .96f);
        for (int s = -1; s <= 1; s += 2)
            b.Inlay(GoldThread, s * 1.31f, .09f, 0, .047f, .96f);
        // Domed brass bell in a green roundel at the change from tile to carpet.
        b.At(0, 0, .14f);
        b.Turn(Malachite, Vector3.up * .097f, Vector3.up, 40, 1, 0, 0, 0);
        b.Loop(GoldThread, Vector3.up * .1f, .91f, .91f, .039f, flat: true, steps: 36);
        b.Turn(GoldThread, new Vector3(0, .106f, -.1f), Vector3.up, 28, .5f, 0, 0, 0);
        b.Inlay(Malachite, 0, .113f, -.425f, 1.1f, .46f);
        b.Inlay(GoldThread, 0, .12f, -.32f, 1.22f, .11f);
        b.Inlay(GoldThread, 0, .115f, .431f, .26f, .096f);
    }

    private static void Chevron(HotelDetailMesh b, float x, float z, float yaw)
    {
        b.At(x, .104f, z, yaw);
        // A pair of tapered woven stripes points in the direction of travel.
        foreach (float v in new[] { -.24f, .09f })
        {
            b.Face(Ivory, new Vector3(-.4f, 0, v - .16f), new Vector3(0, 0, v + .24f), new Vector3(0, 0, v));
            b.Face(Ivory, new Vector3(0, 0, v), new Vector3(0, 0, v + .24f), new Vector3(.4f, 0, v - .16f));
        }
        b.At(0, 0, 0);
    }

    private static void Joinery(HotelDetailMesh b)
    {
        const float door = HotelLobbyPlan.DoorZ;
        const float back = HotelLobbyPlan.BackZ;
        const float mid = (door + back) / 2;
        b.Inlay(Travertine, -25, .037f, -8.3f, 25, 4.6f);
        b.Inlay(Malachite, -25, .041f, -6.1f, 25, .16f);
        for (int i = 0; i < 5; ++i)
        {
            float x = HotelLobbyPlan.Warehouse.x + i * 5;
            b.Inlay(Green, x, .043f, -8.21f, 4.26f, 2.59f);
            b.Inlay(GoldThread, x, .049f, -9.39f, 4.08f, .049f);
            b.Inlay(Walnut, x, .037f, mid, 5, door - back);
            for (int k = -4; k <= 4; k++)
            {
                b.Inlay(k % 2 == 0 ? Travertine : Limestone, x + k * .55f, .042f, mid, .544f, 4.56f);
                b.Inlay(Oak, x + k * .55f, .047f, -10.05f, .044f, .16f);
            }
            if (i != 3) Partition(b, x - 2.5f, mid, 90, door - back);
            // The lounge occupies two bays. Cut the facing down to a handrail
            // and keep all five independent entrances free of lintels.
            for (int s = -1; s <= 1; s += 2)
            {
                float post = x + s * 1.29f;
                Partition(b, x + s * 1.9f, door, 0, 1.2f);
                b.Box(Walnut, post, .516f, door, .203f, 1.032f, .266f);
                b.Box(Brass, post, .96f, door, .253f, .079f, .305f);
                b.Oval(Opal, post, 1.128f, door, .304f, .31f, .304f);
            }
            b.Inlay(Malachite, x, .059f, door, 2.38f, .61f);
            b.Inlay(Brass, x, .063f, door + .244f, 2.29f, .042f);
            b.Inlay(Brass, x, .063f, door - .244f, 2.29f, .042f);
        }
        Partition(b, -12.5f, mid, 90, door - back);
    }

    private static void Partition(HotelDetailMesh b, float x, float z, float yaw, float length)
    {
        b.At(x, 0, z, yaw);
        b.Box(Malachite, 0, .39f, 0, length, .73f, .148f);
        b.Box(Walnut, 0, .115f, 0, length, .134f, .205f);
        b.Box(Brass, 0, .717f, 0, length, .042f, .182f);
        b.Box(Oak, 0, .778f, 0, length, .075f, .217f);
        int count = Mathf.RoundToInt(length / .56f);
        for (int i = 0; i < count; ++i)
            b.Box(Green, length * ((i + .5f) / count - .5f), .43f, 0, length / count - .066f, .403f, .16f);
        b.At(0, 0, 0);
    }

    private static void OfficeAndDispatch(HotelDetailMesh b)
    {
        // Reception's ledger, repeated here with a banker's lamp, in-tray and chair.
        var p = HotelLobbyPlan.Office;
        b.At(p.x, .047f, p.z, 180);
        Carpet(b, Claret, 0, 0, 4.21f, 3.94f);
        b.Box(Walnut, 0, .788f, 1.02f, 2.61f, .123f, .93f, bevel: true);
        for (int s = -1; s <= 1; s += 2)
        {
            b.Box(Oak, .96f * s, .417f, 1.02f, .55f, .69f, .77f);
            for (int i = 0; i < 3; ++i)
            {
                b.Box(Walnut, .96f * s, .207f + .215f * i, .63f, .5f, .19f, .04f);
                b.Box(Brass, .96f * s, .207f + .215f * i, .598f, .151f, .037f, .042f);
            }
            b.Box(Walnut, s * .28f, .29f, 1.78f, .09f, .45f, .56f);
        }
        b.Oval(Green, 0, .51f, 1.78f, .75f, .17f, .72f, exponent: .37f);
        b.Oval(Green, 0, .83f, 2.065f, .76f, .82f, .12f, exponent: .48f);
        b.Box(Malachite, 0, .865f, .98f, 1.17f, .039f, .72f);
        b.Box(Paper, -.1f, .9f, 1, .61f, .027f, .5f, -11);
        for (int j = 0; j < 4; ++j)
            b.Box(Ink, -.11f + j * .015f, .917f, 1.13f - j * .077f, .398f, .006f, .014f, -11);
        b.Box(Red, .36f, .92f, 1, .043f, .04f, .39f, 15);
        var light = new Vector3(.88f, .85f, .94f);
        b.Turn(Brass, light, Vector3.up, 12, .176f, 0, .175f, .06f, .03f, .08f, .03f, .49f);
        b.Oval(Green, .88f, 1.34f, .94f, .54f, .27f, .32f, exponent: .59f);
        b.Box(Opal, .88f, 1.262f, .94f, .47f, .074f, .31f);
        Tea(b, -.93f, .856f, .91f);
        b.At(0, 0, 0);
        // The sorting bench faces the staff aisle. Park the linen cart opposite.
        b.Box(Oak, -15, .48f, -8.04f, 3.47f, .91f, 1.23f);
        b.Box(Limestone, -15, .964f, -8.04f, 3.68f, .091f, 1.39f, bevel: true);
        for (int i = -1; i <= 1; ++i)
        {
            b.Box(Malachite, -15 + i * 1.12f, .5f, -8.67f, 1.05f, .67f, .06f);
            b.Box(Brass, -15 + i * 1.12f, .692f, -8.733f, .29f, .048f, .061f);
            Towels(b, -15 + i * 1.12f, 1.018f, -8.03f, i + 3);
        }
        b.At(-15, .04f, -16.45f, 180);
        b.Box(Oak, 0, .235f, 0, 2.42f, .14f, 1.11f);
        b.Box(Brass, 0, .288f, 0, 2.5f, .044f, 1.16f);
        for (int s = -1; s <= 1; s += 2)
        {
            for (int k = -1; k <= 1; k += 2)
            {
                b.Box(Brass, s * 1.14f, .761f, k * .502f, .06f, 1.015f, .06f);
                b.Turn(Ink, new Vector3(s * 1.1f, .128f, k * .45f), Vector3.forward, 10,
                    0, -.056f, .12f, -.056f, .12f, .056f, 0, .056f);
            }
            b.Box(Brass, s * 1.14f, 1.26f, 0, .067f, .067f, 1.079f);
            Towels(b, s * .537f, .305f, 0, s == 1 ? 6 : 4);
        }
        b.At(0, 0, 0);
    }

    private static void Towels(HotelDetailMesh b, float x, float y, float z, int count)
    {
        for (int i = 0; i < count; ++i)
        {
            float top = y + .152f * i + .076f;
            b.Oval(i % 3 == 1 ? Blue : Ivory, x, top, z, .883f, .162f, .742f, exponent: .3f);
            b.Box(i % 3 == 1 ? Ivory : Green, x - .22f, top, z - .372f, .08f, .093f, .023f);
        }
    }

    // This furniture belongs to the actual staff object, so it follows the facility
    // and is cleaned up with it. Keep its central 4 m open for the role anchors.
    internal static Mesh StaffLounge(Transform parent)
    {
        var b = new HotelDetailMesh();
        if (HotelFloorPlan.Compact)
        {
            Carpet(b, Green, 0, 0, 4.84f, 4.04f);
            Banquette(b, -1.85f, 0, -90, Red);
            b.At(0, 0, 0);
            Lamp(b, -1.72f, 1.69f, 1.29f);
            return b.Build(Child(parent, "Floor").gameObject, true);
        }
        b.At(0, .048f, 0);
        Carpet(b, Green, 2.5f, 0, 9.46f, 3.87f);
        Banquette(b, -1.85f, 0, -90, Red);
        Banquette(b, 6.82f, 0, 90, Green);
        TeaTable(b, 5.29f, 0);
        // The centre of the lounge is used by eight shift positions. Weave
        // the detail into the runner instead of filling their path with tables.
        b.At(.69f, .048f, 0);
        for (int edge = -1; edge <= 1; edge += 2)
        {
            b.Inlay(Brass, 0, .05f, edge * 1.47f, 3.52f, .021f);
            for (int i = -2; i <= 2; i++)
                b.Inlay(GoldThread, i * .69f, .052f, edge * 1.47f, .138f, .138f, 45);
        }
        for (int i = 0; i < 8; i++)
        {
            float angle = i * Mathf.PI / 4;
            float x = Mathf.Sin(angle), z = Mathf.Cos(angle);
            b.Inlay(i % 2 == 0 ? GoldThread : Malachite, x * .601f, .048f, z * .601f,
                .355f, .355f, 45 + i * 45);
            b.Inlay(Green, x * .601f, .05f, z * .601f, .283f, .283f, 45 + i * 45);
        }
        b.Inlay(GoldThread, 0, .051f, 0, .411f, .411f, 45);
        b.Inlay(Claret, 0, .052f, 0, .283f, .283f, 45);
        // A sink and percolator tucked against the south lockers.
        b.At(3.82f, .057f, -1.855f, 180);
        b.Box(Walnut, 0, .428f, 0, 1.72f, .82f, .742f);
        b.Box(Limestone, 0, .854f, 0, 1.8f, .089f, .813f);
        for (int k = -1; k <= 1; k += 2)
        {
            b.Box(Oak, .421f * k, .44f, -.378f, .774f, .68f, .052f);
            b.Box(Brass, .17f * k, .68f, -.414f, .159f, .05f, .053f);
        }
        b.Box(Stone, -.376f, .904f, 0, .731f, .025f, .51f, bevel: true);
        b.Box(Sky, -.376f, .919f, 0, .615f, .011f, .398f);
        b.Loop(Brass, new Vector3(-.38f, .924f, .2f), .103f, .195f, .024f, arch: true);
        b.Turn(Brass, new Vector3(.421f, .899f, 0), Vector3.up, 14,
            .19f, 0, .2f, .064f, .134f, .09f, .169f, .39f, .174f, .42f, .055f, .45f, .051f, .504f, 0, .504f);
        b.Loop(Walnut, new Vector3(.596f, 1.136f, 0), .102f, .126f, .032f);
        b.Turn(Brass, new Vector3(.31f, 1, 0), new Vector3(-.6f, .8f, 0), 10, .071f, 0, .034f, .33f);
        return b.Build(Child(parent, "Floor").gameObject, true);
    }
}
