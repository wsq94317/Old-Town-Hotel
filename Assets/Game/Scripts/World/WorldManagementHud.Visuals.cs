using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class WorldManagementHud
{
    private static readonly Color RevivalPaper = Hex("#FFF4DA"), RevivalInk=Hex("#304D43");
    private RectTransform _menuCard;
    private RectTransform _menuBackdrop, _studioBackdrop;

    // The panel and its buttons stay inside SafeArea. Only this first child paints
    // behind rounded corners, status bars and the home indicator. Inverse anchors
    // also work before CanvasScaler has settled, including a resize while paused.
    private RectTransform AddBackdrop(RectTransform parent, string name, Color color)
    {
        var rect = CreateRect(name, parent);
        rect.SetAsFirstSibling();
        rect.gameObject.AddComponent<Image>().color = color;
        FitBackdrop(rect);
        return rect;
    }

    private void FitBackdrop(RectTransform backdrop)
    {
        if (backdrop == null) return;
        Vector2 min = _safeRoot.anchorMin;
        Vector2 size = _safeRoot.anchorMax - min;
        if (size.x <= 0f || size.y <= 0f) return;
        SetAnchors(backdrop, new Vector2(-min.x / size.x, -min.y / size.y),
            new Vector2((1f - min.x) / size.x, (1f - min.y) / size.y), Vector2.zero, Vector2.zero);
    }
    private static HotelGlyph Glyph(Transform parent, string kind, Color color, Vector2 min, Vector2 max)
    {
        var rect = CreateRect(kind + "Icon", parent);
        SetAnchors(rect, min, max, Vector2.zero, Vector2.zero);
        var glyph = rect.gameObject.AddComponent<HotelGlyph>();
        glyph.kind = kind;
        glyph.color = color;
        glyph.raycastTarget = false;
        return glyph;
    }

    private static void FitLine(TextMeshProUGUI text, float min, float max)
    {
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Ellipsis;
        text.enableAutoSizing = true;
        text.fontSizeMin = min;
        text.fontSizeMax = max;
    }

    private void BuildTop()
    {
        _topPanel = CreatePanel("EconomyHeader", _safeRoot, RevivalPaper);
        SetAnchors(_topPanel, Vector2.up, Vector2.one, new Vector2(10, -166), new Vector2(-10, -8));

        var brand = CreateText("Brand", _topPanel, 11, Teal, TextAlignmentOptions.MidlineLeft, true);
        var property = HotelFloorPlan.Scale;
        brand.text = PropertyTitle(property) + "  /  " + NumberOfRooms(HotelGrowth.RoomCount(property));
        SetAnchors(brand.rectTransform, Vector2.up, new Vector2(.47f, 1),
            new Vector2(63, -20), new Vector2(0, -2));
        FitLine(brand, 9.5f, 11);
        _dayTimeLabel = CreateText("DayTime", _topPanel, 12, RevivalInk, TextAlignmentOptions.MidlineRight, true);
        SetAnchors(_dayTimeLabel.rectTransform, new Vector2(.47f, 1), Vector2.one,
            new Vector2(0, -20), new Vector2(-13, -2));
        FitLine(_dayTimeLabel, 10, 12);

        _cashLabel = CreateText("Cash", _topPanel, 23, RevivalInk, TextAlignmentOptions.MidlineLeft, true);
        SetAnchors(_cashLabel.rectTransform, Vector2.up, new Vector2(.49f, 1),
            new Vector2(63, -49), new Vector2(0, -17));
        FitLine(_cashLabel, 16, 23);

        _safeboxButton = CreateButton("Safebox", _topPanel, out var safe, out _safeboxLabel,
            "", Gold, CollectSafebox);
        SetAnchors(safe, new Vector2(.64f, 1), Vector2.one, new Vector2(0, -48), new Vector2(-12, -19));
        _safeboxButtonImage = _safeboxButton.GetComponent<Image>();
        Stretch(_safeboxLabel.rectTransform, 3);
        FitLine(_safeboxLabel, 10, 13);
        var safeTrack = CreatePanel("SafeTrack", safe, GoldDark);
        SetAnchors(safeTrack, Vector2.zero, Vector2.right, new Vector2(7, 2), new Vector2(-7, 4));
        _safeboxFill = CreatePanel("SafeFill", safeTrack, RevivalPaper).GetComponent<Image>();
        Stretch(_safeboxFill.rectTransform);

        _netRateLabel = CreateText("NetRate", _topPanel, 11.5f, Teal, TextAlignmentOptions.MidlineLeft, true);
        SetAnchors(_netRateLabel.rectTransform, Vector2.up, new Vector2(.49f, 1),
            new Vector2(63, -64), new Vector2(-2, -46));
        FitLine(_netRateLabel, 11, 13);
        BuildReadinessLink();
        _todayProgressLabel = CreateText("TodayProgress", _topPanel, 11.5f, Slate, TextAlignmentOptions.MidlineRight, true);
        SetAnchors(_todayProgressLabel.rectTransform, new Vector2(.49f, 1), Vector2.one,
            new Vector2(2, -64), new Vector2(-13, -46));
        FitLine(_todayProgressLabel, 9.5f, 11.5f);
        _todayProgressLabel.raycastTarget = false;
        var track = CreatePanel("RevenueTrack", _topPanel, Hex("#E1D3B3"));
        SetAnchors(track, Vector2.up, Vector2.one, new Vector2(13, -65), new Vector2(-13, -63));
        _todayProgressFill = CreatePanel("TodayFill", track, Teal).GetComponent<Image>();
        Stretch(_todayProgressFill.rectTransform);

        var money = CreateButton("ViewMoney", _topPanel, out var hit, out var hint,
            "", Color.clear, OpenFinancials);
        SetAnchors(hit, Vector2.up, new Vector2(.49f,1), new Vector2(59,-64), new Vector2(0,-18));
        money.GetComponent<Outline>().enabled = false;
        hint.gameObject.SetActive(false);
        BuildRoomSummary();

        // One brass key, one decision. Both lines need a full CJK ascender and descender.
        _goalButton = CreateButton("NextGoal", _topPanel, out var goal, out var empty,
            "", Hex("#214E42"), OpenJourneyObjective);
        SetAnchors(goal, Vector2.zero, Vector2.right, new Vector2(5, 4), new Vector2(-5, 47));
        empty.gameObject.SetActive(false);
        var key = Glyph(goal, "key", Hex("#F1C67C"), Vector2.zero, Vector2.up);
        SetAnchors(key.rectTransform, Vector2.zero, Vector2.up, new Vector2(10, 9), new Vector2(34, -9));
        var arrow = Glyph(goal, "chevron", Hex("#F1C67C"), Vector2.right, Vector2.one);
        SetAnchors(arrow.rectTransform, Vector2.right, Vector2.one, new Vector2(-26, 10), new Vector2(-6, -10));
        _goalTitleLabel = CreateText("GoalTitle", goal, 13, RevivalPaper, TextAlignmentOptions.MidlineLeft, true);
        SetAnchors(_goalTitleLabel.rectTransform, Vector2.up, Vector2.one, new Vector2(44, -20), new Vector2(-30, -1));
        FitLine(_goalTitleLabel, 10.5f, 13);
        _goalBenefitLabel = CreateText("GoalBenefit", goal, 11, Hex("#DCEADF"), TextAlignmentOptions.MidlineLeft, false);
        SetAnchors(_goalBenefitLabel.rectTransform, Vector2.zero, Vector2.right, new Vector2(44, 6), new Vector2(-30, 23));
        _goalBenefitLabel.overflowMode = TextOverflowModes.Ellipsis;
        var goalTrack = CreatePanel("GoalTrack", goal, Hex("#53766A"));
        SetAnchors(goalTrack, Vector2.zero, Vector2.right, new Vector2(44, 3), new Vector2(-30, 5));
        _goalProgressFill = CreatePanel("GoalFill", goalTrack, Hex("#F1C67C")).GetComponent<Image>();
        Stretch(_goalProgressFill.rectTransform);
    }

    private void BuildBottomNavigation()
    {
        _bottomNav = CreatePanel("BottomNavigation", _safeRoot, RevivalPaper);
        SetAnchors(_bottomNav, Vector2.zero, Vector2.right, new Vector2(10, 8), new Vector2(-10, 80));
        var layout = _bottomNav.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.padding = new RectOffset(5, 5, 5, 5);
        layout.spacing = 4;
        layout.childControlWidth = layout.childForceExpandWidth = true;
        layout.childControlHeight = layout.childForceExpandHeight = true;
        string[] labels = { L("HOTEL","酒店"), L("RATES","房价"), L("TEAM","员工"), L("EMPIRE","帝国"), L("ROOMS","客房") };
        string[] icons = { "hotel", "coin", "team", "case", "bed" };
        for (int i = 0; i < labels.Length; i++)
        {
            DeskTab tab = (DeskTab)i;
            var button = CreateButton(tab.ToString(), _bottomNav, out var rect, out var label,
                labels[i], RevivalPaper, () => SelectTab(tab));
            rect.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            rect.GetComponent<Outline>().enabled = false;
            SetAnchors(label.rectTransform, Vector2.zero, Vector2.right, new Vector2(1, 2), new Vector2(-1, 24));
            FitLine(label, 10, 12.5f);
            Glyph(rect, icons[i], Teal, new Vector2(.2f, .43f), new Vector2(.8f, .91f));
            if (i > 0)
            {
                var divider = CreatePanel("Divider", rect, Hex("#DAC7A0"));
                SetAnchors(divider, Vector2.zero, Vector2.up, new Vector2(-2.5f, 12), new Vector2(-1.5f, -12));
                divider.GetComponent<Image>().raycastTarget = false;
            }
            _navButtons.Add(button);
            _navLabels.Add(label);
        }
    }
    private void AddEmployeeVisualCard(StaffMember member, bool clickable)
    {
        RectTransform card;
        if (clickable)
        {
            CreateButton("EmployeeProfile", _drawerContent, out card, out var label, "", RevivalPaper,
                () => ShowEmployee(member));
            label.gameObject.SetActive(false);
            var arrow = Glyph(card,"chevron",Teal,Vector2.right,Vector2.one);
            SetAnchors(arrow.rectTransform,new Vector2(1,.5f),new Vector2(1,.5f),new Vector2(-30,-12),new Vector2(-8,12));
        }
        else card=CreatePanel("EmployeePortraitCard",_drawerContent,RevivalPaper);
        card.gameObject.AddComponent<LayoutElement>().preferredHeight=104;
        string key=member.Role==StaffRole.Housekeeper?"housekeeper":member.Role==StaffRole.Inspector?"inspector":"reception";
        var portrait=CreatePanel("PortraitFrame",card,Hex("#E6D5AD"));SetAnchors(portrait,Vector2.zero,new Vector2(0,1),new Vector2(10,10),new Vector2(87,-10));
        var texture=EmployeePhoto(member) ?? Resources.Load<Texture2D>("GeneratedPlaceholders/UI/worker_"+key);
        var frame = CreateRect("Portrait", portrait);
        Stretch(frame, 2);
        SetArtwork(frame, "Image", texture);
        BookLine(card,"Employee",EmployeeName(member),4,24,99,33,16,RevivalInk,true);
        BookLine(card,"WorkerStatus",WorkerStatus(member),29,22,99,33,14,Teal,true);
        BookLine(card,"Morale",L("Morale ","士气 ")+member.Morale+"/100"+L("   ·   Base $","   ·   底薪 $")+member.DailyWage+L("/day","/天"),
            52,22,99,33,13,BookMuted);
        var bar=CreatePanel("MoraleTrack",card,Hex("#E5DCC2"));SetAnchors(bar,Vector2.zero,Vector2.right,new Vector2(100,14),new Vector2(-35,20));
        var fill=CreatePanel("MoraleFill",bar,member.Morale<35?Coral:Teal);SetAnchors(fill,Vector2.zero,new Vector2(Mathf.Clamp01(member.Morale/100f),1),Vector2.zero,Vector2.zero);
    }
    private void AddMenuArtwork()
    {
        _menuBackdrop = AddBackdrop(_sessionMenu, "HotelIllustration", Walnut);
        _menuBackdrop.gameObject.AddComponent<RectMask2D>();
        SetArtwork(_menuBackdrop, "Artwork", Resources.Load<Texture2D>("HotelArt/Revival/MenuLobby"),
            AspectRatioFitter.AspectMode.EnvelopeParent);

        var brass = Hex("#F0C482");
        var plaque = CreatePanel("TitlePlaque", _sessionMenu, new Color(.09f, .21f, .17f, .95f));
        SetAnchors(plaque, new Vector2(.10f, .795f), new Vector2(.90f, .96f), Vector2.zero, Vector2.zero);
        AddOutline(plaque, new Color(.87f, .69f, .38f, .85f), 1.25f);
        Glyph(plaque, "key", brass, new Vector2(.43f, .68f), new Vector2(.57f, .91f));
        for (int i = 0; i < 2; i++)
        {
            float x = i == 0 ? .20f : .56f;
            var rule = CreatePanel("BrassInlay", plaque, BrassLine);
            SetAnchors(rule, new Vector2(x, .79f), new Vector2(x + .24f, .79f),
                new Vector2(0, -.6f), new Vector2(0, .6f));
            rule.GetComponent<Image>().raycastTarget = false;
        }
        var title = CreateText("GameTitle", plaque, 36, RevivalPaper, TextAlignmentOptions.Center, true);
        title.text = L("OLD TOWN HOTEL", "老 城 酒 店");
        SetAnchors(title.rectTransform, new Vector2(.04f, .29f), new Vector2(.96f, .70f), Vector2.zero, Vector2.zero);
        FitLine(title, 21, 36);
        var subtitle = CreateText("Subtitle", plaque, 11, brass, TextAlignmentOptions.Center, true);
        subtitle.text = L("T H E   G R A N D   R E O P E N I N G", "O L D   T O W N   H O T E L");
        SetAnchors(subtitle.rectTransform, new Vector2(.04f, .075f), new Vector2(.96f, .30f), Vector2.zero, Vector2.zero);
        FitLine(subtitle, 9, 11.5f);
    }

    private static void SetArtwork(RectTransform parent, string name, Texture texture,
        AspectRatioFitter.AspectMode mode = AspectRatioFitter.AspectMode.FitInParent)
    {
        if (texture == null) return;
        var rect = CreateRect(name, parent);
        Stretch(rect);
        var image = rect.gameObject.AddComponent<RawImage>();
        image.texture = texture;
        image.raycastTarget = false;
        var fit = rect.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectRatio = (float)texture.width / texture.height;
        fit.aspectMode = mode;
    }
    private RectTransform CreateEmployeeActionRow()
    {
        var row=CreatePanel("EmployeeActions",_drawerContent,Color.clear);row.gameObject.AddComponent<LayoutElement>().preferredHeight=42;
        var layout=row.gameObject.AddComponent<HorizontalLayoutGroup>();layout.spacing=6;layout.childControlWidth=true;layout.childForceExpandWidth=true;
        return row;
    }
    private void AddEmployeeAction(Transform row,string label,System.Action action,Color color,bool enabled)
    {
        RectTransform rect;TextMeshProUGUI text;var button=CreateButton("EmployeeAction",row,out rect,out text,label,color==Ink ? BookPaper : color,action);
        rect.gameObject.AddComponent<LayoutElement>().flexibleWidth=1;Stretch(text.rectTransform,3);FitLine(text,10,13);button.interactable=enabled;
    }
    private void BuildRoomFilterPills()
    {
        var states=CreateEmployeeActionRow();
        string[] labels=GameText.UseChinese?new[]{"全部","破败","工程","整备","可售","故障"}:new[]{"All","Ruins","Jobs","Prep","Ready","Faults"};
        for(int i=0;i<labels.Length;i++){int f=i;AddEmployeeAction(states,labels[i],()=>{_roomFilter=f;_roomListPage=0;_drawerScrollReset=true;ForceDrawerRefresh();},_roomFilter==i?Teal:Paper,true);}
        int typesOnFloor = 0;
        for (int i = 0; i < Sim.Rooms.Count; ++i)
        {
            var room = Sim.Rooms.Peek(i);
            if (room.floor == _roomFloor) typesOnFloor |= 1 << (int)room.category;
        }
        if ((typesOnFloor & (typesOnFloor - 1)) == 0)
        {
            _roomTypeFilter = -1;
            return;
        }
        var types=CreateEmployeeActionRow();
        for(int i=-1;i<=2;i++){int f=i;AddEmployeeAction(types,i<0?L("ALL","全部房型"):RoomTypeName((Room2DRoomCategory)i),()=>{_roomTypeFilter=f;_roomListPage=0;_drawerScrollReset=true;ForceDrawerRefresh();},_roomTypeFilter==i?Teal:Paper,true);}
    }
    private void AddRoomVisualCard(Transform row,RoomRecord room)
    {
        int number=room.number;var job=Sim.Renovations.JobFor(number);RectTransform rect;TextMeshProUGUI empty;
        var button=CreateButton("Room_"+number,row,out rect,out empty,"",RevivalPaper,()=>{VisitLetterRoom(number);});
        empty.gameObject.SetActive(false);rect.gameObject.AddComponent<LayoutElement>().flexibleWidth=1;
        var thumbnail=CreatePanel("FurnitureThumbnail",rect,Hex("#EBDFC2"));SetAnchors(thumbnail,new Vector2(.035f,.12f),new Vector2(.43f,.91f),Vector2.zero,Vector2.zero);
        var texture=Resources.Load<Texture2D>("GeneratedPlaceholders/UI/room_"+(room.category==Room2DRoomCategory.Single?"single":room.category==Room2DRoomCategory.Twin?"twin":"king"));
        var frame = CreateRect("RoomFrame", thumbnail);
        Stretch(frame, 3);
        SetArtwork(frame, "BedImage", texture);
        var title=CreateText("RoomNumber",rect,21,RevivalInk,TextAlignmentOptions.TopLeft,true);title.text=number.ToString();SetAnchors(title.rectTransform,new Vector2(.48f,.57f),new Vector2(.97f,.96f),Vector2.zero,Vector2.zero);
        var type=CreateText("RoomCategory",rect,12,Slate,TextAlignmentOptions.MidlineLeft,false);FitLine(type,9,12);type.text=RoomTypeName(room.category);SetAnchors(type.rectTransform,new Vector2(.48f,.38f),new Vector2(.97f,.60f),Vector2.zero,Vector2.zero);
        bool clearing = Sim.Clearing.IsClearing(number);
        float progress = clearing ? Sim.Clearing.ProgressOf(number) : job?.Progress ?? 0f;
        Color accent = clearing ? BoardInk(6) : job != null ? Walnut :
            room.state == RoomSimState.Ruined ? Slate : BoardInk(Bucket(Sim, room));
        var pill = CreatePanel("RoomState",rect,accent);
        SetAnchors(pill,new Vector2(.47f,.11f),new Vector2(.96f,.35f),Vector2.zero,Vector2.zero);
        var state = CreateText("Status",pill,12,RevivalPaper,TextAlignmentOptions.Center,true);
        FitLine(state,9,12);
        Stretch(state.rectTransform);
        int total = JunkClearingModel.VisitsForOneRoom;
        state.text = clearing ? L("Clear ","清废 ") +
            (total-JunkClearingModel.VisitsRemaining(Sim.Clearing.WorkDoneOn(number))) + "/" + total
            : job != null ? L("Work ","施工 ") + Mathf.RoundToInt(progress*100)+"%"
            : GameText.T(RoomStatePalette.WordOf(room.state));
        if (clearing || job != null)
        {
            var track = CreatePanel("WorkTrack",rect,Hex("#DDD1B5"));
            SetAnchors(track,Vector2.zero,Vector2.right,new Vector2(6,3),new Vector2(-6,6));
            var fill=CreatePanel("WorkDone",track,accent);
            SetAnchors(fill,Vector2.zero,new Vector2(progress,1),Vector2.zero,Vector2.zero);
        }
    }
}

