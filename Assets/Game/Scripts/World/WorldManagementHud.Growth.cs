using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

public sealed partial class WorldManagementHud
{
    private static string PropertyTitle(HotelScale scale)
    {
        switch (scale)
        {
            case HotelScale.LaneInn: return L("Lane Inn", "巷口旅店");
            case HotelScale.Townhouse: return L("Old Street House", "老街洋楼");
            case HotelScale.Courtyard: return L("Garden Hotel", "花园酒店");
            case HotelScale.Grand: return L("Grand Old Town", "老城大酒店");
            default: return L("Classic hotel", "经典酒店");
        }
    }

    private static string ExtensionDescription(HotelScale next)
    {
        switch (next)
        {
            case HotelScale.Townhouse:
                return L("Lift to rooms 301–310. Locals will send a housekeeper to interview every day.",
                    "电梯通往三楼 301 至 310 房。有了街坊推荐，每天都能面试保洁，签约才收费。");
            case HotelScale.Courtyard:
                return L("Extend both guest floors. Add a dining room and space for a gym.",
                    "延长两层客房走廊，新增餐厅和可投资的健身房场地。");
            default:
                return L("Open four wings around two courtyards, with space for a casino and a rooftop pool.",
                    "接管两座庭院和四翼客房，可继续投资赌场和屋顶泳池。");
        }
    }

    private string ExtensionTitle()
    {
        return PropertyTitle(Sim.NextHotel) + "   ·   " + Sim.Rooms.Count + " → "
            + NumberOfRooms(HotelGrowth.RoomCount(Sim.NextHotel));
    }

    private string ExtensionPromise()
    {
        int ready = HotelGrowth.FurnishedOnArrival(Sim.NextHotel);
        return L("Free expansion   ·   ", "免费扩建   ·   ") + ready
            + L(" ready on arrival", " 间新房可立即接客");
    }

    private void ShowNewKeys(int[] numbers)
    {
        int columns = Mathf.Min(4, numbers.Length);
        int rows = Mathf.CeilToInt((float)numbers.Length / columns);
        var tray = CreatePanel("NewKeys", _sessionContent, BookInk);
        tray.gameObject.AddComponent<LayoutElement>().preferredHeight = 12 + 52 * rows;
        for (int i = 0; i < numbers.Length; i++)
        {
            float x = (float)(i % columns) / columns;
            int y = i / columns;
            var tile = CreatePanel("Key" + numbers[i], tray, Hex("#F7D792"));
            SetAnchors(tile, new Vector2(x, 1), new Vector2(x + 1f/columns, 1),
                new Vector2(6, -54 - 52 * y), new Vector2(-6, -10 - 52 * y));
            Glyph(tile, "key", Hex("#845126"), new Vector2(.06f, .22f), new Vector2(.37f, .78f));
            var label = CreateText("Number", tile, 21, BookInk, TextAlignmentOptions.Center, true);
            label.text = numbers[i].ToString();
            SetAnchors(label.rectTransform, new Vector2(.35f, 0), Vector2.one, Vector2.zero, new Vector2(-4, 0));
            FitLine(label, 10, 21);
        }
    }

    private void BuildArrival()
    {
        var numbers = HotelGrowth.ArrivalKeys(Sim.Scale);
        bool report = HotelSimSceneBridge.Instance.AwaitingMorningReport;
        MenuText(L("NEW KEYS AT RECEPTION", "新房钥匙已挂上前台"), 16, Teal, 26);
        MenuText(PropertyTitle(Sim.Scale) + "   ·   " + NumberOfRooms(Sim.Rooms.Count), 22, BookInk, 38);
        ShowNewKeys(numbers);
        MenuText(L("Ready for guests  +", "可立即接客  +") + numbers.Length
            + L("     ·     Operating ", " 间     ·     全店可运营 ") + NumberOfRooms(Sim.ServiceableRooms), 16, Teal, 36);
        if (Sim.PropertySales.Goal > 0)
            MenuText(L("Next expansion needs a safe upgrade and ", "下次扩建需领取扩容，并累计 ")
                + BookAmount(Sim.PropertySales.Goal) + L(" in room sales after fees. Both start now.",
                    " 扣佣房费。全店从今晚开始累计。"),14,BookMuted,58);
        if (!report)
        {
            MenuButton(L("Visit room ", "去看新房  ") + numbers[0], () =>
            {
                CloseSessionMenu();
                VisitLetterRoom(numbers[0]);
            });
            _sessionContent.GetChild(_sessionContent.childCount-1).name = "VisitNewRoom";
        }
        MenuButton(report ? L("Return to morning accounts", "回到晨报继续结算")
            : L("Continue at reception", "从前台继续经营"), CloseSessionMenu);
        _sessionContent.GetChild(_sessionContent.childCount-1).name = "FinishArrival";
    }

    private void BuildGrowthReview()
    {
        var destination = Sim.NextHotel;
        int ready = HotelGrowth.FurnishedOnArrival(destination);
        int added = HotelGrowth.RoomCount(destination) - Sim.Rooms.Count;
        MenuText(L("THE NEXT SET OF KEYS", "新楼的钥匙"), 16, Teal, 28);
        MenuText(ExtensionTitle(), 22, BookInk, 42);
        FitLine(_sessionContent.GetChild(_sessionContent.childCount - 1).GetComponent<TextMeshProUGUI>(), 16, 22);
        MenuText(ExtensionDescription(destination), 15, BookInk, 62);
        ShowNewKeys(HotelGrowth.ArrivalKeys(destination));
        MenuText("+" + ready + L(" ready   ·   +", " 间可入住   ·   +") + (added-ready)
            + L(" to restore", " 间待复原"), 17, Teal, 42);
        MenuText(L("Cash, staff, bookings, rooms and work orders carry over. The hotel saves a backup and reopens at reception.",
            "保留现金、员工、订单、现有房间和工程进度。系统会备份当前酒店，扩建后从前台继续。"), 14, BookMuted, 84);
        MenuButton(L("Save and expand  ·  Free", "保存进度并扩建  ·  免费"),
            () => ApplyGrowth(destination), Sim.CanExpandHotel);
        _sessionContent.GetChild(_sessionContent.childCount-1).name = "ConfirmGrowth";
        MenuButton(L("Stay here for now  ·  Keep the keys", "暂留本店  ·  保留扩建资格"), CloseSessionMenu);
        _sessionContent.GetChild(_sessionContent.childCount-1).name = "LaterGrowth";
    }

    private void ApplyGrowth(HotelScale expected)
    {
        var save = FindFirstObjectByType<SaveCoordinator>();
        if (save == null || !save.TrySaveExpansion(expected))
        {
            CloseSessionMenu();
            ShowToast(L("Could not save. You still have the keys.", "未能保存，扩建资格已保留。"));
            return;
        }
        HotelSessionState.Arrival = expected;
        HotelSessionState.ArrivalSpeed = _speed;
        SceneManager.LoadScene(SceneManager.GetActiveScene().path);
    }

    private void OfferGrowth()
    {
        if (Sim != null && Sim.CanExpandHotel) ShowSessionMenu("growth");
    }

    private void AddGrowthOffer()
    {
        AddInfoCard(ExtensionTitle(), ExtensionDescription(Sim.NextHotel) + "\n" + ExtensionPromise(), Gold, 112);
        BatchButton("ReviewGrowth", L("Review expansion", "查看扩建方案"), OfferGrowth, Teal);
        SalesProgress(false);
    }
}
