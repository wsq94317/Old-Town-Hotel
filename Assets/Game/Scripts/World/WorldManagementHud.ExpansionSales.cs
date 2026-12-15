using UnityEngine;
using UnityEngine.UI;

public sealed partial class WorldManagementHud
{
    private int OccupiedRoomSales()
    {
        var f = _economySnapshot.Tonight;
        return f.Closed ? 0 : Mathf.Max(0,f.Contract + f.GuestAdjustment - (f.CurrentFees-Sim.CommissionToday));
    }

    private string RoomSalesBalance()
    {
        var sales = Sim.PropertySales;
        return L("Room sales after fees  ", "扣佣房费  ") + BookAmount(sales.total) + " / " + BookAmount(sales.Goal);
    }

    private string SalesObjective()
    {
        var sales = Sim.PropertySales;
        return L("Sell ", "房费还差 ") + BookAmount(sales.Remaining)
            + L(" more to reach ", " · 扩建至 ") + NumberOfRooms(HotelGrowth.RoomCount(Sim.NextHotel));
    }

    private void SalesProgress(bool morning)
    {
        var sales = Sim.PropertySales;
        if (sales.Goal <= 0) return;
        int estimate = morning ? 0 : OccupiedRoomSales();
        bool met = sales.Remaining == 0;
        bool recent = sales.lastDay == Sim.Clock.CurrentDay - 1 && sales.lastDay > 0;
        string area = Sim.Scale == HotelScale.Townhouse ? L("Third floor", "新开三楼") : L("New wings","新增两翼");
        Color mint = Hex("#AFE0C6"), amber = Hex("#FFD381");
        var panel = CreatePanel("ExpansionSales",morning ? _morningContent : _drawerContent,BookInk);
        panel.gameObject.AddComponent<LayoutElement>().preferredHeight = 163;
        string heading = met ? L("Sales target reached","房费达标") :
            L("Grow to ", "扩建至 ") + NumberOfRooms(HotelGrowth.RoomCount(Sim.NextHotel));
        BookLine(panel,"SalesTitle",heading,8,26,16,146,17,BookPaper,true);
        BookLine(panel,"SalesGap",met ? PropertyTitle(Sim.Scale)
            : L("Still need ", "还差 ") + BookAmount(sales.Remaining),8,26,189,16,16,amber,true,true);
        BookLine(panel,"RoomSales",RoomSalesBalance(),34,36,16,16,21,amber,true);
        var track = CreatePanel("SalesTrack",panel,Hex("#48635D"));
        SetAnchors(track,Vector2.up,Vector2.one,new Vector2(16,-84),new Vector2(-16,-74));
        void Bar(string id,int amount,Color colour)
        {
            if (amount <= 0) return;
            var fill = CreatePanel(id,track,colour);
            SetAnchors(fill,Vector2.zero,new Vector2(Mathf.Min(1,amount/(float)sales.Goal),1),Vector2.zero,Vector2.zero);
        }
        if (!met && estimate>0) Bar("InHouse",sales.total+estimate,mint);
        Bar("Settled",sales.total,amber);
        string row = sales.nights + L(" paid nights", " 个已结房晚") + "    ·    "
            + area + L(" contributed ", "贡献 ") + BookAmount(sales.newWing);
        BookLine(panel,"WingTotal",row,88,24,16,16,14,BookPaper);
        string change = morning && recent
            ? L("Last night ", "昨晚 ") + BookSigned(sales.lastTotal) + "    ·    " + area + " " + BookSigned(sales.lastWing)
            : morning ? L("First sales count at tonight's close.","今晚打烊开始累计房费。")
            : L("Current guests est. ", "在住预计 ") + BookSigned(estimate)
                + L("   ·   Settles at close", "   ·   打烊后计入");
        BookLine(panel,"NightSales",change,111,23,16,16,14,mint,true);
        string hint = !morning && !met && estimate >= sales.Remaining
            ? L("On track. Sales count only when billed tonight.","预计达标。打烊结账后才会计入扩店进度。")
            : met ? Sim.ExpansionSafeClaimed ? L("The safe is upgraded. You can expand.","保险箱已扩容，可以接管新楼。")
            : Sim.CanClaimChapter ? L("Claim the safe upgrade to unlock the next hotel.","领取保险箱扩容后即可扩建。")
            : L("Pass the room inspection and claim the safe.","再通过客房验收并领取扩容。")
            : Sim.ExpansionSafeClaimed ? L("Safe upgraded. Only room sales remain.","保险箱已扩容。继续累计全店房费即可扩建。")
            : L("Both the safe upgrade and room sales count.","领取扩容、全店房费达标，两项完成后扩建。");
        BookLine(panel,"NextStep",hint,133,23,16,16,14,BookPaper);
    }

    private void SalesActions()
    {
        GroupLink();
        if (Sim.HasPersonalCheckIn())
            BatchButton("SalesDesk",L("Welcome a guest   ›","去前台分房   ›"),() => {
                SetDrawerOpen(false);
                OpenKeyService();
            },Teal);
        else
        {
            Sim.ReadVisits(_guestNotes);
            Sim.ReadSpecials(_windowRooms);
            if (_guestNotes.Count>0)
            {
                var request = _guestNotes[0];
                BatchButton("SalesVisit",request.before.room + L("  ·  Recover up to "," 房回访  ·  最多挽回 ")
                    + BookAmount(request.bestNet-request.before.Net),() => OpenGuestNotes(request.before.room),Teal);
            }
            else if (_windowRooms.Count>0 && Sim.Special.room==0)
                BatchButton("SalesWindow",L("Recommend a room to walk-ins","给散客推荐一间房"),() => OpenWindowSpecials(),Teal);
        }
        if (Sim.ActiveStayCount>0)
            BatchButton("SalesBills",L("Check tonight's room bills","核对在住房费"),() => {
                OpenFinancials();
                ShowBills(false,false,0);
            },Ink);
        else BatchButton("SalesAccounts",L("Check today's arrivals and staffing","查看到店与接待情况"),OpenFinancials,Ink);
    }
}
