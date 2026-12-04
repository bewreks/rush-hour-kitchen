using System;
using System.Linq;
using RHK.Application.Contracts;
using RHK.Kitchen.Contracts;
using UnityEngine;
using UnityEngine.UIElements;

namespace RHK.UI
{
    public sealed partial class GamePanel
    {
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
            overlay.Q<Label>("shell-title").text="Оборудование";overlay.Q<Label>("shell-caption").text="Покупка — на постоянный склад. Поставить и убрать станцию можно бесплатно.";
            var body=overlay.Q("shell-content");var owner=new Bindings();Bindings cardBindings=null;bool closed=false,ownedTab=false;int page=0;
            var totals=new VisualElement();totals.AddToClassList("equipment-totals");body.Add(totals);var wallet=Text(totals,"","card-title");wallet.name="equipment-wallet";var reserve=Text(totals,"","equipment-reserve");reserve.name="equipment-reserve";
            var tabs=new VisualElement();tabs.AddToClassList("equipment-tabs");body.Add(tabs);
            var catalogTab=new Button{name="equipment-tab-catalog",text="Купить"};catalogTab.AddToClassList("step-tab");tabs.Add(catalogTab);
            var stockTab=new Button{name="equipment-tab-owned",text="Склад"};stockTab.AddToClassList("step-tab");tabs.Add(stockTab);
            var grid=new VisualElement{name="equipment-grid"};grid.AddToClassList("equipment-grid");body.Add(grid);
            var message=Text(body,"","equipment-message");message.name="equipment-message";
            var pager=new VisualElement();pager.AddToClassList("equipment-pager");body.Add(pager);
            var previous=new Button{name="equipment-prev",text="←"};pager.Add(previous);var pageLabel=Text(pager,"","equipment-page");pageLabel.name="equipment-page";var next=new Button{name="equipment-next",text="→"};pager.Add(next);
            var close=new Button{name="equipment-close",text="Готово"};close.AddToClassList("primary");body.Add(close);
            void Execute(GameAction action){if(disposed||closed||Loading.IsVisible)return;_ = RunCampaignActionAsync(action);}
            void Refresh(GameSnapshot state)
            {
                if(disposed||closed)return;var equipment=state.Equipment;if(equipment==null){Navigation.CloseTopWindow();return;}
                cardBindings?.Dispose();cardBindings=new Bindings();grid.Clear();
                wallet.text="Деньги: "+state.Shift.Money;reserve.text="Минимум для запуска: "+equipment.MinimumReserve;
                catalogTab.EnableInClassList("selected",!ownedTab);stockTab.EnableInClassList("selected",ownedTab);stockTab.text="Склад · "+equipment.Owned.Count;
                int pages=ownedTab?Math.Max(1,(equipment.Owned.Count+3)/4):1;page=Mathf.Clamp(page,0,pages-1);pageLabel.text=(page+1)+" / "+pages;previous.SetEnabled(page>0);next.SetEnabled(page+1<pages);pager.style.display=pages>1?DisplayStyle.Flex:DisplayStyle.None;
                message.text=state.Error??equipment.Message??(ownedTab?"Станции в кухне можно вернуть на склад.":"Сохраните деньги на обязательное оборудование и продукты.");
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
                    var items=equipment.Owned.OrderBy(i=>i.Kind).ThenBy(i=>i.Id,StringComparer.Ordinal).ToArray();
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
