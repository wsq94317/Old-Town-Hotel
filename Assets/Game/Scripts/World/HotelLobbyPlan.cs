using Unity.AI.Navigation;
using UnityEngine;

/// <summary>The service bays follow the five-metre rhythm of the existing south lockers.</summary>
public static class HotelLobbyPlan
{
    public static Vector3 BreakRoom => HotelFloorPlan.Compact
        ? new Vector3(-12.2f, 0, 4.65f) : new Vector3(-25, 0, -15.7f);
    public static Vector3 Office => HotelFloorPlan.Compact
        ? new Vector3(-12.2f, 0, -4.6f) : new Vector3(-30, 0, -15.7f);
    public static Vector3 Warehouse => HotelFloorPlan.Compact
        ? new Vector3(-12.35f, 0, -.91f) : new Vector3(-35, 0, -16);
    internal static Vector3 Window => HotelFloorPlan.Compact
        ? new Vector3(2.615f,0,-5.065f) : new Vector3(2.765f,0,-15.49f);
    internal static readonly Vector3 InnTea = new Vector3(11.69f, 0, -4.882f);
    internal static readonly Vector3 InnPiano = new Vector3(-6.09f, 0, -4.11f);
    internal const string RootName = "ServiceWing";
    internal const float DoorZ = -13.44f;
    internal const float BackZ = -18.04f;

    // The courtyard layout already exists in the shipped prefab. Apply to loaded instances
    // as well as newly expanded hotels, before the common bake and the staff spawner's Start.
    internal static void Install(Transform floor)
    {
        if (floor == null || floor.Find("CourtyardLayout_v1/PublicWing_2") == null ||
            floor.Find(RootName) != null) return;
        Transform root = HotelCharacterArt.Joint(floor, RootName, Vector3.zero);
        var room = floor.Find("LobbyStaffBreakRoomAnchor");
        var office = floor.Find("ManagerOfficeReservedAnchor");
        if (room != null) room.localPosition = BreakRoom;
        if (office != null) office.localPosition = Office;

        var plan = floor.Find("CourtyardLayout_v1");
        HotelBuildingLayout.Sign(plan, "ReceptionOverviewSign", "前台",
            new Vector3(0, .18f, .17f), .21f, "#365D53");

        // The prototype portal still straddles the middle of the expanded entrance carpet.
        var art = floor.Find("ArtPass_LowPoly");
        if (art != null)
        {
            var canopy = art.Find("EntranceCanopy");
            // The old posts are marked BatchingStatic and cannot move in a player build.
            if (canopy != null) canopy.gameObject.SetActive(false);
            foreach (Transform child in art)
                if (child.name == "CutawayTrim_S" || child.name.StartsWith("BrassInlay_"))
                    child.gameObject.SetActive(false);
        }
        foreach (string name in new[] { "LoungeAnchor", "LoungePantryAnchor", "LuggageStorageAnchor", "ManagerOfficeReservedAnchor" })
        {
            var anchor = floor.Find(name);
            if (anchor == null) continue;
            foreach (Transform child in anchor)
                if (child.name == "Sign" || child.name == "ReservedOutline") child.gameObject.SetActive(false);
        }
        HotelLobbyPlaque.Create(root, "ReceptionSign", HotelLobbyPlaque.ReceptionPosition,
            "前台", "Reception", 3.42f, true);
        HotelLobbyPlaque.Create(root, "TourGroupSign", new Vector3(24.66f, 2.85f, -16.94f),
            "旅行团集合处", "Tour meeting point", 3.36f);
        HotelLobbyPlaque.Create(root, "OfficeSign", new Vector3(Office.x, 1.78f, DoorZ),
            "办公室", "Office");
        HotelLobbyPlaque.Create(root, "LoungeSign", new Vector3(-6.38f, 1.72f, 3.42f),
            "休闲吧", "Lounge");
        HotelLobbyPlaque.Create(root, "LuggageSign", new Vector3(4.1f, 1.95f, 2.78f),
            "行李寄存", "Luggage");

        // Fixed footprints are part of the one existing bake. Modifiers leave the tap
        // ray and the floors above untouched and survive a later regeneration of the mesh.
        void Block(string name, float x, float z, float width, float depth)
        {
            var node = HotelCharacterArt.Joint(root, name, new Vector3(x, 0, z));
            var volume = node.gameObject.AddComponent<NavMeshModifierVolume>();
            volume.center = new Vector3(0, .26f, 0);
            volume.size = new Vector3(width, 1, depth);
            volume.area = 1; // Built-in Not Walkable
        }
        Block("WindowSign", Window.x, Window.z, 1.57f, .98f);
        Block("SouthLockers", -25, -18.93f, 25.45f, 2.31f);
        Block("LinenRacks", -27.5f, -7.89f, 20.45f, 2.58f);
        Block("DispatchBench", -15, -8.04f, 4.4f, 2.5f);
        for (int bay = 0; bay < 5; ++bay)
        {
            float x = Warehouse.x + bay * 5;
            if (bay != 3) Block("Partition", x - 2.5f, -15.74f, .74f, 4.86f);
            foreach (int side in new[] { -1, 1 })
                Block("DoorReturn", x + side * 1.86f, DoorZ, 1.78f, .75f);
        }
        Block("EndPartition", -12.5f, -15.74f, .74f, 4.86f);
        Block("StockRack", Warehouse.x, Warehouse.z + .15f, 3.04f, 1.44f);
        Block("OfficeDesk", Office.x, -16.95f, 3.21f, 1.68f);
        Block("LoungeSofa", -26.85f, BreakRoom.z, 1.66f, 3.29f);
        Block("TeaNook", -19.1f, BreakRoom.z, 3.44f, 3.43f);
        Block("TeaCounter", -21.18f, -17.55f, 2.32f, 1.19f);
        Block("LinenTrolley", -14.93f, -16.45f, 3.22f, 2.12f);

        // A straight diagonal from the west post to the desk would clip the two
        // arrival lounge tables. Keep the cross aisle between them completely open.
        foreach (int side in new[] { -1, 1 })
        {
            Block("WindowSeats", side * 6.48f, -16.33f, 5.57f, 5.01f);
            Block("ArrivalSeats", side * 6.1f, -8.65f, 3.98f, 3.84f);
        }
    }
}
