using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace OldTownHotel.Tests.PlayMode
{
    public sealed class HotelRoomAtmospherePlayTest
    {
        private ManagerCameraRig _rig;
        private HotelSim Sim => HotelSimSceneBridge.Instance.Sim;

        [UnitySetUp]
        public IEnumerator Load()
        {
            Time.timeScale = 1;
            SceneManager.LoadScene("Assets/Game/Scenes/Hotel_Manager_25D.unity");
            yield return null;
            yield return null;
            HotelSimSceneBridge.Instance.IsSuspended = true;
            _rig = Object.FindFirstObjectByType<ManagerCameraRig>();
            _rig.FocusOnPoint(HotelFloorPlan.Room(204).Centre, true);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator RestoreClock()
        {
            Time.timeScale = 1;
            if (HotelSimSceneBridge.Instance != null) HotelSimSceneBridge.Instance.IsSuspended = false;
            yield return null;
        }

        private static Transform Room(int number) =>
            GameObject.Find("World").transform.Find("Floor" + number / 100 + "/Room_" + number);

        private Transform Show(int number, RoomSimState state)
        {
            var room = Room(number);
            Sim.Rooms.SetState(number, state);
            room.GetComponent<RoomFurnitureView>().RefreshNow();
            room.GetComponent<HotelRoomAtmosphere>().RefreshNow();
            return room;
        }

        private static MeshFilter Damage(int number) =>
            Room(number).Find("RevivalRuins/HotelGallery").GetComponentsInChildren<MeshFilter>(true)
                .Single(x => x.name.StartsWith("Ruins_"));

        [UnityTest]
        public IEnumerator AllWindowsAreOppositeTheDoorAndLampModelsMatchTheirLights()
        {
            for (int storey = 2; storey <= 3; storey++)
            for (int i = 1; i <= 50; i++)
            {
                int n = storey * 100 + i;
                var room = Room(n);
                var shell = room.Find("RevivalArchitecture/CombinedArt");
                Vector3 Centre(string part)
                {
                    var mesh = shell.Find(part).GetComponent<MeshFilter>();
                    return room.InverseTransformPoint(mesh.transform.TransformPoint(mesh.sharedMesh.bounds.center));
                }
                Assert.That(Centre("Craft_Glass_A7D3D5").z * HotelFloorPlan.LocalDoorSide(room),
                    Is.LessThan(-1.5f), "Window on the doorway side in " + n);
                Assert.That(Centre("Craft_Glass_A7D3D5").x, Is.EqualTo(-.58f).Within(.025f), "Window centre " + n);
                var curtain = shell.Find("Craft_Linen_417D75").GetComponent<MeshFilter>();
                Assert.That(Centre("Craft_Linen_417D75").x + curtain.sharedMesh.bounds.extents.x,
                    Is.LessThan(.73f), "Curtain crosses the bathroom " + n);
                var lamp = Centre("Craft_Glow_FFE0A1");
                var light = room.InverseTransformPoint(room.Find("InteriorFixtures/BedsideWarmLight").position);
                Assert.That(Vector3.Distance(lamp, light), Is.LessThan(.4f), "Bed lamp in " + n);
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator SharedSetsStayWithinWallsAndLeaveTheDoorClear()
        {
            var themes = new Dictionary<string, Mesh>();
            var entries = new HashSet<Mesh>();
            for (int floor = 2; floor <= 3; floor++)
            for (int i = 1; i <= 50; i++)
            {
                int id = floor * 100 + i;
                var damage = Damage(id);
                var mesh = damage.sharedMesh;
                if (themes.TryGetValue(damage.name, out var existing))
                    Assert.That(mesh, Is.SameAs(existing));
                else
                {
                    themes.Add(damage.name, mesh);
                    Assert.That(mesh.vertexCount, Is.InRange(300, 5500), damage.name);
                    Assert.That(mesh.subMeshCount, Is.InRange(2, 8), damage.name);
                    Assert.That(mesh.vertices.All(v => Mathf.Abs(v.x) < 2.39f && Mathf.Abs(v.z) < 2.39f),
                        Is.True, damage.name + " crosses a wall");
                    Assert.That(mesh.vertices.Any(v => v.z < -.82f && Mathf.Abs(v.x) < .86f && v.y > .31f),
                        Is.False, damage.name + " blocks the doorway");
                }
                Assert.That(damage.GetComponent<Collider>(), Is.Null);
                Assert.That(damage.GetComponent<NavMeshObstacle>(), Is.Null);
                Assert.That(damage.gameObject.layer, Is.EqualTo(2));
                entries.Add(Room(id).Find("RevivalArchitecture/HotelGallery/ParcelShelf")
                    .GetComponent<MeshFilter>().sharedMesh);
            }
            Assert.That(themes.Count, Is.EqualTo(5));
            Assert.That(entries.Count, Is.EqualTo(4));
            Assert.That(Damage(209).name, Is.EqualTo("Ruins_BrokenBed"));
            Assert.That(Damage(350).name, Is.EqualTo("Ruins_Baths"));
            yield return null;
        }

        [UnityTest]
        public IEnumerator CameraCannotRelightAnUnrestoredRoom()
        {
            foreach (int number in new[] { 209, 350, 209 })
            {
                _rig.FocusOnPoint(HotelFloorPlan.Room(number).Centre, true);
                yield return null;
                var room = Show(number, RoomSimState.Ruined);
                yield return new WaitForSecondsRealtime(.54f);
                Assert.That(Damage(number).gameObject.activeInHierarchy, Is.True);
                Assert.That(room.Find("RevivalRuins/CombinedArt").gameObject.activeSelf, Is.False);
                Assert.That(room.Find("RevivalArchitecture/CombinedArt/Craft_Plaster_A3B3A0")
                    .gameObject.activeSelf, Is.True);
                Assert.That(room.Find("Wall_Corr_L").gameObject.activeSelf, Is.True);
                Assert.That(room.Find("RevivalArchitecture/HotelGallery/ParcelShelf")
                    .GetComponent<Renderer>().enabled, Is.False);
                foreach (string part in new[] { "Craft_Glow_FFE0A1", "Craft_Glow_FFEBCD",
                    "Craft_Walnut_88613C", "Craft_Brass_B38B44", "Craft_Brass_D8B56D" })
                    Assert.That(room.Find("RevivalArchitecture/CombinedArt/" + part).gameObject.activeSelf,
                        Is.False, part);
                Assert.That(room.GetComponentsInChildren<Light>(true).All(l => !l.enabled), Is.True);
                Assert.That(room.parent.Find("ArtPass_LowPoly/WallLamp_" + number).gameObject.activeSelf, Is.False);
            }
        }

        [UnityTest]
        public IEnumerator PersonalPropsFollowTheActualGuestEvenIfOccupiedNeverChanges()
        {
            var room = Show(204, RoomSimState.Occupied);
            var snapshot = new SimState();
            Sim.CaptureTo(snapshot);
            snapshot.runtime.stays.RemoveAll(s => s.room == 204);
            var active = new RuntimeStayEntry { room = 204 };
            snapshot.runtime.stays.Add(active);
            snapshot.journey.postcard.firstDay = 1;
            snapshot.journey.postcard.firstRoom = 204;
            snapshot.journey.postcard.firstTicket = 95;
            var segments = new[] { GuestSegment.Business, GuestSegment.Business, GuestSegment.Budget, GuestSegment.Party, GuestSegment.Vip };
            string[] names = { "Lin", "Business", "Tourist", "Party", "Vip" };
            var seen = new HashSet<Mesh>();
            for (int i = 0; i < names.Length; ++i)
            {
                active.stay = new HotelSim.Stay { reservationId = 95+i, segment = segments[i], nightsLeft = 1 };
                Sim.RestoreFrom(snapshot);
                Sim.Rooms.SetState(204, RoomSimState.Occupied);
                yield return new WaitForSecondsRealtime(.35f);
                var models = room.GetComponentsInChildren<MeshFilter>();
                var bag = models.Single(m => m.name.StartsWith("GuestCase"));
                var effect = models.Single(m => m.name.StartsWith("Status_Guest"));
                Assert.That(bag.name, Is.EqualTo("GuestCase_" + names[i]));
                Assert.That(effect.name, Is.EqualTo("Status_Guest_" + names[i]));
                Assert.That(seen.Add(effect.sharedMesh), Is.True);
                Assert.That(effect.transform.parent.name == "TravelTable", Is.EqualTo(i == 1 || i == 3 || i == 4));
                Assert.That(effect.GetComponentsInChildren<Collider>(), Is.Empty);
                Assert.That(bag.GetComponentsInChildren<Collider>(), Is.Empty);
                Assert.That(models.Any(m => m.name == "PostcardValise"), Is.EqualTo(i == 0));
                Assert.That(models.Any(m => m.name == "Status_RibbonSunhat"), Is.EqualTo(i == 0));
                if (i == 0)
                    Assert.That(models.Single(m => m.name == "Status_RibbonSunhat")
                        .GetComponent<Renderer>().HasPropertyBlock(), Is.False);
            }
            Show(204,RoomSimState.Dirty);
            Assert.That(room.GetComponentsInChildren<MeshFilter>().Any(m =>
                m.name.StartsWith("GuestCase") || m.name.StartsWith("Status_Guest")), Is.False);
        }

        [UnityTest]
        public IEnumerator CheckoutRemakesTheSameBedAndRetractsAllTemporaryProps()
        {
            var room = Show(204, RoomSimState.Ready);
            var furniture = room.GetComponent<RoomFurnitureView>();
            var bed = furniture.FindModel(FurnitureSlot.Bed);
            var made = bed.GetComponentsInChildren<MeshFilter>().Single(f => f.name.StartsWith("Status_Made_"));
            var gallery = room.Find("RevivalArchitecture/HotelGallery");
            var original = bed.localPosition;
            var count = Sim.Furniture.Count;
            Show(204, RoomSimState.Occupied);
            Assert.That(gallery.Find("GuestCase").gameObject.activeInHierarchy, Is.True);
            var coat = bed.GetComponentsInChildren<MeshFilter>().Single(f => f.name == "Status_GuestJacket");
            Show(204, RoomSimState.Dirty);
            var used = bed.GetComponentsInChildren<MeshFilter>().Single(f => f.name.StartsWith("Status_Rumpled_"));
            var towel = gallery.Find("UsedTowels");
            Assert.That(used.sharedMesh.bounds.size.y, Is.GreaterThan(.4f));
            Assert.That(made.gameObject.activeSelf, Is.False);
            Assert.That(towel.gameObject.activeInHierarchy, Is.True);
            Assert.That(towel.GetComponent<Collider>(), Is.Null);
            Assert.That(gallery.Find("GuestCase").gameObject.activeSelf, Is.False);
            Assert.That(coat.gameObject.activeSelf, Is.False);
            Show(204, RoomSimState.Cleaning);
            Assert.That(gallery.Find("Housekeeping").gameObject.activeSelf, Is.True);
            Assert.That(used.gameObject.activeSelf, Is.True);
            Show(204, RoomSimState.AwaitingInspection);
            Assert.That(gallery.Find("FreshLinen").gameObject.activeSelf, Is.True);
            Assert.That(used.gameObject.activeSelf, Is.False);
            Assert.That(gallery.Find("Housekeeping").gameObject.activeSelf, Is.False);
            Show(204, RoomSimState.Ready);
            Assert.That(gallery.Find("FreshLinen").gameObject.activeSelf, Is.False);
            Assert.That(gallery.GetComponentsInChildren<MeshRenderer>(), Has.Length.EqualTo(1));
            Assert.That(made.gameObject.activeInHierarchy, Is.True);
            Show(204, RoomSimState.Dirty);
            Assert.That(towel.gameObject.activeInHierarchy, Is.True);
            Assert.That(used.gameObject.activeInHierarchy, Is.True);
            Show(204, RoomSimState.Blocked);
            var notice = gallery.Find("RepairNotice");
            Assert.That(notice.gameObject.activeInHierarchy, Is.True);
            Assert.That(notice.GetComponent<Collider>(), Is.Null);
            Show(204, RoomSimState.Ready);
            Assert.That(notice.gameObject.activeInHierarchy, Is.False);
            Show(204, RoomSimState.Ruined);
            Assert.That(bed.gameObject.activeInHierarchy, Is.False);
            Show(204, RoomSimState.Ready);
            Assert.That(room.Find("InteriorFixtures").gameObject.activeSelf, Is.True);
            Assert.That(furniture.FindModel(FurnitureSlot.Bed), Is.SameAs(bed));
            Assert.That(bed.localPosition, Is.EqualTo(original));
            Assert.That(Sim.Furniture.Count, Is.EqualTo(count));
            Assert.That(made.gameObject.activeInHierarchy, Is.True);
            yield return null;
        }

        [UnityTest]
        public IEnumerator HalfClearedRoomCanBeCancelledAndConstructionHasItsOwnSpace()
        {
            Show(209, RoomSimState.Ruined);
            Assert.That(Sim.TryStartJunkClearing(209, out string reason), Is.True, reason);
            Sim.ApplyJunkClearingVisit(209, JunkClearingModel.WorkUnitsPerRoom / 2);
            yield return new WaitForSecondsRealtime(.29f);
            var art = Room(209).Find("RevivalRuins/HotelGallery");
            Assert.That(art.Find("StrippedFloor").gameObject.activeInHierarchy, Is.True);
            Assert.That(Damage(209).gameObject.activeSelf, Is.False);
            Assert.That(Sim.CancelJunkClearing(209), Is.True);
            yield return new WaitForSecondsRealtime(.29f);
            Assert.That(Damage(209).gameObject.activeInHierarchy, Is.True);
            Assert.That(Sim.TryStartJunkClearing(209, out _), Is.True);
            Assert.That(Sim.ApplyJunkClearingVisit(209, JunkClearingModel.WorkUnitsPerRoom), Is.True);
            Room(209).GetComponent<RoomFurnitureView>().RefreshNow();
            yield return new WaitForSecondsRealtime(.29f);
            Assert.That(art.gameObject.activeInHierarchy, Is.False);
            Assert.That(Room(209).Find("RevivalArchitecture/HotelGallery/UsedTowels")
                .gameObject.activeInHierarchy, Is.True);

            Show(210, RoomSimState.Ruined);
            Assert.That(Sim.TryStartReclaim(ReclaimPlanKind.PatchUp, new[] { 210 }, out reason), Is.True, reason);
            yield return new WaitForSecondsRealtime(.4f);
            Assert.That(Room(210).Find("ConstructionFeedback").gameObject.activeInHierarchy, Is.True);
            Assert.That(Room(210).Find("RevivalRuins/HotelGallery/StrippedFloor").gameObject.activeInHierarchy, Is.True);
            Assert.That(Room(210).Find("InteriorFixtures").gameObject.activeSelf, Is.False);
        }

        [UnityTest]
        public IEnumerator CustomBedKeepsItsPoseVariantAndObstacleAcrossCleaning()
        {
            var room = Show(205, RoomSimState.Ready);
            var draft = Sim.CreateRoomDesignDraft(205);
            var pose = draft.plan.pieces.Single(x => FurnitureCatalog.Get(x.kindId).slot == FurnitureSlot.Bed);
            pose.x = -.81f;
            pose.z = .875f;
            pose.yaw = 90;
            pose.variantId = 2;
            Sim.RoomDesigns.Set(draft.plan);
            Sim.Furniture.InRoom(205).Single(f => f.instanceId == pose.instanceId).visualVariantId = pose.variantId;
            room.GetComponent<RoomDecorationView>().RefreshNow();
            Show(205, RoomSimState.Dirty);
            yield return null;
            var bed = room.GetComponent<RoomFurnitureView>().FindModel(FurnitureSlot.Bed);
            var obstacle = bed.GetComponent<NavMeshObstacle>();
            bool positive = HotelFloorPlan.LocalDoorSide(room) > 0;
            Assert.That(bed.localPosition, Is.EqualTo(HotelRoomDesignArt.LocalPosition(pose, positive)));
            Assert.That(Quaternion.Angle(bed.localRotation,
                Quaternion.Euler(0, HotelRoomDesignArt.LocalYaw(pose, positive), 0)), Is.LessThan(.01f));
            Assert.That(room.Find("RevivalArchitecture").gameObject.activeSelf, Is.False);
            Assert.That(bed.GetComponentsInChildren<MeshFilter>().Any(f => f.name.StartsWith("Status_Rumpled_")), Is.True);
            Show(205, RoomSimState.Ready);
            Assert.That(bed.GetComponent<NavMeshObstacle>(), Is.SameAs(obstacle));
            Assert.That(obstacle.enabled, Is.True);
            Assert.That(bed.Find("Visual/Status_HotelLinen_1_2").gameObject.activeInHierarchy, Is.True);
            Assert.That(room.Find("DesignedInterior").gameObject.activeInHierarchy, Is.True);
        }
    }
}
