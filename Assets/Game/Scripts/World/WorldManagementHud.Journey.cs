using UnityEngine;

public sealed partial class WorldManagementHud
{
    public static void NotifyMessage(string message)
    {
        if (ActiveInstance != null) ActiveInstance.ShowToast(message);
    }
    private enum GoalPage { Today, Route, History, Journey, Payroll, Contract }
    private GoalPage _goalPage;

    private void ShowGoalPage(GoalPage page)
    {
        _goalPage = page;
        _drawerScrollReset = true;
        ForceDrawerRefresh();
    }

    private int _seenJourneyStage = -1;
    private int _seenRestorations = -1;
    private int _seenRenovations = -1;

    private string JourneyTitle(int stage)
    {
        switch (stage) {
            case 0: return Sim.HasPersonalCheckIn() ? L("Welcome Ms Lin", "接待林女士，办好第一单")
                : L("Prepare for your first guest", "准备接待第一位客人");
            case 1: return L("COLLECT YOUR FIRST RECEIPTS", "收取第一笔营业回款");
            case 2: return L("BRING A DERELICT ROOM BACK", "让第一间破败房重新营业");
            case 3: return L("RENOVATE OR HOST A SIGNATURE STAY", "完成翻新或特色房首住");
            case 4: return L("THREE PROFITABLE DAYS", "连续三个营业日盈利");
            default: return ChapterName();
        }
    }

    private string JourneyHint(int stage)
    {
        switch (stage) {
            case 0:
                if (Sim.PendingOverbookings.Count > 0) return L("Resolve the room shortage at the desk.", "有客人缺房，先在前台安排");
                if (Sim.HasPersonalCheckIn())
                    return Sim.Postcard.invited
                        ? L("First stay today. On her return: ", "今天先办初住，回访再住 ") + Sim.Postcard.targetRoom
                        : L("Match for +$", "选对房小费 +$") + Sim.MatchingTip(0) + L(" · room bill tonight", "  ·  房费打烊结算");
                if (Sim.Rooms.SellableCount == 0)
                    return L("Prepare an empty room first.", "没有空房，先整备一间客房");
                return L("Check the desk. Staff can handle arrivals too.", "查看前台情况，员工也会自动接待");
            case 1: return L("Collect at close. Reserve wages.", "打烊收款，记得预留工资");
            case 2: return L("Compare free clearing and paid work.", "免费清废或付费复原，再清洁验房");
            case 3: return L("Renovate or sell a design rated 8+.", "完成工程或让设计评分达 8 的客房结一晚账");
            case 4: return L("Cover wages, expenses and interest.", "覆盖工资、佣金、维护和利息");
            default: return Sim.AllChaptersDone ? L("Review the checklist.", "查看重开清单") : ChapterCounts();
        }
    }

    private void RefreshJourneyGoal()
    {
        if (Sim.NeedsRecovery || Sim.CanClaimChapter) { RefreshHotelChapter(); return; }
        if (LetterPinned && Sim.Journey.Stage > 0) { SetPostcardGoal(); return; }
        if (Sim.Journey.Stage == 5) { RefreshHotelChapter(); return; }
        int stage = Sim.Journey.Stage;
        if (stage == 3)
        {
            int active = Sim.SignatureInProgress();
            if (active > 0) { SetSignatureGoal(active); return; }
            int project = CurrentRefit();
            if (project > 0)
            {
                var job = Sim.Renovations.JobFor(project);
                _goalTitleLabel.text = project + L("  ·  Renovating", " 房   ·   正在翻新");
                _goalBenefitLabel.text = job.daysRemaining + L(" day(s) to handover   ·   View work", " 天后交付   ·   查看施工进度");
                _goalProgressFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(job.Progress),1);
                return;
            }
        }
        _goalTitleLabel.text = (stage == 0 ? L("Opening day  ·  ", "开门第一步  ·  ")
            : L("Your goal  ·  ", "经营目标  ·  ")) + JourneyTitle(stage);
        _goalBenefitLabel.text = stage == 4
            ? Sim.Journey.State.profitableStreak + "/3  ·  " + JourneyHint(stage)
            : stage == 0 ? JourneyHint(stage) : L("Step ", "阶段 ") + (stage + 1) + "/6  ·  " + JourneyHint(stage);
        float progress = stage == 4 ? Sim.Journey.State.profitableStreak / 3f : stage / 6f;

