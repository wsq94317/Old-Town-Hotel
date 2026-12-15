using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

public partial class WorldInputController
{
    private bool _viewRestored, _cameraGesture, _suppressUntilRelease, _orbitMouse;
    private Vector2 _touchA, _touchB, _orbitPosition;
    private int _fingerA, _fingerB;
    private float _twist;
    public bool IsDirectorMode => HotelSessionState.Current.viewControlMode == 0;

    public void SetDirectorMode(bool director)
    {
        if (director && !IsDirectorMode) manager?.CancelWalk(true);
        HotelSessionState.Current.viewControlMode = director ? 0 : 1;
        if (cameraRig == null) cameraRig = FindFirstObjectByType<ManagerCameraRig>();
        CancelUntilRelease();
        if (cameraRig != null)
        {
            if (director) { cameraRig.BeginFreeLook(); cameraRig.EndFreeLook(); }
            else cameraRig.ReturnToTarget();
        }
        if (!director) return; // Walking controls and current route are persistent in the action bar.
        WorldManagementHud.NotifyMessage(GameText.UseChinese
            ? "经营指挥 · 点房间安排工作，拖动查看酒店。" : "Select rooms to issue orders. Drag to explore.");
    }

    private static bool AnyPointerDown()
    {
        var mouse = Mouse.current;
        return (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.isPressed)
            || (mouse != null && (mouse.leftButton.isPressed || mouse.rightButton.isPressed || mouse.middleButton.isPressed));
    }

    private void CancelUntilRelease()
    {
        _pressedLastFrame = _cameraGesture = _orbitMouse = false;
        _classifier = null;
        _heldStillSeconds = 0;
        _suppressUntilRelease = AnyPointerDown();
        if (cameraRig != null) cameraRig.EndFreeLook();
    }

    private void OnApplicationFocus(bool focused) { if (!focused) CancelUntilRelease(); }
    private void OnDisable() => CancelUntilRelease();

    internal void RestoreInitialView()
    {
        if (_viewRestored || cameraRig == null) return;
        _viewRestored = true;
        cameraRig.RestoreView(HotelSessionState.Current);
        if (cameraRig.GetComponent<HotelSceneSelection>() == null)
            cameraRig.gameObject.AddComponent<HotelSceneSelection>();
    }

