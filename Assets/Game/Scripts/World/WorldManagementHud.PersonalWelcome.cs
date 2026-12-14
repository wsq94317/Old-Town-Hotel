using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class WorldManagementHud
{
    private bool _offerKeys;
    private TextMeshProUGUI _inviteIcon, _inviteArrow;
    private RectTransform _servicePage;
    private KeyOffer _keyOffer;
    private int _chosenKey, _pendingReturnKey;

    private bool ListedForReturn(int room) => Sim.Postcard.invited && Sim.Postcard.visitDay == 0
        && Sim.Postcard.targetRoom == room;

    private void RefreshKeyInvitation()
    {
        _inviteIcon.color = _inviteArrow.color = _offerKeys ? Hex("#FED380") : RevivalInk;
        _opportunityTitle.color = _offerKeys ? RevivalPaper : RevivalInk;
        _opportunityDetail.color = _offerKeys ? Hex("#FFDF9C") : Slate;
        if (!_offerKeys) return;
        var shift = Sim.PersonalDesk;
        int served = shift.day == Sim.Clock.CurrentDay ? shift.served : 0;
        int streak = served > 0 ? shift.streak : 0;
        _opportunityButton.targetGraphic.color = Hex("#1B5347");
        if (Sim.Postcard.firstDay == 0)
        {
            _opportunityTitle.text = L("Ms Lin  ·  Choose a room", "林女士  ·  亲自接待");
            _opportunityDetail.text = L("“I have a reservation. Do you have a room ready?”", "“你好，我订了房。现在能办入住吗？”");
            return;
        }
        if (Sim.TryStyleRequest(out var wish))
        {
            _opportunityTitle.text = L("Special request  ·  ", "指定布置  ·  ") + RecoverySegment(wish.segment)
                + L("  ·  Tip +$", "  ·  小费 +$") + (Sim.MatchingTip(streak) + wish.bonus);
            _opportunityDetail.text = StyleWish(wish.segment, false);
            return;
        }
        _opportunityTitle.text = (Sim.DeskQueueLength > 0 ? L("Guests waiting", "客人在等候") : L("Early check-in", "提前入住"))
            + L("    /    Pick a key    ", "    /    亲自接待    ") + served + " / 3";
        _opportunityDetail.text = L("Match a room for +$", "帮客人选房，小费 +$") + Sim.MatchingTip(streak)
            + L("   ·   Three in a row earn a supply", "   ·   三连好评赢翻新材料");
    }

    private static GuestKey KeyForRoom(int number, int quality)
    {
        var p = HotelFloorPlan.Room(number);
        // Walking distance along the gallery from the central hall, in scene metres.
        int metres = Mathf.RoundToInt(Mathf.Abs(p.Centre.x) - 10f);
        if (p.Wing == 4) metres = 43;
        return new GuestKey(number, metres, Mathf.Abs(p.Centre.z) < HotelFloorPlan.WingCorridorZ, quality);
    }

    // The simulation can initialize one frame before the title menu suspends
    // it. Only place the waiting guest after the player enters the hotel.
    internal static bool IsReceptionOpen => _instance != null && _instance.isActiveAndEnabled
        && _instance._sessionInitialized && _instance._hudMode == WorldHudMode.Operations
        && (_instance._sessionMenu == null || !_instance._sessionMenu.gameObject.activeSelf);

    internal static bool TryWelcomeFirstArrival(Camera camera, Vector2 screen)
    {
        var hud = ActiveInstance;
        if (hud == null || SceneCameraInputBlocked || hud._hudMode != WorldHudMode.Operations
            || hud.Sim == null || hud.Sim.Postcard.firstDay > 0 || !hud.Sim.HasPersonalCheckIn()) return false;
        var actor = FindFirstObjectByType<GuestLifeDirector>()?.FirstArrival;
        if (actor == null || !actor.isActiveAndEnabled) return false;
        Vector3 centre = camera.WorldToScreenPoint(actor.transform.position + Vector3.up*.93f);
        float unit = camera.pixelHeight / (2*camera.orthographicSize);
        if (centre.z <= 0 || Mathf.Abs(centre.x-screen.x) > .62f*unit || Mathf.Abs(centre.y-screen.y) > .97f*unit) return false;
        hud.OpenKeyService();
        return hud._keyOffer != null;
    }

    private void OpenKeyService()
    {
        var offer = Sim?.PreviewKeys(KeyForRoom);
        if (offer == null || !BeginLedger()) { ForceAllRefresh(); return; }
        _ledgerPaper.sizeDelta = new Vector2(462, 610);
        FitLedger();
        ShowKeyPage(offer, 0, 0);
    }

    private void HideKeyService()
    {
        _keyOffer = null;
        _pendingReturnKey = 0;
        if (_servicePage == null) return;
        _servicePage.gameObject.SetActive(false);
        Destroy(_servicePage.gameObject);
        _servicePage = null;
    }

    private static string StyleWish(GuestSegment guest, bool thanks)
    {
        switch (guest)
        {
            case GuestSegment.Business:
                return thanks ? L("A book and a warm light. Perfect.", "太好了，我能安静读会儿书了。")
                    : L("A bookcase and a reading lamp, please.", "晚上想看书，有书架和阅读灯吗？");
            case GuestSegment.Vip:
                return thanks ? L("The brass sets off the painting!", "这幅画和黄铜镜真相配！")
                    : L("I'd love a painting and a brass mirror.", "听说有间房挂着画作和黄铜镜？");
            case GuestSegment.Party:
                return thanks ? L("Love the vintage look for photos!", "地毯配老箱子，拍照正合适！")
                    : L("A vintage trunk and a woven rug?", "想拍复古照，有旅行箱和编织地毯吗？");
            default:
                return thanks ? L("All this green reminds me of home.", "这盆蕨和画里的，跟家里一模一样。")
                    : L("Do you have a fern and a plant print?", "我爱养花，想要蕨叶和植物画。");
        }
    }

    private string KeyWish(KeyOffer offer, bool thanks)
    {
        if (offer.request == KeyRequest.Style) return StyleWish(offer.segment, thanks);
        if (offer.choices.Count == 1)
            return thanks ? L("Just in time. Thank you!", "来得正好，谢谢你！")
                : L("Just a key, please. I need a rest.", "有空房就好，想马上歇一会儿。");
        switch (offer.request)
        {
            case KeyRequest.NearHall:
                return thanks ? L("My legs thank you for the short walk!", "少走这么多路，真是帮了大忙！")
                    : L("Heavy bags. Closest to the hall, please.", "箱子太沉，想住离中厅最近的那间。");
            case KeyRequest.QuietEnd:
                return thanks ? L("At the far end. Perfect for writing.", "走廊尽头正好，今晚能安心写稿了。")
                    : L("I'm writing. As far from the hall as possible.", "今晚赶稿，请选离中厅最远的一间。");
            case KeyRequest.Garden:
                return thanks ? L("Just look at those trees!", "推窗就能看见树，我很喜欢。")
                    : L("I'd love to look out over the garden.", "想清早看绿树，有朝庭院的房间吗？");
            case KeyRequest.Street:
                return thanks ? L("I can see the old street from here!", "这扇窗拍老街，角度刚刚好。")
                    : L("I'd like a street view for my photos.", "带了相机，想从窗边拍老街。");
            default:
                return thanks ? L("Beautifully looked after. Thank you.", "这间保养得真好，多谢你费心。")
                    : L("Please find the best-kept room.", "我很挑剔，想要品质最高的房间。");
        }
    }

    private void ShowKeyPage(KeyOffer offer, int chosen, int tip)
    {
        HideKeyService();
        _keyOffer = offer;
        _chosenKey = chosen;
        bool receipt = chosen != 0;
        bool match = tip > 0;
        var shift = Sim.PersonalDesk;
        int served = receipt ? shift.served : offer.served;
        int streak = receipt ? shift.streak : offer.streak;
        bool lin = Sim.Postcard.firstDay == 0 || Sim.Postcard.firstTicket == offer.ticket;
        var reservedKey = !lin && offer.choices.Exists(k => ListedForReturn(k.room));
        bool vip = offer.segment == GuestSegment.Vip;
        var page = _servicePage = CreateRect("PersonalWelcome", _ledgerPaper);
        Stretch(page, 0);
        var brass = Hex("#FBD187");
        var pine = Hex("#1B4C40");
        var title = receipt
            ? match ? streak == 3 ? L("Three happy guests", "三连好评  ·  金钥匙") : L("Perfect match", "刚好合心意")
                : L("Checked in", "入住成功")
            : lin ? L("Ms Lin's first stay", "林女士初住  ·  选房") : L("Hand over a key", "亲自接待");
        LedgerLine(page, "ServiceTitle", title + L("    ·    Today ", "    ·    今日已接 ") + served + " / 3", 22, pine, 18, 10, 375, 44);
        var card = CreatePanel("GuestBook", page, pine);
        LedgerBox(card, 12, 65, 438, 131);
        var art = CreatePanel("Photo", card, Hex("#EAD5A4"));
        LedgerBox(art, 10, 10, 98, 111);
        string portrait = lin ? "business_woman" : vip ? (offer.served % 2 == 0 ? "vip_man" : "vip") :
            offer.segment == GuestSegment.Business ? "business" : "family_dad";
        SetArtwork(art, "Guest", Resources.Load<Texture2D>("GeneratedPlaceholders/UI/guest_" + portrait));
        var name = lin ? L("Ms Lin", "林女士") : vip ? L("VIP guest", "贵宾")
            : offer.segment == GuestSegment.Business ? L("Business traveller", "商务旅客") : L("Traveller", "旅行客");
        if (!lin && offer.request == KeyRequest.Style) name = RecoverySegment(offer.segment) + L(" · Request", " · 指定布置");
        LedgerLine(card, "GuestName", name + "    /    " + (receipt ? L("Room ", "房间 ") + chosen
            : offer.queued ? L("Wait ", "已等候 ") + offer.wait + L("m", " 分钟") : L("Early check-in", "提前办理")),
            15, brass, 122, 12, 300, 28);
        string quote = receipt && !match ? L("Not quite my first choice, but thank you.", "和我想的有些不同，还是谢谢你。")
            : KeyWish(offer, match);
        LedgerLine(card, "GuestQuote", quote, 17, RevivalPaper, 122, 43, 303, 40);
        LedgerLine(card, "StayQuote", L("Locked $", "锁定价 $") + offer.rate + L("/night    ·    ", "/晚    ·    ")
            + offer.nights + L(" night(s)", " 晚"), 14, Hex("#D0E3D5"), 122, 87, 302, 26, false);

        string headline = receipt
            ? match ? L("Tip received  +$", "小费到账  +$") + tip + L("    ·    Tips today $", "    ·    今日累计 $") + shift.tips
                : L("Room secured    ·    streak ended", "房费已锁定    ·    连续好评中断")
            : L("Pick a room    ·    possible tip  +$", "选一把钥匙    ·    合心意可得  +$") + offer.tip;
        var payout = LedgerLine(page, "ServiceReward", headline, 19, Hex("#91541D"), 17, 201, 431, 40);
        if (receipt)
        {
            StartCoroutine(StampReceipt(payout.rectTransform));
            BuildKeyReceipt(page, offer, chosen, match);
        }
        else for (int i = 0; i < offer.choices.Count; i++)
        {
            var key = offer.choices[i];
            float x = 14 + (3 - offer.choices.Count) * 73 + i * 146;
            int number = key.room;
            bool returnKey = reservedKey && ListedForReturn(number);
            CreateButton("GiveKey" + number, page, out var rect, out var empty, "",
                returnKey ? Hex("#F8DDAA") : Hex("#F0E4C9"),
                () => ChooseKey(offer, number));
            empty.gameObject.SetActive(false);
            LedgerBox(rect, x, 246, 140, 194);
            var symbol = Glyph(rect, "key", Hex("#95612A"), Vector2.up, Vector2.up);
            LedgerBox(symbol.rectTransform, 11, 17, 30, 30);
            LedgerLine(rect, "Number", number.ToString(), 28, RevivalInk, 49, 7, 80, 48);
            bool signature = Sim.RoomDesignScore(number) >= HotelSim.SignatureScore;
            if (signature)
            {
                var badge = LedgerLine(rect,"Signature", SignatureName(number) + " · " + Sim.RoomDesignScore(number) + L(" pts", " 分"),
                    14, Hex("#77431A"), 14, 47, 113, 22);
                FitLine(badge,10,14);
            }
            if (offer.request == KeyRequest.Style && signature)
            {
                var wish = SignatureRequest.For(offer.segment);
                var pieces = Sim.RoomDesigns.For(number).pieces;
                var matching = pieces.FindAll(p => p.kindId == wish.first || p.kindId == wish.second);
                foreach (var p in pieces)
                    if (matching.Count < 2 && p.IsDecoration && !matching.Contains(p)) matching.Add(p);
                for (int index = 0; index < Mathf.Min(2,matching.Count); index++)
                    LedgerLine(rect,"Decor"+index,StudioPieceName(matching[index]), 14, pine, 14, 69+index*24,113,24);
            }
            else
            {
                LedgerLine(rect, "Outlook", key.garden ? L("Garden", "庭院景") : L("Street", "老街景"), 16, pine, 14, signature ? 69 : 56, 113, 25);
                LedgerLine(rect, "Distance", L("Hall  ", "距中厅  ") + key.hallDistance + L("m", " 米"), 14, RevivalInk, 14, signature ? 93 : 84, 113, 23, false);
            }
            LedgerLine(rect, "Condition", L("Quality  ", "品质  ") + (key.condition / 10f).ToString("0.0") + "%",
                14, RevivalInk, 14, signature ? 116 : 111, 113, 23, false);
            var foot = CreatePanel("Give", rect, returnKey ? Hex("#94521A") : Teal);
            LedgerBox(foot, 7, 145, 126, 42);
            var action = LedgerLine(foot, "KeyAction", returnKey ? L("Lin's room", "回访房 · 改派") : L("Give key", "交钥匙"), 15, RevivalPaper, 2, 1, 122, 40);
            action.alignment = TextAlignmentOptions.Center;
        }

        for (int i = 0; i < 3; i++)
        {
            var step = CreatePanel("Streak" + i, page, i < streak ? Hex("#BF7C23") : Hex("#E4D7B6"));
            LedgerBox(step, 16 + i * 145, 455, 139, 9);
        }
        string parts = L("Match $", "合心意 $") + HotelSim.BaseMatchTip;
        int extra = HotelSim.StreakBonus(offer.streak);
        if (extra > 0)
            parts += (offer.streak == 1 ? L("  +  double $", "  +  二连 $") : L("  +  triple $", "  +  三连 $")) + extra;
        if (Sim.DisplayCount > 0) parts += L("  +  display $", "  +  展柜 $") + Sim.DisplayCount;
        if (offer.StyleBonus > 0) parts += L("  +  style $", "  +  布置 $") + offer.StyleBonus;
        string note = streak == 3 ? (shift.bonusMaterials > 0 ?
            L("One supply delivered. Perfect days  ", "翻新材料 +1  已入库    ·    完美接待累计 ") + shift.perfectDays + L("", " 天")
            : L("Perfect shift. Warehouse full.", "完美接待！仓库已满，无法额外收取材料。"))
            : receipt && !match ? L("Next match starts a new streak.", "下次选对房，重新累计连续好评。")
            : parts + (receipt ? "   =   $" + tip : L("    ·    Three earn a supply", "    ·    三连送 1 份材料"));
        LedgerLine(page, "Streak", note, 14, pine, 17, 473, 425, 26);
        string policy = receipt ? L("Room bill tonight $", "这间今晚待结 $") + offer.rate
            + (match ? L("    ·    first-night satisfaction +0.08", "    ·    首晚满意度 +0.08") : L("    ·    no tip", "    ·    本单无小费"))
            : L("Up to three per day. Staff handle the rest.", "每天可亲自接待三单，其余交给前台，房费在夜间结算。");
        if (lin)
        {
            if (Sim.Postcard.invited)
                policy = (receipt ? L("First stay ", "初住 ") + chosen + "    ·    " : L("Today's room is for the first stay. ", "这次先办初住。"))
                    + L("Return visit: ", "回访约定仍是 ") + Sim.Postcard.targetRoom + L("", " 房。");
            else policy = receipt
                ? L("First stay ", "初住 ") + chosen + L("   ·   $", " 房   ·   待结 $") + offer.rate
                    + L(" due tonight. Invite her back later.", "   ·   稍后可邀请她回访")
                : L("Choose today's room. You can invite her back after check-in.", "今天先办初住，房费在夜间结算。办好后可邀请她回访。");
        }
        else if (receipt)
            policy = served == HotelSim.PersonalCheckInLimit
                ? L("Your shift is done. Staff can check in any remaining guests.", "今天的亲自接待已完成，其余客人由前台接待。")
                : L("Guests left on your shift: ", "今天还能亲自接待 ") + (HotelSim.PersonalCheckInLimit-served) + L("", " 单");
        if (receipt && match && streak == 3) policy = parts + "   =   $" + tip;
        else if (receipt && match && !lin)
            policy = L("Tips go to cash, outside the forecast. Keys left  ", "小费直接入现金，预计日利润不含小费。还可接 ")
                + (HotelSim.PersonalCheckInLimit-served) + L("", " 单");
        if (reservedKey && !receipt)
            policy = Sim.Postcard.targetRoom + L(" is for Ms Lin. Giving it away delays her return.",
                " 已约林女士回访。改派给这位客人，她要等下次空房。");
        else if (!lin && receipt && ListedForReturn(chosen))
            policy = L("Ms Lin will try again when her room is free.", "已改派。约定保留，等房间再次空出后接待林女士。");
        LedgerLine(page, "Policy", policy, 13, reservedKey ? Hex("#86401A") : Slate, 17, 502, 427, 24, false);
        if (receipt)
        {
            bool more = Sim.HasPersonalCheckIn();
            int due = CommissionFor(chosen);
            string roomLink = L("Visit ", "去看 ") + chosen + (due > 0
                ? L(" · Collect +$", " · 可收 +$") + due : L("", " 房"));
            CreateButton("SeeGuestRoom", page, out var visit, out var visitText, roomLink,
                Walnut, () => VisitGuest(offer, chosen, match));
            FitLine(visitText, 11, 15);
            LedgerBox(visit, 14, 540, 194, 53);
            bool follow = !more && LetterPinned && Sim.Postcard.firstDay > 0 && Sim.Postcard.visitDay == 0;
            int target = follow && Sim.Postcard.invited ? Sim.Postcard.targetRoom : 0;
            string nextLabel = more ? L("Welcome next  ›", "接下一位  ›")
                : target > 0 ? L("Check return room ", "看回访房 ") + target
                : follow ? L("Invite Ms Lin back  ›", "邀请林女士回访  ›") : L("Back to hotel", "返回酒店");
            CreateButton("NextArrival", page, out var next, out var nextText, nextLabel, Teal, () =>
            {
                if (!_ledgerOpen || _keyOffer != offer) return;
                if (!follow) { AdvanceKeyService(); return; }
                CloseLedger();
                if (target > 0 && Sim.Rooms.Contains(target)) VisitLetterRoom(target);
                else OpenLetter();
            });
            FitLine(nextText, 11, 15);
            LedgerBox(next, 217, 540, 230, 53);
        }
        else
        {
            CreateButton("LeaveToStaff", page, out var leave, out _, L("Decide later  ·  Staff can handle arrivals", "稍后再选  ·  前台照常接客"), Walnut, CloseLedger);
            LedgerBox(leave, 14, 540, 433, 53);
        }
    }

    private void BuildKeyReceipt(RectTransform page, KeyOffer offer, int chosen, bool match)
    {
        var bill = CreatePanel("WelcomeReceipt", page, Hex("#F1E6CD"));
        LedgerBox(bill, 14, 246, 434, 194);
        var icon = Glyph(bill, "key", Hex("#996329"), Vector2.up, Vector2.up);
        LedgerBox(icon.rectTransform, 13, 15, 27, 27);
        string title = chosen + (Sim.RoomDesignScore(chosen) >= HotelSim.SignatureScore
            ? "   ·   " + DesignLabel(chosen) : L("   /   Checked in", " 房  ·  已入住"));
        FitLine(LedgerLine(bill, "Room", title, 20, RevivalInk, 51, 10, 238, 37),12,20);
        var tag = CreatePanel("Result", bill, match ? Teal : Walnut);
        LedgerBox(tag, 295, 12, 127, 35);
        var stamp = LedgerLine(tag, "Stamp", match ? L("Wish met", "心愿达成") : L("Key given", "已交钥匙"),
            14, RevivalPaper, 3, 2, 121, 31);
        stamp.alignment = TextAlignmentOptions.Center;
        GuestKey pick = offer.choices.Find(k => k.room == chosen);
        GuestKey best = offer.choices.Find(k => offer.Matches(k.room));
        string clue = match
            ? KeyReason(offer, pick)
            : L("Closer match: ", "更合适的是 ") + best.room + "  ·  " + KeyReason(offer, best);
        LedgerLine(bill, "Reason", clue, 15, RevivalInk, 16, 51, 400, 28, false);
        LedgerBox(CreatePanel("Rule", bill, Hex("#C7B99E")), 14, 86, 406, 1);
        void Item(string id, string label, int amount, int y, Color color)
        {
            LedgerLine(bill, id, label, 15, RevivalInk, 16, y, 274, 29, false);
            var price = LedgerLine(bill, id + "Value", "$" + amount.ToString("N0"), 17, color, 291, y, 126, 29);
            price.alignment = TextAlignmentOptions.MidlineRight;
        }
        Item("Locked", L("This room tonight  ·  pending", "本房今夜  ·  待结房费"), offer.rate, 92, Walnut);
        Item("AllPending", L("Hotel tonight  ·  incl. this room", "全店今夜  ·  含本房在内"), Sim.UnsettledRoomRevenue, 123, Walnut);
        Item("InHand", L("Cash including tips", "手头现金  ·  已含小费"), Sim.Cash, 154, Teal);
    }

    private string KeyReason(KeyOffer offer, GuestKey key)
    {
        if (offer.request == KeyRequest.Style)
        {
            var wish = SignatureRequest.For(offer.segment);
            var a = RoomDecorCatalog.Get(wish.first);
            var b = RoomDecorCatalog.Get(wish.second);
            return L(a.en,a.cn) + " + " + L(b.en,b.cn) + L("   ·   Special tip $", "   ·   布置小费 $") + wish.bonus;
        }
        if (offer.choices.Count == 1) return L("Last room at this rate, ready on arrival.", "同档最后一间空房，客人不必等候。");
        switch (offer.request)
        {
            case KeyRequest.NearHall: return L("Shortest walk from the hall  ·  ", "离中厅最近  ·  ") + key.hallDistance + L(" m", " 米");
            case KeyRequest.QuietEnd: return L("Furthest from the hall  ·  ", "离中厅最远  ·  ") + key.hallDistance + L(" m", " 米");
            case KeyRequest.Garden:
            case KeyRequest.Street: return key.garden ? L("The window overlooks the garden.", "推开窗就能看见庭院。")
                : L("A window onto the old street.", "从窗边正好可以拍到老街。");
            default: return L("Best condition  ·  ", "候选房间中品质最高  ·  ") + (key.condition / 10f).ToString("0.0") + "%";
        }
    }

    private IEnumerator StampReceipt(RectTransform text)
    {
        float start = Time.unscaledTime;
        while (text != null && Time.unscaledTime - start < .38f)
        {
            float k = (Time.unscaledTime - start) / .38f;
            text.localScale = Vector3.one * (1 + .07f * Mathf.Sin(k * Mathf.PI));
            yield return null;
        }
        if (text != null) text.localScale = Vector3.one;
    }

    private void ChooseKey(KeyOffer offer, int number)
    {
        if (!_ledgerOpen || offer != _keyOffer || _chosenKey != 0) return;
        // Keep every legal choice, including the last room. The first tap on a
        // return room only explains the delay. A different key still works immediately.
        if (_pendingReturnKey != number && ListedForReturn(number) && Sim.Postcard.firstDay > 0
            && Sim.Postcard.firstTicket != offer.ticket)
        {
            _pendingReturnKey = number;
            var key = _servicePage.Find("GiveKey" + number + "/Give");
            key.GetComponent<Image>().color = Hex("#A03420");
            key.GetComponentInChildren<TMP_Text>().text = L("Confirm", "确认改派");
            _servicePage.Find("Policy").GetComponent<TMP_Text>().text = offer.choices.Count > 1
                ? L("Tap again to delay her return or choose another key.", "再点一次确认改派，林女士将顺延。也可以直接选其他房间。")
                : L("Last room. Tap again to delay her return.", "只剩这间。再次点击可完成入住，林女士将顺延。");
            return;
        }
        if (!Sim.HandOverKey(offer.ticket, number, KeyForRoom, out var tip)) { CloseLedger(); return; }
        RefreshEconomySnapshot();
        RefreshTop();
        RefreshOpportunity();
        RefreshRoomCard();
        // The receipt already shows these changes. Don't replay queued cash
        // and check-in notices on top of the next decision after closing it.
        _lastCash = Sim.Cash;
        _lastCheckIns = Sim.ArrivalsCheckedInToday;
        if (_seenJourneyStage == 0) _seenJourneyStage = Sim.Journey.Stage;
        ShowKeyPage(offer, number, tip);
        if (tip > 0) HotelRewardEffects.Play(_servicePage, new Vector2(.5f,.34f), new Vector2(.33f,.64f),
            Sim.PersonalDesk.streak == HotelSim.PersonalCheckInLimit ? 16 : 7,
            Sim.PersonalDesk.streak == HotelSim.PersonalCheckInLimit);
        FindFirstObjectByType<SaveCoordinator>()?.RequestProgressAutosave();
    }

    private void AdvanceKeyService()
    {
        var next = Sim.PreviewKeys(KeyForRoom);
        if (next == null) CloseLedger();
        else ShowKeyPage(next, 0, 0);
    }

    private void AddKeyMorning(int day)
    {
        var shift = Sim.PersonalDesk;
        if (shift.day != day || shift.served == 0) return;
        AddMorningInfo(L("PERSONAL WELCOME   ", "亲自接待    ") + shift.matches + " / " + shift.served + L(" matched", " 单好评"),
            L("Settled room bills $", "已结房费 $") + shift.paid
            + L("    ·    tips in cash +$", "    ·    小费已到账 +$") + shift.tips
            + L("\nSupplies earned ", "\n获得翻新材料 ") + shift.bonusMaterials
            + L("    ·    perfect shifts ", "    ·    累计完美接待 ") + shift.perfectDays + L("", " 天"),
            Teal, 84f);
    }
}
