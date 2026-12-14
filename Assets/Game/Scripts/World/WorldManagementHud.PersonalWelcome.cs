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
    private int _chosenKey;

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
        _opportunityTitle.text = (Sim.DeskQueueLength > 0 ? L("Guests waiting", "客人在等候") : L("Early check-in", "提前入住"))
            + L("    /    Pick a key    ", "    /    亲自接待    ") + served + " / 3";
        _opportunityDetail.text = L("Match a room for +$", "帮客人选房，小费 +$") + (streak >= 2 ? 36 : streak == 1 ? 20 : 12)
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
        if (_servicePage == null) return;
        _servicePage.gameObject.SetActive(false);
        Destroy(_servicePage.gameObject);
        _servicePage = null;
    }

    private string KeyWish(KeyOffer offer, bool thanks)
    {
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
        bool vip = offer.segment == GuestSegment.Vip;
        var page = _servicePage = CreateRect("PersonalWelcome", _ledgerPaper);
        Stretch(page, 0);
        var brass = Hex("#FBD187");
        var pine = Hex("#1B4C40");
        var title = receipt
            ? match ? streak == 3 ? L("Three happy guests", "三连好评  ·  金钥匙") : L("Perfect match", "刚好合心意")
                : L("Checked in", "入住成功")
            : L("Hand over a key", "亲自接待");
        LedgerLine(page, "ServiceTitle", title + "    " + served + " / 3", 22, pine, 18, 10, 375, 44);
        var card = CreatePanel("GuestBook", page, pine);
        LedgerBox(card, 12, 65, 438, 131);
        var art = CreatePanel("Photo", card, Hex("#EAD5A4"));
        LedgerBox(art, 10, 10, 98, 111);
        string portrait = lin ? "business_woman" : vip ? "vip" :
            offer.segment == GuestSegment.Business ? "business" : "family_dad";
        SetArtwork(art, "Guest", Resources.Load<Texture2D>("GeneratedPlaceholders/UI/guest_" + portrait));
        var name = lin ? L("Ms Lin", "林女士") : vip ? L("VIP guest", "贵宾")
            : offer.segment == GuestSegment.Business ? L("Business traveller", "商务旅客") : L("Traveller", "旅行客");
        LedgerLine(card, "GuestName", name + "    /    " + (receipt ? L("Room ", "房间 ") + chosen
            : offer.queued ? L("Wait ", "已等候 ") + offer.wait + L("m", " 分钟") : L("Early arrival", "提前抵达")),
            15, brass, 122, 12, 300, 28);
        string quote = receipt && !match ? L("Not quite my first choice, but thank you.", "和我想的有些不同，还是谢谢你。")
            : KeyWish(offer, match);
        LedgerLine(card, "GuestQuote", quote, 17, RevivalPaper, 122, 43, 303, 40);
        LedgerLine(card, "StayQuote", L("Locked $", "锁定价 $") + offer.rate + L("/night    ·    ", "/晚    ·    ")
            + offer.nights + L(" night(s)", " 晚"), 14, Hex("#D0E3D5"), 122, 87, 302, 26, false);

        string headline = receipt
            ? match ? L("Tip received  +$", "小费到账  +$") + tip + L("     ·     Cash $", "     ·     现金 $") + Sim.Cash.ToString("N0")
                : L("Room secured    ·    streak ended", "房费已锁定    ·    连续好评中断")
            : L("Pick a room    ·    possible tip  +$", "选一把钥匙    ·    合心意可得  +$") + offer.tip;
        var payout = LedgerLine(page, "ServiceReward", headline, 19, Hex("#91541D"), 17, 201, 431, 40);
        if (receipt) StartCoroutine(StampReceipt(payout.rectTransform));

        for (int i = 0; i < offer.choices.Count; i++)
        {
            var key = offer.choices[i];
            bool recommended = receipt && offer.Matches(key.room);
            bool selected = key.room == chosen;
            float x = 14 + (3 - offer.choices.Count) * 73 + i * 146;
            int number = key.room;
            var button = CreateButton("GiveKey" + number, page, out var rect, out var empty, "",
                recommended ? Hex("#C4E1CA") : selected ? Hex("#EFD0B4") : Hex("#F0E4C9"),
                () => ChooseKey(offer, number));
            empty.gameObject.SetActive(false);
            LedgerBox(rect, x, 246, 140, 194);
            if (receipt) button.enabled = false;
            var symbol = Glyph(rect, "key", Hex("#95612A"), Vector2.up, Vector2.up);
            LedgerBox(symbol.rectTransform, 11, 17, 30, 30);
            LedgerLine(rect, "Number", number.ToString(), 28, RevivalInk, 49, 7, 80, 48);
            LedgerLine(rect, "Outlook", key.garden ? L("Garden", "庭院景") : L("Street", "老街景"), 16, pine, 14, 56, 113, 25);
            LedgerLine(rect, "Distance", L("Hall  ", "距中厅  ") + key.hallDistance + L("m", " 米"), 14, RevivalInk, 14, 84, 113, 23, false);
            LedgerLine(rect, "Condition", L("Quality  ", "品质  ") + (key.condition / 10f).ToString("0.0") + "%",
                14, RevivalInk, 14, 111, 113, 23, false);
            var foot = CreatePanel("Give", rect, receipt && !recommended ? Walnut : Teal);
            LedgerBox(foot, 7, 145, 126, 42);
            var action = LedgerLine(foot, "KeyAction", !receipt ? L("Give key", "交钥匙") : selected ? L("Checked in", "已入住")
                : recommended ? L("Preferred", "更合适") : L("Vacant", "空房"), 15, RevivalPaper, 2, 1, 122, 40);
            action.alignment = TextAlignmentOptions.Center;
        }

        for (int i = 0; i < 3; i++)
        {
            var step = CreatePanel("Streak" + i, page, i < streak ? Hex("#BF7C23") : Hex("#E4D7B6"));
            LedgerBox(step, 16 + i * 145, 455, 139, 9);
        }
        string note = streak == 3 ? (shift.bonusMaterials > 0 ?
            L("One supply delivered. Perfect days  ", "翻新材料 +1  已入库    ·    完美接待累计 ") + shift.perfectDays + L("", " 天")
            : L("Perfect shift. Warehouse full.", "完美接待！仓库已满，无法额外收取材料。"))
            : L("Streak ", "连续好评 ") + streak + L(" / 3   ·   Tips $12 / $20 / $36 + one supply", " / 3    ·    小费 $12 / $20 / $36，三连送 1 份材料");
        LedgerLine(page, "Streak", note, 14, pine, 17, 473, 425, 26);
        string policy = receipt ? L("Tonight's bill pending $", "这间今晚待结 $") + offer.rate
            + (match ? L("    ·    first-night satisfaction +0.08", "    ·    首晚满意度 +0.08") : L("    ·    no tip", "    ·    本单无小费"))
            : L("Up to three per day. Staff handle the rest.", "每天最多亲自接待三单，其余交给前台，房费在夜间结算。");
        LedgerLine(page, "Policy", policy, 13, Slate, 17, 502, 427, 24, false);
        if (receipt)
        {
            bool more = Sim.HasPersonalCheckIn();
            CreateButton("SeeGuestRoom", page, out var visit, out _, L("Visit ", "去看 ") + chosen + L("", " 房"),
                Walnut, () => { CloseLedger(); VisitLetterRoom(chosen); });
            LedgerBox(visit, 14, 540, 194, 53);
            CreateButton("NextArrival", page, out var next, out _, more ? L("Welcome next  >", "接下一位  >")
                : L("Back to hotel", "返回酒店"), Teal, AdvanceKeyService);
            LedgerBox(next, 217, 540, 230, 53);
        }
        else
        {
            CreateButton("LeaveToStaff", page, out var leave, out _, L("Leave to staff", "交给前台，继续经营"), Walnut, CloseLedger);
            LedgerBox(leave, 14, 540, 433, 53);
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
        if (!Sim.HandOverKey(offer.ticket, number, KeyForRoom, out var tip)) { CloseLedger(); return; }
        RefreshEconomySnapshot();
        RefreshTop();
        ShowKeyPage(offer, number, tip);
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
            + L("    ·    tips in cash +$", "    ·    另收现金小费 +$") + shift.tips
            + L("\nSupplies earned ", "\n获得翻新材料 ") + shift.bonusMaterials
            + L("    ·    perfect shifts ", "    ·    累计完美接待 ") + shift.perfectDays + L("", " 天"),
            Teal, 84f);
    }
}
