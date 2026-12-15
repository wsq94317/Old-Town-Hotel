using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class WorldManagementHud
{
    private RectTransform _sceneToolbar,_sceneViewPanel,_sceneFloorPanel,_sceneNavigator;
    private RectTransform _sceneTimeControls;
    private TextMeshProUGUI _scenePauseLabel,_sceneSpeedLabel;
    private float _sceneResumeSpeed=1;
    private TextMeshProUGUI _sceneModeLabel,_sceneFloorLabel,_sceneNavigatorTitle,_sceneLegend;
    private ManagerCameraRig _sceneRig;
    private WorldInputController _sceneInput;
    private TaskDispatcher _sceneDispatcher;
    private readonly Dictionary<int,Button> _sceneRoomButtons=new Dictionary<int,Button>();
    private readonly Button[] _planFloorTabs = new Button[2];
    private int _planFloor;
    public static bool SceneCameraInputBlocked {
        get {
            var h=ActiveInstance;if(h==null)return false;
            return h._ledgerOpen || h._frontDeskOpen || h._studioOpen || h._drawerOpen || h._hudMode==WorldHudMode.MorningReport
                || (h._sessionMenu!=null&&h._sessionMenu.gameObject.activeInHierarchy)
                || (h._sceneNavigator!=null&&h._sceneNavigator.gameObject.activeInHierarchy);
        }
    }
    private int ServicePriorityRevision=>_sceneDispatcher!=null ? _sceneDispatcher.PriorityRevision : 0;
    private HotelLocator _locator;
    private TextMeshProUGUI _placeName;
    private readonly Button[] _chooseStorey = new Button[FloorMath.FloorCount];
    private int _lastFloor = -1;
    private string _lastArea;
    private void BuildSceneControls()
    {
        _lastFloor = -1;
        _lastArea = null;
        _sceneToolbar = CreatePanel("SceneControlBar", _safeRoot, BookInk);
        SetAnchors(_sceneToolbar, Vector2.up, Vector2.one, new Vector2(10,-222), new Vector2(-10,-171));

        var floor = CreateButton("FloorPicker", _sceneToolbar, out var place, out _sceneFloorLabel, "", Color.clear,
            () => ToggleScenePanel(_sceneFloorPanel));
        floor.GetComponent<Outline>().enabled = false;
        SetAnchors(place, Vector2.zero, new Vector2(.356f,1), Vector2.zero, Vector2.zero);
        var graphic = CreateRect("YouAreHere", place);
        SetAnchors(graphic, Vector2.zero, new Vector2(.48f,1), new Vector2(3,1), new Vector2(0,-1));
        _locator = graphic.gameObject.AddComponent<HotelLocator>();
        _locator.raycastTarget = false;
        _sceneFloorLabel.alignment = TextAlignmentOptions.MidlineLeft;
        _sceneFloorLabel.color = BookPaper;
        FitLine(_sceneFloorLabel, 11, 14);
        SetAnchors(_sceneFloorLabel.rectTransform, new Vector2(.5f,.49f),Vector2.one,new Vector2(0,0),new Vector2(-3,-2));
        _placeName = CreateText("Area",place,12,Hex("#FFDA8C"),TextAlignmentOptions.MidlineLeft,false);
        FitLine(_placeName,10,13);
        SetAnchors(_placeName.rectTransform, new Vector2(.5f,0),new Vector2(1,.51f),new Vector2(0,3),new Vector2(-4,0));

        RectTransform SceneButton(string id, int index, string symbol, string caption, UnityEngine.Events.UnityAction click,
            out TextMeshProUGUI text)
        {
            var btn = CreateButton(id, _sceneToolbar, out var rect, out text, caption, Color.clear, () => click());
            btn.GetComponent<Outline>().enabled = false;
            float left = .356f + index * .161f;
            SetAnchors(rect, new Vector2(left,0), new Vector2(left + .161f,1), Vector2.zero, Vector2.zero);
            var divider = CreatePanel("Rule",rect,Hex("#45695B"));
            SetAnchors(divider,Vector2.zero,Vector2.up,new Vector2(0,8),new Vector2(1,-8));
            divider.GetComponent<Image>().raycastTarget = false;
            var glyph = Glyph(rect,symbol,Hex("#F0CB82"),Vector2.zero,Vector2.one);
            SetAnchors(glyph.rectTransform,new Vector2(.5f,1),new Vector2(.5f,1),new Vector2(-11,-26),new Vector2(11,-4));
            text.color = BookPaper;
            SetAnchors(text.rectTransform,Vector2.zero,Vector2.right,new Vector2(2,2),new Vector2(-2,26));
            FitLine(text,10,13.5f);
            return rect;
        }
        SceneButton("ReturnFrontDesk",0,"bell",L("Reception","前台"),GoToDeskOrView,out _walkReception);
        SceneButton("TurnScene",1,"rotate",L("Rotate","旋转"),() => {
            CloseScenePanels();
            _sceneRig?.RotateStep(90);
        },out _);
        _cycleCameraButton = SceneButton("CycleCamera",2,"frame","",() => {
            CloseScenePanels();
            _sceneRig?.ShowFloorOrReturn();
            ForceAllRefresh();
        },out _cycleCameraText);
        SceneButton("CameraControls",3,"lens",L("Camera","镜头"),() => ToggleScenePanel(_sceneViewPanel),out _);

        _sceneViewPanel=CreatePanel("CameraControlPopover",_safeRoot,RevivalPaper);
        SetAnchors(_sceneViewPanel,Vector2.one,Vector2.one,new Vector2(-298,-492),new Vector2(-10,-227));
        AddOutline(_sceneViewPanel,BookRule,1.2f);
        BookLine(_sceneViewPanel,"CameraGestureHint",L("Drag to pan. Twist or right-drag to turn.",
            "单指拖动画面，双指旋转或捏合"),4,23,12,8,13.5f,BookInk,true);
        BookLine(_sceneViewPanel,"DesktopHint",L("Q / E turn   ·   wheel zooms   ·   H to reception",
            "右键拖动或 Q / E 旋转，滚轮缩放，H 回前台"),26,22,12,8,12,BookMuted);
        AddSceneCameraButton("RotateLeft",L("Left 45°","左转 45°"),0,0,()=>_sceneRig?.RotateStep(-45));
        AddSceneCameraButton("RotateRight",L("Right 45°","右转 45°"),1,0,()=>_sceneRig?.RotateStep(45));
        AddSceneCameraButton("ZoomIn",L("Zoom in +","放大 +"),0,1,()=>_sceneRig?.ZoomBy(-1.25f));
        AddSceneCameraButton("ZoomOut",L("Zoom out −","缩小 −"),1,1,()=>_sceneRig?.ZoomBy(1.25f));
        AddSceneCameraButton("OverheadView",L("Full floor","整层俯瞰"),0,2,()=>{
            _sceneRig?.ViewEntireFloor();CloseScenePanels();ForceAllRefresh();
        });
        AddSceneCameraButton("ResetView",L("Reset view","恢复构图"),1,2,()=>{
            if (RoomSelection.Selected > 0) _sceneRig?.FocusPreferredRoom(RoomSelection.Selected);
            else _sceneRig?.ResetView();
            CloseScenePanels();
        });
        AddSceneCameraButton("LocateManager",L("Find manager","定位经理"),0,3,()=>{
            _sceneRig?.ReturnToTarget();CloseScenePanels();
        });
        AddSceneCameraButton("HideCameraControls",L("Done","收起"),1,3,CloseScenePanels);
        _sceneViewPanel.gameObject.SetActive(false);

        _sceneFloorPanel=CreatePanel("FloorPickerPopover",_safeRoot,RevivalPaper);
        SetAnchors(_sceneFloorPanel,Vector2.up,Vector2.up,new Vector2(10,-644),new Vector2(266,-227));
        AddOutline(_sceneFloorPanel,BookRule,1.2f);
        CreateButton("RoomNavigator",_sceneFloorPanel,out var map,out var mapCaption,L("Room map  ›","按房号找房间  ›"),Teal,OpenSceneNavigator);
        SetAnchors(map,Vector2.up,Vector2.one,new Vector2(8,-54),new Vector2(-8,-8));
        FitLine(mapCaption,11,15);
        _walkRooms = mapCaption;
        CreateButton("TourBookmark",_sceneFloorPanel,out _floorMarkRow,out _floorMark,"",BookInk,VisitRoomMark);
        SetAnchors(_floorMarkRow,Vector2.up,Vector2.one,new Vector2(8,-104),new Vector2(-8,-60));
        _floorMark.color = BookPaper;
        FitLine(_floorMark,11,15);
        for(int i=0;i<HotelFloorPlan.Floors;i++)
        {
            int storey=i;
            _chooseStorey[i]=CreateButton("ViewFloor_"+i,_sceneFloorPanel,out var row,out var floorName,
                SceneFloorName(i),BookPaper,()=>ChooseStorey(storey));
            SetAnchors(row,Vector2.up,Vector2.one,new Vector2(8,-104-i*50),new Vector2(-8,-60-i*50));
            FitLine(floorName,11,14);
        }
        _sceneFloorPanel.gameObject.SetActive(false);

        _sceneTimeControls=CreatePanel("PlanningTimeControls",_safeRoot,Color.clear);
        SetAnchors(_sceneTimeControls,Vector2.one,Vector2.one,new Vector2(-158,-271),new Vector2(-10,-227));
        CreateButton("DirectorWalkMode",_sceneTimeControls,out var mode,out _sceneModeLabel,"",BookPaper,()=>{
            if (_sceneInput != null) _sceneInput.SetDirectorMode(!_sceneInput.IsDirectorMode);
            RefreshSceneControls();
        });
        _sceneModeButton = mode;
        FitLine(_sceneModeLabel,11,14);
        CreateButton("PlanningPause",_sceneTimeControls,out var pause,out _scenePauseLabel,"",Teal,()=>{
            if(_speed>0){_sceneResumeSpeed=_speed;SetSpeed(0);}else SetSpeed(_sceneResumeSpeed);
            RefreshSceneControls();
        });
        SetAnchors(pause,Vector2.zero,new Vector2(.60f,1),Vector2.zero,new Vector2(-3,0));
        CreateButton("PlanningSpeed",_sceneTimeControls,out var speed,out _sceneSpeedLabel,"",BookPaper,()=>{
            float active = _speed == 0 ? _sceneResumeSpeed : _speed;
            _sceneResumeSpeed = active < 3 ? 3 : active < 6 ? 6 : 1;
            if (_speed > 0) SetSpeed(_sceneResumeSpeed);
            RefreshSceneControls();
        });
        SetAnchors(speed,new Vector2(.60f,0),Vector2.one,new Vector2(2,0),Vector2.zero);
        FitLine(_scenePauseLabel,11,14); FitLine(_sceneSpeedLabel,10,14);
        BuildEventLink();

    }

    private RectTransform _sceneModeButton;
    private void AddSceneCameraButton(string name,string text,int column,int row,System.Action action)
    {
        CreateButton(name,_sceneViewPanel,out var rect,out var label,text,row<2 ? Teal : BookPaper,action);
        SetAnchors(rect,new Vector2(column*.5f,1),new Vector2((column+1)*.5f,1),
            new Vector2(column == 0 ? 9 : 3,-99-row*52),new Vector2(column == 0 ? -3 : -9,-53-row*52));
        FitLine(label,11,14);
    }

    private void BuildSceneNavigator()
    {
        // Share the room board's modal and pause. Browsing a different
        // storey only changes this paper plan, never the 3D camera behind it.
        _sceneNavigator = CreateRect("RoomNavigationOverlay", _ledgerPaper);
        Stretch(_sceneNavigator, 0);
        _sceneNavigatorTitle = LedgerLine(_sceneNavigator, "Title", L("Room map","客房平面图"),
            21, RevivalInk, 16, 10, 212, 44);
        CreateButton("PlanToBoard", _sceneNavigator, out var rect, out var label, L("Room list  ›","全店房态  ›"),
            Teal, () => { CloseLedger(); OpenHotelBoard(); });
        LedgerBox(rect, 252, 11, 142, 44);
        FitLine(label, 11, 15);
        int guestFloors = HotelFloorPlan.GuestFloors;
        for (int i = 0; i < guestFloors; ++i)
        {
            int storey = i + 2;
            _planFloorTabs[i] = CreateButton("PlanFloor" + storey, _sceneNavigator, out rect, out label, "",
                Teal, () => PaintSceneNavigator(storey));
            LedgerBox(rect, 12 + i * 222, 62, guestFloors == 1 ? 438 : 216, 48);
            FitLine(label, 12, 16);
        }
        for (int b = 1; b <= 6; ++b)
        {
            var chip = CreatePanel("State" + b, _sceneNavigator, BoardInk(b));
            LedgerBox(chip, 12 + (b-1)*74, 118, 68, 31);
            var word = CreateText("Label", chip, 13, b == 5 ? RevivalInk : RevivalPaper, TextAlignmentOptions.Center, true);
            word.text = StateCaption(b);
            Stretch(word.rectTransform, 1);
            FitLine(word, 10, 13);
        }
        _sceneLegend = LedgerLine(_sceneNavigator, "Legend", "", 13, Slate, 16, 152, 430, 24, false);
        FitLine(_sceneLegend, 11, 13);
        var map=CreatePanel("SpatialFloorPlan",_sceneNavigator,Hex("#C8C2A8"));
        SetAnchors(map,Vector2.zero,Vector2.one,new Vector2(12,12),new Vector2(-12,-181));
        if (HotelFloorPlan.Compact)
        {
            AddPlanBlock(map, "Gallery", Vector3.zero, new Vector2(HotelFloorPlan.Width, 2.4f), Hex("#E2C999"));
            float x = HotelFloorPlan.LiftX - .9f;
            AddPlanCaption(map, L("LIFT", "电梯"), new Vector3(x,0,0), 14);
            AddPlanCaption(map, L("STREET", "老街侧"), new Vector3(x,0,4), 15);
            AddPlanCaption(map, L("GARDEN", "花园侧"), new Vector3(x,0,-4), 15);
        }
        else
        {
            AddPlanBlock(map,"Core",Vector3.zero,new Vector2(20,40),new Color(.89f,.85f,.72f));
            foreach(int side in new[]{-1,1}) {
                AddPlanBlock(map,"Courtyard",new Vector3(side*22.5f,0,0),new Vector2(25,11),new Color(.58f,.69f,.54f));
                AddPlanCaption(map,side<0?L("WEST GARDEN","西庭院"):L("EAST GARDEN","东庭院"),new Vector3(side*22.5f,0,0),13);
                AddPlanBlock(map,"EndGallery",new Vector3(side*41,0,0),new Vector2(2,27),new Color(.94f,.90f,.77f));
                foreach(int z in new[]{-1,1})AddPlanBlock(map,"WingCorridor",new Vector3(side*25,0,z*12),new Vector2(32,2.4f),new Color(.94f,.90f,.77f));
            }
            AddPlanCaption(map,L("LIFTS / HALL","电梯 / 中央厅"),new Vector3(0,0,0),13);
            AddPlanCaption(map,L("LINEN","布草间"),HotelFloorPlan.Linen,11);
        }
        for(int i=1;i<=HotelFloorPlan.KeysPerFloor;i++) {
            int offset=i;
            var button=CreateButton("NavigateRoom_"+i,map,out rect,out label,"",Teal,()=>{
                if (!_ledgerOpen) return;
                int room = _planFloor * 100 + offset;
                CloseLedger();
                GoToRoomNumber(room);
            });
            var point=HotelFloorPlan.MapPoint(HotelFloorPlan.Room(200+i).Centre);
            var half = new Vector2((HotelFloorPlan.Compact ? 3.34f : 2.68f) / HotelFloorPlan.Depth,
                2.48f / HotelFloorPlan.Width);
            SetAnchors(rect, point - half, point + half, new Vector2(1,1.3f), new Vector2(-1,-1.3f));
            Stretch(label.rectTransform, 1);
            FitLine(label, 11, HotelFloorPlan.Compact ? 18 : 16);
            _sceneRoomButtons.Add(i,button);
        }
        _sceneNavigator.gameObject.SetActive(false);
    }
    private void AddPlanBlock(RectTransform map,string name,Vector3 centre,Vector2 size,Color colour)
    {
        var block=CreatePanel(name,map,colour);var point=HotelFloorPlan.MapPoint(centre);
        block.anchorMin=point-new Vector2(size.y/HotelFloorPlan.Depth,size.x/HotelFloorPlan.Width)*.5f;
        block.anchorMax=point+new Vector2(size.y/HotelFloorPlan.Depth,size.x/HotelFloorPlan.Width)*.5f;
        block.offsetMin=block.offsetMax=Vector2.zero;block.GetComponent<Image>().raycastTarget=false;
    }
    private void AddPlanCaption(RectTransform map,string text,Vector3 centre,int size)
    {
        var label=CreateText("PlanLabel",map,size,RevivalInk,TextAlignmentOptions.Center,true);label.text=text;
        var point=HotelFloorPlan.MapPoint(centre);label.rectTransform.anchorMin=label.rectTransform.anchorMax=point;
        label.rectTransform.sizeDelta=new Vector2(106,24);label.rectTransform.anchoredPosition=Vector2.zero;
        FitLine(label,10,size);
    }
    private void ToggleScenePanel(RectTransform panel)
    {
        bool open=panel!=null&&!panel.gameObject.activeSelf;CloseScenePanels();if(panel!=null)panel.gameObject.SetActive(open);RefreshSceneControls();
    }
    private void CloseScenePanels()
    {
        foreach(var panel in new[]{_sceneViewPanel,_sceneFloorPanel})if(panel!=null)panel.gameObject.SetActive(false);
    }
    private void OpenSceneNavigator()
    {
        if (_sceneRig == null || !BeginLedger()) return;
        if (_sceneNavigator == null) BuildSceneNavigator();
        _sceneNavigator.gameObject.SetActive(true);
        _sceneNavigatorTitle.text = Walking ? L("Walk to door", "点房号走到门口") : L("Room map", "客房平面图");
        _sceneLegend.text = Walking
            ? (_speed == 0 ? L("Paused  ·  Pick a door, then tap Play to walk", "已暂停  ·  选房后点「继续」，经理会自动乘梯到门口")
                : L("Pick a door  ·  The manager will take the lift", "选房后经理会自动乘梯，到门口停下"))
            : HotelFloorPlan.Compact
            ? L("Lift at top   ·   Tap a room to visit", "上方是电梯     ·     点房号进入实景")
            : L("← N    ·    East at top    ·    Tap a room to visit", "← 北     ·     上方为东翼     ·     点房号进入实景");
        FitLedger();
        PaintSceneNavigator(_sceneRig.ViewedFloor == 2 ? 3 : 2);
    }

    private void PaintSceneNavigator(int storey)
    {
        storey = Mathf.Clamp(storey, 2, HotelFloorPlan.GuestFloors + 1);
        _planFloor = storey;
        int marked = MarkedRoom;
        for (int i = 0; i < HotelFloorPlan.GuestFloors; ++i)
        {
            int floor = 2 + i;
            int ready = 0;
            for (int n = floor*100 + 1; n <= floor*100 + HotelFloorPlan.KeysPerFloor; n++)
                if (Sim.Rooms.Contains(n) && Bucket(Sim, Sim.Rooms.At(n)) == 1) ++ready;

            var tab = _planFloorTabs[i];
            var label = tab.GetComponentInChildren<TextMeshProUGUI>();
            label.text = floor + "F  ·  " + StateCaption(1) + " " + ready
                + (marked/100 == floor ? "   ★ " + marked : "");
            tab.targetGraphic.color = storey == floor ? Teal : Hex("#E9DFC7");
            label.color = storey == floor ? RevivalPaper : RevivalInk;
        }
        foreach (var pair in _sceneRoomButtons)
        {
            int number = storey*100 + pair.Key;
            var button = pair.Value;
            button.interactable = Sim.Rooms.Contains(number);
            if (!button.interactable) continue;
            int bucket = Bucket(Sim, Sim.Rooms.At(number));
            button.targetGraphic.color = BoardInk(bucket);
            var label = button.GetComponentInChildren<TextMeshProUGUI>();
            label.text = (number == marked ? "★" : "") + number
                + (HotelFloorPlan.Compact ? "   " + RoomCaption(bucket, number) : "");
            label.color = bucket == 5 ? Hex("#675C46") : RevivalPaper;
            var outline = button.GetComponent<Outline>();
            bool selected = number == RoomSelection.Selected;
            outline.effectColor = selected ? Hex("#D88A2B") : new Color(.48f,.32f,.12f,.32f);
            outline.effectDistance = Vector2.one * (selected ? 2.1f : .8f);
        }
    }

    private void ViewSceneFloor(int floor)
    {
        CloseScenePanels();
        if (floor == 0) { FocusReception(); return; }
        if (!FacilitySystem.FloorAccessible(floor)) { OpenInvestmentPage(0); return; }
        if (_sceneInput != null && !_sceneInput.IsDirectorMode) _sceneInput.SetDirectorMode(true);
        ClearWorldSelection();
        if (_sceneRig != null)
        {
            // Changing a storey is a navigation action. Never inherit an unrelated
            // camera offset from the other end of the building.
            _sceneRig.FocusOnPoint(new Vector3(0,FloorMath.BaseYFor(floor),0),true);
            if (floor == 1 || floor == 2) _sceneRig.ViewEntireFloor();
            else
            {
                _sceneRig.ResetView();
                _sceneRig.OrbitBy(-32,4);
                _sceneRig.SetZoom(12);
            }
        }
        RefreshSceneControls();
    }

    public static bool GoToReception()
    {
        var hud = ActiveInstance;
        if (hud == null || SceneCameraInputBlocked || hud._hudMode != WorldHudMode.Operations) return false;
        if (hud._touring) hud.EndRoomTour(true);
        else hud.GoToDeskOrView();
        return true;
    }

    private void FocusReception()
    {
        CloseScenePanels();
        if (_sceneInput != null && !_sceneInput.IsDirectorMode) _sceneInput.SetDirectorMode(true);
        ClearWorldSelection();
        _sceneRig?.ShowReception();
        ForceAllRefresh();
        RefreshSceneControls();
    }

    private void RefreshLocator(Rect visible)
    {
        if (_locator == null || !_locator.isActiveAndEnabled || _sceneRig == null) return;
        _locator.Track(_sceneRig, visible);
        int floor = _sceneRig.ViewedFloor;
        if (floor != _lastFloor)
        {
            _lastFloor = floor;
            _sceneFloorLabel.text = (floor+1) + L("F  Floors ›","F  楼层 ›");
        }
        string area = CurrentArea(floor);
        if (area == _lastArea) return;
        _lastArea = area;
        _placeName.text = area;
    }

    private string CurrentArea(int floor)
    {
        if (_sceneRig.IsFloorOverview) return PlanHeading(floor);
        var point = _sceneRig.FocusPoint;
        if (HotelFloorPlan.Compact)
        {
            if (point.x >= HotelFloorPlan.LandingX - .5f && Mathf.Abs(point.z) < 2.25f) return L("Lift", "电梯厅");
            if (floor == 1 || floor == 2)
                return Mathf.Abs(point.z) < 1.5f ? L("Gallery", "客房走廊")
                    : point.z > 0 ? L("Street side", "老街侧") : L("Garden side", "花园侧");
            if (floor == 0)
            {
                if (point.x < -15) return L("Library", "阅览室");
                if (point.x > 15) return L("Dining", "餐厅");
                if (point.x > 8 && point.z < -2) return L("Tea", "茶座");
                if (point.x < -3 && point.x > -10 && point.z < -2) return L("Music", "钢琴厅");
                if (point.x < -10) return point.z > 2 ? L("Staff", "休息室") : point.z < -2 ? L("Office", "办公室") : L("Stock", "材料库");
                if (point.x > 8 && point.z > 3) return L("Kitchen", "小厨房");
                if (point.x < -3) return L("Lounge", "休闲吧");
                if (point.x > 3) return point.z < 0 ? L("Studio", "设计桌") : L("Luggage", "行李寄存");
                return point.z < -3 ? L("Entrance", "主入口") : L("Lobby", "大堂");
            }
            if (floor == FacilitySystem.RestaurantFloor)
            {
                if (point.x < -10) return point.z > 0 ? L("Booths","窗边座") : L("Banquet","宴会厅");
                if (point.x > 10) return point.z > 0 ? L("Coffee","咖啡吧") : L("Café","茶座");
                if (point.z > 2 && point.x > 4) return L("Kitchen","厨房");
                if (point.x < -6) return L("Bar","吧台");
                return L("Restaurant","餐厅");
            }
            if (point.x < -10) return point.z > 0 ? L("Stretch","伸展区") : L("Balance","平衡球");
            if (point.x > 10) return point.z > 0 ? L("Lockers","更衣区") : L("Spin","单车区");
            if (point.z > 1 && point.x < 0) return L("Cardio","跑步机");
            if (point.z < -1 && point.x > 0) return L("Weights","力量区");
            return L("Gym","健身房");
        }
        bool west = point.x < 0, north = point.z > 0;
        if (Mathf.Abs(point.x) > 10)
        {
            if ((floor == 1 || floor == 2) && Mathf.Abs(point.x) >= 35 && Mathf.Abs(point.z) < 5.5f)
                return west ? L("West end", "西端客房") : L("East end", "东端客房");
            if (Mathf.Abs(point.z) < 5.5f) return west ? L("West court", "西庭院") : L("East court", "东庭院");
            if (floor == 0)
            {
                if (west) return north ? L("Reading", "西北 · 阅读") : L("Staff", "西南 · 后勤");
                return north ? L("Café", "东北 · 咖啡") : L("Arrivals", "东南 · 等候");
            }
            if (west) return north ? L("NW wing", "西北翼") : L("SW wing", "西南翼");
            return north ? L("NE wing", "东北翼") : L("SE wing", "东南翼");
        }
        if (floor == 0)
        {
            if (point.z < -9) return L("Entrance", "主入口");
            if (point.z > 8) return L("Piano", "钢琴厅");
            if (point.x > 6) return L("Lifts", "电梯厅");
            if (point.x < -4) return L("Lounge", "休闲吧");
            if (point.z > -.5f) return L("Reception", "前台");
            return L("Lobby", "大堂");
        }
        switch (floor)
        {
            case 1:
            case 2: return point.x > 5 ? L("Lifts", "电梯厅") : L("Central hall", "中央厅");
            case 3: return L("Restaurant","餐厅");
            case 4: return L("Gym", "健身房");
            case 5: return L("Casino", "赌场");
            default: return L("Pool", "屋顶泳池");
        }
    }

    private static string SceneFloorName(int floor)
    {
        if (HotelFloorPlan.Compact && floor <= 2)
        {
            if (floor == 0) return L("1F · Lobby", "1F · 大堂");
            int first = (floor + 1) * 100 + 1;
            return (floor + 1) + L("F · Rooms ", "F · 客房 ") + first + "–" + (first + HotelFloorPlan.KeysPerFloor - 1);
        }
        string[] names=GameText.UseChinese ? new[]{"大堂 / 庭院","客房 · 四翼","客房 · 四翼","餐厅","健身房","赌场","泳池"}
            : new[]{"Lobby","Guest rooms","Upper rooms","Restaurant","Gym","Casino","Pool"};
        return (floor+1)+"F · "+names[Mathf.Clamp(floor,0,names.Length-1)];
    }
    private void RefreshSceneControls()
    {
        if(_sceneToolbar==null)return;
        if(_sceneRig==null)_sceneRig=FindFirstObjectByType<ManagerCameraRig>();
        if(_sceneInput==null)_sceneInput=FindFirstObjectByType<WorldInputController>();
        if(_sceneDispatcher==null)_sceneDispatcher=FindFirstObjectByType<TaskDispatcher>();
        bool visible=_hudMode==WorldHudMode.Operations&&!_drawerOpen;
        _sceneToolbar.gameObject.SetActive(visible);
        _sceneTimeControls.gameObject.SetActive(visible&&!_sceneViewPanel.gameObject.activeSelf&&!_sceneFloorPanel.gameObject.activeSelf);
        _scenePauseLabel.text = _speed == 0 ? L("▶ Play","▶ 继续") : L("Ⅱ Pause","Ⅱ 暂停");
        _sceneSpeedLabel.text = (_speed == 0 ? _sceneResumeSpeed : _speed).ToString("0.##") + "×";
        if (!visible) { CloseScenePanels(); return; }
        bool directing = _sceneInput != null && _sceneInput.IsDirectorMode;
        bool vipAtDesk = directing && _vipInvitation && _sceneRig != null && _sceneRig.IsFloorOverview;
        _walkReception.text = vipAtDesk ? L("Desk · VIP", "前台·贵宾")
            : directing ? L("Reception", "前台") : L("Walk back", "走回前台");
        _walkReception.color = vipAtDesk ? Hex("#FFDA8C") : BookPaper;
        _walkRooms.text = directing ? L("Room map  ›", "按房号找房间  ›") : L("Walk to a room  ›", "按房号带路  ›");
        _sceneModeLabel.text = directing ? L("Walk around","亲自走动") : L("Stop walking","切回经营");
        _sceneModeLabel.color = directing ? BookInk : BookPaper;
        _sceneModeButton.GetComponent<Image>().color = directing ? BookPaper : Hex("#924C29");
        if (_sceneRig != null && _sceneFloorPanel.gameObject.activeSelf)
        {
            int mark = MarkedRoom;
            _floorMarkRow.gameObject.SetActive(mark > 0);
            if (mark > 0) _floorMark.text = (directing ? L("Marked room  ›  ","已标记房间  ›  ") : L("Walk to mark  ›  ","走到标记  ›  ")) + mark;
            int shift = mark > 0 ? 50 : 0;
            _sceneFloorPanel.offsetMin = new Vector2(10, -294 - HotelFloorPlan.Floors * 50 - shift);
            for (int i = 0; i < HotelFloorPlan.Floors; i++)
            {
                var b = _chooseStorey[i];
                SetAnchors((RectTransform)b.transform,Vector2.up,Vector2.one,
                    new Vector2(8,-104-i*50-shift),new Vector2(-8,-60-i*50-shift));
                var label = b.GetComponentInChildren<TextMeshProUGUI>();
                bool current = i == _sceneRig.ViewedFloor;
                bool accessible = FacilitySystem.FloorAccessible(i);
                label.text = (!directing && accessible ? L("Go to ", "走去 ") : "") + SceneFloorName(i)
                    + (!accessible ? L(" · View cost", " · 查看造价") : current ? L(" · Here", " · 当前") : "");
                b.GetComponent<Image>().color = current ? Teal : BookPaper;
                label.color = current ? BookPaper : BookInk;
            }
        }
    }
    private float RoomWorkProgress(int number)
    {
        var project = Sim.Renovations.JobFor(number);
        if (project != null) return project.Progress;
        var agent = _sceneDispatcher != null ? _sceneDispatcher.StaffAtRoom(number) : null;
        if (agent!=null && agent.State==StaffAgent.AgentState.Working) return agent.WorkProgress;
        return _sceneDispatcher!=null ? _sceneDispatcher.PendingServiceProgress(number) : 0f;
    }
    private void FitSceneActionCard()
    {
        float width=Mathf.Max(160,_roomDetail.rectTransform.rect.width);
        float detailHeight=Mathf.Clamp(_roomDetail.GetPreferredValues(_roomDetail.text,width,0).y+4,34,72);
        _roomCard.offsetMax=new Vector2(-8,88+121+detailHeight);
        SetAnchors(_roomDetail.rectTransform,Vector2.up,Vector2.one,new Vector2(16,-67-detailHeight),new Vector2(-14,-67));
    }
    private bool ConfigureServiceRoom(RoomRecord room)
    {
        if (!HasTurnoverJob(room.state)) return false;
        int number = room.number;
        bool priority = _sceneDispatcher != null && _sceneDispatcher.IsPriority(number);
        bool active = room.state == RoomSimState.Cleaning || _sceneDispatcher?.StaffAtRoom(number) != null;
        bool wantsOrder = priority || active || Sim.Postcard.invited && number == Sim.Postcard.targetRoom;
        string action = room.state == RoomSimState.AwaitingInspection
            ? L("Prioritize inspection", "优先安排验房") : L("Prioritize cleaning", "优先安排清洁");
        _roomHeadline.text = OpeningWindow(number, room.state);
        string status = DispatchHeadline(number, out _, out string detail);
        _roomDetail.text = status + "    ·    " + detail;
        if (Sim.RoomDesignScore(number) >= HotelSim.SignatureScore)
        {
            _roomTitle.text = number + "   ·   " + DesignLabel(number);
            _roomDetail.text += L("\nAfter inspection, sell one night.", "\n验房合格后，接待客人结一晚房费。");
        }
        if (wantsOrder)
            SetRoomButton(_roomPrimary, _roomPrimaryLabel, L("Live work order", "查看工单与优先级"),
                () => ShowServiceOrder(number), true, Teal);
        else
            SetRoomButton(_roomPrimary, _roomPrimaryLabel, action,
                () => PrioritizeRoomService(number), true, Teal);
        if (!Sim.HasRoomPreview(number) && CanTurn(room) && AvailableForManager(FindRoomEntity(number)))
            SetRoomButton(_roomSecondary, _roomSecondaryLabel, L("Personal turn · 1/day", "亲自整备 · 每天一次"),
                () => BeginTurn(number), true, Walnut);
        else
            SetRoomButton(_roomSecondary,_roomSecondaryLabel,StudioEntrance(number),()=>OpenRoomStudio(RoomSelection.Selected),true,Ink);
        return true;
    }
    private void PrioritizeRoomService(int number)
    {
        if(_sceneDispatcher==null)_sceneDispatcher=FindFirstObjectByType<TaskDispatcher>();
        var binder=FindRoomBinder(number);var room=binder!=null?binder.GetComponent<Room2DEntity>():null;
        if(room==null)foreach(var entity in FindObjectsByType<Room2DEntity>(FindObjectsInactive.Include,FindObjectsSortMode.None))if(entity.roomNumber==number){room=entity;break;}
        if(_sceneDispatcher==null)return;
        bool ok=_sceneDispatcher.PrioritizeRoom(room,out string message);ShowToast(message);
        if(ok){binder?.Pulse();FindFirstObjectByType<SaveCoordinator>()?.RequestProgressAutosave();}
        ForceAllRefresh();
    }
}
