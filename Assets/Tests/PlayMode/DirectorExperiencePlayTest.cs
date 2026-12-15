using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using TouchPhase=UnityEngine.InputSystem.TouchPhase;

namespace OldTownHotel.Tests.PlayMode
{
    public class DirectorExperiencePlayTest
    {
        private const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        private WorldManagementHud _hud;
        private ManagerCameraRig _rig;
        private readonly List<InputDevice> _devices=new List<InputDevice>();
        private InputSettings.BackgroundBehavior _backgroundBehavior;
        private InputSettings.UpdateMode _inputUpdateMode;
        private string _inputTrace="";
        private WorldInputController _manuallyPumpedInput;
        private void PumpCameraInput()
        {
            InputSystem.Update();
            var input=Object.FindFirstObjectByType<WorldInputController>();
            var result=typeof(WorldInputController).GetMethod("TickCameraInput",Private).Invoke(input,null);
            _inputTrace+=" [blocked="+WorldManagementHud.SceneCameraInputBlocked+", mouse="+Mouse.current?.name+", right="+Mouse.current?.rightButton.isPressed
                +", pos="+Mouse.current?.position.ReadValue()+", over="+(Mouse.current!=null&&WorldManagementHud.ContainsScreenPoint(Mouse.current.position.ReadValue()))
                +", orbit="+typeof(WorldInputController).GetField("_orbitMouse",Private).GetValue(input)+", touches="+(Touchscreen.current!=null?Touchscreen.current.touches.Count(x=>x.press.isPressed):0)
                +", result="+result+", yaw="+_rig.Yaw+", zoom="+_rig.Zoom+"]";
        }
        private object Hud(string method,params object[] args)=>typeof(WorldManagementHud).GetMethod(method,Private).Invoke(_hud,args);
        private Button Button(string name)=>_hud.GetComponentsInChildren<Button>(true).Single(x=>x.name==name);
        [UnitySetUp]
        public IEnumerator LoadHotel()
        {
            Time.timeScale=1;SceneManager.LoadScene("Assets/Game/Scenes/Hotel_Manager_25D.unity");
            _backgroundBehavior=InputSystem.settings.backgroundBehavior;
            _inputTrace="";
            _inputUpdateMode=InputSystem.settings.updateMode;
            InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
            yield return null;yield return null;
            typeof(SaveCoordinator).GetField("autoSaveOnDayEnd",Private).SetValue(Object.FindFirstObjectByType<SaveCoordinator>(),false);
            _hud=Object.FindFirstObjectByType<WorldManagementHud>();
            typeof(WorldManagementHud).GetField("_sessionInitialized",Private).SetValue(_hud,true);
            Hud("CloseSessionMenu");HotelSimSceneBridge.Instance.IsSuspended=true;RoomSelection.Clear();
            Object.FindFirstObjectByType<WorldInputController>().SetDirectorMode(true);
            _rig=Object.FindFirstObjectByType<ManagerCameraRig>();_rig.FocusOnPoint(HotelFloorPlan.Room(201).Centre,true);
            yield return null;Hud("RefreshSceneControls");
        }
        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            foreach(var device in _devices)if(device.added)InputSystem.RemoveDevice(device);_devices.Clear();
            InputSystem.settings.backgroundBehavior=_backgroundBehavior;
            InputSystem.settings.updateMode=_inputUpdateMode;
            if(_manuallyPumpedInput!=null)_manuallyPumpedInput.enabled=true;
            Time.timeScale=1;yield return null;
        }

        [UnityTest]
        public IEnumerator LedgerPausesFiltersAndFramesTheChosenRoom()
        {
            var host = HotelSimSceneBridge.Instance;
            host.IsSuspended = false;
            Hud("SetSpeed", 0f);
            Button("HotelOverview").onClick.Invoke();
            yield return null;
            Assert.That(host.IsSuspended, Is.True);
            Assert.That(WorldManagementHud.SceneCameraInputBlocked, Is.True);
            Assert.That(_hud.GetComponentsInChildren<Button>().Count(x => x.name.StartsWith("BoardRoom")), Is.EqualTo(100));
            Button("BoardFilter5").onClick.Invoke();
            Assert.That(Button("BoardRoom204").interactable, Is.False);
            Assert.That(Button("BoardRoom209").interactable, Is.True);
            Button("BoardRoom209").onClick.Invoke();
            yield return null;
            Assert.That(Time.timeScale, Is.Zero);
            Assert.That(host.IsSuspended, Is.False);
            Assert.That(RoomSelection.Selected, Is.EqualTo(209));
            Assert.That(_rig.IsRoomFramed, Is.True);
            Button("CycleCamera").onClick.Invoke();
            Button("CycleCamera").onClick.Invoke();
            Assert.That(_rig.IsFloorOverview, Is.True);
            Button("CycleCamera").onClick.Invoke();
            Assert.That(_rig.IsRoomFramed, Is.True);
            WorldManagementHud.ClearWorldSelection();
            Assert.That(_rig.IsRoomFramed, Is.False);
        }

        [UnityTest]
        public IEnumerator WholeRoomSelectionWorksFromEverySideWithoutMovingManager()
        {
            var manager=Object.FindFirstObjectByType<ManagerController>();var position=manager.transform.position;
            var cam=_rig.GetComponent<Camera>();
            foreach(float angle in new[]{0f,90f,180f,270f}) {
                _rig.OrbitBy(Mathf.DeltaAngle(_rig.Yaw,angle));yield return new WaitForSecondsRealtime(.15f);
                var point=HotelFloorPlan.Room(201).Centre;
                Assert.That(WorldInputController.TryFindDirectorRoom(cam.ScreenPointToRay(cam.WorldToScreenPoint(point)),1,out var room),Is.True);
                Assert.That(room.RoomNumber,Is.EqualTo(201));
            }
            Assert.That(manager.transform.position,Is.EqualTo(position));
            _rig.SetOverhead(true);yield return new WaitForSecondsRealtime(.3f);
            Assert.That(_rig.Pitch,Is.EqualTo(HotelCameraFraming.OverviewPitch));
            Assert.That(_rig.Pitch,Is.InRange(80f,85f));
            var binder=Object.FindObjectsByType<RoomSceneBinder>(FindObjectsInactive.Include,FindObjectsSortMode.None).Single(x=>x.RoomNumber==201);
            var label=binder.GetComponentInChildren<TextMesh>(true);
            Assert.That(Quaternion.Angle(label.transform.rotation,_rig.transform.rotation),Is.LessThan(2),"Room labels must remain readable in overhead view.");
        }

        private void TouchVisible(string name)
        {
            var button = Button(name);
            Assert.That(button.isActiveAndEnabled && button.interactable, Is.True, name);
            var rect = (RectTransform)button.transform;
            Vector2 p = rect.TransformPoint(rect.rect.center);
            var hit = new List<RaycastResult>();
            var data = new PointerEventData(EventSystem.current) { position = p };
            EventSystem.current.RaycastAll(data, hit);
            Assert.That(hit, Is.Not.Empty, name);
            Assert.That(hit[0].gameObject.GetComponentInParent<Button>(), Is.SameAs(button), name);
            Assert.That(WorldManagementHud.ContainsScreenPoint(p), Is.True, name);
            ExecuteEvents.ExecuteHierarchy(hit[0].gameObject, data, ExecuteEvents.pointerClickHandler);
        }

