using System.Collections.Generic;
using UnityEngine;

// All labels are laid out once after ManagerCameraRig, in screen pixels. Staff
// retain a world-space canvas so there is no extra HUD or input surface.
[DefaultExecutionOrder(150), DisallowMultipleComponent]
public sealed class StaffAgentWorldLabel : MonoBehaviour
{
    private static readonly List<StaffAgentWorldLabel> Active = new List<StaffAgentWorldLabel>();
    private static readonly List<Rect> Occupied = new List<Rect>();
    private static int _frame = -1;

    private StaffAgent _agent;
    private WorkerTaskFeedback _work;
    private FloorVisibilityController _floors;
    private ManagerController _manager;
    private Renderer _face;
    private Vector3 _head;
    private string _fallback;
    private Color _color = Color.white;
    private bool _visible;

    public void SetLabel(string text, Color color)
    {
        _fallback = text;
        _color = color;
    }

    private void Start()
    {
        // The spawner adds the agent and task feedback after the label.
        _agent = GetComponentInParent<StaffAgent>();
        _work = GetComponentInParent<WorkerTaskFeedback>();
        _floors = FindFirstObjectByType<FloorVisibilityController>();
        _manager = FindFirstObjectByType<ManagerController>();
        var face = transform.parent?.Find("Visual/Body/Head/Face");
        if (face != null) _face = face.GetComponent<Renderer>();
    }

    private void OnEnable() => Active.Add(this);
    private void OnDisable()
    {
        Active.Remove(this);
        if (_work != null) _work.Hide();
    }

    private void LateUpdate()
    {
        if (_frame == Time.frameCount) return;
        _frame = Time.frameCount;
        var cam = Camera.main;
        if (cam == null || !cam.orthographic || cam.orthographicSize > 32f)
        {
            foreach (var label in Active) if (label._work != null) label._work.Hide();
            return;
        }

        float ppm = cam.pixelHeight / (2f * cam.orthographicSize);
        float glyph = Mathf.Clamp(Mathf.Min(cam.pixelWidth, cam.pixelHeight) * .024f, 14, 32);
        Occupied.Clear();
        if (WorldManagementHud.TryGetToastBounds(out var toast)) Occupied.Add(toast);
        foreach (var label in Active)
        {
            label._visible = label._agent != null && label._work != null && label._work.isActiveAndEnabled
                && (label._face == null || label._face.enabled)
                && (_floors == null || _floors.CurrentFloor == label._agent.CurrentFloor);
            if (label._visible)
            {
                label._head = ReserveHead(cam, label._agent.transform.position, ppm);
                label._visible = label._head.z > 0 && cam.pixelRect.Contains(label._head)
                    && (cam.orthographicSize <= 17f || label._agent.AssignedRoomNumber > 0 || label._agent.IsSlacking);
            }
            if (!label._visible && label._work != null) label._work.Hide();
        }

        if (_manager != null && (_floors == null || FloorMath.FloorIndexForY(_manager.transform.position.y) == _floors.CurrentFloor))
            ReserveHead(cam, _manager.transform.position, ppm);
        var guests = GuestAgent.All;
        for (int i = 0; i < guests.Count; i++)
        {
            var guest = guests[i];
            if (guest != null && (_floors == null || guest.CurrentFloor == _floors.CurrentFloor))
                ReserveHead(cam, guest.transform.position, ppm);
        }

        // Give work and supervision cues first choice of space. Hide an idle
        // label in a crowd rather than covering a face or a progress bar.
        for (int pass = 0; pass < 2; pass++)
            foreach (var label in Active)
            {
                if (!label._visible) continue;
                bool priority = label._agent.AssignedRoomNumber > 0 || label._agent.IsSlacking;
                if (priority == (pass == 0)) label.Place(cam, ppm, glyph, priority);
            }
    }

    private static Vector3 ReserveHead(Camera cam, Vector3 feet, float ppm)
    {
        var h = cam.WorldToScreenPoint(feet + Vector3.up * 1.60f);
        if (h.z > 0) Occupied.Add(new Rect(h.x - .45f * ppm, h.y - .45f * ppm, .90f * ppm, 1f * ppm));
        return h;
    }

    private void Place(Camera cam, float ppm, float glyph, bool priority)
    {
        RectTransform board = _work.Refresh(_agent, _fallback, _color);
        if (board == null) return;
        float scale = glyph / WorkerTaskFeedback.TypeSize;
        Vector2 size = board.sizeDelta * scale;
        float gap = .28f * glyph;
        float x = _head.x - size.x * .5f;
        float y = _head.y + .55f * ppm + gap;
        var area = cam.pixelRect;
        x = Mathf.Clamp(x, area.xMin + gap, area.xMax - size.x - gap);

        // Prefer directly overhead, then a small shift, then the nearest side.
        // Only working staff can use an additional row.
        float side = .45f * ppm + gap;
        float shoulder = _head.y + .12f * ppm;
        if (!TrySlot(area, new Rect(x, y, size.x, size.y), gap, out var slot)
            && !TrySlot(area, new Rect(x - size.x * .25f, y, size.x, size.y), gap, out slot)
            && !TrySlot(area, new Rect(x + size.x * .25f, y, size.x, size.y), gap, out slot)
            && !TrySlot(area, new Rect(_head.x - side - size.x, shoulder, size.x, size.y), gap, out slot)
            && !TrySlot(area, new Rect(_head.x + side, shoulder, size.x, size.y), gap, out slot)
            && !(priority && TrySlot(area, new Rect(x, y + size.y + gap, size.x, size.y), gap, out slot)))
        {
            _work.Hide();
            return;
        }

        Vector3 position = new Vector3(slot.center.x, slot.center.y, Mathf.Max(cam.nearClipPlane + .1f, _head.z - 1.2f));
        board.SetPositionAndRotation(cam.ScreenToWorldPoint(position), cam.transform.rotation);
        board.localScale = Vector3.one * (scale / ppm);
        if (!board.gameObject.activeSelf) board.gameObject.SetActive(true);
    }

    private static bool TrySlot(Rect area, Rect candidate, float gap, out Rect slot)
    {
        slot = candidate;
        if (!area.Contains(candidate.min) || !area.Contains(candidate.max)) return false;
        foreach (Rect occupied in Occupied) if (occupied.Overlaps(candidate)) return false;
        if (WorldManagementHud.ContainsScreenPoint(candidate.center)
            || WorldManagementHud.ContainsScreenPoint(candidate.min)
            || WorldManagementHud.ContainsScreenPoint(candidate.max)
            || WorldManagementHud.ContainsScreenPoint(new Vector2(candidate.xMin, candidate.yMax))
            || WorldManagementHud.ContainsScreenPoint(new Vector2(candidate.xMax, candidate.yMin))) return false;

        Occupied.Add(Rect.MinMaxRect(candidate.xMin - gap, candidate.yMin - gap, candidate.xMax + gap, candidate.yMax + gap));
        return true;
    }
}
