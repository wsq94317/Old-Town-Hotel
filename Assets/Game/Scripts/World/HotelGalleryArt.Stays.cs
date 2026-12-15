using UnityEngine;
using static HotelDetailMesh.Finish;
using Finish = HotelDetailMesh.Finish;

public sealed partial class HotelGalleryArt
{
    // Keep the visual tied to the current occupant. An inherited stay or a
    // presentation preview has no ticket, so it uses the original travelling set.
    internal enum Traveller { Legacy, Lin, Tourist, Business, Party, Vip }

    internal static Traveller CurrentTraveller(HotelSim sim, int number)
    {
        if (!sim.TryGetActiveStay(number, out var stay)) return Traveller.Legacy;
        if (GuestLifeDirector.IsPostcardStay(sim.Postcard, number, stay.reservationId))
            return Traveller.Lin;
        return stay.segment switch
        {
            GuestSegment.Business => Traveller.Business,
            GuestSegment.Vip => Traveller.Vip,
            GuestSegment.Party => Traveller.Party,
            _ => Traveller.Tourist
        };
    }

    internal static Transform WaitingCase(Transform parent, int index)
    {
        if (_hotel == null) return null;
        int style = index < 2 ? 0 : index % 3 + 1;
        return _hotel.Batch(parent, "WaitingCase_" + style, b =>
        {
            if (style == 0) Trunk(b);
            else Case(b, 0, 0, 0, style == 1 ? Green : style == 2 ? Clay : Blue);
        }, reuse: true, shadows: true).transform;
    }

    private static Transform Luggage(Transform parent, Traveller traveller)
    {
        if (traveller == Traveller.Legacy) return ReusableScene(parent, "GuestCase", GuestCase);
        var bag = ReusableScene(parent, "GuestCase_" + traveller, b =>
        {
            b.At(1.88f, .655f, -1.58f, 90);
            switch (traveller)
            {
                case Traveller.Lin:
                    // A roll of drawing paper on the near end of her case rack.
                    RollOfPaper(b, -.366f, .081f, -.03f);
                    break;
                case Traveller.Business: Attache(b, Ink, .79f, .5f); break;
                case Traveller.Vip: Trunk(b); break;
                case Traveller.Party: OvernightBag(b, Plum, Clay); break;
                default: OvernightBag(b, Blue, Ivory); break;
            }
        });
        if (traveller == Traveller.Lin && bag.Find("PostcardValise") == null)
        {
            var valise = Child(bag, "PostcardValise");
            valise.localPosition = new Vector3(1.97f, 1.22f, -1.715f);
            valise.localRotation = Quaternion.Euler(0, 180, 0);
            valise.localScale = Vector3.one * 1.26f;
            PostcardGuestArt.AttachValise(valise);
        }
        // Fixed-layout rooms have a clear strip between the entry cabinet
        // and bed. A folding table can open there without entering the aisle.
        if (UsesTable(traveller) && bag.Find("TravelTable") == null)
        {
            bool audio = traveller == Traveller.Party;
            var table = ReusableScene(bag, "TravelTable_" + (audio ? "Player" : "Writing"),
                b => TravelTable(b, audio));
            table.name = "TravelTable";
            table.localPosition = new Vector3(audio ? 1.9f : -1.88f, 0, audio ? -.33f : -.62f);
            table.localRotation = Quaternion.Euler(0, audio ? 90 : -90, 0);
            PersonalEffects(table, traveller);
            var items = table.Find("Status_Guest_" + traveller);
            items.localPosition = new Vector3(audio ? -.08f : 0, 0, .47f);
        }
        return bag;
    }

    private static bool UsesTable(Traveller traveller) =>
        traveller is Traveller.Business or Traveller.Vip or Traveller.Party;

