using UnityEngine;
using static HotelDetailMesh.Finish;
using Finish = HotelDetailMesh.Finish;

public sealed partial class HotelGalleryArt
{
    private enum RuinTheme { Archive, Baths, TrunkRoom, BrokenBed, RoseWindow }

    // Each vignette is one shared mesh. Large broken silhouettes sit towards the
    // back, leaving the approach to the room centre clear for the housekeeping team.
    private static void DrawRuin(HotelDetailMesh b, RuinTheme theme)
    {
        switch (theme)
        {
            case RuinTheme.Archive:
                FallenArchive(b);
                SplitFloor(b, 1.36f, .455f, -8);
                break;
            case RuinTheme.Baths:
                RuinedBath(b);
                SplitFloor(b, -1.38f, -.911f, 7);
                break;
            case RuinTheme.TrunkRoom:
                OpenTrunk(b);
                SplitFloor(b, .166f, 1.02f, 14);
                break;
            case RuinTheme.BrokenBed:
                BrokenBed(b);
                SplitFloor(b, 1.26f, -.757f, -14);
                break;
            case RuinTheme.RoseWindow:
                FallenWindow(b);
                SplitFloor(b, -1.378f, -.73f, -9);
                break;
        }
    }

    private static void SplitFloor(HotelDetailMesh b, float x, float z, float yaw)
    {
        b.At(x, 0, z, yaw);
        // The saw-tooth edge is made of missing boards over exposed joists.
        for (int i = -1; i <= 1; i++)
        {
            float length = i == 0 ? 1.64f : 1.18f;
            b.Inlay(Ink, i * .309f, .052f, -.185f * i, .308f, length);
        }
        for (int i = -1; i <= 1; i++)
            b.Inlay(Walnut, -.051f * i, .059f, .341f * i, i == 0 ? .918f : .743f, .108f);
        b.Box(Oak, -.278f, .195f, .289f, 1.061f, .077f, .271f, 84, -12);
        b.Box(Walnut, .288f, .135f, -.462f, .726f, .078f, .242f, 102, 8);
        b.Box(Oak, .127f, .123f, .112f, .913f, .088f, .153f, 36, -5);
        Chips(b, -.532f, -.287f);
    }

    private static void Chips(HotelDetailMesh b, float x, float z)
    {
        for (int i = 0; i < 9; i++)
        {
            float r = .084f + .035f * i, a = i * 2.41f;
            float size = .09f + .059f * ((i + 1) % 3);
            b.Box(i % 3 == 0 ? Travertine : Stone, x + Mathf.Cos(a) * r,
                .079f + size * .098f, z + Mathf.Sin(a) * r, size, .074f, size * .57f, i * 41, i % 2 * 13);
        }
    }

    private static void StrippedFloor(HotelDetailMesh b)
    {
        SplitFloor(b, 1.175f, .932f, 0);
        b.At(-1.54f, .06f, .44f, 4);
        for (int i = 0; i < 4; i++)
        for (int j = -1; j <= 1; j++)
            b.Box(i % 2 == 0 ? Oak : Walnut, .229f * j, .053f + .102f * i, .033f * i,
                .211f, .097f, 2.25f - .053f * j, j * 2);
        for (int i = -1; i <= 1; i += 2)
            b.Box(Travertine, 0, .211f, .648f * i, .766f, .431f, .079f);
        b.At(-1.54f, 0, .44f, 4);
        Chips(b, .521f, 1.039f);
    }

