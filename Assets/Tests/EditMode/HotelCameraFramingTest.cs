#if UNITY_EDITOR || UNITY_INCLUDE_TESTS
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace OldTownHotel.Tests.EditMode
{
    [TestFixture]
    public class HotelCameraFramingTest
    {
        private GameObject _root;
        private Camera _camera;
        private ManagerCameraRig _rig;
        private RenderTexture _surface;

        private void SetupCamera(int width, int height, Rect visible)
        {
            _root = new GameObject("Test camera");
            _camera = _root.AddComponent<Camera>();
            _camera.enabled = false;
            _camera.orthographic = true;
            _surface = new RenderTexture(width, height, 16);
            _camera.targetTexture = _surface;
            _camera.aspect = (float)width / height;
            _rig = _root.AddComponent<ManagerCameraRig>();
            _rig.SetWorldBounds(HotelFloorPlan.Min, HotelFloorPlan.Max);
            _rig.SetSceneViewport(visible);
        }

        [TearDown]
        public void TearDown()
        {
            if (_camera != null) _camera.targetTexture = null;
            if (_surface != null) Object.DestroyImmediate(_surface);
            if (_root != null) Object.DestroyImmediate(_root);
        }

        private void UpdatePose()
        {
            typeof(ManagerCameraRig).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(_rig, null);
        }

        private void AssertFits(Vector3 bottom, Vector3 size, Rect visible)
        {
            for (int i = 0; i < 8; i++)
            {
                var corner = bottom + new Vector3((i % 2 - .5f) * size.x, (i / 2 % 2) * size.y,
                                                   (i / 4 - .5f) * size.z);
                var projected = _camera.WorldToScreenPoint(corner);
                Assert.That(projected.z, Is.InRange(_camera.nearClipPlane, _camera.farClipPlane));
                Assert.That(visible.Contains(projected), Is.True, $"Corner {i} projected to {projected} outside {visible}");
            }
        }

        [TestCase(720, 1280, 10, 455, 700, 458, 201)]
        [TestCase(720, 1280, 10, 455, 700, 458, 202)]
        [TestCase(1170, 2532, 22, 936, 1126, 815, 249)]
        [TestCase(1170, 2532, 22, 936, 1126, 815, 350)]
        [TestCase(1280, 720, 28, 180, 1024, 310, 313)]
        [TestCase(2532, 1170, 141, 260, 2000, 510, 338)]
        public void AllCornersOfRoomAndStoreyFitBetweenOverlayPanels(
            int width, int height, int left, int bottom, int w, int h, int number)
        {
            var visible = new Rect(left, bottom, w, h);
            SetupCamera(width, height, visible);
            _rig.FocusRoom(number, true);
            UpdatePose();
            AssertFits(HotelFloorPlan.Room(number).Centre, HotelCameraFraming.RoomSize,
                       HotelCameraFraming.RoomArea(visible));
            _rig.ViewEntireFloor();
            UpdatePose();
            AssertFits(new Vector3(0, HotelFloorPlan.Room(number).Centre.y, 0), HotelCameraFraming.FloorSize, visible);
        }

        [Test]
        public void DoorwayStaysClearOfTheActionCardEvenInTopView()
        {
            var visible = Rect.MinMaxRect(0, 366, 720, 902);
            var room = HotelCameraFraming.RoomArea(visible);
            Assert.That(room.yMin - visible.yMin, Is.GreaterThan(32));
            Assert.That(room.yMax, Is.EqualTo(visible.yMax).Within(.01f));
            Assert.That(room.width, Is.EqualTo(visible.width));
        }

        [Test]
        public void SwitchingViewsRespectsWingAndKeepsRoomAcrossOverview()
        {
            SetupCamera(720, 1280, new Rect(12, 392, 696, 538));
            _rig.FocusRoom(249, true);
            Assert.That(_rig.Yaw, Is.EqualTo(282).Within(.01));
            _rig.CycleCameraView();
            Assert.That(_rig.Yaw, Is.EqualTo(270).Within(.01));
            Assert.That(_rig.Pitch, Is.GreaterThan(80));
            _rig.CycleCameraView();
            Assert.That(_rig.IsFloorOverview, Is.True);
            _rig.CycleCameraView();
            Assert.That(_rig.FocusPoint, Is.EqualTo(HotelFloorPlan.Room(249).Centre));
            Assert.That(_rig.IsRoomFramed, Is.True);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void RoomFramingSurvivesReloadAndFitsTheNewViewport(bool overhead)
        {
            SetupCamera(720,1280,new Rect(12,392,696,538));
            _rig.FocusRoom(204,true);
            _rig.RotateStep(-90);
            if (overhead) _rig.CycleCameraView();
            var saved = new HotelPresentationState();
            _rig.CaptureView(saved);
            _rig.ShowReception();
            _rig.RestoreView(JsonUtility.FromJson<HotelPresentationState>(JsonUtility.ToJson(saved)));
            var visible = new Rect(0,400,720,318);
            _rig.SetSceneViewport(visible);
            UpdatePose();
            Assert.That(_rig.IsRoomFramed);
            Assert.That(_rig.IsAbove,Is.EqualTo(overhead));
            Assert.That(_rig.RoomTurn,Is.EqualTo(-90).Within(.01f));
            AssertFits(HotelFloorPlan.Room(204).Centre, HotelCameraFraming.RoomSize, HotelCameraFraming.RoomArea(visible));
        }

        [Test]
        public void ManualHighViewDoesNotSnapBackToThePlan()
        {
            SetupCamera(720,1280,new Rect(0,300,720,520));
            var manual = new HotelPresentationState { hasCameraView = true, cameraView = HotelCameraView.Free,
                cameraPitch = HotelCameraFraming.OverviewPitch, cameraZoom = 58, cameraYaw = 30 };
            _rig.RestoreView(manual);
            Assert.That(_rig.IsFloorOverview,Is.False);
            manual.cameraView = HotelCameraView.Legacy;
            _rig.RestoreView(manual);
            Assert.That(_rig.IsFloorOverview);
            Assert.That(Mathf.DeltaAngle(30,_rig.Yaw),Is.EqualTo(0).Within(.01f));
        }

        [Test]
        public void PanReleasesAutoFitAndSurvivesHudResize()
        {
            SetupCamera(720, 1280, new Rect(0, 400, 720, 450));
            _rig.FocusRoom(201, true);
            UpdatePose();
            var zoom = _rig.Zoom;
            _rig.SetSceneViewport(new Rect(0, 500, 720, 300));
            Assert.That(_rig.Zoom, Is.GreaterThan(zoom));
            UpdatePose();
            var before = _rig.FocusPoint;
            _rig.ApplyScreenDrag(new Vector2(300, 600), new Vector2(440, 610));
            _rig.EndFreeLook();
            var after = _rig.FocusPoint;
            Assert.That(after, Is.Not.EqualTo(before));
            Assert.That(_rig.IsRoomFramed, Is.False);
            Assert.That(_rig.IsFollowingTarget, Is.False);
            float manual = _rig.Zoom;
            _rig.SetSceneViewport(new Rect(0, 110, 720, 950));
            UpdatePose();
            Assert.That(_rig.Zoom, Is.EqualTo(manual));
            Assert.That(_rig.FocusPoint, Is.EqualTo(after));
        }

        [Test]
        public void ZoomKeepsGroundUnderFingerWithAsymmetricHud()
        {
            SetupCamera(720, 1280, new Rect(21, 390, 606, 490));
            _rig.FocusOnPoint(Vector3.zero, true);
            UpdatePose();
            Vector2 pointer = new Vector2(180, 480);
            Assert.That(WorldInputController.TryProjectRayToFloor(_camera.ScreenPointToRay(pointer), 0, out var before), Is.True);
            _rig.ZoomAt(4.5f, pointer);
            UpdatePose();
            Assert.That(WorldInputController.TryProjectRayToFloor(_camera.ScreenPointToRay(pointer), 0, out var after), Is.True);
            Assert.That(Vector3.Distance(before, after), Is.LessThan(.002f));
        }

        [Test]
        public void ViewportUsesCameraPixelOriginAndFallsBackForAnEmptyOverlay()
        {
            var screen = new Rect(90, 80, 960, 660);
            Assert.That(HotelCameraFraming.VisibleArea(screen, default), Is.EqualTo(screen));
            Assert.That(HotelCameraFraming.VisibleArea(screen, new Rect(0, 250, 1024, 560)),
                Is.EqualTo(Rect.MinMaxRect(90, 250, 1024, 740)));
        }

        [Test]
        public void WalkHandlesSmallNavmeshHeightErrorWithoutAllowingAnotherStorey()
        {
            Assert.That(ManagerController.NavigationFloor(3.99f), Is.EqualTo(1));
            Assert.That(ManagerController.NavigationFloor(3.50f), Is.Zero);
            var requested = ManagerController.ProjectToCurrentFloor(new Vector3(1, 0, 2), 7.97f);
            Assert.That(requested.y, Is.EqualTo(8));
            Assert.That(ManagerController.IsAcceptableCommandSnap(requested, new Vector3(1, 4, 2), .75f), Is.False);
        }
    }
}
#endif
