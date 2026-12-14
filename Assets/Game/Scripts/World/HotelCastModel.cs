using UnityEngine;
using static HotelCharacterArt;

/// <summary>Costume patterns for the hotel cast, dimensioned around the existing 1.57 m head pivot.</summary>
internal static class HotelCastModel
{
    internal enum Look { Manager, Desk, Linen, Inspector, Builder, Lin, Ochre, Harbour, Garden, Coral, Travel }

    internal static Look Choose(StaffRole role, bool guest, bool worker, int index)
    {
        if (worker) return Look.Builder;
        if (guest) return (Look)((int)Look.Ochre + Mathf.Abs(index % 5));
        return role switch
        {
            StaffRole.Reception => Look.Desk,
            StaffRole.Housekeeper => Look.Linen,
            StaffRole.Inspector => Look.Inspector,
            _ => Look.Manager
        };
    }

    private static Material Surface(string hex, string type = "Plain") =>
        HotelSurfaceLibrary.For(type, HotelVisualStyle.C(hex));

    private static readonly Vector3 FaceRadius = new Vector3(.355f, .365f, .327f);

    private readonly struct Expression
    {
        public readonly float jaw, spacing, width, height, tilt;
        public readonly float nose, smileWidth, smileLift, skew;
        public Expression(float jaw, float spacing, float width, float height, float tilt,
            float nose, float smileWidth, float smileLift, float skew = 0)
        {
            this.jaw = jaw;
            this.spacing = spacing;
            this.width = width;
            this.height = height;
            this.tilt = tilt;
            this.nose = nose;
            this.smileWidth = smileWidth;
            this.smileLift = smileLift;
            this.skew = skew;
        }

        public static Expression For(Look look) => look switch
        {
            Look.Manager   => new(.28f, .135f, .092f, .101f,  8, 1.16f, .062f, .021f, .008f),
            Look.Desk      => new(.15f, .142f, .098f, .113f, -6, .88f, .078f, .034f),
            Look.Linen     => new(.19f, .138f, .101f, .124f,  4, .87f, .061f, .027f),
            Look.Inspector => new(-.14f,.138f, .078f, .106f,  9, .96f, .043f, .008f, .004f),
            Look.Builder   => new(.34f, .135f, .082f, .091f,  3, 1.3f, .071f, .012f, .012f),
            Look.Lin       => new(-.15f,.129f, .1f,   .112f,  8, .79f, .055f, .022f, .003f),
            Look.Ochre     => new(.25f, .14f,  .088f, .087f, -7, 1.09f, .08f, .034f),
            Look.Harbour   => new(.29f, .129f, .086f, .099f,  7, 1.2f, .063f, .01f, -.011f),
            Look.Garden    => new(.07f, .14f,  .109f, .129f,  0, .82f, .034f, .009f),
            Look.Coral     => new(-.2f, .126f, .107f, .107f, 13, .84f, .062f, .019f, -.009f),
            _              => new(.23f, .138f, .084f, .086f, -6, 1.2f, .045f, .013f)
        };
    }

    private readonly struct Palette
    {
        public readonly Look look;
        public readonly Material skin, blush, hair, coat, trim, shirt, dark, shoes, brass, pupils, glint, lip;
        public bool Tourist => look >= Look.Ochre;

        public Palette(Look look)
        {
            this.look = look;
            var colours = look switch
            {
                Look.Manager   => ("#28655B", "#964E43", "#EFC29C", "#512F22"),
                Look.Desk      => ("#964E43", "#611919", "#C68E76", "#332B28"),
                Look.Linen     => ("#548C97", "#28655B", "#EFC29C", "#512F22"),
                Look.Inspector => ("#665B83", "#1F334C", "#DFA17E", "#332B28"),
                Look.Builder   => ("#CC8C29", "#4E677D", "#C68E76", "#332B28"),
                Look.Lin       => ("#964E43", "#28655B", "#EFC29C", "#332B28"),
                Look.Ochre     => ("#CC8C29", "#1F334C", "#DFA17E", "#75401F"),
                Look.Harbour   => ("#4E677D", "#CEA45E", "#BB805A", "#332B28"),
                Look.Garden    => ("#7E9B73", "#611919", "#EFC29C", "#815037"),
                Look.Coral     => ("#B46C5D", "#1F334C", "#C68E76", "#332B28"),
                _              => ("#1F334C", "#43897F", "#EFC29C", "#867060")
            };
            coat = Surface(colours.Item1, "Fabric");
            trim = Surface(colours.Item2, "Fabric");
            skin = Surface(colours.Item3);
            blush = Surface(colours.Item3 == "#EFC29C" ? "#EB9D83" : "#BE735B");
            hair = Surface(colours.Item4);
            shirt = Surface("#FFF0D4", "Fabric");
            dark = Surface("#30383B", "Fabric");
            shoes = Surface("#29282C");
            brass = Surface("#D8B56D", "Brass");
            pupils = Surface("#212629");
            glint = Surface("#FFFFFF");
            lip = Surface("#733833");
        }
    }