    private static void TravelTable(HotelDetailMesh b, bool audio)
    {
        var wood = audio ? Walnut : Oak;
        float top = audio ? 1.16f : 1.27f;
        b.Box(wood,0,.705f,0,top,.1f,.75f,bevel:true);
        b.Inlay(audio ? Plum : Green,0,.758f,0,top-.095f,.663f);
        for (int s=-1; s<=1; s+=2)
        {
            b.Inlay(GoldThread,0,.761f,s*.3f,top-.125f,.017f);
            b.Box(Walnut,s*.416f,.61f,0,.073f,.108f,.655f);
            for (int z=-1; z<=1; z+=2)
            {
                b.Box(wood,s*.414f,.36f,z*.207f,.075f,.658f,.073f,roll:11*s*z);
                b.Box(Brass,s*.414f,.38f,z*.24f,.068f,.067f,.025f);
            }
        }
        if (audio)
        {
            // Speaker grille and a box of records below the turntable.
            b.Box(wood,0,.142f,0, .958f,.11f,.645f);
            b.Box(Plum,0,.374f,0,.72f,.367f,.55f);
            for (int i=-2; i<=2; ++i)
                b.Box(Brass,i*.115f,.372f,-.287f,.022f,.265f,.023f);
            return;
        }
        // Tuck the stool in on the room side. All of these pieces are a
        // single decorative mesh with no collider or pathfinding obstacle.
        for (int s=-1; s<=1; s+=2)
        for (int z=-1; z<=1; z+=2)
            b.Box(Walnut,s*.184f,.218f,-.55f+z*.18f,.047f,.362f,.047f,roll:s*5);
        b.Box(Walnut,0,.398f,-.55f,.516f,.067f,.52f);
        b.Oval(Green,0,.484f,-.55f,.534f,.128f,.542f,exponent:.41f);
        b.Inlay(GoldThread,0,.552f,-.55f,.104f,.104f,45);
    }

    private static void PersonalEffects(Transform bed, Traveller traveller)
    {
        if (traveller == Traveller.Legacy)
        {
            ReusableScene(bed, "Status_GuestJacket", GuestJacket).gameObject.SetActive(true);
            return;
        }
        var group = ReusableScene(bed, "Status_Guest_" + traveller, b =>
        {
            switch (traveller)
            {
                case Traveller.Lin: Sketchbook(b); break;
                case Traveller.Business: Laptop(b); break;
                case Traveller.Party: Headphones(b); break;
                case Traveller.Vip: JewelleryBox(b); break;
                default: CameraAndMap(b); break;
            }
        });
        group.gameObject.SetActive(true);
        if (traveller == Traveller.Lin && group.Find("Status_RibbonSunhat") == null)
        {
            var hat = Child(group, "Status_RibbonSunhat");
            hat.localPosition = new Vector3(-.255f, .504f, -.424f);
            hat.localRotation = Quaternion.Euler(0,-42,0);
            hat.localScale = new Vector3(.85f, .85f, .697f);
            PostcardGuestArt.AttachHat(hat);
        }
    }

    private static void RollOfPaper(HotelDetailMesh b, float x, float y, float z)
    {
        var origin = new Vector3(x, y, z);
        b.Turn(Paper, origin, Vector3.forward, 12, .042f,-.275f, .079f,-.275f, .079f,.275f, .042f,.275f, .042f,-.275f);
        b.Turn(Claret, origin, Vector3.forward, 12, .08f,-.05f, .08f,.05f);
        b.Box(Brass, x,y+.08f,z, .048f,.024f,.053f);
    }

    private static void Attache(HotelDetailMesh b, Finish leather, float w, float h)
    {
        b.Box(leather, 0,h*.5f,0, w,h,.25f, bevel:true);
        b.Box(Oak, 0,h*.68f,-.127f, w-.03f,.26f,.024f, bevel:true);
        b.Box(leather, 0,h*.70f,-.147f, w-.032f,.245f,.024f);
        b.Loop(Brass, new Vector3(0,h-.012f,0), .155f,.115f,.028f,arch:true);
        b.Box(Walnut, 0,h+.095f,0, .209f,.059f,.072f, bevel:true);
        for (int side = -1; side <= 1; side += 2)
        {
            b.Box(Brass, side*w*.3f,h*.52f,-.162f, .091f,.088f,.025f);
            b.Box(Brass, side*w*.3f,h+.007f,0, .096f,.026f,.153f);
            b.Box(Oak, side*w*.3f,h*.77f,0, .052f,.236f,.282f);
        }
    }

