using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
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
        public IEnumerator ManagerMustFinishThreeDistinctSpotsAndCanOnlyTurnOneRoomADay()
        {
            var room = Object.FindObjectsByType<Room2DEntity>(FindObjectsInactive.Include,FindObjectsSortMode.None)
                .First(x => x.roomNumber == 204);
            _sim.Rooms.SetState(204,RoomSimState.Dirty);
            room.SetState(Room2DState.Dirty);
            Call("VisitLetterRoom",204);
            Call("BeginTurn",204);
            yield return null;
            Button("TurnPoint0").onClick.Invoke();
            Button("EndTurnaround").onClick.Invoke();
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
