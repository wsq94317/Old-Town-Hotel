using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class WorldManagementHud
{
    private RectTransform _showLink, _programPage, _programBar, _programBill;
    private TextMeshProUGUI _showCaption, _showTitle, _showGuests, _showMath, _showAdvice, _showActionText, _showRecord;
    private readonly Button[] _venues = new Button[2], _ticketOptions = new Button[2];
    private readonly Image[] _placeCards = new Image[8];
    private readonly List<GameObject> _coveredForShow = new List<GameObject>();
    private Button _showAction;
    private HouseVenue _previewVenue;
    private HouseEventQuote _offer;
    private bool _premiumTicket, _holdReaders;
    private readonly Button[] _readerDate = new Button[2];
    private HotelPresentationState _viewBeforeShow;
    private bool _wasFramed, _wasAbove;
    private Transform _eventArt, _eventCast;
    private int _placedVenue, _placedAudience, _placedLive;
    private int _seenEventDay = -1, _seenEventTickets;

    private static string VenueName(HouseVenue venue) => venue == HouseVenue.GardenTea
        ? L("Garden tea", "东庭茶会") : L("Piano salon", "钢琴沙龙");

    private static string MarginText(int amount) => (amount < 0 ? "−$" : "+$") + Mathf.Abs(amount);
    private static string EventTime(int minute) => (minute / 60).ToString("00") + ":" + (minute % 60).ToString("00");

    private void BuildEventLink()
    {
        CreateButton("HouseEvent", _sceneTimeControls, out _showLink, out _showCaption, "", Hex("#935721"), OpenHouseProgram);
        FitLine(_showCaption, 9, 13);
        Stretch(_showCaption.rectTransform, 2);
    }

    private void PlaceEventLink(bool visible, float left)
    {
        if (_showLink == null) return;
        visible &= left < -205 && Sim != null;
        if (_showLink.gameObject.activeSelf != visible) _showLink.gameObject.SetActive(visible);
        if (!visible) return;
        if (!Mathf.Approximately(_showLink.offsetMin.x, left + 114))
            SetAnchors(_showLink, Vector2.zero, Vector2.up, new Vector2(left + 114, 0), new Vector2(-8, 0));
    }

    private void RefreshEventLink()
    {
        var show = Sim.HouseEvent;
        bool booked = Sim.HasEventToday;
        _showCaption.text = !booked ? Sim.CanHostEvent ? Sim.PendingFeature>0
            ? L("Readers waiting  >", "博主推荐待开场  >") : L("Host an event  >", "举办活动  >")
            : L("Tomorrow's event", "明日再开场")
            : Sim.EventIsLive
                ? VenueName(show.venue) + "  " + show.tickets + "/" + show.seats + "  " + MarginText(show.Margin)
                : L("Event P&L  ", "活动结算  ") + MarginText(show.Margin);
        if (booked && _seenEventDay == show.day && _seenEventTickets < show.tickets)
        {
            bool full = show.tickets == show.seats;
            ShowToast(show.EarnedThisShow && show.lifetimeTickets - show.tickets + _seenEventTickets < HouseEventState.RegularTarget
                ? L("Local favourite! A regular will buy a ticket at every future event.", "街坊送来金花章！下场起，每场都有一位常客买票。")
                : VenueName(show.venue) + (full ? L(" sold out   ", " 满座了    ") : L(" +seats   ", " 新客到场    "))
                + show.tickets + "/" + show.seats + L("   Net ", "    净额 ") + MarginText(show.Margin));
            HotelRewardEffects.Play(_safeRoot, new Vector2(.51f,.56f), new Vector2(.21f,.93f), full ? 12 : 5, full);
        }
        _seenEventDay = booked ? show.day : -1;
        _seenEventTickets = booked ? show.tickets : 0;
    }

    private void OpenHouseProgram()
    {
        if (_sceneRig == null || Sim == null || _ledgerOpen) return;
        if (!Sim.HasEventToday && !Sim.CanHostEvent)
        {
            ShowToast(L("Last start at 21:00. Come back tomorrow.", "最晚 21:00 开场，明天再来。"));
            return;
        }
        if (!BeginLedger()) return;
        _viewBeforeShow = new HotelPresentationState { viewControlMode = _sceneRig.IsFollowingTarget ? 1 : 0 };
        _sceneRig.CaptureView(_viewBeforeShow);
        _sceneRig.ViewBeforePreview = _viewBeforeShow;
        _wasFramed = _sceneRig.IsRoomFramed;
        _wasAbove = _sceneRig.Pitch > 75;
        _ledgerPaper.gameObject.SetActive(false);
        _ledgerShade.GetComponent<Image>().color = Color.clear;
        _coveredForShow.Clear();
        foreach (Transform child in _safeRoot)
        {
            if (child == _ledgerShade || !child.gameObject.activeSelf) continue;
            _coveredForShow.Add(child.gameObject);
            child.gameObject.SetActive(false);
        }
        _programPage = CreateRect("EventPlanner", _ledgerShade);
        Stretch(_programPage);
        _programBar = CreatePanel("Program", _programPage, RevivalPaper);
        _programBill = CreatePanel("TicketBook", _programPage, RevivalPaper);
        _showTitle = LedgerLine(_programBar, "EventTitle", "", 20, RevivalInk, 14, 5, 380, 45);
        CreateButton("LeaveVenue", _programBar, out var x, out var empty, "", Walnut, CloseLedger);
        LedgerBox(x, 410, 7, 43, 42);
        empty.gameObject.SetActive(false);
        AddCloseGlyph(x);
        for (int i = 0; i < 2; i++)
        {
            int choice = i;
            _venues[i] = CreateButton("Venue" + (i + 1), _programBar, out var tab, out var caption, "", Teal,
                () => { if (Sim.HasEventToday) return; _previewVenue = (HouseVenue)(choice + 1); RenderProgram(true); });
            LedgerBox(tab, 11 + i * 222, 55, 217, 44);
            FitLine(caption, 10, 15);
            _ticketOptions[i] = CreateButton("Ticket" + i, _programBill, out var price, out var rate, "", Teal,
                () => { if (Sim.HasEventToday) return; _premiumTicket = choice == 1; RenderProgram(false); });
            LedgerBox(price, 11 + i * 222, 10, 217, 48);
            FitLine(rate, 10, 15);
        }

        for (int i=0; i<2; i++)
        {
            bool tomorrow=i==1;
            _readerDate[i]=CreateButton(tomorrow ? "ReadersNext" : "ReadersNow",_programBar,
                out var day,out var words,"",Teal,() =>
            {
                if (!Sim.CanReserveReaders || _programPage==null) return;
                _holdReaders=tomorrow;
                PickBestNow();
                RenderProgram(true);
            });
            LedgerBox(day,11+222*i,106,217,46);
            FitLine(words,10,15);
        }
        _showGuests = LedgerLine(_programBill, "Buyers", "", 16, RevivalInk, 15, 61, 432, 31);
        for (int i = 0; i < 8; i++)
        {
            var seat = CreatePanel("Seat" + i, _programBill, Teal);
            LedgerBox(seat, 16 + 54 * i, 94, 50, 9);
            _placeCards[i] = seat.GetComponent<Image>();
        }
        _showMath = LedgerLine(_programBill, "EventLedger", "", 17, Teal, 15, 107, 434, 31);
        _showAdvice = LedgerLine(_programBill, "ServiceMix", "", 13, Slate, 15, 137, 434, 24, false);
        _showRecord = LedgerLine(_programBill, "EventArchive", "", 13, RevivalInk, 15, 163, 434, 22);
        _showAction = CreateButton("OpenEvent", _programBill, out var action, out _showActionText, "", Teal, AcceptProgram);
        LedgerBox(action, 12, 194, 438, 51);
        FitLine(_showActionText, 11, 17);
        _previewVenue = Sim.HasEventToday ? Sim.HouseEvent.venue : Sim.PopularVenue;
        _premiumTicket = Sim.HasEventToday && Sim.HouseEvent.premium;
        _holdReaders=false;
        if (!Sim.HasEventToday && Sim.PendingFeature>0) PickBestNow();
        RenderProgram(true);
    }

    private void PickBestNow()
    {
        var choice=Sim.BestProgram(!_holdReaders);
        if (choice.venue==HouseVenue.None) return;
        _previewVenue=choice.venue;
        _premiumTicket=choice.premium;
    }

    private void LayoutProgram()
    {
        var area = _programPage.rect;
        float scale = Mathf.Min(area.width / 476f, area.height / 760f);
        _programBar.anchorMin = _programBar.anchorMax = new Vector2(.5f,1);
        _programBar.pivot = new Vector2(.5f,1);
        _programBill.anchorMin = _programBill.anchorMax = new Vector2(.5f,0);
        _programBill.pivot = new Vector2(.5f,0);
        _programBar.sizeDelta = new Vector2(462,Sim.CanReserveReaders ? 164 : 110);
        _programBill.sizeDelta = new Vector2(462,256);
        _programBar.localScale = _programBill.localScale = Vector3.one * scale;
        _programBar.anchoredPosition = Vector2.down * 7;
        _programBill.anchoredPosition = Vector2.up * 7;
        Vector3 min = _programPage.TransformPoint(area.min);
        Vector3 max = _programPage.TransformPoint(area.max);
        var pixels = Rect.MinMaxRect(min.x, _programBill.TransformPoint(_programBill.rect.max).y,
            max.x, _programBar.TransformPoint(_programBar.rect.min).y);
        _sceneRig.SetSceneViewport(pixels);
        // Only the last pair use the side sofas. Include them even on the
        // narrowest screen and keep the shot stable as referrals arrive.
        int seats = Sim.HasEventToday ? Sim.HouseEvent.seats : Sim.EventCapacity;
        float width = _previewVenue == HouseVenue.GardenTea ? 10.5f : seats > 6 ? 17.6f : 14.1f;
        if (HotelFloorPlan.Compact) width = _previewVenue == HouseVenue.GardenTea ? 6.83f : 7.57f;
        if (pixels.width > 1 && pixels.height > 1)
            _sceneRig.SetZoom(.5f * width * _canvas.pixelRect.height / Mathf.Min(pixels.width, pixels.height));
    }

    private void RenderProgram(bool reframe)
    {
        bool open = Sim.HasEventToday;
        var show = Sim.HouseEvent;
        bool tea = _previewVenue == HouseVenue.GardenTea;
        if (reframe)
        {
            var focus = tea ? new Vector3(25.9f, .84f, 1.34f) : new Vector3(0f, .92f, 16.3f);
            if (HotelFloorPlan.Compact)
                focus = (tea ? HotelLobbyPlan.InnTea : HotelLobbyPlan.InnPiano) + new Vector3(0, .83f, -.33f);
            _sceneRig.FocusOnPoint(focus, true);
            _sceneRig.OrbitBy((tea ? 12 : -12) - _sceneRig.Yaw, (tea ? 38 : 42) - _sceneRig.Pitch);
        }
        LayoutProgram();
        for (int i=0; i<2; ++i)
        {
            _readerDate[i].gameObject.SetActive(Sim.CanReserveReaders);
            if (Sim.CanReserveReaders) EventChoice(_readerDate[i],_holdReaders==(i==1),
                i==0 ? L("Invite readers today","今天请读者来") : L("Save for tomorrow","推荐留到明天"),true);
        }
        _offer = Sim.QuoteEvent(_previewVenue, _premiumTicket,_holdReaders);
        int tickets = open ? show.tickets : _offer.tickets;
        int seats = open ? show.seats : _offer.seats;
        int gross = open ? show.Gross : _offer.Gross;
        int fee = open ? show.fee : _offer.fee;
        int net = gross - fee;
        int locals = open ? show.localBuyers : _offer.locals;
        int readers = open ? show.readers : _offer.readers;
        bool featured = (open ? show.usedFeatureDay : _offer.featureDay) > 0;
        _showTitle.text = open ? VenueName(show.venue) + (Sim.EventIsLive ? L("    /   Live", "    /    正在举办") : L("   /   Closed", "    /    已散场"))
            : L("Today's event    /    1 hour", "今日活动    /    每天一场 · 60 分钟");
        for (int i = 0; i < 2; i++)
        {
            var venue = (HouseVenue)(i+1);
            var v = _venues[i];
            var p = _ticketOptions[i];
            string name = VenueName(venue) + (venue == Sim.PopularVenue ? L("    Popular", "    今日热门") : "");
            EventChoice(v, _previewVenue == venue, name, !open);
            var quote = Sim.QuoteEvent(_previewVenue, i == 1,_holdReaders);
            string ticket = (i == 0 ? L("Standard $", "普通票 $") : L("Premium $", "贵宾票 $")) + quote.price
                + L("   ·   ", "   ·   ") + quote.tickets + L(quote.tickets==1 ? " buyer" : " buyers", " 人购票");
            if (open)
            {
                name = i == 0 ? EventTime(show.start) + "  –  " + EventTime(show.Finish)
                    : show.tickets == show.seats ? L("Sold out", "全场满座") : L("Sold ", "已售 ") + show.tickets + " / " + show.seats;
                EventChoice(v, true, name, false);
                ticket = i == 0 ? (show.premium ? L("Premium $", "贵宾票 $") : L("Standard $", "普通票 $")) + show.price
                    : L("Career tickets  ", "累计售票  ") + show.lifetimeTickets;
            }
            EventChoice(p, open || _premiumTicket == (i == 1), ticket, !open);
        }
        bool regular = open ? show.regularTicket : _offer.regularTicket;
        bool earned = open && show.EarnedThisShow;
        bool canEarn = !open && show.WillEarnRegulars(_offer);
        _showGuests.text = tickets + " / " + seats + L(" seats    ·    Walk-ins ", " 席    ·    街坊 ") + locals
            + L("   Referrals ", "   住客推荐 ") + (tickets - locals - readers)
            + (featured ? L("   Readers ", "   读者 ") + readers : "")
            + L("   Break-even ", "   保本 ") + (fee + _offer.price - 1) / _offer.price + L("", " 人");
        for (int i = 0; i < _placeCards.Length; i++)
        {
            _placeCards[i].gameObject.SetActive(i < seats);
            _placeCards[i].color = i >= tickets ? Hex("#E3D7C0") : regular && i == 0 ? Hex("#D9A628") : i < locals ? Teal
                : i < locals+readers ? Hex("#715189") : Hex("#BC7A24");
            if (i < seats) LedgerBox(_placeCards[i].rectTransform, 16 + (430f / seats) * i, 94, 430f / seats - 4, 9);
        }
        _showMath.text = L("Tickets $", "票款 $") + gross + L("    −    Cost $", "    −    成本 $") + fee
            + L("    /    Net ", "    /    本场净额 ") + MarginText(net);
        _showMath.color = net >= 0 ? Teal : Hex("#933924");
        _showAdvice.text = !open ? tea ? L("Business and budget guests refer friends. New arrivals can fill open seats.",
            "商务客、预算客推荐茶会。开场后 60 分钟内可继续售票。")
            : L("VIP and party guests refer music fans. Referrals sell for 60 minutes.",
            "贵宾、派对客推荐音乐会。贵宾票更依赖贵宾和好评。")
            : L("Proceeds at close. Total sell-outs  ", "打烊结算净额    ·    累计满座 ") + show.soldOutCount
            + (Sim.NextSeatTarget > 0 ? L("   ·   Reopen ", " 场    ·    再复原 ") + Mathf.Max(0,Sim.NextSeatTarget-Sim.Journey.State.restored.Count)
                + L(" for +1 seat", " 间，下场多 1 席") : L("   ·   Maximum seats", " 场    ·    席位已满级"));
        if (featured)
        {
            int readerSales=readers*(open?show.price:_offer.price);
            _showAdvice.text = L("Reader tickets ", "读者票款 ") + BookAmount(readerSales)
                + L("  −  $50 already paid   =   ","   −   已付招待费 $50   =   ") + BookSigned(readerSales-HotelSim.FeatureCost);
            _showAdvice.color = readerSales < HotelSim.FeatureCost ? Hex("#993C25") : Teal;
        }
        else
        {
            _showAdvice.color=Slate;
            if (_offer.reserveReaders || open && Sim.PendingFeature>0)
                _showAdvice.text=L("Readers saved for tomorrow. No extra cost today.",
                    "推荐已留给明天的活动。今天照常售票，不再扣费。");
        }
        _showRecord.color = show.HasRegulars || canEarn ? Hex("#81470E") : RevivalInk;
        _showRecord.text = earned ? L("Gold rosettes earned! One regular at every future show.", "获赠金花章！从下一场起，每场都有一位常客购票")
            : regular ? L("Gold seat    /    One regular in walk-ins    $", "金色席位    /    街坊中含 1 位常客    票款 $")
                + (open ? show.price : _offer.price)
            : canEarn ? L("Open to earn a regular for every future show", "本场达标    /    开场即可获得每场买票的常客")
            : show.HasRegulars ? L("Local favourite    /    One regular from the next show", "金花章    /    下场起每场一位常客")
            : L("Earn a regular    /    Venues ", "解锁常客    /    场地 ") + ((show.venuesPlayed&1) + ((show.venuesPlayed>>1)&1))
                + L(" / 2     Tickets ", " / 2    累计售票 ") + Mathf.Min(HouseEventState.RegularTarget, show.lifetimeTickets)
                + " / " + HouseEventState.RegularTarget;
        _showAction.interactable = open || (tickets > 0 && Sim.Cash >= -net);
        _showActionText.text = open ? L("Back to hotel", "返回经营") : tickets == 0 ? L("No buyers yet", "暂无买家，换场地或票价")
            : Sim.Cash < -net ? L("Short of funds", "现金不足以承担亏损")
            : _offer.reserveReaders ? L("Start  ","本场开场  ")+MarginText(net)+L("   ·   Save for tomorrow","   ·   推荐留到明天")
            : featured && readers==0 ? L("Start without reader sales  ","开场，消耗推荐但无读者余票  ")+MarginText(net)
            : L("Start now    /    Settle at close  ", "立即开场    /    打烊结算  ") + MarginText(net);
        _showAction.targetGraphic.color = !open && net < 0 ? Hex("#9A4030") : Teal;
        UpdateEventScene();
    }

    private static void EventChoice(Button button, bool selected, string text, bool active)
    {
        button.enabled = active;
        button.targetGraphic.color = selected ? Teal : Hex("#E9DDC1");
        var label = button.GetComponentInChildren<TextMeshProUGUI>();
        label.color = selected ? RevivalPaper : RevivalInk;
        label.text = text;
    }

    private void AcceptProgram()
    {
        if (_programPage == null || !_ledgerOpen) return;
        if (Sim.HasEventToday) { CloseLedger(); return; }
        if (!Sim.TryOpenEvent(_offer)) { RenderProgram(false); return; }
        _seenEventDay = Sim.Clock.CurrentDay;
        _seenEventTickets = Sim.HouseEvent.tickets;
        RenderProgram(false);
        if (Sim.HouseEvent.Margin > 0)
            HotelRewardEffects.Play(_programPage, new Vector2(.5f,.43f), new Vector2(.5f,.91f), 12, Sim.HouseEvent.tickets == Sim.HouseEvent.seats);
        _lastGross = Sim.GrossIncomeToday;
        FindFirstObjectByType<SaveCoordinator>()?.RequestProgressAutosave();
    }

    private void CloseProgram()
    {
        if (_programPage == null) return;
        _programPage.gameObject.SetActive(false);
        Destroy(_programPage.gameObject);
        _programPage = null;
        foreach (var panel in _coveredForShow) if (panel != null) panel.SetActive(true);
        _coveredForShow.Clear();
        _ledgerPaper.gameObject.SetActive(true);
        _ledgerShade.GetComponent<Image>().color = new Color(.03f,.09f,.08f,.84f);
        if (_sceneRig != null)
        {
            _sceneRig.ViewBeforePreview = null;
            if (_wasFramed && RoomSelection.Selected > 0)
            {
                _sceneRig.FocusRoom(RoomSelection.Selected, true);
                if (_wasAbove) _sceneRig.CycleCameraView();
            }
            else _sceneRig.RestoreView(_viewBeforeShow);
        }
        UpdateEventScene();
    }

    private void UpdateEventScene()
    {
        // CloseLedger can run from OnDisable after the world roots have
        // already been unloaded. Never recreate an audience while exiting.
        if (!isActiveAndEnabled || !gameObject.scene.isLoaded) return;
        bool preview = _programPage != null;
        bool live = Sim != null && Sim.EventIsLive;
        bool active = _sceneRig != null && _sceneRig.ViewedFloor == 0 && (preview || live);
        if (!active)
        {
            if (_eventArt != null && _eventArt.gameObject.activeSelf) _eventArt.gameObject.SetActive(false);
            if (_eventCast != null && _eventCast.gameObject.activeSelf) _eventCast.gameObject.SetActive(false);
            return;
        }
        if (_eventArt == null)
        {
            _eventArt = new GameObject("TownEventDecor").transform;
            _eventCast = new GameObject("TownEventPerformers").transform;
            _placedVenue = 0;
        }
        if (!_eventArt.gameObject.activeSelf) _eventArt.gameObject.SetActive(true);
        if (_eventCast.gameObject.activeSelf != live) _eventCast.gameObject.SetActive(live);
        int kind = (int)(preview ? _previewVenue : Sim.HouseEvent.venue);
        int guests = live ? Sim.HouseEvent.tickets : 0;
        if (_placedVenue == kind && _placedAudience == guests && _placedLive == (live ? 1 : 0)) return;
        HotelHouseEventArt.Configure(_eventArt, kind, live, guests, Sim.HouseEvent.HasRegulars);
        HotelHouseEventCast.Configure(_eventCast, live ? kind : 0, guests);
        _placedVenue = kind;
        _placedAudience = guests;
        _placedLive = live ? 1 : 0;
    }

    private void ReleaseEventScene()
    {
        if (_eventArt != null) Destroy(_eventArt.gameObject);
        if (_eventCast != null) Destroy(_eventCast.gameObject);
        _eventArt=null;
        _eventCast=null;
        _placedVenue = 0;
    }

    private void AddEventMorning(int closedDay)
    {
        var show = Sim.HouseEvent;
        if (show.venue == HouseVenue.None || show.day != closedDay) return;
        AddMorningInfo(VenueName(show.venue) + L("   /   Event net ", "    /    本场净额 ") + MarginText(show.Margin),
            show.tickets + " / " + show.seats + L(" seats     Sales $", " 席     售票 $") + show.Gross
            + L("     Cost $", "     成本 $") + show.fee
            + L("\nAlready counted in operating profit. Lifetime tickets ", "\n已计入营业利润    ·    累计售票 ") + show.lifetimeTickets
            + (show.EarnedThisShow ? L("\nGold rosettes! A regular will buy a ticket at every event.", "\n街坊赠送金花章，今后每场都有一位常客买票。")
                : show.regularTicket ? L("\nIncludes one regular's ticket at $", "\n已含常客票款 $") + show.price : ""),
            show.Margin >= 0 ? Teal : Coral, show.EarnedThisShow || show.regularTicket ? 112f : 86f);
    }
}
