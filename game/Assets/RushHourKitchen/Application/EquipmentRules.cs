using System;
using System.Collections.Generic;
using System.Linq;
using RHK.Application.Contracts;
using RHK.Campaign.Contracts;
using RHK.Core;
using RHK.Economy;
using RHK.Economy.Contracts;
using RHK.Kitchen;
using RHK.Kitchen.Contracts;
using RHK.Orders;
namespace RHK.Application
{
    /// <summary>Campaign equipment ownership and planning. Runtime adapters never calculate prices or ownership.</summary>
    public static class EquipmentRules
    {
        public const int StartingMoney=500;
        public const int MaximumEquipment=64;
        public static readonly IReadOnlyList<StationKind> Kinds=Array.AsReadOnly(new[]{StationKind.Fridge,StationKind.Prep,StationKind.Stove,StationKind.Assembly});
        public static int Price(StationKind kind){switch(kind){case StationKind.Fridge:return 80;case StationKind.Prep:return 60;case StationKind.Stove:return 80;case StationKind.Assembly:return 60;default:throw new ArgumentException("Fixed hatches are not purchasable.");}}
        public static string Name(StationKind kind){switch(kind){case StationKind.Fridge:return RHK.Localization.DefaultText.Text("text.9ac26d16d02d");case StationKind.Prep:return RHK.Localization.DefaultText.Text("text.19a69242c707");case StationKind.Stove:return RHK.Localization.DefaultText.Text("text.ceca0b6fe220");case StationKind.Assembly:return RHK.Localization.DefaultText.Text("text.3ded0a7004f5");default:return RHK.Localization.DefaultText.Text("text.eba0254cb6ac");}}
        public static ResourceQuote Quote(CampaignSave save,IEnumerable<string> menu,int money,IEnumerable<StockItem> stock,UpgradeFlags upgrade=UpgradeFlags.None,IEnumerable<EquipmentSave> owned=null)
        {
            var recipes=menu.Select(id=>PlanningRecipes.All.Single(r=>r.Id==id)).ToArray();
            var raw=EconomyRules.Quote(money,upgrade,recipes,stock,"kitchen");
            var equipment=(owned??save.Checkpoint.Equipment).ToArray();
            int missing=recipes.SelectMany(r=>r.Steps.Select(s=>s.Station)).Concat(new[]{StationKind.Fridge}).Distinct().Where(k=>!equipment.Any(e=>e.Kind==(int)k)).Sum(Price);
            return new ResourceQuote(checked(raw.MinimumCost+missing),checked(raw.ForecastCost+missing),raw.RemainingMoney,raw.Missing.ToArray());
        }
        public static EquipmentSnapshot View(CampaignSave save,GameSnapshot source,bool editable,bool canPurchase)
        {
            var stock=source.Shift.Stock.Select(s=>new StockItem(s.ZoneId,s.IngredientId,s.Available)).ToArray();
            // Recipe editing deliberately passes through incomplete drafts. Preserve the economy's
            // three-recipe invariant and show a clearly labelled quote for the last confirmed menu.
            bool completeMenu=source.DraftMenu.Count==3;
            var quoteMenu=completeMenu?source.DraftMenu:source.Shift.Menu;
            int reserve=Quote(save,quoteMenu,source.Shift.Money,stock).MinimumCost;
            var offers=Kinds.Select(kind=>{
                var extra=new EquipmentSave {Id="quote",Kind=(int)kind};
                int needed=Quote(save,quoteMenu,source.Shift.Money-Price(kind),stock,owned:save.Checkpoint.Equipment.Concat(new[]{extra})).MinimumCost;
                bool allowed=canPurchase&&completeMenu&&save.Checkpoint.Equipment.Length<MaximumEquipment&&source.Shift.Money-Price(kind)>=needed;
                return new EquipmentOffer(kind,Name(kind),Price(kind),allowed,allowed?null:!completeMenu?RHK.Localization.DefaultText.Text("text.45edefaafc78"):!canPurchase?RHK.Localization.DefaultText.Text("text.f0c48e57eef5"):save.Checkpoint.Equipment.Length>=MaximumEquipment?RHK.Localization.DefaultText.Text("text.ebceb83c15cd"):RHK.Localization.DefaultText.Text("text.a37e07c843c5"));
            }).ToArray();
            var items=save.Checkpoint.Equipment.Select(e=>{bool deployed=source.Layout.Stations.Any(s=>s.Id==e.Id);return new EquipmentItem(e.Id,(StationKind)e.Kind,Name((StationKind)e.Kind),deployed,editable&&!deployed,editable&&deployed);});
            return new EquipmentSnapshot(offers,items,reserve,canPurchase&&completeMenu,completeMenu?RHK.Localization.DefaultText.Text("text.766736ad9f6f", reserve):RHK.Localization.DefaultText.Text("text.4cd351229fd1", reserve));
        }
        public static PlacementPreview PreviewDeployment(CampaignSave save,GameSnapshot source,string id,Cell anchor,int rotation)
        {
            if(source.Page!=GamePage.Kitchen||source.Shift.Phase!=ShiftPhase.Preparation)return new PlacementPreview(null,false,RHK.Localization.DefaultText.Text("text.a12608d41a6d"));
            var owned=save.Checkpoint.Equipment.FirstOrDefault(e=>e.Id==id);
            if(owned==null||rotation<0||rotation>3||source.Layout.Stations.Any(s=>s.Id==id))return new PlacementPreview(null,false,RHK.Localization.DefaultText.Text("text.c3f068111f7a"));
            var candidate=new StationPlacement(id,"kitchen",(StationKind)owned.Kind,anchor,rotation);
            if(!TutorialKitchen.Allows(source.Layout,candidate))return new PlacementPreview(candidate,false,"В учебной кухне поставь станцию на отмеченное место.");
            var verdict=PlacementRules.Validate(source.Layout,candidate);
            return new PlacementPreview(candidate,verdict.Allowed,verdict.Allowed?null:PlayableSession.Explain(FailureCode.InvalidPlacement,verdict.Failure.ToString()));
        }
        public static CommandResult Apply(CampaignSave save,GameSnapshot source,GameAction action,int shiftNumber,PlanSave plan)
        {
            if(action.Kind==GameActionKind.BuyEquipment)
            {
                var kind=(StationKind)action.Value;if(!Kinds.Contains(kind))return new CommandResult(FailureCode.InvalidData);
                var offer=View(save,source,true,true).Catalog.Single(o=>o.Kind==kind);
                if(!offer.CanBuy)return new CommandResult(FailureCode.InsufficientMoney,offer.Reason);
                string id="equipment-"+save.Checkpoint.NextEquipmentId;
                while(save.Checkpoint.Equipment.Any(e=>e.Id==id)){save.Checkpoint.NextEquipmentId=checked(save.Checkpoint.NextEquipmentId+1);id="equipment-"+save.Checkpoint.NextEquipmentId;}
                save.Checkpoint.NextEquipmentId=checked(save.Checkpoint.NextEquipmentId+1);
                save.Checkpoint.Equipment=save.Checkpoint.Equipment.Concat(new[]{new EquipmentSave {Id=id,Kind=(int)kind}}).ToArray();
                save.Checkpoint.Money=checked(save.Checkpoint.Money-offer.Price);return new CommandResult(FailureCode.None);
            }
            if(action.Kind==GameActionKind.ResetLayout){plan.Stations=CampaignKitchenConfigurations.CreateLayout(shiftNumber).Stations.Select(CampaignKitchenConfigurations.ToSave).ToArray();return new CommandResult(FailureCode.None);}
            var owned=save.Checkpoint.Equipment.SingleOrDefault(e=>e.Id==action.TargetId);if(owned==null)return new CommandResult(FailureCode.UnknownId);
            bool deployed=plan.Stations.Any(s=>s.Id==owned.Id);
            if(action.Kind==GameActionKind.StoreEquipment)
            {
                if(!deployed)return new CommandResult(FailureCode.InvalidPhase,RHK.Localization.DefaultText.Text("text.2edcf2c90b7c"));
                plan.Stations=plan.Stations.Where(s=>s.Id!=owned.Id).ToArray();return new CommandResult(FailureCode.None);
            }
            if(action.Kind!=GameActionKind.DeployEquipment||deployed||action.Value<0||action.Value>3)return new CommandResult(FailureCode.InvalidPlacement);
            var layout=CampaignKitchenConfigurations.CreateLayout(shiftNumber,plan.Stations.Select(CampaignKitchenConfigurations.FromSave));
            StationPlacement selected=null;
            if(action.Flag)
            {
                for(int r=0;r<4&&selected==null;r++)for(int y=0;y<8&&selected==null;y++)for(int x=0;x<10&&selected==null;x++)
                {
                    var candidate=new StationPlacement(owned.Id,"kitchen",(StationKind)owned.Kind,new Cell(x,y),(action.Value+r)%4);
                    if(!TutorialKitchen.Allows(layout,candidate)||!PlacementRules.Validate(layout,candidate).Allowed||plan.Crew.Any(c=>candidate.Contains(new Cell(c.X,c.Y))))continue;
                    var proposed=layout.Replace(candidate);
                    if(proposed.Stations.Any(s=>KitchenNavigation.FindPath(proposed,"kitchen",new Cell(2,0),s.Access).Count==0))continue;
                    selected=candidate;
                }
            }
            else {var preview=PreviewDeployment(save,source,owned.Id,action.Anchor,action.Value);if(preview.Allowed)selected=preview.Station;}
            if(selected==null)return new CommandResult(FailureCode.InvalidPlacement,RHK.Localization.DefaultText.Text("text.36f0bec8876d"));
            plan.Stations=plan.Stations.Concat(new[]{CampaignKitchenConfigurations.ToSave(selected)}).ToArray();return new CommandResult(FailureCode.None);
        }
    }
}
