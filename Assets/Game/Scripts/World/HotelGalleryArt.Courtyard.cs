using UnityEngine;
using static HotelDetailMesh.Finish;
using static CourtyardAmenities;

// Two different destinations on each side of the original service core.
// Leave a clear central aisle all the way from the lift to the west wall.
public sealed partial class HotelGalleryArt
{
    private void AmenityFloor(Transform parent, bool dining)
    {
        Batch(parent, "WindowArcade", b =>
        {
            for (int i = -7; i <= 7; ++i) Fanlight(b, i*3.43f, 7.77f, 0);
            for (int side = -1; side <= 1; side+=2)
            {
                Partition(b, side*9.79f, North,90,5.65f);
                Partition(b, side*9.79f, South,90,5.54f);
                Citrus(b, side*26.02f, 6.79f, 1.56f);
                Citrus(b, side*26.02f,-6.79f, 1.39f);
                Lamp(b, side*9.79f, 1.61f, 1.47f);
                Lamp(b, side*9.79f,-1.61f, 1.47f);
                b.Inlay(Walnut,0,.034f,side*6.45f,18.76f,.24f);
                b.Inlay(Brass,0,.037f,side*6.45f,18.76f,.048f);
            }
            Carpet(b,Green, 16.14f,0,13.77f,2.29f);
            Carpet(b,dining ? Claret : Green,-17.21f,0,15.53f,2.29f);
        },reuse:false);
        if (dining)
        {
            Batch(parent,"LongSupper",Banquet,West,South,shadows:true);
            Batch(parent,"CoffeeCounter",CoffeeBar,East,North+.39f,shadows:true);
            for (int i=-1;i<=1;i++)
            {
                Batch(parent,"WindowTable",WindowTable,West + i*4.22f,North+.27f,reuse:true,shadows:true);
                Batch(parent,"CafeTable",CafeTable,East + i*4.06f,South,reuse:true,shadows:true);
            }
        }
        else
        {
            Batch(parent,"MovementStudio",BarreStudio,West,shadows:true);
            Batch(parent,"ChangingRoom",ChangingRoom,East,shadows:true);
            Batch(parent,"SpinFloor",b=>Carpet(b,Blue,0,0,12.34f,4.74f),East,South);
            for (int i=-2;i<=2;i++) Batch(parent,"SpinClass",SpinBike,East+i*2.31f,South,reuse:true,shadows:true);
        }
        Batch(parent,"LinenPress",b=>AmenityLinen(b,dining),West-7.02f,0,-90,shadows:true);
    }

    private static void Banquet(HotelDetailMesh b)
    {
        Carpet(b,Claret,0,0,13.61f,5.21f);
        LongTable(b,0,0,10.21f,Walnut);
        b.Box(Ivory,0,.981f,0,10.04f,.019f,1.535f);
        b.Box(Green,0,.999f,0,10.15f,.019f,.316f);
        for(int i=-2;i<=2;i++)
        {
            float x=i*2.01f;
            for(int s=-1;s<=1;s+=2)
            {
                SalonChair(b,x,s*1.219f,s<0 ? 180 : 0, Green);
                Covers(b,x,1.002f,s*.439f,s,(i+s)%2==0);
            }
        }
        for(int i=-3;i<=3;i+=2)
            Bouquet(b,new Vector3(i,1.01f,0),.75f);
        Lamp(b,5.71f,-.21f,1.5f);
        Lamp(b,-5.71f,-.21f,1.5f);
    }

    private static void WindowTable(HotelDetailMesh b)
    {
        Carpet(b,Green,0,0,3.98f,4.81f);
        Banquette(b,0,1.15f,0,Red);
        TeaTable(b,0,-.01f);
        SalonChair(b,0,-1.27f,180,Red);
    }

    private static void CafeTable(HotelDetailMesh b)
    {
        Carpet(b,Claret,0,0,3.91f,4.71f);
        Banquette(b,-1.063f,0,-90,Green);
        TeaTable(b,.175f,0);
        SalonChair(b,1.287f,0,90,Green);
    }

    private static void CoffeeBar(HotelDetailMesh b)
    {
        Carpet(b,Green,0,0,12.37f,4.72f);
        b.Box(Walnut,0,.57f,0,10.22f,1.07f,1.23f);
        b.Box(Malachite,0,.62f,-.61f,10.157f,.854f,.11f);
        b.Box(Brass,0,.17f,-.695f,10.22f,.078f,.067f);
        for(int i=-6;i<=6;i++)
            b.Box(Oak,.796f*i,.61f,-.683f,.077f,.82f,.061f);
        b.Box(Travertine,0,1.127f,0,10.42f,.11f,1.54f,bevel:true);
        Machine(b,2.95f,0);
        Bouquet(b,new Vector3(4.61f,1.19f,.24f),.95f);
        for(int k=0;k<2;k++)
        {
            float x=-3.18f+2.77f*k;
            for(int i=0;i<2;++i)
            {
                float y=1.222f+i*.484f;
                b.Box(Brass,x,y,0,2.58f,.066f,1.12f);
                b.Box(Paper,x,y+.032f,0,2.49f,.027f,1.07f);
                for(int a=-1;a<=1;a++) for(int d=-1;d<=1;d+=2)
                    Pastry(b,x+.738f*a,y+.044f,d*.273f,k==i);
            }
            foreach (int s in new[] {-1,1})
                b.Box(Brass,x+s*1.249f,1.473f,0,.073f,.548f,.179f);
        }
        Tea(b,1.41f,1.183f,-.211f);
        Lamp(b,-5.56f,.32f);
    }

