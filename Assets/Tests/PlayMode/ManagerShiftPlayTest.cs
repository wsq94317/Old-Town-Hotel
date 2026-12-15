using System.Collections;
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
    public class ManagerShiftPlayTest
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private WorldManagementHud _hud;
        private HotelSim _sim;
        private Button Button(string name) => _hud.GetComponentsInChildren<Button>().Single(x => x.name == name);
        private void Call(string name, params object[] args) => typeof(WorldManagementHud).GetMethod(name, Private).Invoke(_hud, args);
        [UnitySetUp]
        public IEnumerator Start()
        {
            Time.timeScale = 1;
            SceneManager.LoadScene("Assets/Game/Scenes/Hotel_Manager_25D.unity");
            yield return null;
            yield return null;
            typeof(SaveCoordinator).GetField("autoSaveOnDayEnd",Private).SetValue(Object.FindFirstObjectByType<SaveCoordinator>(),false);
            _hud = Object.FindFirstObjectByType<WorldManagementHud>();
            typeof(WorldManagementHud).GetField("_sessionInitialized",Private).SetValue(_hud,true);
            Call("CloseSessionMenu");
            HotelSimSceneBridge.Instance.IsSuspended = false;
            yield return null;
            Call("SetSpeed", 0f);
            _sim = HotelSimSceneBridge.Instance.Sim;
        }

        [UnityTearDown]
        public IEnumerator Stop()
        {
            if (_hud != null) Call("CloseLedger");
            WorldManagementHud.ClearWorldSelection();
            Time.timeScale = 1;
            yield return null;
        }

        [UnityTest]
        public IEnumerator LookingForTheClockIsReversibleUntilItIsFoundAndSurvivesReload()
        {
            int cash = _sim.Cash, time = _sim.Clock.CurrentMinute;
            _sim.Journey.State.checkIns = 1;
            _sim.Postcard.firstDay = 1;
            _sim.Postcard.firstRoom = 204;
            Assert.That(_sim.InvitePostcardGuest(209, false), Is.True);
            Assert.That(_sim.TryStartJunkClearing(209, out _), Is.True);
            Call("VisitLetterRoom", 209);
            yield return null;
            Call("BeginSearch", 209);
            yield return null;
            Assert.That(HotelSimSceneBridge.Instance.IsSuspended, Is.True);
            Assert.That(Object.FindFirstObjectByType<HotelKeepsakeBench>(), Is.Not.Null);
            Button("FindObject0").onClick.Invoke();
            Button("LeaveSearch").onClick.Invoke();
            yield return null;
            Assert.That(_sim.CanRecoverKeepsake(209), Is.True);
            Assert.That(_sim.Clearing.WorkDoneOn(209), Is.Zero);
            Assert.That(Object.FindFirstObjectByType<HotelKeepsakeBench>(), Is.Null);
            Call("BeginSearch", 209);
            var clock = Button("FindObject1");
            clock.onClick.Invoke();
            clock.onClick.Invoke();
            Assert.That(_sim.DisplayCount, Is.EqualTo(1));
            Assert.That(_sim.Clearing.WorkDoneOn(209), Is.EqualTo(JunkClearingModel.WorkUnitsPerVisit));
            Assert.That(_sim.MatchingTip(0), Is.EqualTo(13));
            foreach (string field in new[] { "_roomHeadline", "_goalBenefitLabel" })
            {
                var label = (TMP_Text)typeof(WorldManagementHud).GetField(field, Private).GetValue(_hud);
                Assert.That(label.text, Does.Contain("1/4"), "Stale underlay on " + field);
            }
            var save = Object.FindFirstObjectByType<SaveCoordinator>().Capture();
            Assert.That(JsonUtility.FromJson<GameState>(JsonUtility.ToJson(save)).sim.journey.keepsakeRooms,
                Is.EquivalentTo(new[] {209}));
            Button("SeeDisplay").onClick.Invoke();
            yield return null;
            Assert.That(Object.FindObjectsByType<HotelKeepsakeBench>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
            Button("Exhibit4").onClick.Invoke();
            Button("VisitKeepsakeRoom").onClick.Invoke();
            yield return null;
            Assert.That(HotelSimSceneBridge.Instance.IsSuspended, Is.False);
            Assert.That(Time.timeScale, Is.Zero);
            Assert.That(_sim.Clock.CurrentMinute, Is.EqualTo(time));
            Assert.That(_sim.Cash, Is.EqualTo(cash));
            Assert.That(RoomSelection.Selected, Is.EqualTo(210));
            Assert.That(_sim.Clearing.IsClearing(210), Is.False);
            Assert.That(Object.FindFirstObjectByType<HotelKeepsakeBench>(), Is.Null);
            Assert.That(GameObject.Find("KeepsakeWorkbench"), Is.Null);
        }

        [UnityTest]
        public IEnumerator GalleryGuestRewardsRealObjectsOnceInAdditionToDailyTips()
        {
            const int room = 207;
            _sim.Postcard.firstDay = 1;
            _sim.Journey.CheckIn();
            _sim.Journey.State.firstSignatureStay = 204;
            _sim.Rooms.SetState(room, RoomSimState.Ready);
            var draft = _sim.CreateRoomDesignDraft(room);
            draft.plan.wallStyle = 5;
            draft.plan.floorStyle = 1;
            Assert.That(_sim.TryAddRoomDecoration(draft, RoomDecorCatalog.Mirror, out _, out _), Is.True);
            Assert.That(_sim.TryAddRoomDecoration(draft, RoomDecorCatalog.AbstractArt, out _, out _), Is.True);
            Assert.That(_sim.TryApplyRoomDesign(draft, out string reason), Is.True, reason);
            _sim.Rooms.SetState(room, RoomSimState.Ready);
            var pending = _sim.PreviewKeys((n,q) => new GuestKey(n,n,true,q));
            _sim.Bookings.Find(pending.ticket).segment = GuestSegment.Vip;
            Call("ForceAllRefresh");
            yield return null;
            int cash = _sim.Cash;
            Assert.That(_sim.TryStyleRequest(out _), Is.True);
            Call("OpenKeyService");
            yield return null;
            var give = Button("GiveKey" + room);
            Assert.That(give.GetComponentsInChildren<TMP_Text>().Count(t => t.name.StartsWith("Decor")), Is.EqualTo(2));
            HotelHudPointer.Tap(_hud, give);
            give.onClick.Invoke();
            yield return null;
            Assert.That(_sim.Cash, Is.EqualTo(cash + 48));
            Assert.That(_sim.PersonalDesk.served, Is.EqualTo(1));
            Assert.That(_hud.GetComponentsInChildren<TMP_Text>().Any(t => t.name == "Reason" && t.text.Contains("$36")), Is.True);
            HotelHudPointer.Tap(_hud, Button("SeeGuestRoom"));
            yield return new WaitForSecondsRealtime(.5f);
            Assert.That(RoomSelection.Selected, Is.EqualTo(room));
            Assert.That(Time.timeScale, Is.Zero);
            Assert.That(Button("Secondary").GetComponentInChildren<TMP_Text>().text, Does.Contain("+$"));
            var rig = Object.FindFirstObjectByType<ManagerCameraRig>();
            Assert.That(rig.ShowingGuestView, Is.True);
            var labels = _hud.GetComponentsInChildren<CanvasGroup>().Single(x => x.name == "GuestVisitLabels");
            Assert.That(labels.blocksRaycasts, Is.False);
            Assert.That(labels.GetComponentsInChildren<TMP_Text>().Count(t => t.name == "Detail"), Is.EqualTo(2));
            var state = new HotelPresentationState();
            rig.CaptureView(state);
            Assert.That(state.cameraX, Is.EqualTo(HotelFloorPlan.Room(room).Centre.x).Within(.01f));
            HotelHudPointer.Tap(_hud, Button("CycleCamera"));
            yield return null;
            Assert.That(rig.IsRoomFramed, Is.True);
            Assert.That(rig.ShowingGuestView, Is.False);
            Assert.That(_hud.GetComponentsInChildren<CanvasGroup>().All(x => x.name != "GuestVisitLabels"), Is.True);
        }

        [UnityTest]
        public IEnumerator DesignGoalFindsTheInspectedRoomAndClaimsAllItsCommissionsOnce()
        {
            _sim.Postcard.quiet = true;
            _sim.Journey.CheckIn();
            _sim.Journey.Collect(80);
            _sim.Journey.RestoreRoom(209);
            const int room = 207; // Deliberately not the first editable room.
            _sim.Rooms.SetState(room, RoomSimState.Ready);
            var draft = _sim.CreateRoomDesignDraft(room);
            draft.plan.wallStyle = 1;
            draft.plan.floorStyle = 1;
            Assert.That(_sim.TryAddRoomDecoration(draft,RoomDecorCatalog.Fern,out _,out _), Is.True);
            Assert.That(_sim.TryAddRoomDecoration(draft,RoomDecorCatalog.BotanicalArt,out _,out _), Is.True);
            Assert.That(_sim.TryApplyRoomDesign(draft,out var reason), Is.True, reason);
            Assert.That(_sim.SignatureInProgress(),Is.EqualTo(room));
            Assert.That(_sim.ClaimableDesignCommissionReward, Is.Zero);
            _sim.Rooms.SetState(room,RoomSimState.Ready);
            Call("ForceAllRefresh");
            yield return null;
            Assert.That(_sim.ClaimableDesignCommissionReward,Is.EqualTo(330));
            HotelHudPointer.Tap(_hud,Button("NextGoal"));
            yield return new WaitForSecondsRealtime(.4f);
            Assert.That(RoomSelection.Selected,Is.EqualTo(room));
            var collect = Button("Secondary");
            Assert.That(collect.GetComponentInChildren<TMP_Text>().text,Does.Contain("330"));
            int cash = _sim.Cash;
            HotelHudPointer.Tap(_hud,collect);
            yield return null;
            Assert.That(_sim.Cash,Is.EqualTo(cash+330));
            Assert.That(_sim.ClaimableDesignCommissionReward,Is.Zero);
            Call("CollectRoomCommissions",room);
            Assert.That(_sim.Cash,Is.EqualTo(cash+330));
            Assert.That(_sim.Journey.Stage,Is.EqualTo(3));
            string Label(string name) => _hud.GetComponentsInChildren<TMP_Text>().Single(t=>t.name==name).text;
            Assert.That(Label("RoomHeadline"),Does.Contain("+$330"));
            Assert.That(Label("RoomDetail"),Does.Contain("$315").And.Contain("+$15"));
            WorldManagementHud.ClearWorldSelection();
            Call("RefreshRoomCard");
            Assert.That(typeof(WorldManagementHud).GetField("_designPaymentRoom",Private).GetValue(_hud),Is.EqualTo(0));
            WorldManagementHud.OpenRoomStudio(room);
            yield return null;
            HotelHudPointer.Tap(_hud,Button("StudioPage_7"));
            yield return null;
            Assert.That(Label("DesignBalance"),Does.Contain("$315").And.Contain("+$15"));
            Assert.That(_sim.Cash,Is.EqualTo(cash+330));
        }

        [UnityTest]
        public IEnumerator FullCollectionSharesItsModelsWithTheDeskAndStaysWithinEachStand()
        {
            // Other play tests can leave the shared view on a guest floor.
            // The display only renders in a close-up on the ground floor.
            var camera = Object.FindFirstObjectByType<ManagerCameraRig>();
            camera.ShowReception();
            yield return null;
            Assert.That(camera.ViewedFloor, Is.Zero);
            var atelier = Object.FindFirstObjectByType<HotelLobbyAtelier>();
            Assert.That(atelier, Is.Not.Null);
            _sim.Journey.State.keepsakeRooms.AddRange(new[] {209,210,211,212,213});
            typeof(HotelLobbyAtelier).GetMethod("Refresh", Private).Invoke(atelier,null);
            var shelf = atelier.transform.Find("Atelier/KeepsakeDisplay");
            Assert.That(shelf.childCount, Is.EqualTo(HotelSim.CollectionSize));
            Call("OpenDisplay");
            yield return null;
            var bench = GameObject.Find("KeepsakeWorkbench");
            Assert.That(bench, Is.Not.Null);
            foreach (Transform model in shelf)
            {
                var mesh = model.GetComponent<MeshFilter>().sharedMesh;
                Assert.That(mesh.bounds.size.x, Is.LessThan(1.04f), model.name);
                Assert.That(mesh.bounds.max.y, Is.LessThan(1.04f), model.name);
                Assert.That(mesh.bounds.min.y, Is.GreaterThan(-.12f), model.name);
                Assert.That(bench.transform.Find(model.name).GetComponent<MeshFilter>().sharedMesh, Is.SameAs(mesh));
                Assert.That(model.GetComponentsInChildren<Collider>(), Is.Empty);
            }
            Button("CloseLedger").onClick.Invoke();
            yield return null;
            Assert.That(GameObject.Find("KeepsakeWorkbench"), Is.Null);
        }

        [UnityTest]
        public IEnumerator VenuePreviewRestoresRoomAndOnlyConfirmationBooksRealTickets()
        {
            Call("VisitLetterRoom",350);
            // Update lays out the room card, then LateUpdate fits the room to
            // the remaining pixels. Capture the first fully rendered view.
            yield return null;
            yield return null;
            var camera = Object.FindFirstObjectByType<ManagerCameraRig>();
            int cash = _sim.Cash;
            int guests = _sim.ActiveStayCount;
            int margin = HotelEconomyPresentation.Build(_sim).ExpectedDailyNet;
            var original = camera.FocusPoint;
            var originalZoom = camera.Zoom;
            Button("HouseEvent").onClick.Invoke();
            yield return null;
            Assert.That(camera.ViewedFloor, Is.EqualTo(0));
            Assert.That(HotelSimSceneBridge.Instance.IsSuspended, Is.True);
            Button("Venue2").onClick.Invoke();
            Button("Ticket1").onClick.Invoke();
            yield return null;
            Assert.That(Object.FindFirstObjectByType<HotelHouseEventArt>(), Is.Not.Null);
            Assert.That(Object.FindFirstObjectByType<HotelHouseEventCast>(), Is.Null);
            Button("LeaveVenue").onClick.Invoke();
            yield return null;
            yield return null;
            Assert.That(camera.FocusPoint, Is.EqualTo(original));
            Assert.That(camera.Zoom, Is.EqualTo(originalZoom));
            Assert.That(_sim.HasEventToday, Is.False);
            Assert.That(camera.ViewedFloor, Is.EqualTo(2));
            Assert.That(camera.IsRoomFramed, Is.True);
            Assert.That(RoomSelection.Selected, Is.EqualTo(350));
            Assert.That(Time.timeScale, Is.Zero);
            Button("HouseEvent").onClick.Invoke();
            Button("Venue1").onClick.Invoke();
            Button("Ticket0").onClick.Invoke();
            var offer = _sim.QuoteEvent(HouseVenue.GardenTea,false);
            Button("OpenEvent").onClick.Invoke();
            yield return null;
            Assert.That(Object.FindFirstObjectByType<HotelHouseEventCast>(), Is.Not.Null);
            Assert.That(camera.FocusPoint, Is.Not.EqualTo(original));
            var captured = Object.FindFirstObjectByType<SaveCoordinator>().Capture().presentation;
            Assert.That(new Vector3(captured.cameraX, captured.cameraY, captured.cameraZ), Is.EqualTo(original));
            Assert.That(captured.cameraZoom, Is.EqualTo(originalZoom));
            Assert.That(_sim.Cash, Is.EqualTo(cash));
            Assert.That(_sim.ActiveStayCount, Is.EqualTo(guests));
            Assert.That(_sim.MiscIncomeToday, Is.EqualTo(offer.Gross));
            Assert.That(HotelEconomyPresentation.Build(_sim).ExpectedDailyNet, Is.EqualTo(margin + offer.Margin));
            Button("OpenEvent").onClick.Invoke();
            yield return null;
            Assert.That(Object.FindFirstObjectByType<HotelHouseEventCast>(), Is.Null);
            Assert.That(Object.FindFirstObjectByType<HotelHouseEventArt>(), Is.Null);
            Assert.That(_sim.MiscIncomeToday, Is.EqualTo(offer.Gross));
            Assert.That(HotelSimSceneBridge.Instance.IsSuspended, Is.False);
        }

        [UnityTest]
        public IEnumerator EnteringWalkModeFromTheTopStoreyDropsTheRemoteRoomCard()
        {
            Object.FindFirstObjectByType<WorldInputController>().SetDirectorMode(true);
            Call("VisitLetterRoom",350);
            yield return null;
            var camera = Object.FindFirstObjectByType<ManagerCameraRig>();
            Assert.That(camera.ViewedFloor, Is.EqualTo(2));
            Assert.That(RoomSelection.Selected, Is.EqualTo(350));
            Button("DirectorWalkMode").onClick.Invoke();
            yield return null;
            Assert.That(camera.IsFollowingTarget, Is.True);
            Assert.That(camera.ViewedFloor, Is.EqualTo(0));
            Assert.That(RoomSelection.Selected, Is.Zero);
            Assert.That(camera.IsRoomFramed, Is.False);
            Object.FindFirstObjectByType<WorldInputController>().SetDirectorMode(true);
        }

        [UnityTest]
        public IEnumerator OpeningGoalChecksInTheWaitingActorThenFollowsTheRealReturnRoom()
        {
            var director = Object.FindFirstObjectByType<GuestLifeDirector>();
            var camera = Object.FindFirstObjectByType<ManagerCameraRig>();
            camera.ShowReception();
            yield return new WaitForSecondsRealtime(.3f);
            var actor = director.FirstArrival;
            Assert.That(actor, Is.Not.Null);
            Assert.That(actor.GetComponentInChildren<PostcardGuestArt>(), Is.Not.Null);
            var screen = camera.GetComponent<Camera>().WorldToScreenPoint(actor.transform.position + Vector3.up);
            var input = Object.FindFirstObjectByType<WorldInputController>();
            typeof(WorldInputController).GetMethod("HandleTap",Private).Invoke(input, new object[] { (Vector2)screen });
            Assert.That(Button("LeaveToStaff"), Is.Not.Null);
            Button("LeaveToStaff").onClick.Invoke();
            Assert.That(director.FirstArrival, Is.SameAs(actor));
            Assert.That(_sim.InvitePostcardGuest(209, false), Is.True);
            Assert.That(_sim.TryStartJunkClearing(209, out _), Is.True);
            int cash = _sim.Cash, materials = _sim.Materials.Stock;
            Button("NextGoal").onClick.Invoke();
            for (int i = 0; i < 3; ++i)
            {
                var offer = (KeyOffer)typeof(WorldManagementHud).GetField("_keyOffer",Private).GetValue(_hud);
                Assert.That(offer, Is.Not.Null);
                if (i == 0)
                {
                    var policy = _hud.GetComponentsInChildren<TextMeshProUGUI>().Single(x=>x.name=="Policy");
                    Assert.That(policy.text, Does.Contain("209"));
                    Assert.That(offer.choices.Any(k=>k.room==209), Is.False);
                }
                var best = offer.choices.First(k=>offer.Matches(k.room));
                Button("GiveKey"+best.room).onClick.Invoke();
                yield return null;
                var labels = _hud.GetComponentsInChildren<TextMeshProUGUI>();
                Assert.That(labels.Single(x=>x.name=="InHandValue").text, Does.Contain(_sim.Cash.ToString("N0")));
                Assert.That(labels.Single(x=>x.name=="AllPendingValue").text, Does.Contain(_sim.UnsettledRoomRevenue.ToString("N0")));
                Assert.That(_hud.GetComponentsInChildren<Button>().Any(b=>b.name.StartsWith("GiveKey")), Is.False);
                Button("NextArrival").onClick.Invoke();
            }
            yield return new WaitForSecondsRealtime(.4f);
            Assert.That(_sim.Cash, Is.EqualTo(cash+68));
            Assert.That(_sim.Materials.Stock, Is.EqualTo(materials+1));
            Assert.That(_sim.Postcard.firstRoom, Is.Not.EqualTo(_sim.Postcard.targetRoom));
            Assert.That(_sim.Postcard.targetRoom, Is.EqualTo(209));
            Assert.That(RoomSelection.Selected, Is.EqualTo(209));
            Assert.That(director.FirstArrival, Is.Null);
            Assert.That(GuestAgent.All.Single(g=>g.name=="Guest_MsLin"), Is.SameAs(actor));
            Assert.That(actor.IsTraveling, Is.True);
            Assert.That(Time.timeScale, Is.Zero);
        }

        [UnityTest]
        public IEnumerator ReturnRoomRequiresConfirmationAndDoesNotTrapTheOtherKeys()
        {
            Call("OpenKeyService");
            KeyOffer CurrentOffer() => (KeyOffer)typeof(WorldManagementHud).GetField("_keyOffer",Private).GetValue(_hud);
            Button("GiveKey" + CurrentOffer().choices[0].room).onClick.Invoke();
            yield return null;
            var next = _sim.PreviewKeys((n, quality) => new GuestKey(n, 0, false, quality));
            Assert.That(next, Is.Not.Null);
            // Mark all ready rooms restored to exercise an invitation in an older hotel.
            for (int n = 201; n <= 208; ++n) _sim.Journey.State.restored.Add(n);
            Button("NextArrival").onClick.Invoke();
            int target = CurrentOffer().choices[0].room;
            Assert.That(_sim.InvitePostcardGuest(target, false), Is.True);
            Call("CloseLedger");
            Call("OpenKeyService");
            yield return null;
            int cash = _sim.Cash;
            HotelHudPointer.Tap(_hud, Button("GiveKey" + target));
            Assert.That(_sim.ArrivalsCheckedInToday, Is.EqualTo(1));
            Assert.That(_sim.Cash, Is.EqualTo(cash));
            Assert.That(_sim.HasActiveStay(target), Is.False);
            HotelHudPointer.Tap(_hud, Button("GiveKey" + CurrentOffer().choices[1].room));
            Assert.That(_sim.ArrivalsCheckedInToday, Is.EqualTo(2));
            Assert.That(_sim.HasActiveStay(target), Is.False);
            Assert.That(_sim.Postcard.invited, Is.True);
            Button("NextArrival").onClick.Invoke();
            target = CurrentOffer().choices[0].room;
            Assert.That(_sim.InvitePostcardGuest(target, false), Is.True);
            Call("CloseLedger");
            Call("OpenKeyService");
            yield return null;
            HotelHudPointer.Tap(_hud, Button("GiveKey" + target));
            Assert.That(_sim.HasActiveStay(target), Is.False);
            HotelHudPointer.Tap(_hud, Button("GiveKey" + target));
            yield return null;
            Assert.That(_sim.ArrivalsCheckedInToday, Is.EqualTo(3));
            Assert.That(_sim.HasActiveStay(target), Is.True);
            Assert.That(_sim.Postcard.invited, Is.True);
            Assert.That(_sim.Postcard.visitDay, Is.Zero);
        }

        [UnityTest]
        public IEnumerator ReopenedRoomShowsItsOrderWhileWaitingForInspection()
        {
            var entity = Object.FindObjectsByType<Room2DEntity>(FindObjectsInactive.Include,FindObjectsSortMode.None)
                .First(x => x.roomNumber == 204);
            _sim.Journey.State.restored.Add(204);
            Assert.That(_sim.InvitePostcardGuest(204,false), Is.True);
            _sim.Rooms.SetState(204,RoomSimState.AwaitingInspection);
            entity.SetState(Room2DState.AwaitingInspection);
            Call("VisitLetterRoom",204);
            yield return null;
            yield return null;
            var primary = (Button)typeof(WorldManagementHud).GetField("_roomPrimary",Private).GetValue(_hud);
            HotelHudPointer.Tap(_hud, primary);
            yield return null;
            Assert.That(_hud.GetComponentsInChildren<TMP_Text>().Single(t => t.name == "ReadyWindow").text, Is.Not.Empty);
            Assert.That((int)typeof(WorldManagementHud).GetField("_workOrderRoom",Private).GetValue(_hud), Is.EqualTo(204));
        }

        [UnityTest]
        public IEnumerator FirstKeyCanBePassedOrHandedOverWithoutTimeAdvancing()
        {
            Call("RefreshOpportunity");
            int cash = _sim.Cash;
            Button("OpportunityBar").onClick.Invoke();
            Assert.That(HotelSimSceneBridge.Instance.IsSuspended, Is.True);
            Button("LeaveToStaff").onClick.Invoke();
            Assert.That(_sim.ArrivalsCheckedInToday, Is.Zero);
            Button("OpportunityBar").onClick.Invoke();
            var offer = (KeyOffer)typeof(WorldManagementHud).GetField("_keyOffer",Private).GetValue(_hud);
            var best = offer.choices.First(k => offer.Matches(k.room));
            var button = Button("GiveKey" + best.room);
            button.onClick.Invoke();
            button.onClick.Invoke();
            yield return null;
            Assert.That(_sim.Cash, Is.EqualTo(cash + 12));
            Assert.That(_sim.Postcard.firstRoom, Is.EqualTo(best.room));
            Assert.That(_sim.ArrivalsCheckedInToday, Is.EqualTo(1));
            Button("SeeGuestRoom").onClick.Invoke();
            yield return null;
            Assert.That(RoomSelection.Selected, Is.EqualTo(best.room));
            Assert.That(Time.timeScale, Is.Zero);
            Assert.That(HotelSimSceneBridge.Instance.IsSuspended, Is.False);
        }

        [UnityTest]
        public IEnumerator GardenRoundCanPayOnTheSpotOrLeaveTheCommissionForLater()
        {
            const int n=207;
            var room = Object.FindObjectsByType<Room2DEntity>(FindObjectsInactive.Include,FindObjectsSortMode.None)
                .First(x=>x.roomNumber==n);
            _sim.Rooms.SetState(n,RoomSimState.Ready);
            var draft=_sim.CreateRoomDesignDraft(n);
            draft.plan.wallStyle=1;
            draft.plan.floorStyle=1;
            Assert.That(_sim.TryAddRoomDecoration(draft,RoomDecorCatalog.Fern,out _,out _),Is.True);
            Assert.That(_sim.TryAddRoomDecoration(draft,RoomDecorCatalog.BotanicalArt,out _,out _),Is.True);
            int cash=_sim.Cash;
            Assert.That(_sim.TryApplyRoomDesign(draft,out var why),Is.True,why);
            room.SetState(Room2DState.Dirty);
            Call("VisitLetterRoom",n);
            Call("BeginTurn",n);
            yield return null;
            Button("TurnPoint2").onClick.Invoke();
            Button("TurnPoint1").onClick.Invoke();
            Assert.That(_sim.ClaimableDesignCommissionReward,Is.Zero);
            Assert.That(_sim.Cash,Is.EqualTo(cash-315));
            Button("TurnPoint0").onClick.Invoke();
            yield return null;
            var take=Button("TurnPayment");
            Assert.That(_sim.ClaimableDesignCommissionReward,Is.EqualTo(330));
            Assert.That(_sim.Cash,Is.EqualTo(cash-315));
            HotelHudPointer.Tap(_hud,take);
            yield return null;
            Assert.That(_sim.Cash,Is.EqualTo(cash+15));
            Assert.That(take.gameObject.activeSelf,Is.False);
            take.onClick.Invoke();
            Assert.That(_sim.Cash,Is.EqualTo(cash+15));
            Assert.That(_hud.GetComponentsInChildren<TMP_Text>().Single(x=>x.name=="TurnHelp").text,Does.Contain("+$15"));
            Assert.That(_sim.ClaimableDesignCommissionReward,Is.Zero);
            Assert.That(_sim.Rooms.At(n).state,Is.EqualTo(RoomSimState.Ready));
            Assert.That(_sim.Journey.State.lastTurnDay,Is.EqualTo(_sim.Clock.CurrentDay));
        }

        [UnityTest]
        public IEnumerator ManagerMustFinishThreeDistinctSpotsAndCanOnlyTurnOneRoomADay()
        {
            var room = Object.FindObjectsByType<Room2DEntity>(FindObjectsInactive.Include,FindObjectsSortMode.None)
                .First(x => x.roomNumber == 204);
            _sim.Rooms.SetState(204,RoomSimState.Dirty);
            room.SetState(Room2DState.Dirty);
            Call("VisitLetterRoom",204);
            Call("BeginTurn",204);
            yield return null;
            var art=Object.FindObjectsByType<RoomSceneBinder>(FindObjectsInactive.Include,FindObjectsSortMode.None)
                .Single(x=>x.RoomNumber==204).transform;
            bool Rumpled() => art.GetComponentsInChildren<MeshFilter>().Any(f=>f.name.StartsWith("Status_Rumpled_"));
            var marks=art.Find("RoundFootprints").gameObject;
            var towel=art.Find("RoundTowel").gameObject;
            Assert.That(Rumpled() && marks.activeInHierarchy && towel.activeInHierarchy, Is.True);
            Button("TurnPoint0").onClick.Invoke();
            Assert.That(Rumpled(), Is.False);
            Button("TurnPoint2").onClick.Invoke();
            Assert.That(!marks.activeSelf && towel.activeSelf, Is.True);
            Button("EndTurnaround").onClick.Invoke();
            Assert.That(Rumpled(), Is.True);
            Assert.That(!marks.activeSelf && !towel.activeSelf, Is.True);
            Assert.That(_sim.Journey.State.lastTurnDay, Is.Zero);
            Assert.That(room.currentState, Is.EqualTo(Room2DState.Dirty));
            Call("BeginTurn",204);
            yield return null;
            yield return null;
            yield return null;
            var interior = Object.FindObjectsByType<RoomSceneBinder>(FindObjectsInactive.Include,FindObjectsSortMode.None)
                .First(x => x.RoomNumber == 204).GetComponentInChildren<RoomFurnitureView>(true);
            var bed = interior.FindModel(FurnitureSlot.Bed);
            var bath = interior.FindModel(FurnitureSlot.Bathroom);
            var cam = Object.FindFirstObjectByType<ManagerCameraRig>().GetComponent<Camera>();
            Assert.That(Vector2.Distance(Button("TurnPoint0").transform.position,cam.WorldToScreenPoint(bed.position + Vector3.up * .7f)), Is.LessThan(8));
            Assert.That(Vector2.Distance(Button("TurnPoint1").transform.position,cam.WorldToScreenPoint(bath.position + Vector3.up * .6f)), Is.LessThan(8));
            Button("TurnPoint0").onClick.Invoke();
            Button("TurnPoint0").onClick.Invoke();
            Button("TurnPoint1").onClick.Invoke();
            Assert.That(marks.activeSelf && !towel.activeSelf && !Rumpled(), Is.True);
            Assert.That(_sim.Rooms.At(204).state, Is.EqualTo(RoomSimState.Dirty));
            Button("TurnPoint2").onClick.Invoke();
            Assert.That(room.currentState, Is.EqualTo(Room2DState.Ready));
            Assert.That(_sim.Rooms.At(204).state, Is.EqualTo(RoomSimState.Ready));
            Assert.That(_sim.Journey.State.lastTurnDay, Is.EqualTo(_sim.Clock.CurrentDay));
            Call("CloseLedger");
            room.SetState(Room2DState.Dirty);
            _sim.Rooms.SetState(204,RoomSimState.Dirty);
            Call("BeginTurn",204);
            Assert.That(HotelSimSceneBridge.Instance.IsSuspended, Is.False);
        }
    }
}
