using UnityEngine;
using static HotelCharacterArt;
using Look = HotelCastModel.Look;

/// <summary>
/// Visiting artists and invitees belong to the event host. They never enter the
/// hotel's roster, guest directory or navigation mesh. Positions are in lobby space.
/// </summary>
[DisallowMultipleComponent]
public sealed partial class HotelHouseEventCast : MonoBehaviour
{
    private const int Tea = 1, Recital = 2;
    private readonly Player[] _company = new Player[9];
    private int _kind, _covers;
    private float _time;
    private Transform _stage;

    /// <summary>One performer plus up to eight visitors. A closed event releases its entire cast.</summary>
    public static void Configure(Transform host, int kind, int covers)
    {
        if (host == null) return;
        if (kind != Tea && kind != Recital) kind = 0;
        if (!host.TryGetComponent<HotelHouseEventCast>(out var cast))
        {
            if (kind == 0) return;
            cast = host.gameObject.AddComponent<HotelHouseEventCast>();
        }
        cast.Show(kind, Mathf.Clamp(covers, 0, 8));
    }

    private void Show(int kind, int covers)
    {
        if (kind == 0 && _kind == 0 && _stage == null) return;
        if (_kind != kind || _stage == null)
        {
            Retire(_stage);
            _stage = null;
            System.Array.Clear(_company, 0, _company.Length);
            _kind = kind;
            _covers = -1;
            _time = 0;
            enabled = kind != 0;
            if (!enabled) return;
            _stage = Joint(transform, kind == Tea ? "GardenTeaCompany" : "VisitingRecital", Vector3.zero);
        }
        if (_covers == covers) return;
        _covers = covers;
        for (int i = 0; i < _company.Length; i++)
        {
            if (i <= covers && _company[i] == null)
            {
                _company[i] = new Player(_stage, kind, i);
                _company[i].Perform(_time);
            }
            if (_company[i] != null) _company[i].root.gameObject.SetActive(i <= covers);
        }
    }

    private static void Retire(Transform item)
    {
        if (item == null) return;
        item.gameObject.SetActive(false);
        if (Application.isPlaying) Destroy(item.gameObject);
        else DestroyImmediate(item.gameObject);
    }

    private void LateUpdate()
    {
        if (_stage == null || !_stage.gameObject.activeInHierarchy) return;
        // The event preview pauses the business clock. The host owns visibility.
        _time += Mathf.Min(.08f, Time.unscaledDeltaTime);
        for (int i = 0; i <= _covers; i++) _company[i].Perform(_time);
    }

    private readonly struct Mark
    {
        public readonly Vector3 position;
        public readonly float yaw, scale, seat;
        public Mark(float x, float y, float z, float yaw, float scale, float cushion = 0)
        {
            position = new Vector3(x, y, z);
            this.yaw = yaw;
            this.scale = scale;
            seat = cushion > y ? (cushion - y) / scale : 0;
        }
    }

    // Index zero is the artist. Fill pairs across the room before the back row.
    private static readonly Mark[] TeaMarks =
    {
        new(27.62f, .123f, .25f, 223, .93f),
        new(24.86f, .168f, 2.465f, 90, .84f, .635f),
        new(27.14f, .168f, 3.195f, -90, .86f, .635f),
        new(26.72f, .123f, .03f, -90, .9f, .58f),
        new(24.72f, .123f, .03f, 90, .88f, .58f),
        new(27.14f, .168f, 2.465f, -90, .84f, .635f),
        new(24.86f, .168f, 3.195f, 90, .83f, .635f),
        new(23.4f, .123f, .45f, 147, .92f),
        new(23.5f, .123f, -.55f, 26, .9f)
    };

    private static readonly Mark[] MusicMarks =
    {
        new(.904f, .05f, 14.893f, -27, 1, .65f),
        new(-5.7f, 0, 17.97f, 155, .95f, .65f),
        new(5.7f, 0, 17.97f, -155, .9f, .65f),
        new(-3.52f, 0, 14.52f, 78, .95f),
        new(3.52f, 0, 14.52f, -69, .9f),
        new(-4.9f, 0, 15.53f, 96, .92f),
        new(4.9f, 0, 15.53f, -98, .97f),
        new(-7.52f, 0, 16.37f, 90, .92f, .65f),
        new(7.52f, 0, 16.37f, -90, .92f, .65f)
    };