    // Identity is independent of roster position, instance ID and the run's random seed.
    // Existing staff keep their original faces. New hires use the shared portrait library.
    internal static Look EmployeeFace(StaffMember member)
    {
        string name = member.DisplayName;
        if (string.IsNullOrEmpty(name) || name == member.Role.ToString())
            return Choose(member.Role,false,false,0);
        int key = 0;
        foreach (char c in name) key = unchecked(key*31 + c);
        return ((key & int.MaxValue) % 5) switch
        {
            0 => Look.Ochre,
            1 => Look.Coral,
            2 => Look.Harbour,
            3 => Look.Travel,
            _ => Look.Garden
        };
    }

    internal static void Dress(HotelCharacterArt art, Look look, bool change = false, Look? identity = null)
    {
        var p = new Palette(look);
        var person = identity.HasValue && identity.Value != look ? new Palette(identity.Value) : p;
        string faceKey = person.look.ToString();
        Transform body = change ? art.transform.Find("Body") : Joint(art.transform, "Body", new Vector3(0, .64f, 0));
        Transform head = change ? body.Find("Head") : Joint(body, "Head", new Vector3(0, .94f, 0));
        string id = look.ToString();
        // StaffAgentWorldLabel follows this renderer when floors and shifts change.
        Transform face = change ? head.Find("Face") : Joint(head, "Face", Vector3.zero);
        HotelCastMesh.Attach(face, faceKey + "_Portrait", mesh => Portrait(mesh, person));
        HotelCastMesh.Attach(body, id + "_Tailoring", mesh => Tailoring(mesh, p));
        var eyes = change ? head.Find("Eyes") : Joint(head, "Eyes", new Vector3(0, -.016f, .303f));
        HotelCastMesh.Attach(eyes, faceKey + "_Eyes", mesh => Eyes(mesh, person), false);
        for (int side = -1; side <= 1; side += 2)
        {
            string prefix = side < 0 ? "Left" : "Right";
            int s = side;
            var arm = change ? body.Find(prefix + "Arm")
                : Joint(body, prefix + "Arm", new Vector3(side * .304f, .476f, 0));
            string sleeve = p.skin == person.skin ? id : id + "_" + faceKey;
            HotelCastMesh.Attach(arm, sleeve + "_" + prefix + "Sleeve", mesh => Sleeve(mesh, p, s, person.skin));
            if (change) continue;

            var grip = new Vector3(0, -.462f, .01f);
            Joint(arm, "Hand", grip);
            if (side > 0)
            {
                var tool = Joint(arm, "WorkTool", grip);
                HotelCastMesh.Attach(tool, id + "_Equipment", mesh => Equipment(mesh, p), false);
            }

            var leg = Joint(art.transform, prefix + "Leg", new Vector3(side * .131f, .645f, 0));
            var trouser = Joint(leg, "Trouser", Vector3.zero);
            HotelCastMesh.Attach(trouser, "Trouser", mesh => Trousers(mesh, p));
            var shoe = Joint(leg, "Shoe", new Vector3(0, -.545f, 0));
            HotelCastMesh.Attach(shoe, "Oxford", mesh => Oxford(mesh, p));
        }
        if (!change && look == Look.Linen)
        {
            var pad = Joint(art.transform, "MopPad", new Vector3(.4f, .05f, .22f));
            HotelCastMesh.Attach(pad, "MopPad", mesh =>
            {
                mesh.Oval(p.shirt, Vector3.zero, new Vector3(.37f, .098f, .21f));
                mesh.Oval(p.trim, new Vector3(0, .03f, 0), new Vector3(.32f, .078f, .18f));
                mesh.Oval(p.brass, new Vector3(0, .057f, 0), new Vector3(.084f, .077f, .084f));
            });
        }
    }

