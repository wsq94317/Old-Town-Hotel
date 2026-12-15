using UnityEngine;

public sealed partial class WorldManagementHud
{
    private static readonly string[] MapZh = {"上北","上东北","上东","上东南","上南","上西南","上西","上西北"};
    private static readonly string[] MapEn = {"N","NE","E","SE","S","SW","W","NW"};

    private string PlanHeading(int floor)
    {
        int dir = Mathf.RoundToInt(Mathf.Repeat(_sceneRig.Yaw,360)/45f)%8;
        bool visit = floor==0 || CourtyardAmenities.OnFloor(floor);
        if (GameText.UseChinese)
            return MapZh[dir] + (visit ? " · 点地标" : floor<=2 ? " · 点房号" : " · 俯瞰");
        return MapEn[dir] + (visit ? " up · Visit" : floor<=2 ? " up · Rooms" : " up · Map");
    }

    private readonly struct LobbySpot
    {
        public readonly Vector3 pin, focus;
        public readonly float yaw, pitch, zoom;
        private readonly string _en, _zh;
        public string Name => L(_en,_zh);

        public LobbySpot(string en,string zh,float x,float z,float viewX,float viewZ,
            float yaw,float pitch,float zoom,float height)
        {
            _en=en; _zh=zh;
            pin=new Vector3(x,0,z);
            focus=new Vector3(viewX,height,viewZ);
            this.yaw=yaw; this.pitch=pitch; this.zoom=zoom;
        }
    }

    // Labels rotate with the floor plan. The closer view turns toward the
    // landmark, so even the furniture on the south side is seen from in front.
    private static readonly LobbySpot[] HistoricPlaces =
    {
        new("Library","阅览室",-25,12.6f,-24.5f,15.4f,-33,38,7.9f,.72f),
        new("Café","咖啡厅",25,12.6f,24.3f,17.13f,-22,36,8.7f,1.14f),
        new("Staff","后勤区",-25,-12.6f,-26.8f,-15.1f,167,46,9.1f,.72f),
        new("Arrivals","等候区",25,-12.6f,24.56f,-15.6f,165,37,8,.92f),
        new("Garden","西庭院",-25,0,-19,.6f,-18,44,8.2f,.47f),
        new("Tea","东庭院",25,0,25.96f,1.46f,12,38,8.7f,.7f),
        new("Music","钢琴厅",0,16.1f,0,16.3f,-12,42,8.9f,.92f),
        new("Entry","主入口",0,-14.6f,1.37f,-16.17f,173,39,6.97f,.79f)
    };
    private static readonly LobbySpot[] InnPlaces =
    {
        new("Studio","设计桌",4.5f,-2,4.45f,-1.7f,10,42,5.55f,.8f),
        new("Lounge","休闲吧",-5.7f,1.8f,-5.5f,1.49f,22,36,6.15f,.74f),
        new("Staff","休息室",-12.25f,4.6f,-12.15f,4.68f,-22,48,6.3f,.63f),
        new("Office","办公室",-12.25f,-4.8f,-12.31f,-4.98f,153,46,5.9f,.74f),
        new("Kitchen","小厨房",10.66f,5.17f,10.65f,5.54f,-20,42,6.25f,.75f),
        new("Lift","电梯",12.9f,-.8f,12.3f,0,73,40,6.3f,.85f),
        new("Entry","主入口",0,-6.5f,1.56f,-5.51f,174,41,5.72f,.75f)
    };
    private static readonly LobbySpot[] CourtyardPlaces =
    {
        InnPlaces[0], InnPlaces[1], InnPlaces[2], InnPlaces[3], InnPlaces[4],
        new("Lift","电梯",25.4f,0,24.8f,0,73,40,6.3f,.85f),
        InnPlaces[6],
        new("Library","阅览室",-21.2f,0,-21.17f,-3.68f,-8,44,7.1f,.81f),
        new("Dining","餐厅",20.35f,0,21.14f,-3.69f,13,38,7.5f,.94f)
    };

