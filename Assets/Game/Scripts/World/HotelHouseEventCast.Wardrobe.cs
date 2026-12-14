using UnityEngine;
using static HotelCharacterArt;

public sealed partial class HotelHouseEventCast
{
    private static Material Cloth(string colour) => HotelSurfaceLibrary.For("Fabric", HotelVisualStyle.C(colour));
    private static Material Brass => HotelSurfaceLibrary.For("Brass", HotelVisualStyle.C("#D8B56D"));
    private static Material China => HotelSurfaceLibrary.For("Plain", HotelVisualStyle.C("#FFF0D4"));
    private static Material Ink => HotelSurfaceLibrary.For("Plain", HotelVisualStyle.C("#212629"));
    private static Material Jade => Cloth("#28655B");
    private static Material Berry => Cloth("#964E43");

    private sealed class Outfit
    {
        private static readonly string[] Fabrics =
        {
            "#1F334C", "#43897F", "#754D31", "#735280", "#4E677D",
            "#964E43", "#28655B", "#B46C5D", "#665B83"
        };
        private static readonly string[] Hair =
        {
            "#75401F", "#815037", "#512F22", "#332B28", "#867060",
            "#75401F", "#512F22", "#867060", "#815037"
        };
        private static readonly Vector3[] Coat =
        {
            new(0, -.054f, 0), new(.245f, -.049f, .159f), new(.271f, .015f, .189f),
            new(.265f, .203f, .186f), new(.284f, .399f, .198f), new(.252f, .501f, .177f),
            new(.195f, .549f, .14f), new(.117f, .586f, .101f), new(0, .598f, 0)
        };

        private readonly int _slot;
        private readonly string _id;
        private readonly bool _tea, _lead;
        private readonly Material _coat, _ribbon;
        private Material _skin;

        internal Outfit(int kind, int slot)
        {
            _slot = slot;
            _lead = slot == 0;
            _tea = kind == Tea;
            _id = (_tea ? "Tea_" : "Music_") + slot;
            _coat = _tea && _lead ? Cloth("#F4E7C9") : Cloth(Fabrics[slot]);
            _ribbon = _lead ? (_tea ? Jade : Berry)
                : slot % 3 == 0 ? Cloth("#D1AF6B") : slot % 2 == 0 ? Berry : Cloth("#1F334C");
        }

        internal void Dress(Transform body, Transform head)
        {
            var portrait = head.Find("Face").GetComponent<MeshRenderer>();
            // HotelCastModel.Portrait starts with the face and hair submeshes.
            // Swap just this renderer's palette, leaving the resident cast intact.
            var palette = portrait.sharedMaterials;
            _skin = palette[0];
            palette[1] = HotelSurfaceLibrary.For("Plain", HotelVisualStyle.C(Hair[_slot]));
            portrait.sharedMaterials = palette;
            HotelCastMesh.Attach(body, _id + "_Coat", Jacket);
            if (_lead && !_tea)
            {
                var curls = Joint(head, "Pompadour", Vector3.zero);
                HotelCastMesh.Attach(curls, "Music_Pompadour", m =>
                {
                    m.Oval(palette[1], new Vector3(-.033f, .334f, .135f),
                        new Vector3(.532f, .219f, .318f), new Vector3(0, -22, 17), 16);
                    m.Oval(palette[1], new Vector3(.06f, .413f, .19f),
                        new Vector3(.278f, .159f, .223f), new Vector3(0, -13, 26), 14);
                    for (int s = -1; s <= 1; s += 2)
                        m.Oval(Brass, new Vector3(s * .371f, -.093f, .045f), Vector3.one * .046f);
                });
                return;
            }
            var hat = Joint(head, _lead ? "TeaToque" : "OccasionHat", Vector3.zero);
            HotelCastMesh.Attach(hat, _id + "_Hat", Headwear, false);
        }

