using System;
using System.Linq;
using RHK.Application.Contracts;
using RHK.Core;
using RHK.Kitchen.Contracts;
using RHK.Orders.Contracts;
using UnityEngine;
using UnityEngine.UIElements;
using FontAsset = UnityEngine.TextCore.Text.FontAsset;

namespace RHK.UI
{
    public sealed partial class GamePanel
    {
        private Label inspectorRole,inspectorName,inspectorDimensions,rotationLabel,placementStatus,crewCount;
        private Controls.ServiceHud serviceHud;
        private Controls.ServiceActionIcon servicePauseIcon;
        private void ConfigureReferenceShell(GameSnapshot state)
        {
            screen.AddToClassList("page-"+state.Page.ToString().ToLowerInvariant());
            var surface=new ReferencePaperSurface(()=>worldArea);screen.Insert(0,surface);bindings.Own(surface.Dispose);
            var ownedScreen=screen;EventCallback<GeometryChangedEvent> resize=_=>ResizeReferenceShell();
            ownedScreen.RegisterCallback(resize);bindings.Own(()=>ownedScreen.UnregisterCallback(resize));
            ResizeReferenceShell();
            if(state.Page!=GamePage.Kitchen&&state.Page!=GamePage.Service)screen.Q("inspector-backdrop").style.display=DisplayStyle.None;
        }
        private void ResizeReferenceShell()
        {
            if(screen==null)return;float width=root.worldBound.width,height=root.worldBound.height;
            screen.EnableInClassList("compact",height<900||width<1250);screen.EnableInClassList("narrow",width<1200);screen.EnableInClassList("wide",width>=1600);
            screen.EnableInClassList("tight",height<710);
            screen.Q<Label>("page-title").style.fontSize=current?.Page==GamePage.Service?22.4f:Mathf.Clamp(width*.024f,27.2f,36);
        }
        private void ReferenceKitchen(GameSnapshot state)
        {
            inspector.Q<Label>(className:"card-title")?.RemoveFromHierarchy();
            var heading=new VisualElement {name="station-heading"};heading.AddToClassList("inspector-heading");inspector.Insert(0,heading);
            inspectorArt=Art("station.fridge","station-preview",82,65);heading.Add(inspectorArt);
            var description=new VisualElement();description.AddToClassList("station-heading-copy");heading.Add(description);
            inspectorRole=Text(description,"","eyebrow");inspectorName=Text(description,"","card-title");inspectorDimensions=Text(description,"","inspector-meta");
            var metadata=new VisualElement{name="station-metadata"};metadata.style.flexDirection=FlexDirection.Row;metadata.style.flexWrap=Wrap.Wrap;metadata.style.alignItems=Align.Center;metadata.style.marginTop=4;description.Add(metadata);
            metadata.Add(inspectorRole);metadata.Add(inspectorDimensions);inspectorRole.style.marginBottom=0;inspectorRole.style.marginRight=6;inspectorDimensions.style.marginTop=0;
            // The picker remains a real accessible control; scene selection and keyboard routing share the same command.
            var picker=inspector.Q<DropdownField>("station-choice");description.Add(picker);picker.AddToClassList("station-picker");
            stationInfo.style.display=DisplayStyle.None;
            rotationLabel=Text(inspector,"","rotation-label");var rotate=inspector.Q<Button>("rotate-station");inspector.Insert(inspector.IndexOf(rotate),rotationLabel);
            var rotationRow=new VisualElement{name="station-rotation-row"};rotationRow.style.flexDirection=FlexDirection.Row;rotationRow.style.alignItems=Align.Center;rotationRow.style.minWidth=0;rotationRow.style.flexShrink=0;inspector.Insert(inspector.IndexOf(rotationLabel),rotationRow);rotationRow.Add(rotationLabel);rotationRow.Add(rotate);
            rotationLabel.style.marginRight=8;rotationLabel.style.flexShrink=0;rotate.style.flexGrow=1;rotate.style.flexBasis=0;rotate.style.minWidth=0;
            placementStatus=Text(inspector,"","placement-status");inspector.Insert(inspector.IndexOf(rotationRow)+1,placementStatus);
            foreach(var label in inspector.Query<Label>(className:"card-detail").ToList())if(label!=stationInfo&&label!=serviceStatus)label.style.display=DisplayStyle.None;
            serviceStatus.AddToClassList("placement-issues");
            var legend=new VisualElement {name="placement-legend"};legend.AddToClassList("placement-legend");
            foreach(var entry in new[]{("valid","Место под станцию"),("invalid",localization.Text("text.8f4ca65e2077")),("access",localization.Text("text.4134fd77a363"))})
            {var line=new VisualElement();line.AddToClassList("legend-row");var swatch=new VisualElement();swatch.AddToClassList("swatch");swatch.AddToClassList(entry.Item1);line.Add(swatch);Text(line,entry.Item2,"legend-text");legend.Add(line);}
            inspector.Insert(inspector.IndexOf(placementStatus)+1,legend);
            var hint=Text(inspector,localization.Text("text.6906c20162d9"),"inspector-hint");hint.style.marginTop=StyleKeyword.Auto;
            if(state.Equipment!=null)
            {
                inspector.AddToClassList("equipment-inspector");hint.style.display=DisplayStyle.None;
                var storage=new VisualElement{name="equipment-storage-actions"};storage.AddToClassList("equipment-storage-actions");inspector.Insert(inspector.IndexOf(inspector.Q<Button>("reset-layout")),storage);
                storage.Add(inspector.Q<Button>("store-selected-equipment"));storage.Add(inspector.Q<Button>("reset-layout"));
                storage.Q<Button>("store-selected-equipment").tooltip=localization.Text("text.50d55cc0f492");
                storage.Q<Button>("reset-layout").tooltip=localization.Text("text.e40cdaf20123");
            }
            var stageTop=new VisualElement();stageTop.AddToClassList("stage-toolbar");worldArea.Insert(0,stageTop);var roomLabel=Text(stageTop,localization.Text("text.3c9002f00a1e"),"stage-meta");roomLabel.name="kitchen-configuration";Text(stageTop,localization.Text("text.7f842f79590a"),"stage-meta");
            screen.Q<Label>("world-hint").text=localization.Text("text.eb764d9b9dc8");
            BuildLayoutDemand(state);BuildReferenceCrew(state,false);
            var condition=screen.Q("shift-condition");if(condition!=null)crewBar.Add(condition);
            var footer=screen.Q(className:"game-footer");var previous=screen.Q<Button>("prep-shopping");previous.text=localization.Text("text.8ba7761ad684");footer.Insert(0,previous);screen.Q<Button>("prep-menu").style.display=DisplayStyle.None;
        }
        private void ReferenceService(GameSnapshot state)
        {
            screen.AddToClassList("service-screen");BuildReferenceCrew(state,true);
            var callout=new VisualElement{name="station-callout",pickingMode=PickingMode.Ignore};callout.AddToClassList("station-progress-layer");worldArea.Add(callout);
            stationInfo.style.display=DisplayStyle.None;

            screen.Q<Label>("page-title").text=state.Campaign!=null?localization.Text("text.b21f4b69b58e", state.Campaign.ShiftNumber):localization.Text("text.41477f2aa594");
            var body=screen.Q(className:"game-body");var left=new VisualElement {name="service-kitchen-column"};left.AddToClassList("service-kitchen-column");body.Insert(0,left);left.Add(worldArea);left.Add(crewBar);left.Add(screen.Q(className:"game-footer"));
            var condition=screen.Q<Label>("shift-condition");
            if(condition!=null)
            {
                inspector.Insert(0,condition);condition.style.display=DisplayStyle.Flex;condition.style.flexShrink=0;condition.style.whiteSpace=WhiteSpace.Normal;
                condition.style.fontSize=13;condition.style.unityFontStyleAndWeight=FontStyle.Bold;condition.style.color=(Color)new Color32(88,61,35,255);
                condition.style.backgroundColor=(Color)new Color32(255,238,196,255);condition.style.paddingLeft=condition.style.paddingRight=8;condition.style.paddingTop=condition.style.paddingBottom=7;condition.style.marginBottom=8;
                condition.style.borderTopLeftRadius=condition.style.borderTopRightRadius=condition.style.borderBottomLeftRadius=condition.style.borderBottomRightRadius=8;
            }
            screen.Q<Label>("world-hint").text=localization.Text("text.52f881e3e965");
            var stopList=new VisualElement{name="stop-list"};stopList.AddToClassList("stop-list");actions.parent.Insert(actions.parent.IndexOf(actions),stopList);Text(stopList,localization.Text("text.a1bc0047d8fe"),"card-title");Text(stopList,localization.Text("text.6060f2420b12"),"stop-list-hint");stopList.Add(actions);inspector.Add(stopList);actions.style.flexDirection=FlexDirection.Column;actions.style.width=Length.Percent(100);
            inspector.style.minHeight=0;inspector.style.paddingTop=6;inspector.style.paddingBottom=6;
            var footer=screen.Q(className:"game-footer");footer.style.display=DisplayStyle.None;
            BuildQueuePanel(state);
            var pause=screen.Q<Button>("pause-shift");var toolbar=screen.Q(className:"game-header");toolbar.Insert(toolbar.IndexOf(screen.Q("settings")),pause);
            var header=screen.Q(className:"game-header");serviceHud=new Controls.ServiceHud(artwork.GetSprite,localization);header.Insert(header.IndexOf(hud),serviceHud);
            screen.Q("inspector-backdrop").Insert(0,header);worldArea.Add(serviceHud.Timer);
            var saveBadge=screen.Q<Label>("save-status");if(saveBadge!=null){inspector.Insert(0,saveBadge);saveBadge.style.flexShrink=0;saveBadge.style.whiteSpace=WhiteSpace.Normal;}
            header.Q(className:"header-titles").style.display=DisplayStyle.None;
            pause.AddToClassList("service-icon-action");pause.text="";
            var pauseSurface=new Controls.ServiceActionIcon(pause,Controls.ServiceActionIcon.Glyph.Pause);bindings.Own(pauseSurface.Dispose);
            servicePauseIcon=pauseSurface;
        }
        private void BuildReferenceCrew(GameSnapshot state,bool service)
        {
            var people=crewBar.Children().ToArray();var header=new VisualElement();header.AddToClassList("crew-heading");crewBar.Add(header);Text(header,service?localization.Text("text.8a40dd0bee15"):state.Campaign?.ShiftNumber==1?localization.Text("text.0e4b204889f8") :localization.Text("text.7f8c61a0fb35"),"crew-heading-title");crewCount=Text(header,"","crew-count");Text(header,service?"Выберите заказ, затем повара":state.Campaign?.ShiftNumber==1?localization.Text("text.f3ff268ce31e"):localization.Text("text.7c3d7b2ebbb7"),"crew-replace-hint");
            var row=new VisualElement {name="crew-cards"};row.AddToClassList("crew-cards");if(!service&&state.Campaign?.ShiftNumber==1)row.AddToClassList("fixed-crew-row");crewBar.Add(row);
            foreach(var button in people.OfType<Button>())
            {
                if(service){var lane=new VisualElement{name="chef-lane-"+button.name.Substring(button.name.IndexOf('-')+1)};lane.style.flexGrow=1;lane.style.flexBasis=0;lane.style.minWidth=0;lane.style.marginRight=5;row.Add(lane);lane.Add(button);button.style.width=Length.Percent(100);button.style.marginRight=0;button.style.flexGrow=0;button.style.flexBasis=StyleKeyword.Auto;button.style.minHeight=54;button.style.paddingTop=5;button.style.paddingBottom=5;}
                else row.Add(button);button.text="";button.Clear();button.AddToClassList("reference-crew-card");
                string id=button.name.Substring(button.name.IndexOf('-')+1);var chef=state.Crew.FirstOrDefault(c=>c.Id==id);bool hot=chef?.Specialization==RHK.Staff.Contracts.ChefSkill.Stove,all=chef?.Specialization==RHK.Staff.Contracts.ChefSkill.Universal;
                var badge=new VisualElement();badge.AddToClassList("skill-badge");badge.AddToClassList(hot?"hot":all?"all":"cold");IconBackground(badge,"icon."+(hot?"pot":all?"chef":"knife"),18,5);badge.style.unityBackgroundImageTintColor=new Color(.27f,.43f,.34f);button.Add(badge);
                var info=new VisualElement();info.AddToClassList("crew-person");button.Add(info);Text(info,chef?.Name??localization.Text("text.76f7f37026c6"),"crew-person-name");var role=Text(info,service?(hot?"Повар горячего цеха":all?"Повар-универсал":"Повар холодного цеха"):(hot?"Горячий · 1,1 / 1 / 1,3":all?"Универсал · 1,1 / 1,1 / 1,1":"Холодный · 1 / 1,4 / 1"),"crew-person-role");role.style.whiteSpace=WhiteSpace.Normal;
                if(service){var activity=Text(info,"","crew-activity");activity.name="chef-activity-"+id;}
                var check=Text(button,"","crew-check");check.name="crew-check-"+id;
            }
            row.Children().LastOrDefault()?.AddToClassList("crew-card-last");
            if(!service)Text(crewBar,"Все роли ведут целый заказ. Холодный: 1 / 1,4 / 1. Горячий: 1,1 / 1 / 1,3. Универсал: 1,1 / 1,1 / 1,1 (разделка / плита / сборка).","crew-skills");
        }
        private void UpdateFidelityPresentation(GameSnapshot state)
        {
            ResizeReferenceShell();
            if(state.Page==GamePage.Service)
            {
                serviceHud?.SetValues(state.Shift.Money,Math.Max(0,state.Shift.CloseTick-state.Shift.Tick)/10,state.Shift.OnTimeDelivered,state.Shift.Goal,state.Shift.Lost,state.Shift.Delivered);
                var pause=screen.Q<Button>("pause-shift");pause.tooltip=pause.text;pause.text="";
                servicePauseIcon?.SetGlyph(state.Shift.PauseReasons==PauseReason.None?Controls.ServiceActionIcon.Glyph.Pause:Controls.ServiceActionIcon.Glyph.Play);
            }
            ApplyReferenceTypography(screen);hud.text=hud.text.Replace(" ◉","");
            if(crewCount!=null)crewCount.text=state.Page==GamePage.Kitchen?localization.Text("text.984c5d57e170", state.DraftCrew.Count):"";
            foreach(var pair in crewButtons)
            {
                var check=pair.Value.Q<Label>("crew-check-"+pair.Key);if(check==null)continue;pair.Value.text="";
                bool selected=state.Page==GamePage.Kitchen&&state.DraftCrew.Contains(pair.Key);check.text=selected?"✓":"";check.EnableInClassList("checked",selected);
                if(state.Page==GamePage.Service){var activity=pair.Value.Q<Label>("chef-activity-"+pair.Key);if(activity!=null)activity.text=QueueCurrentText(state,pair.Key);pair.Value.tooltip=state.Crew.First(c=>c.Id==pair.Key).Skills+" · Выберите заказ и нажмите повара";check.text="";}
            }
            foreach(var pair in crewButtons){bool readOnly=state.Page==GamePage.Kitchen&&state.Campaign?.ShiftNumber==1;pair.Value.SetEnabled(!readOnly);pair.Value.EnableInClassList("crew-read-only",readOnly);if(readOnly)pair.Value.EnableInClassList("selected",state.Page==GamePage.Kitchen&&state.DraftCrew.Contains(pair.Key));}
            RenderCrewSelectionCoach(state);if(state.Page==GamePage.Service)RenderQueuePanel(state);
            if(state.Page==GamePage.Kitchen&&inspectorName!=null)
            {
                if(state.Error==null&&state.Campaign?.IsEditingNextPlan!=true)feedback.text=state.CanStart?localization.Text("text.e5c1f599952c"):localization.Text("text.d96eef0fb248");
                var station=state.Shift.Stations.FirstOrDefault(s=>s.Id==state.SelectedStationId);if(station!=null)
                {
                    inspectorRole.text=station.Kind==StationKind.Fridge?localization.Text("text.ce59d7f89d45"):station.Kind==StationKind.Prep?localization.Text("text.efe46aad89e5"):station.Kind==StationKind.Stove?localization.Text("text.59539c7b88c6"):station.Kind==StationKind.Assembly?localization.Text("text.e5cea8e600c9"):localization.Text("text.d4372b5d65c1");
                    inspectorName.text=StationDisplayName(state,station);inspectorDimensions.text=station.IsFixed?localization.Text("text.ecbce39c7432"):localization.Text("text.b0e6bb40dbdb", station.Width, station.Height);
                    rotationLabel.text=station.IsFixed?localization.Text("text.9392bfa0d787"):localization.Text("text.e89bf001e30a", station.Rotation*90);
                }
                else{inspectorRole.text=localization.Text("text.e6106ff91714");inspectorName.text=localization.Text("text.872d9134befa");inspectorDimensions.text=localization.Text("text.1619a51fe1dc");rotationLabel.text="";}
                if(state.Equipment!=null){bool movable=station!=null&&!station.IsFixed;rotationLabel.style.display=movable?DisplayStyle.Flex:DisplayStyle.None;screen.Q<Button>("rotate-station").style.display=movable?DisplayStyle.Flex:DisplayStyle.None;}
                var store=screen.Q<Button>("store-selected-equipment");if(store!=null){bool canStore=state.Equipment?.Owned.Any(i=>i.Id==state.SelectedStationId&&i.CanStore)==true;store.style.display=canStore?DisplayStyle.Flex:DisplayStyle.None;}
                var reset=screen.Q<Button>("reset-layout");if(reset!=null&&state.Equipment!=null)reset.text=localization.Text("text.2328d6747ed1");
                var roomLabel=screen.Q<Label>("kitchen-configuration");if(roomLabel!=null)roomLabel.text=state.KitchenConfigurationId=="T"?"Учебная кухня · 4 × 3 м":localization.Text("text.ca97188d1b65", (state.KitchenConfigurationName??localization.Text("text.535971f5724e")));
                RefreshPlacementStatus(state);RefreshLayoutDemand(state);
                serviceStatus.style.display=state.Issues.Count>0?DisplayStyle.Flex:DisplayStyle.None;
            }
            if(tagLayer!=null)tagLayer.style.display=DisplayStyle.None;

        }
        private void RefreshStationProgress(GameSnapshot state)
        {
            var layer=screen.Q("station-callout");if(layer==null)return;
            var working=state.Shift.Tasks.Where(t=>t.Phase==TaskPhase.Working).GroupBy(t=>t.StationId).Select(g=>g.First()).ToArray();
            foreach(var id in stationProgressBars.Keys.Where(id=>!working.Any(t=>t.StationId==id)).ToArray())
            {stationProgressBars[id].RemoveFromHierarchy();stationProgressBars.Remove(id);}
            foreach(var task in working)
            {
                if(!stationProgressBars.TryGetValue(task.StationId,out var wrap))
                {
                    wrap=new VisualElement{pickingMode=PickingMode.Ignore};wrap.AddToClassList("station-callout");
                    var bar=new ProgressBar{name=stationProgressBars.Count==0?"station-progress":"station-progress-"+task.StationId,title="",lowValue=0,highValue=100,pickingMode=PickingMode.Ignore};bar.AddToClassList("station-callout-progress");wrap.Add(bar);layer.Add(wrap);stationProgressBars.Add(task.StationId,wrap);
                }
                wrap.Q<ProgressBar>().value=100f*(state.Shift.Tick-task.StartTick)/Math.Max(1,task.EndTick-task.StartTick);
            }
            layer.style.display=working.Length>0?DisplayStyle.Flex:DisplayStyle.None;
        }
        private string ChefActivity(GameSnapshot state,string id)
        {
            var task=state.Shift.Tasks.FirstOrDefault(t=>t.ChefId==id);
            if(task==null)return IdleText(state.Shift.Chefs.FirstOrDefault(c=>c.Id==id)?.IdleReason??IdleReason.NoAcceptedOrder);
            var station=state.Shift.Stations.FirstOrDefault(s=>s.Id==task.StationId);
            string target=station!=null?StationName(station.Kind):localization.Text("text.a939ae104bb0");
            return task.Phase==TaskPhase.Working?localization.Text("text.8126dfdb799d", target):localization.Text("text.b7eddaef578c", target);
        }
        private void ApplyReferenceTypography(VisualElement scope)
        {
            var regular=Resources.Load<FontAsset>("Fonts/SourceSans3-Regular-SDF");var bold=Resources.Load<FontAsset>("Fonts/SourceSans3-Bold-SDF");
            if(regular==null||bold==null)throw new InvalidOperationException("Portable UI font assets are missing. Run PortableFontSetup.ConfigureFonts before building.");
            foreach(var element in scope.Query<TextElement>().ToList())
            {
                if(element.ClassListContains("reference-font-applied"))continue;
                bool strong=element is Button||element.ClassListContains("station-callout-progress")||element.ClassListContains("order-title")||element.ClassListContains("order-time")||element.ClassListContains("step-label")||element.ClassListContains("step-number")||element.ClassListContains("page-title")||element.ClassListContains("card-title")||element.ClassListContains("crew-person-name")||element.ClassListContains("eyebrow")||element.ClassListContains("title")||element.ClassListContains("hud")||element.ClassListContains("finance-value")||element.ClassListContains("recipe-price")||element.ClassListContains("crew-heading-title")||element.ClassListContains("home-seal-title");
                strong|=element.ClassListContains("service-hud-text");
                strong|=element.ClassListContains("ingredient-name")||element.ClassListContains("table-heading")||element.ClassListContains("shopping-total")||element.ClassListContains("shopping-balance");
                element.style.unityFontDefinition=FontDefinition.FromSDFFont(strong?bold:regular);element.style.unityFontStyleAndWeight=FontStyle.Normal;element.AddToClassList("reference-font-applied");
            }
        }
        private sealed class ReferencePaperSurface:VisualElement,IDisposable
        {
            private readonly Func<VisualElement> window;
            private readonly IVisualElementScheduledItem refreshCutout;
            private readonly Controls.HtmlPaperBackground paper = new Controls.HtmlPaperBackground();
            public ReferencePaperSurface(Func<VisualElement> window)
            {
                this.window=window;name="reference-paper-surface";pickingMode=PickingMode.Ignore;style.position=Position.Absolute;style.left=0;style.top=0;style.right=0;style.bottom=0;
                Add(paper);
                RegisterCallback<GeometryChangedEvent>(OnGeometry);
                refreshCutout=schedule.Execute(UpdateCutout).Every(100);
            }
            private void OnGeometry(GeometryChangedEvent _) { UpdateCutout(); }
            private void UpdateCutout()
            {
                var target=window();
                paper.SetCutout(target!=null&&target.resolvedStyle.display!=DisplayStyle.None
                    ? (Rect?)paper.WorldToLocal(target.worldBound) : null,target?.resolvedStyle.borderTopLeftRadius??0);
            }
            public void Dispose()
            {
                refreshCutout.Pause();
                UnregisterCallback<GeometryChangedEvent>(OnGeometry);
                paper.Dispose();
            }
        }
    }
}
