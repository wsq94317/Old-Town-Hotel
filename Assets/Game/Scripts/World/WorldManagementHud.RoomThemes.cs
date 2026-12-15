using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class WorldManagementHud
{
    private const int Themes = 6, Plans = 5, Briefs = 7;
    private static readonly int[] StudioPages = { Themes, 1, Plans, Briefs };
    private RectTransform _studioCategories;
    private TextMeshProUGUI _studioGuide;
    private readonly Button[] _categoryButtons = new Button[5];
    private readonly RoomDesignDraft[] _themePreviews = new RoomDesignDraft[3];
    private readonly string[] _themeKeys = new string[3];
    private string _themeBaseKey;
    private int _shownTheme = -1;
    private bool EditingPieces => _studioCategory < Plans;

    private void CreateStudioMenu()
    {
        _studioTabs = CreatePanel("StudioPages",_studioRoot,RevivalPaper);
        _studioCategories = CreatePanel("StudioCategories",_studioRoot,Hex("#E7DDC4"));
        var sections = new[]{ L("Themes","风格试装"), L("Customize","自由布置"), L("My plans","我的方案"), L("Rewards","设计委托") };
        var choices = new[]{ L("Furniture","家具"), L("Decor","摆件"), L("Walls","墙面"), L("Floor","地面"), L("Lights","灯光") };
        for (int i = 0; i < sections.Length; ++i)
        {
            int target = StudioPages[i];
            _studioTabButtons.Add(StudioTab(_studioTabs,"StudioPage_"+target,sections[i],target,i,sections.Length));
        }
        for (int i = 0; i < choices.Length; ++i)
            _categoryButtons[i] = StudioTab(_studioCategories,"StudioTab_"+i,choices[i],i,i,choices.Length);
    }

    private Button StudioTab(RectTransform host, string id, string text, int page, int index, int count)
    {
        var button = CreateButton(id,host,out var box,out var title,text,Teal,()=>{
            _studioCategory = page;
            RebuildStudioCatalogue();
        });
        box.GetComponent<Outline>().enabled = false;
        SetAnchors(box,new Vector2((float)index/count,0),new Vector2((float)(index+1)/count,1),
            new Vector2(2,1),new Vector2(-2,-1));
        Stretch(title.rectTransform,1);
        FitLine(title,10,count == 4 ? 15 : 13);
        return button;
    }

    private void UpdateStudioTabs()
    {
        void Select(Button b,bool active)
        {
            b.targetGraphic.color = active ? Teal : Color.clear;
            b.GetComponentInChildren<TextMeshProUGUI>().color = active ? BookPaper : BookInk;
        }
        for (int i=0;i<_studioTabButtons.Count;i++)
            Select(_studioTabButtons[i],i == 1 ? EditingPieces : StudioPages[i] == _studioCategory);
        if (EditingPieces)
            for (int i=0;i<_categoryButtons.Length;i++) Select(_categoryButtons[i],i == _studioCategory);
        _studioCategories.gameObject.SetActive(EditingPieces);
        _studioLayoutSize = Vector2.zero;
        LayoutRoomStudio();
    }

    private void LayoutStudioPanes(Vector2 size)
    {
        bool wide = size.x > size.y*.88f;
        float breakY = wide ? 99 : Mathf.Clamp(size.y * (_studioCategory == Themes ? .53f : .476f), 302, size.y-384);
        Vector2 start = wide ? new Vector2(.61f,1) : Vector2.up;
        float left = wide ? 0 : 12;
        SetAnchors(_studioViewport,Vector2.zero, wide ? new Vector2(.60f,1) : Vector2.one,
            new Vector2(12,wide ? 14 : size.y-breakY+7), new Vector2(wide ? -5 : -12,-94));
        SetAnchors(_studioTabs,start,Vector2.one,new Vector2(left,-breakY-45),new Vector2(-12,-breakY));
        SetAnchors(_studioCategories,start,Vector2.one,new Vector2(left,-breakY-89),new Vector2(-12,-breakY-48));
        SetAnchors(_studioCatalogue,new Vector2(start.x,0),Vector2.one,
            new Vector2(left,118),new Vector2(-12,-breakY-(EditingPieces ? 93 : 50)));
        SetAnchors(_studioFooter,new Vector2(start.x,0),Vector2.right,new Vector2(left,10),new Vector2(-12,114));
    }

    private static string ThemeTitle(int index) => index == 0 ? L("Garden","花园客房")
        : index == 1 ? L("Reader","阅读之夜") : L("Gallery","老城艺廊");

    private void BuildThemePreviews()
    {
        // Alternatives share the same starting draft. A manual edit becomes the
        // next starting point. Merely trying another theme never stacks purchases.
        string key = StudioSignature(_studioDraft);
        _shownTheme = Array.IndexOf(_themeKeys,key);
        if (_themeBaseKey == key || _shownTheme >= 0) return;
        _themeBaseKey = key;
        for (int i=0;i<3;i++)
        {
            RoomDesignDraft copy = _studioDraft.Clone();
            copy.plan.wallStyle = copy.plan.floorStyle = i==0 ? 1 : i==1 ? 2 : 5;
            copy.plan.lighting = i==0 ? 0 : i==1 ? 1 : 3;
            bool complete = i == 0
                ? TryThemePiece(copy,RoomDecorCatalog.Fern,1.75f,-1.5f) && TryThemePiece(copy,RoomDecorCatalog.BotanicalArt,2.25f,-1.5f)
                : i == 1
                ? TryThemePiece(copy,RoomDecorCatalog.Lamp,-.25f,1.75f) && TryThemePiece(copy,RoomDecorCatalog.Bookcase,2f,-.25f,90)
                : TryThemePiece(copy,RoomDecorCatalog.AbstractArt,2.25f,-1.5f) && TryThemePiece(copy,RoomDecorCatalog.Mirror,2.25f,-.25f);
            _themePreviews[i] = complete ? copy : null;
            _themeKeys[i] = complete ? StudioSignature(copy) : null;
            if (_themeKeys[i] == key) _shownTheme = i;
        }
    }

    private bool TryThemePiece(RoomDesignDraft draft, int kind, float x, float z, float yaw=0)
    {
        if (draft.plan.pieces.Exists(item=>item.kindId==kind)) return true;
        if (!Sim.TryAddRoomDecoration(draft,kind,out var id,out _)) return false;
        var item = draft.plan.pieces.Find(p=>p.localId==id);
        var candidate = item.Clone();
        RoomDesignGeometry.Place(candidate,x,z,yaw);
        if (RoomDesignGeometry.CanFit(draft.plan,candidate))
            RoomDesignGeometry.Place(item,x,z,yaw);
        return true;
    }

    private void BuildThemeCards()
    {
        BuildThemePreviews();
        var row = StudioRow(Mathf.Clamp(_studioCatalogue.rect.height - 17,155,215));
        for (int i = 0; i < 3; ++i)
        {
            int preset = i;
            var sample = _themePreviews[i];
            bool selected = i == _shownTheme;
            var button = CreateButton("StudioPreset_"+i,row,out var box,out var empty,"",
                selected ? Teal : BookPaper,()=>StudioStyleStarter(preset));
            empty.gameObject.SetActive(false);
            var layout = box.gameObject.AddComponent<LayoutElement>();
            layout.preferredWidth = 0;
            layout.flexibleWidth = 1;
            button.interactable = sample != null;
            Color ink = selected ? RevivalPaper : BookInk;
            Color accent = selected ? Hex("#FFE1A4") : Walnut;
            var swatch = CreatePanel("Swatch",box,Hex(RoomSurfaceCatalog.Wall(i==0 ? 1 : i==1 ? 2 : 5).colour));
            swatch.GetComponent<Image>().raycastTarget = false;
            SetAnchors(swatch,Vector2.zero,Vector2.one,new Vector2(6,101),new Vector2(-6,-6));
            var icon = CreateRect("Sample",swatch).gameObject.AddComponent<RawImage>();
            icon.raycastTarget = false;
            icon.texture = _studioPreview.Thumbnail(i==0 ? RoomDecorCatalog.Fern
                : i==1 ? RoomDecorCatalog.Bookcase : RoomDecorCatalog.Mirror);
            Stretch(icon.rectTransform,2);
            var fit = icon.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = (float)icon.texture.width/icon.texture.height;

            void Line(string name,string value,int height,Color color,int font)
            {
                var label = CreateText(name,box,font,color,TextAlignmentOptions.Center,true);
                label.text = value;
                SetAnchors(label.rectTransform,Vector2.zero,Vector2.right,new Vector2(3,height),new Vector2(-3,height+23));
                FitLine(label,10,font);
            }
            int score = sample == null ? 0 : RoomDesignLedger.Score(sample.plan);
            Line("Theme",ThemeTitle(i) + (sample == null ? "" : "  ·  " + score + L(" pts"," 分")),76,ink,16);
            if (sample == null)
            {
                Line("Full",L("Needs space","位置不足"),27,ink,14);
                continue;
            }
            int cost = Sim.QuoteRoomDesign(sample).NetCost;
            string price = cost >= 0 ? "$"+cost : L("Refund $","回收 $")+(-cost);
            var guest = i == 0 ? GuestSegment.Budget : i == 1 ? GuestSegment.Business : GuestSegment.Vip;
            var brief = SignatureRequest.For(guest);
            Line("Score",RecoverySegment(guest) + L(" tip +$", "小费 +$") + brief.bonus,53,ink,13);
            Line("Cost",(selected ? L("Preview ","试装中  ") : "") + price,30,accent,15);
            int projected = ProjectedBriefs(sample.plan);
            string blocker = DesignRepair(sample.plan);
            Line("Reward",blocker.Length > 0 ? blocker : projected > 0 ? L("Inspect +$","验收可领 $") + projected
                : L("No new reward", "无新委托"),7,ink,12);
        }
    }

    private string StyleProspects(RoomDesignPlan plan)
    {
        string matches = "";
        foreach (var guest in StyleGuests)
        {
            var brief = SignatureRequest.For(guest);
            if (!brief.Fits(plan)) continue;
            if (matches.Length > 0) matches += "  /  ";
            matches += RecoverySegment(guest) + " +$" + brief.bonus;
        }
        if (matches.Length == 0) return "";
        return (Sim.AcceptsStyleRequests ? L("Personal match  ·  ", "亲自满足布置要求，小费另加  ")
            : L("After first signature stay  ·  Match ", "特色房首住后，亲自匹配小费另加  ")) + matches;
    }

    private static readonly GuestSegment[] StyleGuests = { GuestSegment.Budget, GuestSegment.Business,
        GuestSegment.Vip, GuestSegment.Party };

    private string DesignRepair(RoomDesignPlan plan)
    {
        foreach (var obj in plan.pieces)
        {
            if (obj.IsDecoration || obj.instanceId <= 0) continue;
            var kind = FurnitureCatalog.Get(obj.kindId);
            if (!kind.IsRequired || !Sim.Furniture.TryGet(obj.instanceId,out var instance) || instance.IsUsable) continue;
            return kind.slot == FurnitureSlot.Bed ? L("Bed needs repair","床待修") : L("Bath needs repair","卫浴待修");
        }
        return "";
    }

    private int ProjectedBriefs(RoomDesignPlan plan)
    {
        int total = 0;
        foreach (var c in RoomDesignCommissions.All)
            if (!Sim.DesignCommissionClaimed(c.id) && Sim.EligibleDesignRoom(c.id) == 0 && RoomDesignCommissions.Meets(c.id,plan))
                total += c.reward;
        return total;
    }

    private void StudioStyleStarter(int preset)
    {
        BuildThemePreviews();
        if (preset < 0 || preset >= _themePreviews.Length || _themePreviews[preset] == null) return;
        if (preset != _shownTheme)
        {
            RememberStudio(_studioDraft.Clone());
            _studioDraft = _themePreviews[preset].Clone();
            _studioSelected = 0;
        }
        _studioCategory = Themes;
        RebuildStudioCatalogue();
    }
}
