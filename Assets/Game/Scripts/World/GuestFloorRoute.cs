using System.Collections.Generic;
using UnityEngine;

// The floor mesh does not enforce room privacy. Constrain each same-storey
// guest journey to the runner, the ends of the gallery and its own threshold.
// The agent keeps walking on the existing NavMesh between these points.
public sealed class GuestFloorRoute
{
    private readonly List<Vector3> _points = new List<Vector3>(8);
    public IReadOnlyList<Vector3> Points => _points;
    public int CardStop { get; private set; } = -1;

    private readonly struct Landing
    {
        public readonly int Number;
        public readonly HotelFloorPlan.RoomPose Room;
        public readonly Vector3 Lane;
        public readonly bool InWing, Gallery;

        public Landing(int floor, Vector3 position)
        {
            Number = 0;
            Room = default;
            Lane = position;
            Gallery = InWing = false;
            if (!HotelFloorPlan.Compact && Mathf.Abs(position.x) < 10f) return; // Central hall, including the lift.
            for (int i = 1; i <= HotelFloorPlan.KeysPerFloor; ++i)
            {
                int number = (floor + 1) * 100 + i;
                var room = HotelFloorPlan.Room(number);
                if (Mathf.Abs(position.x - room.Centre.x) >= 2.5f ||
                    Mathf.Abs(position.z - room.Centre.z) >= 2.5f) continue;
                Number = number;
                Room = room;
                Gallery = room.Wing == 4;
                InWing = true;
                // Outward points from the corridor into the room on this grid.
                Lane = room.Door - room.Outward * (Gallery ? 1f : 1.5f);
                return;
            }

            // A checkout, outing or queue change can interrupt a walk mid-corridor.
            if (HotelFloorPlan.Compact) return;
            Gallery = Mathf.Abs(position.x) >= 40f && Mathf.Abs(position.z) < HotelFloorPlan.WingCorridorZ;
            InWing = Gallery || Mathf.Abs(Mathf.Abs(position.z) - HotelFloorPlan.WingCorridorZ) <= 1.5f;
            if (Gallery)
                Lane = new Vector3(Mathf.Sign(position.x) * HotelFloorPlan.OuterGalleryX, position.y, position.z);
            else if (InWing)
                Lane = new Vector3(position.x, position.y, Mathf.Sign(position.z) * HotelFloorPlan.WingCorridorZ);
        }
    }

    public void Build(Vector3 start, Vector3 target)
    {
        _points.Clear();
        CardStop = -1;
        int floor = FloorMath.FloorIndexForY(start.y);
        if ((floor == 1 || floor == 2) && floor == FloorMath.FloorIndexForY(target.y))
        {
            var from = new Landing(floor, start);
            var to = new Landing(floor, target);
            if ((from.InWing || to.InWing) && (from.Number == 0 || from.Number != to.Number))
            {
                if (from.Number != 0 && Vector3.Dot(start - from.Room.Door, from.Room.Outward) > 1.1f)
                    Add(from.Room.Door + from.Room.Outward); // Align on the inside before leaving.
                if (from.InWing && (from.Lane - start).sqrMagnitude > .04f) Add(from.Lane);
                if (!HotelFloorPlan.Compact) Connect(from, to);
                if (to.InWing) Add(to.Lane);
                else if (FloorNavigator.StairsRegistered && (target - FloorNavigator.StairPadOf(floor)).sqrMagnitude < .25f)
                    Add(FloorNavigator.StairExitOf(floor)); // Approach the lift through its open face.
                if (to.Number != 0)
                {
                    // Inside the 90 cm sensor on the corridor side, clear of the door swing.
                    Add(to.Room.Door - to.Room.Outward * .55f);
                    CardStop = _points.Count - 1;
                }
            }
        }
        Add(target);
    }

    private void Connect(Landing from, Landing to)
    {
        Vector3 a = from.Lane, b = to.Lane;
        if (from.Gallery && to.Gallery && a.x == b.x) return;
        // The two end rooms open to the outside galleries, across a light
        // well from the lift. Join them at a runner, never across the void.
        if (from.Gallery)
        {
            a.z = Runner(to.InWing && !to.Gallery ? b.z : a.z);
            Add(a);
        }
        if (to.Gallery) b.z = Runner(from.InWing ? a.z : b.z);

        if (!from.InWing || !to.InWing)
        {
            Vector3 wing = from.InWing ? a : b;
            // Turn in the hall before the structural columns, avoiding the
            // linen room on the west and the plant at (5, 8) on the east.
            Add(new Vector3(wing.x > 0 ? 7.6f : -2.8f, wing.y, wing.z));
        }
        else if (a.z != b.z)
        {
            float end = HotelFloorPlan.OuterGalleryX;
            float cross = a.x * b.x > 0 && Mathf.Abs(a.x) + Mathf.Abs(b.x) > end ? Mathf.Sign(a.x) * end : 0;
            Add(new Vector3(cross, a.y, a.z));
            Add(new Vector3(cross, a.y, b.z));
        }
        if (to.Gallery) Add(b);
    }

    private static float Runner(float z) => (z < 0 ? -1 : 1) * HotelFloorPlan.WingCorridorZ;

    private void Add(Vector3 point)
    {
        if (_points.Count == 0 || (_points[_points.Count - 1] - point).sqrMagnitude > .01f)
            _points.Add(point);
    }
}
