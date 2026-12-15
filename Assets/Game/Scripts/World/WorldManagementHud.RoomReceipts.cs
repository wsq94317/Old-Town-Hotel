using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class WorldManagementHud
{
    private const int RoomsPerReceiptPage = 5;
    private int _receiptPage = -1, _receiptRoom;
    private bool _showProjectNights;

    private static string ProjectKeys(List<int> numbers)
    {
        numbers.Sort();
        return numbers.Count <= 5 ? RoomRanges(numbers)
            : RoomRanges(numbers.GetRange(0, 4)) + L(" and ", " 等 ") + (numbers.Count - 4) + L(" more", " 间");
    }

    private static string WorkInvoice(RoomReceipts row) =>
        row.staffCleared ? L("Free clearing", "免费清废")
        : !row.paidKnown ? L("Invoice unavailable", "无原始付款记录")
        : L("Paid ", "工程实付 ") + BookAmount(row.workPaid);

    private static string ProjectProgress(RoomReceipts row)
    {
        if (!row.paidKnown || row.staffCleared)
            return row.nights == 0 ? L("Awaiting a first stay", "等待首笔房费")
                : L("First sale on day ", "首住结账 · 第 ") + row.firstDay + L("", " 天");
        if (row.Covered) return L("Bill covered on day ", "房费已抵工程款 · 第 ") + row.coveredDay + L("", " 天");
        return BookAmount(row.Left) + L(" left to cover", " 待抵工程款");
    }

    private static string RoomListed(RoomReceipts row) =>
        L("At handover  ", "交付挂牌  ") + (row.listedRate != row.beforeRate
            ? BookAmount(row.beforeRate) + " → " : "") + BookAmount(row.listedRate) + L("/night", "/晚");

    private static string RoomReceiptsLine(RoomReceipts row) =>
        row.nights + L(row.nights == 1 ? " night " : " nights ", " 晚房费 ") + BookAmount(row.sales)
        + L("  −  fees ", "  −  佣金 ") + BookAmount(row.fees)
        + (row.refunds > 0 ? L("  −  refunds ", "  −  退款 ") + BookAmount(row.refunds) : "");

    private static string RoomReceiptsTitle(RoomReceipts row) =>
        row.room + L("    ·    Day ", " 房    ·    第 ") + row.finishedDay
        + L(row.restored ? " restored" : " renovated", row.restored ? " 天复原" : " 天翻新")
        + "    ·    " + WorkInvoice(row);

    private void MorningProjects(int day)
    {
        var changes = new List<RoomReceipts>();
        var handed = new List<int>();
        var sold = new List<int>();
        var paidOff = new List<int>();
        int firstNet = 0, low = int.MaxValue, high = 0;
        foreach (var row in Sim.ProjectReceipts)
        {
            bool handover = row.finishedDay == day;
            bool first = row.firstDay == day;
            bool covered = row.coveredDay == day && row.Covered;
            if (!handover && !first && !covered) continue;
            changes.Add(row);
            if (handover)
            {
                handed.Add(row.room);
                low = Mathf.Min(low, row.listedRate);
                high = Mathf.Max(high, row.listedRate);
            }
            if (first) { sold.Add(row.room); firstNet += row.FirstReceipt; }
            if (covered) paidOff.Add(row.room);
        }
        if (changes.Count == 0) return;
        var lines = new List<string>();
        if (handed.Count > 0)
            lines.Add(L("Delivered  ", "交付  ") + ProjectKeys(handed) + L("   ·   Listed ", "   ·   挂牌 ")
                + BookAmount(low) + (high == low ? "" : "–" + BookAmount(high)) + L("/night", "/晚"));
        if (sold.Count > 0)
            lines.Add(L("First receipts  ", "首笔回款  ") + ProjectKeys(sold) + "   ·   " + BookSigned(firstNet));
        if (paidOff.Count > 0)
            lines.Add(L("Work paid for by room sales  ", "房费已抵工程款  ") + ProjectKeys(paidOff));

        // A single growing slip on the payment page. Individual room amounts
        // expand below it, without moving the settlement controls.
        float height = 64 + lines.Count * 24;
        var item = ReportRow("HandoverSummary", height);
        CreateButton("ReviewRoomReturns", item, out var card, out var blank, "", BookInk, () =>
        {
            _showProjectNights = !_showProjectNights;
            _morningStateKey = "";
            ForceAllRefresh();
        });
        blank.gameObject.SetActive(false);
        SetAnchors(card, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var gold = Hex("#FFD990");
        BookLine(card, "Title", L("Room milestones", "客房里程碑"), 4, 27, 14, 116, 16, gold, true);
        BookLine(card, "More", _showProjectNights ? L("Hide   −", "收起   −") : L("Details   +", "逐间明细   +"),
            4, 27, 240, 14, 14, BookPaper, true, true);
        for (int i = 0; i < lines.Count; i++)
            BookLine(card, "Update" + i, lines[i], 31 + 24 * i, 24, 14, 14, 16, BookPaper, true);
        string note = sold.Count + paidOff.Count > 0
            ? L("After fees and refunds. Safe overflow is separate.", "已扣佣金和已批退款。保险箱溢出损失另计。")
            : L("After opening, visit Rates › Window to feature a room.", "开门后到「房价 › 推荐房」向散客推荐。");
        BookLine(card, "Note", note, height - 29, 24, 14, 14, 13, Hex("#DCDEBD"));
        if (!_showProjectNights) return;
        int shown = 0;
        foreach (var row in changes)
        {
            if (++shown > RoomsPerReceiptPage) break;
            var line = ReportRow("RoomReturn" + row.room, 79);
            BookLine(line, "Name", RoomReceiptsTitle(row), 2, 24, 4, 8, 15, BookInk, true);
            string status = row.nights == 0 ? RoomListed(row) : RoomReceiptsLine(row);
            BookLine(line, "Sale", status, 26, 23, 4, 5, 14, BookMuted);
            BookLine(line, "Progress", ProjectProgress(row), 49, 24, 4, 124, 14, Teal, true);
            BookLine(line, "Amount", BookSigned(row.Received), 49, 24, 205, 6, 16,
                row.Received < 0 ? Coral : Teal, true, true);
            BookDivider(line);
        }
        var hint = ReportRow("ProjectCredits", 42);
        BookLine(hint, "Location", L("All rooms after opening   /   Hotel › Money › Room receipts",
            "开门后在「酒店 › 收支 › 客房回款」查看全部记录"), 3, 32, 5, 4, 13, BookMuted, true);
    }

    private void ChangeReceiptPage(int page, int room = 0)
    {
        _receiptPage = page;
        _receiptRoom = room;
        _drawerScrollReset = true;
        ForceDrawerRefresh();
    }

    private void AddRoomReceiptsLink()
    {
        int count = Sim.ProjectReceipts.Count;
        if (count == 0) return;
        BatchButton("OpenRoomReturns", L("Room receipts    ·    ", "客房回款    ·    ")
            + NumberOfRooms(count) + "    ›", () => ChangeReceiptPage(0), Teal);
    }

    private void RoomReceiptBreakdown(RoomReceipts row)
    {
        AddSection(RoomReceiptsTitle(row), RoomListed(row));
        AddInfoCard(L("Room receipts  ", "累计回款  ") + BookSigned(row.Received),
            RoomReceiptsLine(row) + "\n" + ProjectProgress(row), row.Covered ? Gold : Teal, 94);
        if (row.paidKnown && row.workPaid > 0)
        {
            float covered = Mathf.Clamp01(row.Received / (float)row.workPaid);
            var track = CreatePanel("WorkRecoveryTrack", _drawerContent, BookRule);
            track.gameObject.AddComponent<LayoutElement>().preferredHeight = 11;
            var fill = CreatePanel("WorkRecovery", track, row.Covered ? Gold : Teal);
            SetAnchors(fill, Vector2.zero, new Vector2(covered,1), Vector2.zero, Vector2.zero);
        }
        if (row.firstDay > 0)
        {
            string history = L("First night, day ", "首笔 · 第 ") + row.firstDay + L("   ", " 天   ") + BookSigned(row.FirstReceipt);
            if (row.nights > 1)
                history += L("\nLatest night, day ", "\n最近 · 第 ") + row.lastDay + L("   ", " 天   ") + BookSigned(row.LatestReceipt);
            AddInfoCard(L("After channel fees and refunds", "扣佣和已批退款后"), history, Ink, 88);
        }
        int n = row.room;
        string next = Sim.TryGetActiveStay(n, out var stay)
            ? L("Locked for tonight  ", "今晚锁价  ") + BookAmount(stay.nightlyRate)
                + L("  ·  pending", "  ·  尚未结算")
            : L("Listed today  ", "今日挂牌  ") + BookAmount(TodayRate(Sim.Rooms.At(n).tier))
                + L("/night  ·  no open bill", "/晚  ·  暂无待结房费");
        AddInfoCard(next, L("Latest project only. Receipts include existing bookings. Wages, interest and repairs are separate.",
            "仅统计最近一次工程交付后的房费，含旧订单。工资、利息和维修另计。"), Ink, 90);
        if (Sim.FirstSalePriority(n))
            AddInfoCard(L("First sale priority", "首单优先"),
                L("For budget guests, staff favour this room over similar old rooms until its first paid night. No discount.",
                    "经济客订老房，条件相近时前台会优先安排这间房。结算首晚后结束，不额外打折。"), Teal, 90);
        SpecialLink(n);
        BatchButton("VisitReceiptRoom", L("Visit room ", "查看房间 ") + n, () => VisitLetterRoom(n), Teal);
        BatchButton("BackToRoomReturns", L("Back to all receipts", "返回回款列表"),
            () => ChangeReceiptPage(_receiptPage), Ink);
    }

    private void BuildRoomReceiptBook()
    {
        var all = Sim.ProjectReceipts;
        var entry = Sim.ReceiptsFor(_receiptRoom);
        if (entry != null && Sim.Rooms.Contains(entry.room)) { RoomReceiptBreakdown(entry); return; }

        int pages = Mathf.Max(1, (all.Count + RoomsPerReceiptPage - 1) / RoomsPerReceiptPage);
        _receiptPage = Mathf.Clamp(_receiptPage, 0, pages - 1);
        int income = 0, covered = 0, live = 0;
        foreach (var row in all)
        {
            income += row.Received;
            if (row.Covered) covered++;
            if (row.paidKnown && row.workPaid > 0) live++;
        }
        AddSection(L("Room receipts    ", "客房累计回款    ") + BookSigned(income),
            L("Since each room’s last handover. Fees and refunds deducted. Running costs and safe overflow are separate.",
                "逐间统计最近一次交付后的房费，已扣佣金和已批退款。工资和保险箱溢出损失另计。")
            + (live > 0 ? L("\nWork bills covered   ", "\n房费已抵工程款   ") + covered + "/" + live : ""));
        if (pages > 1)
        {
            var buttons = CreateEmployeeActionRow();
            BatchChoice(buttons, "PreviousReceipts", L("Previous", "上一页"), () => ChangeReceiptPage(_receiptPage-1),
                false, _receiptPage > 0);
            BatchChoice(buttons, "ReceiptPages", (_receiptPage+1) + " / " + pages, () => {}, true, false);
            BatchChoice(buttons, "NextReceipts", L("Next", "下一页"), () => ChangeReceiptPage(_receiptPage+1),
                false, _receiptPage+1 < pages);
        }
        for (int i = 0; i < RoomsPerReceiptPage; i++)
        {
            int index = all.Count - 1 - _receiptPage * RoomsPerReceiptPage - i;
            if (index < 0) break;
            var row = all[index];
            if (!Sim.Rooms.Contains(row.room)) continue;
            AddPlanButton(RoomReceiptsTitle(row),
                L("Received  ", "累计回款  ") + BookSigned(row.Received) + "    ·    " + ProjectProgress(row),
                () => ChangeReceiptPage(_receiptPage, row.room), row.Covered ? Gold : Teal, true, true);
            _drawerContent.GetChild(_drawerContent.childCount - 1).name = "ReceiptRoom" + row.room;
        }
        BatchButton("ReturnCashBook", L("Back to hotel accounts", "返回全店收支"), () => ChangeReceiptPage(-1), Ink);
    }
}