    private static void BrokenBed(HotelDetailMesh b)
    {
        // A crumbling headboard, turned posts, exposed springs and three snapped
        // slats. The foot rail has fallen away, with a scrap of canopy caught on it.
        b.At(-.978f, .055f, .886f, -7);
        for (int s = -1; s <= 1; s += 2)
        {
            float h = s == -1 ? 1.39f : 1.148f;
            var p = new Vector3(.812f * s, 0, .949f);
            b.Turn(Walnut, p, Vector3.up, 8,
                .109f, 0, .109f, .375f, .071f, .459f, .071f, h, .109f, h + .056f, 0, h + .061f);
            b.Oval(Oak, p.x, h + .134f, p.z, .191f, .212f, .191f, sides: 8);
            b.Box(Walnut, s * .805f, .22f, .149f, 1.81f, .21f, .129f, 90, -7);
        }
        b.Box(Oak, 0, .491f, .949f, 1.649f, .16f, .132f, roll: -3);
        b.Box(Oak, 0, 1.104f, .949f, 1.68f, .159f, .194f, roll: -7);
        for (int i = -3; i <= 3; i++)
        {
            if (i == 1) continue;
            b.Box(Walnut, .191f * i, .782f - .014f * i, .945f, .091f, .561f - .015f * i,
                .081f, roll: i == 0 ? 24 : -3);
        }
        b.Inlay(Walnut, 0, .004f, .039f, 1.503f, 1.607f);
        for (int k = 0; k < 3; k++) b.Box(Oak, 0, .342f - k * .031f, .69f - k * .237f,
            1.528f, .086f, .18f, k * 2, -3);
        b.Box(Oak, -.453f, .224f, -.138f, .841f, .074f, .186f, 9, -16);
        b.Box(Oak, .522f, .206f, -.221f, .722f, .074f, .16f, -16, 21);
        b.Box(Oak, .031f, .166f, -.583f, 1.508f, .072f, .14f, -5, -7);
        b.Box(Walnut, -.061f, .139f, -.957f, 1.819f, .246f, .139f, -14, -3);
        for (int i = 0; i < 3; i++)
            b.Loop(Stone, new Vector3(.329f, .339f + i * .089f, .457f),
                .159f, .15f, .023f, flat: true, steps: 10);
        b.At(-1.31f, .055f, -.227f, 11);
        Vector3 Valance(int i, int j)
        {
            float x = -.528f + i * .132f;
            float fold = (i % 2) * .062f;
            return j switch
            {
                0 => new Vector3(x, .012f, -.556f - (i % 3) * .133f),
                1 => new Vector3(x, .024f + fold, -.317f),
                2 => new Vector3(x, .312f + fold - x * .09f, .186f + x * .294f),
                _ => new Vector3(x, .145f + fold, .532f + x * .267f)
            };
        }
        for (int i = 0; i < 8; i++)
        for (int j = 0; j < 3; j++)
            ClothPanel(b, Claret, Valance(i,j), Valance(i,j+1), Valance(i+1,j+1), Valance(i+1,j));
        b.At(1.19f, 0, 1.201f, -20);
        b.Box(Walnut, 0, .134f, 0, 1.328f, .148f, .322f, 12, 3);
        b.Box(Oak, -.041f, .247f, .023f, 1.081f, .097f, .194f, -16, 6);
        Chips(b, .298f, -.42f);
    }

    private static void RuinedBath(HotelDetailMesh b)
    {
        // The tessellated shell has a real hole where the glazed side has broken out.
        // Several old tiles remain along the pipe wall. The rest lie in the spill.
        b.At(.955f, 0, 1.349f);
        for (int i = -2; i <= 2; i++)
        for (int j = -2; j <= 2; j++)
        {
            if (i + j < -2 || i == 0 && j == 0 || i == 2 && j == 1) continue;
            b.Inlay((i+j)%2 == 0 ? Malachite : Travertine, i * .357f, .055f, j * .344f, .342f, .329f);
        }
        b.Box(Stone, 1.039f, .513f, 0, .149f, .929f, 1.729f);
        for (int i = -2; i <= 2; i++)
        for (int j = 0; j < 3; j++)
            if (j != 2 || i > 0)
                b.Box((i + j) % 3 == 0 ? Malachite : Sky, .948f, .218f + j * .31f,
                    i * .321f, .046f, .296f, .307f);

        b.At(-.894f, 0, 1.163f, 12);
        for (int s = -1; s <= 1; s += 2)
        for (int t = -1; t <= 1; t += 2)
            b.Box(Stone, s * .575f, .176f, t * .279f, .129f, .244f, .157f, roll: -17 * s);
        b.Oval(Ink, 0, .25f, 0, 1.774f, .129f, .879f, exponent: .63f, sides: 16);
        b.Oval(Malachite, 0, .293f, -.066f, 1.682f, .052f, .836f, exponent: .689f, sides: 16);
        Vector3 Lip(int i, int layer)
        {
            float a = i * Mathf.PI / 10f;
            float h = i == 13 || i == 18 ? .449f : .83f;
            float x = Mathf.Cos(a), z = Mathf.Sin(a);
            return layer switch
            {
                0 => new Vector3(.846f * x, .209f, .442f * z),
                1 => new Vector3(1.046f * x, h, .589f * z),
                2 => new Vector3(.911f * x, h, .467f * z),
                _ => new Vector3(.785f * x, .265f, .392f * z)
            };
        }
        for (int i = 0; i < 20; i++)
        {
            if (i >= 13 && i < 18) continue;
            for (int j = 0; j < 3; j++)
                ClothPanel(b, j == 0 ? Sky : Travertine,
                    Lip(i,j), Lip(i,j+1), Lip(i+1,j+1), Lip(i+1,j));
        }
        for (int i = 13; i <= 18; i += 5)
        {
            if (i == 13) ClothPanel(b, Stone, Lip(i,3), Lip(i,2), Lip(i,1), Lip(i,0));
            else ClothPanel(b, Stone, Lip(i,0), Lip(i,1), Lip(i,2), Lip(i,3));
        }
        // Exposed risers with one snapped branch.
        b.At(1.428f, .062f, 1.469f);
        for (int i = 0; i <= 1; i++)
        {
            float h = i == 0 ? 1.263f : .693f;
            b.Turn(Oak, new Vector3(i * .217f, 0, 0), Vector3.up, 8,
                .116f, 0, .116f, .116f, .069f, .116f, .069f, h, .101f, h, .101f, h+.093f, .056f, h+.093f);
        }
        b.Box(Oak, -.173f, 1.302f, 0, .41f, .145f, .149f, roll: -7);
        b.Box(Stone, -.376f, 1.237f, 0, .145f, .214f, .156f);
        b.At(.323f, 0, .03f, -26);
        b.Oval(Malachite, 0, .053f, 0, 1.961f, .023f, .935f, exponent: .89f, sides: 16);
        b.Oval(Malachite, .742f, .055f, .254f, 1.374f, .032f, .708f, sides: 12);
        b.Oval(Malachite, -.713f, .054f, .367f, .799f, .026f, .641f, sides: 10);
        for (int i = 0; i < 5; i++)
            b.Box(i % 2 == 0 ? Sky : Travertine, .83f - i * .24f, .107f, Mathf.Sin(i * 2.12f) * .364f,
                .288f, .064f, .245f, i * 38, i == 2 ? 14 : 0);
        Chips(b, 1.085f, -.174f);
    }

