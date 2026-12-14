using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Non-destructive room browsing. Keep the camera live, but keep time, staff,
// guest choices and world taps still. Only a deliberate bookmark is saved.
public sealed partial class WorldManagementHud
{
    private RectTransform _browseButton, _tourRoot, _tourHead, _tourFoot;
    private TextMeshProUGUI _tourNumber, _tourPlace, _tourView, _tourFilter, _tourPrev, _tourNext;
    private TextMeshProUGUI _browseLabel, _tourStatus, _tourHint, _tourMark, _floorMark;
    private RectTransform _floorMarkRow;
    private HotelLocator _tourLocator;
    private HotelSimSceneBridge _tourHost;
    private readonly List<int> _tourRooms = new List<int>();
    private int _tourIndex, _tourBucket;
    private CanvasGroup _normalHud;
    private bool _touring;
    internal static bool ViewingRooms => _instance != null && _instance._touring;

    private void AddBrowseButton()
    {
        CreateButton("BrowseRooms", _roomCard, out _browseButton, out var title,
            L("Room tour", "全屏看房"), BookInk, StartRoomTour);
        SetAnchors(_browseButton,Vector2.one,Vector2.one,new Vector2(-152,-45),new Vector2(-56,-5));
        _browseLabel = title;
        Stretch(title.rectTransform,2);
        FitLine(title,11,14);
        title.color = BookPaper;
    }

    private void SetBrowseButton(bool room)
    {
        bool show = room && !Walking && _sceneRig != null;
        _browseButton.gameObject.SetActive(show);
        if (show) _browseLabel.text = MarkedRoom == RoomSelection.Selected
            ? L("★ Tour","★ 全屏看房") : L("Room tour","全屏看房");
        float margin = show ? 160 : 60;
        SetAnchors(_roomTitle.rectTransform,Vector2.up,Vector2.one,new Vector2(16,-35),new Vector2(-margin,-7));
        SetAnchors(_roomHeadline.rectTransform,Vector2.up,Vector2.one,new Vector2(16,-63),new Vector2(-margin,-36));
    }

    private void BuildTour()
    {
        _normalHud = _safeRoot.gameObject.AddComponent<CanvasGroup>();
        _tourRoot = CreateRect("PausedRoomTour", _canvas.transform);
        SetAnchors(_tourRoot,_safeRoot.anchorMin,_safeRoot.anchorMax,Vector2.zero,Vector2.zero);
        _tourHead = CreatePanel("Route",_tourRoot,BookInk);
        SetAnchors(_tourHead,Vector2.up,Vector2.one,new Vector2(9,-72),new Vector2(-9,-8));
        var map = CreateRect("TourMap",_tourHead);
        SetAnchors(map,Vector2.zero,Vector2.up,new Vector2(4,5),new Vector2(95,-5));
        _tourLocator = map.gameObject.AddComponent<HotelLocator>();
        _tourLocator.raycastTarget = false;
        _tourNumber = BookLine(_tourHead,"TourNumber","",3,31,104,217,17,BookPaper,true);
        _tourPlace = BookLine(_tourHead,"TourPlace","",32,26,104,217,13,Hex("#FFDA8C"));
        void Tool(string name, int i, string label, System.Action action, out TextMeshProUGUI title)
        {
            CreateButton(name,_tourHead,out var box,out title,label,Teal,action);
            SetAnchors(box,Vector2.one,Vector2.one,new Vector2(-211+i*69,-55),new Vector2(-148+i*69,-9));
            FitLine(title,10,14);
        }
        Tool("TourFront",0,L("Desk","前台"),()=>EndRoomTour(true),out _);
        Tool("TourRotate",1,L("Rotate","旋转"),()=>_sceneRig?.RotateStep(90),out _);
        Tool("TourView",2,"",SwitchTourView,out _tourView);
        _tourFoot = CreatePanel("TourTools",_tourRoot,BookPaper);
        SetAnchors(_tourFoot,Vector2.zero,Vector2.right,new Vector2(9,10),new Vector2(-9,109));
        _tourStatus = BookLine(_tourFoot,"TourPause","",2,21,12,281,14,BookInk,true);
        _tourHint = BookLine(_tourFoot,"TourHint","",22,19,12,281,12,BookMuted);
        CreateButton("TourMark",_tourFoot,out var mark,out _tourMark,"",Hex("#E8DFC9"),ToggleRoomMark);
        SetAnchors(mark,Vector2.one,Vector2.one,new Vector2(-274,-40),new Vector2(-153,-3));
        FitLine(_tourMark,11,14);
        CreateButton("TourFilter",_tourFoot,out var filter,out _tourFilter,"",BookPaper,() =>
        {
            _tourBucket = _tourBucket == 0 ? Bucket(Sim,Sim.Rooms.At(RoomSelection.Selected)) : 0;
            ListTourRooms();
        });
        SetAnchors(filter,Vector2.one,Vector2.one,new Vector2(-148,-39),new Vector2(-8,-3));
        _tourFilter.color = Teal;
        FitLine(_tourFilter,11,14);

        void Nav(string id, int index, string label, System.Action action, out TextMeshProUGUI text)
        {
            CreateButton(id,_tourFoot,out var rect,out text,label,index==2 ? Teal : Hex("#E8DFC9"),action);
            SetAnchors(rect,new Vector2(index/3f,0),new Vector2((index+1)/3f,0),
                new Vector2(index==0 ? 8 : 3,8),new Vector2(index==2 ? -8 : -3,54));
            text.color = index==2 ? BookPaper : BookInk;
            FitLine(text,11,15);
        }
        Nav("TourPrevious",0,"",()=>TourStep(-1),out _tourPrev);
        Nav("TourNext",1,"",()=>TourStep(1),out _tourNext);
        Nav("TourExit",2,L("Back to room","返回房卡"),()=>EndRoomTour(false),out _);
    }

