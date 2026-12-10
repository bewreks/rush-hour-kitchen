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
            placementStatus.text=placementPreview!=null?(placementPreview.Allowed?localization.Text("text.e68b34b08a0a"): localization.Text("text.f11831f7e816", (placementPreview.Reason??localization.Text("text.e842ab577fdd")))):
                EquipmentToPlaceId!=null?localization.Text("text.e49c08aefd69"):dragging?localization.Text("text.00de144c292a"):state.Shift.Stations.FirstOrDefault(s=>s.Id==state.SelectedStationId)?.IsFixed==true?localization.Text("text.98e43981f301"):localization.Text("text.86cc613553e9");
            if(placementPreview?.Allowed==true)placementStatus.text="Место свободно. Проверьте путь повара.";
            else if(placementPreview==null&&!dragging&&EquipmentToPlaceId==null&&state.Shift.Stations.Any(s=>s.Id==state.SelectedStationId&&!s.IsFixed))
                placementStatus.text="Место свободно. Проверьте путь.";
            placementStatus.EnableInClassList("invalid",placementPreview!=null&&!placementPreview.Allowed);
            var pending=state.Equipment?.Owned.FirstOrDefault(i=>i.Id==EquipmentToPlaceId&&!i.IsDeployed);
            bool placing=dragging||pending!=null;
            var picker=screen.Q<DropdownField>("station-choice");if(picker!=null)picker.style.display=placing?DisplayStyle.None:DisplayStyle.Flex;
            if(pending!=null)
            {
                var shape=placementPreview?.Station??new StationPlacement(pending.Id,"kitchen",pending.Kind,default);
                inspectorRole.text=localization.Text("text.cb5e79ff2775");inspectorName.text=localization.Known(pending.Name);inspectorDimensions.text=shape.Width+" × "+shape.Height+" клетки · На складе";
                rotationLabel.style.display=DisplayStyle.Flex;rotationLabel.text=localization.Text("text.883dfa0613ec", ((placementPreview?.Station?.Rotation??0)*90));
                inspectorArt.sprite=artwork.GetSprite("station."+pending.Kind.ToString().ToLowerInvariant()+"."+(placementPreview?.Station?.Rotation??0));
            }
            else if(placing&&placementPreview?.Station!=null)
            {rotationLabel.text=localization.Text("text.883dfa0613ec", placementPreview.Station.Rotation*90);inspectorArt.sprite=artwork.GetSprite("station."+placementPreview.Station.Kind.ToString().ToLowerInvariant()+"."+placementPreview.Station.Rotation);}
            else if(!placing)
            {
                var selected=state.Shift.Stations.FirstOrDefault(s=>s.Id==state.SelectedStationId);
                if(selected!=null)inspectorArt.sprite=artwork.GetSprite("station."+selected.Kind.ToString().ToLowerInvariant()+"."+selected.Rotation);
            }
            if(placing){screen.Q<Button>("rotate-station").style.display=DisplayStyle.None;var store=screen.Q<Button>("store-selected-equipment");if(store!=null)store.style.display=DisplayStyle.None;}
            if(state.KitchenConfigurationId=="T"){rotationLabel.style.display=DisplayStyle.None;screen.Q<Button>("rotate-station").style.display=DisplayStyle.None;}
            var hint=screen.Q<Label>("world-hint");if(hint!=null)hint.text=state.KitchenConfigurationId=="T"?(placing?"ЛКМ — поставить в отмеченное место · Esc — отменить · Стрелки — шаг":"У каждой станции своё место · ЛКМ — выбрать · ПКМ — камера · Колесо — масштаб"):(placing?localization.Text("text.a38c68d9248b"):localization.Text("text.eb764d9b9dc8"));
        }
        private void BeginEquipmentPlacement(string id)
        {
            if(disposed||current?.Page!=GamePage.Kitchen||!current.Equipment.Owned.Any(i=>i.Id==id&&!i.IsDeployed))return;
            EquipmentToPlaceId=id;placementPreview=null;RefreshPlacementStatus(current);FocusWorld();
        }
        private string StationDisplayName(GameSnapshot state,StationPlacement station)
        {
            if(station.IsFixed&&state.Shift.Stations.Count(s=>s.IsFixed)>1)return station.Id.EndsWith("west",StringComparison.Ordinal)?localization.Text("text.d75fb54de011"):localization.Text("text.0982a82c3fae");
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
            var overlay=CloneUi("WindowShell","shell-overlay");overlay.name="equipment-window";overlay.style.display=DisplayStyle.Flex;overlay.AddToClassList("equipment-window");
            overlay.Q<Label>("shell-title").text=localization.Text("text.7f1b1af5392e");overlay.Q<Label>("shell-caption").text=localization.Text("text.887ca0c3bc85");
            var body=overlay.Q("shell-content");var owner=new Bindings();Bindings cardBindings=null;bool closed=false;
            var totals=new VisualElement();totals.AddToClassList("equipment-totals");body.Add(totals);var wallet=Text(totals,"","card-title");wallet.name="equipment-wallet";var reserve=Text(totals,"","equipment-reserve");reserve.name="equipment-reserve";
            var demand=Text(body,MenuDemandText(current),"equipment-demand");demand.name="equipment-demand";
            var grid=new VisualElement{name="equipment-grid"};grid.AddToClassList("equipment-grid");body.Add(grid);
            var message=Text(body,"","equipment-message");message.name="equipment-message";
            var close=new Button{name="equipment-close",text=localization.Text("text.ef05d57959cf")};close.AddToClassList("primary");body.Add(close);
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
                demand.text=MenuDemandText(state);wallet.text=localization.Text("text.a266e61f56a0", state.Shift.Money);reserve.text=localization.Text("text.c21f5d99a335", equipment.MinimumReserve);
                message.text=state.Error??equipment.Message??localization.Text("text.7be356f03f08");
                VisualElement Item(string name,string title,StationKind kind,string description)
                {
                    var card=new VisualElement{name=name};card.AddToClassList("equipment-card");grid.Add(card);var surface=new Controls.HtmlPaperSurface(card);cardBindings.Own(surface.Dispose);
                    var row=new VisualElement();row.AddToClassList("equipment-card-row");card.Add(row);row.Add(Art("station."+kind.ToString().ToLowerInvariant(),"equipment-art",56,56));var copy=new VisualElement();copy.AddToClassList("equipment-card-copy");row.Add(copy);Text(copy,title,"card-title");Text(copy,description,"equipment-description");return card;
                }
                var offers=equipment.Catalog.Concat(equipment.Owned.Where(i=>!equipment.Catalog.Any(o=>o.Kind==i.Kind)).GroupBy(i=>i.Kind).Select(g=>new EquipmentOffer(g.Key,localization.Known(g.First().Name),0,false,localization.Text("text.df2195d8be81")))).OrderBy(o=>o.Kind);
                foreach(var offer in offers)
                {
                    var items=equipment.Owned.Where(i=>i.Kind==offer.Kind).ToArray();
                    var stored=items.Where(i=>!i.IsDeployed).OrderBy(i=>i.Id,StringComparer.Ordinal).FirstOrDefault();
                    int count=items.Count(i=>!i.IsDeployed),installed=items.Count(i=>i.IsDeployed);
                    var card=Item("equipment-offer-"+(int)offer.Kind,localization.Known(offer.Name),offer.Kind,localization.Text("text.ddfd1a32b411", count, installed, (stored==null&&!offer.CanBuy?" · "+offer.Reason:"")));
                    var action=new Button{name=stored!=null?"equipment-deploy-"+stored.Id:"equipment-buy-"+(int)offer.Kind,text=stored!=null?localization.Text("text.2eaffea79355"):localization.Text("text.89454a252e28", offer.Price)};
                    action.AddToClassList("primary");action.SetEnabled(stored!=null?stored.CanDeploy:offer.CanBuy);action.tooltip=stored!=null?localization.Text("text.be0fdd0fd8c2"):offer.Reason??"";card.Add(action);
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
