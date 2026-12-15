using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace OldTownHotel.Tests.PlayMode
{
    internal static class HotelHudPointer
    {
        internal static void Tap(WorldManagementHud hud, Button button)
        {
            string id = button.name;
            var rect = button.GetComponent<RectTransform>();
            var p = (Vector2)rect.TransformPoint(rect.rect.center);
            Assert.That(button.IsInteractable(), Is.True, id);
            // Game View and Device Simulator can be different targets in the same Editor.
            var viewport = button.GetComponentInParent<Canvas>().rootCanvas.pixelRect;
            var safe = hud.GetComponentsInChildren<RectTransform>().Single(t => t.name == "SafeArea");
            Assert.That(viewport.Contains(p), Is.True, id + " " + p + " vs viewport " + viewport);
            Assert.That(RectTransformUtility.RectangleContainsScreenPoint(safe,p), Is.True, id + " " + p);
            var activeSafe = viewport.size == new Vector2(UnityEngine.Device.Screen.width, UnityEngine.Device.Screen.height)
                ? UnityEngine.Device.Screen.safeArea : Screen.safeArea;
            // A background simulator can leak its cutout into Screen.safeArea in Editor.
            if (activeSafe.xMax <= viewport.xMax && activeSafe.yMax <= viewport.yMax)
                Assert.That(activeSafe.Contains(p), Is.True, id + " " + p + " outside " + activeSafe);
            var input = EventSystem.current;
            var data = new PointerEventData(input) { position = p };
            var hits = new List<RaycastResult>();
            input.RaycastAll(data, hits);
            Assert.That(hits, Is.Not.Empty, id);
            var hit = hits[0].gameObject;
            Assert.That(hit.GetComponentInParent<Button>(), Is.SameAs(button), id);
            ExecuteEvents.ExecuteHierarchy(hit, data, ExecuteEvents.pointerClickHandler);
        }
    }

    public class ManagementPagesPlayTest
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private WorldManagementHud _hud;
        private HotelSimSceneBridge _bridge;
        private HotelSim Sim => _bridge.Sim;

        private Button Find(string id) => _hud.GetComponentsInChildren<Button>().Single(b => b.name == id);
        private TMP_Text Text(string id) => _hud.GetComponentsInChildren<TMP_Text>().Single(t => t.name == id);

        private void CheckShiftImpact(ShiftCapacity trial)
        {
            var card = Desk.GetComponentsInChildren<RectTransform>().Single(t => t.name == "ShiftImpact");
            var labels = card.GetComponentsInChildren<TMP_Text>();
            string title = labels.Single(t => t.name == "Title").text;
            string body = labels.Single(t => t.name == "Body").text;
            var current = Sim.CurrentCoverage();
            int change = trial.AfterWagesChange(current);
            string signed = (change < 0 ? "−" : change > 0 ? "+" : "") + "$" + System.Math.Abs(change).ToString("N0");
            Assert.That(title, Does.Contain(signed));
            if (current.forecast.Remaining > 0)
                Assert.That(body, Does.Contain(current.forecast.CanServe+" → "+trial.forecast.CanServe+" / "+trial.forecast.Remaining));
        }

        private void Tap(string id) => Tap(Find(id));

        private void Tap(Button button) => HotelHudPointer.Tap(_hud, button);

        [UnitySetUp]
        public IEnumerator Setup()
        {
            Time.timeScale = 1;
            SceneManager.LoadScene("Assets/Game/Scenes/Hotel_Manager_25D.unity");
            yield return null; yield return null;
            typeof(SaveCoordinator).GetField("autoSaveOnDayEnd", Private)
                .SetValue(Object.FindFirstObjectByType<SaveCoordinator>(), false);
            _hud = Object.FindFirstObjectByType<WorldManagementHud>();
            typeof(WorldManagementHud).GetField("_sessionInitialized", Private).SetValue(_hud,true);
            typeof(WorldManagementHud).GetMethod("CloseSessionMenu", Private).Invoke(_hud, null);
            _bridge = HotelSimSceneBridge.Instance;
            _bridge.IsSuspended = true;
            HotelEmpireProgress.ResetForNewGame();
            FacilitySystem.ResetForNewGame();
            yield return null; yield return null;
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            HotelEmpireProgress.ResetForNewGame();
            FacilitySystem.ResetForNewGame();
            WorldManagementHud.ClearWorldSelection();
            Time.timeScale = 1;
            yield return null;
        }

        private RectTransform Desk => _hud.GetComponentsInChildren<RectTransform>()
            .Single(t => t.name == "ManagementDesk");
        private static IEnumerator WaitForLayout()
        {
            yield return null;
            yield return new WaitForSecondsRealtime(.18f);
            Canvas.ForceUpdateCanvases();
        }

        [UnityTest]
        public IEnumerator HiringRequiresConfirmationAndOpensLiveEmployeeProfile()
        {
            _bridge.IsSuspended = false;
            typeof(WorldManagementHud).GetMethod("SetSpeed",Private).Invoke(_hud,new object[]{0f});
            Tap("Staff");
            yield return WaitForLayout();
            var tabs = Desk.GetComponentsInChildren<Button>().Where(b=>b.name=="EmployeeAction").ToArray();
            Tap(tabs[1]);
            yield return WaitForLayout();
            int before = Sim.Cash, count = Sim.Staff.Count, minute = Sim.Clock.CurrentMinute;
            var board = Object.FindFirstObjectByType<HiringInteraction>();
            var candidate = board.Candidates.First(c=>c.Role == StaffRole.Reception);
            int price = board.SigningCostFor(candidate);
            Button Application() => Desk.GetComponentsInChildren<Button>()
                .Single(b=>b.name=="Plan" && b.GetComponentsInChildren<TMP_Text>().Any(t=>t.text.Contains(candidate.DisplayName)));
            Tap(Application());
            yield return WaitForLayout();
            CheckShiftImpact(Sim.PreviewCoverage(candidate.Role,hire:candidate));
            Tap("HireCancel");
            yield return WaitForLayout();
            Assert.That(Sim.Cash,Is.EqualTo(before));
            Tap(Application());
            yield return WaitForLayout();
            var sign = Find("HireConfirm");
            Tap(sign);
            sign.onClick.Invoke();
            yield return WaitForLayout();
            Assert.That(Sim.Staff.Count,Is.EqualTo(count+1));
            Assert.That(Sim.Cash,Is.EqualTo(before-price));
            string status = Text("WorkerStatus").text;
            var badge = Desk.GetComponentsInChildren<RawImage>().Single(t=>t.name=="Image").texture;
            Assert.That(badge, Is.Not.Null);
            Tap("StaffLocate");
            yield return WaitForLayout();
            var manager = Object.FindFirstObjectByType<ManagerInteraction>();
            Assert.That(manager.ActiveHudAgent.Member,Is.SameAs(candidate));
            Assert.That(_hud.GetComponentsInChildren<TMP_Text>().Any(t=>t.text.Contains(status)));
            Assert.That(_hud.GetComponentsInChildren<TMP_Text>().Any(t=>t.text.Contains("FIRE") || t.text.Contains("解雇")), Is.False);
            manager.CloseActiveStaff();
            Tap("Staff");
            yield return WaitForLayout();
            Tap(Desk.GetComponentsInChildren<Button>().Where(b=>b.name=="EmployeeAction").ElementAt(2));
            yield return WaitForLayout();
            var photos = Desk.GetComponentsInChildren<RawImage>().Where(t=>t.name=="Image").Select(t=>t.texture).ToArray();
            Assert.That(photos, Does.Contain(badge));
            Assert.That(photos.Distinct().Count(),Is.EqualTo(count+1));
            Tap(Desk.GetComponentsInChildren<Button>().Single(b=>b.name=="EmployeeProfile" &&
                b.GetComponentsInChildren<TMP_Text>().Any(t=>t.text.Contains(candidate.DisplayName))));
            yield return WaitForLayout();
            Tap("StaffManage");
            yield return WaitForLayout();
            Tap("Dismiss");
            yield return WaitForLayout();
            CheckShiftImpact(Sim.PreviewCoverage(candidate.Role,dismiss:candidate));
            var stale = Find("StaffConfirm");
            Tap("StaffBack");
            stale.onClick.Invoke();
            yield return WaitForLayout();
            Assert.That(Sim.Staff.Count,Is.EqualTo(count+1));
            Tap("StaffManage");
            yield return WaitForLayout();
            Tap("OfferRaise");
            yield return WaitForLayout();
            var button = Find("StaffConfirm");
            int pay = candidate.DailyWage;
            Tap(button);
            button.onClick.Invoke();
            Assert.That(candidate.DailyWage,Is.EqualTo(pay+5));
            Assert.That(Sim.Clock.CurrentMinute,Is.EqualTo(minute));
        }

        [UnityTest]
        public IEnumerator AlarmPausesFastForwardAndCanBeReviewedBeforeAnyPayment()
        {
            _bridge.IsSuspended = false;
            typeof(WorldManagementHud).GetMethod("SetSpeed",Private).Invoke(_hud,new object[]{6f});
            Sim.Rooms.SetState(201,RoomSimState.Occupied);
            int cash = Sim.Cash, sales = Sim.GrossIncomeToday;
            Assert.That(Sim.TryOpenAlarm(201,.10));
            yield return WaitForLayout();
            Assert.That(Time.timeScale,Is.Zero);
            int minute=Sim.Clock.CurrentMinute;
            Assert.That(Text("AlarmTitle").text,Does.Contain("201"));
            Assert.That(Text("DayTime").text,Does.Contain(Sim.Clock.TimeFormatted));
            Assert.That(Text("Timing").text,Does.Contain("$1,615"));
            Assert.That(Text("Decline").text,Does.Contain("$240"));
            Tap("AlarmLater");
            yield return WaitForLayout();
            Assert.That(Sim.AlarmPending);
            Assert.That(Text("Alert").text,Does.Contain("201"));
            Tap("Go");
            yield return WaitForLayout();
            Assert.That(Time.timeScale,Is.Zero);
            Assert.That(Sim.Clock.CurrentMinute,Is.GreaterThanOrEqualTo(minute));
            var action=Find("AlarmDispute");
            Tap(action);
            action.onClick.Invoke();
            yield return WaitForLayout();
            Assert.That(Sim.Cash,Is.EqualTo(cash));
            Assert.That(Sim.GrossIncomeToday,Is.EqualTo(sales));
            Assert.That(Sim.AlarmChargeToday,Is.EqualTo(240));
            Assert.That(Text("OwnSum").text,Does.Contain("$240"));
            Tap("AlarmDone");
            Assert.That(Time.timeScale,Is.EqualTo(6f));
            Assert.That(_bridge.IsSuspended,Is.False);
        }

        [UnityTest]
        public IEnumerator TryingFullCoverageCanBeCancelledAndOnlyCommitsAlongsideTheHire()
        {
            _bridge.IsSuspended = false;
            typeof(WorldManagementHud).GetMethod("SetSpeed",Private).Invoke(_hud,new object[]{0f});
            const StaffRole role = StaffRole.Reception;
            var board = Object.FindFirstObjectByType<HiringInteraction>();
            var member = board.Candidates.First(c => c.Role == role);
            Sim.Shifts.SetTier(role,ShiftTier.Skeleton);
            _bridge.ApplyShiftPlan();
            int cash = Sim.Cash, staff = Sim.Staff.Count;
            var housekeeping = Sim.Shifts.TierOf(StaffRole.Housekeeper);
            var current = Sim.CurrentCoverage();
            var full = Sim.PreviewCoverage(role,ShiftTier.Full,hire:member);
            Assert.That(full.posts, Is.EqualTo(2));
            Tap("Staff");
            yield return WaitForLayout();
            Tap("RecruitStaff");
            yield return WaitForLayout();
            Button Application() => Desk.GetComponentsInChildren<Button>()
                .Single(b=>b.name=="Plan" && b.GetComponentsInChildren<TMP_Text>().Any(t=>t.text.Contains(member.DisplayName)));
            Tap(Application());
            yield return WaitForLayout();
            CheckShiftImpact(current);
            string WeekTitle() => Desk.GetComponentsInChildren<TMP_Text>().Single(t=>
                t.name=="Title" && t.transform.parent.name=="HireWeek").text;
            var fee = board.SigningCostFor(member);
            string keep = WeekTitle();
            Assert.That(keep, Does.Contain("$" + fee));
            Tap("HireFullRota");
            yield return WaitForLayout();
            CheckShiftImpact(full);
            Assert.That(WeekTitle(), Is.Not.EqualTo(keep));
            Assert.That(WeekTitle(), Does.Contain("$" + Sim.ReviewHire(member,fee,ShiftTier.Full).cost.ToString("N0")));
            var previous = Find("HireConfirm");
            Tap("HireKeepRota");
            previous.onClick.Invoke();
            yield return WaitForLayout();
            CheckShiftImpact(current);
            Assert.That(WeekTitle(),Is.EqualTo(keep));
            Tap("HireCancel");
            yield return WaitForLayout();
            Assert.That(Sim.Shifts.TierOf(role), Is.EqualTo(ShiftTier.Skeleton));
            Assert.That(Sim.Cash, Is.EqualTo(cash));
            Assert.That(Sim.Staff.Count, Is.EqualTo(staff));
            Tap(Application());
            yield return WaitForLayout();
            Tap("HireFullRota");
            yield return WaitForLayout();
            Tap("HireConfirm");
            yield return WaitForLayout();
            Assert.That(Sim.Cash, Is.EqualTo(cash - board.SigningCostFor(member)));
            Assert.That(Sim.Staff.Count, Is.EqualTo(staff+1));
            Assert.That(Sim.Shifts.TierOf(role), Is.EqualTo(ShiftTier.Full));
            Assert.That(Sim.CurrentCoverage().posts, Is.EqualTo(2));
            Assert.That(Sim.CurrentCoverage().wages, Is.EqualTo(full.wages));
            Assert.That(Sim.Shifts.TierOf(StaffRole.Housekeeper), Is.EqualTo(housekeeping));
        }

        [UnityTest]
        public IEnumerator NightScheduleIsAQuoteUntilAppliedAndKeepsOneDayPost()
        {
            _bridge.IsSuspended = false;
            typeof(WorldManagementHud).GetMethod("SetSpeed",Private).Invoke(_hud,new object[]{0f});
            const StaffRole role = StaffRole.Reception;
            var board = Object.FindFirstObjectByType<HiringInteraction>();
            var hire = board.Candidates.First(c=>c.Role == role);
            Assert.That(board.HireCandidate(hire));
            int cash = Sim.Cash, day = Sim.Clock.CurrentDay;
            int wages = Sim.Shifts.DailyWageCost(Sim.Staff,day);
            int expected = wages + ShiftPremium.WageFor(hire.DailyWage, ShiftSlot.Night, false) - hire.DailyWage;
            Assert.That(Sim.Staff.OnDutyCountOfRole(role),Is.EqualTo(2));
            Tap("Staff");
            yield return WaitForLayout();
            Tap("DebrisFirst");
            yield return WaitForLayout();
            Assert.That(Sim.ClearRuinsFirst);
            Tap("CheckoutsFirst");
            yield return WaitForLayout();
            Assert.That(Sim.ClearRuinsFirst,Is.False);
            Tap("ShiftReception");
            yield return WaitForLayout();
            Tap("Night1");
            yield return WaitForLayout();
            Assert.That(Desk.GetComponentsInChildren<Button>().Any(b=>b.name=="Night2"),Is.False);
            Assert.That(Desk.GetComponentsInChildren<TMP_Text>().Any(t=>t.text.Contains("$"+expected)));
            Assert.That(Desk.GetComponentsInChildren<TMP_Text>().Any(t=>t.text.Contains(hire.DisplayName)));
            Assert.That(Sim.Shifts.DailyWageCost(Sim.Staff,day),Is.EqualTo(wages));
            CheckShiftImpact(Sim.PreviewCoverage(role,nights:1));
            var stale = Find("ApplyShift");
            Tap("KeepShift");
            stale.onClick.Invoke();
            yield return WaitForLayout();
            Assert.That(Sim.Shifts.NightStaffOnDuty,Is.Zero);
            Tap("ShiftReception");
            yield return WaitForLayout();
            Tap("Night1");
            yield return WaitForLayout();
            Tap("TierFull");
            yield return WaitForLayout();
            CheckShiftImpact(Sim.PreviewCoverage(role,ShiftTier.Full,1));
            var apply = Find("ApplyShift");
            Tap(apply);
            apply.onClick.Invoke();
            yield return WaitForLayout();
            Assert.That(Sim.Staff.OnDutyCountOfRole(role),Is.EqualTo(1));
            Assert.That(Sim.Shifts.NightCountOnDuty(Sim.Staff,role),Is.EqualTo(1));
            Assert.That(Sim.Shifts.TierOf(role),Is.EqualTo(ShiftTier.Full));
            Assert.That(Sim.Shifts.DailyWageCost(Sim.Staff,day),Is.EqualTo(expected));
            Assert.That(Sim.Cash,Is.EqualTo(cash));
        }

        [UnityTest]
        public IEnumerator LockedElevatorFloorCannotSpendViaNavigation()
        {
            var lift = ElevatorController.Instance;
            Sim.RecordCashCredit(FacilitySystem.GymCost);
            int cash = Sim.Cash;
            Assert.That(lift.SelectFloor(FacilitySystem.GymFloor,out _),Is.False);
            Assert.That(FacilitySystem.GymUnlocked,Is.False);
            Assert.That(Sim.Cash,Is.EqualTo(cash));
            yield return null;
        }

        [UnityTest]
        public IEnumerator OneFloorCanFillTheGapWithoutBuyingThePreviewedOrder()
        {
            Sim.Journey.CheckIn();
            Sim.Journey.Collect(50);
            Sim.Journey.RestoreRoom(201);
            Sim.Journey.RenovateRoom(201);
            Sim.Journey.State.longestStreak = 3;
            int cash = Sim.Cash, n = Sim.ExpansionGap;
            Assert.That(n, Is.EqualTo(4));
            Tap("Overview");
            yield return WaitForLayout();
            Tap("ExpandByFloor");
            yield return WaitForLayout();
            Tap("BatchMore");
            yield return WaitForLayout();
            Tap("ChoosePaid");
            yield return WaitForLayout();
            Tap("ReviewPatchUp");
            yield return WaitForLayout();
            Assert.That(Sim.Cash, Is.EqualTo(cash));
            Tap("EditBatch");
            yield return WaitForLayout();
            Tap("ChooseFree");
            yield return WaitForLayout();
            Tap("BatchGap");
            yield return WaitForLayout();
            var start = Find("AssignBatch");
            Tap(start);
            start.onClick.Invoke();
            yield return WaitForLayout();
            CollectionAssert.AreEquivalent(new[]{209,210,211,212},Sim.RoomsBeingCleared());
            Assert.That(Sim.ExpansionGap, Is.Zero);
            Assert.That(Sim.Cash, Is.EqualTo(cash));
            Tap("BatchVisit");
            yield return WaitForLayout();
            Assert.That(RoomSelection.Selected,Is.EqualTo(209));
        }

        [UnityTest]
        public IEnumerator DispatchSurvivesReopeningAndMatchesTheRoomGrid()
        {
            var q = Sim.PlanRestoration(1,5);
            Assert.That(Sim.TryPlaceFloorOrder(q));
            Sim.ApplyJunkClearingVisit(209,JunkClearingModel.WorkUnitsPerVisit);
            Tap("Rooms");
            yield return WaitForLayout();
            Tap("DeskPage2");
            yield return WaitForLayout();
            Assert.That(Desk.GetComponentsInChildren<Button>().Any(b => b.name == "AssignBatch"),Is.False);
            Assert.That(Sim.Clearing.RemainingVisits,Is.EqualTo(19));
            Tap("ViewFloorJobs");
            yield return WaitForLayout();
            string Trips(int n) => Find("Room_"+n).GetComponentsInChildren<TMP_Text>().Single(t=>t.name=="Status").text;
            Assert.That(Trips(209), Does.Contain("1/4"));
            Assert.That(Trips(210), Does.Contain("0/4"));
            Assert.That(!Desk.GetComponentsInChildren<Button>().Any(b=>b.name=="Room_214"));
            Sim.ApplyJunkClearingVisit(210,JunkClearingModel.WorkUnitsPerVisit);
            yield return new WaitForSecondsRealtime(.4f);
            Assert.That(Trips(210), Does.Contain("1/4"));
        }

        [UnityTest]
        public IEnumerator RenovationPrioritizesFaultsAndRequiresOneExplicitPayment()
        {
            Sim.Rooms.SetState(203,RoomSimState.Blocked);
            Sim.Rooms.SetState(205,RoomSimState.Blocked);
            int cash = Sim.Cash;
            var q = Sim.PlanRenovation(1,2,RenovationPlanKind.Economy,true);
            Assert.That(q.numbers.Count,Is.EqualTo(2));
            Tap("Rooms");
            yield return WaitForLayout();
            Tap("DeskPage3");
            yield return WaitForLayout();
            Tap("OnlyFaults");
            yield return WaitForLayout();
            Tap("ReviewEconomy");
            yield return WaitForLayout();
            Assert.That(Sim.Cash, Is.EqualTo(cash));
            var pay = Find("ConfirmBatch");
            Tap(pay);
            pay.onClick.Invoke();
            yield return WaitForLayout();
            Assert.That(Sim.Cash,Is.EqualTo(cash-q.total));
            CollectionAssert.AreEqual(new[]{203,205},Sim.Renovations.Active.Single().roomNumbers);
            Assert.That(Find("BatchVisit").isActiveAndEnabled, Is.True);
        }

        [UnityTest]
        public IEnumerator ChapterPlanAndHistoryOpenOneAtATimeAndCollectNothingDuringPreview()
        {
            Sim.Journey.CheckIn();
            Sim.Journey.Collect(50);
            Sim.Journey.RestoreRoom(201);
            Sim.Journey.RenovateRoom(201);
            Sim.Journey.State.longestStreak = 3;
            int cash = Sim.Cash;
            string Copy() => string.Join(" ", Desk.GetComponentsInChildren<TMP_Text>().Select(t => t.text));
            Tap("Overview");
            yield return WaitForLayout();
            Assert.That(Copy(), Does.Contain("65%").And.Contain("/12").And.Contain("/4"));
            Assert.That(Copy(), Does.Not.Contain("$9600"));
            Tap("ChapterRoute");
            yield return WaitForLayout();
            Assert.That(Copy(), Does.Contain("$9600").And.Contain("$4800"));
            Tap("DeskPage0");
            yield return WaitForLayout();
            Tap("GoalHistory");
            yield return WaitForLayout();
            Assert.That(Copy(), Does.Contain("$50").And.Not.Contains("$9600"));
            Tap("DeskPage1");
            yield return WaitForLayout();
            Tap("DeskPage0");
            yield return WaitForLayout();
            Assert.That(Find("GoalHistory"), Is.Not.Null);
            Assert.That(Sim.Cash, Is.EqualTo(cash));
            Assert.That(Sim.Safebox.Level, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator CreditRepaymentChecksTermsAndCannotChargeTwice()
        {
            var loan = Object.FindFirstObjectByType<EconomySystem>().Loan;
            int debt = loan.Balance;
            int cash = Sim.Cash;
            Tap("Overview");
            yield return WaitForLayout();
            Tap("DeskPage2");
            yield return WaitForLayout();
            Tap("Repay100");
            yield return WaitForLayout();
            Assert.That(loan.Balance, Is.EqualTo(debt));
            Tap("CreditCancel");
            yield return WaitForLayout();
            Tap("Repay100");
            yield return WaitForLayout();
            Assert.That(Sim.Cash,Is.EqualTo(cash));
            var stale = Find("CreditAccept");
            Sim.RecordCashCredit(1);
            stale.onClick.Invoke();
            yield return WaitForLayout();
            Assert.That(loan.Balance,Is.EqualTo(debt));
            Tap("Repay100");
            yield return WaitForLayout();
            var accept=Find("CreditAccept");
            Tap(accept);
            accept.onClick.Invoke();
            Assert.That(loan.Balance,Is.EqualTo(debt-100));
            Assert.That(Sim.Cash,Is.EqualTo(cash-99));
        }

        [UnityTest]
        public IEnumerator RecoveryKeepsWagesAndProjectsOutOfTheFirstTap()
        {
            for (int i = 201; i <= 205; i++) Sim.Rooms.SetState(i,RoomSimState.Blocked);
            Assert.That(Sim.NeedsRecovery);
            Sim.TrySpendCash(Sim.Cash-103);
            Sim.Payroll.Accrue(390);
            Tap("Overview");
            yield return WaitForLayout();
            Assert.That(Desk.GetComponentsInChildren<TMP_Text>().Any(t=>t.text.Contains("$287")));
            Tap("RecoveryBatch");
            yield return WaitForLayout();
            Tap("RecoveryBack");
            yield return WaitForLayout();
            Tap("RecoveryGoals");
            yield return WaitForLayout();
            Assert.That(Find("ChapterRoute").interactable);
            Tap("RecoveryBack");
            yield return WaitForLayout();
            Tap("RecoveryPay");
            yield return WaitForLayout();
            Tap("RecoveryBack");
            yield return WaitForLayout();
            Assert.That(Sim.Cash,Is.EqualTo(103));
            Assert.That(Sim.Payroll.Owed,Is.EqualTo(390));
            Assert.That(Sim.Renovations.Active.Count,Is.Zero);
            Tap("RecoveryPay");
            yield return WaitForLayout();
            Tap("RecoveryPayNow");
            yield return WaitForLayout();
            Assert.That(Sim.Payroll.Owed,Is.EqualTo(287));
            Assert.That(Sim.Cash,Is.Zero);
        }

        [UnityTest]
        public IEnumerator ExchangeOffersCanBeCancelledAndOnlyChargedOnce()
        {
            int n = 205;
            var item = Sim.Furniture.InRoom(n).First(f => FurnitureCatalog.Get(f.kindId).slot == FurnitureSlot.Bathroom);
            item.faultLineIndex = 0;
            Sim.Rooms.SetState(n, RoomSimState.Blocked);
            Assert.That(Sim.QuoteFaultExchange(n,item.instanceId,out var q));
            int before = Sim.Cash;
            WorldManagementHud.ClearWorldSelection();
            WorldManagementHud.SelectRoom(n);
            typeof(WorldManagementHud).GetMethod("ShowRoomPlans",Private).Invoke(_hud,new object[]{n,false});
            yield return WaitForLayout();
            Tap("RepairItem");
            yield return WaitForLayout();
            Tap("CancelRepair");
            yield return WaitForLayout();
            Tap("QuoteExchange");
            yield return WaitForLayout();
            Tap("CancelExchange");
            yield return WaitForLayout();
            Assert.That(Sim.Cash,Is.EqualTo(before));
            Tap("QuoteExchange");
            yield return WaitForLayout();
            var confirm = Find("ConfirmExchange");
            Tap(confirm);
            confirm.onClick.Invoke();
            yield return WaitForLayout();
            Assert.That(Sim.Cash,Is.EqualTo(before-q.Due));
            Assert.That(!item.IsFaulted);
            Assert.That(Sim.Rooms.At(n).state,Is.EqualTo(RoomSimState.Dirty));
        }

        [UnityTest]
        public IEnumerator RoomTourHoldsTimeFiltersAndReturnsToSelectedRoomOrReception()
        {
            _bridge.IsSuspended = false;
            typeof(WorldManagementHud).GetMethod("SetSpeed",Private).Invoke(_hud,new object[]{0f});
            WorldManagementHud.ClearWorldSelection();
            WorldManagementHud.SelectRoom(209);
            yield return WaitForLayout();
            int cash = Sim.Cash, minute = Sim.Clock.CurrentMinute;
            Tap("BrowseRooms");
            yield return WaitForLayout();
            Assert.That(_bridge.IsSuspended);
            Assert.That(Time.timeScale,Is.Zero);
            Tap("TourFilter");
            yield return WaitForLayout();
            Tap("TourPrevious");
            yield return WaitForLayout();
            Assert.That(RoomSelection.Selected,Is.EqualTo(350));
            Tap("TourRotate");
            Tap("TourView");
            yield return WaitForLayout();
            Tap("TourNext");
            yield return WaitForLayout();
            Assert.That(RoomSelection.Selected,Is.EqualTo(209));
            var rig = Object.FindFirstObjectByType<ManagerCameraRig>();
            Assert.That(rig.IsAbove);
            Assert.That(rig.RoomTurn,Is.EqualTo(90f).Within(.1f));
            Tap("TourNext");
            yield return WaitForLayout();
            Assert.That(rig.RoomTurn,Is.EqualTo(90f).Within(.1f));
            Tap("TourMark");
            yield return WaitForLayout();
            Assert.That(Sim.Journey.State.bookmarkRoom,Is.EqualTo(210));
            Tap("TourExit");
            yield return WaitForLayout();
            Assert.That(!_bridge.IsSuspended);
            Assert.That(RoomSelection.Selected,Is.EqualTo(210));
            Assert.That(Time.timeScale,Is.Zero);
            Assert.That(Sim.Cash,Is.EqualTo(cash));
            Assert.That(Sim.Clock.CurrentMinute,Is.EqualTo(minute));
            Tap("PlanningPause");
            yield return WaitForLayout();
            Tap("BrowseRooms");
            yield return WaitForLayout();
            Tap("TourFront");
            yield return WaitForLayout();
            Assert.That(RoomSelection.Selected,Is.Zero);
            Assert.That(Time.timeScale,Is.EqualTo(1f));
            Assert.That(!_bridge.IsSuspended);
            Tap("FloorPicker");
            yield return WaitForLayout();
            Tap("TourBookmark");
            yield return WaitForLayout();
            Assert.That(RoomSelection.Selected,Is.EqualTo(210));
            Tap("BrowseRooms");
            yield return WaitForLayout();
            Tap("TourMark");
            Tap("TourExit");
            yield return WaitForLayout();
            Assert.That(Sim.Journey.State.bookmarkRoom,Is.Zero);
        }

        [UnityTest]
        public IEnumerator HandbookOpensTheSelectedToolWithoutRunningTheClock()
        {
            _bridge.IsSuspended = false;
            typeof(WorldManagementHud).GetMethod("SetSpeed",Private).Invoke(_hud,new object[]{0f});
            yield return WaitForLayout();
            int minute=Sim.Clock.CurrentMinute, cash=Sim.Cash;
            Tap("SessionMenu");
            yield return WaitForLayout();
            Tap("OpenGuide");
            yield return WaitForLayout();
            Tap("GuideMoney");
            yield return WaitForLayout();
            Tap("GuideRooms");
            yield return WaitForLayout();
            Tap("GuideBack");
            yield return WaitForLayout();
            Tap("OpenGuide");
            yield return WaitForLayout();
            Tap("GuideMap");
            yield return WaitForLayout();
            Tap("GuideTry");
            yield return WaitForLayout();
            Assert.That(Find("PlanFloor2").isActiveAndEnabled);
            Tap("CloseLedger");
            yield return WaitForLayout();
            Assert.That(!_bridge.IsSuspended);
            Assert.That(Time.timeScale,Is.Zero);
            Tap("SessionMenu");
            yield return WaitForLayout();
            Tap("OpenGuide");
            yield return WaitForLayout();
            Tap("GuideMoney");
            yield return WaitForLayout();
            Tap("GuideTry");
            yield return WaitForLayout();
            Assert.That(Text("NetEstimate").text, Does.Contain("$"));
            Assert.That(Sim.Cash,Is.EqualTo(cash));
            Assert.That(Sim.Clock.CurrentMinute,Is.EqualTo(minute));
            Tap("CloseLedger");
        }

        [UnityTest]
        public IEnumerator CashOpensTheSameForecastAndClosingRestoresTheHotel()
        {
            var forecast = Text("NetRate").text;
            Tap("ViewMoney");
            yield return WaitForLayout();
            var daily = Desk.GetComponentsInChildren<RectTransform>().Single(r => r.name == "DailyEstimate");
            var profit = daily.GetComponentsInChildren<TMP_Text>().Last(t => t.name == "Amount").text;
            Assert.That(forecast.Replace("-", "−"), Does.Contain(profit));
            Assert.That(Desk.GetComponentsInChildren<Button>().Count(b => b.name.StartsWith("DeskPage")), Is.EqualTo(4));
            Tap("DeskPage2");
            yield return WaitForLayout();
            Assert.That(Desk.GetComponentsInChildren<RectTransform>().Any(r => r.name == "DailyEstimate"), Is.False);
            Tap("Close");
            yield return WaitForLayout();
            Assert.That(Find("ViewMoney").isActiveAndEnabled, Is.True);
        }

        [UnityTest]
        public IEnumerator FacilitiesAreSeparateFromRoomWorkAndQuotesCannotChargeTwice()
        {
            WorldManagementHud.SelectRoom(201);
            Sim.RecordCashCredit(10000);
            yield return WaitForLayout();
            Tap("Assets");
            yield return WaitForLayout();
            Tap("HomeInvestment");
            yield return WaitForLayout();
            var plans = Desk.GetComponentsInChildren<Button>().Where(b => b.name == "Plan").ToArray();
            Assert.That(plans, Is.Not.Empty);
            var text = string.Join(" ", Desk.GetComponentsInChildren<TMP_Text>().Select(t => t.text));
            foreach (int price in new[]{FacilitySystem.GymCost, FacilitySystem.CasinoCost, FacilitySystem.PoolCost})
                Assert.That(text, Does.Contain(price.ToString("N0")));
            int before = Sim.Cash;
            Tap(plans[0]);
            yield return WaitForLayout();
            Assert.That(Sim.Cash, Is.EqualTo(before));
            var confirm = Desk.GetComponentsInChildren<Button>().First(b => b.name == "Action");
            Tap(confirm);
            confirm.onClick.Invoke();
            yield return WaitForLayout();
            Assert.That(FacilitySystem.GymUnlocked, Is.True);
            Assert.That(FacilitySystem.TryUnlockWithSim(FacilitySystem.GymFloor, Sim, out _), Is.False);
            Assert.That(Sim.Cash, Is.EqualTo(before - FacilitySystem.GymCost));
            Tap("DeskPage3");
            yield return WaitForLayout();
            Assert.That(Desk.GetComponentsInChildren<Button>().Count(b => b.name.StartsWith("Compare_")),Is.EqualTo(6));
            Tap("Compare_station");
            yield return WaitForLayout();
            Assert.That(Text("HotelIncome").text, Does.Contain("$720").And.Contains("$240").And.Contains("$480"));
        }

        [UnityTest]
        public IEnumerator RoomsUseStablePagesAndIndependentFloorActions()
        {
            Tap("Rooms");
            yield return WaitForLayout();
            Button[] Tiles() => Desk.GetComponentsInChildren<Button>().Where(b => b.name.StartsWith("Room_")).ToArray();
            var first = Tiles();
            Assert.That(first.Length, Is.InRange(6,8));
            Assert.That(first.First().name, Is.EqualTo("Room_201"));
            var next = Desk.GetComponentsInChildren<Button>().Last(b => b.name == "EmployeeAction");
            Tap(next);
            yield return WaitForLayout();
            Assert.That(Tiles().First().name, Is.EqualTo("Room_" + (201 + first.Length)));
            Tap("DeskPage1");
            yield return WaitForLayout();
            Assert.That(Tiles().First().name, Is.EqualTo("Room_301"));
            Tap("DeskPage2");
            yield return WaitForLayout();
            Assert.That(Tiles(), Is.Empty);
            Tap("DeskPage3");
            yield return WaitForLayout();
            Assert.That(Tiles(), Is.Empty);
            Tap("DeskPage0");
            yield return WaitForLayout();
            Tap("Room_201");
            yield return WaitForLayout();
            Assert.That(RoomSelection.Selected, Is.EqualTo(201));
        }
    }
}
