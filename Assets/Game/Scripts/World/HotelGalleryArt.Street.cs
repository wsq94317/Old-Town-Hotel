using UnityEngine;
using static HotelDetailMesh.Finish;
using Finish = HotelDetailMesh.Finish;

public sealed partial class HotelGalleryArt
{
    private readonly Transform[] _coaches = new Transform[8];
    private float _streetTravel;

    private void OpenStreet(Transform garden)
    {
        for (int i = 0; i < _coaches.Length; ++i)
        {
            int model = i % 3;
            _coaches[i] = Batch(garden, model == 0 ? "BurgundyCab" : model == 1 ? "HotelShuttle" : "LinenVan",
                b => VintageCar(b, model), reuse:true).transform;
            _coaches[i].localScale = Vector3.one * .9f;
        }
        PlaceCoaches();
    }

    private void Update()
    {
        if (_coaches[0] == null) return;
        var bridge = HotelSimSceneBridge.Instance;
        if (Time.timeScale <= 0 || bridge == null || bridge.IsSuspended || bridge.AwaitingMorningReport) return;
        // Keep scenery legible while skipping ahead. Both lanes stop for a modal.
        _streetTravel += Time.deltaTime * 3.1f / Mathf.Sqrt(Mathf.Max(1,Time.timeScale));
        PlaceCoaches();
    }

    private void PlaceCoaches()
    {
        // Both lanes are closed paths. Vehicles on one lane share a speed,
        // so skipping time changes neither their spacing nor their order.
        for (int i = 0; i < _coaches.Length; ++i)
        {
            var car = _coaches[i];
            if (car == null) continue;
            bool outer = (i & 1) == 0;
            float radius = outer ? 5.97f : 4.06f;
            float half = 134f + Mathf.PI * radius;
            float distance = (i / 2) * half * .5f + (outer ? 27.5f + _streetTravel : 66f - _streetTravel);
            float s = Mathf.Repeat(distance, 2 * half);
            bool reverse = s >= half;
            if (reverse) s -= half;
            float angle, x, z;
            if (s < 90)
            {
                angle = 0;
                x = -45 + s;
                z = 22 + radius;
            }
            else if ((s -= 90) < Mathf.PI * radius * .5f)
            {
                angle = s / radius;
                x = 45 + radius * Mathf.Sin(angle);
                z = 22 + radius * Mathf.Cos(angle);
            }
            else if ((s -= Mathf.PI * radius * .5f) < 44)
            {
                angle = Mathf.PI * .5f;
                x = 45 + radius;
                z = 22 - s;
            }
            else
            {
                float t = (s - 44) / radius;
                angle = Mathf.PI * .5f + t;
                x = 45 + radius * Mathf.Cos(t);
                z = -22 - radius * Mathf.Sin(t);
            }
            float sign = reverse ? -1 : 1;
            car.SetLocalPositionAndRotation(new Vector3(x * sign, -1.033f, z * sign),
                Quaternion.Euler(0, angle * Mathf.Rad2Deg + (reverse == outer ? 180 : 0), 0));
        }
    }

    private static void VintageCar(HotelDetailMesh b, int model)
    {
        Finish paint = model == 0 ? Claret : model == 1 ? Malachite : Blue;
        bool van = model == 2;
        b.Oval(Ink, 0,.03f,0,3.45f,.035f,1.5f, sides:12);
        b.Box(Ink,0,.34f,0,3.1f,.22f,1.2f,bevel:true);
        b.Box(paint,-.19f,.67f,0,2.81f,.6f,1.37f,bevel:true);
        b.Box(paint,1.12f,.65f,0,1.13f,.54f,1.05f,bevel:true);
        b.Box(Brass,1.21f,.93f,0,.93f,.025f,.04f);
        b.Box(Brass,1.69f,.65f,0,.06f,.51f,.76f,bevel:true);
        b.Box(Ink,1.73f,.65f,0,.04f,.45f,.64f);
        for (int g = -3; g <= 3; ++g) b.Box(Brass,1.76f,.65f,g*.084f,.02f,.42f,.022f);
        b.Box(Ink,0,.94f,0,1.42f,.12f,1.26f);
        b.Box(Sky,van ? .23f : -.19f,1.17f,0,van ? .96f : 1.86f,.51f,1.17f,bevel:true);
        b.Box(paint,.586f,1.17f,0,.042f,.48f,.044f,roll:13);
        for (int side = -1; side <= 1; side += 2)
        {
            b.Box(Brass,side*1.68f,.33f,0,.13f,.13f,1.54f,bevel:true);
            b.Box(Opal,1.578f,.77f,.554f*side,.19f,.22f,.245f,bevel:true);
            b.Box(Claret,-1.61f,.68f,.53f*side,.06f,.14f,.1f);
            b.Box(Ink,0,.32f,.68f*side,2.15f,.11f,.21f);
            b.Box(Brass,-.26f,.82f,.691f*side,2.5f,.046f,.035f);
            b.Box(paint,-.31f,1.18f,.58f*side,.09f,.49f,.085f);
            b.Box(paint,.67f,1.18f,.567f*side,.093f,.5f,.091f,roll:12);
            b.Box(paint,-1.1f,1.18f,.54f*side,.105f,.52f,.085f,roll:-9);
            b.Box(Brass,-.1f,.74f,.702f*side,.15f,.05f,.04f);
            for(int axle = -1; axle <= 1; axle += 2)
            {
                float x = axle * 1.11f;
                b.Box(paint,x,.59f,.61f*side,.87f,.24f,.35f,bevel:true);
                Vector3 tyre = new Vector3(x,.32f,side*.716f);
                var axis = Vector3.forward * side;
                b.Turn(Ink,tyre,axis,12,0,-.108f,.32f,-.108f,.32f,.096f,0,.096f);
                b.Turn(Ivory,tyre,axis,12,0,.099f,.22f,.099f,.19f,.116f,0,.116f);
                b.Turn(Brass,tyre,axis,10,.16f,.12f,.13f,.151f,0,.159f);
            }
        }
        if (van)
        {
            b.Box(Blue,-.89f,1.23f,0,1.56f,.91f,1.42f,bevel:true);
            b.Box(Ivory,-.89f,1.69f,0,1.58f,.12f,1.46f,bevel:true);
            b.Box(Blue,.36f,1.46f,0,.96f,.13f,1.26f,bevel:true);
            for (int s=-1;s<=1;s+=2)
            {
                b.Box(Ivory,-.85f,1.17f,s*.724f,1.28f,.37f,.035f);
                b.Box(Blue,-.85f,1.17f,s*.747f,.21f,.21f,.028f,roll:45);
            }
        }
        else
        {
            b.Box(Ivory,-.24f,1.47f,0,2.03f,.18f,1.32f,bevel:true);
            if (model == 0)
            {
                b.Box(Brass,.37f,1.63f,0,.28f,.18f,.65f,bevel:true);
                b.Box(Ink,.514f,1.626f,0,.028f,.08f,.4f);
            }
            else
            {
                b.Box(Ink,-.43f,1.61f,0,1.41f,.08f,1.01f);
                b.Box(Oak,-.43f,1.77f,0,1.11f,.28f,.76f,bevel:true);
                for(int s=-1;s<=1;s+=2) b.Box(Brass,-.43f+s*.32f,1.78f,0,.065f,.29f,.77f);
            }
        }
    }
}
