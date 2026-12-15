using TMPro;
using UnityEngine;
using static HotelDetailMesh.Finish;

// The pitch of each leaf faces its lettering slightly up, towards the player.
// Both sides can be read from the street or from inside the hotel.
public sealed partial class HotelLobbyAtelier
{
    private readonly TextMeshPro[] _chalk = new TextMeshPro[2];
    private SpecialStatus _displayedStatus;
    private int _displayedRoom = -1, _displayedPrice;
    private bool _displayedChinese;

    internal static Bounds WindowBox => new Bounds(HotelLobbyPlan.Window + Vector3.up * .86f,
        new Vector3(1.62f, 1.72f, 1.03f));

    private void MakeWindowBoard()
    {
        var stand = HotelCharacterArt.Joint(_trim, "WindowBoard", HotelLobbyPlan.Window);
        var hardware = new HotelDetailMesh();
        hardware.Turn(Brass, new Vector3(0,1.674f,0), Vector3.right,12,
            .079f,-.84f,.086f,-.78f,.069f,-.73f,.069f,.73f,.086f,.78f,.079f,.84f);
        foreach (int side in new[] {-1,1})
        {
            hardware.Oval(Brass, side * .842f, 1.674f, 0,.087f,.14f,.14f);
            hardware.Box(Brass, side * .761f,.472f,0,.034f,.049f,.626f);
        }
        _owned.Add(hardware.Build(stand.gameObject,true));
        Mesh leaf = null;
        for (int i = 0; i < 2; ++i)
        {
            var panel = HotelCharacterArt.Joint(stand,i == 0 ? "Street" : "Lobby",
                new Vector3(0,.842f,i == 0 ? -.222f : .222f));
            panel.localRotation = Quaternion.Euler(14, i*180, 0);
            if (i == 0)
            {
                var b = new HotelDetailMesh();
                b.Box(Walnut,0,.128f,0,1.455f,1.364f,.085f,bevel:true);
                b.Box(Brass,0,.128f,-.043f,1.349f,1.273f,.023f);
                b.Box(Malachite,0,.128f,-.062f,1.308f,1.237f,.026f);
                foreach (int side in new[] {-1,1})
                {
                    b.Box(Oak,side*.709f,-.037f,0,.101f,1.658f,.122f,bevel:true);
                    b.Box(Brass,side*.709f,-.795f,0,.112f,.102f,.133f);
                    b.Oval(Brass,side*.711f,.666f,-.067f,.051f,.05f,.034f);
                    b.Oval(Brass,side*.711f,-.399f,-.067f,.051f,.05f,.034f);
                    b.Box(GoldThread,side*.359f,.585f,-.079f,.398f,.014f,.012f);
                }
                b.Loop(Brass,new Vector3(-.054f,.585f,-.085f),.051f,.051f,.014f);
                b.Box(Brass,.062f,.585f,-.085f,.147f,.029f,.022f);
                b.Box(Brass,.109f,.554f,-.085f,.026f,.05f,.022f);
                b.Box(Oak,0,-.493f,-.095f,1.389f,.076f,.146f,bevel:true);
                b.Box(Paper,.36f,-.437f,-.121f,.228f,.034f,.035f,12);
                b.Box(Opal,.107f,-.437f,-.134f,.167f,.034f,.035f,-5);
                leaf = b.Build(panel.gameObject,true);
                _owned.Add(leaf);
            }
            else
            {
                panel.gameObject.layer = 2;
                panel.gameObject.AddComponent<MeshFilter>().sharedMesh = leaf;
                panel.gameObject.AddComponent<MeshRenderer>().sharedMaterials =
                    stand.GetChild(0).GetComponent<MeshRenderer>().sharedMaterials;
            }
            var obj = new GameObject("Chalk", typeof(RectTransform)) { layer = 2 };
            obj.transform.SetParent(panel,false);
            obj.transform.localPosition = new Vector3(0,.025f,-.089f);
            var chalk = _chalk[i] = obj.AddComponent<TextMeshPro>();
            chalk.font = WorldManagementHud.PresentationFont;
            chalk.rectTransform.sizeDelta = new Vector2(1.229f,.86f);
            chalk.textWrappingMode = TextWrappingModes.NoWrap;
            chalk.alignment = TextAlignmentOptions.Center;
            chalk.enableAutoSizing = true;
            chalk.fontSizeMin = 1.25f;
            chalk.fontSizeMax = 2.8f;
            chalk.color = new Color32(255,245,210,255);
        }
    }

    private void RefreshWindowBoard(HotelSim sim)
    {
        if (sim == null || _chalk[0] == null) return;
        var card = sim.Special;
        var status = sim.ReadSpecialStatus();
        bool zh = GameText.UseChinese;
        if (status == _displayedStatus && card.room == _displayedRoom &&
            card.price == _displayedPrice && zh == _displayedChinese) return;
        _displayedStatus = status;
        _displayedRoom = card.room;
        _displayedPrice = card.price;
        _displayedChinese = zh;

        string head, body;
        if (status == SpecialStatus.None)
        {
            head = zh ? "今日推荐" : "TODAY";
            body = zh ? "选房  ›" : "Offer  ›";
        }
        else if (status == SpecialStatus.OnBoard || status == SpecialStatus.Sold ||
            status == SpecialStatus.Turnover)
        {
            head = status == SpecialStatus.Sold ? card.room + (zh ? "  已售" : "  SOLD")
                : status == SpecialStatus.Turnover ? card.room + (zh ? "  备房" : "  SOON")
                : zh ? card.room + " 房" : "ROOM " + card.room;
            body = "$" + card.price;
        }
        else
        {
            head = zh ? "今日推荐" : "TODAY";
            body = zh ? "已下架" : "Closed";
        }
        string words = head + "\n<size=133%><color=#FFDC85>" + body + "</color></size>";
        foreach (var chalk in _chalk) chalk.text = words;
    }
}
