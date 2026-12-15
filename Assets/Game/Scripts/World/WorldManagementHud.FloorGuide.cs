using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class WorldManagementHud
{
    // Follow the rendered camera, not the destination of an animated pan.
    // The pins are deliberately transparent to pointer-down and drag events.
    private ManagerCameraRig _guideRig;
    private RectTransform _guideLayer;
    private readonly int[] _guideState = new int[100];
    private readonly GuidePin[] _floorPins = new GuidePin[50];
    private readonly GuidePin[] _legendPins = new GuidePin[3];
    private GuidePin _deskPin;
    private int _guideFloor = -1;
    private readonly int[] _floorCounts = new int[7];

    private sealed class GuidePin
    {
        public readonly RectTransform anchor;
        private readonly Image _paper;
        private readonly TextMeshProUGUI _title;
        private int _key = -1;
        public Rect hit;

        public GuidePin(string name, RectTransform parent)
        {
            anchor = CreatePanel(name, parent, RevivalInk);
            anchor.anchorMin = anchor.anchorMax = Vector2.zero;
            _paper = anchor.GetComponent<Image>();
            _paper.raycastTarget = false;
            AddOutline(anchor, new Color(.98f,.93f,.78f,.92f), .85f);
            _title = CreateText("Caption", anchor, 12, RevivalPaper, TextAlignmentOptions.Center, true);
            SetAnchors(_title.rectTransform, Vector2.zero, Vector2.one, new Vector2(1.8f,.3f), new Vector2(-1.8f,-.3f));
            FitLine(_title, 8.5f, 13);
        }

        public void Hide()
        {
            hit = default;
            if (anchor.gameObject.activeSelf) anchor.gameObject.SetActive(false);
        }

        public void Place(Rect rect, Vector2 origin, float scale)
        {
            hit = rect;
            if (!anchor.gameObject.activeSelf) anchor.gameObject.SetActive(true);
            anchor.sizeDelta = rect.size / scale;
            anchor.anchoredPosition = (rect.center - origin) / scale;
        }

        public void PlaceName(int id, string label, int floor)
        {
            int key = floor*32+id*2+(GameText.UseChinese ? 1 : 0);
            if (_key == key) return;
            _key = key;
            _paper.color = id == 4 || id == 5 ? Hex("#2B6251") : Hex("#443426");
            _title.color = RevivalPaper;
            _title.text = label + " ›";
        }

        public void Caption(int key, int bucket, int number, bool selected, bool detailed, int count = -1, bool marked = false, bool leaving = false)
        {
            key = key*8 + (GameText.UseChinese ? 1 : 0) + (marked ? 2 : 0) + (leaving ? 4 : 0);
            if (_key == key) return;
            _key = key;
            _paper.color = selected || marked ? Hex("#FFD37D") : BoardInk(bucket);
            _title.color = selected || marked || bucket == 5 ? RevivalInk : RevivalPaper;
            _title.text = number < 0 ? L("Reception  ›", "前台  ›")
                : count >= 0 ? StateCaption(bucket) + " " + count
                : number == 0 ? "" : (marked && detailed ? "★" : "") + number + (detailed ? "  " + RoomCaption(bucket, leaving) : "");
        }
    }

    private void RecordGuideRoom(int number, int state)
    {
        int floor = number/100, offset = number%100;
        if (floor < 2 || floor > 3 || offset < 1 || offset > 50) return;
        _guideState[(floor-2)*50 + offset-1] = state;
    }

    private void UnbindFloorGuide()
    {
        if (_guideRig != null) _guideRig.ViewComposed -= RefreshFloorGuide;
        SetWalkDoor(null);
        EndVisitLabels();
        _guideRig = null;
        if (_guideLayer != null) _guideLayer.gameObject.SetActive(false);
    }

    internal static bool TryVisitPin(Vector2 screen, int floor)
    {
        var hud = ActiveInstance;
        if (hud == null || hud._guideFloor != floor || hud._guideLayer == null ||
            !hud._guideLayer.gameObject.activeInHierarchy || SceneCameraInputBlocked) return false;
        if (floor == 0 || CourtyardAmenities.OnFloor(floor))
        {
            if (floor == 0 && hud._deskPin != null && hud._deskPin.hit.Contains(screen)) return GoToReception();
            for (int i = 0; i < hud._salons.Length; ++i)
                if (hud._salons[i] != null && hud._salons[i].hit.Contains(screen)) return hud.VisitSalon(i);
            return false;
        }
        for (int i = 0; i < hud._floorPins.Length; ++i)
        {
            var pin = hud._floorPins[i];
            if (pin == null || !pin.hit.Contains(screen)) continue;
            hud.GoToRoomNumber((floor+1)*100+i+1);
            return true;
        }
        return false;
    }

    private void RefreshFloorGuide(Camera cam, Rect visible)
    {
        bool clear = _sceneTimeControls != null && _sceneTimeControls.gameObject.activeInHierarchy
            && !SceneCameraInputBlocked && _hudMode == WorldHudMode.Operations && Sim != null;
        if (clear) RefreshLocator(visible);
        RefreshWalker(cam, clear, visible);
        int floor = _guideRig.ViewedFloor;
        bool lobby = floor == 0;
        bool landmarks = lobby || CourtyardAmenities.OnFloor(floor);
        bool atDoor = !landmarks && !_guideRig.IsFloorOverview && cam.orthographicSize < 10;
        UpdateVisitLabels(cam, visible, clear);
        bool show = clear && !_guideRig.ShowingGuestView && (landmarks || floor == 1 || floor == 2) && !_guideRig.IsRoomFramed
            && (atDoor || _guideRig.IsFloorOverview || cam.orthographicSize >= (landmarks ? 18 : 10))
            && (atDoor || _sceneInput == null || _sceneInput.IsDirectorMode);
        if (!show)
        {
            if (_guideLayer != null && _guideLayer.gameObject.activeSelf) _guideLayer.gameObject.SetActive(false);
            return;
        }

        if (_guideLayer == null)
        {
            _guideLayer = CreateRect("FloorGuide", _safeRoot);
            Stretch(_guideLayer);
            _guideLayer.SetAsFirstSibling();
        }
        if (!_guideLayer.gameObject.activeSelf) _guideLayer.gameObject.SetActive(true);
        _guideFloor = floor;
        float scale = _canvas.scaleFactor;
        Vector2 origin = _safeRoot.TransformPoint(_safeRoot.rect.min);
        float roomWidth = 2.5f * cam.pixelHeight / (scale * cam.orthographicSize);
        float spacing = roomWidth * Mathf.Abs(cam.transform.forward.y);
        bool detailed = spacing >= 83;
        bool dots = spacing < 21;
        bool map = _guideRig.IsFloorOverview;
        int first = (floor+1)*100+1;
        int previous = RoomSelection.Selected > 0 ? RoomSelection.Selected : _guideRig.PreviousRoom;
        if (Walking && _walker != null)
            previous = _walkDoor != null && _walkDoor.Room != null ? _walkDoor.Room.roomNumber
                : _walker.HasWalk ? _walker.WalkRoom : 0;
        System.Array.Clear(_floorCounts, 0, _floorCounts.Length);

        Rect Box(Vector3 world, float width, float height)
        {
            var size = new Vector2(width, height)*scale;
            return new Rect((Vector2)cam.WorldToScreenPoint(world) - size*.5f, size);
        }
        bool inspection = _inspectedWorker != null && _inspectedWorker.CurrentFloor == floor && detailed && !map;
        float ppm = cam.pixelHeight / (2f * cam.orthographicSize);
        Rect worker = inspection ? Box(_inspectedWorker.transform.position + Vector3.up*1.45f,
            1.35f*ppm/scale, 1.9f*ppm/scale) : default;
        bool OnScreen(Rect rect) => visible.Contains(rect.min) && visible.Contains(rect.max)
            && (!inspection || !worker.Overlaps(rect));

        if (lobby)
        {
            var box = Box(new Vector3(0, FloorMath.BaseYFor(0), 3.4f), GameText.UseChinese ? 57 : 90, 26);
            if (OnScreen(box))
            {
                _deskPin ??= new GuidePin("FindReception", _guideLayer);
                _deskPin.Caption(1, 0, -1, true, false);
                _deskPin.Place(box, origin, scale);
            }
            else _deskPin?.Hide();
        }
        else _deskPin?.Hide();
        DrawSalons(cam,landmarks,visible,origin,scale);

        for (int i = 0; i < _floorPins.Length; ++i)
        {
            int n = first+i;
            int bucket = landmarks || !HotelFloorPlan.HasRoom(n) ? 0 : _guideState[(floor-1)*50+i];
            bool selected = n == previous;
            _floorCounts[bucket]++;
            // Keep abandoned wings visible as architecture. At closer scales the
            // vacant plot numbers become useful for planning the next repair.
            if (bucket == 0 || (inspection && n == _inspectedWorker.AssignedRoomNumber) || (bucket == 5 && !selected && !HotelFloorPlan.Compact && (map || spacing < 54)))
            {
                _floorPins[i]?.Hide();
                continue;
            }

            bool dot = dots && !selected;
            float width = dot ? 8 : detailed ? 75 : Mathf.Clamp(spacing - 2, 21, 35);
            float height = dot ? 8 : detailed ? 23 : Mathf.Clamp(spacing * .58f, 14, 20);
            var pose = HotelFloorPlan.Room(n);
            // Project the actual doorway, including rotated end rooms. Keep
            // the view of the bed clear at any pitch and keep drags in world space.
            var target = atDoor ? pose.Door + .31f * pose.Outward + Vector3.up * .71f : pose.Centre;
            if (atDoor && detailed)
            {
                width = Mathf.Min(spacing - 5, GameText.UseChinese ? 88 : 100);
                height = 29;
            }
            var box = Box(target, width, height);
            if (_walkBounds.width > 0 && box.Overlaps(_walkBounds))
            {
                // Keep the actor, the arrival marker and both facing doors distinct.
                if (box.center.y >= _walkBounds.center.y) box.y = _walkBounds.yMax;
                else box.y = _walkBounds.yMin - box.height;
            }
            if (!OnScreen(box))
            {
                _floorPins[i]?.Hide();
                continue;
            }
            var pin = _floorPins[i] ??= new GuidePin("FloorRoom_" + (i+1), _guideLayer);
            pin.Caption(n*100 + bucket*10 + (selected ? 4 : 0) + (detailed ? 2 : 0) + (dot ? 1 : 0),
                bucket, dot ? 0 : n, selected, detailed, marked: n == MarkedRoom,
                leaving: detailed && bucket == 2 && Sim != null && !Sim.HasActiveStay(n));
            pin.Place(box, origin, scale);
        }

        // Use the empty central hall for the floor breakdown. Show only states
        // which exist here and avoid covering rooms during a 90-degree turn.
        int used = 0;
        if (map && !lobby && !HotelFloorPlan.Compact && spacing >= 21)
        {
            Vector2 middle = cam.WorldToScreenPoint(new Vector3(0, FloorMath.BaseYFor(floor), 0));
            int count = 0;
            for (int b = 1; b <= 6; ++b) if (_floorCounts[b] > 0) count++;
            float step = GameText.UseChinese ? 73 : 83;
            if (spacing < 26 || !GameText.UseChinese) count = Mathf.Min(count, 2);
            count = Mathf.Min(count, 3);
            for (int b = 1; b <= 6 && used < count; ++b)
            {
                int total = _floorCounts[b];
                if (total == 0) continue;
                Vector2 c = middle + Vector2.right*((used-(count-1)*.5f)*step*scale);
                Vector2 size = new Vector2(step-5,23)*scale;
                var box = new Rect(c-size*.5f, size);
                if (!OnScreen(box)) continue;
                var pin = _legendPins[used] ??= new GuidePin("FloorLegend_" + used, _guideLayer);
                pin.Caption(b*100 + total, b, 0, false, false, total);
                pin.Place(box, origin, scale);
                ++used;
            }
        }
        for (; used < _legendPins.Length; ++used) _legendPins[used]?.Hide();
    }
}
