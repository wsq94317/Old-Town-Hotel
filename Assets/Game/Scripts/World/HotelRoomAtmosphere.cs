using System.Collections.Generic;
using UnityEngine;

/// <summary>Visual state of a guest room. The ledger, furniture view and studio own the actual contents.</summary>
[DisallowMultipleComponent]
public sealed class HotelRoomAtmosphere : MonoBehaviour
{
    // HotelVisualReview.Combine bakes the model by finish. The named TableLamp then
    // has no renderers left. Only toggle finishes unique to removable fittings,
    // never the wall, window frame, glazing, or skirting shared with the building.
    private static readonly HashSet<string> Removable = new HashSet<string>
    {
        "TableLamp", "Drawer", "DrawerPull", "BedsideCabinet",
        "Craft_Glow_FFE0A1", "Craft_Glow_FFEBCD", "Craft_Brass_B38B44", "Craft_Brass_D8B56D",
        "Craft_Walnut_88613C", "Craft_Walnut_B58950", "Craft_Brass_E9C97B",
        "Curtain", "CurtainRod", "CurtainTie", "FramedArt", "ArtMount", "ArtLandscape",
        "Craft_Linen_417D75", "Craft_Brass_CCA75D", "Craft_Linen_DAB76B",
        "Craft_Walnut_C19A58", "Craft_Plain_F7E4BE", "Craft_Plain_6E9A92"
    };

    private readonly List<GameObject> _fittings = new List<GameObject>();
    private RoomSceneBinder _binder;
    private RoomFurnitureView _furniture;
    private Transform _ruins, _fixtures, _bed, _defaults, _clues, _wreckage, _cleared, _repair;
    private Renderer _entry, _floor, _backWall, _glass;
    private Material _originalFloor, _openWall, _dustyFloor, _dustyWall, _originalGlass, _dustyGlass;
    private RoomSimState _shown = (RoomSimState)(-1);
    private bool _custom, _stripped, _damagedBed, _underRepair;
    private HotelGalleryArt.Traveller _traveller;
    private GuestComfort _delivered;
    private float _tick;

    internal void Install(Transform defaults, Renderer entry, Transform wreckage, Color colour, Color wall)
    {
        _binder = GetComponent<RoomSceneBinder>();
        _furniture = GetComponent<RoomFurnitureView>();
        _ruins = transform.Find("RevivalRuins");
        _defaults = defaults;
        _entry = entry;
        _wreckage = wreckage;
        _fittings.Clear();
        // The brass corridor sconce is part of this numbered doorway, outside the room root.
        AddFitting(transform.parent?.Find("ArtPass_LowPoly/WallLamp_" + _binder.RoomNumber));
        var shell = transform.Find("RevivalArchitecture");
        if (shell != null)
        {
            // Accept both editable primitives and the packaged combined meshes.
            var pieces = shell.Find("CombinedArt") ?? shell;
            AlignCombinedShell(pieces);
            AlignWindowToSleepingArea(pieces);
            foreach (Transform part in pieces)
            {
                string id = part.name;
                if (Removable.Contains(id)) AddFitting(part);
                if (id is "OakFloor" or "Craft_Walnut_AF8A5D") _floor = part.GetComponent<Renderer>();
                if (id is "BackWall" or "Craft_Plaster_A3B3A0") _backWall = part.GetComponent<Renderer>();
                if (id is "DaylightGlass" or "Craft_Glass_A7D3D5") _glass = part.GetComponent<Renderer>();
                if (id is "Curtain" or "Craft_Linen_417D75")
                    part.GetComponent<Renderer>().sharedMaterial = HotelSurfaceLibrary.For("Curtain", colour);
            }
            if (pieces != shell) AddFitting(shell.Find("TableLamp"));
        }
        if (_floor != null) _originalFloor = _floor.sharedMaterial;
        if (_glass != null) _originalGlass = _glass.sharedMaterial;
        _openWall = HotelSurfaceLibrary.For("Wall", wall);
        _dustyWall = HotelSurfaceLibrary.For("Wall", HotelVisualStyle.C("#8D887A"));
        _dustyFloor = HotelSurfaceLibrary.For("Wood", HotelVisualStyle.C("#877865"));
        _dustyGlass = HotelSurfaceLibrary.For("Tile", HotelVisualStyle.C("#748785"));

        // Retire the original identical trunk and seven piles only after the new kit exists.
        if (_wreckage != null)
            foreach (Transform piece in _ruins)
                if (piece.name is "CombinedArt" or "Rubble" or "BrokenPlank" or "AbandonedTrunk" or "TrunkStrap")
                    piece.gameObject.SetActive(false);

        // Never flash a working lamp behind the loading screen before the ledger exists.
        SetOpen(false);
        RefreshNow();
    }

