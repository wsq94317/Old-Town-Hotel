using UnityEngine;
using static HotelDetailMesh.Finish;
using Finish = HotelDetailMesh.Finish;

public sealed partial class HotelGalleryArt
{
    // Pair rooms across the hall, then advance down the wing. Stable across saves,
    // camera changes and construction, without consuming the simulation's RNG.
    private static int RoomStyle(int room) =>
        ((room % 100 - 1) / 2 + (room % 2 == 0 ? 2 : 0) + room / 100 - 2) & 3;

    private static Finish Accent(int style) => style switch
    {
        0 => Green, 1 => Blue, 2 => Claret, _ => Plum
    };

    private void InstallRoomScenes(RoomSceneBinder room)
    {
        Transform shell = room.transform.Find("RevivalArchitecture");
        Transform ruins = room.transform.Find("RevivalRuins");
        if (shell == null || ruins == null) return;
        if (!room.TryGetComponent<HotelRoomAtmosphere>(out var state))
            state = room.gameObject.AddComponent<HotelRoomAtmosphere>();

        int number = room.RoomNumber;
        int style = RoomStyle(number);
        float back = -HotelFloorPlan.LocalDoorSide(room.transform);
        var roomArt = Child(shell, Gallery);
        _roots.Add(roomArt.gameObject);
        roomArt.localScale = new Vector3(1, 1, back);
        var entry = Batch(roomArt, "ParcelShelf_" + style, b => RoomEntry(b, style), reuse: true);
        entry.name = "ParcelShelf"; // Retain the public scene path while sharing the mesh by style.

        var damage = Child(ruins, Gallery);
        _roots.Add(damage.gameObject);
        int index = number % 100 - 1 + (number / 100 - 2) * 2;
        var theme = (RuinTheme)(index % 5);
        damage.localScale = new Vector3((index / 5 & 1) == 0 ? 1 : -1, 1, back);
        var wreckage = Batch(damage, "Ruins_" + theme, b => DrawRuin(b, theme), reuse: true, shadows: true);

        (string curtain, string wall) = style switch
        {
            0 => ("#357469", "#9EB49C"),
            1 => ("#455F84", "#ACC3CA"),
            2 => ("#843E3C", "#D6B398"),
            _ => ("#775580", "#C4B0AC")
        };
        state.Install(roomArt, entry, wreckage.transform, HotelVisualStyle.C(curtain), HotelVisualStyle.C(wall));
    }

    // Only create props a room has actually used. A later stay toggles the very
    // same renderer, and every room using the same props shares its vertex buffer.
    private static Transform ReusableScene(Transform parent, string id, System.Action<HotelDetailMesh> draw)
    {
        if (_hotel == null) return null;
        var existing = parent.Find(id);
        return existing != null ? existing : _hotel.Batch(parent, id, draw, reuse: true).transform;
    }

    internal static Transform WorkFloor(Transform parent) =>
        ReusableScene(parent, "StrippedFloor", StrippedFloor);

    internal static Transform GuestClues(Transform parent, RoomSimState state, Traveller traveller)
    {
        switch (state)
        {
            case RoomSimState.Occupied: return Luggage(parent, traveller);
            case RoomSimState.Dirty: return ReusableScene(parent, "UsedTowels", UsedTowels);
            case RoomSimState.Cleaning: return ReusableScene(parent, "Housekeeping", Housekeeping);
            case RoomSimState.AwaitingInspection: return ReusableScene(parent, "FreshLinen", FreshLinen);
            default: return null;
        }
    }