    private int MarkedRoom => Sim != null && Sim.Rooms.Contains(Sim.Journey.State.bookmarkRoom)
        ? Sim.Journey.State.bookmarkRoom : 0;

    private void ToggleRoomMark()
    {
        if (!_touring || Sim == null) return;
        int number = TourRoomAt(0);
        Sim.Journey.State.bookmarkRoom = MarkedRoom == number ? 0 : number;
        RefreshTourButtons();
        FindFirstObjectByType<SaveCoordinator>()?.RequestProgressAutosave();
    }

    private void VisitRoomMark()
    {
        int number = MarkedRoom;
        CloseScenePanels();
        if (number > 0) GoToRoomNumber(number);
    }

    private void StartRoomTour()
    {
        var host = HotelSimSceneBridge.Instance;
        if (_touring || host == null || host.IsSuspended || SceneCameraInputBlocked || _sceneRig == null
            || Walking || Sim == null || !Sim.Rooms.Contains(RoomSelection.Selected)) return;
        if (_tourRoot == null) BuildTour();
        CloseScenePanels();
        _tourHost = host;
        _tourHost.IsSuspended = true;
        _touring = true;
        _skipTargetMinute = -1;
        Time.timeScale = 0;
        _normalHud.alpha = 0;
        _normalHud.interactable = _normalHud.blocksRaycasts = false;
        _tourRoot.gameObject.SetActive(true);
        _tourBucket = 0;
        ListTourRooms();
        if (!_sceneRig.IsRoomFramed) _sceneRig.FocusRoom(RoomSelection.Selected);
        UpdateRoomTour();
    }

    private void ListTourRooms()
    {
        _tourRooms.Clear();
        for (int i=0; i<Sim.Rooms.Count; i++)
        {
            var r = Sim.Rooms.Peek(i);
            if (_tourBucket == 0 || Bucket(Sim,r) == _tourBucket) _tourRooms.Add(r.number);
        }
        _tourRooms.Sort();
        _tourIndex = _tourRooms.IndexOf(RoomSelection.Selected);
        if (_tourIndex >= 0) RefreshTourButtons();
    }

    private int TourRoomAt(int delta) => _tourRooms[(_tourIndex + delta + _tourRooms.Count) % _tourRooms.Count];