    private static void Trunk(HotelDetailMesh b)
    {
        b.Box(Plum,0,.272f,0, .882f,.54f,.575f, bevel:true);
        b.Box(Brass,0,.376f,0, .893f,.036f,.585f);
        b.Box(Brass,0,.376f,-.301f, .13f,.122f,.027f);
        b.Box(Ink,0,.372f,-.322f, .045f,.056f,.02f);
        for (int side = -1; side <= 1; side += 2)
        {
            b.Box(Walnut,side*.282f,.279f,0, .085f,.553f,.602f, bevel:true);
            b.Box(Brass,side*.282f,.39f,-.315f, .101f,.084f,.027f);
            b.Inlay(Brass,side*.282f,.56f,0, .031f,.51f);
            for (int z = -1; z <= 1; z += 2)
                b.Box(Brass,side*.409f,.275f,z*.26f, .071f,.54f,.079f, bevel:true);
        }
        b.Inlay(Brass,0,.55f,0, .221f,.221f,45);
        b.Inlay(Plum,0,.558f,0, .157f,.157f,45);
        b.Inlay(Brass,0,.566f,0, .08f,.08f,45);
    }

    private static void OvernightBag(HotelDetailMesh b, Finish cloth, Finish piping)
    {
        b.Oval(cloth,0,.228f,0, .873f,.48f,.528f, exponent:.49f, sides:14);
        b.Box(Brass,0,.464f,0, .634f,.025f,.043f);
        for (int side = -1; side <= 1; side += 2)
        {
            b.Oval(cloth, side*.41f,.202f,0, .184f,.347f,.412f, exponent:.57f);
            b.Oval(piping,side*.237f,.235f,0, .062f,.481f,.544f, exponent:.46f);
            b.Loop(Walnut,new Vector3(0,.402f,side*.117f), .242f,.182f,.025f,arch:true);
            b.Box(Brass,side*.238f,.353f,-.255f, .075f,.041f,.033f);
        }
        b.Box(Ivory,.214f,.243f,-.279f, .11f,.152f,.023f,roll:-18);
    }

    private static void Sketchbook(HotelDetailMesh b)
    {
        // The sketch becomes the postcard she sends the following morning.
        b.At(.361f, .763f, -.501f, 13);
        b.Box(Green,0,.021f,0, .496f,.047f,.431f, bevel:true);
        for (int s = -1; s <= 1; s += 2)
            b.Box(Paper,s*.115f,.052f,0, .223f,.028f,.397f, roll:-s*3);
        b.Inlay(Blue,0,.077f,.037f, .38f,.202f);
        b.Inlay(Ivory,0,.083f,0, .3f,.164f);
        b.Face(Clay, new Vector3(-.183f,.09f,.068f),new Vector3(0,.09f,.149f),new Vector3(.183f,.09f,.068f));
        for (int i=-1; i<=1; ++i) b.Inlay(Green, i*.101f,.094f,-.008f, .052f,.068f);
        b.Inlay(Red,-.059f,.08f,-.142f,.283f,.018f);
        b.Box(Walnut,.217f,.084f,-.036f,.033f,.033f,.37f,yaw:-9);
        b.Box(Brass,.238f,.085f,-.177f,.036f,.036f,.055f,yaw:-9);
    }

    private static void Laptop(HotelDetailMesh b)
    {
        b.At(.036f,.76f,-.465f, -12);
        b.Box(Stone,0,.023f,0, .765f,.049f,.499f, bevel:true);
        b.Box(Ink,0,.046f,.061f, .665f,.02f,.272f);
        for (int row = 0; row < 4; row++)
            b.Inlay(Stone,0,.06f,-.027f + row*.061f,.608f,.016f);
        b.Inlay(Ink,0,.051f,-.156f,.203f,.114f);
        b.Box(Ink,0,.266f,.23f, .76f,.481f,.053f, bevel:true);
        b.Box(Sky,0,.267f,.196f,.704f,.427f,.026f);
        b.Box(Blue,0,.442f,.172f,.691f,.061f,.014f);
        for (int n = 0; n < 5; n++)
        {
            float height = .058f+n*.04f;
            b.Box(n == 4 ? Green: Blue,-.255f + n*.122f,.112f+height/2,.17f,.089f,height,.017f);
        }
        b.Box(Brass,0,.282f,.26f,.117f,.12f,.014f,roll:45);
    }

