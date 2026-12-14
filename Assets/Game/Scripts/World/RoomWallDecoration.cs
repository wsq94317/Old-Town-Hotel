using UnityEngine;

/// <summary>Hide the backs of wall hangings with their cutaway wall. Keep a
/// selected item accessible while it is being turned or dragged in the studio.</summary>
[DefaultExecutionOrder(112)]
public sealed class RoomWallDecoration : MonoBehaviour
{
    private Renderer[] _parts;
    private Camera _preview;
    private bool _selected;
    private bool _hidden;

    public static void Track(GameObject model, Camera preview = null, bool selected = false)
    {
        if (!model.TryGetComponent(out RoomWallDecoration mount))
        {
            mount = model.AddComponent<RoomWallDecoration>();
            mount._parts = model.GetComponentsInChildren<Renderer>(true);
        }
        mount._preview = preview;
        mount._selected = selected;
    }

    private void LateUpdate()
    {
        var cam = _preview != null ? _preview : Camera.main;
        if (cam == null) return;
        var toCamera = cam.orthographic ? -cam.transform.forward : cam.transform.position - transform.position;
        toCamera.y = 0;
        bool away = Vector3.Dot(transform.forward, toCamera.normalized) >= .15f;
        SetHidden(!_selected && away);
    }

    private void OnDisable() => SetHidden(false);

    private void SetHidden(bool hide)
    {
        if (hide == _hidden || _parts == null) return;
        _hidden = hide;
        foreach (var part in _parts)
            if (part != null) part.forceRenderingOff = hide;
    }
}
