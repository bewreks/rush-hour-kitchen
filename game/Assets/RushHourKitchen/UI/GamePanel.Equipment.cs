using System;
using System.Linq;
using RHK.Application.Contracts;
using RHK.Core;
using RHK.Kitchen.Contracts;
using UnityEngine;
using UnityEngine.UIElements;

namespace RHK.UI
{
    public sealed partial class GamePanel
    {
        private PlacementPreview placementPreview;
        public string EquipmentToPlaceId {get;private set;}
        public void EndEquipmentPlacement(){EquipmentToPlaceId=null;placementPreview=null;if(!disposed&&current?.Page==GamePage.Kitchen)UpdateFidelityPresentation(current);}
        public void ShowPlacementPreview(PlacementPreview preview)
        {placementPreview=preview;if(current?.Page==GamePage.Kitchen&&placementStatus!=null)RefreshPlacementStatus(current);}
        private void RefreshPlacementStatus(GameSnapshot state)
        {
            placementStatus.text=placementPreview!=null?(placementPreview.Allowed?"✓ Можно поставить · ЛКМ подтвердить": "! "+(placementPreview.Reason??"Нельзя установить здесь")):
                EquipmentToPlaceId!=null?"Выберите место · ЛКМ поставить · Esc отменить":dragging?"Выберите допустимую позицию":state.Shift.Stations.FirstOrDefault(s=>s.Id==state.SelectedStationId)?.IsFixed==true?"Выдача закреплена в стене":"✓ Корпус и рабочая сторона свободны";
            placementStatus.EnableInClassList("invalid",placementPreview!=null&&!placementPreview.Allowed);
            var pending=state.Equipment?.Owned.FirstOrDefault(i=>i.Id==EquipmentToPlaceId&&!i.IsDeployed);
            bool placing=dragging||pending!=null;
            var picker=screen.Q<DropdownField>("station-choice");if(picker!=null)picker.style.display=placing?DisplayStyle.None:DisplayStyle.Flex;
            if(pending!=null)
            {
                inspectorRole.text="РАЗМЕЩЕНИЕ";inspectorName.text=pending.Name;inspectorDimensions.text="На складе · Esc — отмена";
                rotationLabel.style.display=DisplayStyle.Flex;rotationLabel.text="Поворот "+((placementPreview?.Station?.Rotation??0)*90)+"° · R / Shift+R";
                inspectorArt.sprite=artwork.GetSprite("station."+pending.Kind.ToString().ToLowerInvariant()+"."+(placementPreview?.Station?.Rotation??0));
            }
            else if(placing&&placementPreview?.Station!=null)
            {rotationLabel.text="Поворот "+placementPreview.Station.Rotation*90+"° · R / Shift+R";inspectorArt.sprite=artwork.GetSprite("station."+placementPreview.Station.Kind.ToString().ToLowerInvariant()+"."+placementPreview.Station.Rotation);}
            else if(!placing)
            {
                var selected=state.Shift.Stations.FirstOrDefault(s=>s.Id==state.SelectedStationId);
                if(selected!=null)inspectorArt.sprite=artwork.GetSprite("station."+selected.Kind.ToString().ToLowerInvariant()+"."+selected.Rotation);
            }
            if(placing){screen.Q<Button>("rotate-station").style.display=DisplayStyle.None;var store=screen.Q<Button>("store-selected-equipment");if(store!=null)store.style.display=DisplayStyle.None;}
            var hint=screen.Q<Label>("world-hint");if(hint!=null)hint.text=placing?"ЛКМ — поставить · Esc — отменить · R / Shift+R — поворот · Стрелки — шаг":"Мышь — перенос · Стрелки — шаг · R / Shift+R — поворот · ПКМ — камера · Колесо — масштаб";
        }
        private void BeginEquipmentPlacement(string id)
        {
            if(disposed||current?.Page!=GamePage.Kitchen||!current.Equipment.Owned.Any(i=>i.Id==id&&!i.IsDeployed))return;
            EquipmentToPlaceId=id;placementPreview=null;RefreshPlacementStatus(current);FocusWorld();
        }
        private static string StationDisplayName(GameSnapshot state,StationPlacement station)
        {
            if(station.IsFixed&&state.Shift.Stations.Count(s=>s.IsFixed)>1)return station.Id.EndsWith("west",StringComparison.Ordinal)?"Выдача · запад":"Выдача · восток";
            var peers=state.Shift.Stations.Where(s=>s.Kind==station.Kind).OrderBy(s=>s.Id,StringComparer.Ordinal).ToArray();
            int ordinal=Array.FindIndex(peers,s=>s.Id==station.Id)+1;
            return StationName(station.Kind)+(peers.Length>1?" №"+ordinal:"");
        }
        private void UpdateStationPicker(GameSnapshot state)
        {
            var picker=screen.Q<DropdownField>("station-choice");if(picker==null)return;
            var values=state.Shift.Stations.Select(s=>StationDisplayName(state,s)).ToList();picker.choices=values;
            var selected=state.Shift.Stations.FirstOrDefault(s=>s.Id==state.SelectedStationId);picker.SetValueWithoutNotify(selected!=null?StationDisplayName(state,selected):"");picker.SetEnabled(values.Count>0);
        }
        private void StoreSelectedEquipment()
        {if(current?.Equipment!=null)Send(new GameAction(GameActionKind.StoreEquipment,current.SelectedStationId));}
        private void OpenEquipment()
        {
            if(!Background||current?.Page!=GamePage.Kitchen||current.Equipment==null)return;
            var overlay=UiTemplates.Clone("WindowShell","shell-overlay");overlay.name="equipment-window";overlay.style.display=DisplayStyle.Flex;overlay.AddToClassList("equipment-window");
            overlay.Q<Label>("shell-title").text="Оборудование";overlay.Q<Label>("shell-caption").text="Покупка или выбор со склада — размещение под курсором. Esc оставит станцию на складе.";
            var body=overlay.Q("shell-content");var owner=new Bindings();Bindings cardBindings=null;bool closed=false,ownedTab=false;int page=0;
            var totals=new VisualElement();totals.AddToClassList("equipment-totals");body.Add(totals);var wallet=Text(totals,"","card-title");wallet.name="equipment-wallet";var reserve=Text(totals,"","equipment-reserve");reserve.name="equipment-reserve";
            var demand=Text(body,MenuDemandText(current),"equipment-demand");demand.name="equipment-demand";
            var tabs=new VisualElement();tabs.AddToClassList("equipment-tabs");body.Add(tabs);
            var catalogTab=new Button{name="equipment-tab-catalog",text="Купить"};catalogTab.AddToClassList("step-tab");tabs.Add(catalogTab);
            var stockTab=new Button{name="equipment-tab-owned",text="Склад"};stockTab.AddToClassList("step-tab");tabs.Add(stockTab);
            var grid=new VisualElement{name="equipment-grid"};grid.AddToClassList("equipment-grid");body.Add(grid);
            var message=Text(body,"","equipment-message");message.name="equipment-message";
            var pager=new VisualElement();pager.AddToClassList("equipment-pager");body.Add(pager);
            var previous=new Button{name="equipment-prev",text="←"};pager.Add(previous);var pageLabel=Text(pager,"","equipment-page");pageLabel.name="equipment-page";var next=new Button{name="equipment-next",text="→"};pager.Add(next);
            var close=new Button{name="equipment-close",text="Готово"};close.AddToClassList("primary");body.Add(close);
            async void Execute(GameAction action)
            {
                if(disposed||closed||Loading.IsVisible)return;
                if(action.Kind==GameActionKind.DeployEquipment){Navigation.CloseTopWindow();BeginEquipmentPlacement(action.TargetId);return;}
                var before=session.Snapshot.Equipment.Owned.Select(i=>i.Id).ToArray();long attempt=session.Snapshot.Shift.AttemptId;
                var result=await RunCampaignActionAsync(action);
                if(disposed||closed||!result.Succeeded||session.Snapshot.Shift.AttemptId!=attempt)return;
                if(action.Kind==GameActionKind.BuyEquipment)
                {
                    var added=session.Snapshot.Equipment.Owned.FirstOrDefault(i=>!before.Contains(i.Id));
                    if(added!=null){Navigation.CloseTopWindow();BeginEquipmentPlacement(added.Id);}
                }
            }
            void Refresh(GameSnapshot state)
            {
                if(disposed||closed)return;var equipment=state.Equipment;if(equipment==null){Navigation.CloseTopWindow();return;}
                cardBindings?.Dispose();cardBindings=new Bindings();grid.Clear();
                demand.text=MenuDemandText(state);wallet.text="Деньги: "+state.Shift.Money;reserve.text="Минимум для запуска: "+equipment.MinimumReserve;
                catalogTab.EnableInClassList("selected",!ownedTab);stockTab.EnableInClassList("selected",ownedTab);stockTab.text="Склад · "+equipment.Owned.Count(i=>!i.IsDeployed);
                int pages=ownedTab?Math.Max(1,(equipment.Owned.Count(i=>!i.IsDeployed)+3)/4):1;page=Mathf.Clamp(page,0,pages-1);pageLabel.text=(page+1)+" / "+pages;previous.SetEnabled(page>0);next.SetEnabled(page+1<pages);pager.style.display=pages>1?DisplayStyle.Flex:DisplayStyle.None;
                message.text=state.Error??equipment.Message??(ownedTab?"Здесь только свободные станции. Установленные можно вернуть на склад из кухни.":"Сохраните деньги на обязательное оборудование и продукты.");
                VisualElement Item(string name,string title,StationKind kind,string description)
                {
                    var card=new VisualElement{name=name};card.AddToClassList("equipment-card");grid.Add(card);var surface=new Controls.HtmlPaperSurface(card);cardBindings.Own(surface.Dispose);
                    var row=new VisualElement();row.AddToClassList("equipment-card-row");card.Add(row);row.Add(Art("station."+kind.ToString().ToLowerInvariant(),"equipment-art",56,56));var copy=new VisualElement();copy.AddToClassList("equipment-card-copy");row.Add(copy);Text(copy,title,"card-title");Text(copy,description,"equipment-description");return card;
                }
                if(!ownedTab)
                {
                    foreach(var offer in equipment.Catalog)
                    {
                        int count=equipment.Owned.Count(i=>i.Kind==offer.Kind);var card=Item("equipment-offer-"+(int)offer.Kind,offer.Name,offer.Kind,"В собственности: "+count+(offer.CanBuy?"": " · "+offer.Reason));
                        var action=new Button{name="equipment-buy-"+(int)offer.Kind,text="Купить · "+offer.Price};action.AddToClassList("primary");action.SetEnabled(offer.CanBuy);action.tooltip=offer.Reason??"";card.Add(action);var kind=offer.Kind;cardBindings.Click(action,()=>Execute(new GameAction(GameActionKind.BuyEquipment,value:(int)kind)));
                    }
                }
                else
                {
                    var items=equipment.Owned.Where(i=>!i.IsDeployed).OrderBy(i=>i.Kind).ThenBy(i=>i.Id,StringComparer.Ordinal).ToArray();
                    if(items.Length==0)Text(grid,"Склад пуст. Купите оборудование на вкладке «Купить».","equipment-empty");
                    foreach(var item in items.Skip(page*4).Take(4))
                    {
                        int ordinal=Array.IndexOf(items.Where(i=>i.Kind==item.Kind).ToArray(),item)+1;var card=Item("equipment-owned-"+item.Id,item.Name+" №"+ordinal,item.Kind,item.IsDeployed?"Установлено в кухне":"На складе");
                        var action=new Button{name=(item.IsDeployed?"equipment-store-":"equipment-deploy-")+item.Id,text=item.IsDeployed?"На склад":"Поставить"};action.SetEnabled(item.IsDeployed?item.CanStore:item.CanDeploy);card.Add(action);string id=item.Id;bool deployed=item.IsDeployed;cardBindings.Click(action,()=>Execute(new GameAction(deployed?GameActionKind.StoreEquipment:GameActionKind.DeployEquipment,id,flag:!deployed)));
                    }
                }
                ApplyReferenceTypography(grid);ReferenceButtons(grid,cardBindings);
            }
            owner.Click(catalogTab,()=>{ownedTab=false;page=0;Refresh(session.Snapshot);});owner.Click(stockTab,()=>{ownedTab=true;page=0;Refresh(session.Snapshot);});
            owner.Click(previous,()=>{page--;Refresh(session.Snapshot);});owner.Click(next,()=>{page++;Refresh(session.Snapshot);});owner.Click(close,()=>Navigation.CloseTopWindow());
            owner.Own(()=>cardBindings?.Dispose());session.Changed+=Refresh;owner.Own(()=>session.Changed-=Refresh);
            ApplyReferenceTypography(overlay);ApplyPaperSurfaces(overlay,owner);ReferenceButtons(overlay,owner);Refresh(session.Snapshot);
            if(!Navigation.PushWindow("equipment",()=>new ToolkitUiView("equipment",overlay,host.Windows,()=>{closed=true;owner.Dispose();}))) {closed=true;owner.Dispose();}
        }
    }
}