    private void RefreshTourButtons()
    {
        int n = TourRoomAt(0);
        int bucket = Bucket(Sim,Sim.Rooms.At(n));
        _tourNumber.text = n + "   ·   " + StateCaption(bucket);
        _tourFilter.text = _tourBucket == 0 ? L("Only ", "只看") + StateCaption(bucket)
            : L("All rooms  ·  ", "看全部  ·  ") + Sim.Rooms.Count;
        _tourStatus.text = L("Paused · ","暂停 · ") + (_tourBucket == 0 ? L("All","全部") : StateCaption(bucket))
            + "  " + (_tourIndex + 1) + "/" + _tourRooms.Count;
        int saved = MarkedRoom;
        _tourHint.text = saved > 0 ? L("Floors  ›  Saved ", "楼层  ›  已标记 ") + saved
            : L("Drag to pan · pinch to zoom","拖动平移 · 双指或滚轮缩放");
        _tourMark.text = saved == n ? L("Unmark ","取消标记 ") + n
            : saved > 0 ? L("Move mark to ","标记改到 ") + n : L("Mark room","标记这间");
        _tourMark.color = saved == n ? BookPaper : BookInk;
        _tourMark.GetComponentInParent<Button>().image.color = saved == n ? Teal : Hex("#E8DFC9");
        _tourFilter.color = _tourBucket == 0 ? Teal : BookPaper;
        _tourFilter.GetComponentInParent<Button>().image.color = _tourBucket == 0 ? BookPaper : BookInk;
        bool many = _tourRooms.Count > 1;
        _tourPrev.GetComponentInParent<Button>().interactable = many;
        _tourNext.GetComponentInParent<Button>().interactable = many;
        _tourPrev.text = many ? L("Prev  ", "上一间  ") + TourRoomAt(-1) : L("First","已是首间");
        _tourNext.text = many ? L("Next  ", "下一间  ") + TourRoomAt(1) : L("Last","已是末间");
    }

    private void TourStep(int delta)
    {
        if (!_touring || _tourRooms.Count <= 1) return;
        _tourIndex = (_tourIndex + delta + _tourRooms.Count) % _tourRooms.Count;
        int n = TourRoomAt(0);
        bool above = _sceneRig.IsAbove;
        float turn = _sceneRig.RoomTurn;
        RoomSelection.Clear();
        SelectRoom(n);
        if (above) _sceneRig.CycleCameraView();
        if (Mathf.Abs(turn) > .01f) _sceneRig.RotateStep(turn);
        RefreshTourButtons();
    }

    private void SwitchTourView()
    {
        if (!_touring) return;
        if (_sceneRig.IsRoomFramed && !_sceneRig.IsAbove) { _sceneRig.CycleCameraView(); return; }
        float turn = _sceneRig.RoomTurn;
        _sceneRig.FocusRoom(TourRoomAt(0));
        if (Mathf.Abs(turn) > .01f) _sceneRig.RotateStep(turn);
    }

    private void UpdateRoomTour()
    {
        if (_tourHost == null || _sceneRig == null || Sim == null || _tourHost.AwaitingMorningReport
            || _tourIndex < 0 || TourRoomAt(0) != RoomSelection.Selected) { EndRoomTour(false); return; }
        if (_tourRoot.anchorMin != _safeRoot.anchorMin || _tourRoot.anchorMax != _safeRoot.anchorMax)
            SetAnchors(_tourRoot,_safeRoot.anchorMin,_safeRoot.anchorMax,Vector2.zero,Vector2.zero);
        int floor = _sceneRig.ViewedFloor;
        var bounds = _tourRoot.rect;
        Vector2 min = _tourRoot.TransformPoint(bounds.min + new Vector2(0,115));
        Vector2 max = _tourRoot.TransformPoint(bounds.max - new Vector2(0,78));
        var visible = Rect.MinMaxRect(min.x,min.y,max.x,max.y);
        _sceneRig.SetSceneViewport(visible);
        _tourLocator.Track(_sceneRig,visible);
        _tourPlace.text = (floor+1) + "F   " + CurrentArea(floor);
        _tourView.text = !_sceneRig.IsRoomFramed ? L("Frame","看全房")
            : _sceneRig.IsAbove ? L("Angle","斜视") : L("Above","俯视");
    }

    private void EndRoomTour(bool desk)
    {
        if (!_touring) return;
        _touring = false;
        if (_tourHost != null) _tourHost.IsSuspended = false;
        _tourHost = null;
        if (_tourRoot != null) _tourRoot.gameObject.SetActive(false);
        if (_normalHud != null)
        {
            _normalHud.alpha = 1;
            _normalHud.interactable = _normalHud.blocksRaycasts = true;
        }
        Time.timeScale = _speed;
        if (desk) FocusReception();
        else if (_sceneRig != null && RoomSelection.Selected > 0 && !_sceneRig.IsRoomFramed)
            _sceneRig.FocusRoom(RoomSelection.Selected);
        ForceAllRefresh();
    }
}
