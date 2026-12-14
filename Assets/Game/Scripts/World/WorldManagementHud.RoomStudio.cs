using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public sealed partial class WorldManagementHud
{
    private bool _studioOpen,_studioInventory,_studioGrid,_studioNeedsRefresh,_studioWasSuspended;
    private float _studioPreviousSpeed=1,_studioNextTick;
    private int _studioCategory,_studioSelected;
    private RectTransform _studioRoot,_studioViewport,_studioTools,_studioTabs,_studioCatalogue,_studioContent,_studioFooter,_studioConfirm;
    private TextMeshProUGUI _studioTitle,_studioSummary,_studioStatus,_studioSelection,_studioApplyLabel;
    private RawImage _studioImage;private Button _studioApply,_studioUndoButton,_studioRedoButton;
    private readonly List<Button> _studioTabButtons=new List<Button>();
    private readonly List<RoomDesignDraft> _studioUndo=new List<RoomDesignDraft>(),_studioRedo=new List<RoomDesignDraft>();
    private RoomDesignDraft _studioDraft,_studioInitial,_studioDragBefore;private RoomStudioPreview _studioPreview;
    private Vector2 _studioGrab,_studioLastPointer;private bool _studioDragging,_studioOrbit;private string _studioMessage="";
    public static bool RoomStudioOpen=>_instance!=null&&_instance._studioOpen;
    public static void OpenRoomStudio(int room=0)
    {
        var h=ActiveInstance;if(h==null||h.Sim==null)return;
        if(room==0)room=RoomSelection.Selected;
        if(!h.Sim.Rooms.Contains(room)){room=0;for(int i=0;i<h.Sim.Rooms.Count;i++){var r=h.Sim.Rooms.Peek(i);if(r.state!=RoomSimState.Ruined){room=r.number;break;}}}
        if(room==0)return;h.BeginRoomStudio(room);
    }
    private void BeginRoomStudio(int room)
    {
        if(_studioOpen)EndRoomStudio(false);
        SetDrawerOpen(false);CloseScenePanels();
        if(RoomDoor.ActivePrompt!=null)RoomDoor.ActivePrompt.DeclineEntry();
        _studioDraft=Sim.CreateRoomDesignDraft(room);if(_studioDraft==null)return;
        _studioInitial=_studioDraft.Clone();_studioSelected=0;_studioCategory=Themes;_studioInventory=false;
        _themeBaseKey = null;
        _shownTheme = -1;
        Array.Clear(_themeKeys,0,_themeKeys.Length);
        _studioUndo.Clear();_studioRedo.Clear();_studioMessage="";
        _studioWasSuspended=HotelSimSceneBridge.Instance.IsSuspended;_studioPreviousSpeed=_speed;
        HotelSimSceneBridge.Instance.IsSuspended=true;SetSpeed(0);_studioOpen=true;
        if(_studioRoot==null)BuildRoomStudio();_studioRoot.gameObject.SetActive(true);_studioRoot.SetAsLastSibling();
        _studioPreview=new RoomStudioPreview();_studioImage.texture=_studioPreview.Texture;_studioNeedsRefresh=true;
        LayoutRoomStudio();RebuildStudioCatalogue();RefreshRoomStudio();
    }
    private void BuildRoomStudio()
    {
        _studioRoot=CreatePanel("RoomDesignStudio",_safeRoot,RevivalPaper);Stretch(_studioRoot);
        _studioBackdrop = AddBackdrop(_studioRoot, "StudioPaper", RevivalPaper);
        _studioTitle=CreateText("StudioTitle",_studioRoot,20,RevivalInk,TextAlignmentOptions.MidlineLeft,true);
        FitLine(_studioTitle,13,20);
        SetAnchors(_studioTitle.rectTransform,Vector2.up,Vector2.one,new Vector2(15,-56),new Vector2(-220,-9));
        Button Command(string id,string value,Action press,int column,Color color)
        {
            var b = CreateButton(id,_studioRoot,out var box,out var caption,value,color,press);
            SetAnchors(box,Vector2.one,Vector2.one,new Vector2(-76-column*71,-54),new Vector2(-11-column*71,-9));
            FitLine(caption,11,14);
            return b;
        }
        _studioUndoButton=Command("StudioUndo",L("Undo","撤销"),StudioUndo,2,Teal);
        _studioRedoButton=Command("StudioRedo",L("Redo","重做"),StudioRedo,1,Teal);
        Command("StudioClose",L("Close","关闭"),RequestCloseRoomStudio,0,Walnut);
        _studioSummary = CreateText("StudioSummary",_studioRoot,14,Teal,TextAlignmentOptions.MidlineLeft,true);
        SetAnchors(_studioSummary.rectTransform,Vector2.up,Vector2.one,new Vector2(16,-88),new Vector2(-14,-55));
        FitLine(_studioSummary,10,15);
        _studioViewport=CreateRect("StudioViewport",_studioRoot);SetAnchors(_studioViewport,new Vector2(0,.49f),Vector2.one,new Vector2(12,12),new Vector2(-12,-103));
        _studioImage=_studioViewport.gameObject.AddComponent<RawImage>();_studioImage.color=Color.white;
        _studioViewport.gameObject.AddComponent<RoomStudioPointer>().owner=this;
        var selectedStrip = CreatePanel("PreviewCaption",_studioViewport,new Color(.98f,.95f,.85f,.94f));
        SetAnchors(selectedStrip,Vector2.up,Vector2.one,new Vector2(7,-41),new Vector2(-187,-7));
        selectedStrip.GetComponent<Image>().raycastTarget=false;
        _studioSelection=CreateText("SelectedObject",selectedStrip,13,RevivalInk,TextAlignmentOptions.Center,true);
        Stretch(_studioSelection.rectTransform,4);
        FitLine(_studioSelection,10,14);
        string[] lens = {L("<","左转"),L(">","右转"),"−","+"};
        for(int i=0;i<4;i++)
        {
            int command=i;
            CreateButton("StudioView"+i,_studioViewport,out var rect,out var title,lens[i],Teal,()=>{
                if (command<2) _studioPreview.Yaw += command==0 ? -45 : 45;
                else _studioPreview.Zoom += command==2 ? .35f : -.35f;
                _studioPreview.UpdateCamera();
            });
            SetAnchors(rect,Vector2.one,Vector2.one,new Vector2(-173+i*42,-47),new Vector2(-134+i*42,-7));
            title.fontSize=i<2 && GameText.UseChinese ? 12 : 17;
            Stretch(title.rectTransform,1);
        }
        _studioGuide=CreateText("StudioGestureHelp",_studioViewport,12,Cream,TextAlignmentOptions.Center,false);
        _studioGuide.color = RevivalPaper;
        _studioGuide.text=L("Drag space to orbit   ·   Select an object to edit", "拖动空白处转视角   ·   选中物件后可移动、旋转");
        SetAnchors(_studioGuide.rectTransform,Vector2.zero,Vector2.right,new Vector2(8,4),new Vector2(-8,30));
        FitLine(_studioGuide,10,13);
        _studioTools=CreatePanel("StudioObjectTools",_studioViewport,BookPaper);
        SetAnchors(_studioTools,Vector2.zero,Vector2.right,new Vector2(5,4),new Vector2(-5,52));
        void Tool(string id,string text,int col,Action press)
        {
            CreateButton(id,_studioTools,out var box,out var caption,text,col==2?Walnut:Teal,press);
            SetAnchors(box,new Vector2(.25f*col,0),new Vector2(.25f*(col+1),1),new Vector2(2,2),new Vector2(-2,-2));
            FitLine(caption,10,14);
        }
        Tool("StudioRotate",L("Rotate","旋转物件"),0,()=>StudioEditSelected(p=>RoomDesignGeometry.Rotate(p)));
        Tool("StudioVariant",L("Style","换色"),1,()=>StudioEditSelected(p=>p.variantId=(p.variantId+1)%4));
        Tool("StudioStore",L("Remove","移除"),2,StudioRemoveSelected);
        Tool("StudioGrid",L("Grid","网格"),3,()=>{_studioGrid=!_studioGrid;_studioNeedsRefresh=true;});
        CreateStudioMenu();
        _studioCatalogue=CreatePanel("StudioCatalogue",_studioRoot,Hex("#E8DEC5"));SetAnchors(_studioCatalogue,Vector2.zero,new Vector2(1,.43f),new Vector2(12,106),new Vector2(-12,-36));
        var scroll=_studioCatalogue.gameObject.AddComponent<ScrollRect>();scroll.horizontal=false;scroll.movementType=ScrollRect.MovementType.Clamped;scroll.scrollSensitivity=28;
        var viewport=CreateRect("Viewport",_studioCatalogue);Stretch(viewport,4);viewport.gameObject.AddComponent<Image>().color=Color.clear;viewport.gameObject.AddComponent<RectMask2D>();
        _studioContent=CreateRect("Content",viewport);_studioContent.anchorMin=new Vector2(0,1);_studioContent.anchorMax=Vector2.one;_studioContent.pivot=new Vector2(.5f,1);_studioContent.sizeDelta=Vector2.zero;
        var layout=_studioContent.gameObject.AddComponent<VerticalLayoutGroup>();layout.spacing=6;layout.padding=new RectOffset(4,4,4,4);layout.childControlWidth=true;layout.childControlHeight=true;layout.childForceExpandHeight=false;
        _studioContent.gameObject.AddComponent<ContentSizeFitter>().verticalFit=ContentSizeFitter.FitMode.PreferredSize;scroll.viewport=viewport;scroll.content=_studioContent;
        var scrollTrack=CreatePanel("CatalogueScrollTrack",_studioCatalogue,new Color(.20f,.35f,.28f,.12f));SetAnchors(scrollTrack,Vector2.right,Vector2.one,new Vector2(-5,6),new Vector2(-1,-6));
        var scrollbar=scrollTrack.gameObject.AddComponent<Scrollbar>();var handle=CreatePanel("Handle",scrollTrack,Teal);Stretch(handle);scrollbar.handleRect=handle;scrollbar.targetGraphic=handle.GetComponent<Image>();scrollbar.direction=Scrollbar.Direction.BottomToTop;scroll.verticalScrollbar=scrollbar;scroll.verticalScrollbarVisibility=ScrollRect.ScrollbarVisibility.AutoHide;
        _studioFooter=CreatePanel("StudioCheckout",_studioRoot,RevivalPaper);SetAnchors(_studioFooter,Vector2.zero,Vector2.right,new Vector2(12,10),new Vector2(-12,98));
        _studioStatus=CreateText("StudioCostAndStatus",_studioFooter,13,RevivalInk,TextAlignmentOptions.MidlineLeft,false);
        _studioStatus.textWrappingMode=TextWrappingModes.Normal;
        _studioStatus.enableAutoSizing = true;
        _studioStatus.fontSizeMin = 10;
        _studioStatus.fontSizeMax = 14;
        SetAnchors(_studioStatus.rectTransform,Vector2.zero,Vector2.one,new Vector2(4,50),new Vector2(-4,-1));
        _studioApply=CreateButton("StudioApply",_studioFooter,out var applyBox,out _studioApplyLabel,"",Teal,ApplyRoomStudio);
        SetAnchors(applyBox,Vector2.zero,Vector2.right,new Vector2(0,0),new Vector2(0,49));
        FitLine(_studioApplyLabel,12,17);
    }
    private void TickRoomStudio()
    {
        LayoutRoomStudio();
        Time.timeScale=0;var bridge=HotelSimSceneBridge.Instance;if(bridge!=null)bridge.IsSuspended=true;
        var keys=Keyboard.current;
        if(keys!=null&&!(UnityEngine.EventSystems.EventSystem.current?.currentSelectedGameObject?.GetComponent<TMP_InputField>()?.isFocused??false)){if(keys.escapeKey.wasPressedThisFrame)RequestCloseRoomStudio();
            if(keys.rKey.wasPressedThisFrame)StudioEditSelected(p=>RoomDesignGeometry.Rotate(p));
            if(keys.deleteKey.wasPressedThisFrame)StudioRemoveSelected();
            bool control=keys.leftCtrlKey.isPressed||keys.rightCtrlKey.isPressed;
            if(control&&keys.zKey.wasPressedThisFrame)StudioUndo();if(control&&keys.yKey.wasPressedThisFrame)StudioRedo();}
        if(_studioPreview==null)return;
        var size=_studioViewport.rect.size;_studioPreview.Resize(Mathf.RoundToInt(size.x*2),Mathf.RoundToInt(size.y*2));_studioImage.texture=_studioPreview.Texture;
        UpdateDraftPreview();
        _studioPreview.UpdateCamera();_studioNextTick-=Time.unscaledDeltaTime;if(_studioNextTick<=0){_studioNextTick=.45f;RefreshRoomStudio();}
    }
    private Vector2 _studioLayoutSize;
    private void LayoutRoomStudio()
    {
        if(_studioRoot==null)return;var size=_studioRoot.rect.size;if((size-_studioLayoutSize).sqrMagnitude<1)return;_studioLayoutSize=size;
        LayoutStudioPanes(size);
    }
    private string StudioSignature(RoomDesignDraft draft)=>JsonUtility.ToJson(draft.plan);
    private bool StudioChanged=>_studioDraft!=null&&_studioInitial!=null&&StudioSignature(_studioDraft)!=StudioSignature(_studioInitial);
    private void UpdateDraftPreview()
    {
        if (!_studioNeedsRefresh || _studioPreview == null || _studioDraft == null) return;
        _studioPreview.Show(_studioDraft.plan,_studioSelected,_studioGrid);
        _studioNeedsRefresh = false;
        _studioImage.SetVerticesDirty();
    }

    private void RefreshRoomStudio()
    {
        if(!_studioOpen||_studioDraft==null)return;
        // Input callbacks run independently of the HUD's Update, including
        // when paused. Replace the previous models before publishing a price.
        UpdateDraftPreview();
        var plan=_studioDraft.plan;var quote=Sim.QuoteRoomDesign(_studioDraft);var selected=plan.pieces.Find(x=>x.localId==_studioSelected);
        _studioTitle.text=plan.roomNumber+L("   /   Studio","   ·   客房设计");
        int points = RoomDesignLedger.Score(plan);
        bool met = points >= HotelSim.SignatureScore;
        _studioSummary.text = (met ? L("Signature  ·  ", "特色房达标   ·   ") : L("Signature needs 8   ·   ","特色房需 8 分   ·   "))
            + L("Design ", "设计 ") + points + "/20      " + L("Quality ","品质 ")
            + Mathf.RoundToInt(Sim.DeliveredQualityOf(plan.roomNumber)*100) + "% → " + Mathf.RoundToInt(quote.quality*100) + "%";
        bool changed = StudioChanged;
        _studioSelection.text=selected == null
            ? (changed ? L("Preview   ·   Not purchased","试装预览   ·   尚未付款") : L("Current room","当前布置"))
            : StudioPieceName(selected) + L("   ·   Drag to move","   ·   拖动摆放");
        _studioTools.gameObject.SetActive(selected != null);
        _studioGuide.gameObject.SetActive(selected == null);
        bool affordable = Sim.Cash >= Mathf.Max(0,quote.NetCost);
        string detail = quote.reason != "" ? quote.reason : _studioMessage;
        string repair = DesignRepair(plan);
        if (quote.valid && quote.roomAvailable && repair.Length > 0 && affordable)
            detail = repair + L("  ·  Still closed after purchase. Repair or replace first.",
                "   ·   仅布置仍不能营业，修好或换新后才可验收。");
        if (string.IsNullOrEmpty(detail) && _studioCategory == Briefs && affordable)
            detail = L("Each reward can be claimed once per hotel.", "每份委托限领一次，应用设计并完成清洁验房后可领。");
        if (string.IsNullOrEmpty(detail))
        {
            int reward = ProjectedBriefs(plan);
            detail = !affordable ? L("Short by $","现金还差 $") + (quote.NetCost-Sim.Cash)
                : !changed && _studioCategory == Themes ? L("Free previews. Match decor after a signature stay to earn extra tips.",
                    "免费试装。完成特色房首住后，亲自满足布置要求可多收小费。")
                : reward > 0 ? L("After cleaning and inspection, claim $","清洁验房后可领委托 $") + reward
                    + L(". Separate from room sales.", "，房费另算。")
                : _studioCategory == Plans ? L("Blueprints can be reused. Saving is free.", "保存方案不扣钱，可在其他客房载入。")
                : L("Clean and inspect before the next booking.", "应用后要清洁验房，旧家具保留磨损。");
        }
        string spend = L("Cash $","现金 $") + Sim.Cash.ToString("N0");
        if (changed)
            spend += L("     ·     Items $","    ·    购置 $")+quote.purchases+L("   +   finishes $","   +   饰面 $")+quote.finishes
                + (quote.recycling > 0 ? L("   −   returns $","   −   回收 $")+quote.recycling : "");
        if (met && changed && affordable && quote.valid && quote.roomAvailable && repair.Length == 0 && string.IsNullOrEmpty(_studioMessage))
        {
            string repeat = StyleProspects(plan);
            if (repeat.Length > 0)
            {
                int reward = ProjectedBriefs(plan);
                detail = (reward > 0 ? L("Inspection $","验收 $") + reward + "   ·   " : "") + repeat;
            }
        }
        _studioStatus.text = spend + "\n" + detail;
        _studioStatus.color = !quote.valid || !quote.roomAvailable || !affordable || repair.Length > 0 ? Hex("#9C4939") : RevivalInk;
        _studioApplyLabel.text = !quote.roomAvailable ? L("Preview only","暂时只能预览")
            : !quote.valid ? L("Check layout","请调整布局")
            : !changed ? L("Current room   ·   No changes","当前布置   ·   尚无改动")
            : L("Apply   ·   ","应用设计   ·   ")+(quote.NetCost>=0 ? L("Pay $","支付 $")+quote.NetCost : L("Refund $","回收 $")+-quote.NetCost);
        _studioApply.interactable=quote.valid&&quote.roomAvailable&&changed&&affordable;
        _studioUndoButton.interactable=_studioUndo.Count>0;
        _studioRedoButton.interactable=_studioRedo.Count>0;
    }
    private string StudioPieceName(RoomDesignPiece p)=>p.IsDecoration?L(RoomDecorCatalog.Get(p.kindId).en,RoomDecorCatalog.Get(p.kindId).cn):GameText.T(FurnitureCatalog.Get(p.kindId).name);
    private void RememberStudio(RoomDesignDraft before){_studioUndo.Add(before);if(_studioUndo.Count>32)_studioUndo.RemoveAt(0);_studioRedo.Clear();_studioNeedsRefresh=true;_studioMessage="";}
    private void StudioChange(Action change){if(!_studioOpen||_studioDraft==null)return;var before=_studioDraft.Clone();change();if(StudioSignature(before)!=StudioSignature(_studioDraft)){RememberStudio(before);if(_studioCategory==Themes){RebuildStudioCatalogue();return;}}RefreshRoomStudio();}
    private void StudioEditSelected(Action<RoomDesignPiece> change){var piece=_studioDraft?.plan.pieces.Find(x=>x.localId==_studioSelected);if(piece==null){_studioMessage=L("Select an object first.","请先点击场景中的物件。");RefreshRoomStudio();return;}StudioChange(()=>change(piece));}
    private void StudioUndo(){if(_studioUndo.Count==0)return;_studioRedo.Add(_studioDraft.Clone());_studioDraft=_studioUndo[_studioUndo.Count-1];_studioUndo.RemoveAt(_studioUndo.Count-1);_studioNeedsRefresh=true;_studioMessage="";RebuildStudioCatalogue();}
    private void StudioRedo(){if(_studioRedo.Count==0)return;_studioUndo.Add(_studioDraft.Clone());_studioDraft=_studioRedo[_studioRedo.Count-1];_studioRedo.RemoveAt(_studioRedo.Count-1);_studioNeedsRefresh=true;_studioMessage="";RebuildStudioCatalogue();}
    private void StudioRemoveSelected()
    {
        var p=_studioDraft.plan.pieces.Find(x=>x.localId==_studioSelected);if(p==null)return;
        if(!p.IsDecoration&&FurnitureCatalog.Get(p.kindId).IsRequired){_studioMessage=L("Replace the bed/bathroom from the furniture catalogue.","床和卫浴需要保留；请在家具目录中直接选择替换款。");RefreshRoomStudio();return;}
        StudioChange(()=>{_studioDraft.plan.pieces.Remove(p);_studioSelected=0;});
    }
    private void ApplyRoomStudio()
    {
        if (!_studioOpen || _studioDraft == null || !_studioApply.interactable) return;
        if(!Sim.TryApplyRoomDesign(_studioDraft,out var reason)){_studioMessage=reason;RefreshRoomStudio();return;}
        int room=_studioDraft.plan.roomNumber;var binder=FindRoomBinder(room);binder?.GetComponent<RoomFurnitureView>()?.RefreshNow();binder?.GetComponent<RoomDecorationView>()?.RefreshNow();
        FindFirstObjectByType<SaveCoordinator>()?.RequestProgressAutosave();EndRoomStudio(true);
        VisitLetterRoom(room);
        FindRoomBinder(room)?.Pulse(1.5f);
        ShowMoneyBurst(room + L("   ·   Design installed", " 房   ·   布置完成"), Gold);
        ForceAllRefresh();
    }
    private void RequestCloseRoomStudio()
    {
        if(!StudioChanged){EndRoomStudio(false);return;}
        if(_studioConfirm!=null){_studioConfirm.gameObject.SetActive(true);_studioConfirm.SetAsLastSibling();return;}
        _studioConfirm=CreatePanel("StudioDiscardConfirmation",_studioRoot,new Color(.1f,.18f,.15f,.86f));Stretch(_studioConfirm);
        var card=CreatePanel("Card",_studioConfirm,RevivalPaper);SetAnchors(card,new Vector2(.08f,.36f),new Vector2(.92f,.64f),Vector2.zero,Vector2.zero);
        var text=CreateText("Question",card,16,RevivalInk,TextAlignmentOptions.Center,true);text.text=L("Discard this preview?\nYour hotel and cash are unchanged.","放弃本次预览？\n尚未扣钱，也没有改动酒店。");text.textWrappingMode=TextWrappingModes.Normal;SetAnchors(text.rectTransform,new Vector2(0,.42f),Vector2.one,new Vector2(12,0),new Vector2(-12,-12));
        RectTransform r;TextMeshProUGUI label;
        CreateButton("StudioKeepEditing",card,out r,out label,L("KEEP EDITING","继续设计"),Teal,()=>_studioConfirm.gameObject.SetActive(false));SetAnchors(r,Vector2.zero,new Vector2(.5f,.36f),new Vector2(12,12),new Vector2(-5,0));
        CreateButton("StudioDiscard",card,out r,out label,L("DISCARD","放弃更改"),Walnut,()=>EndRoomStudio(false));SetAnchors(r,new Vector2(.5f,0),new Vector2(1,.36f),new Vector2(5,12),new Vector2(-12,0));
    }
    private void EndRoomStudio(bool applied)
    {
        _studioOpen=false;if(_studioRoot!=null)_studioRoot.gameObject.SetActive(false);if(_studioConfirm!=null)_studioConfirm.gameObject.SetActive(false);
        _studioPreview?.Dispose();_studioPreview=null;if(_studioImage!=null)_studioImage.texture=null;
        var b=HotelSimSceneBridge.Instance;if(b!=null)b.IsSuspended=_studioWasSuspended;SetSpeed(_studioPreviousSpeed);_studioDraft=null;_studioInitial=null;_studioDragBefore=null;
        _roomStateKey="";_refreshTimer=0;ForceAllRefresh();
    }
    internal void StudioPointerDown(PointerEventData e)
    {
        if(!_studioOpen||!StudioUV(e.position,out var uv))return;_studioLastPointer=e.position;
        int id=_studioPreview.Pick(uv);_studioOrbit=e.button!=PointerEventData.InputButton.Left||id==0;_studioDragging=!_studioOrbit;
        if(_studioDragging){_studioSelected=id;_studioDragBefore=_studioDraft.Clone();var item=_studioDraft.plan.pieces.Find(x=>x.localId==id);if(_studioPreview.Project(uv,out var point))_studioGrab=new Vector2(item.x,item.z)-point;}
        else {_studioSelected=0;_studioDragBefore=null;}_studioNeedsRefresh=true;RefreshRoomStudio();
    }
    internal void StudioPointerDrag(PointerEventData e)
    {
        if(!_studioOpen)return;
        if(_studioOrbit){var delta=e.position-_studioLastPointer;_studioPreview.Yaw+=delta.x*.35f;_studioPreview.Pitch=Mathf.Clamp(_studioPreview.Pitch-delta.y*.16f,35,80);_studioPreview.UpdateCamera();}
        else if(_studioDragging&&StudioUV(e.position,out var uv)&&_studioPreview.Project(uv,out var point)){
            var p=_studioDraft.plan.pieces.Find(x=>x.localId==_studioSelected);if(p!=null)RoomDesignGeometry.Place(p,point.x+_studioGrab.x,point.y+_studioGrab.y,p.yaw);_studioNeedsRefresh=true;RefreshRoomStudio();
        }
        _studioLastPointer=e.position;
    }
    internal void StudioPointerUp(PointerEventData e)
    {
        if(_studioOpen && _studioDraft!=null && _studioDragBefore!=null && StudioSignature(_studioDragBefore)!=StudioSignature(_studioDraft))
        {
            RememberStudio(_studioDragBefore);
            if (_studioCategory == Themes) RebuildStudioCatalogue();
        }
        _studioDragBefore=null;
        _studioDragging=false;
        _studioOrbit=false;
    }
    internal void StudioScroll(PointerEventData e){if(_studioPreview!=null){_studioPreview.Zoom-=e.scrollDelta.y*.2f;_studioPreview.UpdateCamera();}}
    private bool StudioUV(Vector2 screen,out Vector2 uv)
    {
        if(RectTransformUtility.ScreenPointToLocalPointInRectangle(_studioViewport,screen,null,out var p)){var rect=_studioViewport.rect;uv=new Vector2((p.x-rect.xMin)/rect.width,(p.y-rect.yMin)/rect.height);return true;}uv=default;return false;
    }
}