        private void Jacket(HotelCastMesh m)
        {
            m.Profile(_coat, Coat);
            var shirt = Cloth("#FFF0D4");
            m.Panel(shirt, Coat, .19f, -.031f, .031f, .544f, -.14f, .14f, .008f);
            m.Panel(_ribbon, Coat, .178f, -.019f, .012f, .499f, -.204f, -.122f, .014f);
            m.Panel(_ribbon, Coat, .178f, -.012f, .019f, .499f, .122f, .204f, .014f);
            if (_lead && _tea)
            {
                m.Profile(Jade, new Vector3(.278f, .098f, .195f), new Vector3(.274f, .19f, .197f));
                m.Panel(Jade, Coat, -.032f, -.202f, .202f, .157f, -.149f, .149f, .011f);
                m.Panel(Brass, Coat, .155f, -.186f, .186f, .17f, -.187f, .187f, .02f);
            }
            else
            {
                m.Box(_ribbon, new Vector3(0, .141f, -.181f), new Vector3(.284f, .059f, .021f));
                m.Box(Brass, new Vector3(0, .141f, -.199f), new Vector3(.057f, .046f, .018f));
                for (int i = 0; i < 2; i++) m.Oval(Brass, new Vector3(0, .058f + i * .085f, .19f), Vector3.one * .033f);
            }
            if (_lead || _slot % 2 == 0)
            {
                for (int s = -1; s <= 1; s += 2)
                    m.Oval(_ribbon, new Vector3(s * .059f, .425f, .206f), new Vector3(.12f, .093f, .067f),
                        new Vector3(0, 0, s * 13));
                m.Oval(Brass, new Vector3(0, .425f, .231f), Vector3.one * .053f);
            }
            else
            {
                m.Oval(_ribbon, new Vector3(0, .462f, .119f), new Vector3(.429f, .127f, .221f), sides: 14);
                Flower(m, new Vector3(.127f, .432f, .204f), shirt);
            }
            if (_lead)
                m.Panel(Brass, Coat, .338f, -.205f, -.137f, .366f, -.204f, -.136f, .023f);
        }

        private void Headwear(HotelCastMesh m)
        {
            if (_slot % 2 == 0)
            {
                var felt = _lead ? China : _coat;
                m.Profile(felt, new Vector3(0, .265f, 0), new Vector3(.354f, .265f, .323f),
                    new Vector3(.346f, .432f, .318f), new Vector3(.302f, .468f, .269f), new Vector3(0, .472f, 0));
                m.Profile(_ribbon, new Vector3(.366f, .273f, .333f), new Vector3(.362f, .335f, .333f));
                if (!_lead) m.Oval(felt, new Vector3(0, .267f, 0), new Vector3(.903f, .049f, .821f), sides: 22);
                m.Oval(Brass, new Vector3(-.187f, .307f, .286f), Vector3.one * .068f);
            }
            else
            {
                m.Oval(_ribbon, new Vector3(.234f, .309f, -.018f), new Vector3(.319f, .119f, .303f), new Vector3(0, 0, -34));
                m.Oval(_coat, new Vector3(.243f, .347f, -.038f), new Vector3(.273f, .159f, .253f), new Vector3(0, 0, -34));
                Flower(m, new Vector3(.295f, .361f, .075f), China);
                if (!_tea) m.Oval(_ribbon, new Vector3(.303f, .472f, -.024f), new Vector3(.065f, .273f, .111f),
                    new Vector3(-27, 0, -18));
            }
        }

        private static void Flower(HotelCastMesh m, Vector3 centre, Material fabric)
        {
            for (int i = 0; i < 5; i++)
            {
                float a = i * Mathf.PI * .4f;
                m.Oval(fabric, centre + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * .036f,
                    new Vector3(.055f, .055f, .037f), sides: 8);
            }
            m.Oval(Brass, centre + Vector3.forward * .021f, Vector3.one * .046f);
        }