    private static readonly LobbySpot[] DiningPlaces =
    {
        new("Banquet","宴会厅",-18.55f,-3.54f,-18.55f,-4.22f,-17,39,7.5f,.79f),
        new("Booths","窗边座",-18.55f,4.53f,-18.55f,4.83f,-11,34,7.1f,1.1f),
        new("Bar","吧台",-7.9f,0,-7.41f,0,-68,42,6.3f,.76f),
        new("Dining","餐厅",.28f,-2.1f,.15f,-1.49f,19,42,7.95f,.67f),
        new("Kitchen","厨房",6.13f,4.19f,6.21f,4.48f,-18,42,5.69f,.75f),
        new("Coffee","咖啡吧",17.41f,4.45f,18.44f,4.66f,-17,34,6.75f,1.04f),
        new("Café","茶座",17.43f,-4.17f,17.36f,-4.34f,15,41,6.68f,.76f),
        CourtyardPlaces[5]
    };
    private static readonly LobbySpot[] GymPlaces =
    {
        new("Stretch","伸展区",-18.56f,2.71f,-18.55f,3.23f,18,48,8.03f,.38f),
        new("Balance","平衡球",-18.55f,-4.91f,-18.55f,-5.09f,163,42,7.53f,.53f),
        new("Cardio","跑步机",-3.73f,1.84f,-3.62f,1.46f,14,34,6.25f,.76f),
        new("Weights","力量区",2.98f,-2.11f,2.27f,-2.3f,147,39,6.18f,.79f),
        new("Lockers","更衣区",17.38f,4.86f,17.36f,5.07f,-17,38,7.49f,.97f),
        new("Spin","单车区",17.38f,-4.21f,17.36f,-4.16f,36,34,6.15f,.62f),
        CourtyardPlaces[5]
    };
    private static LobbySpot[] PlacesFor(int floor)
    {
        if (CourtyardAmenities.OnFloor(floor)) return floor == FacilitySystem.RestaurantFloor ? DiningPlaces : GymPlaces;
        return HotelFloorPlan.Scale == HotelScale.Courtyard
            ? CourtyardPlaces : HotelFloorPlan.Compact ? InnPlaces : HistoricPlaces;
    }
    private readonly GuidePin[] _salons = new GuidePin[CourtyardPlaces.Length];

    private bool VisitSalon(int slot)
    {
        if (_sceneRig == null || Walking) return false;
        int floor = _sceneRig.ViewedFloor;
        if (floor != 0 && !CourtyardAmenities.OnFloor(floor)) return false;
        var places = PlacesFor(floor);
        if ((uint)slot >= places.Length) return false;
        var place = places[slot];
        CloseScenePanels();
        ClearWorldSelection();
        _sceneRig.FocusOnPoint(place.focus + Vector3.up*FloorMath.BaseYFor(floor),true);
        _sceneRig.OrbitBy(place.yaw-_sceneRig.Yaw,place.pitch-_sceneRig.Pitch);
        _sceneRig.SetZoom(place.zoom);
        ForceAllRefresh();
        RefreshSceneControls();
        return true;
    }

    private void DrawSalons(Camera cam,bool show,Rect visible,Vector2 origin,float scale)
    {
        if (!show)
        {
            foreach(var pin in _salons) pin?.Hide();
            return;
        }

        // In portrait each courtyard is only about twelve world units from a
        // salon. Size the labels against projected distance, not screen width.
        float unit = cam.pixelHeight * Mathf.Abs(cam.transform.forward.y) / (2*scale*cam.orthographicSize);
        float width = Mathf.Clamp(unit*12-2,38,GameText.UseChinese?68:78);
        float height = Mathf.Clamp(unit*6.5f,27,39);
        if (HotelFloorPlan.Compact)
        {
            width = Mathf.Min(width, Mathf.Max(43,unit*8.2f));
            height = Mathf.Min(height, Mathf.Max(25,unit*4.3f));
        }
        var places = PlacesFor(_guideFloor);
        var offset = Vector3.up * FloorMath.BaseYFor(_guideFloor);
        for (int i=places.Length;i<_salons.Length;i++) _salons[i]?.Hide();
        if (_guideFloor > 0)
        {
            width = GameText.UseChinese ? 55 : 63;
            height = 29;
        }
        for (int i=0;i<places.Length;i++)
        {
            var place = places[i];
            Vector2 p = cam.WorldToScreenPoint(place.pin + offset);
            var size = new Vector2(width,height)*scale;
            var box = new Rect(p-size*.5f,size);
            bool hide = !visible.Contains(box.min) || !visible.Contains(box.max)
                || (_deskPin != null && _deskPin.hit.Overlaps(box));
            for (int k=0;k<i&&!hide;k++)
                if (_salons[k]!=null && _salons[k].hit.Overlaps(box)) hide=true;
            if (hide) { _salons[i]?.Hide(); continue; }
            var label = _salons[i] ??= new GuidePin("LobbyPlace"+i,_guideLayer);
            label.PlaceName(i,place.Name,_guideFloor);
            label.Place(box,origin,scale);
        }
    }
}
