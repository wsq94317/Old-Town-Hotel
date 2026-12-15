using System.Collections.Generic;
using System.Text;
using UnityEngine;

// Daily hiring board: top-right HIRE button opens today's candidates, each
// candidate costs a 2x-daily-wage signing fee, and successful hires spawn via
// StaffAgentSpawner immediately.
public class HiringInteraction : MonoBehaviour
{
    [SerializeField] private EconomySystem economy;
    [SerializeField] private Room2DDemoDayController dayController;
    [SerializeField] private StaffArchetypeSO[] archetypes;

    private bool _panelOpen;
    private readonly List<StaffMember> _pool = new List<StaffMember>();
    private readonly List<int> _slots = new List<int>();
    private HotelSim _poolOwner;
    private int _poolDay = -1;
    private HotelScale _poolScale;
    private string _story = "";
    private float _storyUntil;
    private Vector2 _poolScroll;
    private GUIStyle _candidateBodyStyle;
    private GUIStyle _candidateHeaderStyle;

    public bool PanelOpen => _panelOpen;
    public IReadOnlyList<StaffMember> Candidates
    {
        get
        {
            EnsurePool();
            return _pool;
        }
    }
    public string LatestStory => Time.time < _storyUntil ? _story : "";

    private void Awake()
    {
        if (economy == null) economy = FindFirstObjectByType<EconomySystem>();
        if (dayController == null) dayController = FindFirstObjectByType<Room2DDemoDayController>();
    }

    private void EnsurePool()
    {
        HotelSim sim = economy != null ? economy.WorldSim : null;
        int day = sim != null ? sim.Clock.CurrentDay : dayController != null ? dayController.CurrentDay : 1;
        var scale = sim?.Scale ?? HotelScale.Classic;
        if (day == _poolDay && sim == _poolOwner && scale == _poolScale) return;
        _poolScale = scale;

        _poolOwner = sim;
        _poolDay = day;
        _pool.Clear();
        _slots.Clear();
        var candidates = CandidateGenerator.GenerateDailyBoard(archetypes, day, scale);
        for (int i = 0; i < candidates.Count; i++)
        {
            if (sim != null && sim.WasCandidateHired(i)) continue;
            _slots.Add(i);
            _pool.Add(candidates[i]);
        }
        _poolScroll = Vector2.zero;
    }

    public bool IsLocalReferral(StaffMember member)
    {
        EnsurePool();
        int index = _pool.IndexOf(member);
        return index >= 0 && member.Role == StaffRole.Housekeeper && _slots[index] >= 3;
    }

    private int SigningCost(StaffMember member) => member.DailyWage * 2;
    public int SigningCostFor(StaffMember member) => SigningCost(member);

    public bool HireCandidate(StaffMember member) => HireCandidate(member, false);

    public bool HireCandidate(StaffMember member, bool fullDay)
    {
        EnsurePool();
        int index = _pool.IndexOf(member);
        _storyUntil = Time.time + 4f;
        if (economy == null || member == null || index < 0
            || (_poolOwner != null && _poolOwner.WasCandidateHired(_slots[index])))
        {
            _story = GameText.UseChinese ? "这名候选人已离开，请查看今日招聘。" : "Candidate unavailable. Check today's board.";
            return false;
        }
        if (!economy.HireCandidate(member, SigningCost(member)))
        {
            _story = GameText.UseChinese ? "现金不足，未能签约。" : "Not enough cash to hire.";
            return false;
        }

        _poolOwner?.MarkCandidateHired(_slots[index]);
        _slots.RemoveAt(index);
        _pool.RemoveAt(index);
        var bridge = HotelSimSceneBridge.Instance;
        if (bridge != null && bridge.Sim == _poolOwner && _poolOwner != null)
        {
            // A failed or cancelled signing must never commit the trial rota.
            if (fullDay) _poolOwner.Shifts.SetTier(member.Role, ShiftTier.Full);
            bridge.ApplyShiftPlan();
        }
        string status = GameText.UseChinese ? "已签约，按班表上岗。" : "hired. Check the shift plan.";
        if (member.Role == StaffRole.Reception && _poolOwner != null && bridge != null
            && bridge.TryGetStaffEntry(member, out var entry))
        {
            if (_poolOwner.Shifts.IsOnNightShift(entry.staffId))
                status = GameText.UseChinese ? "已签约，今晚值班。" : "hired for the night shift.";
            else if (!entry.IsOnDuty)
                status = GameText.UseChinese ? "已签约，今天轮休。可调整班表。" : "hired. Off duty today. Adjust shifts to assign.";
            else if (_poolOwner.DeskStandbyCount > 0)
                status = GameText.UseChinese ? "已签约，三岗已排满，可替班或排夜班。" : "hired as cover. All three posts are assigned.";
            else
                status = GameText.UseChinese ? "已签约，走到前台后开始接待。" : "hired. Service starts on arrival at the desk.";
        }
        _story = member.DisplayName + " " + status;
        FloatingTextFx.Spawn(new Vector3(0f, 0f, 2f), "-$" + SigningCost(member), new Color(1f, 0.4f, 0.3f));
        FindFirstObjectByType<SaveCoordinator>()?.RequestProgressAutosave();
        return true;
    }

