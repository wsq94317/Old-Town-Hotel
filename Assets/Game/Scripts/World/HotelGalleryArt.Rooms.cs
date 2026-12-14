using UnityEngine;
using static HotelDetailMesh.Finish;

public sealed partial class HotelGalleryArt
{
    private void GuestHall(Transform floor, int level)
    {
        Batch(floor, "Landing", b =>
        {
            Tiles(b, -20, 20);
            for (int s = -1; s <= 1; s += 2)
            {
                b.Inlay(Green, 0, .031f, s * 12, 18.12f, 2);
                b.Inlay(GoldThread, 0, .038f, s * 12 + .84f, 18, .06f);
                b.Inlay(GoldThread, 0, .038f, s * 12 - .84f, 18, .06f);
                for (int i = -4; i <= 4; i++)
                    b.Inlay(GoldThread, i * 2, .04f, 12 * s, .33f, .33f, 45);
                Carpet(b, Malachite, 0, s * 16.33f, 14.9f, 5.2f);
                for (int k = -1; k <= 1; k += 2)
                {
                    Banquette(b, k * 4.36f, s * 17.81f, s > 0 ? 0 : 180, Green);
                    TeaTable(b, k * 4.36f, s * 16.17f);
                    Lamp(b, k * 6.29f, s * 17.8f);
                    Citrus(b, k * 8.77f, s * 17.78f, 1.76f);
                }
                Banquette(b, 0, s * 17.81f, s > 0 ? 0 : 180, Red);
                TeaTable(b, 0, s * 16.17f);
                Lamp(b, -8.15f, s * 2.32f);
                b.Box(Walnut, -6.5f + s * 2, 1.22f, 8, .22f, .09f, 3.55f);
                b.Inlay(Green, s * 2.28f, .063f, 0, .32f, 7.68f);
                b.Inlay(Green, 0, .063f, s * 3.68f, 4.2f, .32f);
                b.Box(Walnut, 8.47f, 1.02f, s * .89f, .22f, 2.04f, .22f);
                b.Box(Brass, 8.33f, 1.62f, s * .89f, .1f, .39f, .18f);
                b.Oval(Opal, 8.18f, 1.73f, s * .89f, .33f, .43f, .33f);
            }
            b.Box(Walnut, 8.47f, 2.09f, 0, .27f, .28f, 2.22f);
            b.Box(Brass, 8.42f, 2.26f, 0, .29f, .075f, 2.23f);
            b.Box(Walnut, -6.5f, 1.22f, 9.7f, 4, .09f, .25f);
            Carpet(b, Green, -6.5f, 0, 4.41f, 6.6f);
            TeaTable(b, -6.5f, 0);
            Roundel(b, 0, 0, 2.01f, Claret);
        }, reuse: true);
        Batch(floor, "Wall_N", b => { for (int i = -2; i <= 2; i++) Fanlight(b, i * 3.2f, 19.57f, 0); }, reuse: true);
        Batch(floor, "Wall_S", b => { for (int i = -2; i <= 2; i++) Fanlight(b, i * 3.2f, -19.57f, 180); }, reuse: true);
        Batch(floor, "GardenWindowBoxes", b =>
        {
            for (int s = -1; s <= 1; s += 2)
            for (int d = -1; d <= 1; d += 2)
            {
                b.Box(Malachite, s * 25, .16f, d * 19.18f, 29.54f, .32f, 1.03f);
                b.Box(Brass, s * 25, .31f, d * 18.63f, 29.54f, .08f, .06f);
                for (int i = 0; i < 30; i++)
                {
                    float x = s * (10.5f + i);
                    b.Oval(i % 2 == 0 ? Laurel : Fern, x, .46f, d * 19.14f, 1.51f, .77f, 1.04f, sides: 8);
                    if (i % 5 < 2) b.Oval(Ivory, x, .78f, d * 19.1f, .35f, .28f, .34f, sides: 8);
                }
            }
        }, reuse: true);
        Batch(floor, "RoomThresholds", b =>
        {
            for (int i = 1; i <= 50; i++)
            {
                var pose = HotelFloorPlan.Room(level * 100 + i);
                b.At(pose.Door.x, 0, pose.Door.z, Quaternion.LookRotation(pose.Outward).eulerAngles.y);
                b.Inlay(Walnut, 0, .048f, -.24f, 1.74f, .47f);
                b.Inlay(GoldThread, 0, .054f, -.42f, 1.64f, .055f);
                for (int k = -1; k <= 1; k += 2)
                {
                    b.Inlay(GoldThread, k * .67f, .054f, -.26f, .113f, .113f, 45);
                    b.Box(Brass, k * .95f, .24f, -.064f, .096f, .21f, .13f);
                }
            }
        }, reuse: true);
        foreach (var room in floor.parent.GetComponentsInChildren<RoomSceneBinder>(true))
        {
            var original = room.transform.Find("RevivalArchitecture");
            var ruins = room.transform.Find("RevivalRuins");
            float side = HotelFloorPlan.LocalDoorSide(room.transform);
            if (original != null)
            {
                var detail = Child(original, Gallery);
                _roots.Add(detail.gameObject);
                // Preserve the original orientation, even on rooms built from a mirrored shell.
                detail.localScale = new Vector3(1, 1, -side);
                var cabinet = Batch(detail, "ParcelShelf", RoomEntry, reuse: true);
                if (room.TryGetComponent<HotelRoomAtmosphere>(out var state))
                {
                    state.EntryCabinet = cabinet;
                    cabinet.enabled = ruins == null || !ruins.gameObject.activeSelf;
                }
            }
            if (ruins != null)
            {
                var detail = Child(ruins, Gallery);
                _roots.Add(detail.gameObject);
                int wear = room.RoomNumber % 3;
                Batch(detail, "ForgottenLuggage_" + wear, b =>
                {
                    ForgottenLuggage(b);
                    b.At(wear == 0 ? .81f : -.72f, 0, wear == 1 ? .62f : -1.03f, wear * 180);
                    BrokenFloor(b);
                }, reuse: true);
            }
        }
    }