        [UnityTest]
        public IEnumerator StandingAt350RotateInPlaceAndFindReceptionWithoutMovingManager()
        {
            var manager = Object.FindFirstObjectByType<ManagerController>();
            var original = manager.transform.position;
            var host = HotelSimSceneBridge.Instance;
            host.IsSuspended = false;
            Hud("SetSpeed",0f);
            int minute = host.Sim.Clock.CurrentMinute;
            WorldManagementHud.SelectRoom(350);
            yield return new WaitForSecondsRealtime(.6f);
            float initial = _rig.Yaw;
            var top = Button("PlanningPause").GetComponent<RectTransform>();
            var card = (RectTransform)typeof(WorldManagementHud).GetField("_roomCard",Private).GetValue(_hud);
            var camera = _rig.GetComponent<Camera>();
            for (int turns = 1; turns <= 4; turns++)
            {
                TouchVisible("TurnScene");
                Assert.That(Mathf.DeltaAngle(initial + turns * 90,_rig.Yaw), Is.EqualTo(0).Within(.02f));
                Assert.That(_rig.IsRoomFramed, Is.True);
                float start = Time.realtimeSinceStartup;
                do
                {
                    yield return null;
                    float low = card.TransformPoint(card.rect.max).y;
                    float high = top.TransformPoint(top.rect.min).y;
                    foreach (float x in new[]{-2.5f,2.5f})
                    foreach (float z in new[]{-2.5f,2.5f})
                    foreach (float y in new[]{0,2.7f})
                    {
                        var p = camera.WorldToScreenPoint(HotelFloorPlan.Room(350).Centre + new Vector3(x,y,z));
                        Assert.That(p.y, Is.InRange(low-1,high+1), "Room must stay between visible controls");
                        Assert.That(p.x, Is.InRange(camera.pixelRect.xMin, camera.pixelRect.xMax));
                    }
                } while (Time.realtimeSinceStartup - start < .34f);
            }
            TouchVisible("TurnScene");
            TouchVisible("CycleCamera");
            Assert.That(_rig.IsAbove, Is.True);
            Assert.That(_rig.RoomTurn, Is.EqualTo(90f).Within(.02f));
            TouchVisible("CycleCamera");
            yield return new WaitForSecondsRealtime(.25f);
            Assert.That(_rig.IsFloorOverview, Is.True);
            Assert.That(card.gameObject.activeSelf, Is.False);
            TouchVisible("ReturnFrontDesk");
            yield return new WaitForSecondsRealtime(.25f);
            Assert.That(_rig.ViewedFloor, Is.Zero);
            Assert.That(_rig.FocusPoint.z, Is.InRange(2,5));
            Assert.That(Mathf.Abs(_rig.FocusPoint.x), Is.LessThan(.5f));
            Assert.That(_rig.Zoom, Is.LessThan(9));
            Assert.That(RoomSelection.Selected, Is.Zero);
            Assert.That(manager.transform.position, Is.EqualTo(original));
            Assert.That(host.Sim.Clock.CurrentMinute, Is.EqualTo(minute));
            Assert.That(Time.timeScale, Is.Zero);
        }

        [UnityTest]
        public IEnumerator DraggingToAnotherWingClosesOldRoomAndLobbyStartsAtReception()
        {
            WorldManagementHud.SelectRoom(350);
            yield return new WaitForSecondsRealtime(.4f);
            _rig.ApplyScreenDrag(new Vector2(140,400), new Vector2(162,400));
            _rig.EndFreeLook();
            Assert.That(RoomSelection.Selected, Is.EqualTo(350));
            float h = _rig.GetComponent<Camera>().pixelHeight;
            _rig.ApplyScreenDrag(new Vector2(120, .15f*h), new Vector2(120, .66f*h));
            _rig.EndFreeLook();
            yield return new WaitForSecondsRealtime(.3f);
            Assert.That(RoomSelection.Selected, Is.Zero);
            var map = _hud.GetComponentInChildren<HotelLocator>();
            Assert.That(map.canvasRenderer.GetMesh().vertexCount, Is.GreaterThan(40));
            TouchVisible("FloorPicker");
            yield return new WaitForSecondsRealtime(.25f);
            TouchVisible("ViewFloor_0");
            yield return new WaitForSecondsRealtime(.25f);
            Assert.That(_rig.ViewedFloor, Is.Zero);
            Assert.That(_rig.Zoom, Is.LessThan(9f));
            Assert.That(Mathf.Abs(_rig.FocusPoint.x), Is.LessThan(.5f));
            TouchVisible("CycleCamera");
            yield return new WaitForSecondsRealtime(.3f);
            Assert.That(_rig.IsFloorOverview,Is.True);
            _rig.ApplyScreenDrag(Vector2.zero, new Vector2(1.1f*h,1.1f*h));
            _rig.EndFreeLook();
            Assert.That(Mathf.Abs(_rig.FocusPoint.x), Is.LessThan(30));
            Assert.That(Mathf.Abs(_rig.FocusPoint.z), Is.LessThan(17));
        }