    private bool TickCameraInput()
    {
        if (!_viewRestored && HotelSimSceneBridge.Instance != null && HotelSimSceneBridge.Instance.Sim != null)
            RestoreInitialView();
        if (WorldManagementHud.RoomStudioOpen || WorldManagementHud.SceneCameraInputBlocked)
        {
            CancelUntilRelease();
            return true;
        }
        if (_suppressUntilRelease)
        {
            _suppressUntilRelease = AnyPointerDown();
            return true;
        }
        if (cameraRig == null) return false;

        TouchControl a = null, b = null;
        if (Touchscreen.current != null)
            foreach (var touch in Touchscreen.current.touches)
            {
                if (!touch.press.isPressed) continue;
                if (a == null) a = touch;
                else if (b == null) b = touch;
                else { CancelUntilRelease(); return true; }
            }
        if (a != null && b != null)
        {
            Vector2 pa = a.position.ReadValue(), pb = b.position.ReadValue();
            int fingerA = a.touchId.ReadValue(), fingerB = b.touchId.ReadValue();
            if (!_cameraGesture)
            {
                bool fromUi = (_pressedLastFrame && _pressStartedOverUi) || OverControls(pa) || OverControls(pb);
                CancelUntilRelease();
                if (fromUi) return true;
                _suppressUntilRelease = false;
                _cameraGesture = true;
                _fingerA = fingerA; _fingerB = fingerB;
                _touchA = pa; _touchB = pb;
                _twist = 0;
                cameraRig.BeginFreeLook();
                return true;
            }
            // A replacement finger must not cause a single-frame 180-degree twist or a tap.
            if (fingerA != _fingerA || fingerB != _fingerB) { CancelUntilRelease(); return true; }
            var before = _touchB - _touchA;
            var after = pb - pa;
            if (before.magnitude > 15 && after.magnitude > 15)
            {
                var centre = (_touchA + _touchB) * .5f;
                cameraRig.ZoomAt(cameraRig.Zoom * Mathf.Pow(before.magnitude / after.magnitude, HotelPreferences.Sensitivity), centre);
                // Filter small alternating changes of finger angle during ordinary pinching.
                _twist -= Vector2.SignedAngle(before, after);
                if (Mathf.Abs(_twist) >= 2f) { cameraRig.OrbitBy(_twist * HotelPreferences.Sensitivity); _twist = 0; }
                cameraRig.ApplyScreenDrag(centre, (pa + pb) * .5f);
            }
            _touchA = pa; _touchB = pb;
            return true;
        }
        if (_cameraGesture) { CancelUntilRelease(); return true; }
        if (a != null && !_ignoreTouchUntilRelease) return false;

        var mouse = Mouse.current;
        if (mouse != null)
        {
            Vector2 position = mouse.position.ReadValue();
            bool orbit = mouse.rightButton.isPressed || mouse.middleButton.isPressed;
            if (orbit)
            {
                if (!_orbitMouse)
                {
                    bool fromUi = (_pressedLastFrame && _pressStartedOverUi) || OverControls(position);
                    CancelUntilRelease();
                    if (fromUi) return true;
                    _suppressUntilRelease = false;
                    _orbitMouse = true;
                }
                else
                {
                    var delta = (position - _orbitPosition) * HotelPreferences.Sensitivity;
                    cameraRig.OrbitBy(delta.x * .25f, -delta.y * .16f);
                }
                _orbitPosition = position;
                return true;
            }
            if (_orbitMouse) { CancelUntilRelease(); return true; }
            float scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > .01f && !_pressedLastFrame && !OverControls(position))
            {
                // Unity platforms report either steps or 120 units per detent.
                float steps = Mathf.Abs(scroll) <= 1 ? scroll : scroll / 120f;
                cameraRig.ZoomAt(cameraRig.Zoom * Mathf.Pow(1.16f, Mathf.Clamp(-steps, -5, 5) * HotelPreferences.Sensitivity), position);
            }
        }

        var keys = Keyboard.current;
        if (keys != null && !_pressedLastFrame)
        {
            float dt = Time.unscaledDeltaTime * HotelPreferences.Sensitivity;
            Vector2 pan = new Vector2(
                (keys.dKey.isPressed || keys.rightArrowKey.isPressed ? 1 : 0) - (keys.aKey.isPressed || keys.leftArrowKey.isPressed ? 1 : 0),
                (keys.wKey.isPressed || keys.upArrowKey.isPressed ? 1 : 0) - (keys.sKey.isPressed || keys.downArrowKey.isPressed ? 1 : 0));
            if (pan != Vector2.zero) cameraRig.PanBy(pan, dt);
            if (keys.qKey.isPressed) cameraRig.OrbitBy(-75 * dt);
            if (keys.eKey.isPressed) cameraRig.OrbitBy(75 * dt);
            if (!WorldManagementHud.ViewingRooms && keys.fKey.wasPressedThisFrame) cameraRig.ReturnToTarget();
            if (keys.hKey.wasPressedThisFrame) WorldManagementHud.GoToReception();
            if (!WorldManagementHud.ViewingRooms && keys.tabKey.wasPressedThisFrame) SetDirectorMode(!IsDirectorMode);
        }
        return false;
    }

    public static bool TryFindDirectorRoom(Ray ray, int viewedFloor, out RoomSceneBinder selected)
    {
        selected = null;
        if (!TryProjectRayToFloor(ray, FloorMath.BaseYFor(viewedFloor), out var point)) return false;
        float nearest = float.PositiveInfinity;
        foreach (var binder in FindObjectsByType<RoomSceneBinder>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (binder.RoomNumber <= 0 || FloorMath.FloorIndexForY(binder.transform.position.y) != viewedFloor) continue;
            var local = binder.transform.InverseTransformPoint(point);
            if (Mathf.Abs(local.x) > 2.5f || Mathf.Abs(local.z) > 2.5f) continue;
            float distance = local.x * local.x + local.z * local.z;
            if (distance > nearest || (distance == nearest && selected != null && binder.RoomNumber > selected.RoomNumber)) continue;
            nearest = distance;
            selected = binder;
        }
        return selected != null;
    }
}
