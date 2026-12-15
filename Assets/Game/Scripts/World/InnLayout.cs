using Unity.AI.Navigation;
using UnityEngine;

// The authored scene holds the historic hotel. Select the actual rooms and rebuild
// the floor plates before navigation, the room ledger and staff are initialized.
public static class InnLayout
{
    public static void Prepare(Transform world, Transform data)
    {
        var removed = new GameObject("UnusedHotelParts");
        removed.SetActive(false);
        var discard = removed.transform;
        foreach (var key in data.GetComponentsInChildren<Room2DEntity>(true))
            if (!HotelFloorPlan.HasRoom(key.roomNumber)) key.transform.SetParent(discard, false);

        MoveOut(world.Find("CourtyardGround"), discard);
        var elevator = world.Find("Elevator");
        for (int storey = 1; storey <= FloorMath.FloorCount; storey++)
        {
            var door = elevator != null ? elevator.Find("ElevatorDoor_F" + storey) : null;
            var floor = world.Find("Floor" + storey);
            if (storey > HotelFloorPlan.Floors)
            {
                MoveOut(door, discard);
                MoveOut(floor, discard);
                continue;
            }
            if (door != null) ShiftLift(door);
            bool guest = storey > 1 && storey <= HotelFloorPlan.GuestFloors + 1;
            if (floor == null) continue;
            MoveOut(floor.Find("CourtyardLayout_v1"), discard);
            var ground = floor.Find("Ground");
            if (ground != null)
            {
                ground.localScale = new Vector3(HotelFloorPlan.Width, .2f, HotelFloorPlan.Depth);
                foreach (var collider in ground.GetComponents<Collider>()) collider.enabled = false;
                if (ground.TryGetComponent<Renderer>(out var renderer)) renderer.enabled = false;
            }
            var art = floor.Find("ArtPass_LowPoly");
            for (int i = floor.childCount - 1; i >= 0; i--)
            {
                var t = floor.GetChild(i);
                if (t.name == "ElevatorPad" || t.name == "ElevatorShaft") ShiftLift(t);
                else if (guest && UnusedKey(t.name)) MoveOut(t, discard);
            }
            if (art != null)
            {
                for (int i = art.childCount - 1; i >= 0; i--)
                {
                    var t = art.GetChild(i);
                    // Baked trim is in a combined static mesh. Moving its transform
                    // leaves the vertices behind. Build fresh joinery on the new grid.
                    if (t.name == "ElevatorFrame_LP" || t.name == "ElevatorLobbyRug"
                        || storey >= 4 && (t.name.StartsWith("CutawayTrim") || t.name.StartsWith("BrassInlay"))
                        || guest && (t.name.StartsWith("Frame_") || t.name.StartsWith("WallLamp_")
                            || t.name.StartsWith("RoomPlaque_") || t.name == "HousekeepingCart" || t.name == "Plant"))
                        MoveOut(t, discard);
                }
            }
            var plate = HotelCharacterArt.Joint(floor, "InnFloor", Vector3.zero);
            BuildEnvelope(plate, guest);
            if (guest)
            {
                var linen = floor.Find("Floor" + storey + "HskSupportAnchor");
                if (linen != null) linen.localPosition = HotelFloorPlan.Linen;
                else HotelCharacterArt.Joint(floor, "Floor" + storey + "HskSupportAnchor", HotelFloorPlan.Linen);
            }
            if (storey == 1) InstallLobby(floor, art);
            if (CourtyardAmenities.OnFloor(storey - 1))
            {
                MoveOut(floor.Find("FloorTitle"),discard);
                CourtyardAmenities.LayOut(floor, storey - 1);
            }
        }
        Object.Destroy(removed);
    }

    private static void MoveOut(Transform t, Transform discard)
    {
        if (t != null) t.SetParent(discard, false);
    }

    private static bool UnusedKey(string name)
    {
        if (!name.StartsWith("Room_") && !name.StartsWith("Door_") && !name.StartsWith("Frame_")
            && !name.StartsWith("WallLamp_") && !name.StartsWith("RoomPlaque_")) return false;
        return int.TryParse(name.Substring(name.LastIndexOf('_') + 1), out int n) && !HotelFloorPlan.HasRoom(n);
    }

    private static void ShiftLift(Transform t)
    {
        t.localPosition += Vector3.right * (HotelFloorPlan.LiftX - 9.3f);
    }

