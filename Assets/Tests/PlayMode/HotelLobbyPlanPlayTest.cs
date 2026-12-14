using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace OldTownHotel.Tests.PlayMode
{
    public class HotelLobbyPlanPlayTest
    {
        private Transform _floor;
        private ManagerCameraRig _rig;
        private StaffFacilitySystem _facilities;

        [UnitySetUp]
        public IEnumerator Load()
        {
            Time.timeScale = 1;
            SceneManager.LoadScene("Assets/Game/Scenes/Hotel_Manager_25D.unity");
            yield return null;
            yield return null;
            _floor = GameObject.Find("World").transform.Find("Floor1");
            _rig = Object.FindFirstObjectByType<ManagerCameraRig>();
            _rig.ViewFloor(0);
            _facilities = StaffFacilitySystem.EnsureInScene();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator ResetTime()
        {
            Time.timeScale = 1;
            yield return null;
        }

        private static Vector3 Walkable(Vector3 target, float tolerance = .46f)
        {
            Assert.That(NavMesh.SamplePosition(target, out var point, tolerance, NavMesh.AllAreas),
                Is.True, "Unwalkable station " + target);
            return point.position;
        }

        private static void Route(Vector3 start, Vector3 end)
        {
            var path = new NavMeshPath();
            Assert.That(NavMesh.CalculatePath(Walkable(start), Walkable(end), NavMesh.AllAreas, path)
                && path.status == NavMeshPathStatus.PathComplete, Is.True, start + " to " + end);
        }

        [UnityTest]
        public IEnumerator LobbyVisitorsKeepTheRestroomAndCounterAccessible()
        {
            var spots = (Vector3[])typeof(LobbyLife).GetField("LobbySpots",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).GetValue(null);
            int available = 0;
            foreach (var spot in spots)
            {
                if (!NavMesh.SamplePosition(spot, out var hit, 1.1f, NavMesh.AllAreas)) continue;
                Assert.That(Vector3.Distance(hit.position, _facilities.PublicToilet.Anchor), Is.GreaterThanOrEqualTo(1.5f));
                Assert.That(hit.position.z, Is.LessThanOrEqualTo(1.25f));
                ++available;
            }
            Assert.That(available, Is.GreaterThan(3));
            yield return null;
        }

        [UnityTest]
        public IEnumerator ExistingFacilitiesAndAllBreakRoomStationsRemainConnected()
        {
            var room = StaffBreakRoom.EnsureInScene();
            Assert.That(room.transform.parent, Is.EqualTo(_floor));
            Assert.That(room.transform.position, Is.EqualTo(HotelLobbyPlan.BreakRoom));
            Assert.That(_facilities.BreakRoomAnchor, Is.EqualTo(room.transform.position));
            Assert.That(_floor.Find("LobbyStaffBreakRoomAnchor").position, Is.EqualTo(room.transform.position));
            Assert.That(_floor.Find("ManagerOfficeReservedAnchor").position, Is.EqualTo(HotelLobbyPlan.Office));
            Assert.That(_floor.Find("MaterialsWarehouse").position, Is.EqualTo(HotelLobbyPlan.Warehouse));
            Assert.That(room.transform.position.z, Is.LessThan(-15));
            var aisle = new Vector3(room.transform.position.x, 0, -HotelFloorPlan.WingCorridorZ);
            var lift = FloorNavigator.StairExitOf(0);
            Route(lift, aisle);
            Route(aisle, _facilities.BreakRoomAnchor);
            Route(aisle, HotelLobbyPlan.Office);
            Route(aisle, HotelLobbyPlan.Warehouse + Vector3.forward * 1.65f);
            var stations = new HashSet<Vector3>();
            foreach (var role in new[] { StaffRole.Housekeeper, StaffRole.Inspector })
                for (int i = 0; i < 4; ++i)
                {
                    Vector3 p = room.GetIdleAnchorForRole(role, i);
                    Assert.That(stations.Add(p), Is.True);
                    Assert.That(Vector3.Distance(p, Walkable(p, .23f)), Is.LessThan(.23f));
                    Route(aisle, p);
                }
            foreach (int level in new[] { 1, 2 })
                Route(FloorNavigator.StairExitOf(level), _facilities.SupportAnchorForFloor(level, 1));
            Assert.That(FloorMath.FloorIndexForY(_facilities.Kitchen.Anchor.y), Is.EqualTo(3));
            Route(FloorNavigator.StairExitOf(3), _facilities.Kitchen.Anchor);
            Route(HotelFloorPlan.Entrance, _facilities.PublicToilet.Anchor);
            yield return null;
        }

        [UnityTest]
        public IEnumerator GuestAndStaffAislesAreClearButJoineryIsOffTheMesh()
        {
            var desk = _floor.Find("FrontDesk");
            Assert.That(desk.GetComponent<HotelBusinessHotspot>().Kind, Is.EqualTo(HotelBusinessKind.Reception));
            Assert.That(desk.GetComponent<Collider>().enabled, Is.True);
            var queue = new Vector3(.9f, 0, 2.2f);
            Route(HotelFloorPlan.Entrance, queue);
            Route(queue, FloorNavigator.StairPadOf(0));
            foreach (float x in new[] { -1.03f, 0, 1.03f })
                Route(_facilities.BreakRoomAnchor, new Vector3(x, 0, 3.9f));
            Assert.That(NavMesh.Raycast(Walkable(new Vector3(-40, 0, -12)),
                Walkable(new Vector3(40, 0, -12)), out _, NavMesh.AllAreas), Is.False);
            foreach (var point in new[] { HotelLobbyPlan.Warehouse, new Vector3(-26.85f, 0, -15.7f),
                new Vector3(-30, 0, -16.95f), new Vector3(-15, 0, -16.45f), new Vector3(-25, 0, -8) })
                Assert.That(NavMesh.SamplePosition(point, out _, .23f, NavMesh.AllAreas), Is.False, point.ToString());
            var route = _floor.Find("HotelGallery/ConciergeRoute").GetComponent<MeshFilter>();
            Assert.That(route.sharedMesh.bounds.max.y, Is.LessThan(.14f));
            Assert.That(_floor.Find("ServiceWing").GetComponentsInChildren<Collider>(true), Is.Empty);
            Assert.That(_floor.Find("ArtPass_LowPoly/EntranceCanopy").gameObject.activeSelf, Is.False);
            bool portal = false;
            foreach (Transform part in _floor.Find("HotelGallery"))
                if (part.name == "Wall_S" && part.position.z < -20) portal = true;
            Assert.That(portal, Is.True);
            yield return null;
        }

        [UnityTest]
        public IEnumerator SignsStayUprightAndSwitchWithScaleAndStorey()
        {
            var room = StaffBreakRoom.EnsureInScene();
            _rig.FocusOnPoint(room.transform.position, true);
            _rig.SetZoom(4);
            _rig.OrbitBy(165, 30);
            yield return null;
            yield return null;
            var sign = room.transform.Find("Sign");
            var face = sign.GetComponentInChildren<TMP_Text>(true);
            Assert.That(face.text, Is.EqualTo(GameText.UseChinese ? "员工休息室" : "Staff lounge"));
            Assert.That(face.font, Is.Not.Null);
            Assert.That(face.gameObject.activeInHierarchy, Is.True);
            Assert.That(Vector3.Dot(Camera.main.transform.forward, face.transform.forward), Is.GreaterThan(.999f));
            Assert.That(_floor.Find("ServiceWing/ReceptionSign/Enamel").gameObject.activeInHierarchy, Is.True);
            _rig.SetZoom(28);
            yield return null;
            yield return null;
            Assert.That(face.gameObject.activeInHierarchy, Is.False);
            Assert.That(_floor.Find("CourtyardLayout_v1/ReceptionOverviewSign").GetComponent<Renderer>().enabled, Is.True);
            _rig.ViewFloor(1);
            yield return null;
            Assert.That(_floor.Find("ServiceWing").gameObject.activeInHierarchy, Is.False);
            Assert.That(StaffBreakRoom.EnsureInScene(), Is.SameAs(room));
            _rig.ViewFloor(0);
            _rig.SetZoom(4);
            yield return null;
            yield return null;
            Assert.That(face.gameObject.activeInHierarchy, Is.True);
        }
    }
}
