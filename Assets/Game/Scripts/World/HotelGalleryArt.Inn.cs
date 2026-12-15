using UnityEngine;
using static HotelDetailMesh.Finish;
using Finish = HotelDetailMesh.Finish;

// Small hotels share the register and furniture collection with the historic
// property, but have their own facade, narrow galleries and a lane of shops.
public sealed partial class HotelGalleryArt
{
    private void Inn()
    {
        var street = Child(transform, "ClockLane");
        _roots.Add(street.gameObject);
        Batch(street, "Paving", InnStreet);
        int shops = Mathf.CeilToInt(HotelFloorPlan.Width / 16) + 1;
        for (int i = -shops; i <= shops; i++)
        {
            int style = (i + shops) % 6;
            Batch(street, "Neighbour" + style, b => Shop(b, style), 8.15f * i, 17.2f, reuse: true, shadows: true)
                .transform.localPosition += Vector3.down;
        }
        for (int i = 1; i <= HotelFloorPlan.Floors; i++)
        {
            var floor = Root("Floor" + i);
            if (floor == null) continue;
            Batch(floor, "Skirting", InnSkirting, reuse: true);
            Batch(floor, "LiftArch", InnLift, HotelFloorPlan.LiftX, 0, reuse: true, shadows: true);
            if (i == 1) InnLobby(floor);
            else if (i <= 1 + HotelFloorPlan.GuestFloors)
            {
                Batch(floor, "InlaidRunner", InnGallery, reuse: true);
                Batch(floor, "GalleryWindows", InnWindowBoxes, reuse: true);
                Batch(floor, "LinenStation", InnLinen, HotelFloorPlan.LiftX - .7f, -4.8f, 180, reuse: true, shadows: true);
                foreach (var room in floor.parent.GetComponentsInChildren<RoomSceneBinder>(true))
                    InstallRoomScenes(room);
            }
            else if (CourtyardAmenities.OnFloor(i-1)) AmenityFloor(floor, i == 4);
        }
    }

    private static void InnStreet(HotelDetailMesh b)
    {
        float half = HotelFloorPlan.Width / 2;
        b.Inlay(Laurel, 0, -1.34f, 0, 160, 160);
        b.Inlay(Fern, 0, -1.27f, 0, half * 2 + 33, 60);
        b.Inlay(Stone, 0, -1.11f, 0, half * 2 + 22, 43);
        b.Inlay(Travertine, 0, -1, 0, half * 2 + 8, 23);
        b.Inlay(Travertine, 0, -.99f, 19, half * 2 + 22, 6);
        b.Box(Walnut, 0, -.64f, 0, 2 * half + .15f, 1.05f, 16.16f);
        for (int side = -1; side <= 1; side += 2)
        {
            b.Inlay(Limestone, 0, -.985f, side * 11.38f, 2 * half + 8, .18f);
            b.Inlay(Limestone, side * (half + 3.89f), -.985f, 0, .18f, 22.7f);
            for (int n = -2; n <= 2; n++) StreetTree(b, (half + 2.03f) * side, n * 4.3f, n + 2);
            for (int i = 0; i < 3; i++)
            {
                b.Inlay(Limestone, i * .65f * side, -1.075f, -13.67f, .42f, 3.55f);
                b.Inlay(Limestone, i * .65f * side, -1.075f, 13.75f, .42f, 3.36f);
            }
            for (int i = -9; i <= 9; i++)
                b.Inlay(Travertine, i * 3.68f, -1.091f, 13.74f * side, 1.53f, .1f);
            for (float x = 4.2f; x <= half - .8f; x += 4.35f)
            {
                StreetTree(b, side * x, -9.77f, Mathf.RoundToInt(x / 4.35f));
                b.Box(Laurel, side * x, -.765f, 9.68f, 3.55f, .5f, 1.35f);
                for (int j = -3; j <= 3; j++)
                    b.Oval(j % 2 == 0 ? Lime : Fern, side * x + j * .48f, -.41f, 9.72f, .87f, .72f, 1.14f, sides: 7);
            }
            // Warm pin lights and a path leading up from the street.
            b.At(2.23f * side, -1, -10.35f);
            Lamp(b, 0, 0, 1.55f);
            b.At(0, 0, 0);
        }
        for (int i = 0; i < 5; i++)
        {
            b.Box(Limestone, 0, -.1f - i * .2f, -8.22f - i * .44f, 4.21f, .2f, .46f);
            b.Box(Brass, 0, -.07f - i * .2f, -8.45f - i * .44f, 4.21f, .056f, .025f);
        }
    }