    // The inn has two opposing benches for tea and a single claret rug for recitals.
    // Keep the pianist aligned to the keyboard. Additional visitors stand by the rail.
    private static readonly Mark[] InnTeaMarks =
    {
        new(11.67f, .05f, -3.53f, 180, .93f),
        new(10.14f, .05f, -4.36f, 90, .87f, .65f),
        new(13.2f, .05f, -5.47f, -90, .86f, .65f),
        new(10.14f, .05f, -5.47f, 90, .87f, .65f),
        new(13.2f, .05f, -4.36f, -90, .84f, .65f),
        new(11.14f, .05f, -6.34f, 18, .92f),
        new(12.29f, .05f, -6.52f, -23, .88f),
        new(10.57f, .05f, -2.97f, 142, .9f),
        new(12.95f, .05f, -2.97f, -147, .94f)
    };
    private static readonly Mark[] InnMusicMarks =
    {
        new(-5.286f, .05f, -5.687f, -27, 1, .65f),
        new(-8.58f, .05f, -4.19f, 98, .89f, .65f),
        new(-8.58f, .05f, -5.39f, 82, .89f, .65f),
        new(-3.89f, .05f, -4.36f, -112, .94f),
        new(-7.5f, .05f, -5.9f, 73, .92f),
        new(-3.86f, .05f, -5.61f, -83, .87f),
        new(-6.61f, .05f, -6.49f, 42, .94f),
        new(-7.73f, .05f, -3.09f, 136, .87f),
        new(-4.09f, .05f, -3.11f, -148, .91f)
    };

    private static readonly Look[] Faces =
    {
        Look.Desk, Look.Coral, Look.Travel, Look.Garden, Look.Ochre,
        Look.Inspector, Look.Harbour, Look.Linen, Look.Desk
    };

    private sealed class Player
    {
        internal readonly Transform root;
        private readonly Transform _body, _head, _eyes, _prop, _tray;
        private readonly Arm _left, _right;
        private readonly int _kind, _slot;
        private readonly bool _seated, _program;
        private readonly float _hip, _offset, _turn;

        internal Player(Transform stage, int kind, int slot)
        {
            _kind = kind;
            _slot = slot;
            var tea = HotelFloorPlan.Compact ? InnTeaMarks : TeaMarks;
            var concert = HotelFloorPlan.Compact ? InnMusicMarks : MusicMarks;
            var mark = (kind == Tea ? tea : concert)[slot];
            _seated = mark.seat > 0;
            _program = kind == Recital && (slot == 2 || slot == 5 || slot == 8);
            _hip = _seated ? mark.seat + .082f : .645f;
            _offset = slot * 1.433f;
            string title = kind == Tea ? (slot == 0 ? "TeaSteward" : "SalonInvitee_" + slot)
                : (slot == 0 ? "GuestPianist" : "Concertgoer_" + slot);
            root = Joint(stage, title, mark.position);
            root.localRotation = Quaternion.Euler(0, mark.yaw, 0);
            root.localScale = Vector3.one * mark.scale;
            Vector3 target = concert[0].position - mark.position;
            _turn = Mathf.Clamp(Mathf.DeltaAngle(mark.yaw,
                Mathf.Atan2(target.x, target.z) * Mathf.Rad2Deg), -43f, 43f);

            // Borrow the portrait, blink pivot, footwear and proportions. No live actor
            // component owns the pose after construction, including on a suspended host.
            var rig = root.gameObject.AddComponent<HotelCharacterArt>();
            rig.enabled = false;
            var look = Faces[slot];
            HotelCastModel.Dress(rig, look);
            if (Application.isPlaying) Destroy(rig);
            else DestroyImmediate(rig);
            _body = root.Find("Body");
            _head = _body.Find("Head");
            _eyes = _head.Find("Eyes");
            Retire(root.Find("MopPad"));
            Retire(_body.Find("RightArm/WorkTool"));
            var wardrobe = new Outfit(kind, slot);
            wardrobe.Dress(_body, _head);
            _left = new Arm(_body, -1, wardrobe, kind == Recital && slot == 0);
            _right = new Arm(_body, 1, wardrobe, kind == Recital && slot == 0);
            if (_seated)
            {
                Seat(root.Find("LeftLeg"), -1);
                Seat(root.Find("RightLeg"), 1);
            }
            if (kind == Tea)
            {
                _prop = Joint(root, "PorcelainCup", Vector3.zero);
                HotelCastMesh.Attach(_prop, "Salon_Cup", Cup, false);
                if (slot == 0)
                {
                    _tray = Joint(root, "SilverService", Vector3.zero);
                    HotelCastMesh.Attach(_tray, "Salon_Tray", ServingTray);
                }
            }
            else if (_program)
            {
                _prop = Joint(root, "ConcertProgramme", Vector3.zero);
                HotelCastMesh.Attach(_prop, "Salon_Programme", Programme, false);
            }
        }