    private static void ForgottenLuggage(HotelDetailMesh b)
    {
        b.Box(Brass, 1.45f, .51f, 1.45f, .7f, .042f, .48f);
        Case(b, 1.39f, .54f, 1.45f, Claret);
        b.Inlay(Paper, .87f, .057f, 1.09f, .34f, .19f, 24);
        b.Inlay(Claret, .97f, .061f, 1.09f, .058f, .069f, 24);
        b.Inlay(Paper, 1.31f, .057f, .88f, .28f, .19f, -19);
        // A salvaged length of the hotel's original carpet. One end still curls up.
        b.At(1.44f, 0, -1.37f, -14);
        b.Inlay(Claret, 0, .054f, 0, .91f, 1.08f);
        b.Turn(Claret, new Vector3(0, .183f, -.46f), Vector3.right, 10, .128f, -.47f, .128f, .47f);
        for (int s = -1; s <= 1; s += 2)
        {
            b.Turn(Walnut, new Vector3(.47f * s, .183f, -.46f), Vector3.right * s, 10, .128f, 0, 0, 0);
            b.Inlay(Brass, .36f * s, .063f, .02f, .028f, .93f);
        }
        for (int i = 0; i < 8; i++)
            b.Inlay(Claret, -.38f + i * .104f, .054f, .539f, .1f, .21f + .087f * (i % 3));
        b.Box(Walnut, -.24f, .139f, .27f, .55f, .149f, .11f, 33);
    }

    private static void BrokenFloor(HotelDetailMesh b)
    {
        // Broken seams and dark undersides remain below the existing loose debris.
        b.Inlay(Walnut, 0, .048f, .02f, .34f, 1.63f);
        b.Inlay(Walnut, -.34f, .048f, .22f, .34f, 1.35f);
        b.Inlay(Walnut, .34f, .048f, -.24f, .34f, 1.55f);
        b.Inlay(Oak, -.35f, .065f, .18f, .276f, 1.16f, 3);
        b.Inlay(Oak, .35f, .065f, -.53f, .29f, .91f, -2);
        b.Box(Oak, .09f, .137f, .24f, .248f, .077f, 1.42f, -13, 17);
        b.Box(Oak, -.53f, .127f, -.44f, .77f, .093f, .214f, 37, 8);
    }

