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
            // The picker remains a real accessible control; scene selection and keyboard routing share the same command.
            var picker=inspector.Q<DropdownField>("station-choice");description.Add(picker);picker.AddToClassList("station-picker");
            stationInfo.style.display=DisplayStyle.None;
            rotationLabel=Text(inspector,"","rotation-label");var rotate=inspector.Q<Button>("rotate-station");inspector.Insert(inspector.IndexOf(rotate),rotationLabel);
            placementStatus=Text(inspector,"","placement-status");inspector.Insert(inspector.IndexOf(rotate)+1,placementStatus);
            foreach(var label in inspector.Query<Label>(className:"card-detail").ToList())if(label!=stationInfo&&label!=serviceStatus)label.style.display=DisplayStyle.None;
            serviceStatus.AddToClassList("placement-issues");
            var legend=new VisualElement {name="placement-legend"};legend.AddToClassList("placement-legend");
            foreach(var entry in new[]{("valid","Можно установить"),("invalid","Установка запрещена"),("access","Подход повара · 1 клетка")})
            {var line=new VisualElement();line.AddToClassList("legend-row");var swatch=new VisualElement();swatch.AddToClassList("swatch");swatch.AddToClassList(entry.Item1);line.Add(swatch);Text(line,entry.Item2,"legend-text");legend.Add(line);}
            inspector.Insert(inspector.IndexOf(placementStatus)+1,legend);
            var hint=Text(inspector,"Нажмите зелёную клетку или перетащите станцию. Синий подход должен оставаться свободным.","inspector-hint");hint.style.marginTop=StyleKeyword.Auto;
            if(state.Equipment!=null)
            {
                inspector.AddToClassList("equipment-inspector");hint.style.display=DisplayStyle.None;
                var storage=new VisualElement{name="equipment-storage-actions"};storage.AddToClassList("equipment-storage-actions");inspector.Insert(inspector.IndexOf(inspector.Q<Button>("reset-layout")),storage);
                storage.Add(inspector.Q<Button>("store-selected-equipment"));storage.Add(inspector.Q<Button>("reset-layout"));
                storage.Q<Button>("store-selected-equipment").tooltip="Убрать выбранную станцию на постоянный склад";
                storage.Q<Button>("reset-layout").tooltip="Убрать все переносимые станции на постоянный склад";
            }
            var stageTop=new VisualElement();stageTop.AddToClassList("stage-toolbar");worldArea.Insert(0,stageTop);var roomLabel=Text(stageTop,"Кухня 5 × 4 м","stage-meta");roomLabel.name="kitchen-configuration";Text(stageTop,"Плитка и шаг 0,5 м","stage-meta");
            screen.Q<Label>("world-hint").text="Мышь — перенос · Стрелки — шаг · R / Shift+R — поворот · ПКМ — камера · Колесо — масштаб";
            BuildLayoutDemand(state);BuildReferenceCrew(state,false);
            var condition=screen.Q("shift-condition");if(condition!=null)crewBar.Add(condition);
            var footer=screen.Q(className:"game-footer");var previous=screen.Q<Button>("prep-shopping");previous.text="К закупке";footer.Insert(0,previous);screen.Q<Button>("prep-menu").style.display=DisplayStyle.None;
        }
        private void ReferenceService(GameSnapshot state)
        {
            screen.AddToClassList("service-screen");BuildReferenceCrew(state,true);
            var callout=new VisualElement{name="station-callout",pickingMode=PickingMode.Ignore};callout.AddToClassList("station-progress-layer");worldArea.Add(callout);
            stationInfo.style.display=DisplayStyle.None;

            screen.Q<Label>("page-title").text=state.Campaign!=null?"Смена "+state.Campaign.ShiftNumber:"Вечерняя смена";
            var body=screen.Q(className:"game-body");var left=new VisualElement {name="service-kitchen-column"};left.AddToClassList("service-kitchen-column");body.Insert(0,left);left.Add(worldArea);left.Add(crewBar);left.Add(screen.Q(className:"game-footer"));
            var condition=screen.Q("shift-condition");if(condition!=null)screen.Q(className:"game-footer").Insert(0,condition);
            screen.Q<Label>("world-hint").text="Пробел — активная пауза · 1 / 2 — выбор повара · ПКМ — камера · Колесо — масштаб";
            var stopList=new VisualElement{name="stop-list"};stopList.AddToClassList("stop-list");actions.parent.Insert(actions.parent.IndexOf(actions),stopList);Text(stopList,"Стоп-лист","card-title");Text(stopList,"Закрывает новые заказы. Принятые продолжаем готовить.","stop-list-hint");stopList.Add(actions);
            var pause=screen.Q<Button>("pause-shift");screen.Q(className:"game-header").Add(pause);
            var header=screen.Q(className:"game-header");serviceHud=new Controls.ServiceHud(artwork.GetSprite);header.Insert(header.IndexOf(hud),serviceHud);
        }
        private void BuildReferenceCrew(GameSnapshot state,bool service)
        {
            var people=crewBar.Children().ToArray();var header=new VisualElement();header.AddToClassList("crew-heading");crewBar.Add(header);Text(header,service?"Команда смены":"Команда на смену","crew-heading-title");crewCount=Text(header,"","crew-count");Text(header,service?"Выберите повара: занятие и маршрут":"Для замены снимите выбор с одного повара","crew-replace-hint");
            var row=new VisualElement {name="crew-cards"};row.AddToClassList("crew-cards");crewBar.Add(row);
            foreach(var button in people.OfType<Button>())
            {
                row.Add(button);button.text="";button.Clear();button.AddToClassList("reference-crew-card");
                string id=button.name.Substring(button.name.IndexOf('-')+1);var chef=state.Crew.FirstOrDefault(c=>c.Id==id);bool hot=chef?.Skills.StartsWith("Горячий",StringComparison.Ordinal)==true,all=chef?.Skills.StartsWith("Универсал",StringComparison.Ordinal)==true;
                var badge=new VisualElement();badge.AddToClassList("skill-badge");badge.AddToClassList(hot?"hot":all?"all":"cold");IconBackground(badge,"icon."+(hot?"pot":all?"chef":"knife"),18,5);badge.style.unityBackgroundImageTintColor=new Color(.27f,.43f,.34f);button.Add(badge);
                var info=new VisualElement();info.AddToClassList("crew-person");button.Add(info);Text(info,chef?.Name??"Повар","crew-person-name");Text(info,hot?"Горячий цех":all?"Универсал":"Холодный цех","crew-person-role");
                if(service){var activity=Text(info,"","crew-activity");activity.name="chef-activity-"+id;}
                var check=Text(button,"","crew-check");check.name="crew-check-"+id;
            }
            row.Children().LastOrDefault()?.AddToClassList("crew-card-last");
            if(!service)Text(crewBar,"Холодный: разделка и сборка ×1 · Горячий: плита ×1, разделка ×1,1, сборка ×1,4 · Универсал: всё ×1,2","crew-skills");
        }
        private void UpdateFidelityPresentation(GameSnapshot state)
        {
            ResizeReferenceShell();
            if(state.Page==GamePage.Service)serviceHud?.SetValues(state.Shift.Money,Math.Max(0,2400-state.Shift.Tick)/10,state.Shift.Delivered,state.Shift.Goal,state.Shift.Lost);
            ApplyReferenceTypography(screen);hud.text=hud.text.Replace(" ◉","");
            if(crewCount!=null)crewCount.text=state.Page==GamePage.Kitchen?state.DraftCrew.Count+" из 2":"";
            foreach(var pair in crewButtons)
            {
                var check=pair.Value.Q<Label>("crew-check-"+pair.Key);if(check==null)continue;pair.Value.text="";
                bool selected=state.Page==GamePage.Kitchen?state.DraftCrew.Contains(pair.Key):state.SelectedChefId==pair.Key;check.text=selected?"✓":"";check.EnableInClassList("checked",selected);
                if(state.Page==GamePage.Service){var activity=pair.Value.Q<Label>("chef-activity-"+pair.Key);if(activity!=null)activity.text=ChefActivity(state,pair.Key);pair.Value.tooltip="Наблюдать за поваром: занятие и маршрут. Задания назначаются автоматически.";check.text=selected?"◉":"";}
            }
            if(state.Page==GamePage.Kitchen&&inspectorName!=null)
            {
                if(state.Error==null&&state.Campaign?.IsEditingNextPlan!=true)feedback.text=state.CanStart?"План готов к запуску":"Проверьте продукты, состав команды и доступность станций";
                var station=state.Shift.Stations.FirstOrDefault(s=>s.Id==state.SelectedStationId);if(station!=null)
                {
                    inspectorRole.text=station.Kind==StationKind.Fridge?"ХРАНЕНИЕ":station.Kind==StationKind.Prep?"ПОДГОТОВКА":station.Kind==StationKind.Stove?"ГОРЯЧИЙ ЦЕХ":station.Kind==StationKind.Assembly?"СБОРКА":"ВЫДАЧА";
                    inspectorName.text=StationDisplayName(state,station);inspectorDimensions.text=station.IsFixed?"Встроено в стену":station.Width+" × "+station.Height+" клетки";
                    rotationLabel.text=station.IsFixed?"Фиксированная станция":"Поворот "+station.Rotation*90+"°";
                }
                else{inspectorRole.text="ОБОРУДОВАНИЕ";inspectorName.text="Кухня пуста";inspectorDimensions.text="Купите и поставьте станции";rotationLabel.text="";}
                if(state.Equipment!=null){bool movable=station!=null&&!station.IsFixed;rotationLabel.style.display=movable?DisplayStyle.Flex:DisplayStyle.None;screen.Q<Button>("rotate-station").style.display=movable?DisplayStyle.Flex:DisplayStyle.None;}
                var store=screen.Q<Button>("store-selected-equipment");if(store!=null){bool canStore=state.Equipment?.Owned.Any(i=>i.Id==state.SelectedStationId&&i.CanStore)==true;store.style.display=canStore?DisplayStyle.Flex:DisplayStyle.None;}
                var reset=screen.Q<Button>("reset-layout");if(reset!=null&&state.Equipment!=null)reset.text="Всё на склад";
                var roomLabel=screen.Q<Label>("kitchen-configuration");if(roomLabel!=null)roomLabel.text=(state.KitchenConfigurationName??"Кухня")+" · 5 × 4 м";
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
        private static string ChefActivity(GameSnapshot state,string id)
        {
            var task=state.Shift.Tasks.FirstOrDefault(t=>t.ChefId==id);
            if(task==null)return IdleText(state.Shift.Chefs.FirstOrDefault(c=>c.Id==id)?.IdleReason??IdleReason.NoAcceptedOrder);
            var station=state.Shift.Stations.FirstOrDefault(s=>s.Id==task.StationId);
            string target=station!=null?StationName(station.Kind):"продукт";
            return task.Phase==TaskPhase.Working?"Работает: "+target:"Идёт: "+target;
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
                    ? (Rect?)paper.WorldToLocal(target.worldBound) : null);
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
