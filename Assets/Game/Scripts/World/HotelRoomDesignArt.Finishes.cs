using UnityEngine;
using static HotelDetailMesh.Finish;

public static partial class HotelRoomDesignArt
{
    // The same window location and floor inlays are used in the studio and
    // after installation. Neither the plan's occupied cells nor its quote change.
    public static float WindowCentre(RoomDesignPlan plan)
    {
        float best = float.NegativeInfinity, choice = -1.04f;
        for (int candidate = 0; candidate < 3; ++candidate)
        {
            float x = candidate == 0 ? -1.04f : candidate == 1 ? 1.04f : 0;
            float preference = 0;
            foreach (var item in plan.pieces)
            {
                RoomDesignGeometry.OrientedSize(item,out var w, out var d);
                if (item.z+d*.5f < 1.45f || Mathf.Abs(x-item.x) >= 1.05f+w*.5f) continue;
                if (item.IsDecoration)
                {
                    if (RoomDesignGeometry.Mount(item.kindId) == RoomDecorMount.Wall) preference -= 4;
                    continue;
                }
                var slot = FurnitureCatalog.Get(item.kindId).slot;
                if (slot == FurnitureSlot.Bathroom) preference -= 12;
                if (slot == FurnitureSlot.Bed) preference += 2;
                if (slot == FurnitureSlot.Wall) preference -= 4;
            }
            if (preference > best) { choice=x; best=preference; }
        }
        return choice;
    }

    private static void BuildWindow(Transform parent, RoomDesignPlan plan, float sign)
    {
        var wall = RoomSurfaceCatalog.Wall(plan.wallStyle);
        var root = Root(parent,"BedroomWindow",new Vector3(WindowCentre(plan),0,2.3f*sign));
        if (sign < 0) root.localRotation = Quaternion.Euler(0,180,0);
        B(root,"WoodFrame",new Vector3(0,1.55f,0),new Vector3(1.81f,1.24f,.135f),"#F4DDB3");
        B(root,"DaylightGlass",new Vector3(0,1.58f,-.078f),new Vector3(1.68f,1.00f,.034f),"#A7D3D5");
        B(root,"WalnutSill",new Vector3(0,1.015f,-.123f),new Vector3(2f,.093f,.245f),"#A47248");
        B(root,"WindowCrossbar",new Vector3(0,1.62f,-.121f),new Vector3(1.7f,.049f,.045f),"#F4DDB3");
        B(root,"WindowMullion",new Vector3(0,1.57f,-.12f),new Vector3(.065f,1.06f,.045f),"#F4DDB3");
        B(root,"BrassCurtainRod",new Vector3(0,2.215f,-.157f),new Vector3(2.32f,.049f,.054f),"#DAB86C");
        for (int side=-1;side<=1;side+=2)
        {
            S(root,"Finial",PrimitiveType.Sphere,new Vector3(side*1.14f,2.215f,-.16f),Vector3.one*.101f,"#DAB86C");
            for (int j=0;j<4;j++)
                B(root,"PleatedCurtain",new Vector3((.791f+j*.089f)*side,1.57f,-.164f-(j%2)*.04f),
                    new Vector3(.104f,1.26f,.115f),j==0 ? wall.secondary : wall.colour);
            B(root,"BrassCurtainTie",new Vector3(.93f*side,1.29f,-.269f),new Vector3(.372f,.065f,.067f),"#D8B56D");
        }
        if (plan.wallStyle == 1)
        {
            B(root,"GardenPelmet",new Vector3(0,2.1f,-.208f),new Vector3(2.1f,.17f,.11f),wall.colour);
            for (int i=-5;i<=5;i++)
                S(root,"Scallop",PrimitiveType.Sphere,new Vector3(i*.176f,2.03f,-.206f),new Vector3(.2f,.16f,.115f),wall.colour);
        }
        else if (plan.wallStyle == 2)
        {
            for (int i=0;i<3;i++)
                B(root,"OakBlind",new Vector3(0,2.044f-i*.081f,-.167f),new Vector3(1.57f,.061f,.083f),"#BC905C");
        }
        else if (plan.wallStyle == 5)
        {
            for (int j=-2;j<=2;j++)
                B(root,"DiamondGlass",new Vector3(j*.316f,1.84f,-.148f),new Vector3(.201f,.201f,.034f),
                    j%2==0 ? "#C78964" : "#2B7868",new Vector3(0,0,45));
        }
    }

