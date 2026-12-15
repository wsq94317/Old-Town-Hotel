using UnityEngine;
using UnityEngine.AI;

[DisallowMultipleComponent]
public sealed class RoomDecorationView:MonoBehaviour
{
    private int _room,_revision=-1;private float _next;
    private readonly System.Collections.Generic.Dictionary<int,Transform> _byKind =
        new System.Collections.Generic.Dictionary<int,Transform>();

    internal Transform FindPiece(int kind)
    {
        Tick();
        return _byKind.TryGetValue(kind, out var obj) ? obj : null;
    }

    private Transform _shell,_decor;private bool _custom;
    private struct OriginalFixture
    {
        public Light light;
        public Color colour;
        public float intensity;
        public Vector3 position;
        public Quaternion rotation;
        public bool active;
    }
    private OriginalFixture[] _lights;
    public void RefreshNow(){_revision=-1;Tick();}
    private void OnEnable(){_room=GetComponent<RoomSceneBinder>().RoomNumber;_next=0;}
    private void Update(){_next-=Time.unscaledDeltaTime;if(_next>0)return;_next=.2f;Tick();}
    private void Tick()
    {
        var sim=HotelSimSceneBridge.Instance?.Sim;if(sim==null)return;
        _room=GetComponent<RoomSceneBinder>().RoomNumber;var plan=sim.RoomDesigns.For(_room);
        if(plan==null){if(_custom){Clear();SetOriginal(true);ApplyLighting(null);}_custom=false;_revision=-1;return;}
        if (_revision==plan.revision)
        {
            if (_lights == null) ApplyLighting(plan);
            return;
        }
        _revision=plan.revision;Clear();SetOriginal(false);_custom=true;
        bool positive=HotelFloorPlan.LocalDoorSide(transform)>0;
        _shell=HotelRoomDesignArt.CreateShell(transform,plan,positive);
        _decor=new GameObject("CustomDecorations").transform;_decor.SetParent(transform,false);
        foreach(var item in plan.pieces)if(item.IsDecoration&&RoomDecorCatalog.TryGet(item.kindId,out _)&&RoomDesignGeometry.Finite(item.x)&&RoomDesignGeometry.Finite(item.z)){
            var model=HotelRoomDesignArt.CreatePiece(item);model.transform.SetParent(_decor,false);
            model.transform.localPosition=HotelRoomDesignArt.LocalPosition(item,positive);model.transform.localRotation=Quaternion.Euler(0,HotelRoomDesignArt.LocalYaw(item,positive),0);
            if (!_byKind.ContainsKey(item.kindId)) _byKind.Add(item.kindId, model.transform);
            LowPolyHotelKit.SetLayerRecursively(model,LowPolyHotelKit.ArtLayer);AddObstacle(model,item.kindId);
        }
        ApplyLighting(plan);
    }
    public static void AddObstacle(GameObject model,int kind)
    {
        if (RoomDesignGeometry.Mount(kind) == RoomDecorMount.Wall)
            RoomWallDecoration.Track(model);
        var obstacle=model.GetComponent<NavMeshObstacle>();bool required=RoomDesignGeometry.Mount(kind)==RoomDecorMount.Floor;
        if(!required){if(obstacle!=null)obstacle.enabled=false;return;}
        if(obstacle==null)obstacle=model.AddComponent<NavMeshObstacle>();
        RoomDesignGeometry.Size(kind,out var w,out var d);obstacle.shape=NavMeshObstacleShape.Box;obstacle.center=new Vector3(0,.65f,0);obstacle.size=new Vector3(w,1.3f,d);
        obstacle.carving=true;obstacle.carveOnlyStationary=true;obstacle.carvingMoveThreshold=.05f;obstacle.carvingTimeToStationary=.05f;obstacle.enabled=true;
    }
    private void ApplyLighting(RoomDesignPlan plan)
    {
        if (_lights == null)
        {
            var root = transform.Find("InteriorFixtures");
            if (root == null) return;
            var fixtures = root.GetComponentsInChildren<Light>(true);
            if (fixtures.Length == 0) return;
            _lights = new OriginalFixture[fixtures.Length];
            for (int i=0; i<fixtures.Length; i++)
            {
                var fixture = fixtures[i];
                _lights[i] = new OriginalFixture {
                    light=fixture, colour=fixture.color, intensity=fixture.intensity,
                    position=fixture.transform.localPosition, rotation=fixture.transform.localRotation,
                    active=fixture.gameObject.activeSelf
                };
            }
        }
        int style = plan?.lighting ?? 0;
        foreach (var original in _lights)
        {
            var light = original.light;
            if (light == null) continue;
            light.color = style == 1 ? new Color(1,.76f,.49f) : style == 2 ? new Color(.88f,.96f,1)
                : style == 3 ? new Color(1,.68f,.76f) : original.colour;
            light.intensity=original.intensity * (style == 2 ? 1.18f : style == 3 ? .9f : 1);
            light.transform.localPosition=original.position;
            light.transform.localRotation=original.rotation;
            bool active=original.active;
            if (plan!=null && light.name=="BedsideWarmLight")
            {
                // The old cabinet and its table lamp disappear with the original
                // shell. Reuse their one light only if a floor lamp is installed.
                active = _byKind.TryGetValue(RoomDecorCatalog.Lamp,out var lamp) && lamp!=null;
                if (active)
                {
                    light.transform.localPosition=lamp.localPosition + Vector3.up * 1.1f;
                    light.intensity*=.65f;
                }
            }
            else if (plan!=null && light.name=="WindowDaylight")
            {
                var pos=original.position;
                pos.x=HotelRoomDesignArt.WindowCentre(plan);
                light.transform.localPosition=pos;
                light.transform.localRotation=Quaternion.LookRotation(new Vector3(0,.1f,0)-pos);
            }
            // HotelLightingDirector may re-enable nearby active fixtures.
            // Remove absent ones from that budget even after the camera moves.
            if (!active) light.enabled=false;
            light.gameObject.SetActive(active);
        }
    }
    private void SetOriginal(bool visible)
    {
        var art=transform.Find("RevivalArchitecture");if(art!=null)art.gameObject.SetActive(visible);
        foreach(string name in new[]{"Wall_Div","Wall_Corr_L","Wall_Corr_R"}){var part=transform.Find(name);if(part!=null&&part.TryGetComponent<Renderer>(out var renderer))renderer.enabled=visible;}
    }
    private void Clear(){_byKind.Clear();if(_shell!=null){_shell.gameObject.SetActive(false);Destroy(_shell.gameObject);}if(_decor!=null){_decor.gameObject.SetActive(false);Destroy(_decor.gameObject);}}
}
