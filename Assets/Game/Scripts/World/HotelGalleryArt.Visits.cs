using UnityEngine;
using static HotelDetailMesh.Finish;

public sealed partial class HotelGalleryArt
{
    internal static string VisitPropName(GuestComfort kind) => "Status_GuestService_" + kind;

    // A guest puts away their own loose items to use the bed tray. A folding
    // table with their luggage stays where it was. No new furnishing slot,
    // pathfinding obstacle or checkout job is created.
    private static void SetVisitProp(Transform bed,GuestComfort kind)
    {
        var prop = ReusableScene(bed,VisitPropName(kind), b =>
        {
            if (kind == GuestComfort.Linen)
            {
                b.Oval(Blue,0,.085f,0,.98f,.183f,.593f,exponent:.32f,sides:16);
                for (int i=0; i<2; ++i)
                {
                    b.Oval(Paper,0,.187f+i*.109f,0,.924f,.121f,.567f,exponent:.34f,sides:16);
                    b.Box(GoldThread,0,.197f+i*.109f,-.285f,.873f,.021f,.018f);
                }
                b.Oval(Ivory,0,.445f,0,.865f,.251f,.605f,exponent:.56f,sides:20);
                // Wrap a narrow sash around the pillow's curved top.
                var edge = Vector3.right * .149f;
                var last = new Vector3(-.0745f,.339f,-.27f);
                foreach (var point in new[] {
                    new Vector2(.38f,-.303f),new Vector2(.445f,-.311f),
                    new Vector2(.51f,-.303f),new Vector2(.542f,-.28f),
                    new Vector2(.562f,-.232f),new Vector2(.575f,-.162f),
                    new Vector2(.579f,0),new Vector2(.575f,.162f),
                    new Vector2(.562f,.232f),new Vector2(.542f,.28f),
                    new Vector2(.51f,.303f),new Vector2(.445f,.311f),
                    new Vector2(.38f,.303f),new Vector2(.339f,.27f)
                })
                {
                    var next = new Vector3(last.x,point.x,point.y);
                    b.Face(Green,last,next,last+edge);
                    b.Face(Green,next,next+edge,last+edge);
                    last = next;
                }
                for (int s=-1; s<=1; s+=2)
                    b.Oval(Green,.082f*s,.601f,-.104f,.168f,.067f,.119f,10*s);
                b.Oval(Brass,0,.62f,-.104f,.095f,.069f,.095f);
                return;
            }

            if (kind == GuestComfort.Towels)
            {
                Towels(b,0,-.014f,0,2);
                for (int s=-1; s<=1; s+=2)
                {
                    var p = new Vector3(s*.194f,.459f,0);
                    b.Turn(Ivory,p,Vector3.forward,16,0,-.334f,.17f,-.334f,.185f,-.306f,.185f,.30f,.168f,.333f,0,.333f);
                    b.Turn(Green,p,Vector3.forward,16,.187f,-.059f,.187f,.083f);
                    b.Turn(GoldThread,p,Vector3.forward,16,.191f,-.011f,.191f,.031f);
                    b.Turn(Paper,p,Vector3.forward,14,.074f,-.344f,.092f,-.34f,.097f,-.334f);
                }
                return;
            }

            // Walnut lap desk with brass catches and a removable felt liner.
            for (int s=-1;s<=1;s+=2)
            {
                b.Box(Oak,s*.486f,.087f,0,.086f,.227f,.483f,bevel:true);
                b.Box(Brass,s*.486f,.062f,0,.102f,.036f,.496f);
                b.Box(Brass,0,.213f,s*.334f,1.204f,.053f,.053f);
            }
            b.Box(Walnut,0,.181f,0,1.247f,.096f,.731f,bevel:true);
            b.Inlay(kind==GuestComfort.Desk ? Green : Red,0,.232f,0,1.143f,.602f);
            if (kind == GuestComfort.Tea)
            {
                Tea(b,.326f,.243f,-.092f);
                var pot = new Vector3(-.208f,.24f,.04f);
                b.Turn(Malachite,pot,Vector3.up,16,.102f,0,.172f,.036f,.21f,.161f,.171f,.294f,.112f,.332f);
                b.Turn(Brass,pot,Vector3.up,16,.16f,.293f,.16f,.32f,.056f,.355f,.042f,.401f,0,.407f);
                b.Loop(Brass,pot+new Vector3(-.185f,.188f,0),.103f,.119f,.023f,steps:14);
                b.Turn(Malachite,pot+new Vector3(.136f,.137f,0),new Vector3(.774f,.633f,0),10,.084f,0,.041f,.274f);
                b.Oval(GoldThread,.307f,.267f,.206f,.194f,.059f,.113f,sides:8);
                return;
            }

            var lamp = new Vector3(.389f,.239f,.118f);
            b.Turn(Brass,lamp,Vector3.up,12,.147f,0,.144f,.041f,.032f,.081f,.023f,.381f,.081f,.42f);
            b.Turn(Green,lamp,Vector3.up,16,.159f,.33f,.109f,.479f,0,.483f);
            b.Turn(Opal,lamp,Vector3.up,16,0,.321f,.158f,.321f,.158f,.344f);
            b.Oval(Brass,.389f,.734f,.118f,.06f,.052f,.06f);
            b.Box(Claret,-.153f,.271f,0,.715f,.06f,.523f,5,bevel:true);
            b.Box(Paper,-.154f,.312f,0,.658f,.026f,.487f,5);
            b.Box(Blue,-.251f,.335f,.094f,.355f,.011f,.067f,5);
            for (int i=0;i<4;++i)
                b.Box(Ink,-.191f,.336f,.022f-i*.046f,.471f-i*.071f,.013f,.012f,5);
            b.Box(Brass,.158f,.355f,-.058f,.034f,.032f,.413f,-21);
            b.Box(Ink,.111f,.355f,.071f,.043f,.042f,.151f,-21);
        });
        prop.localPosition = new Vector3(0,.741f,-.473f);
        prop.gameObject.SetActive(true);
    }
}
