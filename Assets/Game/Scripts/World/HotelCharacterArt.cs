using System.Collections.Generic;
using UnityEngine;

/// <summary>Presentation only. Movement, gameplay state and picking stay on the actor root.</summary>
public sealed class HotelCharacterArt : MonoBehaviour
{
    public StaffRole role;
    public bool guest, construction;
    public string MotionState { get; private set; } = "Idle";

    private Transform _actor, _body, _head, _eyes, _leftArm, _rightArm, _tool, _pad;
    private Leg _leftLeg, _rightLeg;
    private StaffAgent _staff;
    private ManagerController _manager;
    private Renderer _coat;
    private Vector3 _previous, _travelDirection;
    private Quaternion _heading;
    private float _walk, _work, _stride, _tempo, _blinkPeriod;
    private static int _cameraFrame = -1;
    private static Camera _camera;

    private void OnEnable()
    {
        _actor = transform.parent;
        _heading = transform.rotation;
        if (_actor != null) _previous = _actor.position;
        var body = transform.Find("Body");
        if (body == null) return; // Create adds this component before building a new cast member.

        if (Application.isPlaying && body.Find("Head/Face") != null && !body.TryGetComponent<MeshRenderer>(out _))
        {
            // Older scenes already contain a manager assembled from separate spheres.
            // Keep the scene root, external components and saved position intact.
            Retire(body);
            Retire(transform.Find("LeftLeg"));
            Retire(transform.Find("RightLeg"));
            Build();
        }
        else Bind();
    }

    private static void Retire(Transform part)
    {
        if (part == null) return;
        part.gameObject.SetActive(false);
        part.name = "Retired_" + part.name;
        if (Application.isPlaying) Destroy(part.gameObject);
        else DestroyImmediate(part.gameObject);
    }

    public static HotelCharacterArt Create(Transform actor, StaffRole role, bool guest = false,
        int variation = 0, bool worker = false)
    {
        Retire(actor.Find("Visual"));
        // The cast shares joint meshes. Instantiating the old per-primitive prefabs
        // would allocate a second, unused hierarchy for every new hire.
        var root = Joint(actor, "Visual", Vector3.zero);
        var art = root.gameObject.AddComponent<HotelCharacterArt>();
        art.role = role;
        art.guest = guest;
        art.construction = worker;
        art.Build(variation);
        return art;
    }

    internal static HotelCharacterArt Employee(Transform actor, StaffMember member)
    {
        Retire(actor.Find("Visual"));
        var art = Joint(actor,"Visual",Vector3.zero).gameObject.AddComponent<HotelCharacterArt>();
        art.role = member.Role;
        var uniform = HotelCastModel.Choose(member.Role,false,false,0);
        HotelCastModel.Dress(art, uniform, identity:HotelCastModel.EmployeeFace(member));
        art.Bind();
        HotelStaffUniform.Dress(art);
        return art;
    }

    public void Build(int variation = 0)
    {
        if (transform.Find("Body") != null) return;
        var look = HotelCastModel.Choose(role, guest, construction, variation);
        HotelCastModel.Dress(this, look);
        Bind();
    }

    private void Bind()
    {
        _body = transform.Find("Body");
        _head = _body.Find("Head");
        _eyes = _head.Find("Eyes");
        _leftArm = _body.Find("LeftArm");
        _rightArm = _body.Find("RightArm");
        _tool = _rightArm.Find("WorkTool");
        _pad = transform.Find("MopPad");
        _coat = _body.GetComponent<MeshRenderer>();
        _leftLeg = new Leg(transform.Find("LeftLeg"));
        _rightLeg = new Leg(transform.Find("RightLeg"));
        _tempo = Mathf.Abs(GetInstanceID() % 127) * .139f;
        _blinkPeriod = 3.2f + Mathf.Repeat(_tempo, 1.61f);
        if (_coat != null) Pose();
    }

    private void Start()
    {
        // The spawner attaches StaffAgent after it dresses the actor.
        _staff = GetComponentInParent<StaffAgent>();
        _manager = GetComponentInParent<ManagerController>();
    }

    public static Transform Joint(Transform p, string name, Vector3 position)
    {
        var go = new GameObject(name);
        go.layer = 2;
        go.transform.SetParent(p, false);
        go.transform.localPosition = position;
        return go.transform;
    }

    private readonly struct Leg
    {
        private readonly Transform _hip, _fabric, _shoe;

        internal Leg(Transform hip)
        {
            _hip = hip;
            _fabric = hip.Find("Trouser");
            _shoe = hip.Find("Shoe");
        }

        internal void Step(float cycle, float weight)
        {
            // Stance travels backwards at ground speed. The return is a low arc,
            // with the flexible trouser meeting the shoe even at full extension.
            float swing = Mathf.Clamp01(cycle * 2f - 1f);
            float wave = Mathf.Sin(swing * Mathf.PI);
            float forward = cycle < .5f ? 1f - cycle * 4f : -Mathf.Cos(swing * Mathf.PI);
            float z = forward * .29f * weight;
            float y = .545f - .085f * wave * wave * weight;
            float angle = -Mathf.Atan2(z, y) * Mathf.Rad2Deg;
            float length = Mathf.Sqrt(y * y + z * z);
            _hip.localRotation = Quaternion.Euler(angle, 0, 0);
            _fabric.localScale = new Vector3(1, length / .545f, 1);
            _shoe.localPosition = new Vector3(0, -length, 0);
            _shoe.localRotation = Quaternion.Euler(-angle - wave * wave * 9f * weight, 0, 0);
        }
    }

