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
            var body=overlay.Q("shell-content");var owner=new Bindings();Bindings cardBindings=null;bool closed=false;
            var totals=new VisualElement();totals.AddToClassList("equipment-totals");body.Add(totals);var wallet=Text(totals,"","card-title");wallet.name="equipment-wallet";var reserve=Text(totals,"","equipment-reserve");reserve.name="equipment-reserve";
            var demand=Text(body,MenuDemandText(current),"equipment-demand");demand.name="equipment-demand";
            var grid=new VisualElement{name="equipment-grid"};grid.AddToClassList("equipment-grid");body.Add(grid);
            var message=Text(body,"","equipment-message");message.name="equipment-message";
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
                message.text=state.Error??equipment.Message??"Свободная станция устанавливается бесплатно. Установленные можно вернуть на склад из кухни.";
                VisualElement Item(string name,string title,StationKind kind,string description)
                {
                    var card=new VisualElement{name=name};card.AddToClassList("equipment-card");grid.Add(card);var surface=new Controls.HtmlPaperSurface(card);cardBindings.Own(surface.Dispose);
                    var row=new VisualElement();row.AddToClassList("equipment-card-row");card.Add(row);row.Add(Art("station."+kind.ToString().ToLowerInvariant(),"equipment-art",56,56));var copy=new VisualElement();copy.AddToClassList("equipment-card-copy");row.Add(copy);Text(copy,title,"card-title");Text(copy,description,"equipment-description");return card;
                }
                var offers=equipment.Catalog.Concat(equipment.Owned.Where(i=>!equipment.Catalog.Any(o=>o.Kind==i.Kind)).GroupBy(i=>i.Kind).Select(g=>new EquipmentOffer(g.Key,g.First().Name,0,false,"Покупка недоступна"))).OrderBy(o=>o.Kind);
                foreach(var offer in offers)
                {
                    var items=equipment.Owned.Where(i=>i.Kind==offer.Kind).ToArray();
                    var stored=items.Where(i=>!i.IsDeployed).OrderBy(i=>i.Id,StringComparer.Ordinal).FirstOrDefault();
                    int count=items.Count(i=>!i.IsDeployed),installed=items.Count(i=>i.IsDeployed);
                    var card=Item("equipment-offer-"+(int)offer.Kind,offer.Name,offer.Kind,"На складе: "+count+" · На кухне: "+installed+(stored==null&&!offer.CanBuy?" · "+offer.Reason:""));
                    var action=new Button{name=stored!=null?"equipment-deploy-"+stored.Id:"equipment-buy-"+(int)offer.Kind,text=stored!=null?"Поставить":"Купить · "+offer.Price};
                    action.AddToClassList("primary");action.SetEnabled(stored!=null?stored.CanDeploy:offer.CanBuy);action.tooltip=stored!=null?"Установить свободный экземпляр со склада без оплаты":offer.Reason??"";card.Add(action);
                    var command=stored!=null?new GameAction(GameActionKind.DeployEquipment,stored.Id):new GameAction(GameActionKind.BuyEquipment,value:(int)offer.Kind);
                    cardBindings.Click(action,()=>Execute(command));
                }
                ApplyReferenceTypography(grid);ReferenceButtons(grid,cardBindings);
            }
            owner.Click(close,()=>Navigation.CloseTopWindow());
            owner.Own(()=>cardBindings?.Dispose());session.Changed+=Refresh;owner.Own(()=>session.Changed-=Refresh);
            ApplyReferenceTypography(overlay);ApplyPaperSurfaces(overlay,owner);ReferenceButtons(overlay,owner);Refresh(session.Snapshot);
            if(!Navigation.PushWindow("equipment",()=>new ToolkitUiView("equipment",overlay,host.Windows,()=>{closed=true;owner.Dispose();}))) {closed=true;owner.Dispose();}
        }
    }
}
