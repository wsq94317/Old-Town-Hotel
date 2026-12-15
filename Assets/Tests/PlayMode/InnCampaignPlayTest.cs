#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace OldTownHotel.Tests.PlayMode
{
    public sealed class InnCampaignPlayTest
    {
        private string _previousPath, _path;
        private int _previousSlot;
        private HotelScale _previousDefault;
        private WorldManagementHud _hud;
        private HotelSim Sim => HotelSimSceneBridge.Instance.Sim;
        private Button[] Buttons => _hud.GetComponentsInChildren<Button>();

        [UnitySetUp]
        public IEnumerator Begin()
        {
            _previousPath = SaveService.EditorValidationPath;
            Assert.That(_previousPath, Is.Not.Null.And.Not.Empty);
            _path = _previousPath + ".inn-" + System.Guid.NewGuid().ToString("N");
            _previousSlot = SaveSlots.ActiveSlot;
            _previousDefault = SaveSlots.DefaultStart;
            SaveService.EditorValidationPath = _path;
            SaveSlots.DefaultStart = HotelScale.LaneInn;
            SaveSlots.ResetForNewGame();
            SaveSlots.SetActiveSlot(1);
            yield return Boot();
        }

        private IEnumerator Boot()
        {
            Time.timeScale = 1;
            SceneManager.LoadScene("Assets/Game/Scenes/Hotel_Manager_25D.unity");
            yield return AfterLoad();
        }

        private IEnumerator AfterLoad()
        {
            yield return null;
            yield return null;
            _hud = Object.FindFirstObjectByType<WorldManagementHud>();
            Assert.That(_hud, Is.Not.Null);
            yield return Settle();
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            WorldManagementHud.ClearWorldSelection();
            Time.timeScale = 1;
            yield return null;
            if (string.IsNullOrEmpty(_path)) yield break;
            SaveService.EditorValidationPath = _previousPath;
            SaveSlots.DefaultStart = _previousDefault;
            SaveSlots.ResetForNewGame();
            SaveSlots.SetActiveSlot(_previousSlot);
            HotelPreferences.Load();
            foreach (var f in Directory.GetFiles(Path.GetDirectoryName(_path), Path.GetFileName(_path) + "*"))
                File.Delete(f);
        }

        private static IEnumerator Settle()
        {
            yield return null;
            yield return null;
            Canvas.ForceUpdateCanvases();
        }

        private IEnumerator Tap(string name, string contains = null)
        {
            var buttons = Buttons.Where(b => b.name == name && (contains == null ||
                b.GetComponentInChildren<TMP_Text>().text.Contains(contains))).ToList();
            Assert.That(buttons.Count, Is.EqualTo(1), name + " " + contains);
            HotelHudPointer.Tap(_hud, buttons[0]);
            yield return Settle();
        }

        private IEnumerator BeginShift()
        {
            yield return Tap("MenuAction", "进入酒店");
            yield return Tap("PlanningPause");
            Assert.That(Time.timeScale, Is.Zero);
        }

        private void AssertLayout(HotelScale size)
        {
            Assert.That(Sim.Scale, Is.EqualTo(size));
            Assert.That(HotelFloorPlan.Scale, Is.EqualTo(size));
            bool restaurant = HotelGrowth.Floors(size) > FacilitySystem.RestaurantFloor;
            Assert.That(DailyEventInteraction.FacilityAnchorAccessible(EventAnchor.Restaurant), Is.EqualTo(restaurant));
            for (int day=1; day<=80; day++)
            {
                var call=ServiceCall.Plan(day,4242,DailyEventInteraction.FacilityAnchorAccessible);
                Assert.That(DailyEventInteraction.FacilityAnchorAccessible(call.Definition().Anchor));
                if (!restaurant) Assert.That(call.Definition().Anchor,Is.Not.EqualTo(EventAnchor.Restaurant));
            }
            int count = HotelGrowth.RoomCount(size);
            Assert.That(Sim.Rooms.Count, Is.EqualTo(count));
            var world = GameObject.Find("World");
            Assert.That(world.GetComponentsInChildren<RoomSceneBinder>(true).Length, Is.EqualTo(count));
            Assert.That(world.GetComponentsInChildren<RoomDoor>(true).Length, Is.EqualTo(count));
            Assert.That(GameObject.Find("RoomData").GetComponentsInChildren<Room2DEntity>(true).Length, Is.EqualTo(count));
            var path = new NavMeshPath();
            var board = world.transform.Find("Floor1/ServiceWing/WindowSign");
            Assert.That(board,Is.Not.Null);
            Assert.That(NavMesh.SamplePosition(board.position,out _,.32f,-1),Is.False);
            Assert.That(NavMesh.SamplePosition(new Vector3(0,0,board.position.z),out var entrance,.48f,-1),Is.True);
            Assert.That(NavMesh.CalculatePath(entrance.position,FloorNavigator.StairExitOf(0),-1,path),Is.True);
            Assert.That(path.status,Is.EqualTo(NavMeshPathStatus.PathComplete));
            for (int i = 0; i < count; i++)
            {
                int n = HotelGrowth.RoomNumber(size, i);
                Assert.That(Sim.Rooms.Contains(n), Is.True, "Room " + n);
                var pose = HotelFloorPlan.Room(n);
                Assert.That(NavMesh.SamplePosition(pose.Door - pose.Outward * .65f, out var front, .7f, -1), Is.True, "Door " + n);
                var lift = FloorNavigator.StairExitOf(n / 100 - 1);
                Assert.That(NavMesh.CalculatePath(lift, front.position, -1, path), Is.True);
                Assert.That(path.status, Is.EqualTo(NavMeshPathStatus.PathComplete), "Gallery " + n);
                Assert.That(NavMesh.SamplePosition(pose.Centre, out var inside, .85f, -1), Is.True, "Floor " + n);
                Assert.That(NavMesh.CalculatePath(lift, inside.position, -1, path), Is.True);
                Assert.That(path.status, Is.EqualTo(NavMeshPathStatus.PathComplete), "Interior " + n);
            }
        }

        [UnityTest]
        public IEnumerator InheritedKeyChecksOutWhilePausedWithoutTouchingABookedGuestOrCash()
        {
            yield return BeginShift();
            string Read(string name) => _hud.GetComponentsInChildren<TMP_Text>().Single(t => t.name == name).text;
            var bridge = HotelSimSceneBridge.Instance;
            var loop = Object.FindFirstObjectByType<Room2DPrototypeDemandLoop>();
            Assert.That(Read("RoomCount1"), Is.EqualTo("待退房 1"));
            Assert.That(bridge.CanCheckOutDeparture(201), Is.True);
            Assert.That(bridge.TryCheckOutDeparture(999), Is.False);
            yield return Tap("OpportunityBar");
            yield return Tap("GiveKey202");
            yield return Tap("SeeGuestRoom");
            yield return Tap("CloseRoom");
            Assert.That(Sim.TryGetActiveStay(202, out var guest), Is.True);
            Assert.That(bridge.TryCheckOutDeparture(202), Is.False);
            int cash = Sim.Cash, earned = Sim.RoomIncomeToday, expected = Sim.UnsettledRoomRevenue;
            yield return Tap("HotelOverview");
            yield return Tap("BoardFilter2");
            yield return Tap("BoardRoom201", "待退房");
            Assert.That(Read("RoomCount1"), Is.EqualTo("住 1 退 1"));
            Assert.That(Read("RoomDetail"), Does.Contain("自行离店"));
            yield return Tap("Primary","办理退房");
            Assert.That(Time.timeScale, Is.Zero);
            Assert.That(bridge.TryCheckOutDeparture(201), Is.False);
            Assert.That(Sim.Rooms.At(201).state, Is.EqualTo(RoomSimState.Dirty));
            Assert.That(loop.rooms.First(r => r.roomNumber == 201).currentState, Is.EqualTo(Room2DState.Dirty));
            Assert.That(loop.simulatedCheckoutCount, Is.EqualTo(1));
            Assert.That(loop.DepartureCount, Is.Zero);
            Assert.That(Read("RoomCount1"), Is.EqualTo("在住 1"));
            Assert.That(Sim.Cash, Is.EqualTo(cash));
            Assert.That(Sim.RoomIncomeToday, Is.EqualTo(earned));
            Assert.That(Sim.UnsettledRoomRevenue, Is.EqualTo(expected));
            Object.FindFirstObjectByType<SaveCoordinator>().SaveGame();
            SaveSlots.RequestLoad(1);
            yield return Boot();
            yield return Tap("MenuAction","继续经营");
            loop = Object.FindFirstObjectByType<Room2DPrototypeDemandLoop>();
            Assert.That(loop.DepartureCount, Is.Zero);
            Assert.That(HotelSimSceneBridge.Instance.TryCheckOutDeparture(201), Is.False);
            Assert.That(Sim.TryGetActiveStay(202, out var current), Is.True);
            Assert.That(current.reservationId, Is.EqualTo(guest.reservationId));
            Assert.That(Sim.UnsettledRoomRevenue, Is.EqualTo(expected));
        }

        [UnityTest]
        public IEnumerator PartialDelegationAndSavePreserveCountdownAndRealGuests()
        {
            yield return BeginShift();
            yield return Tap("OpportunityBar");
            yield return Tap("GiveKey202");
            var bridge = HotelSimSceneBridge.Instance;
            var loop = Object.FindFirstObjectByType<Room2DPrototypeDemandLoop>();
            Assert.That(loop.DepartureCount, Is.EqualTo(1));
            var room = loop.GetDepartureRoom(0);
            Assert.That(room.roomNumber, Is.EqualTo(201));
            Assert.That(Sim.HasActiveStay(201), Is.False);
            Assert.That(Sim.TryGetActiveStay(202, out var guest), Is.True);
            float before = loop.occupiedDurationSeconds - room.stateElapsedSeconds;
            int step = Mathf.Max(1, Mathf.FloorToInt(before * bridge.GameMinutesPerSecond / 2f));
            bridge.ApplyElapsedDelegation((step + .1) * 3600d / SimClock.MinutesPerDay);
            Assert.That(bridge.LastDelegation.minutes, Is.EqualTo(step));
            int checkpoint = Sim.Clock.CurrentMinute;
            float remaining = loop.occupiedDurationSeconds - room.stateElapsedSeconds;
            Assert.That(remaining, Is.EqualTo(before - step / bridge.GameMinutesPerSecond).Within(.01f));
            Assert.That(Sim.Rooms.At(201).state, Is.EqualTo(RoomSimState.Occupied));
            Object.FindFirstObjectByType<SaveCoordinator>().SaveGame();
            SaveSlots.RequestLoad(1);
            yield return Boot();
            bridge = HotelSimSceneBridge.Instance;
            loop = Object.FindFirstObjectByType<Room2DPrototypeDemandLoop>();
            Assert.That(loop.DepartureCount, Is.EqualTo(1));
            room = loop.GetDepartureRoom(0);
            Assert.That(room.roomNumber, Is.EqualTo(201));
            Assert.That(Sim.Clock.CurrentMinute, Is.EqualTo(checkpoint));
            Assert.That(loop.occupiedDurationSeconds - room.stateElapsedSeconds, Is.EqualTo(remaining).Within(.002f));
            int rest = Mathf.CeilToInt(remaining * bridge.GameMinutesPerSecond) + 1;
            bridge.ApplyElapsedDelegation((rest + .1) * 3600d / SimClock.MinutesPerDay);
            Assert.That(loop.DepartureCount, Is.Zero);
            Assert.That(Sim.Rooms.At(201).state, Is.Not.EqualTo(RoomSimState.Occupied));
            Assert.That(Sim.TryGetActiveStay(202, out var stillThere), Is.True);
            Assert.That(stillThere.reservationId, Is.EqualTo(guest.reservationId));
            Assert.That(stillThere.nightsLeft, Is.EqualTo(guest.nightsLeft));
        }

        [UnityTest]
        public IEnumerator OpeningShiftAndRepeatedDelegationNeverStrandUnbilledRooms()
        {
            yield return BeginShift();
            var loop = Object.FindFirstObjectByType<Room2DPrototypeDemandLoop>();
            Assert.That(Sim.Rooms.At(201).state, Is.EqualTo(RoomSimState.Occupied));
            Assert.That(Sim.HasActiveStay(201), Is.False);
            for (int day = 1; day <= 3; ++day)
            {
                HotelSimSceneBridge.Instance.DelegateUntilTomorrow();
                Assert.That(Sim.Clock.CurrentDay, Is.EqualTo(day+1));
                Assert.That(loop.DepartureCount, Is.Zero);
                Assert.That(Sim.Rooms.CountOf(RoomSimState.Occupied), Is.EqualTo(Sim.ActiveStayCount));
                Assert.That(loop.simulatedCheckoutCount, Is.EqualTo(1));
            }
            Assert.That(Sim.Rooms.At(201).state == RoomSimState.Occupied, Is.EqualTo(Sim.HasActiveStay(201)));
        }

        [UnityTest]
        public IEnumerator LegacyMorningRestoresOnlyOneUnbilledDepartureAndPausesUntilDecision()
        {
            yield return BeginShift();
            HotelSimSceneBridge.Instance.DelegateUntilTomorrow();
            yield return Settle();
            var loop = Object.FindFirstObjectByType<Room2DPrototypeDemandLoop>();
            var room = loop.rooms.First(r => !Sim.HasActiveStay(r.roomNumber) && r.roomNumber <= 206);
            int number = room.roomNumber;
            Sim.Rooms.SetState(number, RoomSimState.Occupied);
            room.SetState(Room2DState.Occupied);
            Object.FindFirstObjectByType<SaveCoordinator>().SaveGame();
            SaveSlots.RequestLoad(1);
            yield return Boot();
            yield return Tap("MenuAction","继续经营");
            loop = Object.FindFirstObjectByType<Room2DPrototypeDemandLoop>();
            Assert.That(Time.timeScale, Is.Zero);
            Assert.That(loop.DepartureCount, Is.EqualTo(1));
            room = loop.GetDepartureRoom(0);
            Assert.That(room.roomNumber, Is.EqualTo(number));
            float left = loop.occupiedDurationSeconds - room.stateElapsedSeconds;
            Assert.That(left, Is.EqualTo(loop.checkoutWaveFirstDelaySeconds).Within(.002f));
            yield return new WaitForSecondsRealtime(.2f);
            Assert.That(loop.occupiedDurationSeconds - room.stateElapsedSeconds, Is.EqualTo(left));
            HotelSimSceneBridge.Instance.ApplyElapsedDelegation(600);
            Assert.That(loop.DepartureCount, Is.Zero);
            Assert.That(loop.simulatedCheckoutCount, Is.EqualTo(1));
            Assert.That(Sim.Rooms.At(number).state == RoomSimState.Occupied, Is.EqualTo(Sim.HasActiveStay(number)));
        }

        [UnityTest]
        public IEnumerator CourtyardVisitorsCanReachEveryZoneAndRotatedPinsSwitchWithTheFloor()
        {
            SaveSlots.DefaultStart = HotelScale.Courtyard;
            SaveSlots.SetActiveSlot(2);
            yield return Boot();
            yield return BeginShift();
            Assert.That(FacilitySystem.VisitorSpots(4),Is.Empty);
            var backup = new WorldState();
            FacilitySystem.CaptureTo(backup);
            try
            {
                FacilitySystem.RestoreFrom(new WorldState {gymUnlocked=true});
                var rig = Object.FindFirstObjectByType<ManagerCameraRig>();
                var input = Object.FindFirstObjectByType<WorldInputController>();
                var tap = typeof(WorldInputController).GetMethod("HandleTap",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                foreach (int floor in new[] {3,4})
                {
                    var spots = FacilitySystem.VisitorSpots(floor);
                    Assert.That(spots.Count,Is.EqualTo(floor==3 ? 8 : 7));
                    var path = new NavMeshPath();
                    foreach (var point in spots)
                    {
                        Assert.That(NavMesh.SamplePosition(point,out var hit,.3f,-1),Is.True,point.ToString());
                        Assert.That(NavMesh.CalculatePath(FloorNavigator.StairExitOf(floor),hit.position,-1,path),Is.True);
                        Assert.That(path.status,Is.EqualTo(NavMeshPathStatus.PathComplete),point.ToString());
                    }
                    yield return Tap("FloorPicker");
                    yield return Tap("ViewFloor_"+floor);
                    yield return new WaitForSecondsRealtime(.4f);
                    yield return Tap("CycleCamera");
                    yield return new WaitForSecondsRealtime(.43f);
                    yield return Tap("TurnScene");
                    yield return new WaitForSecondsRealtime(.65f);
                    var pins = _hud.GetComponentsInChildren<TMP_Text>()
                        .Where(t=>t.transform.parent.name.StartsWith("LobbyPlace")).ToArray();
                    var label = pins.Single(t=>t.text.Contains(floor==3 ? "咖啡吧" : "单车区"));
                    Assert.That(pins.Any(t=>t.text.Contains("办公室")),Is.False);
                    Assert.That(pins.Any(t=>t.text.Contains(floor==3 ? "单车区" : "咖啡吧")),Is.False);
                    tap.Invoke(input,new object[]{(Vector2)label.transform.parent.position});
                    yield return new WaitForSecondsRealtime(.48f);
                    Assert.That(rig.ViewedFloor,Is.EqualTo(floor));
                    Assert.That(rig.FocusPoint.x,Is.GreaterThan(15f));
                    Assert.That(rig.FocusPoint.z*(floor==3 ? 1 : -1),Is.GreaterThan(3.5f));
                    Assert.That(rig.Zoom,Is.LessThan(9f));
                }
            }
            finally { FacilitySystem.RestoreFrom(backup); }
        }

        [UnityTest]
        public IEnumerator CounterTillShowsActualProfitAndRemembersEarnedBrass()
        {
            yield return BeginShift();
            yield return Tap("ReturnFrontDesk");
            yield return new WaitForSecondsRealtime(.48f);
            var till=GameObject.Find("World/Floor1/HotelLobbyAtelier/Atelier/CashRegister").transform;
            var window=till.GetComponentInChildren<TextMeshPro>();
            Assert.That(window.text,Is.EqualTo("收支"));
            Assert.That(till.Find("FirstReceipts").gameObject.activeSelf,Is.False);
            void Touch()
            {
                var point=(Vector2)Camera.main.WorldToScreenPoint(window.transform.position);
                typeof(WorldInputController).GetMethod("HandleTap",System.Reflection.BindingFlags.Instance |
                    System.Reflection.BindingFlags.NonPublic).Invoke(Object.FindFirstObjectByType<WorldInputController>(),new object[]{point});
            }
            Touch();
            yield return Settle();
            Assert.That(Buttons.Any(b=>b.name=="ForecastService"));
            yield return Tap("Close");
            var bridge=HotelSimSceneBridge.Instance;
            bridge.DelegateUntilTomorrow();
            yield return new WaitForSecondsRealtime(.44f);
            yield return Tap("SafeAction");
            yield return Tap("PayrollAction");
            yield return Tap("BankAction");
            yield return Tap("OpenDoors");
            yield return new WaitForSecondsRealtime(.45f);
            Assert.That(window.text,Is.EqualTo("+$"+Sim.Journal.Latest.profit));
            Assert.That(till.Find("FirstReceipts").gameObject.activeSelf);
            Touch();
            yield return Settle();
            Assert.That(Buttons.Any(b=>b.name=="TradingDay1"));
            yield return Tap("Close");
            Sim.Journey.State.longestStreak=3;
            Sim.RecordCashCredit(21000);
            yield return Tap("Overview");
            yield return Tap("DeskPage2");
            yield return Tap("ReviewPayoff");
            yield return Tap("CreditAccept");
            Assert.That(Sim.Journal.debtClearedDay,Is.EqualTo(2));
            yield return Tap("Close");
            yield return new WaitForSecondsRealtime(.34f);
            Assert.That(till.Find("ThreeGoodNights").gameObject.activeSelf);
            Assert.That(till.Find("PaidInFull").gameObject.activeSelf);
        }

        [UnityTest]
        public IEnumerator WindowSignIsReadableOnBothSidesAndOpensTheRealOfferPage()
        {
            yield return BeginShift();
            yield return Tap("ReturnFrontDesk");
            yield return Tap("CycleCamera");
            yield return new WaitForSecondsRealtime(.4f);
            var entry = _hud.GetComponentsInChildren<TMP_Text>().Single(t => t.text == "主入口 ›");
            const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance
                | System.Reflection.BindingFlags.NonPublic;
            var input = Object.FindFirstObjectByType<WorldInputController>();
            var tap = typeof(WorldInputController).GetMethod("HandleTap",flags);
            var pin = RectTransformUtility.WorldToScreenPoint(null,entry.transform.parent.position);
            tap.Invoke(input,new object[]{pin});
            yield return new WaitForSecondsRealtime(.5f);
            var sign = GameObject.Find("World/Floor1/HotelLobbyAtelier/Atelier/WindowBoard");
            Assert.That(sign,Is.Not.Null);
            var letters = sign.GetComponentsInChildren<TextMeshPro>();
            Assert.That(letters.Length,Is.EqualTo(2));
            foreach (var text in letters)
            {
                text.ForceMeshUpdate();
                Assert.That(text.text,Does.Contain("今日推荐"));
                Assert.That(text.isTextOverflowing,Is.False);
            }
            var screen = Camera.main.WorldToScreenPoint(sign.transform.position + Vector3.up * .9f);
            Assert.That(screen.x,Is.InRange(0f,(float)Screen.width));
            Assert.That(screen.y,Is.InRange(0f,(float)Screen.height));
            tap.Invoke(input,new object[]{(Vector2)screen});
            yield return Settle();
            Assert.That(Buttons.Any(b => b.name == "WindowWork"),Is.True);
            Assert.That(Sim.Special.room,Is.Zero);
        }

        [UnityTest]
        public IEnumerator ProfitHistoryPicksARealDayAndNeverReplacesTheLiveBankAccount()
        {
            yield return BeginShift();
            yield return Tap("ViewMoney");
            Assert.That(Buttons.Any(b=>b.name=="OpenJournal"),Is.False);
            yield return Tap("Close");
            var bridge=HotelSimSceneBridge.Instance;
            bridge.DelegateUntilTomorrow();
            yield return new WaitForSecondsRealtime(.4f);
            yield return Tap("ReportStatement");
            yield return Tap("ReportJournal");
            Assert.That(Sim.Journal.Latest.profit,Is.EqualTo(Sim.OperatingProfit(bridge.LastInterestAccrued)));
            yield return Tap("TradingDay1");
            yield return Tap("BackFromJournal");
            yield return Tap("ReportPayments");
            yield return Tap("SafeAction");
            yield return Tap("PayrollAction");
            yield return Tap("BankAction");
            yield return Tap("OpenDoors");
            yield return new WaitForSecondsRealtime(.3f);
            bridge.DelegateUntilTomorrow();
            yield return new WaitForSecondsRealtime(.4f);
            yield return Tap("ReportStatement");
            yield return Tap("ReportJournal");
            yield return Tap("TradingDay1");
            Assert.That(_hud.GetComponentsInChildren<TMP_Text>().Any(t=>t.name=="Property" && t.text.Contains("第 1 天")));
            var slip=Sim.Journal.MorningFor(1);
            Assert.That(slip.HasActivity);
            Assert.That(_hud.GetComponentsInChildren<TMP_Text>().Single(t=>t.name=="PaymentAmounts").text,
                Does.Contain("$"+slip.wagesPaid).And.Contain("$"+slip.loanPaid));
            yield return Tap("BestTradingDay");
            yield return Tap("ReportPayments");
            yield return Tap("OpenDoors");
            yield return new WaitForSecondsRealtime(.32f);
            yield return Tap("ViewMoney");
            yield return Tap("OpenJournal");
            int cash=Sim.Cash;
            yield return Tap("TradingDay1");
            Assert.That(Buttons.Any(b=>b.name=="JournalBills"),Is.False);
            yield return Tap("TradingDay2");
            yield return Tap("JournalBills");
            Assert.That(Buttons.Any(b=>b.name.StartsWith("ExplainBill")));
            Assert.That(Sim.Cash,Is.EqualTo(cash));
        }

        [UnityTest]
        public IEnumerator GrowthRepaymentCanBeComparedAndLockedWithoutSpending()
        {
            yield return BeginShift();
            yield return Tap("OpportunityBar");
            yield return Tap("GiveKey202");
            yield return Tap("SeeGuestRoom");
            Sim.Journey.Collect(80);
            Sim.Journey.RestoreRoom(201);
            Sim.Journey.RenovateRoom(201);
            Sim.Journey.State.longestStreak=3;
            Sim.Journey.State.earnedSafeLevel=2;
            yield return Tap("Overview");
            yield return Tap("ClaimAward");
            yield return Tap("ReviewGrowth");
            yield return Tap("ConfirmGrowth");
            yield return AfterLoad();
            yield return Tap("FinishArrival");
            if (Time.timeScale>0) yield return Tap("PlanningPause");
            var economy=Object.FindFirstObjectByType<EconomySystem>();
            Sim.RecordCashCredit(22000);
            Sim.RecordMiscIncome(2000);
            int cash=Sim.Cash, debt=economy.Loan.Balance;
            yield return Tap("Overview");
            yield return Tap("DeskPage2");
            yield return Tap("ReviewPayoff");
            yield return Tap("CreditCancel");
            yield return Tap("FinancePlan");
            Assert.That(Sim.KeepSmallInstallments);
            Assert.That(Sim.Cash,Is.EqualTo(cash));
            Assert.That(economy.Loan.Balance,Is.EqualTo(debt));
            yield return Tap("Close");
            HotelSimSceneBridge.Instance.DelegateUntilTomorrow();
            yield return new WaitForSecondsRealtime(.42f);
            cash=Sim.Cash;
            debt=economy.Loan.Balance;
            var previous=Buttons.Single(b=>b.name=="BankAction");
            yield return Tap("BankPlan");
            Assert.That(Sim.KeepSmallInstallments,Is.False);
            Assert.That(Sim.SuggestedInstallment(debt,HotelSimSceneBridge.Instance.LastInterestAccrued),Is.EqualTo(300));
            previous.onClick.Invoke();
            Assert.That(Sim.Cash,Is.EqualTo(cash));
            Assert.That(economy.Loan.Balance,Is.EqualTo(debt));
            yield return Tap("BankAction");
            Assert.That(economy.Loan.Balance,Is.EqualTo(debt-300));
            Assert.That(Sim.Cash,Is.EqualTo(cash-300));
            Assert.That(Buttons.Any(b=>b.name=="BankPlan"),Is.False);
            Assert.That(_hud.GetComponentsInChildren<TMP_Text>().Any(t=>t.name=="ReportReceipt" && t.text.Contains("债务减少")));
        }

        [UnityTest]
        public IEnumerator FirstPaymentMatchesLedgerAndCannotBePaidTwiceByHandoff()
        {
            yield return BeginShift();
            var bridge=HotelSimSceneBridge.Instance;
            var economy=Object.FindFirstObjectByType<EconomySystem>();
            bridge.DelegateUntilTomorrow();
            yield return new WaitForSecondsRealtime(.36f);
            int profit=Sim.LastSettlement.NetProfit-Sim.WagesAccruedToday-bridge.LastInterestAccrued;
            int amount=SimMath.RoundToInt(profit*.35f);
            Assert.That(amount,Is.InRange(11,149));
            Assert.That(Sim.SuggestedInstallment(economy.Loan.Balance,bridge.LastInterestAccrued),Is.EqualTo(amount));
            Assert.That(_hud.GetComponentsInChildren<TMP_Text>().Any(t=>t.text.Contains("净利的 35%")),Is.True);
            int owed=Sim.Payroll.Owed, cash=Sim.Cash+Sim.Safebox.Balance, debt=economy.Loan.Balance;
            Assert.That(economy.RepayInstallment(amount+1,bridge.LastInterestAccrued),Is.Zero);
            var button=Buttons.Single(b=>b.name=="BankAction");
            HotelHudPointer.Tap(_hud,button);
            button.onClick.Invoke();
            yield return Settle();
            Assert.That(Sim.Cash+Sim.Safebox.Balance,Is.EqualTo(cash-amount));
            Assert.That(economy.Loan.Balance,Is.EqualTo(debt-amount));
            bridge.ApplyElapsedDelegation(6);
            Assert.That(economy.Loan.Balance,Is.EqualTo(debt-amount));
            Assert.That(Sim.Cash+Sim.Safebox.Balance,Is.EqualTo(cash-amount-owed));
            Assert.That(Sim.Payroll.Owed,Is.Zero);
        }

        [UnityTest]
        public IEnumerator DelegatedShiftPaysTheExactOfferShownBeforePayroll()
        {
            yield return BeginShift();
            var bridge=HotelSimSceneBridge.Instance;
            var economy=Object.FindFirstObjectByType<EconomySystem>();
            bridge.DelegateUntilTomorrow();
            yield return new WaitForSecondsRealtime(.36f);
            int debt=economy.Loan.Balance;
            int expected=Sim.SuggestedInstallment(debt,bridge.LastInterestAccrued);
            Assert.That(expected,Is.Positive);
            bridge.ApplyElapsedDelegation(6);
            Assert.That(economy.Loan.Balance,Is.EqualTo(debt-expected));
            Assert.That(bridge.LastDelegation.requestedByPlayer,Is.False);
            Assert.That(bridge.LastDelegation.stoppedAtClose,Is.False);
            Assert.That(bridge.LastDelegation.loanPaid,Is.EqualTo(expected));
            Assert.That(bridge.LastDelegation.LastClosedDay,Is.Zero);
            Assert.That(Sim.Journal.MorningFor(1).loanPaid,Is.EqualTo(expected));
            Assert.That(Sim.Payroll.Owed,Is.Zero);
        }

        private IEnumerator OpenDayTwoAfterFullFit()
        {
            yield return BeginShift();
            yield return Tap("Pricing");
            yield return Tap("DeskPage3");
            yield return Tap("WindowWork");
            yield return Tap("Room_207");
            yield return Tap("Secondary");
            yield return Tap("ReviewRoomFullFit");
            yield return Tap("ConfirmRoomWork");
            HotelSimSceneBridge.Instance.DelegateUntilTomorrow();
            yield return new WaitForSecondsRealtime(.35f);
            yield return Tap("SafeAction");
            yield return Tap("PayrollAction");
            yield return Tap("BankAction");
            yield return Tap("OpenDoors");
            yield return new WaitForSecondsRealtime(.35f);
        }

        [UnityTest]
        public IEnumerator EveningManagerPauseLetsUsReadARequestAndCloseExactlyOnce()
        {
            yield return OpenDayTwoAfterFullFit();
            yield return Tap("Pricing");
            yield return Tap("DeskPage3");
            yield return Tap("ReviewSpecial207");
            yield return Tap("PostSpecial");
            yield return Tap("Close");
            if (Time.timeScale>0) yield return Tap("PlanningPause");
            var bridge=HotelSimSceneBridge.Instance;
            int start=Sim.Clock.CurrentMinute, cash=Sim.Cash;
            yield return Tap("Overview");
            yield return Tap("DeskPage3");
            yield return Tap("PauseForRequests");
            yield return new WaitForSecondsRealtime(.36f);
            Assert.That(Sim.Clock.CurrentMinute,Is.EqualTo(21*60));
            Assert.That(Sim.Clock.CurrentDay,Is.EqualTo(2));
            Assert.That(Time.timeScale,Is.Zero);
            Assert.That(bridge.LastDelegation.stoppedForVisits);
            Assert.That(bridge.TryDelegateToEvening(),Is.False);
            int arrivals=bridge.LastDelegation.guests;
            var life=Object.FindFirstObjectByType<GuestLifeDirector>();
            Assert.That(life.TrackedResidents, Is.EqualTo(Sim.ActiveStayCount).And.Positive);
            Assert.That(life.GuestsOnTheMove, Is.Zero, "Served guests cannot queue again at the door");
            Assert.That(Sim.PreviewVisit(201,out var vip),Is.True);
            yield return Tap("ReadRequest201");
            Texture Photo() => _hud.GetComponentsInChildren<RawImage>().Single(x=>x.name=="GuestPhoto").texture;
            var portrait=Photo();
            Assert.That(portrait,Is.Not.Null);
            yield return Tap("ComfortLinen");
            yield return Tap("ConfirmVisit");
            Assert.That(Sim.PreviewRoomBill(201,out var improved));
            Assert.That(improved.Net,Is.EqualTo(vip.bestNet).And.GreaterThan(vip.before.Net));
            Assert.That(Photo(),Is.SameAs(portrait));
            Assert.That(improved.HasVisitComparison);
            string prior=(100*vip.before.satisfaction).ToString("0.#")+"%";
            Assert.That(_hud.GetComponentsInChildren<TMP_Text>().Any(t=>t.text.Contains(prior)));
            Assert.That(Sim.Cash,Is.EqualTo(cash));
            var finish=Buttons.Single(x=>x.name=="CloseAfterVisits");
            HotelHudPointer.Tap(_hud,finish);
            finish.onClick.Invoke();
            yield return new WaitForSecondsRealtime(.45f);
            Assert.That(bridge.AwaitingMorningReport);
            Assert.That(bridge.TryDelegateToEvening(),Is.False);
            Assert.That(Sim.Clock.CurrentDay,Is.EqualTo(3));
            Assert.That(Sim.Clock.CurrentMinute,Is.EqualTo(SimClock.DayStartMinute));
            Assert.That(Sim.LastRoomBills.Single(b=>b.room==201),Is.EqualTo(improved));
            Assert.That(bridge.LastDelegation.guests,Is.GreaterThanOrEqualTo(arrivals));
            Assert.That(life.TrackedResidents,Is.EqualTo(Sim.ActiveStayCount));
            Assert.That(life.GuestsOnTheMove,Is.Zero);
            Assert.That(bridge.LastDelegation.startMinute,Is.EqualTo(start));
            Assert.That(bridge.LastDelegation.minutes,Is.EqualTo(SimClock.DayEndMinute-start));
            Assert.That(bridge.LastDelegation.daysClosed,Is.EqualTo(1));
            Assert.That(bridge.LastDelegation.receipts,Is.EqualTo(Sim.LastSettlement.netToSafebox+Sim.LastSettlement.overflowed));
            Assert.That(bridge.LastDelegation.wagesPaid,Is.Zero);
            Assert.That(Sim.Journal.MorningFor(2).HasActivity,Is.False);
        }

        [UnityTest]
        public IEnumerator ServiceCallReviewIsOptionalAndOneDecisionSurvivesReload()
        {
            yield return BeginShift();
            var events=Object.FindFirstObjectByType<DailyEventInteraction>();
            int wait=events.Today.minute-Sim.Clock.CurrentMinute+4;
            HotelSimSceneBridge.Instance.ApplyElapsedDelegation((wait+.25)*3600/SimClock.MinutesPerDay);
            yield return new WaitForSecondsRealtime(.55f);
            Assert.That(events.Today.id,Is.EqualTo("influencer"));
            Assert.That(events.HasActiveEvent);
            var envelope=GameObject.Find("LetterWithSeal");
            Assert.That(envelope,Is.Not.Null);
            Assert.That(envelope.GetComponent<Collider>(),Is.Null);
            Vector3 position=envelope.transform.position;
            int cash=Sim.Cash, prestige=ManagerReputation.Prestige;
            const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance
                | System.Reflection.BindingFlags.NonPublic;
            var input = Object.FindFirstObjectByType<WorldInputController>();
            var tap = typeof(WorldInputController).GetMethod("HandleTap",flags);
            tap.Invoke(input,new object[]{(Vector2)Camera.main.WorldToScreenPoint(position)});
            yield return Settle();
            Assert.That(_hud.GetComponentsInChildren<TMP_Text>().Any(t=>t.text.Contains("旅行博主")));
            yield return Tap("CallLater");
            Assert.That(events.HasActiveEvent);
            Assert.That(Sim.Cash,Is.EqualTo(cash));
            Assert.That(Vector3.Distance(envelope.transform.position,position),Is.LessThan(.01f));
            Object.FindFirstObjectByType<SaveCoordinator>().SaveGame();
            var when=events.Today;
            SaveSlots.RequestLoad(1);
            yield return Boot();
            yield return Tap("MenuAction","继续经营");
            yield return new WaitForSecondsRealtime(.45f);
            events=Object.FindFirstObjectByType<DailyEventInteraction>();
            Assert.That(events.Today,Is.EqualTo(when));
            yield return Tap("Go");
            var confirm=Buttons.Single(b=>b.name=="CallOption0");
            HotelHudPointer.Tap(_hud,confirm);
            confirm.onClick.Invoke();
            yield return Settle();
            Assert.That(Sim.Cash,Is.EqualTo(cash-50));
            Assert.That(ManagerReputation.Prestige,Is.EqualTo(prestige+1));
            Assert.That(events.HasActiveEvent,Is.False);
            Assert.That(events.Today.closed);
            Assert.That(GameObject.Find("LetterWithSeal"),Is.Null);
            yield return Tap("CallDone");
            Object.FindFirstObjectByType<SaveCoordinator>().SaveGame();
            SaveSlots.RequestLoad(1);
            yield return Boot();
            yield return Tap("MenuAction","继续经营");
            Assert.That(Object.FindFirstObjectByType<DailyEventInteraction>().Today.closed);
            Assert.That(Sim.Cash,Is.EqualTo(cash-50));
            Assert.That(ManagerReputation.Prestige,Is.EqualTo(prestige+1));
            Assert.That(Sim.PendingFeature,Is.EqualTo(1));
            yield return Tap("HouseEvent");
            yield return Tap("Ticket1");
            var q=Sim.QuoteEvent(HouseVenue.GardenTea,true);
            yield return Tap("ReadersNext");
            Assert.That(_hud.GetComponentsInChildren<TMP_Text>().Any(t=>t.text.Contains("推荐已留给明天")));
            yield return Tap("ReadersNow");
            yield return Tap("Ticket1");
            yield return Tap("Venue2");
            yield return Tap("Venue1");
            Assert.That(Sim.PendingFeature,Is.EqualTo(1));
            Assert.That(Sim.EventSalesToday,Is.Zero);
            yield return Tap("OpenEvent");
            Assert.That(Sim.PendingFeature,Is.Zero);
            Assert.That(Sim.EventSalesToday,Is.EqualTo(q.Gross));
            Assert.That(Sim.Cash,Is.EqualTo(cash-50));
            Assert.That(Sim.HouseEvent.readers,Is.EqualTo(q.readers));
        }

        [UnityTest]
        public IEnumerator SellTodayAndKeepTheWriterForTomorrow()
        {
            yield return BeginShift();
            var bridge=HotelSimSceneBridge.Instance;
            var events=Object.FindFirstObjectByType<DailyEventInteraction>();
            int wait=events.Today.minute-Sim.Clock.CurrentMinute+4;
            bridge.ApplyElapsedDelegation((wait+.25)*3600/SimClock.MinutesPerDay);
            yield return new WaitForSecondsRealtime(.45f);
            yield return Tap("Go");
            var best=Sim.BestProgram(false);
            Assert.That(_hud.GetComponentsInChildren<TMP_Text>().Single(t=>t.name=="Regular").text,
                Does.Contain("$"+best.Margin));
            yield return Tap("CallOption0");
            yield return Tap("PlanForReaders");
            yield return Tap("ReadersNext");
            var price=Sim.Cash;
            yield return Tap("OpenEvent");
            Assert.That(Sim.HouseEvent.Margin, Is.EqualTo(best.Margin));
            Assert.That(Sim.HouseEvent.readers, Is.Zero);
            Assert.That(Sim.PendingFeature, Is.EqualTo(1));
            yield return Tap("OpenEvent");
            bridge.DelegateUntilTomorrow();
            yield return new WaitForSecondsRealtime(.5f);
            yield return Tap("ReportStatement");
            Assert.That(_hud.GetComponentsInChildren<TMP_Text>().Any(t=>t.text.Contains("已付 $50")));
            Assert.That(Sim.Cash, Is.EqualTo(price));
            yield return Tap("OpenDoors");
            yield return new WaitForSecondsRealtime(.36f);
            Assert.That(Sim.CanReserveReaders,Is.False);
            var next=Sim.BestProgram(true);
            yield return Tap("HouseEvent");
            Assert.That(Buttons.Any(b=>b.name=="ReadersNext"),Is.False);
            yield return Tap("OpenEvent");
            Assert.That(Sim.HouseEvent.readers, Is.EqualTo(next.readers));
            Assert.That(Sim.EventSalesToday, Is.EqualTo(next.Gross));
            Assert.That(Sim.PendingFeature, Is.Zero);
            Assert.That(Sim.HouseEvent.usedFeatureDay, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator RegularsArriveAfterTheAwardAndPayForOneRealSeat()
        {
            yield return BeginShift();
            Sim.HouseEvent.lifetimeTickets = 9;
            Sim.HouseEvent.venuesPlayed = 2;
            string Record() => _hud.GetComponentsInChildren<TMP_Text>().Single(t=>t.name=="EventArchive").text;
            yield return Tap("HouseEvent");
            StringAssert.Contains("本场达标",Record());
            Assert.That(GameObject.Find("RegularsRosettes"),Is.Null);
            yield return Tap("OpenEvent");
            StringAssert.Contains("金花章",Record());
            Assert.That(GameObject.Find("RegularsRosettes"),Is.Not.Null);
            Assert.That(Sim.HouseEvent.EarnedThisShow,Is.True);
            Assert.That(Sim.HouseEvent.regularTicket,Is.False);
            yield return Tap("OpenEvent");
            HotelSimSceneBridge.Instance.DelegateUntilTomorrow();
            yield return new WaitForSecondsRealtime(.6f);
            yield return Tap("ReportReview");
            Assert.That(_hud.GetComponentsInChildren<TMP_Text>().Any(t=>t.name=="Body" && t.text?.Contains("金花章")==true));
            yield return Tap("OpenDoors");
            yield return new WaitForSecondsRealtime(.35f);
            yield return Tap("HouseEvent");
            yield return Tap("Venue1");
            yield return Tap("Ticket1");
            StringAssert.Contains("常客",Record());
            Assert.That(GameObject.Find("RegularsRosettes"),Is.Not.Null);
            int gross = Sim.QuoteEvent(HouseVenue.GardenTea,true).Gross;
            yield return Tap("OpenEvent");
            StringAssert.Contains("$23",Record());
            Assert.That(Sim.HouseEvent.regularTicket,Is.True);
            Assert.That(Sim.HouseEvent.localBuyers,Is.EqualTo(1));
            Assert.That(Sim.EventSalesToday,Is.EqualTo(gross));
        }

        [UnityTest]
        public IEnumerator ServiceCallKeepsItsActualDeadlineWhenTheManagerSkipsPastLunch()
        {
            yield return BeginShift();
            var events=Object.FindFirstObjectByType<DailyEventInteraction>();
            var planned=events.Today;
            Assert.That(planned.day, Is.EqualTo(1));
            Assert.That(planned.minute,Is.GreaterThan(Sim.Clock.CurrentMinute));
            Assert.That(planned.Deadline,Is.LessThanOrEqualTo(DelegationPolicy.VisitMinute));
            HotelSimSceneBridge.Instance.TryDelegateToEvening();
            yield return Settle();
            Assert.That(events.HasActiveEvent,Is.False);
            Assert.That(events.Today.closed);
            Assert.That(Sim.AlarmPending,Is.False,"No morning or afternoon case should start at 21:00");
            Assert.That(ManagerPhone.Instance.Notes.All(n=>n.Floor<HotelFloorPlan.Floors));
            Object.FindFirstObjectByType<SaveCoordinator>().SaveGame();
            SaveSlots.RequestLoad(1);
            yield return Boot();
            yield return Tap("MenuAction","继续经营");
            events=Object.FindFirstObjectByType<DailyEventInteraction>();
            Assert.That(events.Today.id, Is.EqualTo(planned.id));
            Assert.That(events.Today.Deadline, Is.EqualTo(planned.Deadline));
            Assert.That(events.Today.closed);
            Assert.That(events.HasActiveEvent,Is.False);
            Assert.That(ManagerPhone.Instance.Notes.Any(n=>n.Id=="event"),Is.False);
        }

        [UnityTest]
        public IEnumerator RealInspectionReachesTheRoomBillsAndTheNextMorningOnlyOnce()
        {
            yield return BeginShift();
            var bridge=HotelSimSceneBridge.Instance;
            bridge.DelegateUntilTomorrow();
            yield return new WaitForSecondsRealtime(.6f);
            yield return Tap("OpenDoors");
            yield return new WaitForSecondsRealtime(.45f);
            var events=Object.FindFirstObjectByType<DailyEventInteraction>();
            var scheduled=events.Today;
            Assert.That(scheduled.id,Is.EqualTo("health_inspector"));
            var wait=scheduled.minute-Sim.Clock.CurrentMinute+4;
            bridge.ApplyElapsedDelegation((wait+.25)*3600/SimClock.MinutesPerDay);
            yield return new WaitForSecondsRealtime(.4f);
            yield return Tap("Go");
            Assert.That(events.Quote(1,out var option));
            Assert.That(option.decision.Count,Is.Positive);
            int cash=Sim.Cash;
            yield return Tap("CallOption1");
            Assert.That(Sim.LastService,Is.EqualTo(option.decision));
            Assert.That(Sim.Cash,Is.EqualTo(cash));
            yield return Tap("CallDone");
            Object.FindFirstObjectByType<SaveCoordinator>().SaveGame();
            SaveSlots.RequestLoad(1);
            yield return Boot();
            yield return Tap("MenuAction","继续经营");
            Assert.That(Sim.LastService,Is.EqualTo(option.decision));
            Assert.That(Object.FindFirstObjectByType<DailyEventInteraction>().Today.closed);
            HotelSimSceneBridge.Instance.DelegateUntilTomorrow();
            yield return new WaitForSecondsRealtime(.5f);
            yield return Tap("ReportReview");
            Assert.That(Sim.LastRoomBills.Sum(b=>b.serviceNet),Is.EqualTo(option.decision.estimate));
            Assert.That(_hud.GetComponentsInChildren<TMP_Text>().Count(t=>t.name=="Body" &&
                t.text?.Contains("扣佣后房费变化")==true),Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator EveningManagerCanLeaveRequestsAloneWithoutChargingOrConsumingTheVisit()
        {
            yield return BeginShift();
            var bridge=HotelSimSceneBridge.Instance;
            yield return Tap("Overview");
            yield return Tap("DeskPage3");
            yield return Tap("PauseForRequests");
            Assert.That(bridge.LastDelegation.stoppedForVisits);
            Assert.That(Sim.CanVisit);
            Assert.That(Sim.Clock.CurrentMinute,Is.EqualTo(21*60));
            yield return Tap("CloseAfterVisits");
            yield return new WaitForSecondsRealtime(.35f);
            Assert.That(bridge.LastDelegation.stoppedAtClose);
            Assert.That(Sim.Clock.CurrentDay,Is.EqualTo(2));
            Assert.That(Sim.LastRoomBills.All(b=>b.visit.day==0));
            Assert.That(Sim.TodaysVisit.day,Is.Zero);
            Assert.That(Sim.Journal.Latest.day,Is.EqualTo(1));
            Assert.That(Sim.Journal.Latest.ratingAtClose,Is.EqualTo(Sim.Reputation.Stars).Within(.001f));
        }

        [UnityTest]
        public IEnumerator OneWarmGestureChangesTheRealBillAfterSaveAndKeepsOtherRoomsIntact()
        {
            yield return OpenDayTwoAfterFullFit();
            yield return Tap("Pricing");
            yield return Tap("DeskPage3");
            yield return Tap("ReviewSpecial207");
            yield return Tap("PostSpecial");
            yield return Tap("Close");
            if (Time.timeScale>0) yield return Tap("PlanningPause");
            HotelSimSceneBridge.Instance.ApplyElapsedDelegation(3250);
            yield return new WaitForSecondsRealtime(.56f);
            var before=Object.FindFirstObjectByType<GuestLifeDirector>();
            Assert.That(before.GuestsOnTheMove, Is.Zero);
            int outside=before.GuestsOutOfHotel;
            Assert.That(Sim.PreviewVisit(201,out var vip),Is.True);
            Assert.That(vip.wish,Is.EqualTo(GuestComfort.Linen));
            Assert.That(Sim.PreviewVisit(202,out var neighbour),Is.True);
            int cash=Sim.Cash, balance=Sim.Safebox.Balance;
            yield return Tap("ViewMoney");
            yield return Tap("GuestFollowUp");
            yield return Tap("ReadRequest202");
            yield return Tap("ComfortTea");
            yield return Tap("OtherRequests");
            Assert.That(Sim.CanVisit,Is.True);
            yield return Tap("ReadRequest201");
            Assert.That(Buttons.Single(b=>b.name=="ConfirmVisit").interactable,Is.False);
            yield return Tap("ComfortTea");
            yield return Tap("ComfortLinen");
            yield return Tap("ConfirmVisit");
            Assert.That(Sim.CanVisit,Is.False);
            Assert.That(Sim.Cash,Is.EqualTo(cash));
            Assert.That(Sim.Safebox.Balance,Is.EqualTo(balance));
            Assert.That(Sim.PreviewRoomBill(201,out var improved),Is.True);
            Assert.That(improved.Net,Is.EqualTo(vip.bestNet));
            Assert.That(improved.visit.Matched,Is.True);
            yield return Tap("FollowUpRoom");
            Assert.That(RoomSelection.Selected,Is.EqualTo(201));
            yield return new WaitForSecondsRealtime(.38f);
            var linen = Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)
                .Single(t=>t.name.StartsWith("Status_GuestService_"));
            Assert.That(linen.name, Is.EqualTo("Status_GuestService_Linen"));
            Assert.That(linen.GetComponent<Collider>(),Is.Null);
            Assert.That(Vector3.Distance(linen.bounds.center,HotelFloorPlan.Room(201).Centre),Is.LessThan(2.8f));
            Assert.That(Object.FindFirstObjectByType<ManagerCameraRig>().ShowingGuestView,Is.True);
            Object.FindFirstObjectByType<SaveCoordinator>().SaveGame();
            SaveSlots.RequestLoad(1);
            yield return Boot();
            yield return Tap("MenuAction","继续经营");
            if (Time.timeScale>0) yield return Tap("PlanningPause");
            var resumed=Object.FindFirstObjectByType<GuestLifeDirector>();
            Assert.That(resumed.TrackedResidents, Is.EqualTo(Sim.ActiveStayCount).And.Positive);
            Assert.That(resumed.GuestsOnTheMove, Is.Zero);
            Assert.That(resumed.GuestsOutOfHotel, Is.EqualTo(outside));
            yield return Tap("ViewMoney");
            yield return Tap("GuestFollowUp");
            Assert.That(Buttons.Any(b=>b.name=="ConfirmVisit"),Is.False);
            Assert.That(Buttons.Any(b=>b.name=="FollowUpRoom"),Is.True);
            yield return Tap("FollowUpRoom");
            var rig = Object.FindFirstObjectByType<ManagerCameraRig>();
            Assert.That(rig.ShowingGuestView,Is.True);
            Assert.That(Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)
                .Count(t=>t.name=="Status_GuestService_Linen"),Is.EqualTo(1));
            HotelSimSceneBridge.Instance.DelegateUntilTomorrow();
            yield return new WaitForSecondsRealtime(.4f);
            Assert.That(rig.ShowingGuestView,Is.False);
            Assert.That(rig.IsRoomFramed,Is.True);
            Assert.That(Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)
                .Any(t=>t.name.StartsWith("Status_GuestService_")),Is.False);
            Assert.That(Sim.LastRoomBills.Single(b=>b.room==201),Is.EqualTo(improved));
            Assert.That(Sim.LastRoomBills.Single(b=>b.room==202),Is.EqualTo(neighbour.before));
            Assert.That(Sim.LastRoomBills.Count(b=>b.visit.day>0),Is.EqualTo(1));
            Assert.That(_hud.GetComponentsInChildren<TMP_Text>().Any(t=>t.text.Contains(
                (100*vip.before.satisfaction).ToString("0.#")+"%")));
            Assert.That(_hud.GetComponentsInChildren<TMP_Text>().Any(t=>t.text.Contains("住客回访")
                && t.text.Contains("201") && t.text.Contains("$"+improved.Recovered)),Is.True);
        }

        [UnityTest]
        public IEnumerator ReclaimedRoomCanBeAdvertisedWithdrawnAndSoldOnceAfterReload()
        {
            yield return OpenDayTwoAfterFullFit();
            int cash = Sim.Cash;
            yield return Tap("Pricing");
            yield return Tap("DeskPage3");
            yield return Tap("ReviewSpecial207");
            Assert.That(Sim.Special.room, Is.Zero);
            yield return Tap("PostSpecial");
            var offer = Sim.Special;
            Assert.That(offer.price, Is.EqualTo(187));
            yield return Tap("RemoveSpecial");
            Assert.That(Sim.ReadSpecialStatus(), Is.EqualTo(SpecialStatus.None));
            yield return Tap("ReviewSpecial207");
            yield return Tap("PostSpecial");
            Assert.That(Sim.Cash, Is.EqualTo(cash));
            Object.FindFirstObjectByType<SaveCoordinator>().SaveGame();
            SaveSlots.RequestLoad(1);
            yield return Boot();
            Assert.That(Sim.Special, Is.EqualTo(offer));
            yield return Tap("MenuAction","继续经营");
            HotelSimSceneBridge.Instance.DelegateUntilTomorrow();
            yield return new WaitForSecondsRealtime(.35f);
            Assert.That(Sim.Special.sold, Is.True);
            var bill = Sim.LastRoomBills.Single(b => b.specialListPrice != 0);
            Assert.That(bill.room, Is.EqualTo(207));
            Assert.That(bill.locked, Is.EqualTo(187));
            Assert.That(bill.specialListPrice, Is.EqualTo(220));
            Assert.That(bill.commission, Is.Zero);
            Assert.That(Sim.ReceiptsFor(207).firstBill, Is.EqualTo(bill.paid));
            Assert.That(Sim.LastRoomBills.Sum(b => b.paid), Is.EqualTo(Sim.RoomIncomeToday));
            Assert.That(_hud.GetComponentsInChildren<TMP_Text>()
                .Any(t => t.text.Contains("推荐房成交") && t.text.Contains("207")),Is.True);
        }

        [UnityTest]
        public IEnumerator PausedHandoverFurnishesTheRoomsAndTwoFirstNightsMatchTheDeskBills()
        {
            yield return BeginShift();
            var bridge = HotelSimSceneBridge.Instance;
            foreach (int n in new[] {207,208})
            {
                yield return Tap("HotelOverview");
                yield return Tap("BoardRoom" + n);
                yield return Tap("Primary","免费清理");
            }
            int minute = 12*60+40;
            bridge.ApplyElapsedDelegation((minute-Sim.Clock.CurrentMinute+.1)*3600d/SimClock.MinutesPerDay);
            yield return new WaitForSecondsRealtime(1.65f);
            Assert.That(Time.timeScale,Is.Zero);
            Assert.That(Sim.Clock.CurrentMinute,Is.EqualTo(minute));
            Assert.That(Object.FindObjectsByType<FloatingTextFx>(FindObjectsSortMode.None),Is.Empty);
            foreach (int n in new[] {207,208})
            {
                var view = GameObject.Find("World").GetComponentsInChildren<RoomFurnitureView>(true)
                    .Single(v => v.name == "Room_" + n);
                Assert.That(view.FindModel(FurnitureSlot.Bed),Is.Not.Null);
                Assert.That(view.FindModel(FurnitureSlot.Bathroom),Is.Not.Null);
                Assert.That(Sim.ReceiptsFor(n).Received,Is.Zero);
            }
            Assert.That(Sim.FirstSalePriority(207),Is.True);
            yield return Tap("HotelOverview");
            yield return Tap("BoardRoom207");
            Assert.That(_hud.GetComponentsInChildren<TMP_Text>()
                .Any(t=>t.name=="RoomDetail" && t.text.Contains("首单优先")),Is.True);
            bridge.DelegateUntilTomorrow();
            yield return new WaitForSecondsRealtime(.42f);
            int net = 0;
            foreach (int n in new[] {207,208})
            {
                var row = Sim.ReceiptsFor(n);
                Assert.That(row.nights,Is.EqualTo(1));
                int paid = Sim.LastRoomBills.Single(b=>b.room == n).Net;
                Assert.That(row.FirstReceipt,Is.EqualTo(paid).And.Positive);
                Assert.That(Sim.FirstSalePriority(n),Is.False);
                net += paid;
            }
            Assert.That(Sim.LastRoomBills.Sum(b=>b.Net),Is.EqualTo(Sim.Journal.Latest.RoomSales));
            Assert.That(_hud.GetComponentsInChildren<TMP_Text>()
                .Any(t=>t.text.Contains("首笔回款") && t.text.Contains("+$" + net)),Is.True);
        }

        [UnityTest]
        public IEnumerator KeysNeverCoverTheLedgerAndReducedMotionNeverChangesTheReward()
        {
            yield return BeginShift();
            int cash = Sim.Cash;
            void Restore(int n)
            {
                Assert.That(Sim.TryStartJunkClearing(n,out _),Is.True);
                Assert.That(Sim.ApplyJunkClearingVisit(n,JunkClearingModel.WorkUnitsPerRoom),Is.True);
            }
            HotelRewardEffects Effect() => _hud.GetComponentInChildren<HotelRewardEffects>();
            Restore(207);
            yield return new WaitForSecondsRealtime(.3f);
            var first = Effect();
            Assert.That(first != null,Is.True);
            Assert.That(first.raycastTarget,Is.False);
            var surface = first.transform.parent as RectTransform;
            yield return Tap("Staff");
            yield return Settle();
            Assert.That(Effect()==null,Is.True);
            Restore(208);
            yield return new WaitForSecondsRealtime(.35f);
            Assert.That(Effect()==null,Is.True);
            yield return Tap("Close");
            yield return Tap("SessionMenu");
            yield return Tap("MenuAction","Settings");
            yield return Tap("LessMotion");
            yield return Tap("SettingsBack");
            yield return Tap("MenuAction","继续");
            Assert.That(HotelPreferences.ReduceMotion,Is.True);
            Restore(209);
            HotelRewardEffects.Play(surface,Vector2.zero,Vector2.one,8,true);
            yield return new WaitForSecondsRealtime(.35f);
            Assert.That(Effect()==null,Is.True);
            Assert.That(Sim.Journey.State.restored.Count,Is.EqualTo(3));
            Assert.That(Sim.Cash,Is.EqualTo(cash));
        }

        [UnityTest]
        public IEnumerator RosterIncludesTheMorningCheckoutAndAClearingOrderWithoutSellingThemEarly()
        {
            yield return BeginShift();
            var bridge = HotelSimSceneBridge.Instance;
            Assert.That(Sim.TryStartRenovation(RenovationPlanKind.Economy,new[] {202,203,204,205},out _),Is.True);
            yield return Tap("HotelOverview");
            yield return Tap("BoardRoom207");
            yield return Tap("Primary","免费清理");
            yield return Tap("Staff");
            bool PredictsThree() => _hud.GetComponentsInChildren<TMP_Text>().Any(t =>
                t.text.Contains("托管预计可接") && t.text.Contains("3 / 4"));
            Assert.That(PredictsThree(),Is.True);
            var estimate = Sim.CurrentCoverage();
            Assert.That(estimate.workload, Is.EqualTo(2));
            Assert.That(estimate.turned, Is.EqualTo(2));
            Assert.That(estimate.clearedReady, Is.EqualTo(1));
            string Copy() => _hud.GetComponentsInChildren<TMP_Text>().Single(t =>
                t.transform.parent.name=="OrderForecast" && t.name=="Body").text;
            var first = Copy();
            Assert.That(first, Does.Contain("先退房").And.Contain("先清废").And.Contain("全店接待 3"));
            yield return Tap("DebrisFirst");
            Assert.That(Sim.ClearRuinsFirst,Is.True);
            Assert.That(Copy(), Is.EqualTo(first));
            yield return Tap("CheckoutsFirst");
            Assert.That(Sim.ClearRuinsFirst,Is.False);
            yield return Tap("RecruitStaff");
            Assert.That(PredictsThree(),Is.True);
            Assert.That(bridge.CanCheckOutDeparture(201), Is.True);
            Assert.That(Sim.Rooms.SellableCount, Is.EqualTo(1));
            Assert.That(Sim.Clearing.WorkDoneOn(207), Is.Zero);
            yield return Tap("Close");
            bridge.DelegateUntilTomorrow();
            Assert.That(Sim.ArrivalsCheckedInToday,Is.EqualTo(estimate.forecast.CanServe));
            Assert.That(Sim.ArrivalsTurnedAwayToday, Is.EqualTo(1));
            Assert.That(Sim.LastRoomBills.Any(x=>x.room==207),Is.True);
        }

        [UnityTest]
        public IEnumerator WorkshopShowsHotelChangeAndCanGiveTheRoomBackToTheTeam()
        {
            yield return BeginShift();
            int cash = Sim.Cash, stock = Sim.Materials.Stock;
            yield return Tap("HotelOverview");
            yield return Tap("BoardRoom207");
            yield return Tap("Secondary");
            yield return Tap("ReviewRoomPatchUp");
            var body = _hud.GetComponentsInChildren<TMP_Text>().Single(t =>
                t.name == "Body" && t.transform.parent.name == "WorkshopForecast");
            Assert.That(body.text, Does.Contain("−$150").And.Contain("不会多接客"));
            var confirm = Buttons.Single(x => x.name == "ConfirmRoomWork");
            var free = Buttons.Single(x => x.name == "SwitchToClearing");
            HotelHudPointer.Tap(_hud,free);
            confirm.onClick.Invoke();
            free.onClick.Invoke();
            yield return Settle();
            Assert.That(Sim.Clearing.IsClearing(207), Is.True);
            Assert.That(Sim.Clearing.Count, Is.EqualTo(1));
            Assert.That(Sim.Cash, Is.EqualTo(cash));
            Assert.That(Sim.Materials.Stock, Is.EqualTo(stock));
            Assert.That(Sim.Renovations.RoomsUnderRenovation, Is.Zero);
        }

        [UnityTest]
        public IEnumerator FreeBatchKeepsTheSameRoomsAndDisarmsTheOldPayment()
        {
            yield return BeginShift();
            int cash = Sim.Cash, stock = Sim.Materials.Stock;
            yield return Tap("Rooms");
            yield return Tap("DeskPage2");
            yield return Tap("BatchMore");
            yield return Tap("ChoosePaid");
            yield return Tap("ReviewPatchUp");
            var confirm = Buttons.Single(x => x.name == "ConfirmBatch");
            HotelHudPointer.Tap(_hud, Buttons.Single(x => x.name == "ReviewFreeBatch"));
            confirm.onClick.Invoke();
            yield return Settle();
            Assert.That(Sim.Clearing.Count, Is.Zero);
            Assert.That(Sim.Renovations.RoomsUnderRenovation, Is.Zero);
            yield return Tap("AssignBatch","2 间");
            Assert.That(Sim.Clearing.IsClearing(207) && Sim.Clearing.IsClearing(208), Is.True);
            Assert.That(Sim.Clearing.Count, Is.EqualTo(2));
            Assert.That(Sim.Cash, Is.EqualTo(cash));
            Assert.That(Sim.Materials.Stock, Is.EqualTo(stock));
        }

        [UnityTest]
        public IEnumerator WorkshopArrivalProjectionAndOpeningShareTheSameMinute()
        {
            yield return BeginShift();
            var b = HotelSimSceneBridge.Instance;
            Assert.That(Sim.TryStartRenovation(RenovationPlanKind.Economy,new[] {202,203,204,205},out _),Is.True);
            yield return Tap("HotelOverview");
            yield return Tap("BoardRoom207");
            yield return Tap("Secondary");
            yield return Tap("ReviewRoomPatchUp","加急修旧");
            var forecast = _hud.GetComponentsInChildren<TMP_Text>().First(t =>
                t.name == "Title" && t.transform.parent.name == "WorkshopForecast");
            // The pending checkout can be cleaned before tonight. It still
            // belongs to the guest until checkout and never counts as ready now.
            Assert.That(Sim.Rooms.SellableCount, Is.EqualTo(1));
            Assert.That(forecast.text,Does.Contain("2 → 3"));
            var choice = _hud.GetComponentsInChildren<TMP_Text>().First(t =>
                t.name == "Title" && t.transform.parent.name == "ClearingForecast");
            Assert.That(choice.text, Does.Contain("保洁接 3").And.Contain("工坊接 3"));
            Assert.That(Sim.Clearing.Count, Is.Zero);
            int start = Sim.Clock.CurrentMinute, cash = Sim.Cash, stock = Sim.Materials.Stock;
            var pay = Buttons.Single(x => x.name == "ConfirmRoomWork");
            HotelHudPointer.Tap(_hud,pay);
            pay.onClick.Invoke();
            yield return Settle();
            Assert.That(Sim.Renovations.JobFor(207).workshopDue, Is.EqualTo(start + 90));
            Assert.That(Sim.Cash, Is.EqualTo(cash-150));
            Assert.That(Sim.Materials.Stock,Is.EqualTo(stock-1));
            yield return Tap("ArrivalOutlook");
            Assert.That(Buttons.Single(x => x.name == "Opening201").GetComponentsInChildren<TMP_Text>()
                .Any(t => t.text.Contains("退房后整备")), Is.True);
            Assert.That(b.CanCheckOutDeparture(201), Is.True);
            yield return Tap("Opening207");
            b.ApplyElapsedDelegation(89.1 * 3600d / SimClock.MinutesPerDay);
            yield return new WaitForSecondsRealtime(.35f);
            Assert.That(Sim.Rooms.At(207).state, Is.EqualTo(RoomSimState.Ruined));
            Assert.That(_hud.GetComponentsInChildren<TMP_Text>().Any(t => t.name=="RoomHeadline" &&
                t.text.Contains("99%")),Is.True);
            b.ApplyElapsedDelegation(1.1 * 3600d / SimClock.MinutesPerDay);
            yield return new WaitForSecondsRealtime(.75f);
            Assert.That(Sim.Rooms.At(207).state, Is.EqualTo(RoomSimState.Ready));
            Assert.That(Sim.ReceiptsFor(207).workPaid,Is.EqualTo(150));
            Assert.That(Sim.ReceiptsFor(207).Received,Is.Zero);
            Assert.That(Sim.Renovations.DaysRemainingFor(202), Is.EqualTo(2));
            Assert.That(Object.FindFirstObjectByType<Room2DPrototypeDemandLoop>().rooms
                .First(r => r.roomNumber == 207).currentState,Is.EqualTo(Room2DState.Ready));
        }

        [UnityTest]
        public IEnumerator DeadlineChangesReplacePaymentWithAReviewAndPreserveResources()
        {
            yield return BeginShift();
            var b = HotelSimSceneBridge.Instance;
            b.ApplyElapsedDelegation((1229-Sim.Clock.CurrentMinute+.1) * 3600d / SimClock.MinutesPerDay);
            yield return new WaitForSecondsRealtime(.35f);
            yield return Tap("HotelOverview");
            yield return Tap("BoardRoom207");
            yield return Tap("Secondary");
            yield return Tap("ReviewRoomPatchUp");
            int cash = Sim.Cash, stock = Sim.Materials.Stock;
            var pay = Buttons.Single(x => x.name == "ConfirmRoomWork");
            b.ApplyElapsedDelegation(1.1 * 3600d / SimClock.MinutesPerDay);
            pay.onClick.Invoke();
            yield return new WaitForSecondsRealtime(.35f);
            Assert.That(Buttons.Any(x => x.name=="ConfirmRoomWork"), Is.False);
            Assert.That(Sim.Cash,Is.EqualTo(cash));
            Assert.That(Sim.Materials.Stock,Is.EqualTo(stock));
            yield return Tap("ReviewNewTime");
            Assert.That(_hud.GetComponentsInChildren<TMP_Text>().Any(t=>t.text.Contains("明早 08:00")), Is.True);
            yield return Tap("ConfirmRoomWork");
            Assert.That(Sim.Cash, Is.EqualTo(cash-150));
            Assert.That(Sim.Rooms.At(207).state,Is.EqualTo(RoomSimState.Ruined));
            b.DelegateUntilTomorrow();
            Assert.That(Sim.Rooms.At(207).state,Is.EqualTo(RoomSimState.Ready));
            Assert.That(Sim.ReceiptsFor(207).Received,Is.Zero);
        }

        [UnityTest]
        public IEnumerator WorkChoicesUseNewSalesAndNeverChargeForReviewingRates()
        {
            yield return BeginShift();
            int cash = Sim.Cash, stock = Sim.Materials.Stock;
            string Title(string id) => _hud.GetComponentsInChildren<TMP_Text>().Single(t =>
                t.name == "Title" && t.transform.parent.name == id).text;
            yield return Tap("Rooms");
            yield return Tap("Room_207");
            yield return Tap("Secondary");
            yield return Tap("ReviewRoomFullFit");
            Assert.That(Title("WorkReturns"), Does.Contain("$188").And.Contain("9 晚"));
            yield return Tap("KeepWorkRate");
            Assert.That(Title("WorkReturns"), Does.Contain("$69").And.Contain("25 晚"));
            yield return Tap("RaiseWorkRate");
            Assert.That(Title("WorkReturns"), Does.Contain("9 晚"));
            yield return Tap("Close");
            yield return Tap("Rooms");
            yield return Tap("Room_206");
            yield return Tap("Primary");
            yield return Tap("ReviewRoomStandard");
            Assert.That(Title("WorkReturns"), Does.Contain("$43").And.Contain("11 晚"));
            yield return Tap("KeepWorkRate");
            Assert.That(Title("WorkReturns"), Does.Contain("不能靠提价"));
            yield return Tap("Rooms");
            yield return Tap("DeskPage3");
            yield return Tap("BatchStandard");
            yield return Tap("ReviewStandard");
            Assert.That(Title("BatchReturns"), Does.Contain("$86").And.Contain("10 晚"));
            yield return Tap("KeepWorkRate");
            Assert.That(Title("BatchReturns"), Does.Contain("不能靠提价"));
            Assert.That(Sim.Cash, Is.EqualTo(cash));
            Assert.That(Sim.Materials.Stock, Is.EqualTo(stock));
            Assert.That(Sim.Renovations.RoomsUnderRenovation, Is.Zero);
        }

        [UnityTest]
        public IEnumerator SupperSurvivesManualSaveReloadAndAHandoverToTheNightShift()
        {
            yield return BeginShift();
            yield return Tap("OpportunityBar");
            yield return Tap("GiveKey202");
            yield return Tap("SeeGuestRoom");
            var day = Object.FindFirstObjectByType<Room2DDemoDayController>();
            day.Clock.AdvanceGameHours(20.1f - day.Clock.CurrentHour);
            for (int i = 0; i < 18 && Sim.Clock.CurrentMinute < 1205; i++) yield return null;
            Assert.That(Sim.Evening.supperDay, Is.EqualTo(Sim.Clock.CurrentDay));
            Assert.That(Sim.Evening.supperGuests, Is.Positive);
            int sales = Sim.Evening.SupperSales;
            Assert.That(Sim.MiscIncomeToday - Sim.EventSalesToday, Is.EqualTo(sales));
            Object.FindFirstObjectByType<SaveCoordinator>().SaveGame();
            SaveSlots.RequestLoad(1);
            yield return Boot();
            Assert.That(Sim.Evening.SupperSales, Is.EqualTo(sales));
            yield return Tap("MenuAction", "继续经营");
            HotelSimSceneBridge.Instance.DelegateUntilTomorrow();
            yield return new WaitForSecondsRealtime(.3f);
            Assert.That(Sim.MiscIncomeToday - Sim.EventSalesToday, Is.EqualTo(sales));
            yield return Tap("ReportStatement");
            Assert.That(_hud.GetComponentsInChildren<TMP_Text>().Any(t =>
                t.text.Contains("晚市") && t.text.Contains("× $8")), Is.True);
        }

        [UnityTest]
        public IEnumerator LobbyReservesThePianoAndTheTeaTableForTheirPerformers()
        {
            yield return BeginShift();
            Assert.That(NavMesh.SamplePosition(new Vector3(-5.286f,0,-5.687f), out _,.4f,-1),Is.False);
            Assert.That(NavMesh.SamplePosition(new Vector3(11.69f,0,-4.882f), out _,.4f,-1),Is.False);
            var spots = (Vector3[])typeof(LobbyLife).GetField("InnSpots",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).GetValue(null);
            int found = 0;
            foreach (var spot in spots)
            {
                if (!NavMesh.SamplePosition(spot, out var hit,.4f,-1)) continue;
                ++found;
                if (hit.position.z < -1.8f)
                    Assert.That(hit.position.x, Is.InRange(3.7f,8.2f), "A passer-by may occupy a performer or spectator's seat.");
            }
            Assert.That(found, Is.GreaterThan(4));
            var lobby = Object.FindFirstObjectByType<LobbyLife>();
            var cases = lobby.GetComponentsInChildren<MeshFilter>().Where(m=>m.name.StartsWith("WaitingCase_")).ToArray();
            Assert.That(cases,Is.Not.Empty);
            foreach (var bag in cases)
            {
                Assert.That(bag.sharedMesh.vertexCount,Is.GreaterThan(36));
                Assert.That(bag.GetComponent<Collider>(),Is.Null);
                Assert.That(bag.GetComponent<AgentFloorVisibility>(),Is.Not.Null);
            }
        }

        [UnityTest]
        public IEnumerator FirstHotelHasTenReachableKeysAndNoPhantomFloors()
        {
            AssertLayout(HotelScale.LaneInn);
            Assert.That(HotelFloorPlan.Floors, Is.EqualTo(2));
            Assert.That(HotelFloorPlan.Width * HotelFloorPlan.Depth, Is.LessThanOrEqualTo(500));
            Assert.That(GameObject.Find("World").transform.Find("Floor3"), Is.Null);
            Assert.That(Sim.Rooms.OpenRoomCount, Is.EqualTo(HotelGrowth.FirstOpen));
            Assert.That(Sim.Rooms.SellableCount, Is.EqualTo(HotelGrowth.FirstOpen - 1));
            Assert.That(Sim.Rooms.CountOf(RoomSimState.Ruined), Is.EqualTo(4));
            Assert.That(Sim.Rooms.CountOf(RoomSimState.Occupied), Is.EqualTo(1));
            int before = Sim.Cash;
            Assert.That(FacilitySystem.TryUnlockWithSim(FacilitySystem.GymFloor, Sim, out string msg), Is.False);
            StringAssert.Contains("扩建", msg);
            Assert.That(Sim.Cash, Is.EqualTo(before));
            yield return BeginShift();
            yield return Tap("HotelOverview");
            Assert.That(Buttons.Count(x => x.name.StartsWith("BoardRoom")), Is.EqualTo(10));
            yield return Tap("BoardFilter5");
            Assert.That(Buttons.Count(x => x.name.StartsWith("BoardRoom") && x.interactable), Is.EqualTo(4));
            yield return Tap("ViewPlan");
            Assert.That(Buttons.Any(x => x.name == "PlanFloor3"), Is.False);
            Assert.That(Buttons.Count(x => x.name.StartsWith("NavigateRoom_")), Is.EqualTo(10));
            yield return Tap("NavigateRoom_10");
            Assert.That(RoomSelection.Selected, Is.EqualTo(210));
            yield return Tap("Rooms");
            Assert.That(Buttons.Any(x => x.name == "DeskPage1"), Is.False);
            Assert.That(Buttons.Count(x => x.name.StartsWith("Room_")), Is.EqualTo(10));
            yield return Tap("DeskPage2");
            Assert.That(Buttons.Any(x => x.name == "BatchFloor3"), Is.False);
            yield return Tap("DeskPage3");
            Assert.That(Buttons.Any(x => x.name == "BatchFloor3"), Is.False);
        }

        [UnityTest]
        public IEnumerator PlanningAndTopDownChoicesSurviveReloadWithoutOverridingManualControl()
        {
            yield return Tap("MenuAction","设置");
            yield return Tap("TopDownRooms");
            yield return Tap("PlanOnEntry");
            yield return Tap("English");
            yield return Boot();
            Assert.That(HotelPreferences.PauseOnEntry && HotelPreferences.RoomsFromAbove);
            Assert.That(GameText.UseChinese,Is.False);
            yield return Tap("MenuAction","PAUSED");
            yield return new WaitForSecondsRealtime(.35f);
            Assert.That(HotelSimSceneBridge.Instance.NeedsBeginDay,Is.False);
            Assert.That(Time.timeScale,Is.Zero);
            Assert.That(HotelSimSceneBridge.Instance.IsSuspended,Is.False);
            var rig = Object.FindFirstObjectByType<ManagerCameraRig>();
            WorldManagementHud.SelectRoom(204);
            yield return Settle();
            Assert.That(rig.IsRoomFramed && rig.IsAbove);
            yield return Tap("TurnScene");
            yield return Tap("CycleCamera");
            Assert.That(rig.IsRoomFramed && !rig.IsAbove);
            Assert.That(rig.RoomTurn,Is.EqualTo(90).Within(.01f));
            yield return Tap("BrowseRooms");
            yield return Tap("TourNext");
            Assert.That(RoomSelection.Selected,Is.EqualTo(205));
            Assert.That(rig.IsRoomFramed && !rig.IsAbove);
            yield return Tap("TourView");
            yield return Tap("TourNext");
            Assert.That(RoomSelection.Selected,Is.EqualTo(206));
            Assert.That(rig.IsRoomFramed && rig.IsAbove);
            Assert.That(rig.RoomTurn,Is.EqualTo(90).Within(.01f));
        }

        [UnityTest]
        public IEnumerator EnterPausedStillAcceptsTheFirstKeyAndInShiftMenusRetainTripleSpeed()
        {
            yield return Tap("MenuAction","设置");
            yield return Tap("PlanOnEntry");
            yield return Tap("SettingsBack");
            yield return Tap("MenuAction","先暂停");
            yield return new WaitForSecondsRealtime(.35f);
            Assert.That(Time.timeScale,Is.Zero);
            int minute = Sim.Clock.CurrentMinute;
            yield return Tap("OpportunityBar");
            yield return Tap("GiveKey202");
            yield return Tap("CloseLedger");
            Assert.That(Sim.HasActiveStay(202));
            Assert.That(Sim.Clock.CurrentMinute,Is.EqualTo(minute));
            yield return Tap("PlanningSpeed");
            yield return Tap("PlanningPause");
            Assert.That(Time.timeScale,Is.EqualTo(3));
            yield return Tap("SessionMenu");
            yield return Tap("MenuAction","设置");
            yield return Tap("English");
            yield return Tap("SettingsBack");
            yield return Tap("MenuAction","CONTINUE");
            Assert.That(Time.timeScale,Is.EqualTo(3));
            Assert.That(Sim.HasActiveStay(202));
        }

        [UnityTest]
        public IEnumerator FirstAutosaveRetainsFloorBeforeAnyInputUpdate()
        {
            yield return BeginShift();
            var rig = Object.FindFirstObjectByType<ManagerCameraRig>();
            rig.FocusRoom(206,true);
            rig.ViewEntireFloor();
            rig.RotateStep(90);
            yield return Settle();
            Object.FindFirstObjectByType<SaveCoordinator>().SaveGame();
            SaveSlots.RequestLoad(1);
            void DisableInput(Scene scene, LoadSceneMode mode)
            {
                Object.FindFirstObjectByType<WorldInputController>().enabled = false;
            }
            SceneManager.sceneLoaded += DisableInput;
            try { yield return Boot(); }
            finally { SceneManager.sceneLoaded -= DisableInput; }
            var input = Object.FindFirstObjectByType<WorldInputController>();
            Assert.That(input.enabled,Is.False);
            var saves = Object.FindFirstObjectByType<SaveCoordinator>();
            saves.SaveGame();
            var state = SaveService.Load().presentation;
            Assert.That(state.cameraView,Is.EqualTo(HotelCameraView.Floor));
            Assert.That(state.cameraRoom,Is.EqualTo(206));
            Assert.That(state.cameraTurn,Is.EqualTo(90).Within(.01f));
            rig = Object.FindFirstObjectByType<ManagerCameraRig>();
            rig.ShowReception();
            input.enabled = true;
            yield return Settle();
            Assert.That(rig.ViewedFloor,Is.Zero,"Input must not apply the original view twice");
        }

        [UnityTest]
        public IEnumerator CompactFloorReloadKeepsPlanItsRotationAndTheWayBackToARoom()
        {
            yield return BeginShift();
            var rig = Object.FindFirstObjectByType<ManagerCameraRig>();
            rig.RestoreView(new HotelPresentationState { hasCameraView = true,
                cameraPitch = 82, cameraYaw = 180, cameraZoom = 35.56f, cameraY = 4 });
            Assert.That(rig.IsFloorOverview);
            Assert.That(Mathf.DeltaAngle(180,rig.Yaw),Is.EqualTo(0).Within(.01f));
            rig.FocusRoom(204,true);
            rig.ViewEntireFloor();
            rig.RotateStep(90);
            yield return Settle();
            float yaw = rig.Yaw;
            Object.FindFirstObjectByType<SaveCoordinator>().SaveGame();
            SaveSlots.RequestLoad(1);
            yield return Boot();
            yield return Tap("MenuAction","继续经营");
            rig = Object.FindFirstObjectByType<ManagerCameraRig>();
            Assert.That(rig.ViewedFloor,Is.EqualTo(1));
            Assert.That(rig.IsFloorOverview);
            Assert.That(rig.PreviousRoom,Is.EqualTo(204));
            Assert.That(Mathf.DeltaAngle(yaw,rig.Yaw),Is.EqualTo(0).Within(.01f));
            yield return Tap("CycleCamera");
            Assert.That(RoomSelection.Selected,Is.EqualTo(204));
            Assert.That(rig.IsRoomFramed);
        }

        [UnityTest]
        public IEnumerator PairOrderQuotesBothJobsAndPaysTheFinalSelectionOnce()
        {
            yield return BeginShift();
            HotelSimSceneBridge.Instance.DelegateUntilTomorrow();
            yield return new WaitForSecondsRealtime(.35f);
            int n = Enumerable.Range(201,6).First(number => !Sim.HasActiveStay(number));
            Sim.Furniture.ReviveRoomHealth(n);
            Sim.Furniture.InRoom(n)[0].faultLineIndex = 0;
            Sim.Furniture.InRoom(n)[0].repairCredit = 120;
            Sim.Furniture.InRoom(n)[1].faultLineIndex = 0;
            Sim.Rooms.SetState(n,RoomSimState.Blocked);
            yield return new WaitForSecondsRealtime(.3f);
            Assert.That(Sim.QuoteMorningRepair(n,out var q));
            Assert.That(q.TryOrder(MorningRepairKind.NewBed,out int total,out int wait));
            Assert.That(wait,Is.EqualTo(1));
            int cash = Sim.Cash;
            int safe = Sim.Safebox.Balance;
            yield return Tap("MorningRepairs");
            yield return Tap("ReviewFault"+n);
            yield return Tap("ChooseReplaceBoth");
            yield return Tap("CancelMorningRepair");
            Assert.That(Sim.Cash,Is.EqualTo(cash));
            yield return Tap("ChooseNewBed");
            var confirm = Buttons.Single(b => b.name == "PayRepair");
            HotelHudPointer.Tap(_hud, confirm);
            confirm.onClick.Invoke();
            yield return Settle();
            Assert.That(Sim.Cash,Is.EqualTo(cash-total));
            Assert.That(Sim.Safebox.Balance,Is.EqualTo(safe));
            Assert.That(Sim.Furniture.InRoom(n)[0].repairCredit,Is.Zero);
            Assert.That(Sim.Furniture.InRoom(n)[1].repairCredit,Is.EqualTo(150));
            Assert.That(Sim.Rooms.At(n).state,Is.EqualTo(RoomSimState.Blocked));
        }

        [UnityTest]
        public IEnumerator MorningRepairCanBeCancelledThenBookedOnceAcrossReload()
        {
            yield return BeginShift();
            HotelSimSceneBridge.Instance.DelegateUntilTomorrow();
            yield return new WaitForSecondsRealtime(.35f);
            int n = Enumerable.Range(201,6).First(number => !Sim.HasActiveStay(number));
            Sim.Furniture.ReviveRoomHealth(n);
            Sim.Furniture.InRoom(n)[0].faultLineIndex = 0;
            Sim.Rooms.SetState(n,RoomSimState.Blocked);
            yield return new WaitForSecondsRealtime(.3f);
            Assert.That(Sim.QuoteMorningRepair(n,out var q),Is.True);
            int cash = Sim.Cash;
            int safe = Sim.Safebox.Balance;
            yield return Tap("MorningRepairs");
            yield return Tap("ReviewFault"+n);
            yield return Tap("ChooseReplace");
            yield return Tap("CancelMorningRepair");
            Assert.That(Sim.Cash,Is.EqualTo(cash));
            yield return Tap("ChooseRepair");
            var confirm = Buttons.Single(b => b.name == "PayRepair");
            HotelHudPointer.Tap(_hud, confirm);
            confirm.onClick.Invoke();
            yield return Settle();
            Assert.That(Sim.Cash,Is.EqualTo(cash-q.cost));
            Assert.That(Sim.Safebox.Balance,Is.EqualTo(safe));
            Object.FindFirstObjectByType<SaveCoordinator>().SaveGame();
            SaveSlots.RequestLoad(1);
            yield return Boot();
            Assert.That(Sim.Cash, Is.EqualTo(cash-q.cost));
            yield return Tap("MenuAction","继续经营");
            Assert.That(HotelSimSceneBridge.Instance.AwaitingMorningReport, Is.True);
            yield return Tap("MorningRepairs");
            yield return Tap("ReviewFault"+n);
            Assert.That(Buttons.Any(b => b.name == "ChooseRepair" || b.name == "PayRepair"), Is.False);
            Assert.That(Sim.Furniture.InRoom(n)[0].repairDaysRemaining, Is.EqualTo(q.days));
            yield return Tap("ReportPayments");
            HotelSimSceneBridge.Instance.DelegateUntilTomorrow();
            yield return Settle();
            Assert.That(Sim.Rooms.At(n).state, Is.EqualTo(RoomSimState.Dirty));
            Assert.That(Sim.Furniture.InRoom(n)[0].patchedUp, Is.True);
            Assert.That(Sim.Furniture.InRoom(n)[0].IsFaulted, Is.False);
        }

        [UnityTest]
        public IEnumerator EachRoomCanExplainItsBillAcrossTheMorningReportAndTheNextShift()
        {
            yield return BeginShift();
            yield return Tap("OpportunityBar");
            yield return Tap("GiveKey202");
            yield return Tap("SeeGuestRoom");
            yield return Tap("CloseRoom");
            HotelSimSceneBridge.Instance.DelegateUntilTomorrow();
            yield return new WaitForSecondsRealtime(.3f);
            int cash = Sim.Cash;
            int bank = Sim.Safebox.Balance;
            int day = Sim.Clock.CurrentDay;
            var billed = Sim.LastRoomBills.ToArray();
            Assert.That(billed.Length, Is.InRange(2,4));
            Assert.That(billed.Sum(x => x.paid), Is.EqualTo(Sim.RoomIncomeToday));
            Assert.That(billed.All(x => x.IncludedMinutes == 10), Is.True);
            Assert.That(Sim.Bookings.ArrivalsFor(2).Count(b => b.segment == GuestSegment.Vip), Is.EqualTo(1));
            yield return Tap("ReportReview");
            yield return Tap("ShowServiceDetails");
            Assert.That(_hud.GetComponentsInChildren<TMP_Text>().Any(t => t.text.Contains("10 分钟不扣分")), Is.True);
            Assert.That(Sim.ReviewForNight(day-1,out var focus,out int nights,out _));
            string Detail(string name)=>_hud.GetComponentsInChildren<TMP_Text>().Single(t=>t.name==name).text;
            Assert.That(Detail("ReviewGuest"), Does.Contain(focus.room.ToString()));
            Assert.That(Detail("ReviewNights"), Does.Contain(nights+" 间夜"));
            yield return Tap("ReviewBillAdvice");
            Assert.That(Detail("Advice"), Does.StartWith(focus.room.ToString()));
            yield return Tap("BackToTotals");
            Assert.That(Detail("ReviewGuest"), Does.Contain(focus.room.ToString()));
            Assert.That(Buttons.Any(b=>b.name=="ReviewBillAdvice"));
            yield return Tap("ReportStatement");
            yield return Tap("ReportRoomBills");
            foreach (var bill in billed)
            {
                yield return Tap("ExplainBill"+bill.room);
                var advice = _hud.GetComponentsInChildren<TMP_Text>().Single(t => t.name == "Advice");
                Assert.That(advice.text, Does.StartWith(bill.room.ToString()));
                Assert.That(Sim.Cash, Is.EqualTo(cash));
                Assert.That(Sim.Safebox.Balance, Is.EqualTo(bank));
            }
            yield return Tap("BackToTotals");
            yield return Tap("ReportPayments");
            yield return Tap("SafeAction");
            yield return Tap("PayrollAction");
            yield return Tap("OpenDoors");
            yield return new WaitForSecondsRealtime(.33f);
            Assert.That(Sim.Clock.CurrentDay, Is.EqualTo(day));
            Assert.That(Sim.LastRoomBills, Is.EquivalentTo(billed));
            yield return Tap("ViewMoney");
            yield return Tap("OpenPreviousBills");
            yield return Tap("ExplainBill202");
            yield return Tap("VisitBillRoom");
            Assert.That(RoomSelection.Selected, Is.EqualTo(202));
        }

        [UnityTest]
        public IEnumerator InnGoalsKeepEarlyRestorationsAndEarnedStreaksWhileRoomCountsCanDrop()
        {
            yield return BeginShift();
            int cash = Sim.Cash;
            string Line(string id) => _hud.GetComponentsInChildren<TMP_Text>().Single(t => t.name==id).text;
            yield return Tap("Overview");
            Assert.That(Line("NextHouse"), Does.Contain("20"));
            Assert.That(Line("OperatingCount"), Does.Contain("6 / 8"));
            Assert.That(Line("OperatingGap"), Does.Contain("还差 2"));
            Assert.That(Line("RefitsCount"), Does.Contain("0 / 2"));
            Assert.That(Line("InnStreak"), Does.Contain("0 / 3"));
            yield return Tap("ChapterRoute");
            Assert.That(_hud.GetComponentsInChildren<TMP_Text>().Any(t => t.text.Contains("筹备中")));
            yield return Tap("DeskPage0");
            yield return Tap("InnRooms");
            yield return Tap("BoardRoom207");
            yield return Tap("Primary","免费清理");
            Sim.ApplyJunkClearingVisit(207,100);
            Sim.Journey.CloseDay(1,25);
            Sim.Journey.CloseDay(2,20);
            yield return Tap("Overview");
            Assert.That(Line("RestoredStatus"), Is.EqualTo("207"));
            Assert.That(Line("OperatingCount"), Does.Contain("7 / 8"));
            Assert.That(Line("InnNightsLeft"), Does.Contain("还差 1 天"));
            Sim.Journey.CloseDay(3,10);
            Sim.Journey.CloseDay(4,-20);
            Sim.Rooms.SetState(207,RoomSimState.Blocked);
            yield return Tap("DeskPage1");
            yield return Tap("DeskPage0");
            Assert.That(Line("RestoredStatus"), Is.EqualTo("207"));
            Assert.That(Line("InnNightsLeft"), Does.Contain("已达成"));
            Assert.That(Line("OperatingCount"), Does.Contain("6 / 8"));
            Assert.That(Sim.CanClaimChapter,Is.False);
            Assert.That(Sim.Cash,Is.EqualTo(cash));
        }

        [UnityTest]
        public IEnumerator ArrivalPlanPricesAGuestWithoutTakingTheKeyOrAddingAReview()
        {
            yield return BeginShift();
            var opening=Sim.ReadArrivalPlan();
            var quote=Sim.PreviewTonight().NextBill;
            int cash=Sim.Cash;
            float stars=Sim.Reputation.Stars;
            Assert.That(quote.room,Is.Positive);
            yield return Tap("ArrivalOutlook");
            var items=_hud.GetComponentsInChildren<TMP_Text>();
            Assert.That(items.Single(t=>t.name=="UpcomingRoom").text,Does.Contain(quote.room.ToString()));
            Assert.That(items.Single(t=>t.name=="UpcomingNet").text,Does.Contain("$"+quote.Net));
            Assert.That(Sim.HasActiveStay(quote.room),Is.False);
            Assert.That(Sim.ReadArrivalPlan(),Is.EqualTo(opening));
            Assert.That(Sim.Reputation.Stars,Is.EqualTo(stars));
            yield return Tap("OutlookDesk");
            if (Sim.Rooms.At(quote.room).state!=RoomSimState.Ready)
                Assert.That(Buttons.Any(b=>b.name=="GiveKey"+quote.room),Is.False);
            yield return Tap("GiveKey202");
            Assert.That(Sim.HasActiveStay(202));
            Assert.That(Sim.ReadArrivalPlan().Remaining,Is.EqualTo(opening.Remaining-1));
            Assert.That(Sim.Cash,Is.GreaterThanOrEqualTo(cash));
        }

        [UnityTest]
        public IEnumerator AGoodKeyCanStillLeaveARequestAndTheDeskWaitsForTheAnswer()
        {
            yield return BeginShift();
            yield return Tap("OpportunityBar");
            yield return Tap("GiveKey202");
            Assert.That(Buttons.Any(b => b.name == "KeyGuestNote"),Is.False);
            yield return Tap("NextArrival");
            yield return Tap("GiveKey206");
            yield return Tap("NextArrival");
            yield return Tap("GiveKey205");
            yield return Tap("CloseLedger");
            HotelSimSceneBridge.Instance.DelegateUntilTomorrow();
            yield return new WaitForSecondsRealtime(.35f);
            yield return Tap("ReportReview");
            yield return Tap("PostPraise");
            Assert.That(Sim.Recommendations.sourceRoom,Is.EqualTo(205));
            yield return Tap("ReportPayments");
            yield return Tap("SafeAction");
            yield return Tap("PayrollAction");
            yield return Tap("BankAction");
            yield return Tap("OpenDoors");
            yield return new WaitForSecondsRealtime(.25f);
            if (Time.timeScale != 0) yield return Tap("PlanningPause");
            yield return Tap("CycleCamera");
            yield return new WaitForSecondsRealtime(.3f);
            Assert.That(Buttons.Any(b => b.name == "OpportunityBar"), Is.False);
            yield return Tap("ReturnFrontDesk", "贵宾");
            yield return new WaitForSecondsRealtime(.3f);
            var invitation = Buttons.Single(b => b.name == "OpportunityBar");
            Assert.That(invitation.transform.Find("Title").GetComponent<TMP_Text>().text, Does.Contain("贵宾"));
            Assert.That(invitation.transform.Find("Detail").GetComponent<TMP_Text>().text, Does.Contain("翻倍"));
            yield return Tap("PlanningPause");
            yield return Tap("OpportunityBar");
            int cash = Sim.Cash;
            yield return Tap("GiveKey203");
            Assert.That(Sim.PreviewVisit(203,out var offer));
            Assert.That(offer.before.ReviewWeight,Is.EqualTo(2));
            Assert.That(Sim.Cash,Is.GreaterThan(cash));
            int received = Sim.Cash;
            int now = Sim.Clock.CurrentMinute;
            yield return Tap("KeyGuestNote");
            yield return new WaitForSecondsRealtime(.6f);
            Assert.That(Time.timeScale,Is.Zero);
            Assert.That(Sim.Clock.CurrentMinute,Is.EqualTo(now));
            yield return Tap("Comfort" + offer.wish);
            var confirm = Buttons.Single(b => b.name == "ConfirmVisit");
            HotelHudPointer.Tap(_hud,confirm);
            confirm.onClick.Invoke();
            yield return Settle();
            Assert.That(Sim.PreviewRoomBill(203,out var after));
            Assert.That(after.visit.Matched);
            Assert.That(after.Net,Is.EqualTo(offer.bestNet));
            Assert.That(Sim.Cash,Is.EqualTo(received));
            Assert.That(Sim.ArrivalsCheckedInToday,Is.EqualTo(1));
            yield return Tap("ResumeWelcome");
            Assert.That(Buttons.Any(b => b.name.StartsWith("GiveKey")));
            yield return Tap("CloseLedger");
            Assert.That(Time.timeScale,Is.EqualTo(1));
            Assert.That(Sim.Clock.CurrentMinute,Is.GreaterThanOrEqualTo(now));
        }

        [UnityTest]
        public IEnumerator ForecastLeadsToRealKeysAndShowsTheMomentTheHotelTurnsAProfit()
        {
            yield return BeginShift();
            yield return Tap("ViewMoney");
            int before = HotelEconomyPresentation.Build(Sim, dailyInterest: 9).NetOnCurrentBusiness;
            Assert.That(before, Is.Negative);
            yield return Tap("ForecastService");
            int cash = Sim.Cash;
            foreach (int n in new[] {202, 206, 205})
            {
                if (n != 202) yield return Tap("NextArrival");
                var desk = Sim.PreviewTonight().NextBill;
                int previousCash = Sim.Cash;
                yield return Tap("GiveKey" + n);
                var e = HotelEconomyPresentation.Build(Sim, dailyInterest: 9);
                var lines = _hud.GetComponentsInChildren<TMP_Text>();
                Assert.That(Sim.PreviewRoomBill(n,out var estimate));
                Assert.That(desk.room,Is.Positive);
                Assert.That(lines.Single(t=>t.name=="RoomNetValue").text,Is.EqualTo("$"+estimate.Net));
                string check=lines.Single(t=>t.name=="DeskVersusKey").text;
                Assert.That(check,Does.Contain("$"+desk.Net).And.EndWith("$"+estimate.Net));
                int difference=Sim.Cash-previousCash+estimate.Net-desk.Net;
                Assert.That(lines.Single(t=>t.name=="WelcomeGain").text,Does.Contain("+$"+difference));
                string step = lines.Single(t => t.name == "ProjectedProfit").text;
                int after = e.NetOnCurrentBusiness;
                Assert.That(step, Does.Contain("$" + Mathf.Abs(before)));
                Assert.That(step, Does.Contain("$" + Mathf.Abs(after)));
                Assert.That(lines.Single(t => t.name == "KeyNet").text, Does.Contain("+$" + (after - before)));
                string total = lines.Single(t => t.name == "ProfitWithArrivals").text;
                Assert.That(total,Does.Contain(e.Tonight.CanServe+" 单"));
                Assert.That(total,Does.Contain("+$"+e.Tonight.AdditionalNet));
                Assert.That(total,Does.EndWith("+$"+e.ExpectedDailyNet));
                Assert.That(after+e.Tonight.AdditionalNet,Is.EqualTo(e.ExpectedDailyNet));
                Assert.That(lines.Any(t=>t.name=="Cash" && t.text.Contains("$"+Sim.Cash.ToString("N0"))
                    && t.transform.IsChildOf(_hud.GetComponentsInChildren<RectTransform>()
                        .First(a=>a.name=="ManagementDesk"))), Is.True);
                if (!HotelPreferences.ReduceMotion)
                {
                    var tip = _hud.GetComponentsInChildren<RectTransform>().Single(a=>a.name=="TipTray");
                    var text = lines.Single(t=>t.name=="ServiceReward");
                    var trayEdges = new Vector3[4];
                    var textEdges = new Vector3[4];
                    tip.GetWorldCorners(trayEdges);
                    text.rectTransform.GetWorldCorners(textEdges);
                    Assert.That(trayEdges[0].x,Is.GreaterThan(textEdges[2].x));
                }
                var picture = _hud.GetComponentsInChildren<UnityEngine.UI.RawImage>()
                    .First(t => t.transform.parent.name=="Photo");
                Assert.That(picture.texture.name,Does.EndWith(n==202 ? "business_woman" : n==206 ? "family_dad" : "family"));
                Assert.That(Sim.Cash, Is.EqualTo(cash + Sim.PersonalDesk.tips));
                if (n == 205) Assert.That(step, Does.Contain("转盈"));
                before = after;
            }
            Assert.That(before, Is.Positive);
            Assert.That(Sim.PersonalDesk.bonusMaterials, Is.EqualTo(1));
            yield return Tap("SeeGuestRoom");
            Assert.That(RoomSelection.Selected, Is.EqualTo(205));
            yield return Tap("ViewMoney");
            yield return Tap("ForecastService");
            Assert.That(Buttons.Any(b => b.name == "OutlookMap"), Is.True);
        }

        [UnityTest]
        public IEnumerator EarliestArrivalHasAnImmediateTipAndSeparateRoomBillInBothLanguages()
        {
            yield return BeginShift();
            int cash = Sim.Cash, due = Sim.UnsettledRoomRevenue;
            yield return Tap("OpportunityBar");
            yield return Tap("GiveKey202");
            Assert.That(Sim.PersonalDesk.tips, Is.Positive);
            Assert.That(Sim.Cash, Is.EqualTo(cash + Sim.PersonalDesk.tips));
            Assert.That(Sim.TryGetActiveStay(202, out var stay), Is.True);
            Assert.That(Sim.UnsettledRoomRevenue, Is.EqualTo(due + stay.nightlyRate));
            yield return Tap("SeeGuestRoom");
            Assert.That(RoomSelection.Selected, Is.EqualTo(202));
            yield return Tap("SessionMenu");
            yield return Tap("MenuAction", "Settings");
            yield return Tap("English");
            yield return Tap("SettingsBack");
            Assert.That(_hud.GetComponentsInChildren<TMP_Text>().Any(t => t.text?.Contains("100 rooms") == true), Is.False);
            yield return Tap("MenuAction", "CONTINUE");
            yield return Tap("HotelOverview");
            Assert.That(Buttons.Count(x => x.name.StartsWith("BoardRoom")), Is.EqualTo(10));
            Assert.That(_hud.GetComponentsInChildren<TMP_Text>().Any(t => t.text?.Contains("Locked $" + stay.nightlyRate) == true), Is.True);
            yield return Tap("ViewPlan");
            foreach (var t in _hud.GetComponentsInChildren<TMP_Text>())
                Assert.That(Regex.IsMatch(t.text ?? "", @"[\u4e00-\u9fff]"), Is.False, t.text);
            yield return Tap("NavigateRoom_1");
            Assert.That(RoomSelection.Selected, Is.EqualTo(201));
            int after = Sim.Cash, open = Sim.UnsettledRoomRevenue;
            Object.FindFirstObjectByType<SaveCoordinator>().SaveGame();
            SaveSlots.DefaultStart = HotelScale.Classic;
            SaveSlots.RequestLoad(1);
            yield return Boot();
            Assert.That(GameText.UseChinese, Is.False);
            AssertLayout(HotelScale.LaneInn);
            Assert.That(Sim.Cash, Is.EqualTo(after));
            Assert.That(Sim.UnsettledRoomRevenue, Is.EqualTo(open));
            Assert.That(Sim.Postcard.firstRoom, Is.EqualTo(202));
        }

        [UnityTest]
        public IEnumerator AGroupLocksRoomsOnceAndFollowsTheGuestBillsAfterAReboot()
        {
            yield return BeginShift();
            yield return Tap("Pricing");
            Assert.That(Buttons.Any(b=>b.name=="DeskPage4"),Is.False);
            yield return Tap("Close");
            yield return Tap("OpportunityBar");
            yield return Tap("GiveKey202");
            yield return Tap("SeeGuestRoom");
            Sim.Journey.Collect(80);
            Sim.Journey.RestoreRoom(201);
            Sim.Journey.RenovateRoom(201);
            Sim.Journey.State.longestStreak=3;
            Sim.Journey.State.earnedSafeLevel=2;
            yield return Tap("Overview");
            yield return Tap("ClaimAward");
            yield return Tap("ReviewGrowth");
            yield return Tap("ConfirmGrowth");
            yield return AfterLoad();
            yield return Tap("FinishArrival");
            if (Time.timeScale>0) yield return Tap("PlanningPause");
            foreach (int n in new[]{303,304,305,306})
            {
                Assert.That(Sim.TryStartJunkClearing(n,out _));
                Assert.That(Sim.ApplyJunkClearingVisit(n,100));
            }
            var staff = Object.FindFirstObjectByType<EconomySystem>();
            Assert.That(staff.HireCandidate(new StaffMember(StaffRole.Housekeeper,"Lee",40)));
            HotelSimSceneBridge.Instance.ApplyShiftPlan();
            var q = Sim.QuoteGroup(RoomTier.Old);
            Assert.That(q.Available,Is.True);
            int cash=Sim.Cash, count=Sim.Bookings.Count, today=Sim.ArrivalsPlannedToday;
            yield return Tap("Pricing");
            yield return Tap("DeskPage4");
            yield return Tap("TourOld");
            var stale=Buttons.Single(b=>b.name=="AcceptTour");
            yield return Tap("OtherTours");
            stale.onClick.Invoke();
            Assert.That(Sim.Group.Exists,Is.False);
            Assert.That(Sim.Bookings.Count,Is.EqualTo(count));
            yield return Tap("TourOld");
            var accept=Buttons.Single(b=>b.name=="AcceptTour");
            HotelHudPointer.Tap(_hud,accept);
            accept.onClick.Invoke();
            yield return Settle();
            Assert.That(Sim.Group.Total,Is.EqualTo(q.Total));
            Assert.That(Sim.Bookings.Count,Is.EqualTo(count+q.rooms));
            Assert.That(Sim.ArrivalsPlannedToday,Is.EqualTo(today));
            Assert.That(Sim.Cash,Is.EqualTo(cash));
            Assert.That(Sim.Group.receipts,Is.Zero);
            yield return Tap("TourCalendar");
            yield return Tap("GroupEnquiries");
            Assert.That(Buttons.Any(b=>b.name=="AcceptTour"),Is.False);
            var contract=Sim.Group;
            Object.FindFirstObjectByType<SaveCoordinator>().SaveGame();
            SaveSlots.RequestLoad(1);
            yield return Boot();
            yield return Tap("MenuAction","继续经营");
            Assert.That(Sim.Group,Is.EqualTo(contract));
            HotelSimSceneBridge.Instance.DelegateUntilTomorrow();
            yield return new WaitForSecondsRealtime(.45f);
            Assert.That(Sim.Group.receipts,Is.Zero);
            yield return Tap("ReportReview");
            Assert.That(_hud.GetComponentsInChildren<TMP_Text>().Any(t=>t.text?.Contains("老街徒步团")==true));
            HotelSimSceneBridge.Instance.DelegateUntilTomorrow();
            yield return new WaitForSecondsRealtime(.45f);
            var bills=Sim.LastRoomBills.Where(b=>b.groupArrival==contract.arrival).ToArray();
            Assert.That(bills.Length,Is.EqualTo(q.rooms));
            Assert.That(bills.All(b=>b.commission==0 && b.locked==q.rate));
            Assert.That(Sim.Group.receipts,Is.EqualTo(bills.Sum(b=>b.Net)).And.Positive);
            Assert.That(Sim.PropertySales.lastTotal,Is.EqualTo(Sim.LastRoomBills.Sum(b=>b.Net)));
        }

        [UnityTest]
        public IEnumerator SalesAndCapacityAreSeparateUntilRealRoomBillsClose()
        {
            yield return BeginShift();
            yield return Tap("OpportunityBar");
            yield return Tap("GiveKey202");
            yield return Tap("SeeGuestRoom");
            Sim.Journey.Collect(80);
            Sim.Journey.RestoreRoom(201);
            Sim.Journey.RenovateRoom(201);
            Sim.Journey.State.longestStreak=3;
            Sim.Journey.State.earnedSafeLevel=2;
            yield return Tap("Overview");
            yield return Tap("ClaimAward");
            yield return Tap("ReviewGrowth");
            yield return Tap("ConfirmGrowth");
            yield return AfterLoad();
            yield return Tap("FinishArrival");
            Assert.That(Sim.PropertySales.Goal,Is.EqualTo(2400));
            Assert.That(Sim.PropertySales.total,Is.Zero);
            if (Time.timeScale>0) yield return Tap("PlanningPause");
            Sim.Journey.State.earnedSafeLevel=3;
            yield return Tap("Overview");
            yield return Tap("ClaimAward");
            Assert.That(Sim.AwaitingRoomSales,Is.True);
            Assert.That(Buttons.Any(b=>b.name=="ReviewGrowth"),Is.False);
            Assert.That(_hud.GetComponentsInChildren<TMP_Text>().Any(t=>t.name=="RoomSales"
                &&t.text.Contains("$0 / $2,400")),Is.True);
            yield return Tap("SalesBills");
            Assert.That(Sim.PropertySales.total,Is.Zero);
            yield return Tap("Close");
            HotelSimSceneBridge.Instance.DelegateUntilTomorrow();
            yield return new WaitForSecondsRealtime(.45f);
            var sales=Sim.PropertySales;
            Assert.That(sales.total,Is.EqualTo(Sim.LastRoomBills.Sum(b=>b.Net)).And.Positive);
            Assert.That(Sim.CanExpandHotel,Is.False);
            yield return Tap("ReportReview");
            Assert.That(_hud.GetComponentsInChildren<TMP_Text>().Any(t=>t.name=="NightSales"
                &&t.text.Contains("$"+sales.total)),Is.True);
            Object.FindFirstObjectByType<SaveCoordinator>().SaveGame();
            SaveSlots.RequestLoad(1);
            yield return Boot();
            yield return Tap("MenuAction","继续经营");
            Assert.That(Sim.PropertySales,Is.EqualTo(sales));
            Assert.That(Sim.AwaitingRoomSales,Is.True);
            yield return Tap("SafeAction");
            yield return Tap("PayrollAction");
            yield return Tap("BankAction");
            yield return Tap("OpenDoors");
            yield return new WaitForSecondsRealtime(.3f);
            Sim.Journey.State.sales.total=Sim.PropertySales.Goal-1;
            Assert.That(Sim.CanExpandHotel,Is.False);
            HotelSimSceneBridge.Instance.DelegateUntilTomorrow();
            yield return new WaitForSecondsRealtime(.45f);
            Assert.That(Sim.PropertySales.reachedDay,Is.EqualTo(2));
            Assert.That(Sim.CanExpandHotel,Is.True);
            yield return Tap("ReportReview");
            Assert.That(Buttons.Any(b=>b.name=="ReviewGrowth"),Is.True);
        }

        [UnityTest]
        public IEnumerator ExpansionCarriesActiveBillsOrdersAndFurnitureThroughEveryWorld()
        {
            yield return BeginShift();
            yield return Tap("OpportunityBar");
            yield return Tap("GiveKey202");
            yield return Tap("SeeGuestRoom");
            Sim.Journey.Collect(80);
            Sim.Journey.RestoreRoom(201);
            Sim.Journey.RenovateRoom(201);
            Sim.Journey.State.longestStreak = 3;
            Assert.That(Sim.TryStartJunkClearing(209, out _), Is.True);
            Sim.ApplyJunkClearingVisit(209, JunkClearingModel.WorkUnitsPerVisit);
            Assert.That(Sim.TryStartRenovation(RenovationPlanKind.Economy, new[] { 205 }, out var reason), Is.True, reason);
            int minute = Sim.Clock.CurrentMinute, cash = Sim.Cash, due = Sim.UnsettledRoomRevenue;
            int people = Sim.Staff.Count, visits = Sim.Clearing.WorkDoneOn(209), stock = Sim.Materials.Stock;
            var originalItem = Sim.Furniture.InRoom(202)[0];
            int backups = 0;
            foreach (var target in new[] { HotelScale.Townhouse, HotelScale.Courtyard, HotelScale.Grand })
            {
                // Pure inspection tests cover earning this award. Exercise the real
                // claim, review, cancellation and scene transitions here.
                Sim.Journey.State.earnedSafeLevel = (int)target;
                Sim.Journey.State.sales.total = Sim.PropertySales.Goal;
                yield return Tap("Overview");
                yield return Tap("ClaimAward");
                Assert.That(Sim.CanExpandHotel, Is.True);
                Assert.That(Sim.ExpansionGap, Is.Zero);
                int before = Sim.Rooms.SellableCount;
                var old = Sim;
                yield return Tap("ReviewGrowth");
                yield return Tap("LaterGrowth");
                Assert.That(Sim, Is.SameAs(old));
                Assert.That(Sim.CanExpandHotel, Is.True);
                yield return Tap("ReviewGrowth");
                yield return Tap("ConfirmGrowth");
                yield return AfterLoad();
                AssertLayout(target);
                Assert.That(Sim.CanExpandHotel, Is.False);
                Assert.That(Sim.Clock.CurrentMinute, Is.EqualTo(minute));
                Assert.That(Sim.Rooms.SellableCount, Is.EqualTo(before + HotelGrowth.FurnishedOnArrival(target)));
                Assert.That(Sim.Cash, Is.EqualTo(cash));
                Assert.That(Sim.UnsettledRoomRevenue, Is.EqualTo(due));
                Assert.That(Sim.HasActiveStay(202), Is.True);
                Assert.That(Sim.Postcard.firstRoom, Is.EqualTo(202));
                Assert.That(Sim.Clearing.WorkDoneOn(209), Is.EqualTo(visits));
                Assert.That(Sim.Renovations.IsRenovating(205), Is.True);
                Assert.That(Sim.Materials.Stock, Is.EqualTo(stock));
                Assert.That(Sim.Staff.Count, Is.EqualTo(people));
                Assert.That(Sim.Furniture.InRoom(202)[0].instanceId, Is.EqualTo(originalItem.instanceId));
                Assert.That(Sim.Furniture.InRoom(202)[0].health, Is.EqualTo(originalItem.health).Within(.0001f));
                Assert.That(Directory.GetFiles(Path.GetDirectoryName(_path), Path.GetFileName(_path) + ".backup-*").Length,
                    Is.EqualTo(++backups));
                foreach (int n in HotelGrowth.ArrivalKeys(target))
                    Assert.That(Sim.Rooms.At(n).state, Is.EqualTo(RoomSimState.Ready));
                yield return Tap("VisitNewRoom");
                Assert.That(RoomSelection.Selected, Is.EqualTo(HotelGrowth.ArrivalKeys(target)[0]));
                Assert.That(Time.timeScale, Is.Zero);
                yield return Tap("HotelOverview");
                Assert.That(Buttons.Count(b => b.name.StartsWith("BoardRoom")), Is.EqualTo(Sim.Rooms.Count));
                yield return Tap("CloseLedger");
            }
        }

        [UnityTest]
        public IEnumerator ThreeFullSlotsAllowAReversibleFreshStartAndProfileSwitch()
        {
            // Use an old-scale hotel in all three slots, separately from player files.
            SaveSlots.RequestNewHotel(1, HotelScale.Classic);
            yield return Boot();
            AssertLayout(HotelScale.Classic);
            var source = SaveService.LoadSlot(1);
            Assert.That(source, Is.Not.Null);
            source.version = 10;
            SaveService.SaveToSlot(2, source);
            source.sim.cash = 4321;
            SaveService.SaveToSlot(3, source);
            string before1 = File.ReadAllText(SaveSlots.PathOf(1));
            string before2 = File.ReadAllText(SaveSlots.PathOf(2));
            string before3 = File.ReadAllText(SaveSlots.PathOf(3));
            yield return Tap("ChooseHotel");
            yield return Tap("NewHotel3");
            yield return Tap("CancelNewHotel");
            Assert.That(SaveService.Archives(3), Is.Empty);
            Assert.That(File.ReadAllText(SaveSlots.PathOf(3)), Is.EqualTo(before3));
            yield return Tap("NewHotel3");
            yield return Tap("StartInn");
            yield return AfterLoad();
            AssertLayout(HotelScale.LaneInn);
            Assert.That(SaveSlots.ActiveSlot, Is.EqualTo(3));
            Assert.That(File.ReadAllText(_path + ".last-slot"), Is.EqualTo("3"));
            string manual = SaveService.Archives(3).Single();
            Assert.That(File.ReadAllText(manual), Is.EqualTo(before3));
            Assert.That(SaveService.TryRestoreArchive(2, manual), Is.False);
            Assert.That(SaveService.LoadSlot(3).sim.hotelScale, Is.EqualTo(HotelScale.LaneInn));

            yield return Tap("MenuAction", "Settings");
            yield return Tap("English");
            yield return Tap("SaveSlots");
            yield return Tap("Archives3");
            yield return Tap("ReviewBackup0");
            yield return Tap("RestoreBackup");
            yield return AfterLoad();
            AssertLayout(HotelScale.Classic);
            Assert.That(GameText.UseChinese, Is.False);
            Assert.That(Sim.Cash, Is.EqualTo(4321));
            Assert.That(SaveService.Archives(3).Length, Is.EqualTo(2));
            Assert.That(File.ReadAllText(SaveSlots.PathOf(3)), Is.EqualTo(before3));
            yield return Tap("ChooseHotel");
            yield return Tap("Archives3");
            yield return Tap("ReviewBackup0");
            yield return Tap("RestoreBackup");
            yield return AfterLoad();
            AssertLayout(HotelScale.LaneInn);
            Assert.That(File.ReadAllText(SaveSlots.PathOf(1)), Is.EqualTo(before1));
            Assert.That(File.ReadAllText(SaveSlots.PathOf(2)), Is.EqualTo(before2));
            Assert.That(SaveService.Archives(1), Is.Empty);
            Assert.That(SaveService.Archives(2), Is.Empty);
        }

        [UnityTest]
        public IEnumerator BrokenSlotDoesNotGetOverwrittenByFallbackOrAutosave()
        {
            const string invalid = "{broken";
            File.WriteAllText(_path, invalid);
            SaveSlots.RequestLoad(1);
            yield return Boot();
            var coordinator = Object.FindFirstObjectByType<SaveCoordinator>();
            Assert.That(coordinator.CanWriteActiveSlot, Is.False);
            coordinator.RequestProgressAutosave();
            yield return Settle();
            coordinator.SaveGame();
            Assert.That(File.ReadAllText(_path), Is.EqualTo(invalid));
        }

        [UnityTest]
        public IEnumerator ReviewingAnAlertLeavesTheManagerAtReceptionUntilWalkingIsSelected()
        {
            yield return BeginShift();
            var manager = Object.FindFirstObjectByType<ManagerController>();
            var rig = Object.FindFirstObjectByType<ManagerCameraRig>();
            var agent = manager.GetComponent<NavMeshAgent>();
            var start = manager.transform.position;
            var landing = ElevatorController.Instance.CabWorldPos(1) - Vector3.right * 2;
            ManagerPhone.Push("testService","Service",landing,Color.white);
            yield return new WaitForSecondsRealtime(.32f);
            yield return Tap("Go","查看");
            Assert.That(rig.ViewedFloor,Is.EqualTo(1));
            Assert.That(manager.transform.position,Is.EqualTo(start));
            Assert.That(manager.HasWalk,Is.False);
            Assert.That(agent.hasPath,Is.False);
            yield return Tap("DirectorWalkMode");
            yield return new WaitForSecondsRealtime(.32f);
            yield return Tap("Go","前往");
            Assert.That(manager.Stage,Is.EqualTo(ManagerController.WalkStage.ToLift));
            Assert.That(manager.WalkFloor,Is.EqualTo(1));
            Assert.That(Time.timeScale,Is.Zero);
            yield return Tap("PlanningSpeed");
            yield return Tap("PlanningPause");
            float limit = Time.realtimeSinceStartup + 14;
            while (manager.HasWalk && Time.realtimeSinceStartup<limit) yield return null;
            Assert.That(manager.Stage,Is.EqualTo(ManagerController.WalkStage.Arrived));
            Assert.That(Vector3.Distance(manager.transform.position,landing),Is.LessThan(.8f));
            ManagerPhone.Resolve("testService");
        }

        [UnityTest]
        public IEnumerator RestoringTheManagerInTheLiftDoesNotCoverRoomActions()
        {
            yield return BeginShift();
            var manager = Object.FindFirstObjectByType<ManagerController>();
            var lift = ElevatorController.Instance;
            Assert.That(manager.TryRestorePosition(lift.CabWorldPos(0)),Is.True);
            yield return new WaitForSecondsRealtime(.32f);
            Assert.That(lift.PanelOpen,Is.True);
            bool ShowingLift() => _hud.GetComponentsInChildren<TMP_Text>().Any(t=>t.text=="电梯");
            Assert.That(ShowingLift(),Is.False);
            yield return Tap("DirectorWalkMode");
            yield return new WaitForSecondsRealtime(.32f);
            Assert.That(ShowingLift(),Is.True);
            yield return Tap("DirectorWalkMode");
            yield return Tap("HotelOverview");
            yield return Tap("BoardRoom208");
            yield return new WaitForSecondsRealtime(.32f);
            Assert.That(ShowingLift(),Is.False);
            Assert.That(RoomSelection.Selected,Is.EqualTo(208));
            yield return Tap("Primary","免费清理");
            Assert.That(Sim.Clearing.IsClearing(208),Is.True);
        }

        [UnityTest]
        public IEnumerator ManagerWalksFromLobbyViaLiftToLastRoom()
        {
            yield return BeginShift();
            yield return Tap("DirectorWalkMode");
            yield return Tap("FloorPicker");
            yield return Tap("RoomNavigator");
            yield return Tap("NavigateRoom_10");
            var manager = Object.FindFirstObjectByType<ManagerController>();
            Assert.That(manager.Stage, Is.EqualTo(ManagerController.WalkStage.ToLift));
            Assert.That(manager.WalkRoom, Is.EqualTo(210));
            yield return Tap("PlanningSpeed");
            yield return Tap("PlanningPause");
            float timeout = Time.realtimeSinceStartup + 18;
            while (manager.HasWalk && Time.realtimeSinceStartup < timeout) yield return null;
            Assert.That(manager.Stage, Is.EqualTo(ManagerController.WalkStage.Arrived));
            Assert.That(Vector3.Distance(manager.transform.position, HotelFloorPlan.Room(210).Door), Is.LessThan(1.3f));
            yield return Settle();
            Assert.That(RoomDoor.ActivePrompt, Is.Not.Null);
            Assert.That(RoomDoor.ActivePrompt.Room.roomNumber, Is.EqualTo(210));
            Assert.That(_hud.GetComponentsInChildren<TMP_Text>().Any(t => t.text?.Contains("待复原") == true), Is.True);
        }
    }
}
#endif