    private static void InnSkirting(HotelDetailMesh b)
    {
        float w = HotelFloorPlan.Width;
        b.Box(Walnut, 0, -.164f, -8.015f, w + .22f, .34f, .18f);
        b.Box(Brass, 0, -.041f, -8.113f, w + .19f, .055f, .07f);
        b.Box(Brass, 0, .92f, 8, w, .052f, .24f);
        b.Box(Oak, 0, .995f, 8, w + .24f, .102f, .29f);
        foreach (int side in new[] { -1, 1 })
        {
            b.Box(Malachite, side * w * .5f, .33f, 0, .241f, .68f, 16);
            b.Box(Brass, side * w * .5f, .755f, 0, .23f, .043f, 16);
            b.Box(Walnut, side * w * .5f, .823f, 0, .284f, .088f, 16);
        }
    }

    private static void InnLift(HotelDetailMesh b)
    {
        Carpet(b, Claret, -1.62f, 0, 1.56f, 2.41f);
        for (int s = -1; s <= 1; s += 2)
        {
            b.Box(Walnut, -.77f, 1.05f, s * .913f, .27f, 2.1f, .275f);
            b.Box(Brass, -.916f, 1.03f, s * .913f, .064f, 2.04f, .09f);
            b.Box(Malachite, 0, .86f, s * .93f, 1.46f, 1.74f, .13f);
            b.Box(Oak, -.76f, .16f, s * .913f, .34f, .32f, .36f);
        }
        b.Box(Walnut, -.71f, 2.07f, 0, .44f, .32f, 2.12f);
        b.Box(Brass, -.73f, 2.26f, 0, .45f, .082f, 2.19f);
        for (int i = -2; i <= 2; i++)
            b.Oval(i == 0 ? Opal : Brass, -.949f, 2.1f, i * .282f, .068f, .14f, .14f);
        b.Box(Oak, .72f, 1.035f, 0, .14f, 2.12f, 1.99f);
        b.Box(Malachite, 0, 2.038f, 0, 1.47f, .14f, 1.93f);
        b.Inlay(GoldThread, 0, 2.117f, 0, .69f, .69f, 45);
        b.Inlay(Oak, 0, 2.12f, 0, .51f, .51f, 45);
    }

    private static void InnGallery(HotelDetailMesh b)
    {
        float w = HotelFloorPlan.Width;
        Carpet(b, Malachite, -.71f, 0, w - 3.55f, 2.13f);
        for (int i = 0; i < HotelFloorPlan.KeysPerFloor; i += 2)
        {
            float x = w * .5f - 7.5f - i * 2.5f;
            for (int m = -1; m <= 1; m++)
            {
                float cx = x + 1.29f * m;
                b.Inlay(GoldThread, cx, .054f, 0, m == 0 ? .53f : .19f, m == 0 ? .53f : .19f, 45);
                if (m == 0) b.Inlay(Green, cx, .057f, 0, .398f, .398f, 45);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                b.At(x, 0, side * 1.5f, side == 1 ? 0 : 180);
                b.Inlay(Walnut, 0, .048f, -.24f, 1.74f, .47f);
                b.Inlay(GoldThread, 0, .054f, -.42f, 1.64f, .055f);
                for (int d = -1; d <= 1; d += 2)
                {
                    b.Box(Walnut, d * .973f, .62f, -.025f, .15f, 1.24f, .206f);
                    b.Box(Brass, d * .94f, .67f, -.133f, .055f, 1.08f, .044f);
                    b.Box(Oak, d * .976f, .112f, -.056f, .24f, .23f, .26f);
                    b.Box(Brass, d * .976f, .247f, -.056f, .25f, .053f, .27f);
                    b.Box(Oak, d * 1.77f, .556f, -.016f, 1.43f, .086f, .19f);
                }
                b.Box(Walnut, 0, 1.216f, -.019f, 2.19f, .161f, .188f, bevel: true);
                b.Box(Brass, 0, 1.304f, -.038f, 2.24f, .046f, .239f);
                b.Box(side == 1 ? Claret : Malachite, -1.4f, .674f, -.067f, .61f, .35f, .12f);
                b.Oval(Brass, -1.4f, .68f, -.148f, .365f, .205f, .062f);
                b.Box(Walnut, 1.47f, .635f, -.092f, .139f, .486f, .126f);
                b.Box(Brass, 1.47f, .648f, -.217f, .092f, .11f, .29f);
                b.Turn(Brass, new Vector3(1.47f, .67f, -.314f), Vector3.up, 8,
                    .131f, 0, .09f, .09f, .074f, .19f);
                b.Oval(Opal, 1.47f, .958f, -.313f, .314f, .369f, .314f);
                b.Box(Brass, 1.47f, 1.133f, -.313f, .15f, .047f, .15f);
                b.At(0, 0, 0);
            }
        }
    }

