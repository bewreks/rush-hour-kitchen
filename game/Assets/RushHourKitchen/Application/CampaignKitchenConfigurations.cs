using System;
using System.Collections.Generic;
using System.Linq;
using RHK.Core;
using RHK.Campaign.Contracts;
using RHK.Kitchen.Contracts;
namespace RHK.Application
{
    public static class CampaignKitchenConfigurations
    {
        private static void Check(int n){if(n<1||n>RHK.Campaign.Contracts.ShiftDefinition.Count)throw new ArgumentOutOfRangeException(nameof(n));}
        public static string Id(int n){Check(n);return n==1?TutorialKitchen.Id:n<=2?"A":n<=4?"B":"C";}
        public static string Name(int n)=>n==1?"РЈС‡РµР±РЅР°СЏ РєСѓС…РЅСЏ В· 4 Г— 3 Рј":Id(n)=="A"?RHK.Localization.DefaultText.Text("text.27b2a7a377d7"):Id(n)=="B"?RHK.Localization.DefaultText.Text("text.e32d31faf37a"):RHK.Localization.DefaultText.Text("text.d927f2a519f7");
        public static KitchenLayout CreateLayout(int shiftNumber,IEnumerable<StationPlacement> deployed=null)
        {
            if(shiftNumber==1)return TutorialKitchen.Create(deployed);
            var id=Id(shiftNumber);var cells=Enumerable.Range(0,8).SelectMany(y=>Enumerable.Range(0,10).Select(x=>new Cell(x,y))).ToArray();
            var blocked=new List<Cell>();
            if(id=="B")for(int y=3;y<=4;y++)for(int x=4;x<=5;x++)blocked.Add(new Cell(x,y));
            if(id=="C")for(int y=5;y<=7;y++)for(int x=4;x<=5;x++)blocked.Add(new Cell(x,y));
            var stations=new List<StationPlacement>();
            if(id=="C"){stations.Add(new StationPlacement("serving-hatch-west","kitchen",StationKind.Hatch,new Cell(0,8)));stations.Add(new StationPlacement("serving-hatch-east","kitchen",StationKind.Hatch,new Cell(6,8)));}
            else stations.Add(new StationPlacement("serving-hatch","kitchen",StationKind.Hatch,new Cell(id=="A"?6:0,8)));
            stations.AddRange((deployed??Array.Empty<StationPlacement>()).Where(s=>!s.IsFixed));
            return new KitchenLayout(10,8,new[]{new ZoneDefinition("kitchen",cells,new Cell(2,0))},stations,blocked);
        }
        public static StationSave ToSave(StationPlacement s)=>new StationSave {Id=s.Id,ZoneId=s.ZoneId,Kind=(int)s.Kind,X=s.Anchor.X,Y=s.Anchor.Y,Rotation=s.Rotation,IsFixed=s.IsFixed};
        public static StationPlacement FromSave(StationSave s)=>new StationPlacement(s.Id,s.ZoneId,(StationKind)s.Kind,new Cell(s.X,s.Y),s.Rotation);
        // A new physical room returns movable objects to the permanent store. An edited next-room plan keeps its placements.
        public static void AdaptPlan(PlanSave plan,int shiftNumber)
        {
            var expected=CreateLayout(shiftNumber).Stations;
            var fixedSet=(plan.Stations??Array.Empty<StationSave>()).Where(s=>s.IsFixed).ToArray();
            if(fixedSet.Length!=expected.Count||expected.Any(e=>!fixedSet.Any(s=>s.Id==e.Id&&s.Kind==(int)e.Kind&&s.X==e.Anchor.X&&s.Y==e.Anchor.Y&&s.Rotation==e.Rotation)))
                plan.Stations=expected.Select(ToSave).ToArray();
        }
    }
}