    private static void BuildEnvelope(Transform floor, bool guest)
    {
        float width = HotelFloorPlan.Width, depth = HotelFloorPlan.Depth;
        void Solid(string name, Vector3 centre, Vector3 size, string colour)
        {
            var piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
            piece.name = name;
            piece.transform.SetParent(floor, false);
            piece.transform.localPosition = centre;
            piece.transform.localScale = size;
            piece.GetComponent<Renderer>().sharedMaterial = HotelSurfaceLibrary.For(name, HotelVisualStyle.C(colour));
        }
        Solid("InnFloorSlab", new Vector3(0, -.10f, 0), new Vector3(width, .2f, depth), guest ? "#D3B587" : "#D7C19A");
        Solid("Wall_N", new Vector3(0,.46f,depth/2), new Vector3(width, .92f, .18f), "#DAC79F");
        foreach (int side in new[] { -1, 1 })
            Solid("Wall_End", new Vector3(side * width / 2, .38f, 0), new Vector3(.18f, .76f, depth), "#D5C7AA");
        if (guest)
        {
            // Keep guests and staff out of the narrow windowsill outside each set of rooms.
            foreach (int side in new[] { -1, 1 })
                Block(floor, "WindowBox", -2.5f, side * 7.27f, width - 5, 1.48f);
        }
    }

    private static void Block(Transform parent, string name, float x, float z, float width, float depth)
    {
        var volume = HotelCharacterArt.Joint(parent, name, new Vector3(x, 0, z))
            .gameObject.AddComponent<NavMeshModifierVolume>();
        volume.center = new Vector3(0, .26f, 0);
        volume.size = new Vector3(width, 1, depth);
        volume.area = 1;
    }

    private static void InstallLobby(Transform floor, Transform art)
    {
        var root = HotelCharacterArt.Joint(floor, HotelLobbyPlan.RootName, Vector3.zero);
        if (art != null)
            foreach (Transform t in art)
                if (t.name.StartsWith("CutawayTrim") || t.name.StartsWith("BrassInlay") || t.name == "EntranceCanopy")
                    t.gameObject.SetActive(false);
        foreach (string name in new[] { "LoungeAnchor", "LoungePantryAnchor", "LuggageStorageAnchor", "ManagerOfficeReservedAnchor" })
        {
            var anchor = floor.Find(name);
            if (anchor == null) continue;
            foreach (Transform child in anchor)
                if (child.name == "Sign" || child.name == "ReservedOutline") child.gameObject.SetActive(false);
        }
        var staff = floor.Find("LobbyStaffBreakRoomAnchor");
        if (staff != null) staff.localPosition = HotelLobbyPlan.BreakRoom;
        var office = floor.Find("ManagerOfficeReservedAnchor");
        if (office != null) office.localPosition = HotelLobbyPlan.Office;
        if (HotelFloorPlan.Floors < 4)
            HotelCharacterArt.Joint(floor, "KitchenAnchor", new Vector3(10.7f, 0, 5.55f));

        HotelLobbyPlaque.Create(root, "ReceptionSign", HotelLobbyPlaque.ReceptionPosition, "前台", "Reception", 3.42f, true);
        HotelLobbyPlaque.Create(root, "OfficeSign", HotelLobbyPlan.Office + new Vector3(0, 1.78f, 1.42f), "办公室", "Office");
        HotelLobbyPlaque.Create(root, "LoungeSign", new Vector3(-6.38f, 1.72f, 3.42f), "休闲吧", "Lounge");
        HotelLobbyPlaque.Create(root, "LuggageSign", new Vector3(4.1f, 1.95f, 2.78f), "行李寄存", "Luggage");
        var board = HotelLobbyPlan.Window;
        Block(root, "WindowSign", board.x, board.z, 1.57f, .98f);
        // The grand piano and its stool remain in place between concerts.
        var piano = HotelLobbyPlan.InnPiano;
        Block(root, "GrandPiano", piano.x, piano.z, 2.52f, 3.96f);
        root.Find("GrandPiano").localRotation = Quaternion.Euler(0, -27, 0);
        var tea = HotelLobbyPlan.InnTea;
        Block(root, "TeaTable", tea.x, tea.z, 1.13f, 1.13f);
        Block(root, "StockRack", HotelLobbyPlan.Warehouse.x, HotelLobbyPlan.Warehouse.z + .15f, 3.04f, 1.44f);
        Block(root, "OfficeDesk", HotelLobbyPlan.Office.x, HotelLobbyPlan.Office.z - .62f, 2.58f, 1.2f);
        Block(root, "LoungeSofa", HotelLobbyPlan.BreakRoom.x - 1.85f, HotelLobbyPlan.BreakRoom.z, 1.42f, 3.29f);
    }
}