    private static void RoomEntry(HotelDetailMesh b, int style)
    {
        // Leave the original furniture anchor footprints and doorway clearance untouched.
        var fabric = Accent(style);
        b.Box(Walnut, -2.03f, .47f, -1.74f, .48f, .83f, .88f);
        b.Box(Oak, -2.03f, .89f, -1.74f, .56f, .09f, .94f);
        for (int i = 0; i < 3; i++)
        {
            b.Box(Oak, -1.77f, .22f + .24f * i, -1.74f, .06f, .21f, .78f);
            b.Box(Brass, -1.718f, .22f + .24f * i, -1.74f, .048f, .057f, .26f);
        }
        b.At(-2, .94f, -1.73f, 90);
        b.Inlay(fabric, 0, 0, 0, .76f, .4f);
        switch (style)
        {
            case 0: // Garden room. A glazed planter and the pressed-leaf album.
                b.Box(Paper, .2f, .032f, 0, .29f, .053f, .28f, 9);
                b.Box(Green, .2f, .068f, 0, .31f, .026f, .29f, 9);
                b.Inlay(Brass, .2f, .084f, 0, .1f, .1f, 54);
                b.Turn(Malachite, new Vector3(-.18f, 0, 0), Vector3.up, 8, .105f, 0, .146f, .17f, 0, .175f);
                for (int i = -1; i <= 1; i++)
                    b.Oval(Green, -.18f + .1f * i, .29f, .03f * i, .135f, .37f, .16f, i * -40, sides: 8);
                break;
            case 1: // The blue rooms have a porcelain jug and two matching cups.
                b.Turn(Sky, new Vector3(-.19f, 0, 0), Vector3.up, 10,
                    .1f, 0, .153f, .18f, .07f, .34f, .111f, .405f, .069f, .405f, .063f, .34f);
                b.Loop(Blue, new Vector3(-.305f, .24f, 0), .08f, .107f, .022f, steps: 10);
                for (int i = -1; i <= 1; i += 2)
                    b.Turn(Paper, new Vector3(.19f, 0, i * .108f), Vector3.up, 8,
                        .093f, .01f, .043f, .031f, .065f, .151f, .046f, .152f, 0, .12f);
                break;
            case 2: // A short row of leather-bound books held by brass bookends.
                for (int i = -2; i <= 2; i++)
                {
                    float h = .25f + .04f * ((i + 3) % 3);
                    b.Box(i % 2 == 0 ? Claret : Oak, i * .114f, h / 2, 0, .102f, h, .24f);
                    b.Box(Paper, i * .114f, h, 0, .079f, .012f, .217f);
                    b.Box(Brass, i * .114f, .2f, -.123f, .081f, .032f, .009f);
                }
                for (int s = -1; s <= 1; s += 2)
                    b.Box(Brass, .287f * s, .109f, 0, .021f, .22f, .244f);
                break;
            default: // The mauve rooms have a fluted vase of cut flowers.
                b.Turn(Brass, Vector3.zero, Vector3.up, 8,
                    .137f, 0, .08f, .054f, .18f, .227f, .091f, .316f, .125f, .345f, 0, .346f);
                for (int i = -1; i <= 1; i++)
                {
                    b.Box(Green, i * .069f, .392f, .032f * i, .021f, .23f, .021f, roll: -25 * i);
                    b.Oval(i == 0 ? Paper : Red, i * .129f, i == 0 ? .534f : .454f, .061f * i,
                        .223f, .17f, .196f, sides: 8);
                }
                break;
        }
        b.At(0, 0, 0);
        b.Box(Walnut, 1.88f, .48f, -1.58f, .71f, .089f, 1.13f);
        for (int i = -1; i <= 1; i += 2)
            for (int d = -1; d <= 1; d += 2)
                b.Box(Oak, 1.88f + i * .23f, .26f, -1.58f + .43f * d, .071f, .44f, .078f, roll: 11 * d);
        b.Oval(fabric, 1.88f, .582f, -1.58f, .711f, .138f, 1.119f, exponent: .4f, sides: 12);
        for (int s = -1; s <= 1; s += 2)
        {
            b.Inlay(Brass, 1.88f, .655f, -1.58f + .4f * s, .56f, .037f);
            b.Inlay(Walnut, s * 2.15f, .052f, -.23f, .055f, 3.96f);
            b.Inlay(Walnut, 0, .052f, -.23f + s * 1.96f, 4.22f, .044f);
        }
        b.Inlay(Brass, 1.88f, .655f, -1.58f, .16f, .16f, 45);
    }

    private static void GuestCase(HotelDetailMesh b)
    {
        // Rest an open leather case on the padded stand. A raised lid, brass edges,
        // folded clothes and a travel tag make it legible even from above.
        b.At(1.83f, .655f, -1.58f, 90);
        b.Box(Claret, 0, .105f, 0, .964f, .211f, .617f, bevel: true);
        b.Box(Brass, 0, .215f, 0, .971f, .035f, .621f);
        b.Box(Walnut, 0, .236f, 0, .884f, .023f, .546f);
        b.Box(Claret, 0, .511f, .294f, .962f, .638f, .119f, bevel: true);
        b.Box(Brass, 0, .524f, .229f, .897f, .555f, .021f);
        b.Box(Red, 0, .525f, .212f, .83f, .504f, .023f);
        b.Box(Paper, .14f, .573f, .191f, .375f, .213f, .024f, roll: 14);
        b.Box(Claret, 0, .395f, .172f, .874f, .176f, .038f);
        b.Box(GoldThread, 0, .474f, .152f, .866f, .022f, .031f);
        b.Oval(Ivory, -.159f, .301f, -.02f, .462f, .144f, .376f, exponent: .34f);
        b.Oval(Blue, -.17f, .419f, -.03f, .473f, .141f, .386f, exponent: .35f);
        b.Inlay(Paper, -.173f, .494f, -.022f, .095f, .337f);
        b.Oval(GoldThread, .245f, .31f, -.044f, .305f, .16f, .42f, exponent: .4f);
        b.Box(Walnut, 0, .113f, -.404f, .249f, .066f, .044f);
        for (int side = -1; side <= 1; side += 2)
        {
            b.Box(Brass, side * .3f, .168f, -.324f, .109f, .112f, .038f);
            b.Box(Walnut, side * .122f, .116f, -.354f, .032f, .037f, .131f);
        }
    }

