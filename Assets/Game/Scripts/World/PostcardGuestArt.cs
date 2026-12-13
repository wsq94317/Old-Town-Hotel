using UnityEngine;
using static HotelDetailMesh.Finish;

// Ms Lin's travelling clothes live on the standard guest rig. Only the hat
// and hand luggage require meshes, both using the hotel's shared finishes.
[DefaultExecutionOrder(30), DisallowMultipleComponent]
public sealed class PostcardGuestArt : MonoBehaviour
{
    private Mesh _hat, _case;
    private Transform _handle;

    internal static void Dress(HotelCharacterArt guest)
    {
        if (guest == null || !guest.guest || guest.GetComponent<PostcardGuestArt>() != null) return;
        Transform body = guest.transform.Find("Body");
        if (body == null) return;
        Transform head = body.Find("Head"), arm = body.Find("RightArm");
        if (head == null || arm == null) return;
        Transform hand = arm.Find("Hand"), luggage = arm.Find("WorkTool");
        if (hand == null || luggage == null) return;

        Material coat = HotelSurfaceLibrary.For("Jacket", HotelVisualStyle.C("#964E43"));
        Material scarf = HotelSurfaceLibrary.For("Fabric", HotelVisualStyle.C("#28655B"));
        foreach (var part in body.GetComponentsInChildren<MeshRenderer>())
        {
            if (part.name == "Jacket" || part.name == "Sleeve" || part.name == "Lapel") part.sharedMaterial = coat;
            else if (part.name == "Tie") part.sharedMaterial = scarf;
        }

        var art = guest.gameObject.AddComponent<PostcardGuestArt>();
        var hat = HotelCharacterArt.Joint(head, "RibbonSunhat", new Vector3(0, 0, -.018f));
        hat.localScale = new Vector3(1, 1, .82f);
        art._hat = Sunhat().Build(hat.gameObject);

        // Keep the hand pivot animated and replace the wheeled tourist case.
        art._handle = HotelCharacterArt.Joint(arm, "PostcardValise", hand.localPosition);
        art._case = Valise().Build(art._handle.gameObject, true);
        luggage.gameObject.SetActive(false);
    }

    private static HotelDetailMesh Sunhat()
    {
        var m = new HotelDetailMesh();
        m.Turn(GoldThread, Vector3.zero, Vector3.up, 28,
            0, .296f, .319f, .296f, .48f, .282f, .512f, .295f, .504f, .314f, .33f, .326f, 0, .326f);
        m.Turn(Ivory, Vector3.zero, Vector3.up, 28,
            .341f, .32f, .315f, .466f, .277f, .507f, .201f, .526f, 0, .531f);
        m.Loop(Ivory, new Vector3(0, .31f, 0), .492f, .492f, .009f, flat: true, steps: 28);
        m.Turn(Green, Vector3.zero, Vector3.up, 28, .347f, .322f, .331f, .414f);
        // The knot sits off-centre at the back, visible on the walk to reception.
        m.At(-.242f, .393f, -.242f, -135);
        for (int s = -1; s <= 1; s += 2)
        {
            var axis = new Vector3(s, .16f, .13f).normalized;
            m.Turn(Green, Vector3.zero, axis, 12,
                .025f, 0, .067f, .109f, .059f, .134f, .04f, .135f, .013f, .022f);
            m.Box(Green, s * .05f, -.056f, .071f, .064f, .018f, .157f, yaw: s * 29);
        }
        m.Turn(Brass, new Vector3(0, 0, .027f), Vector3.forward, 12, .039f, 0, .034f, .025f, 0, .034f);
        return m;
    }

    private static HotelDetailMesh Valise()
    {
        var m = new HotelDetailMesh();
        m.At(.088f, 0, 0, 90);
        m.Box(Green, 0, -.276f, 0, .486f, .337f, .226f, bevel: true);
        m.Loop(Brass, new Vector3(0, -.116f, -.069f), .103f, .12f, .017f, arch: true);
        for (int s = -1; s <= 1; s += 2)
        {
            m.Box(Walnut, s * .15f, -.276f, 0, .044f, .346f, .235f, bevel: true);
            m.Box(Brass, s * .15f, -.213f, .119f, .049f, .045f, .014f);
            for (int v = -1; v <= 1; v += 2)
                m.Box(Brass, s * .216f, -.276f + v * .14f, 0, .063f, .063f, .226f, bevel: true);
        }
        // A cream envelope with a red seal on the outward-facing panel.
        m.Box(Paper, 0, -.248f, .114f, .181f, .116f, .013f, roll: -10);
        m.Box(Walnut, -.034f, -.22f, .123f, .093f, .009f, .007f, roll: -40);
        m.Box(Walnut, .041f, -.233f, .123f, .093f, .009f, .007f, roll: 20);
        m.Turn(Claret, new Vector3(0, -.25f, .125f), Vector3.forward, 10, .022f, 0, .02f, .01f, 0, .011f);
        return m;
    }

    private void LateUpdate()
    {
        // The grip follows the hand. Let the case hang down through most of
        // the arm swing so the lower corners clear the coat and the floor.
        if (_handle != null)
            _handle.rotation = Quaternion.Slerp(transform.rotation, _handle.parent.rotation, .24f);
    }

    private void OnDestroy()
    {
        if (_hat != null) Destroy(_hat);
        if (_case != null) Destroy(_case);
    }
}