    private static void Portrait(HotelCastMesh m, Palette p)
    {
        var face = Expression.For(p.look);
        m.Oval(p.skin, Vector3.zero, FaceRadius * 2f, sides: 32, jaw: face.jaw);
        m.Oval(p.hair, new Vector3(0, .19f, -.059f), new Vector3(.745f, .45f, .67f), sides: 20);
        bool bob = p.look == Look.Inspector || p.look == Look.Lin || p.look == Look.Coral;
        bool curls = p.look == Look.Harbour || p.look == Look.Garden;
        bool glasses = p.look == Look.Inspector || p.look == Look.Travel;
        if (bob)
            m.Oval(p.hair, new Vector3(0, -.012f, -.168f), new Vector3(.75f, .53f, .453f), sides: 18);
        else
            m.Oval(p.hair, new Vector3(0, .038f, -.181f), new Vector3(.664f, .414f, .357f), sides: 18);
        if (p.look == Look.Linen || p.look == Look.Garden)
        {
            m.Oval(p.trim, new Vector3(0, .177f, -.315f), new Vector3(.296f, .255f, .15f));
            m.Oval(p.hair, new Vector3(0, .193f, -.383f), new Vector3(.291f, .263f, .223f), sides: 14);
            m.Bar(p.brass, new Vector3(-.147f, .134f, -.435f), new Vector3(.155f, .227f, -.468f), .012f);
            m.Oval(p.trim, new Vector3(.161f, .228f, -.471f), Vector3.one * .058f);
        }
        if (curls)
        {
            for (int i = 0; i < 10; i++)
            {
                float a = i * Mathf.PI * .2f;
                m.Oval(p.hair, new Vector3(.289f * Mathf.Cos(a), .207f + .02f * (i % 2), .248f * Mathf.Sin(a) - .028f),
                    new Vector3(.226f, .233f, .206f));
            }
        }
        else
        {
            // Asymmetric swept hairline keeps both eyebrows clear in the high camera.
            m.Oval(p.hair, new Vector3(-.095f, .225f, .207f), new Vector3(.467f, .181f, .206f),
                new Vector3(0, -14, 18), 16);
            m.Oval(p.hair, new Vector3(.216f, .191f, .157f), new Vector3(.274f, .16f, .214f),
                new Vector3(0, 28, -40), 14);
            if (p.look == Look.Manager || p.look == Look.Travel)
            {
                m.Oval(p.hair, new Vector3(-.068f, .321f, .145f), new Vector3(.48f, .208f, .294f),
                    new Vector3(0, -11, 14), 16);
                m.Oval(p.hair, new Vector3(.02f, .366f, .103f), new Vector3(.32f, .166f, .19f),
                    new Vector3(0, -10, 23), 14);
            }
        }

        for (int s = -1; s <= 1; s += 2)
        {
            m.Oval(p.skin, new Vector3(s * .344f, -.042f, .014f), new Vector3(.119f, .156f, .114f));
            m.Oval(p.blush, new Vector3(s * .368f, -.044f, .053f), new Vector3(.057f, .089f, .041f));
            m.Oval(p.hair, new Vector3(s * .315f, bob ? 0 : .084f, .083f),
                new Vector3(.114f, bob ? .365f : .197f, .153f), new Vector3(-12, 0, s * 7));
            if (p.look == Look.Lin || p.look == Look.Inspector)
                m.Oval(p.brass, new Vector3(s * .367f, -.123f, .041f), Vector3.one * .049f);

            if (p.look == Look.Garden || p.look == Look.Ochre)
            {
                for (int i = 0; i < 3; i++)
                    m.Paint(p.hair, FaceRadius, face.jaw, s * (.169f + i * .033f),
                        i == 1 ? -.113f : -.092f, .008f, .009f);
            }
            else if (p.look == Look.Lin || p.look == Look.Desk || p.look == Look.Coral || p.look == Look.Linen)
                m.Paint(p.blush, FaceRadius, face.jaw, s * .197f, -.108f, .044f, .022f);

            bool prominent = p.look == Look.Manager || p.look == Look.Builder;
            float raised = p.look == Look.Garden || p.look == Look.Harbour ? s * .014f : 0;
            float slope = p.look == Look.Inspector ? 9 : p.look == Look.Garden ? -13 : -5;
            m.Oval(p.hair, new Vector3(s * face.spacing, .092f + raised, .294f - raised * .2f),
                new Vector3(prominent ? .13f : .096f, prominent ? .037f : .024f, .025f),
                new Vector3(-14, s * 22, s * slope), 12);
            if (glasses)
            {
                m.Loop(p.brass, new Vector3(s * .138f, -.019f, .341f), .112f, .099f, .011f, s * 19);
                m.Bar(p.brass, new Vector3(s * .246f, -.008f, .304f), new Vector3(s * .364f, .009f, .042f), .009f);
            }
        }
        if (glasses) m.Bar(p.brass, new Vector3(-.035f, -.014f, .376f), new Vector3(.035f, -.014f, .376f), .011f);
        bool moustache = p.look == Look.Manager || p.look == Look.Travel;
        if (moustache)
        {
            for (int s = -1; s <= 1; s += 2)
                m.Oval(p.hair, new Vector3(s * .043f, -.127f, .311f),
                    new Vector3(.108f, .044f, .046f), new Vector3(0, s * 10, s * 12), 14);
        }
        if (glasses || p.look == Look.Builder)
            m.Oval(p.skin, new Vector3(0, -.069f, .319f), new Vector3(.039f, .093f, .051f));
        m.Oval(p.skin, new Vector3(0, -.091f, .317f), new Vector3(.076f, .059f, .066f) * face.nose, sides: 14);
        if (p.look == Look.Garden)
        {
            m.Paint(p.lip, FaceRadius, face.jaw, 0, -.16f, .031f, .025f);
            return;
        }
        float lipY = moustache ? -.192f : -.164f;
        Vector3 previous = Vector3.zero;
        for (int i = 0; i <= 8; i++)
        {
            float t = (i - 4) * .25f;
            float x = face.smileWidth * t;
            float y = lipY + face.smileLift * t * t + face.skew * t;
            float u = x / FaceRadius.x, v = y / FaceRadius.y;
            var next = new Vector3(x, y, FaceRadius.z * Mathf.Sqrt(1 - u * u - v * v) + .002f);
            if (i != 0) m.Bar(p.lip, previous, next, p.look == Look.Lin ? .014f : .01f);
            previous = next;
        }

        if (p.look == Look.Builder)
        {
            m.Oval(p.coat, new Vector3(0, .302f, -.012f), new Vector3(.773f, .348f, .722f), sides: 20);
            m.Oval(p.coat, new Vector3(0, .248f, .049f), new Vector3(.836f, .084f, .831f), sides: 20);
            m.Oval(p.trim, new Vector3(0, .311f, .32f), new Vector3(.135f, .106f, .06f));
        }
    }

