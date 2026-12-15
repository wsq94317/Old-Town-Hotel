using UnityEngine;
using static HotelDetailMesh.Finish;
using Finish = HotelDetailMesh.Finish;

public sealed partial class HotelGalleryArt
{
    // The bed model is replaced when its kind or variant changes. Attach the cloth to
    // the actual Visual transform so it follows the model, including rotated studio beds.
    internal static void DressActiveBed(Transform bed, int room, bool houseStyle, bool used, bool occupied, Traveller traveller, GuestComfort service)
    {
        if (_hotel == null) return;
        var visual = bed.Find("Visual") ?? bed;
        Transform linen = null;
        foreach (Transform part in visual)
        {
            if (part.name.StartsWith("Status_HotelLinen_")) linen = part;
            if (part.name.StartsWith("Status_Made_") || part.name.StartsWith("Status_Rumpled_") || part.name.StartsWith("Status_Guest"))
                part.gameObject.SetActive(false);
        }
        if (linen == null) return;
        bool standard = houseStyle && linen.name == "Status_HotelLinen_1_0";
        bool wide = linen.name.StartsWith("Status_HotelLinen_3_");
        linen.gameObject.SetActive(!used && !standard);
        // These three baked parts are just the flat pillows, seams and folded runner.
        // Do not touch the frame, the upholstered headboard, or repair overlays.
        var baked = visual.Find("CombinedArt");
        if (baked != null)
            foreach (Transform part in baked)
                if (part.name is "Craft_Linen_FFF1DC" or "Craft_Linen_F4E7C9" or "Craft_Linen_CEA45E")
                    part.gameObject.SetActive(!used);
        // Personal items follow the bed transform in a studio design. Never
        // create the fixed luggage rack in place of the player's own furniture.
        if (occupied && !used && service != GuestComfort.None)
            SetVisitProp(visual,service);
        else if (occupied && !used && !(houseStyle && UsesTable(traveller)) && (standard || traveller != Traveller.Legacy))
            PersonalEffects(visual, traveller);
        if (!used && !standard) return;

        int style = RoomStyle(room);
        var accent = standard ? Accent(style) : linen.name.EndsWith("_2") ? Red
            : linen.name.EndsWith("_3") ? Blue : Green;
        var cover = used
            ? ReusableScene(visual, "Status_Rumpled_" + accent + (wide ? "_Wide" : ""),
                b => UnmadeBed(b, wide ? 1.5f : 1.38f, accent))
            : ReusableScene(visual, "Status_Made_" + style, b => MadeBed(b, style));
        cover.gameObject.SetActive(true);
    }

    private static void MadeBed(HotelDetailMesh b, int style)
    {
        var cloth = Accent(style);
        // End the coverlet below the original pillows. The old, worn core is visible.
        b.Oval(Ivory, 0, .688f, .18f, 1.393f, .143f, .231f, exponent: .55f, sides: 12);
        b.Oval(cloth, 0, .707f, -.551f, 1.482f, .092f, .569f, exponent: .34f, sides: 16);
        for (int s = -1; s <= 1; s += 2)
        {
            b.Oval(Ivory, s * .312f, .698f, .58f, .58f, .211f, .445f, 0, -8, .58f, 12);
            b.Box(cloth, s * .737f, .554f, -.551f, .045f, .327f, .55f);
            b.Box(GoldThread, s * .737f, .415f, -.551f, .052f, .036f, .55f);
            b.Inlay(GoldThread, 0, .758f, -.551f + s * .203f, 1.322f, .024f);
        }
        switch (style)
        {
            case 0:
                for (int i = -2; i <= 2; i++)
                    b.Inlay(GoldThread, .247f * i, .759f, -.55f, .104f, .104f, 45);
                break;
            case 1:
                for (int s = -1; s <= 1; s += 2)
                {
                    b.Inlay(Ivory, s * .434f, .762f, -.55f, .064f, .489f);
                    b.Inlay(Ivory, s * .516f, .762f, -.55f, .026f, .489f);
                }
                b.Loop(Ivory, new Vector3(0, .76f, -.55f), .116f, .116f, .022f, flat: true, steps: 10);
                break;
            case 2:
                for (int s = -1; s <= 1; s += 2)
                    b.Inlay(Ivory, s * .29f, .76f, -.55f, .16f, .16f, 45);
                b.Inlay(GoldThread, 0, .76f, -.55f, .219f, .219f, 45);
                b.Inlay(cloth, 0, .763f, -.55f, .105f, .105f, 45);
                break;
            default:
                for (int i = -1; i <= 1; i++)
                {
                    b.Inlay(Ivory, .329f * i, .761f, -.551f, .062f, .214f, -45);
                    b.Inlay(Ivory, .329f * i, .762f, -.551f, .062f, .214f, 45);
                }
                break;
        }
    }

    // Two triangles between successive folds. The seam normals follow the cloth,
    // including the turn over the exposed foot of the mattress.
    private static void ClothPanel(HotelDetailMesh b, Finish cloth, Vector3 a, Vector3 c, Vector3 d, Vector3 e)
    {
        b.Face(cloth, a, c, d);
        b.Face(cloth, a, d, e);
    }

