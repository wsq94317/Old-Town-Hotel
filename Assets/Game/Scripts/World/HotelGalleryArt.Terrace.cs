using UnityEngine;
using static HotelDetailMesh.Finish;
using Finish = HotelDetailMesh.Finish;

public sealed partial class HotelGalleryArt
{
    // The old reading garden to the west and the tea rooms to the east
    // retain the centre walk and the two existing landmark structures.
    private static void ReadingGarden(HotelDetailMesh b)
    {
        for (int i = 0; i < 3; ++i)
        {
            int sign = i == 2 ? 1 : -1;
            float x = i == 0 ? -19 : -26;
            b.At(x,0,sign*2.94f,sign == 1 ? 0 : 180);
            for (int side = -1; side <= 1; side += 2)
            {
                b.Box(Walnut,1.48f*side,1.04f,.22f,.105f,2.02f,.105f);
                b.Box(Brass,1.48f*side,1.75f,.22f,.155f,.12f,.155f);
                b.Box(Fern,1.45f*side,.37f,.05f,.28f,.52f,.44f,bevel:true);
                for (int n = 0; n < 7; ++n)
                    b.Oval(n%3 == 0 ? Laurel : Fern,1.46f*side + .07f*Mathf.Sin(n*2),.5f + n*.235f,
                        .16f + .09f*Mathf.Cos(n*2),.26f,.44f,.35f,side*32,0,1,6);
            }
            b.Box(Oak,0,2.04f,.22f,3.39f,.18f,.14f);
            for (int n = -4; n <= 4; ++n)
            {
                float u = n*.38f;
                b.Box(Walnut,u,2.16f,.17f,.096f,.093f,1.14f);
                float v = .24f + .12f*Mathf.Sin(n*3+i);
                b.Oval(n%3==0 ? Lime : Fern,u,2.24f,v,.66f,.26f,.77f,sides:7);
                if ((n + i) % 5 == 0) continue;
                for (int k = 0; k < 3; ++k)
                {
                    float d = .22f - k*.05f;
                    b.Oval(k == 2 ? Paper : i == 1 ? Red : Plum,u + .043f*k,2.19f-k*.15f,
                        v-.37f,d,.28f,d,12,0,1,6);
                }
            }
            // On this side of town there is always an unfinished book.
            b.Box(Claret,.56f,.596f,-.06f,.72f,.048f,.49f,-10);
            b.Box(Paper,.4f,.649f,-.08f,.317f,.055f,.438f,-10,-8);
            b.Box(Ivory,.728f,.649f,-.025f,.317f,.055f,.438f,-10,8);
            b.Box(Brass,.67f,.681f,-.082f,.038f,.018f,.47f,-10,8);
        }
    }

    private static void TeaTerrace(HotelDetailMesh b)
    {
        for (int i = 0; i < 3; ++i)
        {
            bool south = i != 2;
            float x = i == 1 ? 26 : 19;
            b.At(x,0,south ? -2.94f : 2.94f,south ? 180 : 0);
            TeaTable(b,.35f,-1.16f);
            b.Box(Red, .66f, .623f, 0, .84f,.109f,.55f,bevel:true);
            b.Box(Claret,-.66f, .623f, 0, .84f,.109f,.55f,bevel:true);
            var p = new Vector3(-.97f,0,-.78f);
            b.Turn(Brass,p,Vector3.up,10,.26f,.13f,.21f,.22f,.047f,.26f,.047f,2.48f,.105f,2.53f,0,2.64f);
            const int panels = 12;
            for (int n = 0; n < panels; n++)
            {
                float a = Mathf.PI * 2 * n / panels;
                float c = Mathf.PI * 2 * (n+1) / panels;
                var start = p + new Vector3(Mathf.Cos(a)*1.24f,2.04f,Mathf.Sin(a)*1.24f);
                var end = p + new Vector3(Mathf.Cos(c)*1.24f,2.04f,Mathf.Sin(c)*1.24f);
                Finish fabric = n%2 == 0 ? Ivory : i == 1 ? Malachite : Red;
                b.Face(fabric,p+Vector3.up*2.49f,end,start);
                var slope = (end-start).normalized;
                b.Turn(fabric,start,slope,5,.054f,0,.054f,(end-start).magnitude);
            }
        }
    }
}