    private static void RoomEntry(HotelDetailMesh b)
    {
        // Fixed cabinet and shoe shelf belong to the default shell. They disappear when
        // the player fits a custom design. Keep the passage from the threshold to bed free.
        b.Box(Walnut, -2.03f, .47f, -1.74f, .48f, .83f, .88f);
        b.Box(Oak, -2.03f, .89f, -1.74f, .56f, .09f, .94f);
        for (int i = 0; i < 3; i++)
        {
            b.Box(Oak, -1.77f, .22f + .24f * i, -1.74f, .06f, .21f, .78f);
            b.Box(Brass, -1.718f, .22f + .24f * i, -1.74f, .048f, .057f, .26f);
        }
        b.Box(Paper, -2, .954f, -1.91f, .27f, .031f, .41f, -9);
        b.Box(Claret, -2, .982f, -1.96f, .24f, .046f, .28f, 8);
        b.Box(Brass, -2, 1.01f, -1.96f, .12f, .014f, .1f, 8);
        var p = new Vector3(-2, .94f, -1.48f);
        b.Turn(Malachite, p, Vector3.up, 8, .1f, 0, .13f, .135f, 0, .14f);
        for (int i = -1; i <= 1; i++)
            b.Oval(Malachite, -2 + .1f * i, 1.18f, -1.48f + .05f * i, .13f, .32f, .17f, i * -34, sides: 8);
        b.Box(Walnut, 1.88f, .48f, -1.58f, .71f, .089f, 1.13f);
        for (int i = -1; i <= 1; i += 2)
            for (int d = -1; d <= 1; d += 2)
                b.Box(Oak, 1.88f + i * .23f, .26f, -1.58f + .43f * d, .071f, .44f, .078f, roll: 11 * d);
        for (int i = -2; i <= 2; i++)
            b.Box(Brass, 1.88f, .535f, -1.58f + i * .19f, .72f, .031f, .075f);
        b.Oval(Paper, 1.91f, .638f, -1.6f, .55f, .19f, .75f, exponent: .45f, sides: 12);
        b.Box(Claret, 1.91f, .722f, -1.58f, .48f, .028f, .18f);
        // Thin woven border around the parquet instead of an extra purchasable rug.
        for (int s = -1; s <= 1; s += 2)
        {
            b.Inlay(Walnut, s * 2.15f, .052f, -.23f, .055f, 3.96f);
            b.Inlay(Walnut, 0, .052f, -.23f + s * 1.96f, 4.22f, .044f);
        }
    }

    internal static void DressFurniture(GameObject model, int kind, int variant)
    {
        if (model == null || _hotel == null) return;
        var visual = model.transform.Find("Visual") ?? model.transform;
        if (kind == FurnitureCatalog.SaggingBed || kind == FurnitureCatalog.ProperBed || kind == FurnitureCatalog.MemoryFoamBed)
        {
            _hotel.Batch(visual, "Status_HotelLinen_" + kind + "_" + variant, b => Bedding(b, kind, variant), reuse: true);
        }
        else if (kind == FurnitureCatalog.BasicBathroom || kind == FurnitureCatalog.RenovatedBathroom)
        {
            // Only retire the opaque panes and primitive ceramics replaced by this mesh.
            // Preserve the original vanity, tray, plumbing, damage indicators and tape.
            foreach (Transform piece in visual)
                if (piece.name is "ShowerGlassA" or "ShowerGlassB" or "ToiletBowl" or "ToiletTank" or "Seat" or "Mirror")
                    if (piece.TryGetComponent<Renderer>(out var renderer)) renderer.enabled = false;
            _hotel.Batch(visual, "Status_HotelBath_" + kind, b => Bath(b, kind == FurnitureCatalog.RenovatedBathroom), reuse: true);
        }
    }

    private static void Bedding(HotelDetailMesh b, int kind, int variant)
    {
        bool old = kind == FurnitureCatalog.SaggingBed, deluxe = kind == FurnitureCatalog.MemoryFoamBed;
        float w = deluxe ? 1.5f : 1.38f;
        var colour = old ? Green : variant switch { 2 => Red, 3 => Blue, _ => Green };
        b.Oval(Ivory, 0, .677f, .187f, w + .012f, .142f, .225f, exponent: .54f, sides: 16);
        b.Oval(colour, 0, .705f, -.64f, w + .105f, .075f, .289f, exponent: .37f, sides: 16);
        for (int s = -1; s <= 1; s += 2)
        {
            b.Inlay(GoldThread, 0, .746f, -.64f + s * .094f, w - .017f, .016f);
            b.Box(colour, s * (w * .5f + .045f), .542f, -.64f, .041f, .345f, .288f);
            b.Box(GoldThread, s * (w * .5f + .045f), .385f, -.64f, .055f, .025f, .29f);
            b.Oval(Ivory, s * w * .225f, .699f, .58f, w * .421f, .211f, .445f, 0, -8, .58f, 12);
            if (!old) b.Oval(colour, s * .31f, .84f, .426f, .39f, .34f, .198f, s * 9, 13, .67f, 12);
            if (deluxe) b.Oval(Brass, s * w * .47f, 1.18f, .93f, .15f, .179f, .15f);
        }
        for (int k = -1; k <= 1; k++)
            b.Inlay(GoldThread, k * .27f, .748f, -.64f, .088f, .088f, 45);
        if (!old)
            for (int k = -2; k <= 2; k++) b.Oval(colour, k * (w - .09f) / 5, .66f, -.216f,
                (w - .069f) / 5, .074f, .57f, exponent: .53f, sides: 12);
    }

