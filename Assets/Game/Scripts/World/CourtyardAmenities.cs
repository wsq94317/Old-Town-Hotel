using UnityEngine;
using Unity.AI.Navigation;

// Keep the routes, bake and furniture on the same floor plan. Coordinates
// here are local to each level. Day visitors use the real lift at the east end.
internal static class CourtyardAmenities
{
    internal const float West = -18.55f, East = 17.36f;
    internal const float North = 4.36f, South = -4.24f;
    internal static bool OnFloor(int floor) => HotelFloorPlan.Scale == HotelScale.Courtyard
        && (floor == FacilitySystem.RestaurantFloor || floor == FacilitySystem.GymFloor);

    private static readonly Vector3[] Supper = Points(FacilitySystem.RestaurantFloor,
        new Vector2(15.8f, 2.71f), new Vector2(21.38f,-2.2f),
        new Vector2(4.39f, 1.9f), new Vector2(-.29f, 1.83f),
        new Vector2(-5.42f,-2.17f), new Vector2(-14.76f,1.66f),
        new Vector2(-18.6f,-1.27f), new Vector2(-23.57f,1.69f));
    private static readonly Vector3[] Fitness = Points(FacilitySystem.GymFloor,
        new Vector2(13.22f,2.55f), new Vector2(20.2f,-1.54f),
        new Vector2(-3.26f,-2.95f), new Vector2(5.18f,.74f),
        new Vector2(-15.96f, 2.38f), new Vector2(-20.16f,-3.81f),
        new Vector2(-22.06f, .2f));
    private static Vector3[] Points(int floor,params Vector2[] local)
    {
        var result = new Vector3[local.Length];
        for (int i = 0; i < local.Length; i++)
            result[i] = new Vector3(local[i].x,FloorMath.BaseYFor(floor),local[i].y);
        return result;
    }

    internal static Vector3[] Destinations(int floor) => floor == FacilitySystem.GymFloor ? Fitness : Supper;

    internal static void LayOut(Transform floor, int level)
    {
        var host = HotelCharacterArt.Joint(floor,"CourtyardAmenities",Vector3.zero);
        void Footprint(string name,float x,float z,float width,float depth)
        {
            var volume = HotelCharacterArt.Joint(host,name,new Vector3(x,0,z))
                .gameObject.AddComponent<NavMeshModifierVolume>();
            volume.center = new Vector3(0,.42f,0);
            volume.size = new Vector3(width,1.27f,depth);
            volume.area = 1;
        }
        foreach (int side in new[] { -1,1 })
        {
            Footprint("Screen",side * 9.79f, North, .27f, 5.65f);
            Footprint("Screen",side * 9.79f, South, .27f, 5.54f);
            Footprint("Tree",side * 26.02f, 6.79f, 1.27f, 1.18f);
            Footprint("Tree",side * 26.02f,-6.79f,1.27f,1.18f);
        }
        if (level == FacilitySystem.RestaurantFloor)
        {
            Footprint("Banquet",West,South,10.19f,3.36f);
            for (int i = -1; i <= 1; ++i)
            {
                Footprint("Booth",West + i*4.22f,North+.27f,3.13f,3.31f);
                Footprint("Bistro",East + i*4.06f,South,3.26f,2.52f);
            }
            Footprint("Coffee",East,North+.39f,10.58f,1.71f);
            Footprint("Sideboard",West-7.02f,0,1.22f,4.93f);
            Footprint("ChefStation",6.7f,.2f,.77f,1.65f);
        }
        else
        {
            Footprint("Barre",West,6.75f,12.42f,.46f);
            Footprint("Linen",West-7.02f,0,1.22f,5.21f);
            Footprint("BallRack",West,-6.72f,10.04f,1.31f);
            Footprint("Lockers",East,6.91f,11.85f,1.17f);
            Footprint("Bench",East,4.36f,9.18f,.98f);
            Footprint("Bikes",East,South,10.45f,2.56f);
        }
    }
}