        [UnityTest]
        public IEnumerator WalkRouteWaitsForPlayUsesLiftAndStopsOutsideRoom()
        {
            var input = Object.FindFirstObjectByType<WorldInputController>();
            var manager = Object.FindFirstObjectByType<ManagerController>();
            var start = manager.transform.position;
            HotelSimSceneBridge.Instance.IsSuspended = false;
            Hud("SetSpeed",0f);
            _rig.ShowReception();
            yield return new WaitForSecondsRealtime(.33f);
            TouchVisible("DirectorWalkMode");
            yield return new WaitForSecondsRealtime(.3f);
            TouchVisible("OpportunityBar");
            yield return new WaitForSecondsRealtime(.22f);
            TouchVisible("NavigateRoom_4");
            yield return new WaitForSecondsRealtime(.37f);
            Assert.That(input.IsDirectorMode, Is.False);
            Assert.That(manager.Stage, Is.EqualTo(ManagerController.WalkStage.ToLift));
            Assert.That(manager.WalkRoom, Is.EqualTo(204));
            Assert.That(Vector3.Distance(manager.transform.position,start),Is.LessThan(.05f));
            var trail = _hud.GetComponentInChildren<ManagerTrail>();
            Assert.That(trail.raycastTarget, Is.False);
            Assert.That(trail.canvasRenderer.GetMesh().vertexCount,Is.GreaterThan(0));
            Assert.That(_rig.IsFollowingTarget, Is.True);
            TouchVisible("OpportunityBar");
            yield return new WaitForSecondsRealtime(.25f);
            Assert.That(manager.HasWalk, Is.False);
            Assert.That(manager.IsMoving, Is.False);
            TouchVisible("FloorPicker");
            yield return new WaitForSecondsRealtime(.2f);
            TouchVisible("RoomNavigator");
            yield return new WaitForSecondsRealtime(.22f);
            TouchVisible("NavigateRoom_4");
            yield return new WaitForSecondsRealtime(.25f);
            Assert.That(manager.HasWalk, Is.True);
            Assert.That(manager.PlanWalk(new Vector3(0,FloorMath.BaseYFor(6),0)), Is.False);
            Assert.That(manager.WalkRoom, Is.EqualTo(204));
            Hud("SetSpeed",3f);
            float deadline = Time.realtimeSinceStartup+20;
            while (manager.HasWalk && Time.realtimeSinceStartup < deadline)
            {
                if (RoomDoor.ActivePrompt != null)
                    Assert.That(RoomDoor.ActivePrompt.Room.roomNumber, Is.EqualTo(204), "Prompt in passing");
                yield return null;
            }
            yield return new WaitForSecondsRealtime(.45f);
            Assert.That(manager.Stage,Is.EqualTo(ManagerController.WalkStage.Arrived));
            Assert.That(_rig.ViewedFloor,Is.EqualTo(1));
            var room = HotelFloorPlan.Room(204);
            Assert.That(Vector3.Distance(manager.transform.position, room.Door - room.Outward*.7f),Is.LessThan(.45f));
            Assert.That(RoomDoor.ActivePrompt?.Room.roomNumber, Is.EqualTo(204));
            Assert.That(ElevatorController.Instance.PanelOpen,Is.False);
            var leaf = RoomDoor.ActivePrompt.transform.Find("DoorPanel").GetComponent<Renderer>();
            _rig.OrbitBy(Mathf.DeltaAngle(_rig.Yaw, 0f));
            yield return new WaitForSecondsRealtime(.6f);
            Assert.That(leaf.sharedMaterial.name,Is.EqualTo("WalkDoorTint"));
            Assert.That(trail.canvasRenderer.GetMesh().vertexCount, Is.GreaterThan(0));
            _rig.RotateStep(180);
            yield return new WaitForSecondsRealtime(.65f);
            Assert.That(_rig.IsFollowingTarget, Is.True);
            Assert.That(leaf.sharedMaterial.name, Does.StartWith("Craft_Walnut"));
            Assert.That(RoomDoor.ActivePrompt.IsOpen, Is.False);
            var doorButtons = _hud.GetComponentsInChildren<Button>().Where(b=>b.name=="Action").ToArray();
            Assert.That(doorButtons.Length,Is.EqualTo(2));
            foreach (var b in doorButtons)
            {
                var label = b.GetComponentInChildren<TMP_Text>();
                Assert.That(label.isTextTruncated,Is.False,label.text);
                Assert.That(label.textInfo.characterCount,Is.GreaterThan(0));
                Assert.That(b.GetComponent<RectTransform>().rect.height,Is.GreaterThanOrEqualTo(44));
            }
            HotelHudPointer.Tap(_hud,doorButtons[1]);
            yield return new WaitForSecondsRealtime(.25f);
            Assert.That(RoomDoor.ActivePrompt,Is.Null);
            TouchVisible("ReturnFrontDesk");
            deadline = Time.realtimeSinceStartup+20;
            while (manager.HasWalk && Time.realtimeSinceStartup < deadline) yield return null;
            yield return new WaitForSecondsRealtime(.35f);
            Assert.That(manager.Stage, Is.EqualTo(ManagerController.WalkStage.Arrived));
            Assert.That(_rig.ViewedFloor,Is.Zero);
            Assert.That(Vector3.Distance(manager.transform.position,start),Is.LessThan(.65f));
            Assert.That(_rig.IsFollowingTarget, Is.True);
            Assert.That(input.IsDirectorMode, Is.False);
            TouchVisible("DirectorWalkMode");
            Assert.That(input.IsDirectorMode, Is.True);
        }

        [UnityTest]
        public IEnumerator DoorPinFollowsRotationAndIsTheOnlyCloseLabelUntilFraming()
        {
            HotelSimSceneBridge.Instance.IsSuspended = false;
            Hud("SetSpeed", 0f);
            var cam = _rig.GetComponent<Camera>();
            var input = Object.FindFirstObjectByType<WorldInputController>();
            var pose = HotelFloorPlan.Room(204);
            Vector3 door = pose.Door + pose.Outward * .31f + Vector3.up * .71f;
            _rig.FocusOnPoint(pose.Door, true);
            _rig.SetZoom(5);
            var room = Object.FindObjectsByType<RoomSceneBinder>(FindObjectsInactive.Include,FindObjectsSortMode.None)
                .Single(r => r.RoomNumber == 204);
            Vector2 click = Vector2.zero;
            foreach (float yaw in new[] { 0f, 90f, 180f, 270f })
            {
                _rig.OrbitBy(Mathf.DeltaAngle(_rig.Yaw,yaw));
                yield return new WaitForSecondsRealtime(.35f);
                var pin = _hud.GetComponentsInChildren<Image>().Single(i => i.name == "FloorRoom_4");
                click = pin.transform.position;
                Assert.That(pin.raycastTarget, Is.False);
                Assert.That(pin.GetComponentInChildren<TMP_Text>().text, Does.Contain("204"));
                Assert.That(WorldManagementHud.ContainsScreenPoint(click), Is.False);
                Assert.That(Vector2.Distance(click,cam.WorldToScreenPoint(door)), Is.LessThan(1.5f));
                Assert.That(room.GetComponentInChildren<TextMesh>(true).GetComponent<Renderer>().enabled, Is.False);
            }
            typeof(WorldInputController).GetMethod("HandleTap",Private).Invoke(input, new object[]{click});
            yield return new WaitForSecondsRealtime(.35f);
            Assert.That(RoomSelection.Selected, Is.EqualTo(204));
            Assert.That(_hud.GetComponentsInChildren<Image>().Any(i=>i.name.StartsWith("FloorRoom_")), Is.False);
        }

        [UnityTest]
        public IEnumerator LobbyLabelsFollowRotationAndFocusTheRightSalonWithoutMovingAnyone()
        {
            var host = HotelSimSceneBridge.Instance;
            host.IsSuspended = false;
            Hud("SetSpeed", 0f);
            Hud("ViewSceneFloor", 0);
            var manager = Object.FindFirstObjectByType<ManagerController>();
            var input = Object.FindFirstObjectByType<WorldInputController>();
            var start = manager.transform.position;
            int minute = host.Sim.Clock.CurrentMinute;
            Image[] Tags() => _hud.GetComponentsInChildren<Image>().Where(x=>x.name.StartsWith("LobbyPlace")).ToArray();
            foreach (int id in new[] {1,0,3})
            {
                _rig.ViewEntireFloor();
                yield return new WaitForSecondsRealtime(.32f);
                Assert.That(Tags().Length,Is.GreaterThanOrEqualTo(6));
                if (id == 0)
                {
                    TouchVisible("TurnScene");
                    yield return new WaitForSecondsRealtime(.61f);
                }
                var label = Tags().Single(t=>t.name=="LobbyPlace"+id);
                Assert.That(label.raycastTarget,Is.False);
                Vector2 tap = label.transform.position;
                Assert.That(WorldManagementHud.ContainsScreenPoint(tap),Is.False);
                typeof(WorldInputController).GetMethod("HandleTap",Private).Invoke(input,new object[]{tap});
                yield return new WaitForSecondsRealtime(.35f);
                Assert.That(Tags(),Is.Empty);
                Assert.That(_rig.Zoom,Is.LessThan(10f));
                Assert.That(_rig.FocusPoint.x*(id==0?-1:1),Is.InRange(20,30));
                Assert.That(_rig.FocusPoint.z*(id==3?-1:1),Is.InRange(12,19));
            }
            TouchVisible("ReturnFrontDesk");
            yield return new WaitForSecondsRealtime(.22f);
            Assert.That(_rig.FocusPoint.z, Is.InRange(2,5));
            Assert.That(manager.transform.position, Is.EqualTo(start));
            Assert.That(host.Sim.Clock.CurrentMinute, Is.EqualTo(minute));
        }