    private static void Bath(HotelDetailMesh b, bool renovated)
    {
        var trim = renovated ? Brass : Oak;
        for (int i = -2; i <= 2; i++)
        for (int j = -2; j <= 2; j++)
            b.Inlay((i + j) % 2 == 0 ? Limestone : renovated ? Sky : Travertine, .29f * i, .066f, .29f * j, .28f, .28f);
        // Low tiled return by the bed gives the bathroom a real boundary while leaving
        // its opening and front-facing fixtures visible from the room camera.
        var tile = renovated ? Sky : Limestone;
        b.Box(tile, 0, .635f, .744f, 1.53f, 1.22f, .071f);
        b.Box(tile, -.737f, .424f, .126f, .083f, .79f, 1.261f);
        b.Box(trim, -.737f, .855f, .126f, .105f, .081f, 1.281f);
        b.Box(trim, 0, 1.267f, .744f, 1.55f, .071f, .086f);
        b.Box(trim, -.736f, .391f, -.511f, .107f, .83f, .054f);
        for (int i = -2; i <= 2; i++)
        {
            b.Box(Malachite, i * .294f, 1.099f, .697f, .095f, .095f, .024f, roll: 45);
            b.Box(Malachite, -.685f, .712f, .13f + i * .224f, .026f, .063f, .12f);
        }
        b.Box(tile, .725f, .56f, -.415f, .071f, 1.063f, .719f);
        b.Box(trim, .725f, 1.091f, -.415f, .082f, .055f, .724f);
        b.Box(trim, .725f, .782f, -.076f, .047f, 1.45f, .044f);
        b.Box(trim, .725f, 1.511f, -.415f, .057f, .058f, .722f);
        // Porcelain foot, rounded bowl, cistern and raised seat replace the dark cylinder.
        b.Oval(Paper, -.395f, .224f, .352f, .285f, .359f, .362f, exponent: .57f, sides: 12);
        b.Oval(Paper, -.395f, .368f, .264f, .478f, .298f, .603f, exponent: .79f, sides: 12);
        b.Oval(Paper, -.395f, .536f, .555f, .485f, .48f, .201f, exponent: .36f, sides: 12);
        b.Oval(Paper, -.395f, .768f, .555f, .497f, .061f, .217f, exponent: .46f, sides: 12);
        b.Oval(Brass, -.395f, .799f, .555f, .076f, .019f, .05f, sides: 8);
        b.Loop(Paper, new Vector3(-.395f, .494f, .228f), .191f, .228f, .052f, flat: true);
        b.Oval(Sky, -.395f, .512f, .22f, .292f, .034f, .369f, sides: 12);
        b.Box(Limestone, .42f, .761f, .46f, .66f, .081f, .461f);
        b.Loop(Paper, new Vector3(.42f, .867f, .413f), .258f, .174f, .032f, flat: true);
        b.Oval(Sky, .42f, .866f, .413f, .45f, .032f, .31f);
        b.Box(Brass, .42f, .908f, .599f, .045f, .227f, .045f);
        b.Box(Brass, .42f, 1.023f, .544f, .045f, .044f, .151f);
        b.Oval(Sky, .42f, 1.235f, .659f, .56f, .536f, .073f, sides: 16);
        b.Loop(trim, new Vector3(.42f, 1.235f, .644f), .28f, .268f, .031f, steps: 20);
        b.Box(Paper, .335f, 1.307f, .619f, .024f, .213f, .018f, roll: -33);
        b.Box(Paper, .411f, 1.273f, .619f, .019f, .127f, .018f, roll: -33);
        b.Box(Brass, .42f, .51f, .234f, .21f, .033f, .05f);
        for (int i = -1; i <= 1; i += 2)
            b.Box(trim, .31f + i * .412f, .782f, -.757f, .04f, 1.46f, .047f);
        b.Box(trim, .31f, 1.517f, -.757f, .859f, .054f, .046f);
        b.Box(Sky, .29f, .34f, -.757f, .79f, .41f, .036f);
        b.Box(trim, .29f, .562f, -.757f, .79f, .041f, .042f);
        b.Inlay(Limestone, .29f, .137f, -.41f, .728f, .617f);
        b.Inlay(Stone, .17f, .15f, -.54f, .13f, .13f);
        b.Box(Brass, .29f, .814f, -.79f, .786f, .034f, .036f);
        b.Box(Ivory, .48f, .652f, -.821f, .285f, .37f, .056f);
        b.Box(renovated ? Green : GoldThread, .48f, .527f, -.851f, .282f, .052f, .019f);
    }
}
