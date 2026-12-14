using UnityEngine;
using static HotelDetailMesh.Finish;

public sealed partial class HotelGalleryArt
{
    // Both the workbench and the reception display use the same meshes. The
    // bottom of every object sits at y=0 and the decorated face points to -Z.
    internal static Transform CreateKeepsake(Transform parent, HotelKeepsake item)
    {
        if (_hotel == null) return null;
        var model = _hotel.Batch(parent, "Heirloom_" + item, b => DrawKeepsake(b, item), reuse: true);
        return model.transform;
    }

    private static void DrawKeepsake(HotelDetailMesh b, HotelKeepsake item)
    {
        switch (item)
        {
            case HotelKeepsake.Register:
                b.Box(Paper, .005f, .45f, 0, .62f, .82f, .11f);
                b.Box(Claret, -.327f, .45f, 0, .067f, .9f, .192f, bevel: true);
                for (int side = -1; side <= 1; side += 2)
                {
                    b.Box(Red, 0, .45f, side * .074f, .684f, .9f, .04f, bevel: true);
                    b.Box(Brass, 0, .45f + side * .379f, -.1f, .574f, .016f, .012f);
                    b.Box(Brass, side * .279f, .45f, -.1f, .016f, .752f, .012f);
                    b.Box(Brass, -.327f, .45f + side * .304f, 0, .088f, .045f, .207f);
                }
                b.Box(Brass, 0, .528f, -.098f, .405f, .242f, .022f);
                b.Box(Walnut, 0, .528f, -.113f, .38f, .217f, .016f);
                for (int i = 0; i < 3; ++i)
                    b.Box(GoldThread, 0, .535f - .052f * (i - 1), -.125f, i == 1 ? .268f : .17f, .021f, .01f);
                b.Loop(Brass, new Vector3(0, .261f, -.102f), .054f, .054f, .011f);
                b.Box(Brass, 0, .26f, -.099f, .04f, .04f, .017f, roll:45);
                b.Box(Green, .173f, .048f, -.057f, .067f, .096f, .014f);
                break;
            case HotelKeepsake.Ewer:
                b.Loop(Brass, new Vector3(.229f, .552f, 0), .165f, .232f, .038f);
                b.Turn(Limestone, Vector3.zero, Vector3.up, 24, 0, .003f, .177f, .003f,
                    .207f, .05f, .199f, .107f, .273f, .208f, .294f, .352f, .26f, .468f,
                    .135f, .681f, .147f, .775f, .215f, .843f, .168f, .843f, .122f, .765f);
                b.Turn(Malachite, Vector3.zero, Vector3.up, 24,
                    .289f, .311f, .302f, .354f, .29f, .391f);
                b.Turn(Brass, Vector3.zero, Vector3.up, 24,
                    .19f, .823f, .219f, .84f, .212f, .86f, .166f, .86f);
                b.Turn(Sky, Vector3.zero, Vector3.up, 24, .174f, .612f, .136f, .683f);
                b.Oval(Blue, 0, .538f, -.206f, .19f, .182f, .061f, pitch:32);
                b.Turn(Brass, Vector3.zero, Vector3.up, 24, .189f, .017f, .211f, .052f);
                break;
            case HotelKeepsake.BrassKey:
                b.At(.025f, .48f, 0, 0, -25);
                b.Loop(Brass, new Vector3(0,.262f,0), .178f,.153f,.04f, steps:24);
                b.Loop(Brass, new Vector3(-.12f,.326f,0),.09f,.091f,.024f);
                b.Loop(Brass, new Vector3(.12f,.326f,0),.09f,.091f,.024f);
                b.Box(Brass, 0,.26f,0,.125f,.125f,.056f,roll:45);
                b.Box(Malachite, 0,.26f,-.034f,.079f,.079f,.034f,roll:45);
                b.Turn(Brass, Vector3.zero, Vector3.up, 16, .049f,-.49f,.049f,-.425f,
                    .039f,-.41f,.039f,-.064f,.071f,-.038f,.071f,.021f,.045f,.039f,.045f,.12f);
                b.Box(Brass,.082f,-.358f,0,.133f,.167f,.069f);
                for(int i=0; i<3; i++) b.Box(Brass,.173f,-.423f+i*.066f,0,.061f,.037f,.07f);
                break;
            case HotelKeepsake.AlarmClock:
                for (int side=-1; side<=1; side+=2)
                {
                    b.Box(Brass, side*.21f, .096f, 0, .052f, .19f,.092f, roll:-side*17, bevel:true);
                    b.Box(Walnut, side*.234f,.019f,0,.09f,.035f,.102f);
                    b.Box(Brass, side*.236f,.708f,0,.049f,.18f,.049f,roll:-side*35);
                    b.Oval(Red, side*.244f,.779f,0,.31f,.155f,.264f,roll:-side*31,sides:16);
                    b.Oval(Brass, side*.224f,.748f,0,.33f,.053f,.266f,roll:-side*31,sides:16);
                }
                b.Loop(Brass, new Vector3(0,.745f,0),.106f,.122f,.018f,arch:true);
                b.Turn(Claret, new Vector3(0,.414f,0), Vector3.back, 32,
                    0,-.145f,.289f,-.14f,.343f,-.082f,.343f,.113f,.31f,.146f,0,.146f);
                b.Turn(Ivory, new Vector3(0,.414f,0), Vector3.back, 32, .308f,.137f,.308f,.155f,0,.155f);
                b.Loop(Brass,new Vector3(0,.414f,-.151f),.308f,.308f,.021f,steps:32);
                for (int i=0; i<12; i++)
                {
                    float a = i * Mathf.PI/6;
                    b.Box(Ink, Mathf.Sin(a)*.249f, .414f+Mathf.Cos(a)*.249f, -.163f, .018f, i%3==0?.062f:.032f, .012f, roll:-30*i);
                }
                b.Box(Ink,.078f,.467f,-.173f,.026f,.193f,.02f,roll:-56);
                b.Box(Ink,-.054f,.454f,-.184f,.032f,.15f,.022f,roll:53);
                b.Oval(Red,0,.414f,-.199f,.064f,.064f,.031f);
                break;
            case HotelKeepsake.RoseGlass:
                b.Turn(Brass, Vector3.zero, Vector3.up, 24, .239f,0,.225f,.052f,.054f,.098f,.042f,.193f);
                b.Turn(Sky,new Vector3(0,.509f,0), Vector3.back, 32,.36f,-.014f,.36f,.014f,0,.014f);
                b.Loop(Brass, new Vector3(0,.509f,0),.364f,.364f,.027f,steps:32);
                for (int i=0; i<8; ++i)
                {
                    float a = i * Mathf.PI / 4;
                    float x = .19f * Mathf.Sin(a), y = .509f + .19f * Mathf.Cos(a);
                    b.At(0, 0, 0);
                    b.Oval(i%2==0 ? Red : Plum, x,y,-.029f,.123f,.252f,.037f,roll:-45*i);
                    b.At(x,y,-.057f,0,-45*i);
                    b.Loop(Walnut,Vector3.zero,.061f,.125f,.008f);
                }
                b.At(0,.509f,-.059f);
                b.Oval(GoldThread,0,0,0,.174f,.174f,.032f);
                b.Loop(Brass,Vector3.zero,.089f,.089f,.019f);
                break;
        }
    }
}
