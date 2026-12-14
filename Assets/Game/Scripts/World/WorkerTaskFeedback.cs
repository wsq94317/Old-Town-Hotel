using TMPro;
using UnityEngine;
using UnityEngine.UI;

// One canvas per employee. Task details replace the normal status line
// without drawing a second nameplate in the same space.
[DisallowMultipleComponent]
public sealed class WorkerTaskFeedback : MonoBehaviour
{
    internal const float TypeSize = 20f;
    private RectTransform _board;
    private Image _fill;
    private TMP_Text _text;
    private GameObject _track;
    private (string name, string role, string action, int room, int percent) _last;

    private void Start()
    {
        var go = new GameObject("LiveRoomWork", typeof(RectTransform), typeof(Canvas), typeof(Image));
        go.transform.SetParent(transform, false);
        go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        var back = go.GetComponent<Image>();
        back.color = new Color(.085f, .19f, .16f, .88f);
        back.raycastTarget = false;
        _board = (RectTransform)go.transform;
        var text = new GameObject("Task", typeof(RectTransform), typeof(TextMeshProUGUI));
        text.transform.SetParent(_board, false);
        _text = text.GetComponent<TextMeshProUGUI>();
        _text.font = WorldManagementHud.PresentationFont;
        _text.fontSize = _text.fontSizeMax = TypeSize;
        _text.fontSizeMin = 16;
        _text.enableAutoSizing = true;
        _text.alignment = TextAlignmentOptions.Center;
        _text.textWrappingMode = TextWrappingModes.NoWrap;
        _text.overflowMode = TextOverflowModes.Ellipsis;
        _text.raycastTarget = false;
        _text.richText = false;
        Fit(_text.rectTransform, Vector2.zero, Vector2.one);
        _text.rectTransform.offsetMax = new Vector2(-8, 0);
        _track = new GameObject("Track", typeof(RectTransform), typeof(Image));
        _track.transform.SetParent(_board, false);
        _track.GetComponent<Image>().color = new Color(.07f, .13f, .12f);
        _track.GetComponent<Image>().raycastTarget = false;
        var trackRect = (RectTransform)_track.transform;
        Fit(trackRect, Vector2.zero, Vector2.right);
        trackRect.offsetMax = new Vector2(0, 4f);
        var fill = new GameObject("WorkDone", typeof(RectTransform), typeof(Image));
        fill.transform.SetParent(_track.transform, false);
        _fill = fill.GetComponent<Image>();
        _fill.color = new Color(.95f, .74f, .37f);
        _fill.raycastTarget = false;
        Fit(_fill.rectTransform, Vector2.zero, Vector2.one);
        Hide();
    }

    private void OnDisable() => Hide();

    internal void Hide()
    {
        if (_board != null && _board.gameObject.activeSelf) _board.gameObject.SetActive(false);
    }

    internal RectTransform Refresh(StaffAgent agent, string fallback, Color color)
    {
        if (_board == null) return null;
        bool zh = GameText.UseChinese;
        var member = agent.Member;
        string role = member == null ? "" : Role(member.Role, zh);
        string name = member == null ? fallback : StaffAgentSpawner.GivenName(member);
        int room = agent.AssignedRoomNumber;
        bool working = room > 0 && agent.ActivityState == StaffActivityState.Working;
        int percent = working ? Mathf.RoundToInt(agent.WorkProgress * 100f) : -1;
        string action = Activity(agent);
        var state = (name, role, action, room, percent);
        if (_last == state) return _board;
        _last = state;

        string title = string.IsNullOrEmpty(name) ? role : member == null ? name : name + " · " + role;
        string detail = room > 0 ? room + " " + action : action;
        if (working) detail += " " + percent + "%";
        bool twoLines = room > 0 || !string.IsNullOrEmpty(name);
        _text.text = title + (twoLines ? "\n" : " · ") + detail;
        _text.color = agent.ShiftState == StaffShiftState.LeavingMap ? new Color(.8f, .84f, .82f) : color;
        float width = Mathf.Clamp(Mathf.Ceil(_text.GetPreferredValues().x) + 24f, 86f, 240f);
        _board.sizeDelta = new Vector2(width, (twoLines ? 59f : 34f) + (working ? 4f : 0));
        _text.rectTransform.offsetMin = new Vector2(8f, working ? 4f : 0);
        _track.SetActive(working);
        if (working) _fill.rectTransform.anchorMax = new Vector2(percent / 100f, 1);
        return _board;
    }

    private static string Role(StaffRole role, bool zh)
    {
        if (!zh) return StaffAgentSpawner.RoleDisplayName(role);
        return role == StaffRole.Reception ? "前台" : role == StaffRole.Housekeeper ? "客房清洁"
            : role == StaffRole.Inspector ? "验房" : "经理";
    }

    internal static string Activity(StaffAgent agent)
    {
        bool zh = GameText.UseChinese;
        int room = agent.AssignedRoomNumber;
        if (agent.IsSlacking) return zh ? "摸鱼中" : "Slacking";
        if (room > 0 && agent.ActivityState == StaffActivityState.Working)
        {
            if (agent.IsClearingDebris) return zh ? "清废中" : "Clearing";
            if (agent.Member?.Role == StaffRole.Inspector) return zh ? "验房中" : "Inspecting";
            return zh ? "打扫中" : "Cleaning";
        }
        if (room > 0) return zh ? "前往中" : "En route";
        if (agent.ShiftState == StaffShiftState.LeavingMap) return zh ? "离岗中" : "Leaving";
        if (agent.ShiftState == StaffShiftState.OffShift) return zh ? "休班" : "Off duty";
        if (agent.ShiftState == StaffShiftState.Arriving) return zh ? "到岗中" : "Arriving";
        if (agent.ActivityState == StaffActivityState.BreakRoom) return zh ? "休息中" : "On break";
        if (agent.ActivityState == StaffActivityState.Restock) return zh ? "补给中" : "Restocking";
        if (agent.ActivityState == StaffActivityState.PublicToilet) return zh ? "暂离" : "Away";
        if (agent.ActivityState == StaffActivityState.Patrol) return zh ? "巡查中" : "Patrolling";
        if (agent.ActivityState == StaffActivityState.Travel) return zh ? "途中" : "Walking";
        if (agent.ActivityState == StaffActivityState.Idle) return zh ? "待命" : "Available";
        return zh ? "在岗" : "On duty";
    }

    private static void Fit(RectTransform r, Vector2 min, Vector2 max)
    {
        r.anchorMin = min;
        r.anchorMax = max;
        r.offsetMin = r.offsetMax = Vector2.zero;
    }
}
