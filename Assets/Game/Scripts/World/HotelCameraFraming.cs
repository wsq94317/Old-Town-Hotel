using UnityEngine;

/// <summary>Orthographic framing in screen pixels. The camera still renders behind the overlay.</summary>
public static class HotelCameraFraming
{
    // 5 m square rooms. Include wall caps, light fixtures and the floor outline.
    public static readonly Vector3 RoomSize = new Vector3(5.24f, 2.9f, 5.24f);
    public static readonly Vector3 FloorSize = new Vector3(HotelFloorPlan.Width + 1, 3.2f, HotelFloorPlan.Depth + 1);
    public const float OverviewPitch = 82f;

    public static Rect VisibleArea(Rect screen, Rect usable)
    {
        float left = Mathf.Max(usable.xMin, screen.xMin);
        float right = Mathf.Min(usable.xMax, screen.xMax);
        float bottom = Mathf.Max(usable.yMin, screen.yMin);
        float top = Mathf.Min(usable.yMax, screen.yMax);
        return right - left > 1 && top - bottom > 1
            ? Rect.MinMaxRect(left, bottom, right, top) : screen;
    }

    public static float OverviewYaw(Rect visible) => visible.width >= visible.height ? 0 : 90;

    // The lintel, brass lights and corridor edge project beyond the footprint on the near side.
    public static Rect RoomArea(Rect visible)
    {
        visible.yMin += visible.height * .065f;
        return visible;
    }

    public static float RoomYaw(int number)
    {
        // Look from the corridor towards the window for each wing, including both east/west end rooms.
        var inward = HotelFloorPlan.Room(number).Outward;
        return Mathf.Repeat(Mathf.Atan2(inward.x, inward.z) * Mathf.Rad2Deg, 360f);
    }

    public static float SizeFor(Vector3 box, Quaternion view, float pixelHeight, Rect visible)
    {
        // The projected span of an axis-aligned box is the sum of its three projected axes.
        float width = ProjectedSize(box, view * Vector3.right);
        float height = ProjectedSize(box, view * Vector3.up);
        return .53f * pixelHeight * Mathf.Max(width / Mathf.Max(1, visible.width),
                                              height / Mathf.Max(1, visible.height));
    }

    private static float ProjectedSize(Vector3 box, Vector3 axis) =>
        box.x * Mathf.Abs(axis.x) + box.y * Mathf.Abs(axis.y) + box.z * Mathf.Abs(axis.z);

    public static Vector3 CameraOffset(Quaternion view, float zoom, Rect screen, Rect visible)
    {
        var shift = (screen.center - visible.center) * (2f * zoom / Mathf.Max(1, screen.height));
        return view * new Vector3(shift.x, shift.y, -Mathf.Max(22f, zoom * 2f));
    }

    /// <summary>Offset of a screen point from the pivot on the horizontal floor plane.</summary>
    public static Vector3 FloorOffset(Vector2 point, Vector2 centre, float pixelHeight, float zoom, float yaw, float pitch)
    {
        Vector2 delta = (point - centre) * (2f * zoom / Mathf.Max(1, pixelHeight));
        float sin = Mathf.Max(.1f, Mathf.Sin(pitch * Mathf.Deg2Rad));
        return Quaternion.Euler(0, yaw, 0) * new Vector3(delta.x, 0, delta.y / sin);
    }
}