        internal void Sleeve(Transform upper, Transform lower, Transform hand, bool piano)
        {
            HotelCastMesh.Attach(upper, _id + "_Shoulder", mesh =>
                mesh.Oval(_coat, Vector3.down * .121f, new Vector3(.162f, .365f, .175f), sides: 12));
            HotelCastMesh.Attach(lower, _id + "_Cuff", mesh =>
            {
                mesh.Oval(_coat, Vector3.down * .093f, new Vector3(.146f, .308f, .157f));
                mesh.Profile(China, new Vector3(.062f, -.231f, .067f), new Vector3(.073f, -.169f, .074f));
                mesh.Profile(Brass, new Vector3(.073f, -.184f, .074f), new Vector3(.076f, -.167f, .076f));
            });
            HotelCastMesh.Attach(hand, _id + "_Hands", mesh =>
            {
                var surface = _tea && _lead ? China : _skin;
                mesh.Oval(surface, Vector3.zero, piano ? new Vector3(.157f, .092f, .117f) : Vector3.one * .131f);
                if (piano)
                    for (int i = -1; i <= 1; i++)
                        mesh.Oval(surface, new Vector3(.042f * i, -.026f, .058f), new Vector3(.048f, .065f, .081f));
                else mesh.Oval(surface, new Vector3(0, .03f, .046f), Vector3.one * .062f);
            });
        }
    }

    private static void Cup(HotelCastMesh m)
    {
        m.Profile(China, new Vector3(0, -.058f, 0), new Vector3(.044f, -.056f, .044f),
            new Vector3(.068f, .006f, .068f), new Vector3(.072f, .056f, .072f));
        m.Profile(Brass, new Vector3(.073f, .046f, .073f), new Vector3(.074f, .058f, .074f));
        m.Oval(Cloth("#754D31"), Vector3.up * .047f, new Vector3(.14f, .011f, .14f), sides: 16);
        m.Loop(China, new Vector3(.084f, .008f, 0), .035f, .037f, .009f);
        m.Profile(Jade, new Vector3(.067f, -.003f, .067f), new Vector3(.07f, .013f, .07f));
    }

    private static void ServingTray(HotelCastMesh m)
    {
        m.Profile(Brass, new Vector3(0, -.015f, 0), new Vector3(.211f, -.014f, .211f),
            new Vector3(.232f, .018f, .232f), new Vector3(.23f, .024f, .23f), new Vector3(0, .012f, 0));
        m.Oval(China, new Vector3(0, .112f, -.035f), new Vector3(.211f, .209f, .181f), sides: 16);
        m.Oval(Jade, new Vector3(0, .209f, -.035f), new Vector3(.152f, .043f, .141f));
        m.Oval(Brass, new Vector3(0, .239f, -.035f), Vector3.one * .047f);
        m.Loop(China, new Vector3(-.109f, .117f, -.035f), .064f, .073f, .016f);
        m.Bar(China, new Vector3(.067f, .081f, -.035f), new Vector3(.163f, .177f, -.035f), .026f);
        for (int s = -1; s <= 1; s += 2)
        {
            var point = new Vector3(s * .061f, .052f, .113f);
            m.Oval(s == 1 ? Berry : Jade, point, new Vector3(.105f, .064f, .105f));
            m.Oval(China, point, new Vector3(.109f, .016f, .109f));
        }
    }

    private static void Programme(HotelCastMesh m)
    {
        m.Box(Berry, Vector3.zero, new Vector3(.292f, .222f, .019f));
        m.Box(China, Vector3.zero, new Vector3(.262f, .196f, .025f));
        m.Box(Brass, Vector3.zero, new Vector3(.014f, .226f, .034f));
        for (int s = -1; s <= 1; s += 2)
        {
            for (int i = 0; i < 4; i++)
                m.Box(Ink, new Vector3(-.072f, .054f - .033f * i, s * .015f), new Vector3(.082f, .008f, .004f));
            m.Oval(Ink, new Vector3(.049f, -.035f, s * .015f), new Vector3(.043f, .035f, .013f));
            m.Box(Ink, new Vector3(.066f, .007f, s * .015f), new Vector3(.011f, .084f, .004f));
            m.Box(Ink, new Vector3(.086f, .039f, s * .015f), new Vector3(.044f, .014f, .004f), new Vector3(0, 0, -20));
        }
    }
}
