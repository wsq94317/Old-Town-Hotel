using TMPro;
using UnityEngine;
using static HotelDetailMesh.Finish;

public sealed partial class HotelLobbyAtelier
{
    private static readonly Vector3 TillPosition = new Vector3(1.165f,1.10f,2.936f);
    internal static readonly Bounds TillBox = new Bounds(TillPosition + new Vector3(0,.456f,0),
        new Vector3(1.12f,1.04f,.9f));
    private Transform _tillRoll, _tillGilt, _tillCrown;
    private TextMeshPro _tillAmount;
    private int _tillDay = -1, _tillValue;
    private bool _tillChinese;

    private void RefreshTill(HotelSim sim)
    {
        if (sim == null) return;
        if (_tillAmount == null) BuildTill();
        var latest = sim.Journal.Latest;
        if (_tillDay != latest.day || _tillValue != latest.profit || _tillChinese != GameText.UseChinese)
        {
            _tillChinese = GameText.UseChinese;
            _tillValue = latest.profit;
            _tillDay = latest.day;
            _tillAmount.text = !latest.Exists ? (_tillChinese ? "收支" : "TILL")
                : (_tillValue > 0 ? "+" : _tillValue < 0 ? "−" : "") + "$" + Mathf.Abs(_tillValue).ToString("N0");
            _tillAmount.color = _tillValue < 0 ? new Color32(255,179,142,255) : new Color32(255,229,152,255);
        }
        Show(_tillRoll,sim.Journey.State.collected > 0);
        Show(_tillGilt,sim.Journey.State.longestStreak >= 3);
        Show(_tillCrown,sim.Journal.debtClearedDay > 0);
        static void Show(Transform piece, bool visible)
        {
            if (piece.gameObject.activeSelf != visible) piece.gameObject.SetActive(visible);
        }
    }