    private static void Eyes(HotelCastMesh mesh, Palette p)
    {
        var face = Expression.For(p.look);
        float depth = FaceRadius.z * Mathf.Sqrt(1 - Mathf.Pow(face.spacing / FaceRadius.x, 2f)) - .303f;
        for (int s = -1; s <= 1; s += 2)
        {
            var angle = new Vector3(0, s * 20, s * face.tilt);
            var centre = new Vector3(s * face.spacing, 0, depth);
            mesh.Oval(p.glint, centre, new Vector3(face.width + .01f, face.height + .012f, .035f), angle, 14);
            var pupil = centre + new Vector3(s * .002f, .005f, .011f);
            mesh.Oval(p.pupils, pupil, new Vector3(face.width, face.height, .039f), angle, 14);
            var shine = pupil + new Vector3(-face.width * .119f, face.height * .172f, .018f + s * .004f);
            mesh.Oval(p.glint, shine, new Vector3(.027f, .031f, .013f), angle);
            if (p.look == Look.Lin || p.look == Look.Linen || p.look == Look.Coral)
            {
                mesh.Bar(p.pupils, pupil + new Vector3(s * .037f, .024f, -.006f),
                    pupil + new Vector3(s * .062f, .045f, -.013f), .007f);
                mesh.Oval(p.glint, pupil + new Vector3(.018f, -.025f, .014f - s * .006f),
                    new Vector3(.014f, .014f, .009f), angle);
            }
        }
    }