    private static void FallenArchive(HotelDetailMesh b)
    {
        // A cupboard has tipped onto its back. Most of the volumes are still wedged
        // between the shelves, with the rest spilling across the parquet.
        b.At(-1.038f, .059f, .822f, -13);
        b.Box(Walnut, 0, .086f, 0, 1.543f, .161f, 2.225f);
        for (int s = -1; s <= 1; s += 2)
            b.Box(Oak, s * .753f, .306f, .011f, .096f, .474f, 2.255f);
        for (int i = 0; i < 5; i++)
        {
            b.Box(Oak, 0, .299f, 1.066f - i * .534f, 1.45f, .451f, .079f, i == 3 ? 11 : 0);
            if (i >= 3) continue;
            for (int j = 0; j < 7 - i; j++)
            {
                float x = -.604f + .172f * j;
                float z = .815f - i * .534f;
                float h = .322f + .024f * ((i + j) % 3);
                var spine = (j + 2 * i) % 3 == 0 ? Claret : j % 2 == 0 ? Oak : Ink;
                b.Box(spine, x, .164f + h * .5f, z, .155f, h, .37f);
                b.Inlay(Travertine, x, .17f + h, z + .121f, .119f, .038f);
            }
        }
        b.At(.872f, .069f, 1.395f, 10);
        b.Box(Walnut, 0, .493f, 0, 1.172f, .998f, .157f, roll: -5);
        b.Box(Oak, 0, .491f, -.093f, 1.013f, .792f, .062f, roll: -5);
        b.Box(Stone, .339f, .501f, -.159f, .074f, .273f, .079f, roll: -5);
        for (int i = 0; i < 7; i++)
        {
            b.At(-1.684f + .415f * i, .061f, -.871f + Mathf.Cos(i * 2.66f) * .269f, i * 43);
            b.Box(i % 2 == 0 ? Claret : Ink, 0, .079f, 0, .313f, .145f, .442f);
            b.Box(Travertine, .042f, .08f, 0, .252f, .086f, .446f);
            b.Inlay(Stone, .017f, .159f, .062f, .179f, .106f);
        }
        b.At(-.11f, 0, -.13f);
        Chips(b, 0, .12f);
    }

