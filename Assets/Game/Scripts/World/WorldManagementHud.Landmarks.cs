using UnityEngine;

public sealed partial class WorldManagementHud
{
    private static readonly string[] MapZh = {"上北","上东北","上东","上东南","上南","上西南","上西","上西北"};
    private static readonly string[] MapEn = {"N","NE","E","SE","S","SW","W","NW"};

    private string PlanHeading(int floor)
    {
        int dir = Mathf.RoundToInt(Mathf.Repeat(_sceneRig.Yaw,360)/45f)%8;
        if (GameText.UseChinese)
            return MapZh[dir] + (floor==0 ? " · 点地标" : floor<=2 ? " · 点房号" : " · 俯瞰");
        return MapEn[dir] + (floor==0 ? " up · Visit" : floor<=2 ? " up · Rooms" : " up · Map");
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
    private static readonly LobbySpot[] Places =
    {
        new("Library","阅览室",-25,12.6f,-24.5f,15.4f,-33,38,7.9f,.72f),
        new("Café","咖啡厅",25,12.6f,24.3f,17.13f,-22,36,8.7f,1.14f),
        new("Staff","后勤区",-25,-12.6f,-26.8f,-15.1f,167,46,9.1f,.72f),
        new("Arrivals","等候区",25,-12.6f,24.56f,-15.6f,165,37,8,.92f),
        new("Garden","西庭院",-25,0,-19,.6f,-18,44,8.2f,.47f),
        new("Tea","东庭院",25,0,25.96f,1.46f,12,38,8.7f,.7f),
        new("Music","钢琴厅",0,16.1f,0,16.3f,-12,42,8.9f,.92f),
        new("Entry","主入口",0,-14.6f,0,-16.8f,166,38,7.9f,.69f)
    };
    private readonly GuidePin[] _salons = new GuidePin[Places.Length];

    private bool VisitSalon(int slot)
    {
        if (_sceneRig == null || Walking || _sceneRig.ViewedFloor != 0) return false;
        var place = Places[slot];
        CloseScenePanels();
        ClearWorldSelection();
        _sceneRig.FocusOnPoint(place.focus,true);
        _sceneRig.OrbitBy(place.yaw-_sceneRig.Yaw,place.pitch-_sceneRig.Pitch);
        _sceneRig.SetZoom(place.zoom);
        ForceAllRefresh();
        RefreshSceneControls();
        return true;
    }

    private void DrawSalons(Camera cam,bool lobby,Rect visible,Vector2 origin,float scale)
    {
        if (!lobby)
        {
            foreach(var pin in _salons) pin?.Hide();
            return;
        }

        // In portrait each courtyard is only about twelve world units from a
        // salon. Size the labels against projected distance, not screen width.
        float unit = cam.pixelHeight * Mathf.Abs(cam.transform.forward.y) / (2*scale*cam.orthographicSize);
        float width = Mathf.Clamp(unit*12-2,38,GameText.UseChinese?68:78);
        float height = Mathf.Clamp(unit*6.5f,27,39);
        for (int i=0;i<Places.Length;i++)
        {
            var place = Places[i];
            Vector2 p = cam.WorldToScreenPoint(place.pin);
            var size = new Vector2(width,height)*scale;
            var box = new Rect(p-size*.5f,size);
            bool hide = !visible.Contains(box.min) || !visible.Contains(box.max)
                || (_deskPin != null && _deskPin.hit.Overlaps(box));
            for (int k=0;k<i&&!hide;k++)
                if (_salons[k]!=null && _salons[k].hit.Overlaps(box)) hide=true;
            if (hide) { _salons[i]?.Hide(); continue; }
            var label = _salons[i] ??= new GuidePin("LobbyPlace"+i,_guideLayer);
            label.PlaceName(i,place.Name);
            label.Place(box,origin,scale);
        }
    }
}
