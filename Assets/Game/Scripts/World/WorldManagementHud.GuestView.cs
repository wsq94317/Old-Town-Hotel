using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class WorldManagementHud
{
    private RectTransform _visitLabels;
    private readonly RectTransform[] _visitTags = new RectTransform[2];
    private readonly Vector3[] _visitTargets = new Vector3[2];
    private CanvasGroup _visitFade;
    private int _visitNumber, _deliveryDay;
    private float _visitUntil;

    private void VisitGuest(KeyOffer offer, int number, bool match)
    {
        if (!_ledgerOpen || _keyOffer != offer || _chosenKey != number) return;
        CloseLedger();
        VisitLetterRoom(number);
        if (_sceneRig == null || !match || RoomSelection.Selected != number) return;
        var pose = HotelFloorPlan.Room(number);
        if (offer.request == KeyRequest.Style)
        {
            var view = FindRoomBinder(number)?.GetComponent<RoomDecorationView>();
            if (view == null) return;
            var wish = SignatureRequest.For(offer.segment);
            var first = view.FindPiece(wish.first);
            var second = view.FindPiece(wish.second);
            if (first == null || second == null) return;
            FrameDecor(number, first, second, pose);
            BeginVisitLabels(number);
            AddVisitTag(0, wish.first, first);
            AddVisitTag(1, wish.second, second);
        }
        else if (offer.choices.Count > 1 &&
            (offer.request == KeyRequest.Garden || offer.request == KeyRequest.Street))
        {
            bool garden = offer.request == KeyRequest.Garden;
            bool endRoom = pose.Wing == 4;
            Vector3 centre = pose.Centre + pose.Outward * (garden && !endRoom ? 4.35f : 3.25f) + Vector3.up * .42f;
            var size = new Vector3(8.25f, 2.2f, 7.2f);
            if (endRoom) size = new Vector3(size.z, size.y, size.x);
            _sceneRig.ShowGuestView(number, centre, size, HotelCameraFraming.RoomYaw(number) - 5, 50);
            BeginVisitLabels(number);
            AddVisitTag(0, number + (garden ? L(" · Garden", " · 庭院景") : L(" · Street", " · 老街景")),
                pose.Centre + pose.Outward * 2.46f + Vector3.up * 1.8f);
        }
    }

    private static Bounds VisitBounds(Transform item)
    {
        var parts = item.GetComponentsInChildren<Renderer>();
        if (parts.Length == 0) return new Bounds(item.position,Vector3.one);
        var bounds = parts[0].bounds;
        for (int i = 1; i < parts.Length; ++i) bounds.Encapsulate(parts[i].bounds);
        return bounds;
    }

    private void FrameDecor(int number, Transform a, Transform b, HotelFloorPlan.RoomPose pose)
    {
        bool wallA = a.TryGetComponent(out RoomWallDecoration _);
        bool wallB = b.TryGetComponent(out RoomWallDecoration _);
        Vector3 direction = (wallA ? a.forward : Vector3.zero) + (wallB ? b.forward : Vector3.zero);
        if (!wallA && !wallB)
        {
            // See the front of shelving and a little of the wall behind it.
            direction = pose.Outward + b.forward * .6f;
        }
        if (direction.sqrMagnitude < .1f) direction = pose.Outward;
        direction.Normalize();
        float yaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
        var bounds = VisitBounds(a);
        bounds.Encapsulate(VisitBounds(b));
        bool pairOnWall = wallA && wallB && Vector3.Dot(a.forward,b.forward) > .95f;
        var centre = bounds.center - direction * .25f - Vector3.up * .23f;
        var across = new Vector3(Mathf.Abs(direction.z),0,Mathf.Abs(direction.x));
        var size = pairOnWall ? Vector3.one * 1.6f + across * 3.1f : new Vector3(3.4f,1,3.4f);
        size = Vector3.Max(size, bounds.size + new Vector3(.95f,1.1f,.95f));
        size.y = Mathf.Max(pairOnWall ? 2.7f : 2.2f, size.y);
        _sceneRig.ShowGuestView(number,centre,size,yaw - (pairOnWall ? 2f : 8f), pairOnWall ? 32 : 50);
    }

    // A guest may put a service tray away while we are looking at it.
    // Release just that shot, even if its transient price tag already faded.
    private void RefreshDeliveryFocus()
    {
        if (_deliveryDay == 0) return;
        if (_sceneRig != null && _sceneRig.ShowingGuestView && RoomSelection.Selected == _visitNumber &&
            _sceneRig.ViewedFloor == _visitNumber / 100 - 1 && Sim != null)
        {
            if (_deliveryDay == Sim.Clock.CurrentDay && Sim.TodaysVisit.room == _visitNumber &&
                Sim.HasActiveStay(_visitNumber)) return;
            _sceneRig.FocusRoom(_visitNumber);
        }
        _deliveryDay = 0;
    }

    private void BeginVisitLabels(int number, int deliveryDay = 0)
    {
        EndVisitLabels();
        _visitLabels = CreateRect("GuestVisitLabels",_safeRoot);
        Stretch(_visitLabels,0);
        _visitLabels.SetAsFirstSibling();
        _visitFade = _visitLabels.gameObject.AddComponent<CanvasGroup>();
        _visitFade.interactable = _visitFade.blocksRaycasts = false;
        _visitNumber = number;
        _deliveryDay = deliveryDay;
        _visitUntil = Time.unscaledTime + 5f;
    }

    private void AddVisitTag(int index, int kind, Transform item)
    {
        var spec = RoomDecorCatalog.Get(kind);
        var bounds = VisitBounds(item);
        AddVisitTag(index, L(spec.en,spec.cn), bounds.center + Vector3.up * bounds.extents.y);
    }

    private void AddVisitTag(int index, string text, Vector3 point)
    {
        var tag = _visitTags[index] = CreatePanel("GuestDetail"+index,_visitLabels,Hex("#1E5142"));
        tag.anchorMin = tag.anchorMax = Vector2.zero;
        tag.sizeDelta = new Vector2(GameText.UseChinese ? 92 : 118, 27);
        AddOutline(tag, Hex("#F5D595"), 1);
        var caption = CreateText("Detail",tag,14,RevivalPaper,TextAlignmentOptions.Center,true);
        caption.text = text;
        Stretch(caption.rectTransform,2);
        FitLine(caption,10,14);
        var stem = CreatePanel("Mark",tag,Hex("#FFDC88"));
        SetAnchors(stem,new Vector2(.5f,0),new Vector2(.5f,0),new Vector2(-1,-12),new Vector2(1,0));
        _visitTargets[index] = point;
    }

    private void UpdateVisitLabels(Camera cam, Rect visible, bool clear)
    {
        if (_visitLabels == null) return;
        float left = _visitUntil - Time.unscaledTime;
        if (!clear || left <= 0 || !_guideRig.ShowingGuestView || _visitNumber != RoomSelection.Selected)
        {
            EndVisitLabels();
            return;
        }
        _visitFade.alpha = Mathf.Clamp01(left * 2.5f);
        float scale = _canvas.scaleFactor;
        Vector2 origin = _safeRoot.TransformPoint(_safeRoot.rect.min);
        Vector2 previous = default;
        for (int i = 0; i < _visitTags.Length; i++)
        {
            var tag = _visitTags[i];
            if (tag == null) continue;
            Vector2 anchor = cam.WorldToScreenPoint(_visitTargets[i]);
            var half = tag.sizeDelta * (.5f * scale);
            float low = visible.yMin + half.y + 16 * scale, high = visible.yMax - half.y - 5 * scale;
            Vector2 p = new Vector2(Mathf.Clamp(anchor.x, visible.xMin + half.x + 4*scale, visible.xMax - half.x - 4*scale),
                Mathf.Clamp(anchor.y + half.y + 16*scale, low, high));
            if (i > 0 && Mathf.Abs(previous.x - p.x) < 2 * half.x + 6*scale &&
                Mathf.Abs(previous.y - p.y) < 2 * half.y + 5*scale)
            {
                // For two nearby pieces, spread their tags on the same baseline.
                float span = half.x + 5 * scale;
                float centre = Mathf.Clamp((p.x + previous.x) / 2, visible.xMin + 2*span, visible.xMax - 2*span);
                float sign = p.x >= previous.x ? 1 : -1;
                previous.x = centre - span * sign;
                p.x = centre + span * sign;
                _visitTags[0].anchoredPosition = (previous - origin) / scale;
            }
            tag.anchoredPosition = (p - origin) / scale;
            previous = p;
        }
    }

    private void EndVisitLabels()
    {
        if (_visitLabels == null) return;
        _visitLabels.gameObject.SetActive(false);
        Destroy(_visitLabels.gameObject);
        _visitLabels = null;
        _visitTags[0] = _visitTags[1] = null;
    }
}
