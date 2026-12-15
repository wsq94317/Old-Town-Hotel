using UnityEngine;
using UnityEngine.UI;

public sealed partial class WorldManagementHud
{
    private void BuildPortfolioChoices()
    {
        AddSection(L("Daily net   ", "每日净回款   ") + BookSigned(HotelEmpireProgress.IncomeForDay(Sim.Clock.CurrentDay)),
            L("Price on the left, daily net on the right. Tap for terms.",
                "左为收购价，右为扣除运营费后的日净回款。点选查看收购条件。"));
        foreach (var site in HotelDistrictCatalog.Sites)
        {
            if (site.IsHome) continue;
            bool owned = HotelEmpireProgress.IsOwned(site.Id);
            bool unlocked = HotelEmpireProgress.IsUnlocked(site);
            var kind = HotelEmpireProgress.KindAt(site.Id);
            int net = owned ? HotelEmpireProgress.IncomeAt(site.Id, Sim.Clock.CurrentDay)
                : HotelEmpireProgress.GrossOf(kind) - HotelEmpireProgress.UpkeepOf(kind);
            CreateButton("Compare_" + site.Id, _drawerContent, out var rect, out var label,
                "", BookPaper, () => { _empireSelectedSite = site.Id; OpenEmpireMap(); });
            label.gameObject.SetActive(false);
            rect.gameObject.AddComponent<LayoutElement>().preferredHeight = 62;
            BookLine(rect, "Name", L(site.EnglishName, site.Name)
                + (owned ? "" : "   " + BookAmount(site.Price)), 4, 28, 12, 127, 15, BookInk, true);
            BookLine(rect, "Net", BookSigned(net) + L("/day","/日"), 4, 28, 144, 29, 16, Teal, true, true);
            string state = owned ? L("Operating","已托管") : !unlocked ? L("Locked","待解锁")
                : Sim.Cash >= site.Price ? L("Available","可收购") : L("Short ", "还差 ") + BookAmount(site.Price - Sim.Cash);
            BookLine(rect, "Status", state
                + (kind == PortfolioHotelKind.Resort ? L("  ·  seasonal","  ·  淡旺季浮动") : ""),
                30, 25, 12, 26, 13, BookMuted);
            var arrow = Glyph(rect,"chevron",Teal,Vector2.right,Vector2.one);
            SetAnchors(arrow.rectTransform, new Vector2(1,.5f), new Vector2(1,.5f),
                new Vector2(-24,-9),new Vector2(-6,9));
        }
        AddActionButton(L("District map", "返回街区地图"), OpenEmpireMap, Teal, true);
    }

    private FurnitureSlot _viewSlot;
    private void OpenInvestmentPage(int page)
    {
        _tab = DeskTab.Assets;
        _editingRoom = _empireMapOpen = false;
        ChangePage(page);
        SetDrawerOpen(true);
    }

    private void BuildAssetsDesk()
    {
        int n = RoomSelection.Selected;
        if (_editingRoom && n > 0 && Sim.Rooms.Contains(n))
        {
            var room = Sim.Rooms.At(n);
            _drawerTitle.text = L("Room ", "客房 ") + n;
            if (Sim.Clearing.IsClearing(n) || (_workOrderRoom == n && room.state != RoomSimState.Ruined && !Sim.Renovations.IsRenovating(n)))
            {
                _workOrderRoom = n;
                SetPages(_investmentPage, Sim.Clearing.IsClearing(n) ? L("Work order", "复原工单")
                    : L("Room service", "服务工单"), L("Supplies", "材料仓库"));
                if (_investmentPage == 1) { BuildMaterials(); return; }
                if (!BuildWorkReview(room)) BuildOpeningOrder(room);
                return;
            }
            if (room.state == RoomSimState.Ruined || Sim.Renovations.IsRenovating(n))
            {
                if (_investmentPage > 1) _investmentPage = 0;
                SetPages(_investmentPage, L("Restoration", "恢复营业"), L("Materials", "材料仓库"));
                if (_investmentPage == 1) { BuildMaterials(); return; }
            }
            else
            {
                SetPages(_investmentPage, L("Work","工程"), L("Rate","挂牌"), L("Packages","套装"), L("Fittings","单件家具"));
                if (_investmentPage == 1) { BuildRoomPriceBands(room); return; }
                if (_investmentPage == 2)
                {
                    AddActionButton(L("Design this room in 3D", "进入三维客房工作室"),
                        () => OpenRoomStudio(n), Teal, true);
                    BuildRoomPackages(room);
                    return;
                }
                if (_investmentPage == 3) { BuildFurnitureConfiguration(room); return; }
            }
            if (!BuildWorkReview(room)) BuildSelectedRoomPlans(room);
            return;
        }
        _editingRoom = false;
        SetPages(_investmentPage, L("Facilities","设施"), L("Stock","材料"),
            L("Renovate","楼层装修"), L("Hotels","分店对比"));
        if (_investmentPage == 1) { BuildMaterials(); return; }
        if (_investmentPage == 2) { BuildBatchRenovation(); return; }
        if (_investmentPage == 3) { BuildPortfolioChoices(); return; }

        if (Sim.CanExpandHotel) AddGrowthOffer();
        else if (Sim.AwaitingRoomSales) SalesProgress(false);
        AddSection(L("Guest facilities", "本店扩建"),
            HotelFloorPlan.Floors <= FacilitySystem.GymFloor
            ? L("Finish chapters to grow. The gym opens for investment at 40 rooms.",
                "完成经营章节可扩建旅店。达到 40 间规模后可投资健身房。")
            : L("Prestige ", "当前威望 ") + ManagerReputation.Prestige
            + L("  ·  Review the cost before you build.", "  ·  点选可建项目核对开支。"));
        BuildFacilityRow(HotelBusinessKind.Gym, L("Gym","健身房"), FacilitySystem.GymFloor, FacilitySystem.GymCost, 0);
        BuildFacilityRow(HotelBusinessKind.Casino, L("Casino","赌场"), FacilitySystem.CasinoFloor,
            FacilitySystem.CasinoCost, FacilitySystem.CasinoPrestigeReq);
        BuildFacilityRow(HotelBusinessKind.Pool, L("Rooftop pool","屋顶泳池"), FacilitySystem.PoolFloor,
            FacilitySystem.PoolCost, FacilitySystem.PoolPrestigeReq);
        AddActionButton(L("Back to district map", "返回街区地图"), OpenEmpireMap, Teal, true);
    }