    private static void AmenityLinen(HotelDetailMesh b,bool dining)
    {
        b.Box(Walnut,0,.95f,0,4.79f,1.87f,.84f);
        b.Box(Malachite,0,1.02f,-.429f,4.62f,1.74f,.042f);
        b.Box(Brass,0,1.87f,0,4.92f,.057f,.986f);
        for(int i=0;i<3;++i)
        {
            float y=.226f+i*.53f;
            b.Box(Oak,0,y,-.23f,4.75f,.079f,1.16f);
            for(int n=-1;n<=1;++n)
            {
                if (dining && n!=0)
                    b.Turn(Paper,new Vector3(n*1.38f,y+.04f,-.58f),Vector3.up,14,.25f,0,.32f,.1f,
                        .26f,.119f,.32f,.172f,.255f,.204f,.32f,.257f,0,.257f);
                else Towels(b,1.36f*n,y+.04f,-.535f,i==1 ? 2 : 3);
            }
        }
    }

    private static void BarreStudio(HotelDetailMesh b)
    {
        Carpet(b, Green,0,North,13.55f,4.93f);
        Carpet(b, Blue,0,South,13.55f,4.62f);
        b.Box(Oak,0,1.17f,6.72f,12.23f,.131f,.14f,bevel:true);
        for(int i=-2;i<=2;i++)
        {
            float x=2.31f*i;
            b.Box(Brass,x,.592f,6.72f,.076f,1.185f,.077f);
            b.Box(Walnut,x,.114f,6.72f,.315f,.22f,.338f);
            for(int side=-1;side<=1;side+=2)
            {
                float z=side*3.846f;
                b.Box(i%2==0?Ivory:Claret,x,.074f,z,1.34f,.052f,3.2f,bevel:true);
                b.Box(GoldThread,x,.105f,z+1.28f,1.34f,.01f,.041f);
                b.Box(GoldThread,x,.105f,z-1.28f,1.34f,.01f,.041f);
                b.Turn(i%2==0?Red:Green,new Vector3(x,.268f,z+1.54f),
                    Vector3.right,12,0,-.67f,.163f,-.668f,.163f,.668f,0,.67f);
            }
            b.Oval(i%2==0?Green:Red,x,.611f,-6.68f,1.113f,1.115f,1.113f,sides:16);
        }
        foreach(int d in new[]{1,-1})
            b.Box(Brass,0,.261f,-6.68f+d*.473f,10.18f,.105f,.111f);
        b.Box(Oak,0,.106f,-6.68f,10.18f,.119f,.93f);
    }

    private static void ChangingRoom(HotelDetailMesh b)
    {
        Carpet(b,Green,0,North,12.32f,4.819f);
        b.Box(Walnut,0,1.238f,6.872f,11.58f,2.435f,.91f);
        for(int i=0;i<14;i++)
        {
            float x=(i-6.5f)*.816f;
            b.Box(i%2==0?Oak:Malachite,x,1.28f,6.394f,.761f,2.184f,.084f,bevel:true);
            b.Box(Brass,x+.24f,1.17f,6.301f,.057f,.278f,.106f);
            for(int j=0;j<3;j++)
                b.Box(Walnut,x,2.11f-j*.075f,6.339f,.415f,.025f,.026f);
        }
        b.Box(Brass,0,2.447f,6.835f,11.67f,.067f,.981f);
        for(int s=-1;s<=1;s+=2)
        {
            float x=s*2.38f;
            b.Box(Oak,x,.477f,North,4.16f,.14f,.95f,bevel:true);
            foreach (int k in new[] {-1,1})
                b.Box(Walnut,x+k*1.69f,.245f,North,.22f,.416f,.708f);
            Towels(b,x+s*1.32f,.55f,North,2);
        }
    }

    private static void SpinBike(HotelDetailMesh b)
    {
        // Fixed feet, flywheel, saddle, cranks and a raised handlebar.
        b.Box(Ink,0,.21f,0,.191f,.156f,1.95f);
        for (int side=-1;side<=1;side+=2)
        {
            b.Box(Walnut,0,.133f,side*.864f,.982f,.124f,.198f,bevel:true);
            b.Box(Brass,0,.379f,side*.645f,.129f,.468f,.167f);
        }
        b.Turn(Ink,new Vector3(0,.621f,.521f),Vector3.right,20,
            0,-.097f,.412f,-.097f,.459f,-.048f,.459f,.048f,.412f,.097f,0,.097f);
        b.Turn(Red,new Vector3(0,.621f,.521f),Vector3.right,20,0,-.101f,.352f,-.101f,.352f,.101f,0,.101f);
        b.Box(Brass,0,.666f,-.11f,.173f,.168f,1.484f);
        b.Box(Brass,0,.879f,-.611f,.118f,.678f,.16f);
        b.Oval(Claret,0,1.26f,-.612f,.49f,.201f,.597f,exponent:.57f);
        b.Box(Oak,0,1.054f,.832f,.113f,.876f,.153f);
        b.Box(Ink,0,1.462f,.817f,.935f,.109f,.118f,bevel:true);
        b.Box(Malachite,0,1.53f,.82f,.328f,.209f,.14f);
        b.Turn(Brass,new Vector3(0,.623f,-.113f),Vector3.right,12,0,-.22f,.098f,-.22f,.098f,.22f,0,.22f);
        for(int s=-1;s<=1;s+=2)
        {
            b.Box(Ink,s*.207f,.62f+.121f*s,-.113f,.065f,.298f,.076f);
            b.Box(Oak,s*.319f,.62f+.231f*s,-.113f,.233f,.054f,.184f);
            b.Box(Ink,s*.437f,1.466f,.72f,.122f,.119f,.407f,bevel:true);
        }
    }
}