    private static void GuestJacket(HotelDetailMesh b)
    {
        b.At(-.132f, .76f, -.6f, -19);
        b.Oval(Claret, 0, .049f, 0, .49f, .139f, .57f, exponent: .38f);
        for (int side = -1; side <= 1; side += 2)
        {
            b.Oval(Red, side * .277f, .095f, .056f, .182f, .125f, .482f, side * -13, sides: 10);
            b.Inlay(Ivory, side * .071f, .126f, .167f, .073f, .149f, side * 37);
        }
        b.Inlay(GoldThread, 0, .12f, -.071f, .019f, .297f);
    }

    internal static Transform RepairNotice(Transform parent) =>
        ReusableScene(parent, "RepairNotice", RepairBarrier);

    private static void RepairBarrier(HotelDetailMesh b)
    {
        // The threshold is reserved for access in all room designs. The striped
        // board and repair case are a single decoration, never a physical obstacle.
        b.At(0, .06f, -1.61f, -7);
        for (int side = -1; side <= 1; side += 2)
        {
            b.Box(Walnut, side * .598f, .46f, 0, .113f, .92f, .12f);
            b.Box(Ink, side * .598f, .052f, 0, .207f, .105f, .581f);
            b.Box(Brass, side * .598f, .886f, 0, .145f, .09f, .149f);
        }
        b.Box(Ink, 0, .687f, 0, 1.718f, .341f, .18f, bevel:true);
        b.Box(GoldThread, 0, .69f, 0, 1.65f, .29f, .19f);
        for (int step = -3; step <= 3; step++)
            b.Box(Ink, step * .224f, .69f, 0, .10f, .305f, .197f, roll: -32);
        b.Box(Red, 0, .74f, 0, .441f, .441f, .225f, roll: 45, bevel:true);
        b.Box(Ivory, 0, .815f, 0, .071f, .194f, .232f);
        b.Box(Ivory, 0, .618f, 0, .076f, .076f, .232f);
        // Repeat the chevrons on the top edge for a straight-down view.
        for (int i = -3; i <= 3; i++)
            if (i != 0) b.Inlay(GoldThread, i * .225f, .861f, 0, .13f, .158f, -16);
        b.At(.429f, .06f, -.972f, 13);
        b.Box(Red, 0, .156f, 0, .824f, .328f, .434f, bevel:true);
        b.Box(Ink, 0, .31f, 0, .847f, .055f, .443f);
        b.Box(Red, 0, .398f, 0, .814f, .125f, .422f, bevel:true);
        b.Box(Ink, 0, .549f, 0, .347f, .071f, .081f);
        for (int side = -1; side <= 1; side += 2)
        {
            b.Box(Brass, side * .27f, .317f, -.228f, .098f, .127f, .041f);
            b.Box(Ink, side * .144f, .491f, 0, .06f, .114f, .074f);
        }
    }

    private static void FreshLinen(HotelDetailMesh b)
    {
        b.At(1.88f, .657f, -1.58f, 90);
        for (int i = 0; i < 2; i++)
            b.Oval(Ivory, -.12f, .072f + i * .144f, 0, .612f, .15f, .47f, exponent: .43f, sides: 10);
        b.Box(Green, -.125f, .29f, 0, .088f, .026f, .438f);
        b.Box(Oak, .306f, .033f, -.01f, .277f, .037f, .404f);
        b.Inlay(Paper, .306f, .057f, -.01f, .242f, .356f);
        b.Box(Brass, .306f, .064f, .148f, .123f, .027f, .057f);
        for (int i = 0; i < 3; i++) b.Inlay(Green, .304f, .068f, -.1f + i * .081f, .153f, .019f);
    }
}
