using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Materializes the furniture ledger inside a visible room.
/// The simulation remains authoritative; this component only creates and updates art.
/// </summary>
[DisallowMultipleComponent]
public class RoomFurnitureView : MonoBehaviour
{
    [SerializeField] private int roomNumber;

    private readonly Dictionary<int, GameObject> _modelsByInstance =
        new Dictionary<int, GameObject>();
    private readonly Dictionary<int, int> _kindByInstance =
        new Dictionary<int, int>();
    private readonly Dictionary<int, int> _variantByInstance =
        new Dictionary<int, int>();
    private readonly List<int> _scratchGone = new List<int>();

    private Transform _root;
    private float _refreshTimer;
    private bool _doorOnPositiveZ;

    public void ConfigureRoomNumber(int number)
    {
        roomNumber = number;
        _doorOnPositiveZ = HotelFloorPlan.LocalDoorSide(transform)>0;
    }

    private void OnEnable()
    {
        var preview = transform.Find("RevivalFurniturePreview");
        if (Application.isPlaying && preview != null) preview.gameObject.SetActive(false);
        if (roomNumber <= 0) roomNumber = RoomSceneBinder.ParseRoomNumber(gameObject.name);
        _doorOnPositiveZ = HotelFloorPlan.LocalDoorSide(transform)>0;
        EnsureRoot();
        if(Application.isPlaying&&GetComponent<RoomDecorationView>()==null)gameObject.AddComponent<RoomDecorationView>();
        _refreshTimer = 0f;
    }

    private void EnsureRoot()
    {
        Transform existing = transform.Find("Furniture");
        if (existing == null)
        {
            var go = new GameObject("Furniture");
            go.layer = LowPolyHotelKit.ArtLayer;
            go.transform.SetParent(transform, false);
            existing = go.transform;
        }
        _root = existing;
    }

    private void Update()
    {
        HotelSimSceneBridge bridge = HotelSimSceneBridge.Instance;
        if (bridge == null || bridge.Sim == null || roomNumber <= 0) return;
        // A delegated shift, a room purchase and morning handovers can all
        // change the ledger while the player has the hotel clock stopped.
        _refreshTimer -= Time.unscaledDeltaTime;
        if (_refreshTimer > 0f) return;
        _refreshTimer = 0.5f;
        Sync(bridge.Sim);
    }

    public void RefreshNow(){var sim=HotelSimSceneBridge.Instance?.Sim;if(sim!=null)Sync(sim);}

    public Transform FindModel(FurnitureSlot slot)
    {
        foreach (var pair in _modelsByInstance)
            if (pair.Value != null && _kindByInstance.TryGetValue(pair.Key, out var id)
                && FurnitureCatalog.TryGet(id, out var kind) && kind.slot == slot)
                return pair.Value.transform;
        return null;
    }

    private void Sync(HotelSim sim)
    {
        IReadOnlyList<FurnitureInstance> items = sim.Furniture.InRoom(roomNumber);
        for (int i = 0; i < items.Count; i++)
        {
            FurnitureInstance item = items[i];
            bool missing = !_modelsByInstance.TryGetValue(item.instanceId, out GameObject model)
                           || model == null;
            bool changedKind = _kindByInstance.TryGetValue(item.instanceId, out int shownKind)
                               && shownKind != item.kindId;
            bool changedVariant = _variantByInstance.TryGetValue(item.instanceId, out int shownVariant)
                                  && shownVariant != item.visualVariantId;
            if (missing || changedKind || changedVariant)
            {
                if (model != null) Destroy(model);
                model = BuildModel(item);
                if (model == null) continue;
                _modelsByInstance[item.instanceId] = model;
                _kindByInstance[item.instanceId] = item.kindId;
                _variantByInstance[item.instanceId] = item.visualVariantId;
            }
            UpdateModel(model, item);
        }

        _scratchGone.Clear();
        foreach (KeyValuePair<int, GameObject> pair in _modelsByInstance)
        {
            bool stillThere = false;
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i].instanceId != pair.Key) continue;
                stillThere = true;
                break;
            }
            if (!stillThere) _scratchGone.Add(pair.Key);
        }

        for (int i = 0; i < _scratchGone.Count; i++)
        {
            int instanceId = _scratchGone[i];
            if (_modelsByInstance.TryGetValue(instanceId, out GameObject model) && model != null)
                Destroy(model);
            _modelsByInstance.Remove(instanceId);
            _kindByInstance.Remove(instanceId);
            _variantByInstance.Remove(instanceId);
        }
    }

    private GameObject BuildModel(FurnitureInstance item)
    {
        if (!FurnitureCatalog.TryGet(item.kindId, out FurnitureKind kind)) return null;
        GameObject model = FurnitureVisualLibrary.Create(kind, item.visualVariantId);
        HotelGalleryArt.DressFurniture(model, kind.kindId, item.visualVariantId);
        model.name = kind.name + "_" + item.instanceId;
        model.transform.SetParent(_root, false);
        LowPolyHotelKit.SetLayerRecursively(model, LowPolyHotelKit.ArtLayer);
        LowPolyHotelKit.RemoveColliders(model);
        return model;
    }

    private void UpdateModel(GameObject model, FurnitureInstance item)
    {
        if (!FurnitureCatalog.TryGet(item.kindId, out FurnitureKind kind)) return;

        float x = item.posX;
        float z = item.posY;
        if (FurnitureAnchors.TryGet(item.anchorId, _doorOnPositiveZ, out FurnitureAnchor anchor))
        {
            x = anchor.localX;
            z = anchor.localZ;
        }

        if (kind.slot == FurnitureSlot.Bed && item.anchorId == 1) { x = -.65f; z = _doorOnPositiveZ ? -1.1f : 1.1f; }
        if (kind.slot == FurnitureSlot.Seating && item.anchorId == 4) z += _doorOnPositiveZ ? .65f : -.65f;
        model.transform.localPosition = new Vector3(x, 0f, z);

        float roomFacing = _doorOnPositiveZ ? 180f : 0f;
        float faultTilt = item.IsFaulted ? (item.taped ? 2.5f : 7f) : 0f;
        if (item.wrecked)
        {
            model.transform.localRotation = Quaternion.Euler(0f, roomFacing, 7f);
            model.transform.localScale = new Vector3(1f, 0.28f, 1f);
        }
        else
        {
            model.transform.localRotation = Quaternion.Euler(0f, roomFacing, faultTilt);
            model.transform.localScale = Vector3.one;
        }

        var designed=HotelSimSceneBridge.Instance?.Sim?.RoomDesigns.For(roomNumber);
        if(designed!=null){
            var pose=designed.pieces.Find(p=>!p.IsDecoration&&p.instanceId==item.instanceId&&p.kindId==item.kindId)
                ??RoomDesignGeometry.DefaultFurniture(item,item.instanceId);
            model.transform.localPosition=HotelRoomDesignArt.LocalPosition(pose,_doorOnPositiveZ);
            model.transform.localRotation=Quaternion.Euler(0,HotelRoomDesignArt.LocalYaw(pose,_doorOnPositiveZ),item.IsFaulted?faultTilt:0);
            RoomDecorationView.AddObstacle(model,item.kindId);
        }

        // Wall-mounted pieces sit above the floor; all other procedural models use floor-level origins.
        if (kind.slot == FurnitureSlot.Wall)
            model.transform.localPosition += Vector3.up * 0.10f;

        LowPolyHotelKit.ApplyFurnitureCondition(model, item);
    }
}