    private void AlignWindowToSleepingArea(Transform pieces)
    {
        // The packaged back wall is split by finish. Move the six window
        // finishes together, leaving the bathroom sink and toilet unobstructed.
        // Use actual centres, not incremental offsets, so reinstall is idempotent.
        var glass = pieces.Find("Craft_Glass_A7D3D5");
        if (glass == null || !glass.TryGetComponent<MeshFilter>(out var filter) || filter.sharedMesh == null)
            return;
        Vector3 centre = transform.InverseTransformPoint(glass.TransformPoint(filter.sharedMesh.bounds.center));
        var shift = new Vector3(-.58f - centre.x, 1.75f - centre.y, 0);
        if (shift.sqrMagnitude < .000001f) return;
        foreach (Transform part in pieces)
        {
            if (part.name is "Craft_Walnut_F4DDB3" or "Craft_Glass_A7D3D5" or "Craft_Plain_F4DDB3"
                or "Craft_Linen_417D75" or "Craft_Linen_DAB76B" or "Craft_Brass_CCA75D")
                part.localPosition += shift;
            else if (part.name is "Craft_Walnut_C19A58" or "Craft_Plain_F7E4BE" or "Craft_Plain_6E9A92")
                part.localPosition += new Vector3(2.8f, -.18f, 0);
        }
    }

    private void AlignCombinedShell(Transform pieces)
    {
        // Some packed rooms carry the opposite doorway's shell. The editable
        // lamp anchor, real light and furniture already face the correct way.
        // Inspect the mesh bounds, which also work on a hidden upper floor.
        var glass = pieces.Find("Craft_Glass_A7D3D5");
        if (glass == null || !glass.TryGetComponent<MeshFilter>(out var pane) || pane.sharedMesh == null)
            return;
        var centre = transform.InverseTransformPoint(glass.TransformPoint(pane.sharedMesh.bounds.center));
        if (centre.z * HotelFloorPlan.LocalDoorSide(transform) <= 0) return;
        Vector3 scale = pieces.localScale;
        scale.z = -scale.z;
        pieces.localScale = scale;
    }

    private void AddFitting(Transform part)
    {
        if (part != null && part.gameObject.activeSelf) _fittings.Add(part.gameObject);
    }

    private void OnEnable()
    {
        _tick = 0;
        _shown = (RoomSimState)(-1);
    }

    private void LateUpdate() => Tick();

    private void Tick()
    {
        _tick -= Time.unscaledDeltaTime;
        if (_tick > 0) return;
        if (_binder == null)
        {
            _binder = GetComponent<RoomSceneBinder>();
            _furniture = GetComponent<RoomFurnitureView>();
            _ruins = transform.Find("RevivalRuins");
        }
        var sim = HotelSimSceneBridge.Instance?.Sim;
        if (sim == null || _binder == null || !sim.Rooms.Contains(_binder.RoomNumber)) return;
        _tick = .2f;
        Sync(sim);
    }

    public void RefreshNow()
    {
        _tick = 0;
        _shown = (RoomSimState)(-1);
        Tick();
    }

    // The manager's work is a preview. It never changes task progress, furniture or
    // the room's sellable state. On cancellation, restore the normal dirty scene.
    private Transform _roundTowel, _roundMarks;
    private int _roundSpots = -1;

    internal void PreviewTurn(int completed)
    {
        _roundSpots = completed;
        RefreshNow();
    }

    private void ShowRoundClues(bool preview, bool custom)
    {
        if (preview && (_roundTowel == null || _roundMarks == null))
            HotelGalleryArt.TurnProps(transform, out _roundTowel, out _roundMarks);
        if (preview && _roundTowel != null && _roundMarks != null)
        {
            // A studio room may have furniture where our normal pile sits. Keep
            // its towel in the central aisle and the slippers near the entrance.
            float back = -HotelFloorPlan.LocalDoorSide(transform);
            _roundTowel.localScale = new Vector3(1, 1, back) * (custom ? .67f : 1);
            _roundTowel.localPosition = custom ? new Vector3(-.39f,.052f,-.055f * back) : Vector3.zero;
            _roundMarks.localScale = new Vector3(1,1,back);
            _roundMarks.localPosition = new Vector3(0,.027f,0);
        }
        Toggle(_roundTowel, preview && (_roundSpots & 2) == 0);
        Toggle(_roundMarks, preview && (_roundSpots & 4) == 0);
    }