    private static void InnWindowBoxes(HotelDetailMesh b)
    {
        float w = HotelFloorPlan.Width;
        foreach (int s in new[] { -1, 1 })
        {
            b.Box(Malachite, -2.5f, .122f, s * 7.22f, w - 5.26f, .24f, 1.08f);
            b.Box(Brass, -2.5f, .24f, s * 6.716f, w - 5.26f, .06f, .109f);
            for (int i = 0; i < w - 5; i++)
            {
                float x = i + .5f - w * .5f;
                b.Oval(i % 2 == 0 ? Laurel : Fern, x, .413f, s * 7.22f, 1.42f, .711f, 1.176f, sides: 8);
                if (i % 3 == 0) continue;
                b.Oval(s > 0 ? Ivory : GoldThread, x, .71f, s * 7.26f, .375f, .303f, .33f, sides: 8);
                b.Oval(s > 0 ? Claret : Ivory, x + .246f, .637f, s * 7.03f, .32f, .313f, .274f, sides: 8);
            }
        }
    }

    private static void InnLinen(HotelDetailMesh b)
    {
        Carpet(b, Green, 0, 0, 3.62f, 4.67f);
        b.Box(Walnut, 0, .904f, 1.52f, 3.28f, 1.84f, .18f);
        for (int i = 0; i < 3; ++i)
        {
            float y = .29f + i * .59f;
            b.Box(Oak, 0, y, 1.18f, 3.34f, .084f, .71f);
            b.Box(Brass, 0, y, .82f, 3.34f, .043f, .021f);
            for (int j = -1; j <= 1; ++j) Towels(b, j * .84f, y + .05f, 1.16f, 2 + (i+j+1) % 2);
        }
        Citrus(b, -1.27f, -.86f, 1.355f);
        Lamp(b, 1.36f, .16f, 1.52f);
    }