        private void Seat(Transform leg, int side)
        {
            leg.localPosition = new Vector3(side * .126f, _hip, 0);
            var thigh = leg.Find("Trouser");
            thigh.localPosition = new Vector3(0, .005f, 0);
            thigh.localRotation = Quaternion.Euler(-90, 0, 0);
            thigh.localScale = new Vector3(.91f, .52f, .75f);
            // The original trouser also supplies the shin mesh. Feet stay planted
            // on the actual platform, independent of seat height and actor scale.
            var shin = Joint(leg, "Calf", new Vector3(0, .01f, .274f));
            shin.localScale = new Vector3(.9f, (_hip - .084f) / .545f, .81f);
            shin.gameObject.AddComponent<MeshFilter>().sharedMesh = thigh.GetComponent<MeshFilter>().sharedMesh;
            shin.gameObject.AddComponent<MeshRenderer>().sharedMaterials = thigh.GetComponent<MeshRenderer>().sharedMaterials;
            var shoe = leg.Find("Shoe");
            shoe.localPosition = new Vector3(0, .10f - _hip, .274f);
            shoe.localRotation = Quaternion.Euler(0, side * 6, 0);
        }

        internal void Perform(float time)
        {
            float t = time + _offset;
            float phase = Mathf.Repeat(t, 3.7f + _slot * .093f);
            _eyes.localScale = new Vector3(1, Mathf.SmoothStep(.09f, 1, Mathf.Clamp01(Mathf.Abs(phase - .096f) / .075f)), 1);
            _eyes.localPosition = new Vector3(.004f * Mathf.Sin(1.34f * t), -.016f, .303f);
            _body.localPosition = new Vector3(0, _hip + Mathf.Sin(t * 2.1f) * .005f, 0);
            if (_kind == Tea)
            {
                if (_slot == 0) Serve(t);
                else Sip(t);
            }
            else if (_slot == 0) Play(t);
            else Listen(t, time);
        }

        private static readonly int[] Treble = { 2, 3, 5, 6, 7, 4, 3, 2, 1, 3, 6, 4, 3, 1, 3, 2 };
        private static readonly int[] Bass = { 3, 6, 4, 7, 5, 7, 3, 6 };

        private void Play(float t)
        {
            float beat = t * 3.2f;
            float sway = Mathf.Sin(beat * Mathf.PI / 8);
            _body.localPosition += new Vector3(.046f * sway, 0, .059f);
            _body.localRotation = Quaternion.Euler(11 + 2 * sway, 5 * sway, -2 * sway);
            _head.localRotation = Quaternion.Euler(4 + 4 * Mathf.Sin(beat * Mathf.PI / 2), 9 * sway, 3 * sway);
            Strike(_left, -1, beat * .5f, Bass);
            Strike(_right, 1, beat, Treble);
        }