    private static string TraitsOf(StaffMember member)
    {
        if (member == null || member.Traits.Count == 0) return "no traits";

        var builder = new StringBuilder();
        for (int i = 0; i < member.Traits.Count; i++)
        {
            if (i > 0) builder.Append(", ");
            builder.Append(member.Traits[i]);
        }

        return builder.ToString();
    }

    private GUIStyle CandidateBodyStyle()
    {
        if (_candidateBodyStyle == null)
        {
            _candidateBodyStyle = new GUIStyle(GUI.skin.label)
            {
                wordWrap = true,
                richText = true,
                fontSize = 15
            };
        }

        return _candidateBodyStyle;
    }

    private GUIStyle CandidateHeaderStyle()
    {
        if (_candidateHeaderStyle == null)
        {
            _candidateHeaderStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                alignment = TextAnchor.MiddleCenter
            };
        }

        return _candidateHeaderStyle;
    }

    private void OnGUI()
    {
        if (WorldManagementHud.IsActive) return;
        // 全屏晨报期间全体让位：IMGUI 没有 z 序，谁画谁上；报告必须是唯一的画手，
        // 否则警报/HIRE/庆祝框会压在报告上，而且它们的按钮还会抢走转发的点击。
        if (HotelSimSceneBridge.Instance != null && HotelSimSceneBridge.Instance.AwaitingMorningReport) return;
        Vector2 view = GuiScale.Begin();
        float width = view.x;
        float height = view.y;

        if (Time.time < _storyUntil)
            GUI.Box(new Rect(width * 0.5f - 230f, height * 0.26f, 460f, 40f), _story);

        if (!_panelOpen)
        {
            // HIRE 固定在通知右栏顶部（以前的 y=40 正压在新顶栏第三行上）
            Rect rail = UiLayout.NotificationRail(width, height);
            var hireRect = new Rect(rail.xMax - 84f, rail.y, 80f, 28f);
            GuiInput.ReserveZone(hireRect);
            if (GuiInput.Button(hireRect, "HIRE"))
            {
                EnsurePool();
                _panelOpen = true;
            }
            return;
        }

        float margin = Mathf.Max(14f, width * 0.035f);
        float panelWidth = Mathf.Min(720f, width - margin * 2f);
        float panelX = (width - panelWidth) * 0.5f;
        float panelY = Mathf.Clamp(height * 0.12f, 20f, height * 0.22f);
        float panelHeight = Mathf.Min(460f, height - panelY - 20f);
        float headerHeight = 44f;
        float footerHeight = 38f;
        float viewportHeight = Mathf.Max(96f, panelHeight - headerHeight - footerHeight - 20f);
        float rowHeight = 76f;
        float rowGap = 8f;
        float contentHeight = _pool.Count == 0 ? viewportHeight : _pool.Count * (rowHeight + rowGap);

        var panelRect = new Rect(panelX, panelY, panelWidth, panelHeight);
        var viewportRect = new Rect(panelX + 12f, panelY + headerHeight + 6f, panelWidth - 24f, viewportHeight);
        var contentRect = new Rect(0f, 0f, viewportRect.width - 18f, contentHeight);

        GuiInput.ReserveZone(panelRect);
        GUI.Box(panelRect, GUIContent.none);
        GUI.Label(
            new Rect(panelX + 12f, panelY + 8f, panelWidth - 24f, 24f),
            "TODAY'S CANDIDATES (signing fee = 2x daily wage)",
            CandidateHeaderStyle());

        _poolScroll = GUI.BeginScrollView(viewportRect, _poolScroll, contentRect, false, contentHeight > viewportHeight);
        if (_pool.Count == 0)
        {
            GUI.Label(
                new Rect(8f, 10f, contentRect.width - 16f, 24f),
                "Pool's empty. Word got out about the fighting.",
                CandidateBodyStyle());
        }
        else
        {
            for (int i = 0; i < _pool.Count; i++)
            {
                StaffMember member = _pool[i];
                float y = i * (rowHeight + rowGap);
                GUI.Box(new Rect(0f, y, contentRect.width, rowHeight), GUIContent.none);

                string body =
                    $"<b>{member.DisplayName}</b> - {member.Role}, ${member.DailyWage}/day\n" +
                    $"SPD {member.Attributes.Speed} / QLT {member.Attributes.Quality} / STA {member.Attributes.Stamina} - {TraitsOf(member)}";
                GUI.Label(
                    new Rect(12f, y + 10f, contentRect.width - 144f, rowHeight - 20f),
                    body,
                    CandidateBodyStyle());

                if (GUI.Button(new Rect(contentRect.width - 118f, y + 20f, 106f, 32f), $"Hire -${SigningCost(member)}"))
                {
                    HireCandidate(member);
                    GUI.EndScrollView();
                    return;
                }
            }
        }
        GUI.EndScrollView();

        if (GuiInput.Button(new Rect(panelX + 12f, panelY + panelHeight - footerHeight, panelWidth - 24f, 28f), "Close"))
            _panelOpen = false;
    }
}