        _goalProgressFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(progress), 1f);
    }

    private void BuildJourneyDesk()
    {
        int stage = Sim.Journey.Stage;
        if (stage == 5) BuildHotelChapter();
        else
        {
            AddInfoCard(L("YOUR COMEBACK · ", "当前翻身目标 · ") + JourneyTitle(stage),
                JourneyHint(stage), Gold, 112f);
            AddActionButton(stage == 0 && Sim.HasPersonalCheckIn() ? L("Choose a key for Ms Lin", "为林女士选房")
                : stage == 1 ? L("Review receipts", "查看回款与收支") : L("Go to objective", "前往当前目标"),
                OpenJourneyObjective, Teal, true);
        }
        AddPlanButton(stage == 0 ? L("Optional   ·   Plan a return stay", "可选  ·  预先安排林女士回访") : PostcardTitle(),
            stage == 0 ? L("Choose a different room for her second stay.", "她会来两次，回访用的房间可以稍后再选。")
                : LetterHint(), OpenLetter, Walnut, true, true);
        var row = CreateEmployeeActionRow();
        AddEmployeeAction(row, L("Chapters", "全部章节"), () => ShowGoalPage(GoalPage.Route), Ink, true);
        row.GetChild(0).name = "ChapterRoute";
        AddEmployeeAction(row, L("Our story", "成长档案"), () => ShowGoalPage(GoalPage.History), Ink, true);
        row.GetChild(1).name = "GoalHistory";
        AddEmployeeAction(row, L("Invest", "本店投资"), () => OpenInvestmentPage(0), Ink, true);
    }

    private void BuildJourneyHistory()
    {
        int stage = Sim.Journey.Stage;
        AddActionButton(L("Back to today's goal", "返回今日目标"), () => ShowGoalPage(GoalPage.Today), Ink, true);
        if (Sim.DisplayCount > 0)
            AddPlanButton(L("Reception display  ·  ", "前台展柜  ·  ") + Sim.DisplayCount + " / 5",
                L("Matched keys earn an extra $", "亲自选对房，每单小费额外 +$") + Sim.DisplayCount +
                L("  ·  See where to look next.", "  ·  查看下一件的线索"), OpenDisplay, Teal, true, true);
        for (int i = 0; i < 6; i++) {
            bool done = i < stage || (i == 5 && CanCelebrateReopening());
            AddInfoCard((done ? L("DONE · ", "已完成 · ") : (i == stage ? L("NOW · ", "当前 · ") : L("LATER · ", "后续 · "))) + JourneyTitle(i),
                done ? JourneyEvidence(i)
                     : i == stage ? JourneyHint(i) : L("A later milestone", "后续成长目标"),
                done ? Teal : i == stage ? Gold : Slate, i == stage ? 102f : 68f);
        }
    }

    private string JourneyEvidence(int step)
    {
        var history = Sim.Journey.State;
        switch (step)
        {
            case 0: return L("Check-ins so far  ", "累计接待入住  ") + history.checkIns + L("", " 单");
            case 1: return L("Collected from the safe  ", "保险箱累计收款  ") + BookAmount(history.collected);
            case 2: return L("First restored room  ", "首间复原  ") + history.restored[0]
                + L("   ·   Restored  ", "   ·   累计复原  ") + history.restored.Count + L("", " 间");
            case 3: return history.firstSignatureStay > 0
                ? L("First signature stay  ", "特色房首住  ") + history.firstSignatureStay
                    + (history.firstSignatureDay > 0 ? L("   ·   Paid ", "   ·   首晚实收 ") + BookAmount(history.firstSignaturePaid) : "")
                : L("Refits so far  ", "已完成整间翻新  ") + history.renovated.Count + L("", " 间");
            case 4: return L("Best streak  ", "最长连续盈利  ") + history.longestStreak + L(" days", " 天");
            default: return L("Opening requirements met", "已达成正式重开要求");
        }
    }

    private int CurrentRefit()
    {
        int target = 0, soonest = int.MaxValue;
        for (int i = 0; i < Sim.Rooms.Count; ++i)
        {
            int n = Sim.Rooms.Peek(i).number;
            var job = Sim.Renovations.JobFor(n);
            if (job == null || job.isReclaim || job.daysRemaining >= soonest) continue;
            target = n;
            soonest = job.daysRemaining;
        }
        return target;
    }

    private void OpenJourneyObjective()
    {
        if (Sim == null) return;
        _goalPage = GoalPage.Today;
        if ((Sim.NeedsRecovery || Sim.CanClaimChapter) && (!_drawerOpen || _tab != DeskTab.Overview || _letterOpen))
        {
            _letterOpen = false;
            _tab = DeskTab.Overview;
            _hotelPage = 0;
            _drawerScrollReset = true;
            SetDrawerOpen(true);
            return;
        }
        int stage = Sim.Journey.Stage;
        if (stage == 0)
        {
            if (_drawerOpen) SetDrawerOpen(false);
            if (Sim.PendingOverbookings.Count > 0) { RefreshSceneControls(); OpenFrontDeskRecovery(); return; }
            if (Sim.HasPersonalCheckIn()) { OpenKeyService(); return; }
            if (Sim.Rooms.SellableCount == 0) { OpenHotelBoard(); return; }
            FocusReception();
            var desk = FindBusiness(HotelBusinessKind.Reception);
            if (desk != null) SelectBusiness(desk);
            return;
        }
        if (LetterPinned && !_drawerOpen) { OpenLetter(); return; }
        if (stage == 1 || stage == 4) { OpenFinancials(); return; }
        if (stage == 2 && Sim.Clearing.Count > 0)
        {
            VisitLetterRoom(Sim.RoomsBeingCleared()[0]);
            return;
        }
        if (stage == 3)
        {
            int target = Sim.SignatureInProgress();
            if (target == 0) target = CurrentRefit();
            if (target > 0) { VisitLetterRoom(target); return; }
        }
        if (stage == 2 || stage == 3) {
            for (int i = 0; i < Sim.Rooms.Count; i++) {
                var room = Sim.Rooms.Peek(i);
                bool candidate = stage == 2 ? room.state == RoomSimState.Ruined
                    : room.state == RoomSimState.Ready || room.state == RoomSimState.Dirty;
                if (!candidate || Sim.Renovations.IsRenovating(room.number)) continue;
                VisitLetterRoom(room.number);
                if (stage == 3) ShowRoomPlans(room.number);
                return;
            }
        }

        _letterOpen = false;
        _drawerScrollReset = true;
        _tab = DeskTab.Overview;
        _hotelPage = 0;
        SetDrawerOpen(true);
        if (stage != 5) ShowToast(JourneyHint(stage));
    }

    private void TickJourneyPresentation()
    {
        var state = Sim.Journey.State;
        if (_seenRestorations >= 0 && state.restored.Count > _seenRestorations) {
            int room = state.restored[state.restored.Count - 1];
            FindRoomBinder(room)?.Pulse(3f);
            HotelRewardEffects.Play(_safeRoot, new Vector2(.5f,.46f), new Vector2(.6f,.9f), 14, true);
            FloatingTextFx.Spawn(RoomWorldPosition(room) + Vector3.up * 1.5f,
                L("ROOM RESTORED! +1 ROOM", "房间复原 +1"), TealSoft, 3f);
            ShowMoneyBurst(L("ROOM ", "房间 ") + room + L(" IS BACK!", " 重获新生！"), Gold);
            int rooms = state.restored.Count;
            if (rooms == 1 || rooms == 4 || rooms == 8 || rooms == 16)
                ShowToast(L("Next: housekeeping · ", "接下来清洁验房  ·  活动增至 ") + Sim.EventCapacity + L(" event seats", " 席"));
            else
                ShowToast(L("Restored. Cleaning and inspection come next.", "房间复原！清洁验房后即可接客。"));
        }
        if (_seenRenovations >= 0 && state.renovated.Count > _seenRenovations) {
            int room = state.renovated[state.renovated.Count - 1];
            FindRoomBinder(room)?.Pulse(3f);
            ShowMoneyBurst(L("RENOVATION COMPLETE · ", "装修交付 · ") + room, Gold);
            ShowToast(L("New furniture delivered. Clean the room, then review its price band.",
                "新家具已交付；清洁完成后，可按实际品质调整挂牌档。"));
        }
        if (_seenJourneyStage == 0 && Sim.Journey.Stage > 0 && LetterPinned)
            ShowToast(L("Ms Lin checked in · ", "林女士初住 · ") + Sim.Postcard.firstRoom
                + L(" · $", " 房 · 锁价 $") + Sim.Postcard.firstRate);
        else if (_seenJourneyStage >= 0 && Sim.Journey.Stage > _seenJourneyStage && !LetterPinned)
            ShowToast(L("MILESTONE COMPLETE! Next: ", "阶段目标完成！下一步：") + JourneyTitle(Sim.Journey.Stage));
        _seenJourneyStage = Sim.Journey.Stage;
        _seenRestorations = state.restored.Count;
        _seenRenovations = state.renovated.Count;
    }

    private void AddMorningDiagnosis()
    {
        var bad = Sim.Breakdown.Ranked(false);
        var good = Sim.Breakdown.Ranked(true);
        string message = bad.Count > 0
            ? L("Largest penalty  ", "主要扣分    ") + GameText.T(ReputationBreakdown.LabelOf(bad[0].cause))
                + "   " + bad[0].total.ToString("0.00") + "\n" + AdviceFor(bad[0].cause)
            : L("No service penalties recorded yesterday.", "昨日没有记录到服务扣分。");
        if (good.Count > 0) message += "\n" + L("Helped  ", "加分项    ")
            + GameText.T(ReputationBreakdown.LabelOf(good[0].cause));
        AddMorningInfo(L("Hotel rating   ·   Last ", "酒店评分    ·    最近 ") + Sim.Reputation.SampleCount
            + L(" reviews", " 条评价"), message, Gold, 108f);
    }

    private string AdviceFor(ReputationCause cause)
    {
        switch (cause) {
            case ReputationCause.QueueWait: return L("Cover reception before the arrival rush.", "在入住高峰前安排足够的前台人手。");
            case ReputationCause.BandVsDelivered:
            case ReputationCause.SegmentStandards:
            case ReputationCause.PriceExpectation: return L("Improve delivered quality or lower the promise made by your rate.", "提高实际品质，或降低价格与挂牌档承诺。");
            case ReputationCause.FlawedRoom: return L("Improve cleaning quality and inspection coverage.", "改善清洁质量与验房覆盖。");
            default: return L("Review guest claims and room condition before expanding.", "扩张前先检查退款、超售与房间状态。");
        }
    }
}