    private void BuildMaterials()
    {
        int cost = Sim.Materials.PriceFor(10);
        bool space = Sim.MaterialsThatFit(10) >= 10;
        AddSection(L("Stock ", "材料库存 ") + Sim.Materials.Stock + " / " + Sim.Warehouse.Capacity,
            !space ? L("Make room for ten units before restocking.", "空位不足十份。先消耗库存或扩建仓库。")
            : L("Unpaid wages ", "尚需预留工资 ") + BookAmount(Sim.Payroll.Owed));
        AddActionButton(L("Buy 10 units   ", "购买 10 份材料   ") + BookAmount(cost),
            BuyMaterials, Teal, Sim.Cash >= cost && space);
        BuildWarehouseExpansion();
    }

    private void BuildFacilityRow(HotelBusinessKind kind, string name, int floor, int price, int prestige)
    {
        if (floor >= HotelFloorPlan.Floors) return;
        bool open = FacilitySystem.FloorAccessible(floor);
        string title = (floor+1) + "F   " + name + "   ·   " + (open ? L("Open","已开放") : BookAmount(price));
        string detail = FacilityImpactText(kind);
        if (open)
        {
            AddPlanButton(title, detail + L("\nVisit this floor","\n前往查看"), () => {
                SetDrawerOpen(false);
                ViewSceneFloor(floor);
            }, Teal, true);
            return;
        }
        bool qualified = ManagerReputation.Prestige >= prestige;
        bool affordable = Sim.Cash >= price;
        string status = !qualified ? L("Requires prestige ", "需威望 ") + prestige : "";
        if (!affordable)
            status += (qualified ? "" : "  ·  ") + L("Short ", "还差 ") + BookAmount(price - Sim.Cash);
        if (status.Length > 0)
        {
            AddInfoCard(title, detail + "\n" + status, Slate, 84);
            if (_facilityQuote == floor) _facilityQuote = -1;
            return;
        }
        if (_facilityQuote != floor)
        {
            AddPlanButton(title, detail + L("\nReview expansion", "\n查看扩建报价"),
                () => { _facilityQuote = floor; ForceDrawerRefresh(); }, Teal, true);
            return;
        }
        AddInfoCard(title, detail + L("\nCash remaining ", "\n扩建后现金 ") + BookAmount(Sim.Cash - price)
            + L("  ·  wages due ", "  ·  待付工资 ") + BookAmount(Sim.Payroll.Owed), Gold, 90);
        AddActionButton(L("Build ", "确认扩建") + name + "   " + BookSigned(-price), () => {
            if (_facilityQuote != floor || FacilitySystem.FloorAccessible(floor)) return;
            _facilityQuote = -1;
            UnlockFacility(floor);
        }, Teal, true);
        AddActionButton(L("Cancel","取消扩建"), () => { _facilityQuote = -1; ForceDrawerRefresh(); }, Paper, true);
    }

    private string PropertyName(PortfolioHotelKind kind) => kind == PortfolioHotelKind.Business
        ? L("BUSINESS HOTEL", "商务酒店") : kind == PortfolioHotelKind.Resort
        ? L("RESORT HOTEL", "度假酒店") : kind == PortfolioHotelKind.Legacy
        ? L("EXISTING PROPERTY", "既有物业") : L("VALUE HOTEL", "平价旅馆");

    private string FacilityImpactText(HotelBusinessKind kind)
    {
        switch (kind) {
            case HotelBusinessKind.Gym: return L("Business guest satisfaction +0.04 · upkeep $25/day. No guaranteed direct income.",
                "商务客满意度 +0.04 · 维护费 $25/日；不承诺直接营收。");
            case HotelBusinessKind.Casino: return L("Night session may gain or lose money · upkeep $50/day. Delegation skips gambling.",
                "夜场可能赚钱或亏钱 · 维护费 $50/日；离线托管不参与赌博。");
            case HotelBusinessKind.Pool: return L("VIP/party guest satisfaction +0.05 · upkeep $40/day. Party incidents remain possible.",
                "VIP/派对客满意度 +0.05 · 维护费 $40/日；仍可能发生派对事件。");
            default: return L("Bar receipts: $8 per occupied room at the evening service.", "酒吧晚市：每间在住房带来 $8 回款。");
        }
    }
}