    private void BuildTill()
    {
        var till = HotelCharacterArt.Joint(_trim,"CashRegister",TillPosition);
        Transform Piece(string name,HotelDetailMesh mesh,Vector3 pos,bool cast = true)
        {
            var part = HotelCharacterArt.Joint(till,name,pos);
            _owned.Add(mesh.Build(part.gameObject,cast));
            return part;
        }

        var b = new HotelDetailMesh();
        // Oak cash drawer, overhanging lip and four patent feet.
        for (int side=-1; side<=1; side+=2)
            for (int end=-1; end<=1; end+=2)
                b.Turn(Walnut,new Vector3(side*.36f,0,end*.29f),Vector3.up,8,0,0,.049f,0,.053f,.063f,0,.066f);
        b.Box(Walnut,0,.126f,0,.939f,.174f,.774f,bevel:true);
        b.Box(Oak,0,.126f,-.393f,.836f,.122f,.032f,bevel:true);
        b.Box(Brass,0,.128f,-.426f,.173f,.043f,.043f,bevel:true);
        b.Box(Brass,0,.21f,0,.962f,.028f,.807f);
        b.Box(Malachite,0,.245f,0,.941f,.053f,.79f,bevel:true);
        b.Box(Malachite,0,.403f,.174f,.874f,.328f,.404f,bevel:true);
        b.Turn(Malachite,new Vector3(0,.53f,.171f),Vector3.right,16,0,-.431f,.2f,-.431f,.2f,.431f,0,.431f);
        b.Box(Ink,0,.281f,-.187f,.754f,.021f,.313f);
        // Three rising rows of enamel number keys.
        for (int i=0; i<3; ++i)
        {
            float y=.33f+i*.04f, z=-.302f+i*.109f;
            b.Box(Green,0,y-.044f,z,.77f,.042f+i*.046f,.108f);
            for (int j=-3; j<=3; ++j)
            {
                var p=new Vector3(j*.103f,y,z);
                b.Turn(Brass,p,Vector3.up,8,.017f,-.036f,.019f,.017f,.043f,.021f,.043f,.031f,0,.031f);
                b.Turn(j==3 ? Red : Paper,p,Vector3.up,8,.035f,.031f,.035f,.036f,0,.036f);
            }
        }
        // Cast side cheeks and winding handle.
        for (int side=-1; side<=1; side+=2)
        {
            b.Box(Brass,side*.415f,.336f,-.191f,.046f,.143f,.346f,bevel:true);
            b.Turn(Brass,new Vector3(side*.415f,.528f,.172f),Vector3.right*side,16,
                .22f,-.012f,.22f,.023f,.166f,.024f,.165f,.045f,0,.045f);
        }
        b.Turn(Brass,new Vector3(.454f,.528f,.172f),Vector3.right,12,.051f,0,.04f,.069f,0,.069f);
        b.Box(Brass,.501f,.633f,.172f,.032f,.216f,.045f);
        b.Turn(Walnut,new Vector3(.505f,.74f,.172f),Vector3.right,10,.032f,0,.041f,.069f,0,.073f);
        _owned.Add(b.Build(till.gameObject,true));

        var dial = new HotelDetailMesh();
        dial.Box(Walnut,0,0,.021f,.939f,.307f,.154f,bevel:true);
        dial.Box(Brass,0,0,-.055f,.913f,.269f,.042f,bevel:true);
        dial.Box(Ink,0,0,-.085f,.843f,.216f,.036f);
        var window = Piece("ProfitWindow",dial,new Vector3(0,.751f,.011f));
        window.localRotation = Quaternion.Euler(26,0,0);
        var label = new GameObject("LastTradingProfit",typeof(RectTransform)) { layer = 2 };
        label.transform.SetParent(window,false);
        label.transform.localPosition=new Vector3(0,0,-.108f);
        _tillAmount=label.AddComponent<TextMeshPro>();
        _tillAmount.font=WorldManagementHud.PresentationFont;
        _tillAmount.rectTransform.sizeDelta=new Vector2(.82f,.201f);
        _tillAmount.textWrappingMode=TextWrappingModes.NoWrap;
        _tillAmount.alignment=TextAlignmentOptions.Center;
        _tillAmount.enableAutoSizing=true;
        _tillAmount.fontSizeMin=.82f;
        _tillAmount.fontSizeMax=1.94f;
        _tillAmount.fontStyle=FontStyles.Bold;

        var roll = new HotelDetailMesh();
        roll.Turn(Paper,Vector3.zero,Vector3.right,14,0,-.114f,.086f,-.114f,.086f,.114f,0,.114f);
        roll.Turn(Walnut,Vector3.zero,Vector3.right,10,0,-.126f,.03f,-.126f,.03f,.126f,0,.126f);
        roll.Box(Paper,0,.146f,.061f,.209f,.366f,.016f);
        for(int i=0;i<5;i++)
            roll.Box(i==4?Red:Ink,0,.141f+i*.038f,.049f,i==4?.133f:.164f,.013f,.008f);
        _tillRoll=Piece("FirstReceipts",roll,new Vector3(-.287f,.758f,.275f));
        _tillRoll.localRotation=Quaternion.Euler(-9,0,0);

        var gilt=new HotelDetailMesh();
        for(int sign=-1; sign<=1; sign+=2)
        {
            gilt.Box(Brass,sign*.387f,.135f,-.419f,.069f,.069f,.028f,roll:45);
            gilt.Box(Brass,sign*.402f,.475f,-.036f,.054f,.178f,.054f);
            gilt.Oval(Brass,sign*.402f,.563f,-.036f,.09f,.083f,.09f);
        }
        for(int i=-1;i<=1;++i)
            gilt.Box(Brass,i*.128f,.536f,-.042f,.075f,.075f,.033f,roll:45);
        _tillGilt=Piece("ThreeGoodNights",gilt,Vector3.zero,false);

        var key=new HotelDetailMesh();
        key.Box(Brass,0,.076f,0,.047f,.218f,.047f);
        key.Turn(Brass,new Vector3(0,.168f,0),Vector3.back,20,
            0,-.027f,.153f,-.027f,.161f,.011f,.142f,.031f,0,.031f);
        key.Turn(Claret,new Vector3(0,.168f,0),Vector3.back,20,.129f,.03f,.129f,.043f,0,.043f);
        key.Loop(Brass,new Vector3(0,.218f,-.054f),.049f,.049f,.014f,steps:14);
        key.Box(Brass,0,.126f,-.054f,.026f,.123f,.021f);
        key.Box(Brass,.025f,.084f,-.054f,.054f,.021f,.022f);
        for(int side=-1;side<=1;side+=2)
        {
            key.Box(Brass,side*.22f,.177f,0,.233f,.038f,.033f,roll:side*12);
            key.Box(Brass,side*.18f,.123f,0,.192f,.026f,.032f,roll:side*12);
        }
        _tillCrown=Piece("PaidInFull",key,new Vector3(.103f,.865f,.102f));
        _tillCrown.localRotation=Quaternion.Euler(18,0,0);
    }
}