    private static readonly Vector3[] Jacket =
    {
        new(0, -.073f, 0), new(.228f, -.064f, .158f), new(.272f, -.017f, .191f),
        new(.267f, .183f, .185f), new(.286f, .377f, .198f), new(.276f, .469f, .177f),
        new(.216f, .55f, .141f), new(.113f, .591f, .108f), new(0, .599f, 0)
    };

    private static void Tailoring(HotelCastMesh m, Palette p)
    {
        m.Profile(p.coat, Jacket);
        bool apron = p.look == Look.Linen || p.look == Look.Builder;
        bool formal = p.look == Look.Desk || p.look == Look.Manager;
        m.Panel(p.shirt, Jacket, .236f, -.029f, .029f, .557f, -.151f, .151f);
        if (apron)
        {
            Material cloth = p.look == Look.Linen ? p.shirt : p.trim;
            m.Panel(cloth, Jacket, -.046f, -.213f, .213f, .213f, -.172f, .172f, .007f);
            m.Panel(cloth, Jacket, .191f, -.116f, .116f, .395f, -.134f, .134f, .009f);
            m.Panel(p.look == Look.Linen ? p.trim : p.dark,
                Jacket, .028f, -.098f, .098f, .115f, -.11f, .11f, .014f);
            m.Panel(p.coat, Jacket, .098f, -.112f, .112f, .119f, -.114f, .114f, .018f);
            m.Profile(cloth, new Vector3(.27f, .178f, .189f), new Vector3(.279f, .231f, .197f));
            m.Panel(cloth, Jacket, .349f, -.13f, -.079f, .537f, -.182f, -.135f, .013f);
            m.Panel(cloth, Jacket, .349f, .079f, .13f, .537f, .135f, .182f, .013f);
            for (int s = -1; s <= 1; s += 2)
            {
                m.Oval(cloth, new Vector3(s * .072f, .204f, -.193f), new Vector3(.163f, .092f, .065f),
                    new Vector3(0, 0, s * 15));
                m.Oval(p.brass, new Vector3(s * .101f, .361f, .199f), Vector3.one * .037f);
            }
        }
        else if (p.Tourist || p.look == Look.Lin) TravelClothes(m, p);
        else
        {
            var facing = formal ? (p.look == Look.Desk ? p.trim : p.dark) : p.coat;
            m.Panel(facing, Jacket, .178f, -.015f, .016f, .506f, -.219f, -.143f, .009f);
            m.Panel(facing, Jacket, .178f, -.016f, .015f, .506f, .143f, .219f, .009f);
            // Belt and brass clasp on the back remain visible when the manager leads the way.
            if (formal)
            {
                m.Box(facing, new Vector3(0, .141f, -.183f), new Vector3(.29f, .058f, .023f));
                m.Box(p.brass, new Vector3(0, .141f, -.202f), new Vector3(.061f, .047f, .019f));
            }
            for (int s = -1; s <= 1; s += 2)
            {
                if (formal)
                {
                    m.Oval(p.trim, new Vector3(s * .055f, .43f, .204f), new Vector3(.129f, .098f, .064f),
                        new Vector3(0, 0, s * 14));
                    for (int i = 0; i < 3; i++)
                        m.Oval(p.brass, new Vector3(s * .069f, .058f + i * .079f, .185f), Vector3.one * .039f);
                    m.Oval(p.brass, new Vector3(s * .245f, .512f, -.004f), new Vector3(.147f, .058f, .211f));
                }
                else m.Oval(p.brass, new Vector3(0, .082f + s * .07f, .189f), Vector3.one * .034f);
            }
            if (formal)
            {
                m.Oval(p.brass, new Vector3(0, .431f, .229f), Vector3.one * .066f);
                m.Panel(p.shirt, Jacket, .303f, -.233f, -.148f, .33f, -.229f, -.149f, .008f);
                m.Oval(p.brass, new Vector3(-.186f, .339f, .163f), new Vector3(.048f, .055f, .027f));
            }
            else
            {
                m.Panel(p.trim, Jacket, .224f, -.011f, .053f, .48f, -.073f, .015f, .016f);
                m.Oval(p.trim, new Vector3(0, .481f, .116f), new Vector3(.422f, .11f, .186f), sides: 16);
            }
        }
    }