    private static void OpenTrunk(HotelDetailMesh b)
    {
        b.At(-1.214f, .064f, 1.161f, -16);
        b.Box(Walnut, 0, .086f, 0, 1.491f, .145f, .791f);
        for (int s = -1; s <= 1; s += 2)
        {
            b.Box(Claret, .703f * s, .289f, 0, .107f, .514f, .849f);
            b.Box(Claret, 0, .289f, s * .393f, 1.425f, .523f, .097f);
            b.Box(Oak, .459f * s, .292f, -.446f, .108f, .539f, .052f);
            b.Box(Stone, .459f * s, .452f, -.479f, .119f, .123f, .051f);
        }
        b.Oval(Claret, 0, .936f, .491f, 1.541f, .886f, .211f, 0, 11, .41f, 12);
        b.Box(Oak, 0, .919f, .382f, 1.341f, .689f, .041f);
        b.Box(Walnut, 0, .922f, .352f, 1.153f, .519f, .046f);
        b.Box(Travertine, -.17f, .923f, .311f, .375f, .342f, .028f, roll: 11);
        b.Oval(Stone, -.119f, .412f, .005f, 1.17f, .297f, .629f, exponent: .6f, sides: 8);
        b.Box(Travertine, .096f, .586f, -.066f, .53f, .046f, .411f, 19, 5);
        for (int i = 0; i < 5; i++)
        {
            b.At(-1.671f + .371f * i, .061f, .203f - i * .273f, 33 * i);
            b.Inlay(Travertine, 0, 0, 0, .358f, .258f);
            b.Inlay(Claret, .101f, .005f, .064f, .066f, .073f);
            b.Inlay(Walnut, -.04f, .006f, -.051f, .157f, .013f);
        }
        b.At(1.371f, 0, -.26f, -8);
        b.Inlay(Claret, 0, .065f, -.461f, 1.154f, 1.941f);
        for (int i = -1; i <= 1; i += 2)
            b.Inlay(Travertine, i * .467f, .071f, -.461f, .046f, 1.907f);
        for (int i = 0; i < 8; i++)
            b.Inlay(Claret, -.501f + .143f * i, .064f, -1.469f, .121f, .238f + .107f * (i % 3));
        for (int i = 0; i < 3; i++)
        {
            b.At(1.364f, .311f, .161f + i * .51f, i * -8);
            b.Turn(i == 1 ? Stone : Claret, Vector3.zero, Vector3.right, 10, .253f, -.651f, .253f, .651f);
            for (int s = -1; s <= 1; s += 2)
                b.Turn(Walnut, new Vector3(.652f * s, 0, 0), s * Vector3.right, 10,
                    .254f, 0, .17f, .012f, .09f, .006f, 0, -.025f);
        }
    }

    private static void FallenWindow(HotelDetailMesh b)
    {
        // Fallen stained-glass fanlight. Leading spans the missing panes, with
        // chipped triangular pieces lying independently beside the empty sectors.
        b.At(.459f, 0, .673f, -19);
        b.Loop(Walnut, new Vector3(0, .146f, 0), 1.198f, 1.198f, .097f, flat: true, steps: 20);
        b.Loop(Oak, new Vector3(0, .146f, 0), .373f, .373f, .067f, flat: true, steps: 12);
        Vector3 Pane(int i, float r)
        {
            float a = i * Mathf.PI / 6;
            return new Vector3(Mathf.Cos(a) * r, .132f, Mathf.Sin(a) * r);
        }
        for (int i = 0; i < 12; i++)
        {
            var v = Pane(i, .757f);
            b.Box(Walnut, v.x, .144f, v.z, .876f, .088f, .071f, -i * 30);
            if (i == 5 || i == 8 || i == 9) continue;
            Finish glass = i % 3 == 0 ? Sky : i % 2 == 0 ? Claret : Malachite;
            ClothPanel(b, glass, Pane(i, .349f), Pane(i+1, .349f), Pane(i+1, 1.177f), Pane(i, 1.177f));
        }
        for (int i = 0; i < 9; i++)
        {
            b.At(-.75f + .316f * i, .072f, -.897f + .233f * Mathf.Sin(i * 1.63f), i * 41);
            b.Face(i % 3 == 0 ? Malachite : Sky, new Vector3(-.173f, 0, 0),
                new Vector3(-.053f, .019f, .309f), new Vector3(.127f, 0, -.043f));
        }
        b.At(-1.459f, .052f, 1.284f, 17);
        for (int s = -1; s <= 1; s += 2)
            b.Box(Walnut, .446f * s, .733f, 0, .121f, 1.442f, .171f, roll: -7);
        for (int i = 0; i < 4; i++)
            b.Box(Oak, -.077f + i * .051f, .141f + i * .398f, 0, .961f, .095f, .117f, roll: -4);
    }
}
