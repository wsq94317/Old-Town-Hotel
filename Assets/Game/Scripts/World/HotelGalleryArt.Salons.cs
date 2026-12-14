using UnityEngine;
using static HotelDetailMesh.Finish;
using Finish = HotelDetailMesh.Finish;

// Ground-floor salons. Keep the 2.4m runners at z=+12 and z=-12 clear.
// Each salon has one recognisable silhouette and a different furniture plan.
public sealed partial class HotelGalleryArt
{
    private static void Atlas(HotelDetailMesh b, float x, float z, float scale)
    {
        b.At(x, 0, z, -28);
        b.Turn(Walnut, Vector3.zero, Vector3.up, 18, .74f,.04f, .74f,.15f, .31f,.23f,
            .12f,.32f, .12f,.62f, .3f,.76f, 0,.76f);
        b.Loop(Brass, new Vector3(0,.39f,0), .51f,.51f,.042f,flat:true);
        float y = .73f+scale;
        b.Loop(Brass, new Vector3(0,y,0), scale+.12f,scale+.12f,.049f,steps:24);
        b.Loop(Brass, new Vector3(0,y,0), scale+.16f,scale+.16f,.052f,flat:true,steps:24);
        b.At(x,y,z,-28,-18);
        b.Oval(Blue,0,0,0,scale*2,scale*2,scale*2, sides:20);
        for (int i=-1;i<=1;i++)
            b.Loop(GoldThread,new Vector3(0,i*.46f*scale,0),
                (i==0?1:.89f)*scale,(i==0?1:.89f)*scale,.019f,flat:true,steps:24);
        b.Turn(Brass,Vector3.zero,Vector3.up,8,.044f,-scale-.22f,.044f,scale+.22f,0,scale+.22f);
        // A low relief chart on the globe. Each patch follows the sphere.
        Vector3 Globe(float lon, float lat)
        {
            float a=lat*Mathf.Deg2Rad, p=lon*Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(a)*Mathf.Sin(p),Mathf.Sin(a),Mathf.Cos(a)*Mathf.Cos(p))*(scale*1.012f);
        }
        void Island(float lon, float lat, float w, float h, Finish land)
        {
            var centre=Globe(lon,lat);
            Vector3 point(int i)
            {
                float angle=i*Mathf.PI/7;
                float r=.84f+.12f*Mathf.Sin(3*angle+lon)+.13f*Mathf.Cos(5*angle+lat);
                return Globe(lon+w*Mathf.Cos(angle)*r,lat+h*Mathf.Sin(angle)*r);
            }
            for(int i=0;i<14;i++) b.Face(land,centre,point(i),point(i+1));
        }
        for(int i=0;i<3;i++)
        {
            float lon=120*i+6f;
            Island(lon,31,33,21,Lime);
            Island(lon+19,15,18,18,Lime);
            Island(lon+23,-9,18,15,Fern);
            Island(lon+29,-24,13,17,Fern);
            Island(lon+54,-32,11,8,Lime);
            Island(lon-28,41,14,18,Lime);
            Island(lon+51,54,18,11,Ivory);
        }
        b.At(0,0,0);
    }

    private static void SalonChair(HotelDetailMesh b, float x, float z, float yaw, Finish seat)
    {
        b.At(x,0,z,yaw);
        b.Oval(seat,0,.49f,0,.91f,.25f,.85f,exponent:.43f);
        b.Oval(seat,0,1.04f,.34f,.91f,.72f,.22f,exponent:.5f);
        b.Box(GoldThread,0,1.05f,.223f,.12f,.12f,.045f,0,45);
        for(int side=-1;side<=1;side+=2)
        {
            b.Box(Walnut,side*.34f,.65f,.31f,.087f,1.22f,.094f);
            b.Box(Walnut,side*.34f,.24f,-.29f,.084f,.43f,.083f);
        }
        b.At(0,0,0);
    }

    private static void LongTable(HotelDetailMesh b,float x,float z,float length, Finish top)
    {
        b.Box(Walnut,x,.77f,z,length-.13f,.18f,1.43f);
        b.Box(Brass,x,.857f,z,length+.02f,.043f,1.59f);
        b.Box(top,x,.92f,z,length,.105f,1.58f,bevel:true);
        for(int side=-1;side<=1;side+=2)
        {
            float leg=x+side*(length*.5f-.53f);
            b.Box(Walnut,leg,.39f,z,.36f,.66f,.71f);
            b.Box(Oak,leg,.12f,z,.62f,.15f,1.21f);
            b.Box(Brass,leg,.27f,z,.41f,.062f,.78f);
        }
        b.Box(Walnut,x,.33f,z,length-.89f,.17f,.19f);
    }

    private static void OpenFolio(HotelDetailMesh b,float x,float y,float z,float yaw)
    {
        b.At(x,y,z,yaw);
        for(int s=-1;s<=1;s+=2)
        {
            b.Box(Red,.25f*s,.023f,0,.51f,.046f,.67f,0,4*s);
            b.Box(Paper,.239f*s,.066f,0,.45f,.068f,.6f,0,4*s);
            for(int i=0;i<3;i++)
                b.Box(Oak,s*.248f,.104f,-.13f+i*.123f,.28f-i*.03f,.01f,.019f,0,4*s);
        }
        b.Box(Brass,0,.044f,-.1f,.06f,.081f,.68f);
        b.At(0,0,0);
    }

    private static void ReadingSalon(HotelDetailMesh b)
    {
        foreach(float x in new[]{-35f,-31.8f,-28.6f,-18.3f,-15.1f})
        {
            b.Box(Walnut,x,1,18.44f,3.15f,2.08f,.27f);
            Library(b,x,18.13f);
        }
        Carpet(b,Claret,-32,15.49f,10.4f,4.19f);
        LongTable(b,-32,15.52f,7.25f,Oak);
        for(int i=-1;i<=1;i++)
        {
            float x=-32+2.43f*i;
            SalonChair(b,x,14.21f,180-9*i,Green);
            SalonChair(b,x+.28f,16.85f,9-8*i,Green);
            if (i!=1) OpenFolio(b,x,.978f,15.13f,i*12);
            Tea(b,x+.89f,.974f,15.22f);
            b.Box(Claret,x+.17f,1.04f,15.93f,.72f,.135f,.54f,8f*(i+1));
            if (i==1) b.Box(Blue,x+.14f,1.17f,15.91f,.69f,.143f,.53f,-9);
            var foot = new Vector3(x-.79f,.976f,15.54f);
            b.Turn(Brass,foot,Vector3.up,10,.23f,0,.23f,.06f,.034f,.15f,.034f,.64f);
            b.Oval(Green,foot.x,1.65f,foot.z,.72f,.38f,.41f,exponent:.5f);
            b.Box(Opal,foot.x,1.49f,foot.z,.66f,.046f,.37f);
        }
        Lamp(b,-36.68f,16.4f,1.55f);
        Citrus(b,-27.54f,16.58f,2.2f);
        Carpet(b,Malachite,-23.4f,15.75f,5.56f,4.38f);
        Atlas(b,-23.42f,15.75f,1.12f);
        Banquette(b,-16.63f,16.49f,0,Red);
        TeaTable(b,-16.83f,14.95f);
        Lamp(b,-18.58f,16.58f);
        Citrus(b,-13.24f,15.6f,2.1f);
        Carpet(b,Green,-32.87f,8.21f,7.81f,4.34f);
        Banquette(b,-35.33f,8.18f,-90,Claret);
        TeaTable(b,-33.64f,8.18f);
        Banquette(b,-31.84f,8.18f,90,Claret);
        Lamp(b,-30.32f,7.08f);
        Citrus(b,-37.88f,7.13f,1.78f);
        for (int i=0;i<3;i++)
        {
            float x=-26.1f+i*3.1f;
            b.At(x,0,6.49f,180);
            b.Box(Walnut,0,.98f,.28f,3.11f,1.98f,.23f);
            Library(b,0,0);
            b.At(0,0,0);
        }
        Carpet(b,Claret,-22.95f,8.94f,8.7f,2.94f);
        Banquette(b,-25.34f,8.33f,180,Green);
        Banquette(b,-20.74f,8.33f,180,Green);
        TeaTable(b,-23.06f,9.22f);
        Lamp(b,-27.36f,8.17f);
        Carpet(b,Blue,-15.8f,8.47f,4.85f,3.61f);
        LongTable(b,-15.8f,8.15f,2.65f,Walnut);
        OpenFolio(b,-16f,.981f,8.41f,168);
        Tea(b,-14.98f,.977f,7.9f);
        SalonChair(b,-15.8f,9.57f,23,Claret);
        Lamp(b,-17.75f,7.58f);
        Citrus(b,-13.03f,7.66f,1.57f);
    }

    private static void Pastry(HotelDetailMesh b,float x,float y,float z, bool sweet)
    {
        b.Oval(Clay,x,y+.092f,z,.425f,.22f,.27f,0,0,.79f,9);
        if (sweet)
        {
            b.Oval(Paper,x,y+.195f,z,.27f,.106f,.18f,0,0,.8f,8);
            b.Oval(Red,x+.06f,y+.263f,z,.12f,.109f,.12f);
        }
        else for(int i=-1;i<=1;i++)
            b.Oval(GoldThread,x+.103f*i,y+.18f-.016f*Mathf.Abs(i),z,.046f,.052f,.193f,0,30);
    }

    private static void Covers(HotelDetailMesh b,float x,float y,float z,int side, bool sweet)
    {
        b.Turn(Paper,new Vector3(x,y,z),Vector3.up,14,.24f,0,.33f,.075f,.32f,.102f,.18f,.053f,0,.053f);
        Pastry(b,x,y+.061f,z,sweet);
        Tea(b,x-.63f*side,y,z+.14f*side);
        b.Box(Red,x+.45f*side,y+.01f,z,.17f,.022f,.49f);
        b.Box(Brass,x+.45f*side,y+.043f,z,.049f,.041f,.43f);
    }

    private static void Machine(HotelDetailMesh b,float x,float z)
    {
        b.At(x,1.18f,z);
        b.Box(Walnut,0,.12f,0,1.86f,.21f,1.14f,bevel:true);
        b.Box(Malachite,0,.66f,.25f,1.79f,1.31f,.61f,bevel:true);
        b.Box(Red,0,1.21f,-.1f,1.84f,.48f,.94f,bevel:true);
        b.Box(Brass,0,1.42f,-.1f,1.89f,.078f,1);
        for(int s=-1;s<=1;s+=2)
        {
            float p=s*.47f;
            b.Turn(Brass,new Vector3(p,.68f,-.3f),Vector3.up,10,.043f,0,.077f,.14f,.19f,.18f,.19f,.34f);
            b.Turn(Brass,new Vector3(p,1.22f,-.57f),Vector3.back,12,.168f,0,.166f,.047f,0,.047f);
            b.Turn(Ivory,new Vector3(p,1.22f,-.621f),Vector3.back,12,.14f,0,0,0);
            b.Box(Ink,p+.021f,1.248f,-.63f,.021f,.103f,.02f,0,-34);
            Tea(b,p,.226f,-.29f);
            b.Turn(Walnut,new Vector3(p,1.4f,0),Vector3.up,12,.19f,0,.37f,.52f,.34f,.58f,0,.58f);
            b.Turn(Brass,new Vector3(p,1.98f,0),Vector3.up,12,.36f,0,.36f,.04f,0,.04f);
        }
        b.At(0,0,0);
    }

    private static void MorningCafe(HotelDetailMesh b)
    {
        // Counter along the back. Order coffee at the short end, pick up a
        // pastry, then take the tray to a shared table or a banquette.
        for(int i=0;i<4;i++)
        {
            float x=20.75f+i*4.2f;
            b.Box(Walnut,x,.58f,17.76f,4.18f,1.12f,1.48f);
            b.Box(Limestone,x,1.15f,17.76f,4.18f,.153f,1.56f);
            for(int k=-1;k<=1;k++)
            {
                b.Box(Malachite,x+1.37f*k,.6f,16.99f,1.27f,.84f,.093f);
                b.Box(Brass,x+1.37f*k,.93f,16.9f,.35f,.058f,.11f);
            }
        }
        Machine(b,20.18f,17.53f);
        for(int i=0;i<3;i++)
        {
            float x=21.8f+.69f*i;
            for(int k=0;k<4+i;k++)
                b.Turn(Ivory,new Vector3(x,1.22f+.068f*k,17.46f),Vector3.up,12,.23f,0,.32f,.07f,0,.076f);
            Tea(b,x,1.23f,18.12f);
        }
        // Two-tier pâtisserie rack with a striped awning.
        for(int j=0;j<2;j++)
        {
            float y=1.26f+j*.61f;
            b.Box(Brass,26.1f,y,17.68f,4.7f,.06f,1.24f);
            for(int k=0;k<7;k++)
                for(int row=0;row<2;row++)
                    Pastry(b,24.19f+k*.63f,y+.04f,17.42f+.51f*row,(j+row)%2==0);
            b.Box(Brass,23.8f+4.59f*j,2.09f,17.8f,.084f,1.76f,.084f);
        }
        for(int k=0;k<11;k++)
        {
            float x=23.8f+.46f*k;
            Finish shade=k%2==0?Red:Ivory;
            b.Box(shade,x,2.99f,17.6f,.46f,.11f,1.68f);
            b.Oval(shade,x,2.88f,16.82f,.466f,.38f,.14f,exponent:.65f,sides:8);
        }
        for(int k=0;k<3;k++)
        {
            float x=29.41f+k*1.12f;
            b.Turn(Brass,new Vector3(x,1.23f,17.65f),Vector3.up,14,.43f,0,.47f,.12f,
                .4f,.34f,.2f,.43f,.053f,.45f,.062f,.57f,0,.57f);
        }
        for(int k=0;k<2;k++)
        {
            float x=33f+k*1.32f;
            b.Turn(Blue,new Vector3(x,1.23f,17.66f),Vector3.up,10,.23f,0,.22f,.12f,.52f,.42f,0,.4f);
            for(int i=-1;i<=1;i++)
                b.Oval(i==0?Lime:k==0?Clay:Red,x+i*.29f,1.63f+(i==0?.13f:0),17.68f-i*.08f,.36f,.38f,.37f);
        }

        Citrus(b,15.02f,17.16f,2.5f);
        Citrus(b,37.24f,16.06f,2.21f);
        Carpet(b,Green,15.29f,14.99f,4.41f,3.19f);
        Banquette(b,15.51f,15.84f,0,Green);
        TeaTable(b,15.62f,14.37f);
        Lamp(b,13.67f,15.86f);
        Carpet(b,Claret,26.72f,14.87f,15.17f,2.54f);
        for(int i=0;i<5;i++)
            SalonChair(b,20.2f+i*3,16.07f,180+5*(i%3-1),i%2==0?Green:Blue);
        Carpet(b,Green,22.6f,8.46f,10.4f,4.57f);
        LongTable(b,22.7f,8.44f,8.68f,Ivory);
        b.Box(Red,22.7f,.99f,8.44f,8.72f,.028f,.28f);
        for(int i=0;i<4;i++)
        {
            float x=19.57f+2.07f*i;
            for(int s=-1;s<=1;s+=2)
            {
                SalonChair(b,x,8.44f+s*1.39f,s<0?180:0,Green);
                if(i!=1 || s<0) Covers(b,x,.976f,8.44f+s*.435f,s,(i+s)%2==0);
            }
        }
        for(int i=0;i<3;i++)
        {
            float x=i==0?14.44f:30.93f+(i-1)*5.17f;
            Carpet(b,i==0?Claret:Blue,x,8.55f,4.63f,3.81f);
            Banquette(b,x,7.58f,180,i==2?Blue:Green);
            TeaTable(b,x,9.14f);
            if(i==1) SalonChair(b,x+1.38f,9.32f,63,Red);
            else Lamp(b,x+1.67f,7.38f,1.36f);
        }
    }

    private static void BaggageCart(HotelDetailMesh b,float x,float z,float yaw,Finish fabric)
    {
        b.At(x,.04f,z,yaw);
        b.Box(Brass,0,.35f,0,2.27f,.18f,1.28f,bevel:true);
        b.Box(fabric,0,.451f,0,2.16f,.046f,1.17f);
        for (int s=-1;s<=1;s+=2)
        {
            b.Box(Brass,s*1.03f,1.17f,0,.107f,1.49f,.114f);
            for(int d=-1;d<=1;d+=2)
                b.Turn(Ink,new Vector3(s*.87f,.157f,d*.47f),Vector3.forward,10,0,-.07f,.161f,-.07f,.16f,.071f,0,.071f);
        }
        b.Loop(Brass,new Vector3(0,1.9f,0),1.04f,.68f,.076f,arch:true);
        b.Box(Brass,0,2.23f,0,1.81f,.046f,.047f);
        b.Oval(Brass,0,2.69f,0,.3f,.31f,.3f);
        Case(b,-.47f,.47f,.04f,Oak);
        Case(b,.47f,.47f,-.14f,fabric);
        Case(b,-.47f,1.28f,.06f,Green);
        b.At(0,0,0);
    }

    private static void Departures(HotelDetailMesh b)
    {
        // Timetable with a pair of different station clocks.
        b.Box(Oak,24.66f,1.78f,-17.95f,8.7f,3.53f,.53f,bevel:true);
        b.Box(Ink,24.66f,1.44f,-17.62f,8.3f,2.27f,.14f);
        b.Box(Brass,24.66f,3.61f,-17.95f,8.85f,.14f,.74f);
        for(int i=0;i<4;i++)
        {
            float y=.63f+.52f*i;
            b.Box(Brass,24.66f,y-.24f,-17.53f,8.3f,.024f,.06f);
            for(int j=0;j<10;j++)
                b.Box(j<2?GoldThread:j>7?i==1?Red:Fern:Paper,21.27f+.76f*j,
                    y,-17.53f,.59f-.135f*((j*7+i*5)%3),.113f,.037f);
        }
        for(int s=-1;s<=1;s+=2)
        {
            float x=24.66f+s*2.05f;
            b.Turn(Brass,new Vector3(x,3.1f,-17.64f),Vector3.forward,16,0,-.12f,.47f,-.12f,.47f,0);
            b.Turn(Paper,new Vector3(x,3.1f,-17.48f),Vector3.forward,16,.408f,0,0,0);
            b.Box(Ink,x+.09f*s,3.194f,-17.45f,.046f,.31f,.062f,0,-s*45);
            b.Box(Walnut,x,3.01f,-17.45f,.044f,.21f,.031f);
        }
        Carpet(b,Malachite,24.65f,-15.42f,9.67f,3.73f);
        BaggageCart(b,22.42f,-15.38f,19,Red);
        BaggageCart(b,26.45f,-15.59f,-24,Blue);
        Case(b,27.94f,.054f,-14.63f,Claret);
        Citrus(b,30.06f,-17.37f,2.4f);
        Lamp(b,19.65f,-17.16f);
        Carpet(b,Claret,15.55f,-15.81f,6.14f,4.79f);
        Banquette(b,15.7f,-17.08f,180,Green);
        Banquette(b,13.6f,-15.46f,-90,Green);
        TeaTable(b,15.61f,-15.51f);
        Lamp(b,17.99f,-17.55f);
        Case(b,17.44f,.051f,-15,Oak);

        Carpet(b,Green,34.27f,-15.93f,6.91f,4.76f);
        Banquette(b,32.5f,-16.09f,-90,Red);
        Banquette(b,36.08f,-16.09f,90,Red);
        TeaTable(b,34.25f,-16.05f);
        Lamp(b,32.49f,-17.88f);
        Citrus(b,37.84f,-16.22f,1.79f);

        Carpet(b,Blue,16.65f,-8.55f,8.41f,3.62f);
        Banquette(b,14.72f,-7.56f,0,Red);
        Banquette(b,18.62f,-7.56f,0,Red);
        TeaTable(b,16.71f,-9.11f);
        Case(b,14.49f,.049f,-9.36f,Green);
        Lamp(b,16.63f,-7.53f);
        Citrus(b,21.61f,-8.5f,2.07f);
        Carpet(b,Green,25.88f,-8.52f,6.1f,3.88f);
        LongTable(b,25.9f,-8.53f,4.5f,Oak);
        for(int s=-1;s<=1;s+=2)
        {
            SalonChair(b,25.91f+s*1.12f,-7.19f,s*11,Blue);
            OpenFolio(b,25.84f+s*1.32f,.977f,-8.59f,180+s*13);
        }
        b.Box(Paper,25.9f,.98f,-8.54f,1.18f,.033f,1.1f,-11);
        for(int i=-1;i<=1;i++) b.Box(Blue,25.9f+i*.25f,1.003f,-8.54f,.17f,.01f,.71f,-11);
        // Cases behind the counter. The central walkway is always free.
        for(int j=0;j<2;j++)
        {
            float y=.19f+1.18f*j;
            b.Box(Walnut,34.05f,y,-7.53f,7.83f,.147f,1.28f);
            for(int i=0;i<7-j;i++)
                Case(b,30.86f+1.056f*i,y+.08f,-7.45f,i%3==0?Blue:i%2==0?Oak:Red);
        }
        for(int i=-1;i<=1;i++)
            b.Box(Brass,34.05f+i*3.87f,1.31f,-7.46f,.107f,2.58f,.14f);
        b.Box(Brass,34.05f,2.61f,-7.51f,7.89f,.147f,1.32f);
        BaggageCart(b,35.2f,-9.53f,8,Blue);
        Case(b,31.64f,.05f,-9.17f,Oak);
    }
}