    private static void TravelClothes(HotelCastMesh m, Palette p)
    {
        switch (p.look)
        {
            case Look.Ochre:
                // A school-stripe scarf with a single hanging end and a turned-up collar.
                m.Panel(p.trim, Jacket, .159f, -.156f, -.063f, .49f, -.079f, .039f, .013f);
                m.Panel(p.shirt, Jacket, .192f, -.149f, -.053f, .216f, -.143f, -.044f, .02f);
                m.Panel(p.shirt, Jacket, .244f, -.137f, -.035f, .259f, -.134f, -.03f, .02f);
                m.Oval(p.trim, new Vector3(0, .469f, .119f), new Vector3(.459f, .139f, .215f), sides: 16);
                break;
            case Look.Harbour:
                m.Panel(p.shirt, Jacket, .006f, -.117f, .117f, .522f, -.145f, .145f, .009f);
                for (int i = 0; i < 5; i++)
                {
                    float y = .042f + i * .083f;
                    float w = .119f + i * .004f;
                    m.Panel(p.trim, Jacket, y, -w, w, y + .029f, -w, w, .014f);
                }
                m.Panel(p.dark, Jacket, .18f, -.126f, -.125f, .5f, -.209f, -.143f, .016f);
                m.Panel(p.dark, Jacket, .18f, .125f, .126f, .5f, .143f, .209f, .016f);
                break;
            case Look.Garden:
                for (int s = -1; s <= 1; s += 2)
                    m.Oval(p.shirt, new Vector3(s * .082f, .458f, .151f),
                        new Vector3(.184f, .152f, .108f), new Vector3(-6, s * 24, s * 9));
                m.Panel(p.trim, Jacket, .299f, -.037f, .027f, .447f, -.031f, .056f, .028f);
                m.Oval(p.trim, new Vector3(0, .437f, .216f), new Vector3(.095f, .072f, .051f));
                break;
            case Look.Coral:
                m.Panel(p.trim, Jacket, .12f, -.02f, .027f, .483f, -.115f, .115f, .012f);
                m.Panel(p.dark, Jacket, .046f, .133f, .202f, .54f, -.182f, -.125f, .021f);
                m.Oval(p.brass, new Vector3(-.027f, .326f, .22f), new Vector3(.081f, .074f, .027f));
                m.Oval(p.trim, new Vector3(.189f, .047f, .159f),
                    new Vector3(.236f, .203f, .154f), new Vector3(0, 23, -14), 14);
                return;
            case Look.Travel:
                m.Panel(p.trim, Jacket, .051f, -.124f, .124f, .359f, -.149f, .149f, .006f);
                m.Panel(p.shirt, Jacket, .243f, -.014f, .014f, .519f, -.136f, .136f, .012f);
                m.Panel(p.dark, Jacket, .31f, -.024f, .024f, .496f, -.038f, .038f, .018f);
                m.Bar(p.brass, new Vector3(0, .213f, .205f), new Vector3(-.093f, .141f, .197f), .008f);
                m.Bar(p.brass, new Vector3(-.093f, .141f, .197f), new Vector3(-.18f, .206f, .148f), .008f);
                break;
            default: // Ms Lin's green silk scarf and a gold clasp match her hat ribbon.
                m.Panel(p.trim, Jacket, .219f, .009f, .098f, .479f, -.097f, .017f, .014f);
                m.Oval(p.trim, new Vector3(0, .477f, .123f), new Vector3(.438f, .106f, .186f), sides: 16);
                m.Oval(p.brass, new Vector3(-.033f, .429f, .212f), new Vector3(.077f, .072f, .038f));
                break;
        }
        if (p.look == Look.Harbour) return;
        for (int i = 0; i < 2; i++)
            m.Oval(p.brass, new Vector3(0, .06f + i * .073f, .19f), Vector3.one * .035f);
    }

    private static void Sleeve(HotelCastMesh m, Palette p, int side, Material skin)
    {
        m.Oval(p.coat, new Vector3(0, -.177f, 0), new Vector3(.203f, .461f, .214f), sides: 14);
        m.Profile(p.shirt, new Vector3(.069f, -.406f, .069f), new Vector3(.091f, -.385f, .091f),
            new Vector3(.088f, -.339f, .093f), new Vector3(.073f, -.33f, .076f));
        if (!p.Tourist)
            m.Profile(p.brass, new Vector3(.087f, -.342f, .093f), new Vector3(.091f, -.32f, .094f));
        m.Oval(skin, new Vector3(0, -.454f, .007f), new Vector3(.171f, .174f, .17f), sides: 12);
        m.Oval(skin, new Vector3(-side * .052f, -.448f, .06f), new Vector3(.077f, .097f, .081f));
    }

