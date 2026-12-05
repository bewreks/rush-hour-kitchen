using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using RHK.Application;
using RHK.Application.Contracts;
using RHK.Campaign.Contracts;
using RHK.Core;
using RHK.Economy.Contracts;
using RHK.Kitchen;
using RHK.Kitchen.Contracts;
using RHK.Orders;
using RHK.Orders.Contracts;
using RHK.Staff;
using RHK.Staff.Contracts;

namespace RHK.ShiftDecisions;

public static class DataJson
{
    public static readonly JsonSerializerOptions Options=new(){IncludeFields=true,WriteIndented=true};
    public static string Write<T>(T value)=>JsonSerializer.Serialize(value,Options);
    public static string Hash(string text)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();
}
public sealed record Point(int x,int y) {[System.Text.Json.Serialization.JsonIgnore] public Cell Cell=>new(x,y);}
public sealed record StationInput(string id,string zone,StationKind kind,int x,int y,int rotation)
{
    public StationPlacement ToStation()=>new(id,zone,kind,new Cell(x,y),rotation);
    public static StationInput From(StationPlacement s)=>new(s.Id,s.ZoneId,s.Kind,s.Anchor.X,s.Anchor.Y,s.Rotation);
}
public sealed record ZoneInput(string id,Point entrance,Point[] cells);
public sealed record ChefInput(string id,string zone,int x,int y);
public sealed record StockInput(string zone,string ingredient,int quantity);
public sealed record DemandInput(long id,int tick,string recipe,string target);
public sealed class InputCase
{
    public string id,scenario,kind,room,layout,assignment;
    public uint seed;
    public int shift,goal=10,completedShifts=5,money=500,width,height;
    public int? geometricTransportCost;
    public UpgradeFlags upgrades;
    public string[] menu;
    public ZoneInput[] zones;
    public Point[] blocked;
    public StationInput[] stations;
    public ChefInput[] crew;
    public StockInput[] initialStock=Array.Empty<StockInput>(),cart;
    public DemandInput[] demand;
    public EquipmentSave[] owned=Array.Empty<EquipmentSave>();
    public KitchenLayout Layout()=>new(width,height,zones.Select(z=>new ZoneDefinition(z.id,z.cells.Select(p=>p.Cell),z.entrance.Cell)),stations.Select(s=>s.ToStation()),blocked.Select(p=>p.Cell));
    public ShiftSetup Setup()=>new(1,Layout(),menu,crew.Select(c=>new ChefAssignment(c.id,c.zone,new Cell(c.x,c.y))),
        new AttemptCheckpoint(money,initialStock.Select(s=>new StockItem(s.zone,s.ingredient,s.quantity)),upgrades,true),
        demand.Select(d=>new DemandRequest(d.id,d.tick,d.recipe,d.target)),seed,completedShifts,recipes:PlanningRecipes.All,catalogVersion:PlanningRecipes.Version,goal:goal
#if !BASELINE
        ,demandVersion:CampaignScenarios.Version
#endif
        );
    public string Fingerprint()=>DataJson.Hash(DataJson.Write(this));
    public InputCase Clone()=>JsonSerializer.Deserialize<InputCase>(DataJson.Write(this),DataJson.Options);
}
public static class Inputs
{
    public static readonly uint[] Seeds={1,17,101};
    public static string[][] Pairs()=>StaffRoster.All.Select(c=>c.Id).OrderBy(x=>x,StringComparer.Ordinal)
        .SelectMany((a,index)=>StaffRoster.All.Select(c=>c.Id).OrderBy(x=>x,StringComparer.Ordinal).Skip(index+1).Select(b=>new[]{a,b})).ToArray();
    public static IEnumerable<InputCase> Diagnostics()
    {
        foreach(string name in new[]{"cold","hot","mixed","hot-rush","split"})
        {
            bool split=name=="split";int roomShift=name=="cold"?5:name=="hot"||name=="hot-rush"?3:1;
            var geometry=split?SplitLayout():CampaignKitchenConfigurations.CreateLayout(roomShift);
            var kinds=new[]{StationKind.Fridge,StationKind.Prep,StationKind.Stove,StationKind.Assembly};
            var stations=geometry.Stations.Where(s=>s.IsFixed).ToList();
            foreach(var zone in geometry.Zones)foreach(var kind in kinds)
                stations.Add(new StationPlacement(zone.Id+"-"+kind,zone.Id,kind,new Cell(0,0)));
            // These are geometric candidates, not a playable initial placement.
            var template=Document(geometry,stations);
            template.scenario=name;template.kind="synthetic-diagnostic";template.room=split?"existing-two-room-QA-fixture":CampaignKitchenConfigurations.Id(roomShift);
            template.owned=stations.Where(s=>!s.IsFixed).Select(s=>new EquipmentSave{Id=s.Id,Kind=(int)s.Kind}).ToArray();
            template.menu=name=="cold"?new[]{"salad","sandwich","cheese-salad"}:name=="hot"||name=="hot-rush"?new[]{"burger","soup","stew"}:new[]{"salad","burger","soup"};
            template.goal=name=="hot-rush"?16:12;
            foreach(var seed in Seeds)
            {
                template.seed=seed;
                var request=DemandSchedule.Generate(seed,template.menu,name=="hot-rush"?28:20).ToArray();
                if(name=="hot-rush")request=request.Select((r,index)=>new DemandRequest(r.Id,Math.Min(2099,index*19+(r.AtTick%17)),template.menu[index<3?index:(index%5==0?1:0)])).ToArray();
                template.demand=request.Select(r=>new DemandInput(r.Id,r.AtTick,r.RecipeId,split?(IsHot(r.RecipeId)?"right-hatch":"left-hatch"):null)).ToArray();
                template.cart=Purchase(template);
                yield return template.Clone();
            }
        }
    }
    public static IEnumerable<InputCase> Expand(InputCase template)
    {
        var alternatives=Arrangements(template);
        foreach(var plan in alternatives)foreach(var pair in Pairs())foreach(bool swapped in new[]{false,true})
        {
            var input=template.Clone();input.stations=plan.stations;input.layout=plan.name;input.geometricTransportCost=plan.cost;
            input.assignment=swapped?"swapped":"ordinal";var chefs=swapped?pair.Reverse().ToArray():pair;
            input.crew=chefs.Select((id,i)=>
            {
                var zone=input.zones[Math.Min(i,input.zones.Length-1)];var p=zone.entrance;
                return new ChefInput(id,zone.id,p.x+(input.zones.Length==1?i:0),p.y);
            }).ToArray();
            input.id=input.scenario+"-s"+input.seed+"-"+input.layout+"-"+string.Join("+",pair)+"-"+input.assignment;
            yield return input;
        }
    }
    public static InputCase FromPreparedCampaign(CampaignSave save)
    {
        var geometry=CampaignKitchenConfigurations.CreateLayout(save.ShiftNumber);
        var d=Document(geometry,save.Plan.Stations.Select(s=>new StationPlacement(s.Id,s.ZoneId,(StationKind)s.Kind,new Cell(s.X,s.Y),s.Rotation)));
        d.scenario="official-shift-"+save.ShiftNumber;d.kind="independent-official-campaign-snapshot";d.room=CampaignKitchenConfigurations.Id(save.ShiftNumber);d.shift=save.ShiftNumber;
        d.seed=save.Seed;d.goal=ShiftDefinition.Baseline[save.ShiftNumber-1].Goal;d.completedShifts=save.CompletedResults.Length;d.money=save.Checkpoint.Money;
        d.upgrades=(UpgradeFlags)save.Checkpoint.Upgrades;d.menu=save.Plan.ConfirmedMenu;d.owned=save.Checkpoint.Equipment;
        d.initialStock=save.Checkpoint.Stock.Select(s=>new StockInput(s.ZoneId,s.IngredientId,s.Quantity)).ToArray();
        d.cart=save.Plan.Cart.Select(s=>new StockInput(s.ZoneId,s.IngredientId,s.Quantity)).ToArray();
        d.demand=CampaignScenarios.Generate(save.ShiftNumber,save.Seed,d.menu).Select(r=>new DemandInput(r.Id,r.AtTick,r.RecipeId,r.ServingTargetId)).ToArray();
        d.geometricTransportCost=GeometryCost(d.Layout());
        return d;
    }
    public static InputCase WithSeed(InputCase source,uint seed)
    {
        var d=source.Clone();d.seed=seed;d.demand=CampaignScenarios.Generate(d.shift,seed,d.menu).Select(r=>new DemandInput(r.Id,r.AtTick,r.RecipeId,r.ServingTargetId)).ToArray();
        // Procurement is frozen to the same snapshot; seed variation can therefore cause missed demand.
        return d;
    }
    private static InputCase Document(KitchenLayout room,IEnumerable<StationPlacement> stations)=>new()
    {
        width=room.Width,height=room.Height,
        zones=room.Zones.Select(z=>new ZoneInput(z.Id,new Point(z.Entry.X,z.Entry.Y),z.Cells.Select(c=>new Point(c.X,c.Y)).ToArray())).ToArray(),
        blocked=room.Blocked.Select(c=>new Point(c.X,c.Y)).ToArray(),stations=stations.Select(StationInput.From).ToArray()
    };
    private static bool IsHot(string recipe)=>PlanningRecipes.All.Single(r=>r.Id==recipe).Steps.Any(s=>s.Station==StationKind.Stove);
    private static StockInput[] Purchase(InputCase d)
    {
        var quantities=new Dictionary<(string zone,string ingredient),int>();
        void Add(string zone,RecipeDefinition recipe)
        {foreach(var ingredient in recipe.Ingredients){var key=(zone,ingredient.IngredientId);quantities[key]=quantities.GetValueOrDefault(key)+ingredient.Quantity;}}
        foreach(var request in d.demand)Add(d.zones.Length==1?d.zones[0].id:IsHot(request.recipe)?"right":"left",PlanningRecipes.All.Single(r=>r.Id==request.recipe));
        foreach(var id in d.menu)Add(d.zones.Length==1?d.zones[0].id:IsHot(id)?"right":"left",PlanningRecipes.All.Single(r=>r.Id==id));
        return quantities.OrderBy(p=>p.Key.zone,StringComparer.Ordinal).ThenBy(p=>p.Key.ingredient,StringComparer.Ordinal).Select(p=>new StockInput(p.Key.zone,p.Key.ingredient,p.Value)).ToArray();
    }
    private static KitchenLayout SplitLayout()
    {
        ZoneDefinition Zone(string id,int offset)=>new(id,Enumerable.Range(0,8).SelectMany(y=>Enumerable.Range(offset,10).Select(x=>new Cell(x,y))),new Cell(offset+2,6));
        return new KitchenLayout(20,8,new[]{Zone("left",0),Zone("right",10)},new[]{new StationPlacement("left-hatch","left",StationKind.Hatch,new Cell(6,8)),new StationPlacement("right-hatch","right",StationKind.Hatch,new Cell(16,8))});
    }
    private sealed record Plan(string name,StationInput[] stations,int cost);
    public static (StationInput[] stations,int cost) Arrangement(InputCase template,string name)
    {var plan=Arrangements(template).Single(p=>p.name==name);return (plan.stations,plan.cost);}
    private static int? GeometryCost(KitchenLayout room)
    {
        int cost=0;
        foreach(var zone in room.Zones)
        {
            var local=room.Stations.Where(s=>s.ZoneId==zone.Id).ToArray();
            if(new[]{StationKind.Fridge,StationKind.Prep,StationKind.Stove,StationKind.Assembly,StationKind.Hatch}.Any(kind=>!local.Any(s=>s.Kind==kind)))return null;
            int Distance(StationPlacement a,StationPlacement b){int count=KitchenNavigation.FindPath(room,zone.Id,a.Access,b.Access).Count;return count==0?throw new InvalidOperationException("Disconnected prepared campaign snapshot."):count-1;}
            foreach(var hatch in local.Where(s=>s.Kind==StationKind.Hatch))
                cost+=(from f in local.Where(s=>s.Kind==StationKind.Fridge) from p in local.Where(s=>s.Kind==StationKind.Prep) from h in local.Where(s=>s.Kind==StationKind.Stove) from a in local.Where(s=>s.Kind==StationKind.Assembly) select Distance(f,p)+Distance(p,h)+Distance(h,a)+Distance(a,hatch)+Distance(f,p)+Distance(p,a)+Distance(a,hatch)).Min();
        }
        return cost;
    }
    private static readonly Dictionary<string,Plan[]> PlanCache=new();
    private static Plan[] Arrangements(InputCase template)
    {lock(PlanCache)return GenerateArrangements(template);}
    private static Plan[] GenerateArrangements(InputCase template)
    {
        string key=DataJson.Hash(DataJson.Write(new{template.width,template.height,template.zones,template.blocked,types=template.stations.Select(s=>new{s.id,s.zone,s.kind})}));
        if(PlanCache.TryGetValue(key,out var existing))return existing;
        var random=new Random(46201);var candidates=new List<Plan>();
        for(int trial=0;trial<800&&candidates.Count<100;trial++)
        {
            var placed=template.stations.Where(s=>s.kind==StationKind.Hatch).Select(s=>s.ToStation()).ToList();bool failed=false;
            KitchenLayout Build()=>new(template.width,template.height,template.zones.Select(z=>new ZoneDefinition(z.id,z.cells.Select(c=>c.Cell),z.entrance.Cell)),placed,template.blocked.Select(c=>c.Cell));
            foreach(var station in template.stations.Where(s=>s.kind!=StationKind.Hatch).OrderBy(s=>s.id,StringComparer.Ordinal))
            {
                var zone=template.zones.Single(z=>z.id==station.zone);bool found=false;
                for(int attempt=0;attempt<400;attempt++)
                {
                    var anchor=zone.cells[random.Next(zone.cells.Length)].Cell;
                    var s=new StationPlacement(station.id,station.zone,station.kind,anchor,random.Next(4));
                    if(!PlacementRules.Validate(Build(),s).Allowed)continue;
                    placed.Add(s);var room=Build();
                    bool spawnOk=template.zones.All(z=>new[]{z.entrance.Cell,template.zones.Length==1?new Cell(z.entrance.x+1,z.entrance.y):z.entrance.Cell}.All(c=>KitchenNavigation.FindPath(room,z.id,c,c).Count>0));
                    if(!spawnOk){placed.RemoveAt(placed.Count-1);continue;}
                    found=true;break;
                }
                if(!found){failed=true;break;}
            }
            if(failed)continue;
            var layout=Build();
            if(placed.Any(s=>!PlacementRules.Validate(layout,s).Allowed||KitchenNavigation.FindPath(layout,s.ZoneId,template.zones.Single(z=>z.id==s.ZoneId).entrance.Cell,s.Access).Count==0))continue;
            int cost=0;
            foreach(var zone in layout.Zones)
            {
                var local=placed.Where(s=>s.ZoneId==zone.Id).ToArray();
                int Distance(StationPlacement a,StationPlacement b)=>KitchenNavigation.FindPath(layout,zone.Id,a.Access,b.Access).Count-1;
                foreach(var hatch in local.Where(s=>s.Kind==StationKind.Hatch))
                    cost+=(from f in local.Where(s=>s.Kind==StationKind.Fridge) from p in local.Where(s=>s.Kind==StationKind.Prep) from h in local.Where(s=>s.Kind==StationKind.Stove) from a in local.Where(s=>s.Kind==StationKind.Assembly) select Distance(f,p)+Distance(p,h)+Distance(h,a)+Distance(a,hatch)+Distance(f,p)+Distance(p,a)+Distance(a,hatch)).Min();
            }
            candidates.Add(new Plan("",placed.Select(StationInput.From).ToArray(),cost));
        }
        if(candidates.Count<2)throw new InvalidOperationException("Could not predeclare two connected valid arrangements: "+template.scenario);
        var best=candidates.OrderBy(p=>p.cost).First();var worst=candidates.OrderBy(p=>p.cost).Skip(candidates.Count/4).First();
        if(best.cost==worst.cost)throw new InvalidOperationException("No geometric route-cost difference.");
        return PlanCache[key]=new[]{best with{name="compact"},worst with{name="dispersed"}};
    }
}