        [UnityTest]
        public IEnumerator MapPinsStayOnRoomsThroughRotationAndDoNotStealDragStart()
        {
            HotelSimSceneBridge.Instance.IsSuspended = false;
            Hud("SetSpeed", 0f);
            Hud("ViewSceneFloor", 1);
            yield return new WaitForSecondsRealtime(.4f);
            var cam = _rig.GetComponent<Camera>();
            var input = Object.FindFirstObjectByType<WorldInputController>();
            Vector2 pin = Vector2.zero;
            for (int turn = 0; turn < 4; ++turn)
            {
                var tags = _hud.GetComponentsInChildren<Image>().Where(x=>x.name.StartsWith("FloorRoom_")).ToArray();
                Assert.That(tags.Length, Is.EqualTo(8), "Unopened rooms stay visually quiet.");
                foreach (Image label in tags)
                {
                    Assert.That(label.raycastTarget, Is.False);
                    int number = 200 + int.Parse(label.name.Split('_')[1]);
                    var world = HotelFloorPlan.Room(number).Centre;
                    Vector2 point = label.transform.position;
                    Assert.That(Vector2.Distance(point, cam.WorldToScreenPoint(world)), Is.LessThan(1.5f), label.name);
                    Assert.That(WorldManagementHud.ContainsScreenPoint(point), Is.False, label.name);
                    if (number == 204) pin = point;
                }
                if (turn == 3) break;
                TouchVisible("TurnScene");
                yield return new WaitForSecondsRealtime(.6f);
            }
            Assert.That(pin, Is.Not.EqualTo(Vector2.zero));
            typeof(WorldInputController).GetMethod("HandleTap",Private).Invoke(input, new object[]{pin});
            yield return new WaitForSecondsRealtime(.3f);
            Assert.That(RoomSelection.Selected, Is.EqualTo(204));
            Assert.That(_hud.GetComponentsInChildren<Image>().Any(x=>x.name.StartsWith("FloorRoom_")), Is.False);
            var detail = _hud.GetComponentsInChildren<TextMeshProUGUI>().Single(x=>x.name=="RoomDetail");
            var income = _hud.GetComponentsInChildren<TextMeshProUGUI>().Single(x=>x.name=="RoomHeadline");
            Assert.That(detail.text, Does.Contain("%"));
            Assert.That(income.text, Does.Contain("=").And.Contain("$"));
        }