    private static void Trousers(HotelCastMesh m, Palette p)
    {
        m.Profile(p.dark, new Vector3(0, -.555f, 0), new Vector3(.094f, -.509f, .101f),
            new Vector3(.103f, -.329f, .113f), new Vector3(.119f, -.087f, .138f),
            new Vector3(.098f, .02f, .105f), new Vector3(0, .039f, 0));
    }

    private static void Oxford(HotelCastMesh m, Palette p)
    {
        m.Oval(p.shoes, new Vector3(0, -.022f, .063f), new Vector3(.246f, .158f, .358f), sides: 14);
        m.Oval(p.shoes, new Vector3(0, .017f, -.018f), new Vector3(.231f, .165f, .229f), sides: 14);
        m.Box(p.brass, new Vector3(0, .06f, .093f), new Vector3(.106f, .024f, .037f), new Vector3(18, 0));
    }

    private static void Equipment(HotelCastMesh m, Palette p)
    {
        if (p.Tourist)
        {
            m.Loop(p.brass, new Vector3(.043f, -.05f, 0), .074f, .065f, .015f, 90);
            m.RoundedCase(p.trim, new Vector3(.047f, -.297f, 0), new Vector3(.219f, .391f, .41f));
            for (int s = -1; s <= 1; s += 2)
            {
                m.Box(p.shoes, new Vector3(.047f, -.295f, s * .13f), new Vector3(.23f, .403f, .049f));
                m.Box(p.brass, new Vector3(.165f, -.196f, s * .13f), new Vector3(.019f, .05f, .051f));
            }
            m.Box(p.shirt, new Vector3(.163f, -.264f, 0), new Vector3(.014f, .117f, .119f));
            m.Box(p.brass, new Vector3(.171f, -.258f, 0), new Vector3(.009f, .054f, .064f));
        }
        else if (p.look == Look.Linen)
        {
            m.Bar(p.brass, Vector3.up * .32f, Vector3.down, .021f);
            m.Bar(p.trim, Vector3.up * .321f, Vector3.up * .148f, .027f);
        }
        else if (p.look == Look.Builder)
        {
            m.Bar(p.brass, Vector3.down * .095f, Vector3.up * .22f, .03f);
            m.Box(p.dark, Vector3.up * .222f, new Vector3(.254f, .109f, .121f));
        }
        else if (p.look == Look.Inspector)
        {
            m.Box(p.shoes, new Vector3(-.08f, .011f, .071f), new Vector3(.258f, .361f, .034f));
            m.Box(p.shirt, new Vector3(-.08f, .011f, .092f), new Vector3(.224f, .311f, .015f));
            m.Box(p.brass, new Vector3(-.08f, .164f, .11f), new Vector3(.109f, .055f, .019f));
            for (int i = 0; i < 3; i++)
            {
                m.Box(p.coat, new Vector3(-.058f, .075f - .07f * i, .103f), new Vector3(.108f, .012f, .007f));
                m.Box(p.trim, new Vector3(-.15f, .075f - .07f * i, .103f), new Vector3(.02f, .019f, .007f));
            }
        }
        else if (p.look == Look.Desk)
        {
            m.Box(p.shirt, new Vector3(-.08f, .015f, .064f), new Vector3(.248f, .143f, .021f));
            m.Box(p.trim, new Vector3(-.08f, -.006f, .078f), new Vector3(.225f, .031f, .009f));
            m.Oval(p.brass, new Vector3(-.129f, .024f, .083f), new Vector3(.055f, .055f, .016f));
        }
        else
        {
            m.Loop(p.brass, new Vector3(0, -.064f, .001f), .066f, .071f, .016f);
            m.Bar(p.brass, new Vector3(0, -.133f, .001f), new Vector3(0, -.302f, .001f), .021f);
            m.Box(p.brass, new Vector3(.026f, -.264f, .001f), new Vector3(.077f, .068f, .035f));
            m.Oval(p.trim, new Vector3(-.048f, -.152f, .021f), new Vector3(.087f, .123f, .036f));
        }
    }
}
