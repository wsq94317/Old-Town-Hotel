using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace OldTownHotel.Tests.PlayMode
{
    public sealed class RoomStudioPlayTest
    {
        private const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        private WorldManagementHud _hud;
        private HotelSim Sim=>HotelSimSceneBridge.Instance.Sim;
        private object Call(string method,params object[] args)=>typeof(WorldManagementHud).GetMethod(method,Private).Invoke(_hud,args);
        private T Field<T>(string field)=>(T)typeof(WorldManagementHud).GetField(field,Private).GetValue(_hud);
        private Button Button(string name)=>_hud.GetComponentsInChildren<Button>().Single(x=>x.name==name);
        private RoomDesignDraft Draft=>Field<RoomDesignDraft>("_studioDraft");
        [UnitySetUp]public IEnumerator Load()
        {
            Time.timeScale=1;SceneManager.LoadScene("Assets/Game/Scenes/Hotel_Manager_25D.unity");yield return null;yield return null;
            typeof(SaveCoordinator).GetField("autoSaveOnDayEnd",Private).SetValue(Object.FindFirstObjectByType<SaveCoordinator>(),false);
            _hud=Object.FindFirstObjectByType<WorldManagementHud>();typeof(WorldManagementHud).GetField("_sessionInitialized",Private).SetValue(_hud,true);Call("CloseSessionMenu");
            HotelSimSceneBridge.Instance.IsSuspended=true;Call("SetSpeed",3f);Sim.RecordCashCredit(10000);
        }
        [UnityTearDown]public IEnumerator Cleanup(){if(WorldManagementHud.RoomStudioOpen)Call("EndRoomStudio",false);Time.timeScale=1;yield return null;}
        [UnityTest]public IEnumerator StudioPausesSimulationAndCancellationRestoresSpeedAndLighting()
        {
            var lights=Object.FindObjectsByType<Light>(FindObjectsInactive.Include,FindObjectsSortMode.None).Where(l=>l.type==LightType.Directional).ToArray();var masks=lights.Select(l=>l.cullingMask).ToArray();int cash=Sim.Cash;
            WorldManagementHud.OpenRoomStudio(201);yield return null;Assert.That(Time.timeScale,Is.Zero);Assert.That(WorldManagementHud.SceneCameraInputBlocked,Is.True);
            Call("StudioStyleStarter",0);yield return null;Assert.That(Sim.Cash,Is.EqualTo(cash));Assert.That(Sim.RoomDesigns.For(201),Is.Null);
            Button("StudioClose").onClick.Invoke();yield return null;Assert.That(Button("StudioDiscard").gameObject.activeInHierarchy,Is.True);Button("StudioDiscard").onClick.Invoke();yield return null;
            Assert.That(WorldManagementHud.RoomStudioOpen,Is.False);Assert.That(Time.timeScale,Is.EqualTo(3));Assert.That(Sim.Cash,Is.EqualTo(cash));
            for(int i=0;i<lights.Length;i++)Assert.That(lights[i].cullingMask,Is.EqualTo(masks[i]));Assert.That(GameObject.Find("RoomDesignPreviewStage"),Is.Null);
        }
        [UnityTest]
        public IEnumerator ThemeComparisonDoesNotBuyEarlierPreviewsOrDropManualEdits()
        {
            const int room = 201;
            Sim.Rooms.SetState(room,RoomSimState.Ready);
            int cash = Sim.Cash;
            WorldManagementHud.OpenRoomStudio(room);
            yield return null;
            yield return null;
            foreach(int index in new[]{1,2,0,2,0})
            {
                var theme = Button("StudioPreset_"+index);
                HotelHudPointer.Tap(_hud,theme);
                // The active meshes and checkout price change in the same input callback.
                var root = Field<RoomStudioPreview>("_studioPreview").Root;
                string[] active = root.Cast<Transform>().Where(t=>t.gameObject.activeSelf && t.name.StartsWith("Decor_"))
                    .Select(t=>t.name).ToArray();
                CollectionAssert.AreEquivalent(Draft.plan.pieces.Where(p=>p.IsDecoration)
                    .Select(p=>"Decor_"+p.kindId+"_"+p.localId).ToArray(), active);
                yield return null;
                yield return null;
                var quote = Sim.QuoteRoomDesign(Draft);
                Assert.That(quote.valid, Is.True,quote.reason);
                Assert.That(RoomDesignLedger.Score(Draft.plan), Is.GreaterThanOrEqualTo(8));
                Assert.That(Draft.plan.pieces.Count(p=>p.IsDecoration), Is.EqualTo(2));
                Assert.That(Sim.Cash, Is.EqualTo(cash));
                Assert.That(Sim.RoomDesigns.For(room), Is.Null);
            }
            Assert.That(Sim.QuoteRoomDesign(Draft).NetCost, Is.EqualTo(315));
            HotelHudPointer.Tap(_hud,Button("StudioUndo"));
            yield return null;
            Assert.That(Sim.QuoteRoomDesign(Draft).NetCost, Is.EqualTo(605));
            HotelHudPointer.Tap(_hud,Button("StudioRedo"));
            yield return null;
            Assert.That(Sim.QuoteRoomDesign(Draft).NetCost, Is.EqualTo(315));
            Call("StudioAddDecor",RoomDecorCatalog.Clock);
            yield return null;
            Call("StudioStyleStarter",2);
            Assert.That(Draft.plan.pieces.Exists(p=>p.kindId == RoomDecorCatalog.Clock), Is.True);
            Assert.That(Sim.Cash, Is.EqualTo(cash));
        }

        [UnityTest]public IEnumerator CatalogueButtonsAreTouchableAndUndoRedoKeepOneTransactionPerEdit()
        {
            WorldManagementHud.OpenRoomStudio(201);yield return null;Button("StudioPage_1").onClick.Invoke();yield return null;Button("StudioTab_1").onClick.Invoke();yield return null;
            var button=Button("Decor_1005");var rect=(RectTransform)button.transform;var hits=new System.Collections.Generic.List<RaycastResult>();EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current){position=RectTransformUtility.WorldToScreenPoint(null,rect.TransformPoint(rect.rect.center))},hits);
            // First row is visible on portrait and wide screens; scroll to the art before checking its hit target.
            var fern=Button("Decor_1001");rect=(RectTransform)fern.transform;hits.Clear();EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current){position=RectTransformUtility.WorldToScreenPoint(null,rect.TransformPoint(rect.rect.center))},hits);Assert.That(hits[0].gameObject.GetComponentInParent<Button>(),Is.SameAs(fern));
            fern.onClick.Invoke();yield return null;Assert.That(Draft.plan.pieces.Count(x=>x.IsDecoration),Is.EqualTo(1));Button("StudioUndo").onClick.Invoke();Assert.That(Draft.plan.pieces.Any(x=>x.IsDecoration),Is.False);Button("StudioRedo").onClick.Invoke();Assert.That(Draft.plan.pieces.Count(x=>x.IsDecoration),Is.EqualTo(1));Assert.That(Sim.RoomDesigns.For(201),Is.Null);
        }
        [UnityTest]public IEnumerator PointerDragMovesActualFurnitureAndUndoRestoresItsPose([Values(201,207)] int number)
        {
            Sim.Rooms.SetState(number,RoomSimState.Ready);
            if (Sim.Furniture.InRoom(number).Count==0) { Sim.Furniture.Place(number,1); Sim.Furniture.Place(number,10); }
            var room=Object.FindObjectsByType<RoomSceneBinder>(FindObjectsInactive.Include,FindObjectsSortMode.None)
                .Single(b=>b.RoomNumber==number).transform;
            float sign=HotelFloorPlan.LocalDoorSide(room)>0 ? -1 : 1;
            WorldManagementHud.OpenRoomStudio(number);yield return null;yield return null;var preview=Field<RoomStudioPreview>("_studioPreview");var viewport=Field<RectTransform>("_studioViewport");var piece=Draft.plan.pieces.First(p=>p.kindId==1);float before=piece.z;
            System.Func<Vector3,Vector2> screen=point=>{var uv=preview.Camera.WorldToViewportPoint(preview.Root.position+point);return RectTransformUtility.WorldToScreenPoint(null,viewport.TransformPoint(new Vector3(viewport.rect.xMin+uv.x*viewport.rect.width,viewport.rect.yMin+uv.y*viewport.rect.height)));};
            var pointer=viewport.GetComponent<RoomStudioPointer>();var data=new PointerEventData(EventSystem.current){position=screen(new Vector3(piece.x,.5f,piece.z*sign)),button=PointerEventData.InputButton.Left};pointer.OnPointerDown(data);Assert.That(Field<int>("_studioSelected"),Is.EqualTo(piece.localId));
            data.position=screen(new Vector3(piece.x,.5f,(piece.z-.5f)*sign));pointer.OnDrag(data);pointer.OnPointerUp(data);yield return null;
            Assert.That(Draft.plan.pieces.First(p=>p.kindId==1).z,Is.LessThan(before-.2f));Button("StudioUndo").onClick.Invoke();Assert.That(Draft.plan.pieces.First(p=>p.kindId==1).z,Is.EqualTo(before));
        }
        [UnityTest]
        public IEnumerator WindowAvoidsTheBathroomAndWallArtTurnsAwayWithItsWall()
        {
            WorldManagementHud.OpenRoomStudio(201);
            yield return null;
            Call("StudioStyleStarter",2);
            yield return null;
            var preview = Field<RoomStudioPreview>("_studioPreview");
            var shell = preview.Root.GetComponentsInChildren<RoomDesignCutaway>().Single().transform;
            var window = shell.Find("WindowWallFinish/BedroomWindow");
            Assert.That(window.localPosition.x,Is.LessThan(-.7f));
            Assert.That(shell.Find("FloorFinish/Marquetry").GetComponent<MeshFilter>().sharedMesh.vertexCount,Is.GreaterThan(36));
            var hangings = preview.Root.GetComponentsInChildren<RoomWallDecoration>();
            Assert.That(hangings.Length,Is.EqualTo(2));
            foreach (int yaw in new[]{90,270,90})
            {
                preview.Yaw=yaw;
                yield return null;
                yield return null;
                foreach (var hanging in hangings)
                    foreach (var part in hanging.GetComponentsInChildren<Renderer>())
                        Assert.That(part.forceRenderingOff, Is.EqualTo(yaw==270));
            }
        }

        [UnityTest]public IEnumerator ApplyingDesignCreatesMirroredRealModelsAndKeepsTheDoorWalkable()
        {
            foreach(int room in new[]{201,202,249,250}){
                Sim.Rooms.SetState(room,RoomSimState.Ready);
                if(Sim.Furniture.InRoom(room).Count==0){Sim.Furniture.Place(room,1);Sim.Furniture.Place(room,10);}
                WorldManagementHud.OpenRoomStudio(room);yield return null;Call("StudioStyleStarter",0);var bed=Draft.plan.pieces.First(p=>!p.IsDecoration&&FurnitureCatalog.Get(p.kindId).slot==FurnitureSlot.Bed);bed.z=.75f;Call("RefreshRoomStudio");Assert.That(Button("StudioApply").interactable,Is.True,Sim.QuoteRoomDesign(Draft).reason);Button("StudioApply").onClick.Invoke();yield return new WaitForSecondsRealtime(.35f);
                Assert.That(WorldManagementHud.RoomStudioOpen,Is.False);var binder=Object.FindObjectsByType<RoomSceneBinder>(FindObjectsInactive.Include,FindObjectsSortMode.None).Single(r=>r.RoomNumber==room);var plan=Sim.RoomDesigns.For(room);var model=binder.transform.Find("Furniture").Cast<Transform>().First(t=>t.name.EndsWith("_"+bed.instanceId));var expected=HotelRoomDesignArt.LocalPosition(bed,HotelFloorPlan.LocalDoorSide(binder.transform)>0);
                Assert.That(Vector3.Distance(model.localPosition,expected),Is.LessThan(.01f));Assert.That(binder.transform.Find("CustomDecorations").childCount,Is.EqualTo(2));Assert.That(binder.transform.Find("DesignedInterior"),Is.Not.Null);Assert.That(binder.transform.Find("RevivalArchitecture").gameObject.activeSelf,Is.False);
                Assert.That(NavMesh.SamplePosition(binder.transform.position,out var centre,.25f,NavMesh.AllAreas),Is.True,"Room centre must remain walkable");var pose=HotelFloorPlan.Room(room);Assert.That(NavMesh.SamplePosition(pose.Door-pose.Outward*.6f,out var door,.5f,NavMesh.AllAreas),Is.True);var path=new NavMeshPath();Assert.That(NavMesh.CalculatePath(door.position,centre.position,NavMesh.AllAreas,path),Is.True);Assert.That(path.status,Is.EqualTo(NavMeshPathStatus.PathComplete));
            }
        }
        [UnityTest]public IEnumerator SavedBlueprintCopiesAPreviewWithoutChargingOrBorrowingAnotherRoomsFurniture()
        {
            WorldManagementHud.OpenRoomStudio(201);yield return null;Call("StudioStyleStarter",2);Button("StudioPage_5").onClick.Invoke();yield return null;int cash=Sim.Cash;Button("StudioSavePlan_0").onClick.Invoke();yield return null;Assert.That(Sim.RoomDesigns.Blueprints.Count,Is.EqualTo(1));Call("EndRoomStudio",false);
            WorldManagementHud.OpenRoomStudio(202);yield return null;Button("StudioPage_5").onClick.Invoke();yield return null;Button("StudioLoadPlan_0").onClick.Invoke();yield return null;Assert.That(Draft.plan.wallStyle,Is.EqualTo(5));Assert.That(Sim.QuoteRoomDesign(Draft).valid,Is.True);Assert.That(Sim.Cash,Is.EqualTo(cash));Assert.That(Draft.plan.pieces.Where(p=>!p.IsDecoration).All(p=>p.instanceId==0||Sim.Furniture.All.Any(f=>f.instanceId==p.instanceId&&(f.roomNumber==0||f.roomNumber==202))),Is.True);
        }
        [UnityTest] public IEnumerator HeldPreviewRestoresPriceAlternativesAndUndoWithoutStartingTheClock()
        {
            const int room = 201;
            int cash = Sim.Cash;
            Call("SetSpeed",0f);
            Sim.Rooms.SetState(room,RoomSimState.Cleaning);
            WorldManagementHud.OpenRoomStudio(room);
            yield return null;
            yield return null;
            HotelHudPointer.Tap(_hud,Button("StudioPreset_0"));
            yield return null;
            Assert.That(Field<Button>("_studioApply").interactable,Is.False);
            Assert.That(Field<TMPro.TextMeshProUGUI>("_studioStatus").text,
                Does.Contain(GameText.UseChinese ? "继续" : "Play"));
            HotelHudPointer.Tap(_hud,Button("StudioHold"));
            yield return null;
            Assert.That(WorldManagementHud.RoomStudioOpen,Is.False);
            Assert.That(Time.timeScale,Is.Zero);
            Assert.That(Sim.Cash,Is.EqualTo(cash));
            Assert.That(Sim.RoomDesigns.For(room),Is.Null);
            Assert.That(Sim.HasRoomPreview(room),Is.True);
            Assert.That(Sim.RoomDesigns.Blueprints.Count,Is.Zero);
            Assert.That(RoomSelection.Selected,Is.EqualTo(room));
            Assert.That(Field<TMPro.TextMeshProUGUI>("_roomSecondaryLabel").text,
                Is.EqualTo(GameText.UseChinese ? "继续试装" : "Resume preview"));
            Sim.Rooms.SetState(room,RoomSimState.Ready);
            // Let the HUD replace the live service card with the ready-room actions.
            yield return new WaitForSecondsRealtime(.5f);
            Canvas.ForceUpdateCanvases();
            HotelHudPointer.Tap(_hud,Button("Secondary"));
            yield return null;
            yield return null;
            Assert.That(Sim.QuoteRoomDesign(Draft).NetCost,Is.EqualTo(315));
            Assert.That(Button("StudioApply").interactable,Is.True);
            HotelHudPointer.Tap(_hud,Button("StudioPreset_2"));
            yield return null;
            Assert.That(Draft.plan.pieces.Count(p=>p.IsDecoration),Is.EqualTo(2));
            Assert.That(Sim.QuoteRoomDesign(Draft).NetCost,Is.EqualTo(605));
            HotelHudPointer.Tap(_hud,Button("StudioUndo"));
            yield return null;
            Assert.That(Sim.QuoteRoomDesign(Draft).NetCost,Is.EqualTo(315));
            HotelHudPointer.Tap(_hud,Button("StudioUndo"));
            yield return null;
            Assert.That(Sim.QuoteRoomDesign(Draft).NetCost,Is.Zero);
            HotelHudPointer.Tap(_hud,Button("StudioRedo"));
            yield return null;
            HotelHudPointer.Tap(_hud,Button("StudioApply"));
            yield return null;
            Assert.That(Sim.Cash,Is.EqualTo(cash-315));
            Assert.That(Sim.HasRoomPreview(room),Is.False);
            Assert.That(Sim.RoomDesignScore(room),Is.GreaterThanOrEqualTo(8));
        }

        [UnityTest] public IEnumerator ClosingCanKeepOrDiscardAPreviewWithoutReplacingAnyBlueprint()
        {
            const int room=201;
            int cash=Sim.Cash;
            Sim.Rooms.SetState(room,RoomSimState.Occupied);
            WorldManagementHud.OpenRoomStudio(room);
            yield return null;
            yield return null;
            HotelHudPointer.Tap(_hud,Button("StudioPreset_2"));
            yield return null;
            HotelHudPointer.Tap(_hud,Button("StudioClose"));
            yield return null;
            HotelHudPointer.Tap(_hud,Button("StudioKeepPreview"));
            yield return null;
            Assert.That(Sim.HasRoomPreview(room),Is.True);
            Assert.That(Time.timeScale,Is.EqualTo(3));
            WorldManagementHud.OpenRoomStudio(room);
            yield return null;
            Assert.That(Sim.QuoteRoomDesign(Draft).NetCost,Is.EqualTo(605));
            Assert.That(Button("StudioApply").interactable,Is.False);
            HotelHudPointer.Tap(_hud,Button("StudioClose"));
            yield return null;
            HotelHudPointer.Tap(_hud,Button("StudioDiscard"));
            yield return null;
            Assert.That(Sim.HasRoomPreview(room),Is.False);
            Assert.That(Sim.Cash,Is.EqualTo(cash));
            Assert.That(Sim.RoomDesigns.Blueprints.Count,Is.Zero);
            Assert.That(Sim.Rooms.At(room).state,Is.EqualTo(RoomSimState.Occupied));
        }

        [UnityTest]public IEnumerator OccupiedRoomCanPreviewButCheckoutIsDisabled()
        {Sim.Rooms.SetState(201,RoomSimState.Occupied);WorldManagementHud.OpenRoomStudio(201);yield return null;Call("StudioStyleStarter",0);yield return null;Assert.That(Sim.QuoteRoomDesign(Draft).valid,Is.True);Assert.That(Button("StudioApply").interactable,Is.False);}
        [UnityTest] public IEnumerator StudioFacesEachWindowAndProjectsBackToTheSameFloorPlan()
        {
            var binders=Object.FindObjectsByType<RoomSceneBinder>(FindObjectsInactive.Include,FindObjectsSortMode.None);
            bool sawForward=false,sawReverse=false;
            foreach (int n in new[]{201,205,207,208,249,250,307})
            {
                Sim.Rooms.SetState(n,RoomSimState.Ready);
                if (Sim.Furniture.InRoom(n).Count==0) { Sim.Furniture.Place(n,1); Sim.Furniture.Place(n,10); }
                var room=binders.Single(b=>b.RoomNumber==n).transform;
                bool reverse=HotelFloorPlan.LocalDoorSide(room)>0;
                sawForward|=!reverse;
                sawReverse|=reverse;
                WorldManagementHud.OpenRoomStudio(n);
                yield return null;
                Call("StudioStyleStarter",0);
                yield return null;
                var preview=Field<RoomStudioPreview>("_studioPreview");
                var window=preview.Root.GetComponentsInChildren<Transform>().Single(t=>t.name=="BedroomWindow");
                float yaw=HotelCameraFraming.RoomYaw(n)-room.eulerAngles.y;
                Assert.That(Mathf.Abs(Mathf.DeltaAngle(yaw,preview.Yaw)),Is.EqualTo(35f).Within(.1f),n.ToString());
                Assert.That(Mathf.Sign(window.localPosition.z),Is.EqualTo(reverse ? -1f : 1f));
                var fern=Draft.plan.pieces.Single(p=>p.kindId==RoomDecorCatalog.Fern);
                var model=preview.Root.Find("Decor_"+fern.kindId+"_"+fern.localId);
                var installed=HotelRoomDesignArt.LocalPosition(fern,reverse);
                Assert.That(model.localPosition,Is.EqualTo(installed));
                preview.Yaw=yaw;
                preview.UpdateCamera();
                var uv=preview.Camera.WorldToViewportPoint(preview.Root.position+installed);
                Assert.That(preview.Project(uv,out var point), Is.True);
                Assert.That(point.x,Is.EqualTo(fern.x).Within(.005f));
                Assert.That(point.y,Is.EqualTo(fern.z).Within(.005f));
                Assert.That(Mathf.Sign(uv.x-.5f),Is.EqualTo(reverse ? -1f : 1f));
                float before=HotelRoomDesignArt.LocalYaw(fern,reverse);
                preview.RotatePiece(fern);
                Assert.That(Mathf.DeltaAngle(before,HotelRoomDesignArt.LocalYaw(fern,reverse)),Is.EqualTo(90f));
                Call("EndRoomStudio",false);
                yield return null;
            }
            Assert.That(sawForward && sawReverse,Is.True);
        }

        [UnityTest] public IEnumerator RefitCancelsTheOldInspectionButAFreePreviewDoesNot()
        {
            var room=Object.FindObjectsByType<Room2DEntity>(FindObjectsInactive.Include,FindObjectsSortMode.None)
                .Single(r=>r.roomNumber==201);
            room.SetState(Room2DState.AwaitingInspection);
            Sim.Rooms.SetState(201,RoomSimState.AwaitingInspection);
            room.RecordServiceProgress(true,.72f);
            WorldManagementHud.OpenRoomStudio(201);
            yield return null;
            Call("StudioStyleStarter",0);
            Assert.That(room.ServiceProgress,Is.EqualTo(.72f));
            Assert.That(Field<TMPro.TextMeshProUGUI>("_studioApplyLabel").text,
                Does.Contain(GameText.UseChinese ? "重新打扫" : "Restart cleaning"));
            HotelHudPointer.Tap(_hud,Button("StudioApply"));
            yield return null;
            Assert.That(room.ServiceProgress,Is.Zero);
            Assert.That(room.CanApproveInspection(),Is.False);
            Assert.That(room.currentState,Is.EqualTo(Room2DState.Dirty));
            Assert.That(Sim.Rooms.At(201).state,Is.EqualTo(RoomSimState.Dirty));
        }

        [UnityTest] public IEnumerator CustomLightFollowsInstalledLampAndGoesOutWhenRemoved()
        {
            const int n=207;
            Sim.Rooms.SetState(n,RoomSimState.Ready);
            if (Sim.Furniture.InRoom(n).Count==0) { Sim.Furniture.Place(n,1); Sim.Furniture.Place(n,10); }
            var room=Object.FindObjectsByType<RoomSceneBinder>(FindObjectsInactive.Include,FindObjectsSortMode.None)
                .Single(b=>b.RoomNumber==n).transform;
            var warm=room.Find("InteriorFixtures/BedsideWarmLight");
            var daylight=room.Find("InteriorFixtures/WindowDaylight");
            var original=warm.localPosition;
            WorldManagementHud.OpenRoomStudio(n);
            yield return null;
            Call("StudioStyleStarter",1);
            Assert.That(Button("StudioApply").interactable,Is.True,Sim.QuoteRoomDesign(Draft).reason);
            Button("StudioApply").onClick.Invoke();
            yield return null;
            var lamp=room.Find("CustomDecorations").Cast<Transform>()
                .Single(t=>t.name.StartsWith("Decor_"+RoomDecorCatalog.Lamp+"_"));
            Assert.That(lamp,Is.Not.Null);
            Assert.That(warm.localPosition,Is.Not.EqualTo(original));
            Assert.That(warm.localPosition,Is.EqualTo(lamp.localPosition+Vector3.up*1.1f));
            Assert.That(warm.gameObject.activeSelf,Is.True);
            var draft=Sim.CreateRoomDesignDraft(n);
            draft.plan.pieces.RemoveAll(p=>p.kindId==RoomDecorCatalog.Lamp);
            Assert.That(Sim.TryApplyRoomDesign(draft,out var reason),Is.True,reason);
            room.GetComponent<RoomDecorationView>().RefreshNow();
            yield return new WaitForSecondsRealtime(.4f);
            Assert.That(warm.gameObject.activeSelf,Is.False);
            Assert.That(warm.GetComponent<Light>().enabled,Is.False);
            Assert.That(daylight.gameObject.activeSelf,Is.True);
            Assert.That(daylight.localPosition.x,Is.EqualTo(HotelRoomDesignArt.WindowCentre(draft.plan)));
        }

        [UnityTest]public IEnumerator GroundWayfindingStaysInOverviewAndDoesNotCoverCloseRoomInteriors()
        {
            var rig=Object.FindFirstObjectByType<ManagerCameraRig>();rig.FocusOnPoint(HotelFloorPlan.Room(204).Centre,true);rig.ZoomBy(6-rig.Zoom);yield return new WaitForSecondsRealtime(.1f);
            var signs=Object.FindObjectsByType<HotelWayfindingVisibility>(FindObjectsSortMode.None);Assert.That(signs.Length,Is.GreaterThan(0));Assert.That(signs.All(x=>!x.GetComponent<Renderer>().enabled),Is.True);
            rig.ZoomBy(20-rig.Zoom);yield return new WaitForSecondsRealtime(.1f);Assert.That(signs.All(x=>x.GetComponent<Renderer>().enabled),Is.True);
        }
    }
}