    private static void UnmadeBed(HotelDetailMesh b, float width, Finish trim)
    {
        float half = width * .5f;
        b.Oval(Travertine, 0, .656f, -.04f, width - .032f, .084f, 1.714f, exponent: .34f, sides: 16);
        // The top edge is pulled diagonally down. Each seam has a different height
        // and the folded cuff turns back on itself, leaving the sheet visible.
        Vector3 Fold(int i, int j)
        {
            float t = i / 10f;
            float x = Mathf.Lerp(-half, half, t);
            float r = i % 2 == 0 ? .01f : .11f;
            float edge = Mathf.Lerp(.264f, -.39f, t) + .088f * Mathf.Sin(i * 1.53f);
            return j switch
            {
                0 => new Vector3(x * 1.02f, .346f + .25f * t + .56f * r, -1.016f - r * .47f),
                1 => new Vector3(x * 1.026f, .661f + .31f * r, -1.006f),
                2 => new Vector3(x * 1.017f, .742f + r, -.814f + .083f * Mathf.Sin(i)),
                3 => new Vector3(x - .044f, .777f + .44f * r, Mathf.Lerp(-.814f, edge, .42f)),
                4 => new Vector3(x + .02f, .743f + r, edge - .12f),
                5 => new Vector3(x, .817f + r, edge),
                6 => new Vector3(x, .696f, edge + .054f),
                _ => default
            };
        }
        for (int i = 0; i < 10; i++)
        for (int j = 0; j < 6; j++)
        {
            var fabric = j is 0 or 1 or 4 ? trim : j == 5 ? GoldThread : Ivory;
            ClothPanel(b, fabric, Fold(i,j), Fold(i,j+1), Fold(i+1,j+1), Fold(i+1,j));
        }
        for (int side = 0; side <= 10; side += 10)
        for (int j = 1; j < 6; j++)
        {
            Vector3 a = Fold(side,j), c = Fold(side,j+1);
            Vector3 lowA = new Vector3(a.x, .638f, a.z), lowC = new Vector3(c.x, .638f, c.z);
            if (side == 0) ClothPanel(b, Ivory, a, lowA, lowC, c);
            else ClothPanel(b, Ivory, a, c, lowC, lowA);
        }
        b.At(-.253f, .78f, .53f, -18);
        b.Oval(Ivory, 0, 0, 0, .655f, .213f, .431f, -6, -11, .52f, 12);
        b.At(.381f, .806f, .182f, 35);
        b.Oval(Ivory, 0, 0, 0, .649f, .227f, .44f, 9, 4, .55f, 12);
        b.Box(trim, .22f, .132f, 0, .051f, .02f, .352f, roll: 9);
    }

    internal static void TurnProps(Transform room, out Transform towel, out Transform marks)
    {
        towel = ReusableScene(room, "RoundTowel", BathTowel);
        marks = ReusableScene(room, "RoundFootprints", SlippersAndPrints);
    }

    private static void UsedTowels(HotelDetailMesh b)
    {
        BathTowel(b);
        SlippersAndPrints(b);
    }

    private static void BathTowel(HotelDetailMesh b)
    {
        // The towel has a double woven hem, a bunched corner and a visible underside.
        b.At(.693f, .071f, .19f, -31);
        for (int i = 0; i < 5; i++)
        {
            float x = (i - 2) * .135f;
            float h = i == 1 ? .177f : i == 4 ? .113f : .063f;
            float z = Mathf.Sin(i * 1.61f) * .061f;
            b.Oval(Ivory, x, h / 2, z, .209f, h, .83f, exponent: .52f, sides: 8);
            b.Box(Blue, x, h * .946f, z - .277f, .136f, .025f, .067f);
        }
        b.At(.458f, .113f, .442f, -56);
        b.Oval(Ivory, 0, .059f, 0, .435f, .155f, .345f, -8, -11, .57f, 8);
    }

    private static void SlippersAndPrints(HotelDetailMesh b)
    {
        // Abandoned slippers and two separate trails of heel and sole prints.
        for (int s = -1; s <= 1; s += 2)
        {
            b.At(-.277f + s * .161f, .067f, -.458f - .126f * s, 18 - s * 35);
            b.Oval(Oak, 0, .023f, 0, .182f, .04f, .391f, exponent: .68f, sides: 8);
            b.Oval(Ivory, 0, .068f, .066f, .191f, .092f, .189f, exponent: .62f, sides: 8);
            b.Box(Blue, 0, .113f, .038f, .155f, .014f, .037f);
            for (int i = 0; i < 2; i++)
            {
                b.At(.598f + .103f * s - .304f * i, .063f, -.54f - .466f * i - .106f * s, 29 - s * 9);
                b.Oval(Walnut, 0, 0, -.052f, .106f, .012f, .16f, sides: 8);
                b.Oval(Walnut, 0, 0, .101f, .081f, .012f, .081f, sides: 6);
            }
        }
    }

    private static void Housekeeping(HotelDetailMesh b)
    {
        UsedTowels(b);
        b.At(.879f, .062f, -.58f, -15);
        b.Turn(Blue, Vector3.zero, Vector3.up, 12,
            .173f, 0, .22f, .364f, .185f, .364f, .16f, .292f, 0, .291f);
        b.Turn(GoldThread, Vector3.zero, Vector3.up, 12, .221f, .303f, .228f, .348f);
        b.Loop(Oak, new Vector3(0, .33f, 0), .214f, .192f, .025f, arch: true, steps: 8);
        b.Box(Oak, -.117f, .744f, .063f, .052f, 1.102f, .052f, roll: 18);
        b.Oval(Ivory, -.021f, .327f, .064f, .278f, .107f, .209f, exponent: .53f, sides: 8);
    }
}
