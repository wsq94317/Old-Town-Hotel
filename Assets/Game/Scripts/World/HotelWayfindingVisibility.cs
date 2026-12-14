using UnityEngine;

/// <summary>Overview lettering stays on the floor of a clear aisle, away from room interiors.</summary>
public sealed class HotelWayfindingVisibility : MonoBehaviour
{
    private Renderer _renderer;
    private MeshRenderer _band;
    private ManagerCameraRig _rig;

    public static void Install()
    {
        var world = GameObject.Find("World");
        if (world == null) return;
        foreach (var text in world.GetComponentsInChildren<TextMesh>(true))
        {
            for (var p = text.transform.parent; p != null && p != world.transform; p = p.parent)
            {
                if (p.name != "CourtyardLayout_v1" && p.name != "CourtyardGround") continue;
                if (!text.TryGetComponent<HotelWayfindingVisibility>(out _))
                    text.gameObject.AddComponent<HotelWayfindingVisibility>().Fit(text);
                break;
            }
        }
    }

    private void Fit(TextMesh text)
    {
        _renderer = GetComponent<Renderer>();
        var p = transform.localPosition;
        switch (name)
        {
            case "GardenSign":
                // Keep the band within the centre path, including when the map turns.
                p.z = 0;
                text.text = p.x < 0 ? "静园" : "茶园";
                break;
            case "PublicWingSign": p.z = 0; break;
            case "CentralHallSign": p.z = -5.39f; break;
            default:
                if (name.StartsWith("WingMarker_")) p.x = Mathf.Sign(p.x) * 15f;
                break;
        }
        p.y = .182f;
        transform.localPosition = p;
        _band = HotelGalleryArt.SignBand(transform);
        if (_band == null) return;
        text.color = HotelVisualStyle.C("#FFF0D4");
        var bounds = _renderer.localBounds;
        _band.transform.localPosition = new Vector3(bounds.center.x, bounds.center.y, .023f);
        _band.transform.localScale = new Vector3(bounds.size.x + .69f, 1, Mathf.Min(1.6f, bounds.size.y + .32f));
    }

    private void LateUpdate()
    {
        if (_renderer == null) _renderer = GetComponent<Renderer>();
        if (_rig == null) _rig = Object.FindFirstObjectByType<ManagerCameraRig>();
        bool visible = _rig == null || _rig.IsFloorOverview || _rig.Zoom >= 19;
        // In the lobby the floor HUD supplies larger, tappable names.
        if (visible && _rig != null && _rig.ViewedFloor == 0 &&
            (name == "PublicWingSign" || name == "GardenSign" || name == "EntrySign"))
            visible = false;
        if (visible && _rig != null)
        {
            // Ground lettering follows the rendered heading, including during a turn.
            var right = _rig.transform.right;
            right.y = 0;
            if (right.sqrMagnitude > .01f)
                transform.rotation = Quaternion.LookRotation(Vector3.down, Vector3.Cross(Vector3.down, right));
        }
        if (_renderer != null) _renderer.enabled = visible;
        if (_band != null) _band.enabled = visible;
    }
}
