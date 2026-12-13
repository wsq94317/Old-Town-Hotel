using UnityEngine;
using static HotelDetailMesh.Finish;

/// <summary>
/// Uniform silhouettes attach to the existing animated head before AgentFloorVisibility
/// collects its renderers. The guest cast, manager, work tools and facial rig stay untouched.
/// </summary>
[DisallowMultipleComponent]
public sealed class HotelStaffUniform : MonoBehaviour
{
    private Mesh _mesh;
    private Renderer _renderer;

    public static void Dress(HotelCharacterArt actor)
    {
        if (actor == null || actor.guest || actor.construction) return;
        Transform head = actor.transform.Find("Body/Head");
        if (head == null || head.Find("UniformCap") != null || head.Find("DutyHat") != null) return;
        var shape = new HotelDetailMesh();
        switch (actor.role)
        {
            case StaffRole.Reception:
                // A claret pillbox with a rolled brass rim and an enamel cockade.
                shape.Turn(Claret, Vector3.zero, Vector3.up, 24,
                    0, .272f, .351f, .272f, .361f, .312f, .357f, .481f, .336f, .506f, 0, .512f);
                shape.Turn(Brass, Vector3.zero, Vector3.up, 24, .364f, .312f, .364f, .351f);
                shape.Loop(Brass, new Vector3(0, .49f, 0), .35f, .35f, .012f, flat: true, steps: 24);
                shape.Box(Brass, 0, .413f, .361f, .078f, .078f, .020f, roll: 45);
                break;
            case StaffRole.Housekeeper:
                // Gathered linen with a blue ribbon. Leave the low bun visible behind it.
                shape.At(0, 0, .046f);
                shape.Turn(Ivory, Vector3.zero, Vector3.up, 18,
                    0, .281f, .346f, .281f, .39f, .36f, .365f, .421f,
                    .289f, .473f, .143f, .491f, 0, .474f);
                shape.Turn(Blue, Vector3.zero, Vector3.up, 18, .35f, .279f, .372f, .319f);
                shape.At(-.286f, .325f, .249f, -48);
                shape.Box(Blue, -.05f, 0, 0, .115f, .076f, .049f, roll: -16, bevel: true);
                shape.Box(Blue, .05f, 0, 0, .115f, .076f, .049f, roll: 16, bevel: true);
                shape.Box(Ivory, 0, 0, .027f, .052f, .064f, .042f, bevel: true);
                break;
            case StaffRole.Inspector:
                // The beret is deliberately lower and tilts away from the eyes.
                shape.At(-.025f, .338f, -.012f, 0, 11);
                shape.Turn(Plum, Vector3.zero, Vector3.up, 22,
                    0, -.057f, .345f, -.057f, .395f, .02f, .359f, .088f,
                    .192f, .139f, 0, .146f);
                shape.Turn(Ink, Vector3.zero, Vector3.up, 22, .348f, -.058f, .368f, -.025f);
                shape.Turn(Brass, Vector3.zero, Vector3.up, 12, .035f, .138f, .03f, .164f, 0, .166f);
                shape.Box(Brass, .147f, .034f, .354f, .09f, .029f, .036f, yaw: 20);
                break;
            default:
                return;
        }
        var hat = new GameObject("DutyHat");
        hat.transform.SetParent(head, false);
        hat.transform.localScale = new Vector3(1, 1, actor.role == StaffRole.Housekeeper ? .69f : .87f);
        var uniform = hat.AddComponent<HotelStaffUniform>();
        uniform._mesh = shape.Build(hat);
        uniform._renderer = hat.GetComponent<MeshRenderer>();
    }

    private void OnEnable() { if (_renderer != null) _renderer.forceRenderingOff = false; }
    private void OnDisable() { if (_renderer != null) _renderer.forceRenderingOff = true; }
    private void OnDestroy() { if (_mesh != null) Destroy(_mesh); }
}
