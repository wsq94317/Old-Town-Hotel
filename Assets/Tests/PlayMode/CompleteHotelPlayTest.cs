using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace OldTownHotel.Tests.PlayMode
{
    public class CompleteHotelPlayTest
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        [UnitySetUp]
        public IEnumerator LoadHotel()
        {
            Time.timeScale = 1;
            SceneManager.LoadScene("Assets/Game/Scenes/Hotel_Manager_25D.unity");
            yield return null; yield return null;
            var save = Object.FindFirstObjectByType<SaveCoordinator>();
            typeof(SaveCoordinator).GetField("autoSaveOnDayEnd", Private).SetValue(save,false);
        }

        [UnityTearDown]
        public IEnumerator RestoreTime()
        { Time.timeScale = 1; yield return null; }

        [UnityTest]
        public IEnumerator RescueAdvanceFinancesWorkAndPayrollWithoutBecomingCash()
        {
            var s = HotelSimSceneBridge.Instance.Sim;
            var bank = Object.FindFirstObjectByType<EconomySystem>();
            Assert.That(bank.WorldSim, Is.SameAs(s));
            int previous = bank.Loan.Balance;
            for (int i = 0; i < s.Rooms.Count; i++)
                s.Rooms.SetState(s.Rooms.Peek(i).number, RoomSimState.Blocked);
            s.FurnishInheritedRooms();
            foreach (var item in s.Furniture.All)
                if (FurnitureCatalog.Get(item.kindId).IsRequired) item.faultLineIndex = 0;
            s.TrySpendCash(s.Cash);
            s.Credit.Restore(0, 5);
            s.Payroll.Accrue(401);
            Assert.That(s.TryQuoteRecovery(0, out var quote), Is.True);
            Assert.That(bank.SignRecovery(quote), Is.True);
            Assert.That(bank.Loan.Balance, Is.EqualTo(previous + quote.principal));
            Assert.That(s.Payroll.Owed, Is.Zero);
            Assert.That(s.Renovations.RoomsUnderRenovation, Is.EqualTo(6));
            Assert.That(bank.SignRecovery(quote), Is.False);
            s.Credit.Restore(100, 0);
            Assert.That(bank.Borrow(100), Is.Zero);
            Assert.That(s.Cash, Is.Zero);
            s.RecordCashCredit(quote.principal);
            Assert.That(bank.RepayLoan(quote.principal - 1), Is.EqualTo(quote.principal - 1));
            Assert.That(bank.CreditLimit(s.Rooms.Count, 0), Is.Zero);
            Assert.That(bank.RepayLoan(1), Is.EqualTo(1));
            Assert.That(bank.CreditLimit(s.Rooms.Count, 0), Is.EqualTo(HotelSim.WorkingCapitalCeiling));
            Assert.That(bank.CurrentOffer().ordinary, Is.Zero);
            Assert.That(s.Journey.State.recoverySigned, Is.True);
            Assert.That(s.Cash, Is.Zero);
            yield return null;
        }

        [UnityTest]
        public IEnumerator HotelHasOneHundredReachableRoomsAndRealCharacters()
        {
            var bridge = HotelSimSceneBridge.Instance;
            Assert.That(bridge.Rooms.Count, Is.EqualTo(100));
            Assert.That(Object.FindObjectsByType<RoomSceneBinder>(FindObjectsInactive.Include,FindObjectsSortMode.None)
                .Select(x=>x.RoomNumber).Distinct().Count(), Is.EqualTo(100));
            Assert.That(NavMesh.SamplePosition(HotelFloorPlan.Room(250).Door-HotelFloorPlan.Room(250).Outward,out _,.75f,NavMesh.AllAreas), Is.True);
            foreach(var actor in Object.FindObjectsByType<StaffAgent>(FindObjectsSortMode.None))
                {
                    var art=actor.GetComponentInChildren<HotelCharacterArt>();
                    Assert.That(art,Is.Not.Null);
                    Assert.That(art.transform.Find("Body/Head/Eyes"),Is.Not.Null);
                    Assert.That(art.transform.Find("LeftLeg"),Is.Not.Null);
                }
            Assert.That(Time.timeScale, Is.Zero, "The welcome menu pauses hotel operations.");
            yield return null;
        }

        [UnityTest]
        public IEnumerator NewInterfaceHasRenderedIconsReadableMenuAndPortraitCards()
        {
            var hud=Object.FindFirstObjectByType<WorldManagementHud>();
            Assert.That(hud.GetComponentsInChildren<UnityEngine.UI.RawImage>().Any(x=>x.texture!=null),Is.True,"Menu illustration must be connected.");
            Assert.That(hud.GetComponentsInChildren<HotelGlyph>().All(x=>x.GetComponent<CanvasRenderer>()!=null),Is.True);
            typeof(WorldManagementHud).GetMethod("CloseSessionMenu",Private).Invoke(hud,null);
            HotelSimSceneBridge.Instance.IsSuspended=true;
            var tab=typeof(WorldManagementHud).GetNestedType("DeskTab",BindingFlags.NonPublic);
            typeof(WorldManagementHud).GetMethod("SelectTab",Private).Invoke(hud,new[]{System.Enum.Parse(tab,"Staff")});
            yield return null;
            // Staff now opens on the rota. Exercise both tabs through their visible buttons.
            var tabs = hud.GetComponentsInChildren<UnityEngine.UI.Button>()
                .Where(b => b.name == "EmployeeAction").ToArray();
            Assert.That(tabs.Length, Is.EqualTo(3));
            tabs[1].onClick.Invoke();
            typeof(WorldManagementHud).GetMethod("RebuildDrawer", Private).Invoke(hud, null);
            yield return null;
            var board = Object.FindFirstObjectByType<HiringInteraction>();
            Assert.That(board.Candidates.Any(m => m.Role == StaffRole.Reception), Is.True);
            Assert.That(hud.GetComponentsInChildren<UnityEngine.UI.Button>().Any(b => b.name == "Plan"), Is.True);
            tabs = hud.GetComponentsInChildren<UnityEngine.UI.Button>()
                .Where(b => b.name == "EmployeeAction").ToArray();
            tabs[2].onClick.Invoke();
            typeof(WorldManagementHud).GetMethod("RebuildDrawer", Private).Invoke(hud, null);
            yield return null;
            Assert.That(hud.GetComponentsInChildren<UnityEngine.UI.RawImage>().Count(x=>x.name=="Image"&&x.texture!=null),Is.GreaterThan(0));
            Assert.That(hud.GetComponentsInChildren<HotelGlyph>().Any(x=>x.canvasRenderer.GetMesh().vertexCount>0),Is.True);
        }

        [UnityTest]
        public IEnumerator WelcomeArtworkFillsNotchesAndNextGoalHasTwoRenderedLines()
        {
            var hud = Object.FindFirstObjectByType<WorldManagementHud>();
            var safe = hud.GetComponentsInChildren<RectTransform>().Single(r => r.name == "SafeArea");
            var backdrop = hud.GetComponentsInChildren<RectTransform>().Single(r => r.name == "HotelIllustration");
            var corners = new Vector3[4];
            var canvasCorners = new Vector3[4];
            ((RectTransform)safe.parent).GetWorldCorners(canvasCorners);
            try
            {
                // Reproduce the tall simulator's top/bottom cutouts plus asymmetric horizontal insets.
                safe.anchorMin = new Vector2(.02f, 102f / 2532);
                safe.anchorMax = new Vector2(.97f, 2391f / 2532);
                typeof(WorldManagementHud).GetMethod("FitBackdrop", Private).Invoke(hud, new object[] { backdrop });
                Canvas.ForceUpdateCanvases();
                backdrop.GetWorldCorners(corners);
                for (int i = 0; i < corners.Length; ++i)
                    Assert.That(Vector3.Distance(corners[i], canvasCorners[i]), Is.LessThan(1f));

                var buttons = hud.GetComponentsInChildren<RectTransform>().Where(r =>
                    r.name == "MenuAction" || r.name == "OpenGuide").ToList();
                Assert.That(buttons.Count(b => b.name == "OpenGuide"), Is.EqualTo(1));
                Assert.That(buttons.Count, Is.GreaterThanOrEqualTo(4));
                foreach (var button in buttons)
                {
                    button.GetWorldCorners(corners);
                    foreach (var corner in corners)
                        Assert.That(safe.rect.Contains(safe.InverseTransformPoint(corner)), Is.True);
                }
            }
            finally
            {
                typeof(WorldManagementHud).GetMethod("UpdateSafeArea", Private).Invoke(hud, new object[] { true });
            }

            typeof(WorldManagementHud).GetMethod("CloseSessionMenu", Private).Invoke(hud, null);
            HotelSimSceneBridge.Instance.IsSuspended = true;
            yield return null;
            Canvas.ForceUpdateCanvases();
            foreach (string name in new[] { "GoalTitle", "GoalBenefit" })
            {
                var line = hud.GetComponentsInChildren<RectTransform>().Single(r => r.name == name);
                Assert.That(line.GetComponentsInChildren<CanvasRenderer>()
                    .Any(r => r.GetMesh() != null && r.GetMesh().vertexCount > 0), Is.True, name);
            }
        }

        [UnityTest]
        public IEnumerator LobbyDetailsAreReversibleAndKeepReceptionClear()
        {
            var rig = Object.FindFirstObjectByType<ManagerCameraRig>();
            rig.ViewFloor(0);
            rig.SetZoom(6.5f);
            yield return null;
            yield return new WaitForSecondsRealtime(.3f);
            var atelier = Object.FindFirstObjectByType<HotelLobbyAtelier>();
            Assert.That(atelier, Is.Not.Null);
            HotelLobbyAtelier.Install();
            Assert.That(Object.FindObjectsByType<HotelLobbyAtelier>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
            Assert.That(atelier.GetComponentsInChildren<Collider>(true), Is.Empty);
            Assert.That(atelier.GetComponentsInChildren<Light>(true), Is.Empty);
            var parts = atelier.GetComponentsInChildren<MeshFilter>();
            var clearance = new Bounds(new Vector3(0, .82f, 3.92f), new Vector3(.82f, 1.42f, .72f));
            foreach (var part in parts)
            {
                Assert.That(part.gameObject.layer, Is.EqualTo(2), part.name);
                Assert.That(part.GetComponent<MeshRenderer>().bounds.Intersects(clearance), Is.False, part.name);
            }
            var keys = parts.Single(p => p.name == "AvailableRoomKeys").sharedMesh;
            var rooms = HotelSimSceneBridge.Instance.Rooms;
            int ready = Enumerable.Range(201, 12).Count(i => rooms.At(i).IsSellable);
            var all = (int[])typeof(HotelLobbyAtelier).GetField("_allKeys", Private).GetValue(atelier);
            Assert.That((int)keys.GetIndexCount(0) * 12, Is.EqualTo(ready * all.Length));

            var cart = atelier.transform.parent.Find("ArtPass_LowPoly/LuggageCart");
            Assert.That(cart, Is.Not.Null);
            var original = cart.GetComponentsInChildren<MeshRenderer>(true);
            Assert.That(original.Length, Is.GreaterThan(0));
            Assert.That(original.All(r => r.forceRenderingOff), Is.True);
            atelier.enabled = false;
            Assert.That(original.All(r => !r.forceRenderingOff), Is.True);
            Assert.That(atelier.GetComponentsInChildren<MeshFilter>(), Is.Empty);
            atelier.enabled = true;
            rig.ViewFloor(1);
            Assert.That(atelier.gameObject.activeInHierarchy, Is.False);
            rig.ViewFloor(0);
            Assert.That(original.All(r => r.forceRenderingOff), Is.True);

            foreach (var staff in Object.FindObjectsByType<StaffAgent>(FindObjectsSortMode.None))
            {
                var cast = staff.GetComponentInChildren<HotelCharacterArt>(true);
                HotelStaffUniform.Dress(cast);
                Assert.That(cast.GetComponentsInChildren<HotelStaffUniform>(true).Length, Is.EqualTo(1));
                Assert.That(cast.transform.Find("Body/Head/Eyes"), Is.Not.Null);
            }
        }

        [UnityTest]
        public IEnumerator WalkingUsesArticulatedLegsAndMenuFreezesTheirPose()
        {
            var hud=Object.FindFirstObjectByType<WorldManagementHud>();
            typeof(WorldManagementHud).GetMethod("CloseSessionMenu",Private).Invoke(hud,null);
            HotelSimSceneBridge.Instance.IsSuspended=true;
            var manager=Object.FindFirstObjectByType<ManagerController>();
            Assert.That(manager.TryRestorePosition(new Vector3(0,.05f,0)),Is.True);
            var art=manager.GetComponentInChildren<HotelCharacterArt>();
            var leg=art.transform.Find("LeftLeg");
            Assert.That(manager.TryMoveTo(new Vector3(-4,0,0),out _),Is.True);
            yield return new WaitForSeconds(.2f);
            Assert.That(art.MotionState,Is.EqualTo("Walk"));
            // The stride follows distance. Two fixed samples can land on
            // identical angles on the outward and return swings.
            var first = leg.localRotation;
            var start = manager.transform.position;
            float peak = 0, end = Time.time + .25f;
            do
            {
                yield return null;
                peak = Mathf.Max(peak, Quaternion.Angle(first, leg.localRotation));
            } while (Time.time < end);
            Assert.That(Vector3.Distance(start, manager.transform.position), Is.GreaterThan(.05f));
            Assert.That(peak, Is.GreaterThan(2));
            typeof(WorldManagementHud).GetMethod("ShowSessionMenu",Private).Invoke(hud,new object[]{"main"});
            var frozen = leg.localRotation;
            float until = Time.realtimeSinceStartup + .2f;
            do
            {
                yield return null;
                Assert.That(Quaternion.Angle(frozen, leg.localRotation), Is.LessThan(.01f));
            } while (Time.realtimeSinceStartup < until);
        }

        [UnityTest]
        public IEnumerator InspectingLobbyStaffCannotMoveTheManagerOnAHiddenFloor()
        {
            var hud = Object.FindFirstObjectByType<WorldManagementHud>();
            typeof(WorldManagementHud).GetMethod("CloseSessionMenu",Private).Invoke(hud,null);
            var bridge = HotelSimSceneBridge.Instance; bridge.IsSuspended = true;
            var manager = Object.FindFirstObjectByType<ManagerController>();
            Assert.That(manager.TryRestorePosition(new Vector3(0,4.05f,0)), Is.True);
            var before = manager.transform.position;
            var rig = Object.FindFirstObjectByType<ManagerCameraRig>();
            rig.FocusOnPoint(new Vector3(0,0,3.9f),true);
            yield return null;
            Assert.That(manager.GetComponentsInChildren<Renderer>().All(x=>!x.enabled),Is.True);
            Assert.That(Object.FindFirstObjectByType<WorldInputController>().ReturnToManagerIfViewingOtherFloor(),Is.True);
            Assert.That(manager.transform.position,Is.EqualTo(before));
            Assert.That(rig.ViewedFloor,Is.EqualTo(1));
            Assert.That(manager.TryMoveTo(new Vector3(-2,4,0),out var target),Is.True);
            yield return new WaitForSeconds(.8f);
            Assert.That(Mathf.Abs(manager.transform.position.y-target.y),Is.LessThan(.1f));
            Assert.That(manager.transform.position.x,Is.LessThan(before.x-.5f));
        }

        [UnityTest]
        public IEnumerator WarehouseExpansionChangesTheLobbyAndSurvivesJsonRoundTrip()
        {
            var hud=Object.FindFirstObjectByType<WorldManagementHud>();
            typeof(WorldManagementHud).GetMethod("CloseSessionMenu",Private).Invoke(hud,null);
            var bridge=HotelSimSceneBridge.Instance;bridge.IsSuspended=true;
            var sim=bridge.Sim;sim.Warehouse.SetCapacity(40);sim.RecordCashCredit(2000);
            int cash=sim.Cash,stock=sim.Materials.Stock;
            Assert.That(sim.TryExpandWarehouse(out var reason),Is.True,reason);
            Assert.That(cash-sim.Cash,Is.EqualTo(1500));
            Object.FindFirstObjectByType<ManagerCameraRig>().FocusOnPoint(new Vector3(-35,0,-16),true);
            yield return null;
            var view=Object.FindFirstObjectByType<WarehouseWorldView>(FindObjectsInactive.Include);
            int shelves=0;
            foreach(Transform child in view.transform)
                if(child.name.StartsWith("Shelf_") && child.gameObject.activeSelf)shelves++;
            Assert.That(shelves,Is.EqualTo(2));
            var save=Object.FindFirstObjectByType<SaveCoordinator>().Capture();
            var loaded=JsonUtility.FromJson<GameState>(JsonUtility.ToJson(save));
            sim.Warehouse.SetCapacity(40);sim.RestoreFrom(loaded.sim);
            Assert.That(sim.Warehouse.Capacity,Is.EqualTo(80));Assert.That(sim.Materials.Stock,Is.EqualTo(stock));
        }

        [UnityTest]
        public IEnumerator PaidRestorationShowsProgressAndCleansUpItsScenePresentation()
        {
            var hud = Object.FindFirstObjectByType<WorldManagementHud>();
            typeof(WorldManagementHud).GetMethod("CloseSessionMenu",Private).Invoke(hud,null);
            var bridge = HotelSimSceneBridge.Instance; bridge.IsSuspended = true;
            var sim = bridge.Sim;
            int room = 213;
            sim.RecordCashCredit(4000); sim.Materials.Add(4);
            int cash = sim.Cash;
            Assert.That(sim.TryStartReclaim(ReclaimPlanKind.Refit,new[]{room},out var reason),Is.True,reason);
            Assert.That(cash-sim.Cash,Is.EqualTo(sim.QuoteReclaim(ReclaimPlanKind.Refit,1)));
            Object.FindFirstObjectByType<ManagerCameraRig>().FocusOnPoint(HotelFloorPlan.Room(213).Centre,true);
            yield return new WaitForSeconds(.3f);
            var binder = Object.FindObjectsByType<RoomSceneBinder>(FindObjectsInactive.Include,FindObjectsSortMode.None).First(x=>x.RoomNumber==room);
            Assert.That(binder.transform.Find("ConstructionFeedback").gameObject.activeSelf,Is.True);
            var crew=binder.GetComponentInChildren<HotelCharacterArt>();
            Assert.That(crew,Is.Not.Null);Assert.That(crew.construction,Is.True);
            Assert.That(crew.MotionState,Is.EqualTo("Work"));
            var advance = typeof(HotelSim).GetMethod("AdvanceRenovations",Private);
            advance.Invoke(sim,null);
            yield return new WaitForSeconds(.3f);
            Assert.That(sim.Renovations.JobFor(room).Progress,Is.EqualTo(.25f));
            var snapshot = new SimState(); sim.CaptureTo(snapshot);
            Assert.That(snapshot.buildJobs.First(x=>x.rooms.Contains(room)).totalDays,Is.EqualTo(4));
            advance.Invoke(sim,null); advance.Invoke(sim,null); advance.Invoke(sim,null);
            yield return new WaitForSeconds(.3f);
            Assert.That(sim.Rooms.At(room).state,Is.EqualTo(RoomSimState.Dirty));
            Assert.That(binder.transform.Find("ConstructionFeedback").gameObject.activeSelf,Is.False);
        }
    }
}
