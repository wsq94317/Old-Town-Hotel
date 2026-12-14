using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace OldTownHotel.Tests.PlayMode
{
    public class HotelGalleryArtPlayTest
    {
        [UnitySetUp]
        public IEnumerator Load()
        {
            Time.timeScale = 1;
            SceneManager.LoadScene("Assets/Game/Scenes/Hotel_Manager_25D.unity");
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator GroundSalonsReplaceTheOldFurnitureAndLeaveMainAislesClear()
        {
            var floor = GameObject.Find("World").transform.Find("Floor1");
            var layout = floor.Find("CourtyardLayout_v1");
            foreach (string wing in new[] { "PublicWing_0", "PublicWing_1", "PublicWing_3" })
            {
                var room = layout.Find(wing);
                Assert.That(room.Find("PublicOakFloor").gameObject.activeSelf);
                foreach (Transform part in room)
                    if (part.name is "WaitingSofa" or "CoffeeTable" or "CafeTable" or "CafeChair" or "LibraryBooks")
                        Assert.That(part.gameObject.activeSelf,Is.False,part.name);
            }
            Assert.That(layout.Find("PublicWing_2/StorageShelf").gameObject.activeSelf);
            foreach (string name in new[] { "ReadingRoom", "BreakfastRoom", "PortersLounge" })
            {
                var salon = floor.Find("HotelGallery/" + name);
                var mesh = salon.GetComponent<MeshFilter>().sharedMesh;
                float space = float.MaxValue;
                foreach (var v in mesh.vertices)
                    if (v.y>.13f) space = Mathf.Min(space, Mathf.Abs(v.z - (name=="PortersLounge"?-12:12)));
                Assert.That(space,Is.GreaterThanOrEqualTo(1.2f),name);
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator GalleryMeshesAreReusableAndFollowFloorVisibility()
        {
            HotelGalleryArt.Install();
            var world = GameObject.Find("World");
            var gallery = world.GetComponent<HotelGalleryArt>();
            Assert.That(world.GetComponents<HotelGalleryArt>(), Has.Length.EqualTo(1));
            var lobby = world.transform.Find("Floor1/HotelGallery");
            var garden = world.transform.Find("CourtyardGround/HotelGallery");
            var second = world.transform.Find("Floor2/HotelGallery");
            var third = world.transform.Find("Floor3/HotelGallery");

            foreach (var root in new[] { lobby, garden, second, third })
            {
                Assert.That(root, Is.Not.Null);
                Assert.That(root.GetComponentsInChildren<Collider>(true), Is.Empty);
                Assert.That(root.GetComponentsInChildren<NavMeshObstacle>(true), Is.Empty);
                Assert.That(root.GetComponentsInChildren<Light>(true), Is.Empty);
                var parts = root.GetComponentsInChildren<MeshFilter>(true);
                Assert.That(parts.Length, Is.InRange(4, 24));
                foreach (var part in parts)
                {
                    var mesh = part.sharedMesh;
                    Assert.That(part.gameObject.layer, Is.EqualTo(2), part.name);
                    Assert.That(mesh.vertexCount, Is.InRange(3, 65534), part.name);
                    Assert.That(mesh.subMeshCount, Is.EqualTo(part.GetComponent<Renderer>().sharedMaterials.Length));
                    Assert.That(mesh.normals.Length, Is.EqualTo(mesh.vertexCount));
                }
            }

            foreach (string section in new[] { "Landing", "RoomThresholds", "Marquetry", "GardenWindowBoxes" })
                Assert.That(second.Find(section).GetComponent<MeshFilter>().sharedMesh,
                    Is.SameAs(third.Find(section).GetComponent<MeshFilter>().sharedMesh), section);

            var rig = Object.FindFirstObjectByType<ManagerCameraRig>();
            rig.ViewFloor(1);
            yield return null;
            Assert.That(second.gameObject.activeInHierarchy, Is.True);
            Assert.That(garden.gameObject.activeInHierarchy, Is.True);
            gallery.enabled = false;
            Assert.That(garden.gameObject.activeSelf, Is.False);
            Assert.That(second.gameObject.activeSelf, Is.False);
            gallery.enabled = true;
            Assert.That(second.gameObject.activeInHierarchy, Is.True);

            var room = second.parent.Find("Room_209");
            var cabinet = room.Find("RevivalArchitecture/HotelGallery/ParcelShelf").GetComponent<MeshRenderer>();
            var damage = room.Find("RevivalRuins/HotelGallery");
            var rooms = HotelSimSceneBridge.Instance.Sim.Rooms;
            rooms.SetState(209, RoomSimState.Ruined);
            yield return new WaitForSecondsRealtime(.6f);
            Assert.That(cabinet.enabled, Is.False);
            Assert.That(damage.gameObject.activeInHierarchy, Is.True);
            rooms.SetState(209, RoomSimState.Ready);
            yield return new WaitForSecondsRealtime(.6f);
            Assert.That(cabinet.enabled, Is.True);
            Assert.That(damage.gameObject.activeInHierarchy, Is.False);
        }

        [UnityTest]
        public IEnumerator StreetTrafficHasTwoSeparateLanesAndPausesWithTheHotel()
        {
            var world = GameObject.Find("World");
            var garden = world.transform.Find("CourtyardGround/HotelGallery");
            Assert.That(garden.Find("ReadingGarden").GetComponent<MeshRenderer>().enabled);
            Assert.That(garden.Find("TeaTerrace").GetComponent<MeshRenderer>().enabled);
            var coaches = garden.GetComponentsInChildren<MeshFilter>().Where(part =>
                part.name == "BurgundyCab" || part.name == "LinenVan" || part.name == "HotelShuttle").ToArray();
            Assert.That(coaches.Length, Is.EqualTo(8));
            Assert.That(coaches.Select(part => part.sharedMesh).Distinct().Count(), Is.EqualTo(3));
            // Check the entire envelope of each model against both rounded corners.
            // The pavement bevel ends 1.06 m either side of the straight sections.
            foreach (var part in coaches.Take(3))
            {
                float scale = part.transform.localScale.x;
                var points = part.sharedMesh.vertices.Select(p => new Vector2(p.x,p.z) * scale).ToArray();
                float width = points.Max(p => Mathf.Abs(p.y));
                Assert.That(4.06f - width, Is.GreaterThan(new Vector2(3,1.06f).magnitude));
                Assert.That(points.Max(p => (p + Vector2.up*4.06f).magnitude), Is.LessThan(5.97f - width));
                Assert.That(5.97f + width, Is.LessThan(7));
            }

            var hud = Object.FindFirstObjectByType<WorldManagementHud>();
            typeof(WorldManagementHud).GetMethod("CloseSessionMenu",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(hud,null);
            var bridge = HotelSimSceneBridge.Instance;
            var start = coaches.Select(p => p.transform.localPosition).ToArray();
            try
            {
                bridge.IsSuspended = true;
                yield return null;
                yield return null;
                CollectionAssert.AreEqual(start, coaches.Select(c => c.transform.localPosition).ToArray());
                bridge.IsSuspended = false;
                yield return null;
                yield return null;
                for (int i = 0; i < coaches.Length; i++)
                {
                    var car = coaches[i].transform;
                    Assert.That(Vector3.Dot(car.localPosition - start[i], car.localRotation * Vector3.right),
                        Is.GreaterThan(0), car.name);
                }
                typeof(WorldManagementHud).GetMethod("SetSpeed",
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(hud,new object[]{0f});
                var paused = coaches.Select(p => p.transform.localPosition).ToArray();
                yield return null;
                yield return null;
                CollectionAssert.AreEqual(paused, coaches.Select(c => c.transform.localPosition).ToArray());
            }
            finally
            {
                typeof(WorldManagementHud).GetMethod("SetSpeed",
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(hud,new object[]{1f});
                bridge.IsSuspended = false;
            }
        }

        [UnityTest]
        public IEnumerator LoungeLeavesBothRoutesAndTheFrontDeskOpen()
        {
            var lobby = GameObject.Find("World").transform.Find("Floor1/HotelGallery");
            foreach (var part in lobby.GetComponentsInChildren<MeshFilter>(true))
            {
                var matrix = lobby.worldToLocalMatrix * part.transform.localToWorldMatrix;
                bool blocksPath = part.sharedMesh.vertices.Any(vertex =>
                {
                    var p = matrix.MultiplyPoint3x4(vertex);
                    if (p.y < .14f) return false;
                    if (Mathf.Abs(p.z) < 5.53f && Mathf.Abs(p.x) < 9.3f) return true;
                    if (Mathf.Abs(p.z + 13) < 7 && Mathf.Abs(p.x) < 1.5f) return true;
                    return Mathf.Abs(p.x) < 9 && Mathf.Abs(p.z - 12) < 1;
                });
                Assert.That(blocksPath, Is.False, part.name);
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator FurnitureDetailsFollowStudioModelsAndRemainDistinctAfterUpgrade()
        {
            var bed = new RoomDesignPiece { kindId = FurnitureCatalog.SaggingBed };
            var one = HotelRoomDesignArt.CreatePiece(bed);
            var two = HotelRoomDesignArt.CreatePiece(bed);
            var premium = HotelRoomDesignArt.CreatePiece(new RoomDesignPiece { kindId = FurnitureCatalog.MemoryFoamBed });
            var bath = HotelRoomDesignArt.CreatePiece(new RoomDesignPiece { kindId = FurnitureCatalog.BasicBathroom });
            Mesh Details(GameObject root) => root.GetComponentsInChildren<MeshFilter>(true)
                .Single(filter => filter.name.StartsWith("Status_Hotel")).sharedMesh;
            Assert.That(Details(one), Is.SameAs(Details(two)));
            Assert.That(Details(premium), Is.Not.SameAs(Details(one)));
            Assert.That(Details(premium).vertexCount, Is.GreaterThan(Details(one).vertexCount));
            Assert.That(Details(bath).bounds.size.x, Is.LessThan(1.6f));
            Assert.That(bath.GetComponentsInChildren<MeshRenderer>(true)
                .Any(r => r.enabled && (r.name == "ShowerGlassB" || r.name == "ToiletBowl")), Is.False);
            Object.Destroy(one);
            Object.Destroy(two);
            Object.Destroy(premium);
            Object.Destroy(bath);
            yield return null;
        }
    }
}