    private void LateUpdate()
    {
        if (_actor == null || _coat == null) return;
        Vector3 delta = _actor.position - _previous;
        _previous = _actor.position;
        float dt = Time.deltaTime;
        // A menu may set timeScale to zero during Update, while this frame's
        // deltaTime still contains the pre-pause step. Freeze the captured pose now.
        if (Time.timeScale <= 0 || dt <= 0) return;
        // The player can begin walking before the first render after a camera
        // switch. Renderer.isVisible describes the previous render, not this step.
        if (_manager == null && (!_coat.enabled || !_coat.isVisible)) return;
        float distance = new Vector2(delta.x, delta.z).magnitude;
        if (Mathf.Abs(delta.y) > .48f || distance > .25f + 8f * dt)
        {
            // Floor changes and entry warps must never turn into a sprint.
            distance = 0;
            _walk = 0;
        }

        float moving = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.065f, 1.65f, distance / dt));
        if (moving > .01f)
        {
            delta.y = 0;
            _travelDirection = delta.normalized;
            _stride = Mathf.Repeat(_stride + distance / 1.16f, 1f);
        }
        bool atDesk = _staff != null && _staff.ProvidesFrontDeskCoverage;
        bool busy = construction || atDesk || (_staff != null && _staff.State == StaffAgent.AgentState.Working);
        // React to a confirmed route while accelerating, but keep the stride
        // tied to distance so a stationary actor never runs on the spot.
        if (_manager != null && _manager.IsMoving) moving = Mathf.Max(moving, .65f);
        _walk = Mathf.Lerp(_walk, moving, 1f - Mathf.Exp(-dt * 17f));
        _work = Mathf.Lerp(_work, busy ? 1f - _walk : 0f, 1f - Mathf.Exp(-dt * 8f));
        MotionState = _walk > .14f ? "Walk" : busy ? "Work" : "Idle";
        _tempo += Mathf.Min(dt, .1f);
        Face(atDesk, dt);
        Pose();
    }

    private void Face(bool atDesk, float dt)
    {
        Vector3 towards = _travelDirection;
        if (_walk < .18f || towards.sqrMagnitude < .001f)
        {
            if (atDesk) towards = Vector3.back;
            else if (_staff != null && _staff.CurrentTaskRoom != null && _work > .1f)
                towards = _staff.CurrentTaskRoom.transform.position - _previous;
            else
            {
                if (_cameraFrame != Time.frameCount)
                {
                    _cameraFrame = Time.frameCount;
                    _camera = Camera.main;
                }
                if (_camera != null) towards = _camera.transform.position - _previous;
            }
        }
        towards.y = 0;
        if (towards.sqrMagnitude > .001f)
        {
            float turn = 1f - Mathf.Exp(-dt * (_walk > .18f ? 13f : 3.6f));
            _heading = Quaternion.Slerp(_heading, Quaternion.LookRotation(towards), turn);
        }
        transform.rotation = _heading;
    }

    private void Pose()
    {
        float gait = Mathf.Cos(_stride * Mathf.PI * 2);
        float stride = _walk * gait;
        float resting = (1f - _walk) * (1f - _work);
        float breath = Mathf.Sin(_tempo * 2.19f);
        float glance = Mathf.Sin(_tempo * 1.26f + .73f * Mathf.Sin(_tempo * .63f));
        float stroke = Mathf.Sin(_tempo * (construction ? 5.6f : 3.63f));
        float nod = Mathf.Pow(Mathf.Max(0, Mathf.Cos(_tempo * 1.57f)), 8f);
        float lift = .027f * _walk * (1 - gait * gait) + .006f * breath * (1 - _walk);

        _leftLeg.Step(_stride, _walk);
        _rightLeg.Step(Mathf.Repeat(_stride + .5f, 1), _walk);
        _body.localPosition = new Vector3(resting * glance * .009f, .64f + lift, 0);
        _body.localRotation = Quaternion.Euler(3 * _walk, stride * 5 + _work * stroke * 2.5f,
            stride * 1.8f + resting * glance * 1.34f);

        float left = -5 + stride * 27 + resting * breath * 2;
        float right = -6 - stride * (guest || role == StaffRole.Housekeeper ? 6 : 18);
        float head = -14f + _walk * 3 + breath * 1.25f;
        float look = glance * (11 - 7 * _walk) - stride * 3;
        if (construction)
        {
            right = Mathf.Lerp(right, -57 + stroke * 36, _work);
            left = Mathf.Lerp(left, -22, _work);
            head = Mathf.Lerp(head, 9 + stroke * 4, _work);
        }
        else if (!guest && role == StaffRole.Reception)
        {
            // Read a registration card, then look up to greet the next arrival.
            right = Mathf.Lerp(right, -102 - 9 * nod, _work);
            left = Mathf.Lerp(left, -96 - 13 * nod, _work);
            head = Mathf.Lerp(head, -12 + 19 * nod, _work);
            look = Mathf.Lerp(look, 12 * glance + 6 * nod, _work);
        }
        else if (!guest && role == StaffRole.Housekeeper)
        {
            right = Mathf.Lerp(right, -32 - stroke * 16, _work);
            left = Mathf.Lerp(left, -15 + stroke * 4, _work);
            head = Mathf.Lerp(head, 7 + 3 * stroke, _work);
        }
        else if (!guest && role == StaffRole.Inspector)
        {
            right = Mathf.Lerp(right, -63 - breath * 4, _work);
            left = Mathf.Lerp(left, -29, _work);
            look = Mathf.Lerp(look, 16 + 5 * stroke, _work);
            head = Mathf.Lerp(head, 4 + 7 * breath, _work);
        }
        else if (!guest) right -= 11 * nod * resting;

        _leftArm.localRotation = Quaternion.Euler(left, 0, -9 - 1.2f * breath);
        _rightArm.localRotation = Quaternion.Euler(right, 0, (guest ? 14 : 11) + 1.2f * breath);
        _head.localRotation = Quaternion.Euler(head, look, glance * 2.3f - stride);

        float blink = Mathf.Repeat(_tempo, _blinkPeriod);
        float open = Mathf.SmoothStep(.1f, 1, Mathf.Clamp01(Mathf.Abs(blink - .095f) / .083f));
        _eyes.localScale = new Vector3(1, open, 1);
        _eyes.localPosition = new Vector3(glance * .006f, -.016f + .003f * breath, .303f);
        HoldEquipment(stroke, nod, stride);
    }

    private void HoldEquipment(float stroke, float nod, float stride)
    {
        if (!_tool.gameObject.activeSelf) return;
        if (_pad != null)
        {
            Vector3 grip = transform.InverseTransformPoint(_tool.position);
            Vector3 pad = new Vector3(.443f + _work * .08f * Mathf.Cos(_tempo * 3.63f),
                .05f + .079f * _walk, .239f + _work * (.29f + .184f * stroke));
            Vector3 shaft = pad + Vector3.up * .049f - grip;
            _tool.rotation = transform.rotation * Quaternion.FromToRotation(Vector3.down, shaft);
            _tool.localScale = new Vector3(1, shaft.magnitude, 1);
            _pad.localPosition = pad;
            _pad.localRotation = Quaternion.Euler(0, 8 * _work * stroke, 0);
            return;
        }

        float angle = -stride * 6;
        if (construction) angle = 28 + 34 * stroke;
        else if (!guest && role == StaffRole.Inspector) angle = Mathf.Lerp(-8, -44, _work);
        else if (!guest && role == StaffRole.Reception) angle = Mathf.Lerp(-8, -63 + nod * 14, _work);
        _tool.rotation = transform.rotation * Quaternion.Euler(angle, 0, 0);
    }
}

