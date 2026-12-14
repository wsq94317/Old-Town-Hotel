using TMPro;
using UnityEngine;
using UnityEngine.UI;

// A reader can leave from any page or open a specific tool with the clock
// stopped. Reading the handbook cannot book a room or spend anything.
public sealed partial class WorldManagementHud
{
    private enum Guide { Welcome, Map, Money, Rooms }
    private Guide _guide;
    private Guide? _tryGuide;

    private void ShowGuide(Guide guide)
    {
        _guide = guide;
        ShowSessionMenu("help");
    }

    private void BuildGuide()
    {
        var bridge = HotelSimSceneBridge.Instance;
        bool morning = bridge != null && bridge.AwaitingMorningReport;
        var g = _guide;
        string[] topics = { L("First key","第一单"), L("Find a room","找房"), L("Accounts","账本"), L("Restoring","翻新") };
        var title = GuideRow("GuideHeading", 33);
        BookLine(title,"GuideTitle",L("Hotel handbook","经营手册"),0,32,3,128,21,BookInk,true);
        BookLine(title,"GuideDay", L("Paused   ·   Day ","已暂停   ·   第 ") + Sim.Clock.CurrentDay + L("", " 天"),
            0,32,186,4,14,BookMuted,false,true);
        var tabs = GuideRow("GuideTopics", 46);
        for (int i = 0; i < topics.Length; i++)
        {
            var topic = (Guide)i;
            var button = CreateButton("Guide" + topic,tabs,out var box,out var text,topics[i],
                topic == g ? Teal : BookPaper,()=>ShowGuide(topic));
            SetAnchors(box,new Vector2(i*.25f,0),new Vector2((i+1)*.25f,1),new Vector2(2,0),new Vector2(-2,0));
            text.color = topic == g ? BookPaper : BookInk;
            FitLine(text,11,16);
            button.GetComponent<Outline>().enabled = false;
        }
        string start;
        switch (g)
        {
            case Guide.Map:
                Step(1,L("Floor   ›   Room map","楼层   ›   按房号找房间"),
                    L("Pick a room number. Tap Above to see the whole room, then Full floor to see its neighbours.",
                      "选房号后点「俯视房间」看全貌，再点「整层」看周围。经营视角下经理留在原地。"));
                Step(2,L("Rotate button 90°   ·   Camera buttons 45°","点「旋转」转 90°   ·   「镜头」内每次 45°"),
                    L("Hold Q / E, right-drag or twist to turn freely. Drag to pan. Pinch or scroll to zoom.",
                      "按住 Q 或 E 连续转动。右键拖动或双指旋转可自由调角度。拖动平移，滚轮或双指缩放。"));
                Step(3,L("Bell   ›   Reception   /   H","铃铛「前台」或 H   ·   回到柜台"),
                    L("In Walk mode use the floor map to walk to a door. Press Play if paused. The bell walks you back.",
                      "经营视角下直接回前台。「亲自走动」时经理会走回去，暂停时点「继续」才出发。"));
                start = L("Open room map","打开客房平面图");
                break;
            case Guide.Money:
                Step(1,L("Map   ·   Check the entire hotel","顶部「房态」  ·  看全店进度"),
                    L("Compare rooms ready to sell, in service and in ruins. Daily profit is a forecast. Tap cash to see costs.",
                      "看可入住、待复原、已翻新和预计日利润。点左上角现金看成本。待结房费还不能花。"));
                Step(2,L("Collect receipts next morning","昨日账本   ›   收付款   ›   收取回款"),
                    L("Net receipts enter the safe at close. Collect to spend. Wages and loan payments can use the safe directly.",
                      "打烊后的净回款进保险箱。点收取，手头现金增加就能花。发薪、还贷可直接用保险箱。"));
                Step(3,L("Statement   ·   Review","利润明细   ·   经营回顾"),
                    L("Profit includes fees, wages and interest. Principal payments change cash. Review shows tips, claims and awards.",
                      "利润已扣佣金、工资和利息。还本金影响现金。去「经营回顾」查小费、事件和章节奖励。"));
                start = L("Open hotel overview","查看全店房态");
                break;
            case Guide.Rooms:
                Step(1,L("Map   ›   Ruins","房态   ›   待复原   ›   点房号"),
                    L("Free clearing uses housekeeping time. Paid work needs materials and days. Review the quote first.",
                      "免费清废占用保洁人手。要加快复原，可查看付费工程的材料、工期和报价。"));
                Step(2,L("In service does not mean ready","完工后   ·   打扫和验房"),
                    L("A tidy, inspected room can be sold. Repairs keep wear. A full refit can replace worn furniture.",
                      "修好就计入可运营，打扫验房后才可入住。维修保留磨损，翻新可换新。按实际品质定价。"));
                Step(3,L("Design room   ·   Aim for 8 points","设计客房   ·   试做一间 8 分特色房"),
                    L("Preview furniture and finishes for free. Save up to four plans. Host a paying guest to prove the design.",
                      "点「设计客房」试摆家具、墙地面和灯光。预览免费，可存四份方案。布置后要接客结一晚房费。"));
                start = L("Find ruined rooms","找待复原的房间");
                break;
            default:
                Step(1,L("Enter   ›   Choose a room for Ms Lin","进入酒店   ›   林女士 · 亲自接待"),
                    L("Tap her invitation near the bottom, or the goal at the top. Read her request before choosing a key.",
                      "点底部林女士的邀请，或顶部「开门第一步」。先看她想住什么房，再比较钥匙。"));
                Step(2,L("Give a key   ·   Check the receipt","交钥匙   ·   看小费到账"),
                    L("Match her request for an instant tip. The room bill is settled at close. Staff serve other guests.",
                      "选好房号点「交钥匙」。符合心愿就有小费，手头现金马上增加。房费等打烊后再结。"));
                Step(3,L("Next morning   ›   Collect","次晨   ›   收取回款"),
                    L("Keep reception and cleaning staffed. Collect safe receipts in the ledger, reserve wages and check the loan.",
                      "开门后员工会接待、打扫。次晨在「昨日账本」点「收取回款」，看现金增加，再发工资、还本期。"));
                start = Sim.HasPersonalCheckIn() ? L("Review key options","查看选房  ·  暂不交钥匙") : L("See arrival plan","查看到店预报");
                break;
        }
        var note = GuideRow("GuideNote", 26);
        BookLine(note,"GuideHint",morning ? L("Settle yesterday's ledger before opening.", "现在是清晨，先看昨天的账。")
            : L("Opens paused. Use Play when ready.", "打开后营业时间暂停，准备好再点「继续」。"),
            0,26,3,3,14,BookMuted);
        var footer = GuideRow("GuideActions",53);
        CreateButton("GuideBack",footer,out var back,out var backText,L("Back to menu","返回菜单"),BookPaper,()=>ShowSessionMenu("main"));
        SetAnchors(back,Vector2.zero,new Vector2(.385f,1),Vector2.zero,new Vector2(-5,0));
        FitLine(backText,12,16);
        backText.color = BookInk;
        CreateButton("GuideTry",footer,out var play,out var playText,morning ? L("Open ledger","查看昨日账本") : start,
            Teal,()=>TryGuide(g, morning));
        SetAnchors(play,new Vector2(.385f,0),Vector2.one,new Vector2(5,0),Vector2.zero);
        FitLine(playText,12,16);

        // The same content fits on a phone in portrait or landscape without scrolling.
        SetAnchors(_menuCard,new Vector2(.04f,.035f),new Vector2(.96f,.035f),Vector2.zero,new Vector2(0,536));
    }

