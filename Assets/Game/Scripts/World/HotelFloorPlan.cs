using UnityEngine;

/// <summary>The shared architectural grid. Every floor, room and map uses these coordinates.</summary>
public static class HotelFloorPlan
{
    public const int Revision=1;
    private static HotelScale _scale;
    public static HotelScale Scale => Application.isPlaying ? _scale : HotelScale.Classic;
    public static bool Compact => HotelGrowth.IsCompact(Scale);
    public static int Floors => HotelGrowth.Floors(Scale);
    public static int GuestFloors => HotelGrowth.GuestFloors(Scale);
    public static int KeysPerFloor => HotelGrowth.RoomsPerFloor(Scale);
    public static float Width => Compact ? Scale == HotelScale.Courtyard ? 55 : 30 : 86;
    public static float Depth => Compact ? 16 : 40;
    public const float WingCorridorZ = 12, OuterGalleryX = 41;
    public static float LiftX => Compact ? Width * .5f - 1.6f : 9.3f;
    public static float LandingX => LiftX - 1.7f;
    public static Vector3 Entrance => new Vector3(0, 0, .8f - Depth * .5f);
    public static Vector3 Linen => Compact ? new Vector3(LiftX - .7f, 0, 4.9f) : new Vector3(-6.5f, 0, 8);
    public static Vector2 Max => new Vector2(Width / 2 - 1, Depth / 2 - 1);
    public static Vector2 Min => -Max;
    public static bool HasRoom(int number) => HotelGrowth.Contains(Scale, number);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset() => _scale = HotelScale.Classic;
    internal static void Select(HotelScale size) => _scale = size;
    public readonly struct RoomPose
    {
        public readonly Vector3 Centre, Outward;
        public readonly int Wing;
        public Vector3 Door=>Centre-Outward*2.5f;
        public RoomPose(Vector3 centre,Vector3 outward,int wing){Centre=centre;Outward=outward;Wing=wing;}
    }
    public static RoomPose Room(int number)
    {
        int n=Mathf.Clamp(number%100,1,50)-1;
        float y=FloorMath.BaseYFor(Mathf.Clamp(number/100-1,1,2));
        if (Compact)
        {
            // A single double-loaded gallery with a service bay at the east end.
            int pair = n / 2;
            float x = Width * .5f - 7.5f - pair * 5;
            float z = n % 2 == 0 ? 4 : -4;
            return new RoomPose(new Vector3(x, y, z), z > 0 ? Vector3.forward : Vector3.back, n % 2);
        }
        if(n>=48)return new RoomPose(new Vector3(n==48?37.5f:-37.5f,y,0),n==48?Vector3.left:Vector3.right,4);
        int wing=n/12,slot=n%12;
        float side=wing%2==0?-1:1,corridor=wing<2?WingCorridorZ:-WingCorridorZ,outward=slot%2==0?1:-1;
        return new RoomPose(new Vector3(side*(12.5f+slot/2*5),y,corridor+outward*4),Vector3.forward*outward,wing);
    }
    public static string WingName(int number,bool chinese)
    {
        int wing=Room(number).Wing;
        if (Compact) return wing == 1 ? (chinese ? "花园侧" : "Garden side")
            : (chinese ? "老街侧" : "Street side");
        return chinese?new[]{"西北翼 A","东北翼 B","西南翼 C","东南翼 D","庭院端厅"}[wing]
            :new[]{"Northwest A","Northeast B","Southwest C","Southeast D","Garden ends"}[wing];
    }
    public static float LocalDoorSide(Transform room)
    {var wall=room.Find("Wall_Corr_L");return wall!=null?Mathf.Sign(wall.localPosition.z):(room.localPosition.z>=0?-1:1);}
    // Match the default portrait overview (yaw 90): east at the top, north on the left.
    public static Vector2 MapPoint(Vector3 world)=>new Vector2(.5f-world.z/Depth,.5f+world.x/Width);
    public static bool InCourtyard(Vector3 p)=>!Compact && Mathf.Abs(p.x)>10&&Mathf.Abs(p.x)<35&&Mathf.Abs(p.z)<5.5f;
    public static Vector3 MigrateLegacyPoint(Vector3 point)
    {
        int floor=FloorMath.FloorIndexForY(point.y);
        if(floor!=1&&floor!=2)return new Vector3(Mathf.Clamp(point.x,-42,42),point.y,Mathf.Clamp(point.z,-19,19));
        int best=(floor+1)*100+1;float distance=float.MaxValue;
        for(int n=1;n<=50;n++){
            Vector2 old;
            if(n<=4)old=new Vector2(-7.5f+(n-1)*5,4);
            else if(floor==1&&n<=8)old=new Vector2(-7.5f+(n-5)*5,-4);
            else if(floor==1&&n<=12)old=new Vector2(n%2==1?-12.5f:-17.5f,n<=10?4:-4);
            else if(floor==2&&n<=6)old=new Vector2(-12.5f-(n-5)*5,4);
            else if(floor==2&&n<=12)old=new Vector2(-17.5f+(n-7)*5,-4);
            else old=new Vector2(-22.5f-((n-13)/2)*5,n%2==1?4:-4);
            float d=(old-new Vector2(point.x,point.z)).sqrMagnitude;
            if(d<distance){distance=d;best=(floor+1)*100+n;}
        }
        return Room(best).Door-Room(best).Outward;
    }
}