    private static void DesignObject(Transform parent,int kind,int variant)
    {
        var b = new HotelDetailMesh();
        if (kind == RoomDecorCatalog.Fern || kind == RoomDecorCatalog.TallPlant)
        {
            var pot = variant switch { 1=>Clay, 2=>Malachite, 3=>Blue, _=>Limestone };
            b.Turn(pot,Vector3.zero,Vector3.up,16, .118f,.043f,.124f,.075f,.175f,.294f,.184f,.30f,.184f,.345f,.158f,.345f,.158f,.297f);
            b.Turn(Brass,Vector3.zero,Vector3.up,16,.123f,.056f,.126f,.097f,.12f,.1f);
            b.Turn(Walnut,Vector3.zero,Vector3.up,16,.157f,.308f,0,.31f);
            for (int i = 0; i < 12; ++i)
            {
                float height = i<6 ? .22f : .36f+(i%3)*.037f;
                float reach = i<6 ? .235f : .115f;
                b.At(0,.301f,0,i*137.5f);
                for(int j=1;j<=6;j++)
                {
                    float t=j/6f;
                    float h=height*t + .067f*Mathf.Sin(t*Mathf.PI);
                    float radius=.014f+reach*t*t;
                    b.Oval(i%3==2 ? Laurel : Fern,0,h,radius,.068f,.117f,.069f,0,t*100,1,6);
                    if(j<3)continue;
                    for(int side=-1;side<=1;side+=2)
                        b.Oval(i%3==0 ? Lime : i%3==1 ? Fern : Laurel,.046f*side,h,radius,.124f,.031f,.063f,
                            side*(33-21*t),t*22,1,6);
                }
            }
        }
        else
        {
            var shade = variant switch { 1=>Green, 2=>Blue, 3=>Plum, _=>Ivory };
            b.Turn(Brass,Vector3.zero,Vector3.up,16,.179f,.061f,.182f,.099f,.086f,.14f,.046f,.15f,
                .024f,.24f,.024f,1.01f,.054f,1.055f,.044f,1.12f,.024f,1.3f);
            b.Turn(shade,Vector3.zero,Vector3.up,12,.285f,1.13f,.172f,1.527f,.02f,1.53f);
            b.Turn(Brass,Vector3.zero,Vector3.up,12,.285f,1.123f,.292f,1.156f,.28f,1.161f);
            b.Turn(Brass,Vector3.zero,Vector3.up,12,.172f,1.513f,.178f,1.54f,.019f,1.544f);
            b.Oval(Brass,0,1.565f,0,.084f,.076f,.084f);
            b.Box(Brass,.13f,1.07f,.044f,.009f,.21f,.009f);
            b.Oval(Brass,.13f,.96f,.044f,.04f,.064f,.04f);
        }
        var detail = Root(parent,"MadeToOrder",Vector3.zero);
        if(kind==RoomDecorCatalog.TallPlant)
        {
            detail.localScale = new Vector3(1.1f,1.82f,1.1f);
        }
        detail.gameObject.AddComponent<RoomDesignOwnedMesh>().owned = b.Build(detail.gameObject,true);
    }

    private static void FinishFloor(Transform floor, int style,float sign)
    {
        if (style!=1 && style!=2 && style!=5) return;
        var b = new HotelDetailMesh();
        var root = Root(floor,"Marquetry",Vector3.zero);
        if (sign < 0) root.localRotation = Quaternion.Euler(0,180,0);
        const float y = .063f;
        var dark = style==1 ? Malachite : style==2 ? Walnut : Claret;
        // Draw into the parquet below rugs and the optional placement grid.
        for(int side=-1;side<=1;side+=2)
        {
            b.Inlay(dark,side*2.1f,y,0,.11f,4.3f);
            b.Inlay(dark,0,y,side*2.1f,4.10f,.11f);
            b.Inlay(Brass,side*1.995f,y,0,.027f,4.02f);
            b.Inlay(Brass,0,y,side*1.995f,3.97f,.027f);
            for(int corner=-1;corner<=1;corner+=2)
                b.Inlay(Brass,side*2.1f,y+.002f,corner*2.1f,.139f,.139f,45);
        }
        if(style == 1)
        {
            // Leaf and blossom compass inlaid in the oak.
            for(int i=0;i<8;i++)
            {
                b.At(0,0,-.76f,i*45);
                b.Inlay(Malachite,0,y,.493f,.167f,.167f,45);
                b.Inlay(Brass,0,y+.002f,.493f,.08f,.08f,45);
                b.Inlay(Malachite,0,y,.242f,.18f,.18f,45);
                b.Inlay(Limestone,0,y+.002f,.242f,.115f,.115f,45);
            }
            b.Inlay(Brass,0,y,.021f,.128f,.128f);
        }
        else if(style == 2)
        {
            b.Inlay(Walnut,0,y,-.69f,1.19f,1.19f,45);
            b.Inlay(Brass,0,y+.001f,-.69f,1.07f,1.07f,45);
            b.Inlay(Walnut,0,y+.002f,-.69f,.99f,.99f,45);
            for (int side=-1;side<=1;side+=2)
            {
                b.Inlay(Brass,side*.17f,y+.003f,-.69f,.3f,.43f,side*-8);
                for(int k=-1;k<=1;k++) b.Inlay(Walnut,side*(.17f-k*.013f),y+.005f,-.69f+k*.09f,.23f,.026f,side*-8);
            }
        }
        else
        {
            for(int i=0;i<4;i++)
            {
                b.At(0,0,-.79f,90*i);
                b.Inlay(Claret,0,y,.447f,.5f,.5f,45);
                b.Inlay(Brass,0,y+.002f,.447f,.411f,.411f,45);
                b.Inlay(Claret,0,y+.004f,.447f,.32f,.32f,45);
                b.Inlay(Limestone,0,y+.006f,.447f,.15f,.15f,45);
            }
        }
        root.gameObject.AddComponent<RoomDesignOwnedMesh>().owned = b.Build(root.gameObject);
    }
}