    private RectTransform GuideRow(string name, float height)
    {
        var row = CreateRect(name,_sessionContent);
        row.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
        return row;
    }

    private void Step(int n, string title, string detail)
    {
        var row = GuideRow("GuideStep" + n, 89);
        var badge = CreatePanel("Step",row,BookInk);
        SetAnchors(badge,Vector2.up,Vector2.up,new Vector2(1,-40),new Vector2(37,-4));
        BookLine(badge,"Number",n.ToString(),0,35,0,0,18,Hex("#FFDD93"),true).alignment = TextAlignmentOptions.Center;
        BookLine(row,"StepTitle",title,0,30,49,4,16,BookInk,true);
        var body = CreateText("StepBody",row,14,BookMuted,TextAlignmentOptions.TopLeft,false);
        SetAnchors(body.rectTransform,Vector2.zero,Vector2.one,new Vector2(49,5),new Vector2(-4,-32));
        body.textWrappingMode = TextWrappingModes.Normal;
        body.enableAutoSizing = true;
        body.fontSizeMin = 12;
        body.fontSizeMax = 14.5f;
        body.text = detail;
        BookDivider(row,49);
    }

    private void TryGuide(Guide page, bool morning)
    {
        if (_sessionMenu == null || !_sessionMenu.gameObject.activeSelf || _guide != page) return;
        HotelSessionState.Current.tutorialCompleted = true;
        CloseSessionMenu();
        if (morning) return;
        if (_speed > 0) _sceneResumeSpeed = _speed;
        _skipTargetMinute = -1;
        SetSpeed(0);
        _tryGuide = page;
    }

    // Wait for the scene to bind its clock and first guests. Let urgent
    // notices take precedence over opening the requested page.
    private void OpenGuideDestination()
    {
        if (!_tryGuide.HasValue) return;
        var bridge = HotelSimSceneBridge.Instance;
        if (bridge == null || bridge.IsSuspended || bridge.NeedsBeginDay) return;
        var page = _tryGuide.Value;
        _tryGuide = null;
        if (page == Guide.Map) OpenSceneNavigator();
        else if (page == Guide.Welcome)
        {
            if (Sim.HasPersonalCheckIn()) OpenKeyService();
            else OpenReadiness();
        }
        else
        {
            OpenHotelBoard();
            if (_ledgerOpen && page == Guide.Rooms) PaintBoard(5);
        }
    }
}