public static class HotelVisualStyle
{
    private static readonly Dictionary<string, Material> Materials = new Dictionary<string, Material>();
    public static Color C(string hex) { ColorUtility.TryParseHtmlString(hex,out Color c); return c; }
    public static Material Mat(Color color)
    {
        string key=ColorUtility.ToHtmlStringRGB(color);
        if(Materials.TryGetValue(key,out var found)&&found!=null)return found;
        var mat=Resources.Load<Material>("HotelArt/Revival/Mat_"+key);
        if(mat==null) { mat=new Material(Shader.Find("Universal Render Pipeline/Lit")){name="Revival_"+key,color=color};mat.SetFloat("_Smoothness",.25f); }
        Materials[key]=mat;return mat;
    }
    public static GameObject Box(Transform p,string n,Vector3 pos,Vector3 size,Color c,Vector3 euler=default) => Shape(p,n,PrimitiveType.Cube,pos,size,c,euler);
    public static GameObject Shape(Transform p,string n,PrimitiveType primitive,Vector3 pos,Vector3 size,Color c,Vector3 euler=default)
    {
        var go=GameObject.CreatePrimitive(primitive);go.name=n;go.layer=2;go.transform.SetParent(p,false);go.transform.localPosition=pos;go.transform.localScale=size;go.transform.localEulerAngles=euler;
        var col=go.GetComponent<Collider>();if(Application.isPlaying)Object.Destroy(col);else Object.DestroyImmediate(col);
        var mesh=HotelCraftMesh.For(n,size,primitive);
        if(mesh!=null){go.GetComponent<MeshFilter>().sharedMesh=mesh;go.transform.localScale=Vector3.one;}
        go.GetComponent<Renderer>().sharedMaterial=HotelSurfaceLibrary.For(n,c);return go;
    }
}