/// <summary>One 24-unit square per icon. Each path has a one-pixel soft edge at the current canvas scale.</summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class HotelGlyph : MaskableGraphic
{
    public string kind;
    private float _unit, _feather;
    private Vector2 _origin;

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        var box = rectTransform.rect;
        _unit = Mathf.Min(box.width, box.height) / 24f;
        if (_unit <= 0) return;
        _origin = box.center - Vector2.one * (12 * _unit);
        _feather = .5f / Mathf.Max(.5f, canvas != null ? canvas.scaleFactor : 1f);
        switch (kind)
        {
            case "menu":
                for (int y = 6; y <= 18; y += 6) Line(mesh,3,y,21,y,2.2f);
                break;
            case "bell":
                Arc(mesh,12,8,8,0,180,2);
                Line(mesh,3,8,21,8,2);
                Line(mesh,2,4,22,4,2);
                Line(mesh,12,16,12,20,2);
                Line(mesh,9,20,15,20,2);
                break;
            case "frame":
                for (int x = 3; x <= 21; x += 18)
                for (int y = 3; y <= 21; y += 18)
                {
                    Line(mesh,x,y,x == 3 ? 9 : 15,y,2.1f);
                    Line(mesh,x,y,x,y == 3 ? 9 : 15,2.1f);
                }
                Line(mesh,8,12,16,12,2);
                break;
            case "lens":
                Arc(mesh,10,14,7.5f,0,360,2.1f);
                Line(mesh,15.2f,8.7f,21.6f,2.3f,2.8f);
                Line(mesh,6,14,14,14,1.8f);
                Line(mesh,10,10,10,18,1.8f);
                break;
            case "rotate":
                Arc(mesh,12,12,9,-45,-359,2.3f);
                Line(mesh,21,11.5f,15,15.5f,2.2f);
                Line(mesh,20,11.6f,23,18,2.2f);
                break;
            case "coin":
                Arc(mesh, 12, 12, 10, 0, 360, 1.7f);
                Arc(mesh, 12, 14.5f, 2.5f, 28, 270, 1.8f);
                Arc(mesh, 12, 9.5f, 2.5f, 90, -152, 1.8f);
                Line(mesh, 12, 16.8f, 12, 19, 1.6f);
                Line(mesh, 12, 5, 12, 7.2f, 1.6f);
                break;
            case "key":
                Arc(mesh, 7.8f, 16.2f, 5.2f, 0, 360, 2.2f);
                Line(mesh, 11, 13, 21.5f, 2.5f, 2.3f);
                Line(mesh, 16.2f, 7.8f, 18.7f, 10.3f, 2);
                Line(mesh, 19.5f, 4.5f, 22.3f, 7.3f, 2);
                break;
            case "chevron":
                Line(mesh, 9, 19, 16.5f, 11.5f, 2.6f);
                Line(mesh, 9, 5, 16.5f, 12.5f, 2.6f);
                break;
            case "team":
                Arc(mesh, 12, 16.5f, 3.7f, 0, 360);
                Arc(mesh, 12, 3.5f, 6.3f, 0, 180);
                Arc(mesh, 4.5f, 14, 2.25f, 0, 360, 1.65f);
                Arc(mesh, 19.5f, 14, 2.25f, 0, 360, 1.65f);
                Arc(mesh, 5.6f, 5, 4.15f, 81, 180, 1.65f);
                Arc(mesh, 18.4f, 5, 4.15f, 0, 99, 1.65f);
                break;
            case "bed":
                Line(mesh, 2, 4, 2, 20);
                Line(mesh, 22, 4, 22, 14);
                Line(mesh, 2, 8, 22, 8, 2.6f);
                Line(mesh, 4.8f, 12.5f, 9, 12.5f, 3.8f);
                Line(mesh, 11, 12.9f, 22, 12.9f, 4.6f);
                break;
            case "case":
                Line(mesh, 2, 4, 22, 4);
                Line(mesh, 3, 4, 3, 15);
                Line(mesh, 3, 14, 8, 14);
                Line(mesh, 21, 4, 21, 15);
                Line(mesh, 16, 14, 21, 14);
                Line(mesh, 8, 4, 8, 20);
                Line(mesh, 16, 4, 16, 20);
                Line(mesh, 7, 19, 17, 19);
                Line(mesh, 12, 19, 12, 22);
                for (int y = 8; y <= 14; y += 3) Line(mesh, 10.7f, y, 13.3f, y, 1.5f);
                break;
            default:
                Line(mesh, 2, 3, 22, 3);
                Line(mesh, 5, 3, 5, 18.5f);
                Line(mesh, 19, 3, 19, 18.5f);
                Line(mesh, 3, 17, 12.5f, 21.5f);
                Line(mesh, 11.5f, 21.5f, 21, 17);
                for (int x = 9; x <= 15; x += 6)
                    for (int y = 10; y <= 14; y += 4) Line(mesh, x, y, x, y + 2, 2.3f);
                Line(mesh, 12, 3, 12, 7.5f, 3.4f);
                break;
        }
    }

    private void Line(VertexHelper mesh, float ax, float ay, float bx, float by, float weight = 1.9f)
    {
        Vector2 a = new Vector2(ax, ay), b = new Vector2(bx, by);
        Vector2 normal = Vector2.Perpendicular(b - a).normalized;
        Section(mesh, a, normal, weight, false);
        Section(mesh, b, normal, weight, true);
    }

    private void Arc(VertexHelper mesh, float x, float y, float radius, float from, float to, float weight = 1.9f)
    {
        int segments = Mathf.Max(8, Mathf.CeilToInt(Mathf.Abs(to - from) / 9));
        for (int s = 0; s <= segments; s++)
        {
            float angle = Mathf.Lerp(from, to, (float)s / segments) * Mathf.Deg2Rad;
            Vector2 normal = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            Section(mesh, new Vector2(x, y) + normal * radius, normal, weight, s != 0);
        }
    }

    private void Section(VertexHelper mesh, Vector2 point, Vector2 normal, float weight, bool join)
    {
        Vector2 centre = _origin + point * _unit;
        float halfWidth = weight * _unit * .5f;
        Vector2 outer = normal * (halfWidth + _feather);
        Vector2 inner = normal * Mathf.Max(0, halfWidth - _feather);
        Color32 solid = color, edge = color;
        edge.a = 0;
        int first = mesh.currentVertCount;
        mesh.AddVert(centre - outer, edge, Vector2.zero);
        mesh.AddVert(centre - inner, solid, Vector2.zero);
        mesh.AddVert(centre + inner, solid, Vector2.zero);
        mesh.AddVert(centre + outer, edge, Vector2.zero);
        if (!join) return;
        for (int i = first; i < first + 3; i++)
        {
            mesh.AddTriangle(i - 4, i, i + 1);
            mesh.AddTriangle(i + 1, i - 3, i - 4);
        }
    }
}