    private static void Headphones(HotelDetailMesh b)
    {
        b.At(-.127f,.766f,-.444f, -15);
        b.Box(Plum,0,.028f,0,.617f,.056f,.606f,bevel:true);
        b.Turn(Ink,new Vector3(0,.056f,0),Vector3.up,20, .28f,0, .28f,.018f, 0,.018f);
        b.Inlay(Clay,0,.078f,0,.18f,.18f,45);
        b.Loop(Clay,new Vector3(0,.182f,-.069f),.277f,.339f,.044f,arch:true,flat:true,steps:14);
        for (int s=-1; s<=1; s+=2)
        {
            b.Oval(Ink,s*.23f,.137f,-.113f,.144f,.209f,.277f,exponent:.62f);
            b.Oval(Clay,s*.304f,.167f,-.113f,.11f,.235f,.282f,exponent:.64f);
            b.Box(GoldThread,s*.3f,.275f,-.112f,.048f,.038f,.13f);
        }
        b.Box(Ivory,.523f,.026f,.08f,.203f,.032f,.369f,yaw:6);
        b.Inlay(Plum,.526f,.045f,.16f,.168f,.12f,6);
    }

    private static void JewelleryBox(HotelDetailMesh b)
    {
        b.At(-.13f,.767f,-.492f, -12);
        b.Box(Claret,0,.083f,0, .642f,.174f,.481f, bevel:true);
        b.Box(Brass,0,.162f,0, .64f,.03f,.482f);
        b.Oval(Plum,0,.189f,0, .59f,.056f,.43f,exponent:.26f);
        b.Box(Claret,0,.377f,.213f,.637f,.471f,.078f,bevel:true);
        b.Box(Brass,0,.376f,.16f,.587f,.415f,.024f);
        b.Box(Plum,0,.376f,.142f,.536f,.359f,.023f);
        for (int i=0; i<18; i++)
        {
            float t = i * Mathf.PI / 9;
            b.Oval(Ivory,.204f*Mathf.Cos(t),.232f,.138f*Mathf.Sin(t),.055f,.055f,.055f,sides:6);
        }
        b.Turn(Water,new Vector3(0,.234f,-.175f), Vector3.up, 8, .058f,0, .038f,.042f,0,.042f);
        b.Box(Brass,0,.123f,-.242f,.128f,.115f,.032f,bevel:true);
        b.At(.388f,.766f,-.586f, 13);
        b.Box(Sky,0,.118f,0,.188f,.244f,.156f,bevel:true);
        b.Box(Brass,0,.259f,0,.092f,.056f,.092f);
        b.Oval(Plum,0,.324f,0,.16f,.132f,.132f);
    }

    private static void CameraAndMap(HotelDetailMesh b)
    {
        b.At(.024f,.76f,-.48f, 11);
        for (int i=-1; i<=1; i++)
            b.Box(i == 0 ? Sky : Paper,i*.291f,.029f,.026f, .294f,.018f,.543f,roll:i==0?-7:7);
        b.Inlay(Clay,0,.064f,.104f,.838f,.044f, 6);
        for (int i=-2; i<=2; ++i) b.Inlay(Green,i*.157f,.073f,.158f,.061f,.067f);
        b.Box(Red,.235f,.106f,.047f,.026f,.026f,.425f,yaw:-34);
        b.At(-.226f,.831f,-.56f,-21);
        b.Box(Ink,0,.145f,0,.511f,.279f,.206f,bevel:true);
        b.Box(Stone,0,.248f,0,.526f,.082f,.208f);
        b.Box(Ink,-.045f,.314f,0,.162f,.091f,.172f,bevel:true);
        b.Box(Red,.19f,.304f,0,.066f,.04f,.061f);
        b.Turn(Ink,Vector3.up*.147f, Vector3.back, 16, .126f,.066f, .126f,.248f,0,.248f);
        b.Turn(Brass,Vector3.up*.147f,Vector3.back,16, .127f,.184f,.127f,.209f);
        b.Turn(Blue,Vector3.up*.147f,Vector3.back,16, .088f,.25f,0,.25f);
    }
}