        private void Strike(Arm arm, int side, float beat, int[] score)
        {
            int current = Mathf.FloorToInt(beat);
            float f = beat - current;
            float slide = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.31f, .93f, f));
            float key = Mathf.Lerp(score[current % score.Length], score[(current + 1) % score.Length], slide);
            float lift = Mathf.Sin(Mathf.PI * slide);
            // White-key surface y=.928, bench platform y=.05. The finger pads
            // touch at the front of the keys, clear of the raised black keys.
            arm.Reach(new Vector3(side * (.079f + key * .061f), .947f + .057f * lift, .566f + key * .005f),
                Quaternion.Euler(6 - lift * 14, side * 4, side * 3));
        }

        private void Listen(float t, float time)
        {
            float beat = Mathf.Sin(time * 5.027f + _offset * .13f);
            float phrase = Mathf.Repeat(time - _slot * .09f, 10);
            float applause = Mathf.SmoothStep(0, 1, Mathf.Clamp01((.98f - Mathf.Abs(phrase - 8.8f)) * 4));
            float read = _program ? Mathf.SmoothStep(0, 1, Mathf.Clamp01((Mathf.Sin(t * .85f) - .3f) * 2)) : 0;
            float turn = _turn * (1 - read);
            _body.localRotation = Quaternion.Euler(2 + read * 6, turn * .36f, 1.7f * beat);
            _head.localRotation = Quaternion.Euler(-9 + 15 * read + 3 * beat, turn * .64f + 4 * Mathf.Sin(t), -2 * beat);
            if (_program)
            {
                _prop.localPosition = new Vector3(0, _hip + .251f + .10f * read, .379f);
                _prop.localRotation = Quaternion.Euler(-26 - read * 9, 0, 0);
                _left.Reach(_prop.localPosition + new Vector3(-.153f, -.031f, -.017f), Quaternion.identity);
                _right.Reach(_prop.localPosition + new Vector3(.153f, -.031f, -.017f), Quaternion.identity);
                return;
            }
            float open = .5f + .5f * Mathf.Cos(t * 17);
            float x = Mathf.Lerp(_seated ? .172f : .251f, .07f + .134f * open, applause);
            float y = _hip + Mathf.Lerp(_seated ? .158f : .089f, .367f + beat * .017f, applause);
            float z = Mathf.Lerp(_seated ? .276f : .202f, .378f, applause);
            _left.Reach(new Vector3(-x, y, z), Quaternion.identity);
            _right.Reach(new Vector3(x, y + .013f, z), Quaternion.identity);
        }

        private void Serve(float t)
        {
            float offer = Mathf.SmoothStep(0, 1, Mathf.Clamp01(.5f + .8f * Mathf.Cos(.85f * t)));
            root.localRotation = Quaternion.Euler(0, 181 + 67 * offer, 0);
            _body.localRotation = Quaternion.Euler(4 + 6 * offer, 5 * offer, -2);
            _head.localRotation = Quaternion.Euler(-8 + 9 * offer, 14 * offer, -3);
            _tray.localPosition = new Vector3(-.226f, 1.016f + .011f * Mathf.Sin(t * 2), .366f);
            _left.Reach(_tray.localPosition - Vector3.up * .077f, Quaternion.identity);
            _prop.localPosition = new Vector3(.175f, 1.071f - .115f * offer, .294f + .24f * offer);
            _right.Reach(_prop.localPosition + new Vector3(.105f, -.012f, 0), Quaternion.identity);
        }

        private void Sip(float t)
        {
            float cycle = Mathf.Repeat(t, 7.4f);
            float sip = Mathf.SmoothStep(0, 1, Mathf.Clamp01((1.51f - Mathf.Abs(cycle - 3.3f)) * .96f));
            float chat = Mathf.Sin(1.24f * t) * (1 - sip);
            _body.localRotation = Quaternion.Euler(2 + sip * 3, 5 * chat, 1.6f * chat);
            _head.localRotation = Quaternion.Euler(-10 + sip * 6 + chat * 4, 14 * chat, -chat * 4);
            Vector3 lips = root.InverseTransformPoint(_head.TransformPoint(new Vector3(0, -.159f, .304f)));
            var resting = new Vector3(.127f, _hip + .298f + chat * .027f, .306f);
            _prop.localPosition = Vector3.Lerp(resting, lips + new Vector3(0, -.049f, .071f), sip)
                + Vector3.forward * (.064f * Mathf.Sin(sip * Mathf.PI));
            _prop.localRotation = Quaternion.Euler(-14 * sip, 0, 0);
            _right.Reach(_prop.localPosition + new Vector3(.107f, -.009f, 0), Quaternion.identity);
            _left.Reach(new Vector3(-.192f, _hip + .17f + .12f * Mathf.Max(0, chat), .264f),
                Quaternion.Euler(0, 0, 12 * chat));
        }
    }

    // Two rigid sleeves solve towards the wrist. Independent parents keep the hand,
    // cup and key-contact points free from inherited scale as the elbow bends.
    private readonly struct Arm
    {
        private readonly Transform _body, _upper, _lower, _hand;
        private readonly int _side;

        internal Arm(Transform body, int side, Outfit costume, bool piano)
        {
            string prefix = side < 0 ? "Left" : "Right";
            _side = side;
            _body = body;
            _upper = body.Find(prefix + "Arm");
            _lower = Joint(body, prefix + "Forearm", Vector3.zero);
            _hand = _upper.Find("Hand");
            _hand.name = prefix + "Hand";
            _hand.SetParent(body.parent, false);
            costume.Sleeve(_upper, _lower, _hand, piano);
        }

        internal void Reach(Vector3 goal, Quaternion wrist)
        {
            var target = _body.InverseTransformPoint(_body.parent.TransformPoint(goal));
            var shoulder = _upper.localPosition;
            var direction = target - shoulder;
            var bend = Vector3.ProjectOnPlane(new Vector3(_side * .22f, -.86f, -.34f), direction).normalized;
            float depth = Mathf.Sqrt(Mathf.Max(.0025f, .259f * .259f - direction.sqrMagnitude * .25f));
            var elbow = (shoulder + target) * .5f + bend * depth;
            _lower.localPosition = elbow;
            Segment(_upper, elbow - shoulder);
            Segment(_lower, target - elbow);
            _hand.localPosition = goal;
            _hand.localRotation = wrist;
        }

        private static void Segment(Transform joint, Vector3 vector)
        {
            joint.localRotation = Quaternion.FromToRotation(Vector3.down, vector);
            joint.localScale = new Vector3(1, vector.magnitude / .25f, 1);
        }
    }
}
