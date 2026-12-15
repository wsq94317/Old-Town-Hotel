using TMPro;
using UnityEngine;
using static HotelDetailMesh.Finish;

public sealed partial class HotelLobbyAtelier
{
    // A freestanding brass note holder to the left of the counter. Keep the existing till, register
    // and room keys readable from the default reception camera.
    private static readonly Vector3 NoteSpot = new Vector3(-2.22f,1.66f,3.65f);
    internal static readonly Bounds NoteBox = new Bounds(NoteSpot,new Vector3(1.1f,1.07f,.5f));
    private Transform _guestNote, _guestRibbon;
    private TextMeshPro _noteDigits;
    private int _noteRoom;

    private void RefreshGuestNote(HotelSim sim)
    {
        if (sim == null) return;
        int day = sim.Clock.CurrentDay;
        var note = sim.Recommendations;
        int room = note.sourceDay > 0 && day <= note.LastEvening ? note.sourceRoom : 0;
        bool pinned = room != 0;
        if (!pinned && sim.CanPostPraise(day-1) && sim.TryReadPraise(day-1,out var praise)) room = praise.room;
        if (room > 0 && _guestNote == null) BuildGuestNote();
        if (_guestNote == null) return;
        if (_guestNote.gameObject.activeSelf != (room > 0)) _guestNote.gameObject.SetActive(room > 0);
        if (room == 0) return;
        if (room != _noteRoom)
        {
            _noteRoom = room;
            _noteDigits.text = room.ToString();
        }
        if (_guestRibbon.gameObject.activeSelf != pinned) _guestRibbon.gameObject.SetActive(pinned);
    }

    private void BuildGuestNote()
    {
        _guestNote = HotelCharacterArt.Joint(_trim,"GuestEndorsement",NoteSpot);
        var stand = new HotelDetailMesh();
        stand.Turn(Walnut,Vector3.zero,Vector3.up,20,
            0,-1.66f,.291f,-1.66f,.321f,-1.602f,.287f,-1.568f,0,-1.568f);
        stand.Turn(Brass,Vector3.zero,Vector3.up,16,
            0,-1.566f,.27f,-1.566f,.27f,-1.542f,.111f,-1.485f,.043f,-1.382f,.043f,-.54f,
            .093f,-.49f,.114f,-.472f,.058f,-.396f,.058f,-.312f,0,-.312f);
        stand.Box(Walnut,0,-.381f,0,.681f,.062f,.15f,bevel:true);
        _owned.Add(stand.Build(_guestNote.gameObject,true));

        var frame = HotelCharacterArt.Joint(_guestNote,"Clip",Vector3.zero);
        frame.localRotation = Quaternion.Euler(14,12,3);
        frame.localScale = Vector3.one*1.24f;
        var page = new HotelDetailMesh();
        page.Box(Walnut,0,0,0,.746f,.649f,.073f,bevel:true);
        page.Box(Brass,0,0,-.036f,.716f,.621f,.023f);
        page.Box(Green,0,0,-.053f,.674f,.583f,.015f);
        page.Box(Paper,0,0,-.066f,.601f,.501f,.022f,roll:-4);
        page.Box(Brass,0,.256f,-.096f,.18f,.093f,.035f,bevel:true);
        page.Turn(Red,new Vector3(0,.29f,-.126f),Vector3.forward,12,0,-.017f,.047f,-.017f,.047f,.032f,0,.032f);
        for (int i=0;i<3;i++)
            page.Box(Ink,-.081f,-.033f-i*.054f,-.087f,i==2 ? .186f : .317f,.012f,.01f,roll:-4);
        _owned.Add(page.Build(frame.gameObject,false));

        _guestRibbon = HotelCharacterArt.Joint(frame,"Pinned",new Vector3(.185f,-.101f,-.105f));
        var badge = new HotelDetailMesh();
        for (int i=-1;i<=1;i+=2)
            badge.Box(Red,i*.046f,-.121f,0,.078f,.23f,.018f,roll:i*14);
        badge.Turn(Brass,Vector3.zero,Vector3.forward,14,0,-.044f,.115f,-.044f,.115f,.003f,0,.003f);
        badge.Turn(Red,Vector3.zero,Vector3.forward,14,0,-.052f,.086f,-.052f,.086f,-.045f,0,-.045f);
        badge.Box(Paper,0,0,-.059f,.07f,.07f,.01f,roll:45);
        _owned.Add(badge.Build(_guestRibbon.gameObject,false));

        var label = HotelCharacterArt.Joint(frame,"SourceRoom",new Vector3(-.021f,.093f,-.091f));
        _noteDigits = label.gameObject.AddComponent<TextMeshPro>();
        _noteDigits.font = WorldManagementHud.PresentationFont;
        _noteDigits.alignment = TextAlignmentOptions.Center;
        _noteDigits.rectTransform.sizeDelta = new Vector2(.493f,.167f);
        _noteDigits.fontSize = 1.76f;
        _noteDigits.color = new Color32(22,65,49,255);
        _noteDigits.fontStyle = FontStyles.Bold;
        _noteDigits.textWrappingMode = TextWrappingModes.NoWrap;
    }
}
