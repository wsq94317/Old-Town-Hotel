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
                HotelSignText.Bind(text, p.x < 0 ? "静园" : "茶园", p.x < 0 ? "Garden" : "Tea garden");
                break;
            case "PublicWingSign":
                p.z = 0;
                switch (transform.parent.name)
                {
                    case "PublicWing_0": HotelSignText.Bind(text, "会客厅 / 阅读休息区", "Lounge / Library"); break;
                    case "PublicWing_1": HotelSignText.Bind(text, "咖啡座 / 早餐休息区", "Café / Breakfast"); break;
                    case "PublicWing_2": HotelSignText.Bind(text, "员工后勤", "Staff wing"); break;
                    case "PublicWing_3": HotelSignText.Bind(text, "旅行团集合 / 行李等候区", "Groups / Luggage"); break;
                }
                break;
            case "CentralHallSign":
                p.z = -5.39f;
                var prefix = text.text.Split(' ')[0] + "  ";
                HotelSignText.Bind(text, prefix + "中央交通厅", prefix + "Central hall");
                break;
            case "EntrySign": HotelSignText.Bind(text, "主入口", "Entrance"); break;
            case "ReceptionOverviewSign": HotelSignText.Bind(text, "前台", "Reception"); break;
            case "LinenSign": HotelSignText.Bind(text, "布草 / 员工后勤", "Linen / Staff"); break;
            case "TerraceSign":
                if (transform.parent.parent.name == "Floor4")
                    HotelSignText.Bind(text, "餐饮层 · 庭院回廊", "Dining · Courtyard");
                else HotelSignText.Bind(text, "公共设施层 · 休息露台", "Amenities · Terrace");
                break;
            default:
                if (name.StartsWith("WingMarker_")) p.x = Mathf.Sign(p.x) * 15f;
                break;
        }
        p.y = .182f;
        transform.localPosition = p;
        _band = HotelGalleryArt.SignBand(transform);
        ResizeBand(text);
    }

    internal void ResizeBand(TextMesh text)
    {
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
