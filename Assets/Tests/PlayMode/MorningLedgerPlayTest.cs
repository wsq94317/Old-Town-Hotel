using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace OldTownHotel.Tests.PlayMode
{
    public class MorningLedgerPlayTest
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private WorldManagementHud _hud;
        private HotelSimSceneBridge _bridge;
        private HotelSim Sim => _bridge.Sim;

        private Button Find(string id) => _hud.GetComponentsInChildren<Button>().Single(b => b.name == id);
        private TMP_Text Text(string id) => _hud.GetComponentsInChildren<TMP_Text>().Single(t => t.name == id);

        private void Tap(string id) => HotelHudPointer.Tap(_hud, Find(id));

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
            _bridge.IsSuspended = false;
            yield return null;
            _bridge.DelegateUntilTomorrow();
            yield return new WaitForSecondsRealtime(.28f);
            Assert.That(_bridge.AwaitingMorningReport, Is.True);
        }

        [UnityTearDown]
        public IEnumerator Teardown() { Time.timeScale = 1; yield return null; }

        [UnityTest]
        public IEnumerator ProjectedCashIncludesExactlyTheRecoverableOverflowAndDetailCannotPayTwice()
        {
            ((List<HotelSim.RefundRequest>)Sim.PendingRefunds).Clear();
            Sim.Safebox.RestoreFromSave(1, 600);
            Sim.Overflow.RestoreFromSave(30);
            Sim.Journey.State.receipts.Add(new RoomReceipts
            {
                room = 207, restored = true, paidKnown = true, workPaid = 1680,
                finishedDay = Sim.Clock.CurrentDay - 1, listedRate = 220, beforeRate = 80
            });
            yield return new WaitForSecondsRealtime(.28f);
            int cash = Sim.Cash;
            int available = cash + 600;
            int bank = Object.FindFirstObjectByType<EconomySystem>().Loan.Balance;
            int pay = DebtPolicy.ScheduledRepaymentFor(bank, Sim.LastSettlement.netToSafebox, available, 150);
            string expected = "$" + (available + 19 - Sim.Payroll.Owed - pay).ToString("N0");
            string Amount() => _hud.GetComponentsInChildren<TMP_Text>()
                .Single(t => t.name == "Value" && t.transform.parent.name == "PaymentProjection").text;
            Assert.That(Amount(), Is.EqualTo(expected));
            Assert.That(Sim.Overflow.Recoverable, Is.EqualTo(19));
            Tap("ReviewRoomReturns");
            yield return null; yield return null;
            Assert.That(Sim.Cash, Is.EqualTo(cash));
            Assert.That(_hud.GetComponentsInChildren<TMP_Text>().Any(t => t.text.Contains("$1,680")), Is.True);
            Tap("OverflowAction");
            yield return null; yield return null;
            Assert.That(Sim.Cash, Is.EqualTo(cash + 19));
            Assert.That(Sim.Overflow.Balance, Is.Zero);
            Assert.That(Amount(), Is.EqualTo(expected));
            Tap("ReviewRoomReturns");
            yield return null; yield return null;
            Assert.That(Sim.Cash, Is.EqualTo(cash + 19));
        }

        [UnityTest]
        public IEnumerator LostRoomCanBeRecheckedOnceAfterConfirmingStock()
        {
            const int n = 212;
            Sim.Journey.CheckIn();
            Sim.Journey.Collect(1);
            Sim.Journey.RestoreRoom(209);
            Sim.Journey.RenovateRoom(203);
            Sim.Journey.State.longestStreak = 3;
            for (int i = 0; i < Sim.Rooms.Count; i++)
            {
                int room = Sim.Rooms.Peek(i).number;
                Sim.Rooms.SetState(room, room < n ? RoomSimState.Dirty : RoomSimState.Ruined);
            }
            Sim.Rooms.SetState(n, RoomSimState.Blocked);
            Sim.Furniture.FurnishDerelictRoom(n,.4f,.6f);
            Sim.Furniture.InRoom(n)[0].faultLineIndex=0;
            Sim.Materials.RestoreFromSave(5);
            Sim.Journey.State.inspection = new ChapterInspection {
                day=Sim.Clock.CurrentDay-1, chapter=1, openBefore=12, openAfter=11, lostCount=1, blockedRoom=n, recheckRoom=n
            };
            Assert.That(Sim.CanRecheck);
            int cash = Sim.Cash;
            var profit = Text("Profit").text;
            Tap("ReportReview");
            yield return new WaitForSecondsRealtime(.18f);
            Tap("ReviewRepair");
            yield return new WaitForSecondsRealtime(.18f);
            Tap("CancelRepair");
            yield return new WaitForSecondsRealtime(.18f);
            Assert.That(Sim.Materials.Stock,Is.EqualTo(5));
            Tap("ReviewRepair");
            yield return new WaitForSecondsRealtime(.18f);
            var order = Find("ConfirmRepair");
            HotelHudPointer.Tap(_hud,order);
            order.onClick.Invoke();
            yield return new WaitForSecondsRealtime(.18f);
            Assert.That(Sim.Materials.Stock,Is.EqualTo(3));
            Assert.That(Sim.Rooms.At(n).state,Is.EqualTo(RoomSimState.Dirty));
            Assert.That(Text("Verdict").text,Does.Contain("12/12"));
            Tap("ClaimCapacity");
            yield return new WaitForSecondsRealtime(.18f);
            Assert.That(Sim.Safebox.Capacity,Is.EqualTo(1200));
            Assert.That(Sim.Cash,Is.EqualTo(cash));
            Assert.That(Text("Profit").text,Is.EqualTo(profit));
            Assert.That(Text("Benefit").text,Does.Contain("1,200"));
        }

        [UnityTest]
        public IEnumerator PaymentsAreReachableWithoutScrollingAndReportDoesNotMoveTheMoneyTwice()
        {
            ((List<HotelSim.RefundRequest>)Sim.PendingRefunds).Clear();
            if (Sim.Safebox.Balance == 0) Sim.Safebox.Deposit(50);
            yield return new WaitForSecondsRealtime(.2f);
            var profit = Text("Profit").text;
            int available = Sim.Cash + Sim.Safebox.Balance;
            int box = Sim.Safebox.Balance;
            var manager = _bridge.LastDelegation;
            Assert.That(manager.requestedByPlayer && manager.stoppedAtClose);
            Assert.That(manager.LastClosedDay, Is.EqualTo(Sim.Clock.CurrentDay-1));
            int owed = Sim.Payroll.Owed;
            Assert.That(owed, Is.GreaterThan(0));
            Tap("SafeAction");
            yield return null; yield return null;
            Assert.That(Sim.Cash, Is.EqualTo(available));
            Assert.That(Sim.Safebox.Balance, Is.Zero);
            Assert.That(Text("ReportReceipt").text, Is.Not.Empty);
            Tap("PayrollAction");
            yield return null; yield return null;
            Assert.That(Sim.Payroll.Owed, Is.Zero);
            Assert.That(Sim.Cash, Is.EqualTo(available - owed));
            var loan = Object.FindFirstObjectByType<EconomySystem>().Loan;
            int expected = DebtPolicy.ScheduledRepaymentFor(loan.Balance, Sim.LastSettlement.netToSafebox, Sim.Cash, 150);
            Tap("BankAction");
            yield return null; yield return null;
            int balance = available - owed - expected;
            Assert.That(Sim.Cash, Is.EqualTo(balance));
            Assert.That(manager.loanPaid, Is.Zero);
            Assert.That(manager.wagesPaid, Is.Zero);
            Assert.That(manager.debtAfter, Is.EqualTo(loan.Balance + expected));
            string Amount(string row) => _hud.GetComponentsInChildren<TMP_Text>().Single(t=>t.name=="Amount" &&
                t.transform.parent.name==row).text;
            Assert.That(Amount("Safe"), Does.Contain("$"+box.ToString("N0")));
            Assert.That(Amount("Payroll"), Does.Contain("$"+owed.ToString("N0")));
            Assert.That(Amount("Bank"), Does.Contain("$"+expected.ToString("N0")));
            Tap("ReportStatement");
            yield return null; yield return null;
            Assert.That(Text("Formula").text, Does.Contain(profit));
            Assert.That(Text("ReportReceipt").text, Is.Empty);
            Tap("ReportReview");
            yield return null; yield return null;
            Tap("ReportPayments");
            yield return null; yield return null;
            Assert.That(Sim.Cash, Is.EqualTo(balance));
            Assert.That(Text("Profit").text, Is.EqualTo(profit));
            Assert.That(_hud.GetComponentsInChildren<Button>().Any(b => b.name == "BankAction"), Is.False);
            Tap("OpenDoors");
            yield return null;
            Assert.That(_bridge.AwaitingMorningReport, Is.False);
        }

        [UnityTest]
        public IEnumerator CollectedLetterShowsBothStaysAndKeepsCashReceiptWhenChangingTabs()
        {
            var p = Sim.Postcard;
            p.firstRoom = 204;
            p.firstDay = 1;
            p.departedOn = 2;
            p.firstRate = p.returnRate = 80;
            p.firstPaid = 156;
            p.scoredFirstNights = 0;
            p.targetRoom = 209;
            p.visitDay = 3;
            p.returnSatisfaction = .91118f;
            p.returnPaid = 73;
            p.settled = true;
            p.signature = p.collected = false;
            int cash = Sim.Cash, safe = Sim.Safebox.Balance;
            var profit = Text("Profit").text;
            Tap("ReportReview");
            yield return null; yield return null;
            Assert.That(Text("FirstRoom").text, Does.Contain("204"));
            Assert.That(Text("FirstRate").text, Does.Contain("× 2"));
            Assert.That(Text("FirstPaid").text, Does.Contain("$156"));
            Assert.That(Text("FirstBill").text, Does.Contain("−$4"));
            Assert.That(Text("ReturnRoom").text, Does.Contain("209"));
            Assert.That(Text("ReturnBill").text, Does.Contain("$73"));
            string note = Text("ReturnNote").text;
            Tap("CollectPostcard");
            yield return null; yield return null;
            Assert.That(Sim.Cash, Is.EqualTo(cash + 60));
            Assert.That(Text("GrantPaid").text, Does.Contain("$60"));
            Tap("ReportPayments");
            yield return null; yield return null;
            Tap("ReportReview");
            yield return null; yield return null;
            Assert.That(Text("ReturnNote").text, Is.EqualTo(note));
            Assert.That(Text("GrantReceipt").text, Does.Contain((cash + 60).ToString("N0")));
            Assert.That(Text("Profit").text, Is.EqualTo(profit));
            Assert.That(Sim.Safebox.Balance, Is.EqualTo(safe));
            Assert.That(_hud.GetComponentsInChildren<Button>().Any(b => b.name == "CollectPostcard"), Is.False);
            Tap("ShowServiceDetails");
            yield return null; yield return null;
            Assert.That(Sim.Cash, Is.EqualTo(cash + 60));
        }

        [UnityTest]
        public IEnumerator RefundsAreNeverBypassedFromAnotherTab()
        {
            var claims = (List<HotelSim.RefundRequest>)Sim.PendingRefunds;
            claims.Clear();
            claims.Add(new HotelSim.RefundRequest {requestId = 89, roomNumber = 203, amount = Sim.Cash + 1, line = "Noisy"});
            claims.Add(new HotelSim.RefundRequest {requestId = 90, roomNumber = 204, amount = 1, line = "Noisy"});
            yield return new WaitForSecondsRealtime(.2f);
            Assert.That(Find("ApproveRefund").interactable, Is.False);
            Assert.That(Find("OpenDoors").interactable, Is.False);
            Tap("ReportStatement");
            yield return null; yield return null;
            Tap("OpenDoors");
            yield return null; yield return null;
            Assert.That(_bridge.AwaitingMorningReport, Is.True);
            Tap("DeclineRefund");
            yield return null; yield return null;
            Assert.That(claims.Count, Is.EqualTo(1));
            int cash = Sim.Cash;
            Tap("ApproveRefund");
            yield return null; yield return null;
            Assert.That(Sim.Cash, Is.EqualTo(cash - 1));
            Assert.That(claims, Is.Empty);
            Assert.That(Find("OpenDoors").interactable, Is.True);
        }
    }
}