    private void InnLobby(Transform floor)
    {
        float w = HotelFloorPlan.Width;
        Batch(floor, "Wall_N", b =>
        {
            for (int i = -4; i <= 4; i++) Fanlight(b, i * 3.2f, 7.75f, 0);
        });
        Batch(floor, "Portico", b =>
        {
            Carpet(b, Claret, 0, -6.42f, 3.022f, 3.12f);
            for (int s = -1; s <= 1; s += 2)
            {
                float x = s * 1.93f;
                b.Box(Malachite, x, .344f, -7.66f, .55f, .696f, .49f);
                b.Turn(Brass, new Vector3(x, 0, -7.66f), Vector3.up, 10, .237f, .69f, .198f, .784f,
                    .087f, .857f, .087f, 1.597f, .17f, 1.696f);
                b.Oval(Opal, x, 1.869f, -7.66f, .476f, .5f, .476f);
                Citrus(b, s < 0 ? -2.881f : 3.96f, -7.06f, 1.259f);
            }
        }, shadows: true);
        Batch(floor, "Workrooms", b =>
        {
            Partition(b, -12.4f, 1.96f, 0, 4.95f);
            Partition(b, -12.4f, -2.141f, 0, 4.95f);
            Partition(b, -9.91f, 6.33f, 90, 2.91f);
            Partition(b, -9.91f, -6.33f, 90, 2.91f);
            Carpet(b, Blue, -12.29f, -4.91f, 4.72f, 4.87f);
            LongTable(b, -12.21f, -5.22f, 2.63f, Oak);
            OpenFolio(b, -12.05f, .98f, -5.32f, -15);
            Tea(b, -11.26f, .98f, -5.59f);
            Bouquet(b, new Vector3(-13.04f, .98f, -5.42f), .56f);
            SalonChair(b, -12.3f, -6.36f, 180, Claret);
            Lamp(b, -14.23f, -6.93f);
            b.Box(Oak, -14.51f, .77f, -.141f, .644f, 1.54f, 3.433f);
            for (int k = 0; k < 5; k++)
                b.Box(Brass, -14.164f, .847f, -1.46f + k * .628f, .034f, .236f, .083f);
            Towels(b, -14.51f, 1.55f, .365f, 2);
            Citrus(b, -14.09f, 6.91f, 1.45f);
        }, shadows: true);
        // A chamber music corner and a four-seat tea room leave the corridor
        // between the studio and the lift clear during a busy arrival wave.
        Batch(floor, "RecitalRug", b =>
        {
            Carpet(b, Claret, -6.33f, -4.58f, 6.46f, 5.51f);
            Lamp(b, -8.77f, -2.77f, 1.43f);
            Banquette(b, -8.67f, -4.77f, -90, Green);
            Citrus(b, -8.77f, -6.73f, 1.27f);
        });
        Batch(floor, "SalonGrand", GrandPiano, -6.09f, -4.11f, -27, shadows: true);
        Batch(floor, "Breakfast", b =>
        {
            Carpet(b, Green, 11.77f, -4.873f, 5.69f, 5.062f);
            TeaTable(b, 11.69f, -4.882f);
            Banquette(b, 13.32f, -4.97f, 90, Red);
            Banquette(b, 10.04f, -4.97f, -90, Red);
            Lamp(b, 13.88f, -3.27f, 1.38f);
            Citrus(b, 13.75f, -6.768f, 1.58f);
            Citrus(b, 9.68f, -6.77f, 1.46f);
            Partition(b, 8.82f, -5.65f, 90, 4.38f);
            b.Box(Malachite, 6.947f, .44f, 5.99f, 2.36f, .88f, .972f);
            b.Box(Travertine, 6.947f, .887f, 5.99f, 2.492f, .098f, 1.071f);
            for (int i = -1; i <= 1; i++)
                Pastry(b, 6.91f + i * .586f, .952f, 5.863f, i != 0);
            Bouquet(b, new Vector3(7.928f, .955f, 6.366f), .682f);
            Citrus(b, 13.66f, 6.678f, 1.561f);
            Lamp(b, 13.941f, 3.14f, 1.45f);
        }, shadows: true);
        if (w > 30) InnExtensions(floor);
    }

    private void InnExtensions(Transform floor)
    {
        for (int s = -1; s <= 1; s += 2)
        {
            Batch(floor, s < 0 ? "ReadingRoom" : "DiningRoom", b =>
            {
                Carpet(b, s < 0 ? Green : Claret, 0, 0, 10.69f, 13.84f);
                for (int i = -1; i <= 1; i++)
                {
                    Fanlight(b, i * 3.2f, 7.75f, 0);
                    Banquette(b, i * 3.36f, 5.54f, 0, s < 0 ? Red : Green);
                    TeaTable(b, i * 3.36f, 4.26f);
                    SalonChair(b, i * 3.36f, 3.17f, 180, s < 0 ? Red : Green);
                }
                LongTable(b, 0, -3.621f, 6.42f, Oak);
                for (int i = -1; i <= 1; i++)
                {
                    SalonChair(b, i * 2, -5, 180, Blue);
                    SalonChair(b, i * 2, -2.23f, 0, Blue);
                    if (s < 0) OpenFolio(b, i * 2, .978f, -3.61f, i * 12);
                    else Covers(b, i * 2, .98f, -3.61f, 1, i == 1);
                }
                Lamp(b, -4.61f, -5.94f);
                Citrus(b, 4.53f, -5.86f, 1.95f);
            }, s * 21.21f, shadows: true);
        }
    }
}