    private void Sync(HotelSim sim)
    {
        int number = _binder.RoomNumber;
        RoomSimState state = sim.Rooms.At(number).state;
        bool ruined = state == RoomSimState.Ruined;
        bool occupied = state == RoomSimState.Occupied;
        var traveller = occupied ? HotelGalleryArt.CurrentTraveller(sim, number) : HotelGalleryArt.Traveller.Legacy;
        var delivery = occupied && sim.TodaysVisit.day == sim.Clock.CurrentDay && sim.TodaysVisit.room == number
            ? sim.TodaysVisit.given : GuestComfort.None;
        bool custom = sim.RoomDesigns.For(number) != null;
        bool stripped = ruined && (sim.Renovations.IsRenovating(number) ||
            sim.Clearing.IsClearing(number) && sim.Clearing.ProgressOf(number) >= .5f);
        var bed = ruined || _furniture == null ? null : _furniture.FindModel(FurnitureSlot.Bed);
        bool damaged = bed != null && (bed.localScale.y < .9f || (bed.localRotation * Vector3.up).y < .9999f);
        bool repairing = state == RoomSimState.Blocked && !sim.Renovations.IsRenovating(number);
        if (_shown == state && _delivered == delivery && _traveller == traveller && _underRepair == repairing && _custom == custom && _bed == bed &&
            _stripped == stripped && _damagedBed == damaged && _fixtures != null) return;

        if (_shown != state || _fixtures == null)
        {
            SetOpen(!ruined);
            Toggle(_ruins, ruined);
        }
        if (_wreckage != null)
        {
            Toggle(_wreckage, !stripped);
            if (stripped && _cleared == null) _cleared = HotelGalleryArt.WorkFloor(_wreckage.parent);
            Toggle(_cleared, stripped);
        }
        if (custom)
        {
            // Rare in normal play, but a restored design may still carry its old decorative models.
            Toggle(transform.Find("CustomDecorations"), !ruined);
        }
        if (repairing && _repair == null && _defaults != null)
            _repair = HotelGalleryArt.RepairNotice(_defaults);
        Toggle(_repair, repairing);
        if (_clues != null) Toggle(_clues, false);
        bool preview = _roundSpots >= 0 && state == RoomSimState.Dirty;
        ShowRoundClues(preview, custom);
        _clues = _defaults != null && !custom && !ruined && !preview
            ? HotelGalleryArt.GuestClues(_defaults, state, traveller) : null;
        Toggle(_clues, true);
        if (bed != null)
            HotelGalleryArt.DressActiveBed(bed, number, !custom && !damaged,
                !damaged && (state is RoomSimState.Dirty or RoomSimState.Cleaning) && (!preview || (_roundSpots & 1) == 0),
                occupied && !damaged, traveller,delivery);
        _delivered = delivery;
        _traveller = traveller;
        _underRepair = repairing;

        _shown = state;
        _bed = bed;
        _damagedBed = damaged;
        _custom = custom;
        _stripped = stripped;
    }

    private void SetOpen(bool open)
    {
        // The lighting director considers only active fixtures. Switching the root
        // avoids fighting its distance-based light budget on subsequent frames.
        if (_fixtures == null) _fixtures = transform.Find("InteriorFixtures");
        if (_fixtures != null && !open && _fixtures.gameObject.activeSelf)
            foreach (var light in _fixtures.GetComponentsInChildren<Light>(true)) light.enabled = false;
        Toggle(_fixtures, open);
        // The furniture root may be created only when a hidden upper floor first opens.
        Toggle(transform.Find("Furniture"), open);
        foreach (var fitting in _fittings)
            if (fitting != null && fitting.activeSelf != open) fitting.SetActive(open);
        if (_entry != null) _entry.enabled = open;
        if (_floor != null) _floor.sharedMaterial = open ? _originalFloor : _dustyFloor;
        if (_backWall != null) _backWall.sharedMaterial = open ? _openWall : _dustyWall;
        if (_glass != null) _glass.sharedMaterial = open ? _originalGlass : _dustyGlass;
    }

    private static void Toggle(Transform node, bool active)
    {
        if (node != null && node.gameObject.activeSelf != active) node.gameObject.SetActive(active);
    }
}