        [UnityTest]
        public IEnumerator BoardAndPlanShareAClockAndKeepTheOriginalViewUntilARoomIsChosen()
        {
            var host = HotelSimSceneBridge.Instance;
            host.IsSuspended = false;
            Hud("SetSpeed", 1f);
            _rig.ShowReception();
            yield return new WaitForSecondsRealtime(.25f);
            var position = _rig.FocusPoint;
            float zoom = _rig.Zoom;
            TouchVisible("HotelOverview");
            yield return null;
            Assert.That(host.IsSuspended, Is.True);
            TouchVisible("BoardFilter7");
            Assert.That(Button("BoardRoom204").interactable, Is.True);
            Assert.That(Button("BoardRoom201").interactable, Is.True);
            Assert.That(Button("BoardRoom209").interactable, Is.False);
            TouchVisible("ViewPlan");
            yield return null;
            Assert.That(Time.timeScale, Is.Zero);
            Assert.That(host.IsSuspended, Is.True);
            TouchVisible("PlanFloor3");
            yield return null;
            for (int i = 1; i <= 50; ++i)
            {
                var key = Button("NavigateRoom_" + i);
                var text = key.GetComponentInChildren<TextMeshProUGUI>();
                text.ForceMeshUpdate();
                Assert.That(text.text, Is.EqualTo((300+i).ToString()));
                Assert.That(text.isTextOverflowing || text.isTextTruncated, Is.False, key.name);
            }
            TouchVisible("PlanToBoard");
            yield return null;
            TouchVisible("CloseLedger");
            yield return null;
            Assert.That(host.IsSuspended, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(_rig.ViewedFloor, Is.Zero);
            Assert.That(_rig.FocusPoint, Is.EqualTo(position));
            Assert.That(_rig.Zoom, Is.EqualTo(zoom).Within(.1f));
            TouchVisible("HotelOverview");
            yield return null;
            TouchVisible("ViewPlan");
            yield return null;
            TouchVisible("PlanFloor3");
            yield return null;
            TouchVisible("NavigateRoom_50");
            yield return null;
            Assert.That(_rig.ViewedFloor, Is.EqualTo(2));
            Assert.That(RoomSelection.Selected, Is.EqualTo(350));
        }

        [UnityTest]
        public IEnumerator RoomNavigationReachesTheFarWingAndHasFiftyAccessibleTargets()
        {
            HotelSimSceneBridge.Instance.IsSuspended = false;
            Hud("SetSpeed", 0f);
            Button("FloorPicker").onClick.Invoke();
            yield return null;
            Button("RoomNavigator").onClick.Invoke();yield return null;
            var navigator=(RectTransform)typeof(WorldManagementHud).GetField("_sceneNavigator",Private).GetValue(_hud);
            Assert.That(navigator.gameObject.activeInHierarchy,Is.True);
            Assert.That(navigator.GetComponentsInChildren<Button>().Count(x=>x.name.StartsWith("NavigateRoom_")),Is.EqualTo(50));
            var button=Button("NavigateRoom_50");var rect=(RectTransform)button.transform;
            var centre=RectTransformUtility.WorldToScreenPoint(null,rect.TransformPoint(rect.rect.center));
            var hits=new List<RaycastResult>();EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current){position=centre},hits);
            Assert.That(hits[0].gameObject.GetComponentInParent<Button>(),Is.SameAs(button));
            button.onClick.Invoke();yield return null;
            Assert.That(RoomSelection.Selected,Is.EqualTo(250));
            Assert.That(Vector3.Distance(_rig.FocusPoint,HotelFloorPlan.Room(250).Centre),Is.LessThan(.1f));
            // The zoom adapts to the HUD. Verify the actual interior and door stay visible.
            yield return new WaitForSecondsRealtime(.42f);
            var cam = _rig.GetComponent<Camera>();
            var top = (RectTransform)typeof(WorldManagementHud).GetField("_sceneTimeControls",Private).GetValue(_hud);
            var card = (RectTransform)typeof(WorldManagementHud).GetField("_roomCard",Private).GetValue(_hud);
            float low = card.TransformPoint(card.rect.max).y, high = top.TransformPoint(top.rect.min).y;
            Assert.That(_rig.IsRoomFramed, Is.True);
            float bottom = high, ceiling = low;
            foreach (float x in new[] {-2.5f,2.5f})
            foreach (float z in new[] {-2.5f,2.5f})
            foreach (float y in new[] {0f,2.7f})
            {
                Vector3 p = cam.WorldToScreenPoint(HotelFloorPlan.Room(250).Centre + new Vector3(x,y,z));
                Assert.That(p.x, Is.InRange(cam.pixelRect.xMin, cam.pixelRect.xMax));
                Assert.That(p.y, Is.InRange(low, high));
                bottom = Mathf.Min(bottom,p.y);
                ceiling = Mathf.Max(ceiling,p.y);
            }
            Assert.That(ceiling-bottom, Is.GreaterThan(.45f * Mathf.Min(cam.pixelWidth, high-low)));
            Assert.That(navigator.gameObject.activeSelf,Is.False);
        }

        [UnityTest]
        public IEnumerator ArrivalPlanKeepsOrdersReadOnlyAndSuspensionIntactAcrossLists()
        {
            var host = HotelSimSceneBridge.Instance;
            host.IsSuspended = false;
            Hud("SetSpeed", 0f);
            var sim = host.Sim;
            int cash = sim.Cash;
            for (int n = 209; n <= 215; n++) Assert.That(sim.TryStartJunkClearing(n, out _), Is.True);
            yield return new WaitForSecondsRealtime(.2f);
            TouchVisible("ArrivalOutlook");
            yield return null;
            Assert.That(host.IsSuspended, Is.True);
            int minute = sim.Clock.CurrentMinute;
            var opened = _hud.GetComponentsInChildren<Button>().Where(b => b.name.StartsWith("Opening")).ToArray();
            Assert.That(opened.Length, Is.EqualTo(5));
            string first = opened[0].name;
            TouchVisible("MoreOrders");
            yield return null;
            Assert.That(_hud.GetComponentsInChildren<Button>().Any(b => b.name == first), Is.False);
            TouchVisible("PreviousOrders");
            yield return null;
            TouchVisible("OutlookMap");
            yield return null;
            Assert.That(host.IsSuspended, Is.True);
            TouchVisible("BoardPlanToday");
            yield return null;
            Assert.That(sim.Clock.CurrentMinute, Is.EqualTo(minute));
            TouchVisible(first);
            yield return null;
            Assert.That(RoomSelection.Selected, Is.EqualTo(int.Parse(first.Substring(7))));
            Assert.That(host.IsSuspended, Is.False);
            Assert.That(Time.timeScale, Is.Zero);
            Assert.That(sim.Clearing.Count, Is.EqualTo(7));
            Assert.That(sim.Cash, Is.EqualTo(cash));
        }

        [UnityTest]
        public IEnumerator PlanningPauseKeepsCameraInteractiveAndResumesTheChosenSpeed()
        {
            Button("PlanningPause").onClick.Invoke();Assert.That(Time.timeScale,Is.Zero);
            var before=_rig.transform.rotation;_rig.OrbitBy(90);_rig.ZoomBy(-1);
            yield return new WaitForSecondsRealtime(.25f);
            Assert.That(Quaternion.Angle(before,_rig.transform.rotation),Is.GreaterThan(25));
            Button("PlanningPause").onClick.Invoke();Assert.That(Time.timeScale,Is.EqualTo(1));
            Button("PlanningSpeed").onClick.Invoke();Assert.That(Time.timeScale,Is.EqualTo(3));
            Button("PlanningSpeed").onClick.Invoke();Assert.That(Time.timeScale,Is.EqualTo(6));
            Button("PlanningPause").onClick.Invoke();
            Button("PlanningSpeed").onClick.Invoke();
            Assert.That(Time.timeScale,Is.Zero);
            Button("PlanningPause").onClick.Invoke();
            Assert.That(Time.timeScale,Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator ServicePrioritySurvivesCaptureWithoutChargingOrTeleportingManager()
        {
            var dispatcher=Object.FindFirstObjectByType<TaskDispatcher>();
            var room=Object.FindObjectsByType<Room2DEntity>(FindObjectsInactive.Include,FindObjectsSortMode.None).Single(x=>x.roomNumber==201);
            room.SetState(Room2DState.Dirty);
            var manager=Object.FindFirstObjectByType<ManagerController>();var position=manager.transform.position;
            int cash=HotelSimSceneBridge.Instance.Sim.Cash;
            Assert.That(dispatcher.PrioritizeRoom(room,out var message),Is.True,message);
            var save=Object.FindFirstObjectByType<SaveCoordinator>().Capture();
            Assert.That(save.world.servicePriorityRooms,Does.Contain(201));
            dispatcher.RestoreFrom(JsonUtility.FromJson<WorldState>(JsonUtility.ToJson(save.world)));
            Assert.That(dispatcher.IsPriority(201),Is.True);
            Assert.That(HotelSimSceneBridge.Instance.Sim.Cash,Is.EqualTo(cash));
            Assert.That(manager.transform.position,Is.EqualTo(position));yield return null;
        }

        [UnityTest]
        public IEnumerator OrbitingMovesTheWindowCutawayToTheNearSide()
        {
            var room=Object.FindObjectsByType<RoomSceneBinder>(FindObjectsInactive.Include,FindObjectsSortMode.None).Single(x=>x.RoomNumber==201);
            var wall=room.GetComponentsInChildren<MeshRenderer>(true).Single(x=>x.name=="Craft_Plaster_A3B3A0");
            _rig.ResetView();yield return new WaitForSecondsRealtime(.3f);Assert.That(wall.enabled,Is.True);
            _rig.OrbitBy(180);yield return new WaitForSecondsRealtime(.5f);Assert.That(wall.enabled,Is.False);
        }

        [UnityTest]
        public IEnumerator ServiceWorkSurvivesReassignmentOnlyForTheCurrentRoomAndPhase()
        {
            var dispatcher=Object.FindFirstObjectByType<TaskDispatcher>();
            var keeper=Object.FindObjectsByType<StaffAgent>(FindObjectsSortMode.None)
                .First(x=>x.Member!=null && x.Member.Role==StaffRole.Housekeeper);
            var room=Object.FindObjectsByType<Room2DEntity>(FindObjectsInactive.Include,FindObjectsSortMode.None)
                .Single(x=>x.roomNumber==203);
            keeper.AbortTask();
            room.SetState(Room2DState.Dirty);
            Assert.That(room.StartCleaning(),Is.True);
            room.RecordServiceProgress(false,.372f);
            room.RecordServiceProgress(false,.1f);
            var loop=Object.FindFirstObjectByType<Room2DPrototypeDemandLoop>();
            var state=JsonUtility.FromJson<RoomsState>(JsonUtility.ToJson(loop.CaptureOccupancy()));
            Assert.That(state.partialService.Single(x=>x.room==203).fraction,Is.EqualTo(.372f).Within(.0001f));
            room.SetState(Room2DState.Ready);
            room.SetState(Room2DState.Dirty);
            Assert.That(room.ServiceProgress,Is.Zero);
            room.RestoreServiceProgress(state);
            Assert.That(dispatcher.PendingServiceProgress(203),Is.EqualTo(.372f).Within(.0001f));
            typeof(StaffAgent).GetField("_shiftState",Private).SetValue(keeper,StaffShiftState.OnDuty);
            typeof(StaffAgent).GetField("_activityState",Private).SetValue(keeper,StaffActivityState.Idle);
            Assert.That(dispatcher.ForceAssign(keeper,room),Is.True);
            var nav=keeper.GetComponent<UnityEngine.AI.NavMeshAgent>();
            bool walking=nav && nav.enabled;
            if (walking) nav.enabled=false;
            try
            {
                typeof(StaffAgent).GetMethod("TickWalkToRoom",Private).Invoke(keeper,null);
                Assert.That(keeper.WorkProgress,Is.EqualTo(.372f).Within(.0001f));
                keeper.AbortTask();
                Assert.That(room.ServiceProgress,Is.EqualTo(.372f).Within(.0001f));
            }
            finally { if (walking) nav.enabled=true; }
            Assert.That(room.StartCleaning(),Is.True);
            Assert.That(room.FinishCleaning(),Is.True);
            room.RestoreServiceProgress(state);
            Assert.That(room.ServiceProgress,Is.Zero);
            room.RecordServiceProgress(true,.63f);
            var inspection=loop.CaptureOccupancy();
            room.ClearServiceProgress();
            room.RestoreServiceProgress(inspection);
            Assert.That(room.ServiceProgress,Is.EqualTo(.63f).Within(.001f));
            Assert.That(room.ApproveInspection(),Is.True);
            Assert.That(room.ServiceProgress,Is.Zero);
            room.SetState(Room2DState.Dirty);
            room.RestoreServiceProgress(inspection);
            Assert.That(room.ServiceProgress,Is.Zero);
            yield return null;
        }

        [UnityTest]
        public IEnumerator AWorkingEmployeeCanResumeOnSiteButNeverTwiceOrOnAnotherShift()
        {
            var bridge=HotelSimSceneBridge.Instance;
            var dispatcher=Object.FindFirstObjectByType<TaskDispatcher>();
            var staff=Object.FindObjectsByType<StaffAgent>(FindObjectsSortMode.None);
            var entity=Object.FindObjectsByType<Room2DEntity>(FindObjectsInactive.Include,FindObjectsSortMode.None)
                .Single(r=>r.roomNumber==203);
            var keeper=staff.First(a=>a.Member.Role==StaffRole.Housekeeper);
            keeper.AbortTask();
            Assert.That(bridge.TryGetStaffEntry(keeper.Member,out var entry),Is.True);
            var resume=typeof(TaskDispatcher).GetMethod("ResumeServiceWorkers",Private);
            var capture=typeof(TaskDispatcher).GetMethod("CaptureServiceWorkers",Private);
            entity.SetState(Room2DState.Dirty);
            bridge.Rooms.SetState(203,RoomSimState.Dirty);
            entity.RecordServiceProgress(false,.52f);
            var work=new RoomServiceEntry{room=203,staffId=entry.staffId,serviceDay=bridge.Clock.CurrentDay-1,
                fraction=.52f,elapsed=13.75f,delayed=true,slackState=(int)SlackFsm.State.Slacking,
                slackRemaining=1.25f,slackRecorded=true};
            var saved=new RoomsState();
            saved.partialService.Add(work);
            entry.state=StaffOperationalState.Working;
            resume.Invoke(dispatcher,new object[]{saved,bridge});
            Assert.That(dispatcher.StaffAtRoom(203),Is.Null);
            work.serviceDay=bridge.Clock.CurrentDay;
            entry.state=StaffOperationalState.OffShift;
            resume.Invoke(dispatcher,new object[]{saved,bridge});
            Assert.That(dispatcher.StaffAtRoom(203),Is.Null);
            entry.state=StaffOperationalState.Working;
            resume.Invoke(dispatcher,new object[]{saved,bridge});
            resume.Invoke(dispatcher,new object[]{saved,bridge});
            Assert.That(staff.Count(a=>a.AssignedRoomNumber==203),Is.EqualTo(1));
            Assert.That(keeper.WorkProgress,Is.EqualTo(.52f).Within(.001f));
            Assert.That(keeper.CurrentFloor,Is.EqualTo(1));
            Assert.That(bridge.Rooms.At(203).state,Is.EqualTo(RoomSimState.Cleaning));
            var snapshot=new RoomsState();
            entity.CaptureServiceProgress(snapshot);
            capture.Invoke(dispatcher,new object[]{snapshot,bridge});
            var captured=snapshot.partialService.Single();
            Assert.That(captured.staffId,Is.EqualTo(entry.staffId));
            Assert.That(keeper.HasDelayMark,Is.True);
            Assert.That(keeper.IsSlacking,Is.True);
            Assert.That(captured.slackRemaining,Is.EqualTo(1.25f));
            Assert.That(captured.elapsed,Is.EqualTo(13.75f));
            Assert.That(captured.slackRecorded,Is.True);
            keeper.AbortTask();
            Assert.That(dispatcher.StaffAtRoom(203),Is.Null);
            Assert.That(entity.ServiceProgress,Is.EqualTo(.52f).Within(.001f));
            yield return null;
        }

        [UnityTest]
        public IEnumerator OnlyStaffActuallyAtTheSavedDeskCanCoverReceptionOnReload()
        {
            var bridge=HotelSimSceneBridge.Instance;
            var spawner=Object.FindFirstObjectByType<StaffAgentSpawner>();
            var clerk=spawner.Agents.First(x=>x.Member.Role==StaffRole.Reception);
            Assert.That(bridge.TryGetStaffEntry(clerk.Member,out var entry),Is.True);
            var snapshot=new WorldState();
            var saved=new StaffPostEntry{
                staffId=entry.staffId,role=(int)StaffRole.Reception,day=bridge.Clock.CurrentDay,
                scale=(int)bridge.Sim.Scale,desk=0,x=0,y=0,z=4,yaw=180,needIn=12
            };
            snapshot.dutyPosts.Add(saved);
            var resume=typeof(StaffAgentSpawner).GetMethod("ResumePosts",Private);
            var capture=typeof(StaffAgentSpawner).GetMethod("CapturePosts",Private);
            var coverage=typeof(HotelSimSceneBridge).GetMethod("ComputeFrontDeskCoverage",Private);
            void Reload() => resume.Invoke(spawner,new object[]{snapshot,bridge});
            void OffShift()
            {
                typeof(StaffAgent).GetField("_shiftState",Private).SetValue(clerk,StaffShiftState.OffShift);
            }
            OffShift();
            entry.state=StaffOperationalState.OffShift;
            Reload();
            Assert.That(clerk.ShiftState,Is.EqualTo(StaffShiftState.OffShift));
            entry.state=StaffOperationalState.Working;
            saved.scale++;
            Reload();
            saved.scale--;
            saved.day--;
            Reload();
            Assert.That(clerk.ShiftState,Is.EqualTo(StaffShiftState.OffShift));
            saved.day++;
            saved.x=float.NaN;
            Reload();
            Assert.That(clerk.ShiftState,Is.EqualTo(StaffShiftState.OffShift));
            saved.x=0;
            Reload();
            coverage.Invoke(bridge,null);
            Assert.That(clerk.ProvidesFrontDeskCoverage,Is.True);
            var roundTrip=new WorldState();
            capture.Invoke(spawner,new object[]{roundTrip,bridge});
            var post=roundTrip.dutyPosts.Single(x=>x.staffId==entry.staffId);
            Assert.That(post.z,Is.EqualTo(4f).Within(.35f));
            Assert.That(post.needIn,Is.EqualTo(12f).Within(.1f));
            Assert.That(post.desk,Is.EqualTo(0));
            OffShift();
            saved.z=0;
            Reload();
            coverage.Invoke(bridge,null);
            Assert.That(clerk.ProvidesFrontDeskCoverage,Is.False);
            yield return null;
        }

        [UnityTest]
        public IEnumerator MidShiftVisitsRecheckTheRoomAndBreaksKeepOnlyRemainingTime()
        {
            var bridge=HotelSimSceneBridge.Instance;
            var spawner=Object.FindFirstObjectByType<StaffAgentSpawner>();
            var dispatcher=Object.FindFirstObjectByType<TaskDispatcher>();
            var room=Object.FindObjectsByType<Room2DEntity>(FindObjectsInactive.Include,FindObjectsSortMode.None)
                .Single(r=>r.roomNumber==203);
            var inspector=spawner.Agents.First(x=>x.Member.Role==StaffRole.Inspector);
            var keeper=spawner.Agents.First(x=>x.Member.Role==StaffRole.Housekeeper);
            var state=new WorldState();
            StaffPostEntry Save(StaffAgent agent,StaffPostRoutine mode)
            {
                agent.AbortTask();
                typeof(StaffAgent).GetField("_shiftState",Private).SetValue(agent,StaffShiftState.OffShift);
                Assert.That(bridge.TryGetStaffEntry(agent.Member,out var entry),Is.True);
                entry.state=StaffOperationalState.Working;
                var post=new StaffPostEntry{
                    staffId=entry.staffId,role=(int)agent.Member.Role,day=bridge.Clock.CurrentDay,
                    scale=(int)bridge.Sim.Scale,x=0,y=0,z=0,yaw=180,routine=mode,remaining=2.5f
                };
                state.dutyPosts.Add(post);
                return post;
            }
            var visit=Save(inspector,StaffPostRoutine.RoomVisit);
            visit.task=(int)StaffTaskKind.Inspect;
            visit.room=203;
            Save(keeper,StaffPostRoutine.Break);
            room.SetState(Room2DState.AwaitingInspection);
            bridge.Rooms.SetState(203,RoomSimState.AwaitingInspection);
            var resume=typeof(StaffAgentSpawner).GetMethod("ResumePosts",Private);
            var capture=typeof(StaffAgentSpawner).GetMethod("CapturePosts",Private);
            resume.Invoke(spawner,new object[]{state,bridge});
            Assert.That(keeper.ActivityState,Is.EqualTo(StaffActivityState.BreakRoom));
            Assert.That(dispatcher.StaffAtRoom(203),Is.SameAs(inspector));
            Assert.That(inspector.WorkProgress,Is.Zero);
            var again=new WorldState();
            capture.Invoke(spawner,new object[]{again,bridge});
            Assert.That(again.dutyPosts.Single(x=>x.routine==StaffPostRoutine.RoomVisit).room,Is.EqualTo(203));
            Assert.That(again.dutyPosts.Single(x=>x.routine==StaffPostRoutine.Break).remaining,Is.EqualTo(2.5f).Within(.01f));
            inspector.AbortTask();
            typeof(StaffAgent).GetField("_shiftState",Private).SetValue(inspector,StaffShiftState.OffShift);
            room.SetState(Room2DState.Ready);
            bridge.Rooms.SetState(203,RoomSimState.Ready);
            resume.Invoke(spawner,new object[]{state,bridge});
            Assert.That(dispatcher.StaffAtRoom(203),Is.Null);
            Assert.That(room.currentState,Is.EqualTo(Room2DState.Ready));
            yield return null;
        }

        [UnityTest]
        public IEnumerator LegacyOrInvalidWorkCannotCompleteAShift()
        {
            var room=Object.FindObjectsByType<Room2DEntity>(FindObjectsInactive.Include,FindObjectsSortMode.None)
                .Single(x=>x.roomNumber==202);
            room.SetState(Room2DState.Dirty);
            room.RecordServiceProgress(false,.78f);
            room.RestoreServiceProgress(JsonUtility.FromJson<RoomsState>("{}"));
            Assert.That(room.ServiceProgress,Is.Zero);
            var state=new RoomsState();
            state.partialService.Add(null);
            foreach (float fraction in new[]{-1f,float.NaN,1,2,float.PositiveInfinity})
                state.partialService.Add(new RoomServiceEntry{room=202,fraction=fraction});
            state.partialService.Add(new RoomServiceEntry{room=203,fraction=.9f});
            state.partialService.Add(new RoomServiceEntry{room=202,fraction=.8f,inspection=true});
            room.RestoreServiceProgress(state);
            Assert.That(room.ServiceProgress,Is.Zero);
            Assert.That(room.currentState,Is.EqualTo(Room2DState.Dirty));
            room.RecordServiceProgress(false,.61f);
            room.SetState(Room2DState.Blocked);
            room.SetState(Room2DState.Dirty);
            Assert.That(room.ServiceProgress,Is.Zero);
            yield return null;
        }

        [UnityTest]
        public IEnumerator PriorityWaitsForCurrentWorkThenTakesTheNextWorker()
        {
            var dispatcher=Object.FindFirstObjectByType<TaskDispatcher>();
            dispatcher.RestoreFrom(new WorldState());
            var agent=Object.FindObjectsByType<StaffAgent>(FindObjectsSortMode.None).First(x=>x.Member!=null&&x.Member.Role==StaffRole.Housekeeper);
            agent.AbortTask();
            typeof(StaffAgent).GetField("_shiftState",Private).SetValue(agent,StaffShiftState.OnDuty);
            typeof(StaffAgent).GetField("_activityState",Private).SetValue(agent,StaffActivityState.Idle);
            var rooms=Object.FindObjectsByType<Room2DEntity>(FindObjectsInactive.Include,FindObjectsSortMode.None);
            var first=rooms.Single(x=>x.roomNumber==201);var priority=rooms.Single(x=>x.roomNumber==203);
            first.SetState(Room2DState.Dirty);priority.SetState(Room2DState.Dirty);
            Assert.That(dispatcher.ForceAssign(agent,first),Is.True);
            Assert.That(dispatcher.PrioritizeRoom(priority,out _),Is.True);
            Assert.That(agent.AssignedRoomNumber,Is.EqualTo(201),"A priority order must not discard work already in progress.");
            agent.AbortTask();
            typeof(StaffAgent).GetField("_shiftState",Private).SetValue(agent,StaffShiftState.OnDuty);
            typeof(StaffAgent).GetField("_activityState",Private).SetValue(agent,StaffActivityState.Idle);
            typeof(TaskDispatcher).GetMethod("Dispatch",Private).Invoke(dispatcher,null);
            Assert.That(agent.AssignedRoomNumber,Is.EqualTo(203));yield return null;
        }

        [UnityTest]
        public IEnumerator ForecastIncludesEarlierRoomsWithoutAssigningCrewOrRollingProgress()
        {
            var sim = HotelSimSceneBridge.Instance.Sim;
            var dispatcher = Object.FindFirstObjectByType<TaskDispatcher>();
            dispatcher.RestoreFrom(new WorldState());
            var agents = Object.FindObjectsByType<StaffAgent>(FindObjectsSortMode.None);
            foreach (var agent in agents)
            {
                if (agent.Member == null) continue;
                agent.AbortTask();
                typeof(StaffAgent).GetField("_shiftState", Private).SetValue(agent, StaffShiftState.OnDuty);
            }
            var rooms = Object.FindObjectsByType<Room2DEntity>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (int id in new[] {201, 202, 203})
                rooms.Single(x => x.roomNumber == id).SetState(Room2DState.Dirty);
            sim.ClearRuinsFirst = false;
            Assert.That(sim.TryStartJunkClearing(209, out _), Is.True);
            Assert.That(dispatcher.TryForecastReady(209, out var normal, out var late), Is.True);
            Assert.That(normal, Is.GreaterThan(sim.Clock.CurrentMinute));
            Assert.That(late, Is.GreaterThan(normal));
            dispatcher.RestoreFrom(new WorldState { servicePriorityRooms = new List<int> { 209 } });
            Assert.That(dispatcher.TryForecastReady(209, out var urgent, out var until), Is.True);
            Assert.That(urgent, Is.LessThan(normal));
            Assert.That(until, Is.LessThan(late));
            Assert.That(dispatcher.StaffAtRoom(209), Is.Null);
            Assert.That(sim.Clearing.WorkDoneOn(209), Is.Zero);
            Assert.That(dispatcher.TryForecastReady(999, out _, out _), Is.False);
            Assert.That(dispatcher.TryForecastReady(210, out _, out _), Is.False);
            foreach (var agent in agents.Where(x => x.Member?.Role == StaffRole.Inspector))
                typeof(StaffAgent).GetField("_shiftState", Private).SetValue(agent, StaffShiftState.OffShift);
            Assert.That(dispatcher.TryForecastReady(209, out _, out _), Is.False, "Do not promise a room when no inspector can serve.");
            yield return null;
        }

        [UnityTest]
        public IEnumerator FreeReopeningOrderStaysOnTheRoomThroughCleaningAndInspection()
        {
            var sim = HotelSimSceneBridge.Instance.Sim;
            var dispatcher = Object.FindFirstObjectByType<TaskDispatcher>();
            var room = Object.FindObjectsByType<Room2DEntity>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Single(x => x.roomNumber == 209);
            var cash = sim.Cash;
            var supplies = sim.Materials.Stock;
            Assert.That(sim.TryStartJunkClearing(209, out var message), Is.True, message);
            Hud("SetSpeed", 0f);
            Hud("ShowRoomPlans", 209, false);
            yield return null;
            Hud("ChangeOrderPriority", 209, false);
            Assert.That(dispatcher.IsPriority(209), Is.True);
            var save = Object.FindFirstObjectByType<SaveCoordinator>().Capture();
            Assert.That(save.world.servicePriorityRooms, Does.Contain(209));
            Hud("ChangeOrderPriority", 209, true);
            Assert.That(dispatcher.IsPriority(209), Is.False);
            dispatcher.RestoreFrom(JsonUtility.FromJson<WorldState>(JsonUtility.ToJson(save.world)));
            var next = typeof(TaskDispatcher).GetMethod("NextPriorityTask", Private);
            StaffTask? For(StaffRole role) => (StaffTask?)next.Invoke(dispatcher, new object[] { role });
            var worker = dispatcher.StaffAtRoom(209);
            worker?.AbortTask();
            Assert.That(For(StaffRole.Housekeeper)?.Kind, Is.EqualTo(StaffTaskKind.ClearJunk));
            for (int i = 0; i < JunkClearingModel.VisitsForOneRoom; i++)
                sim.ApplyJunkClearingVisit(209, JunkClearingModel.WorkUnitsPerVisit);
            Assert.That(For(StaffRole.Housekeeper), Is.Null, "Do not drop priority during the scene handoff.");
            Assert.That(dispatcher.IsPriority(209), Is.True);
            HotelSimSceneBridge.Instance.FinishClearingInScene(room);
            Assert.That(room.currentState, Is.EqualTo(Room2DState.Dirty), "Re-dispatch must not skip the same room.");
            Assert.That(For(StaffRole.Housekeeper)?.Kind, Is.EqualTo(StaffTaskKind.Clean));
            foreach (var state in new[] { RoomSimState.Dirty, RoomSimState.Cleaning, RoomSimState.AwaitingInspection, RoomSimState.Ready })
            {
                sim.Rooms.SetState(209, state);
                room.SetState(RoomStateMapping.ToLegacy(state));
                Hud("RefreshDrawerIfChanged");
                yield return null;
                Assert.That(_hud.GetComponentsInChildren<TMP_Text>().Count(t => t.name == "DispatchStatus"), Is.EqualTo(1));
                if (state == RoomSimState.AwaitingInspection)
                    Assert.That(For(StaffRole.Inspector)?.Kind, Is.EqualTo(StaffTaskKind.Inspect));
            }
            Assert.That(For(StaffRole.Inspector), Is.Null);
            Assert.That(dispatcher.IsPriority(209), Is.False);
            Assert.That(sim.Cash, Is.EqualTo(cash));
            Assert.That(sim.Materials.Stock, Is.EqualTo(supplies));
            Assert.That(Time.timeScale, Is.Zero);
        }

        [UnityTest]
        public IEnumerator RemoteStaffInspectionDoesNotCommandACrossFloorWalk()
        {
            var manager=Object.FindFirstObjectByType<ManagerController>();
            Assert.That(manager.TryRestorePosition(new Vector3(0,4.05f,0)),Is.True);
            var before=manager.transform.position;_rig.ViewFloor(0);
            var staff=Object.FindObjectsByType<StaffAgent>(FindObjectsSortMode.None).First(x=>x.Member!=null&&x.Member.Role==StaffRole.Reception);
            var interaction=Object.FindFirstObjectByType<ManagerInteraction>();interaction.InspectStaffRemotely(staff);
            yield return null;
            Assert.That(interaction.ActiveHudAgent,Is.SameAs(staff));
            Assert.That(manager.IsMoving,Is.False);Assert.That(manager.transform.position,Is.EqualTo(before));
            Assert.That(_rig.ViewedFloor,Is.Zero);
        }

        [UnityTest]
        public IEnumerator RightMouseDragOrbitsWithoutGeneratingARoomTap()
        {
            // Pump the router alongside the synthetic events; Editor updates otherwise swap the input state buffers between coroutine steps.
            _manuallyPumpedInput=Object.FindFirstObjectByType<WorldInputController>();_manuallyPumpedInput.enabled=false;
            InputSystem.settings.updateMode=InputSettings.UpdateMode.ProcessEventsManually;
            var mouse=InputSystem.AddDevice<Mouse>();_devices.Add(mouse);
            var centre=new Vector2(Screen.width*.5f,Screen.height*.5f);float yaw=_rig.Yaw;
            InputSystem.QueueStateEvent(mouse,new MouseState{position=centre}.WithButton(MouseButton.Right));PumpCameraInput();yield return null;
            InputSystem.QueueStateEvent(mouse,new MouseState{position=centre+new Vector2(100,0)}.WithButton(MouseButton.Right));PumpCameraInput();yield return null;
            InputSystem.QueueStateEvent(mouse,new MouseState{position=centre+new Vector2(100,0)});PumpCameraInput();yield return null;
            _manuallyPumpedInput.enabled=true;yield return null;
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(yaw,_rig.Yaw)),Is.GreaterThan(10),_inputTrace);
            Assert.That(RoomSelection.Selected,Is.Zero);
        }

        [UnityTest]
        public IEnumerator TwoFingerPinchZoomsWithoutLeakingATapAfterRelease()
        {
            _manuallyPumpedInput=Object.FindFirstObjectByType<WorldInputController>();_manuallyPumpedInput.enabled=false;
            InputSystem.settings.updateMode=InputSettings.UpdateMode.ProcessEventsManually;
            var touch=InputSystem.AddDevice<Touchscreen>();_devices.Add(touch);
            var centre=new Vector2(Screen.width*.5f,Screen.height*.5f);float zoom=_rig.Zoom;
            InputSystem.QueueStateEvent(touch,new TouchState{touchId=1,phase=TouchPhase.Began,position=centre-Vector2.right*45});
            InputSystem.QueueStateEvent(touch,new TouchState{touchId=2,phase=TouchPhase.Began,position=centre+Vector2.right*45});PumpCameraInput();yield return null;
            InputSystem.QueueStateEvent(touch,new TouchState{touchId=1,phase=TouchPhase.Moved,position=centre-Vector2.right*90});
            InputSystem.QueueStateEvent(touch,new TouchState{touchId=2,phase=TouchPhase.Moved,position=centre+Vector2.right*90});PumpCameraInput();yield return null;
            InputSystem.QueueStateEvent(touch,new TouchState{touchId=1,phase=TouchPhase.Ended,position=centre-Vector2.right*90});
            InputSystem.QueueStateEvent(touch,new TouchState{touchId=2,phase=TouchPhase.Ended,position=centre+Vector2.right*90});PumpCameraInput();yield return null;yield return null;
            _manuallyPumpedInput.enabled=true;yield return null;
            Assert.That(_rig.Zoom,Is.LessThan(zoom),_inputTrace);Assert.That(RoomSelection.Selected,Is.Zero);
        }
    }
}
