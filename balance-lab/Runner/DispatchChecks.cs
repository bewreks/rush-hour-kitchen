using RHK.Application;
using RHK.Application.Contracts;
using RHK.BalanceLab;
using RHK.Orders.Contracts;
using RHK.Economy.Contracts;
using RHK.Kitchen.Contracts;
namespace RHK.BalanceLab.Runner;
public static class DispatchChecks
{
 public static void Run(InputCase source,BalanceRegistry registry,string prefix,string output)
 {
    var checks=new List<object>();
    foreach(var profile in registry.Profiles)
    {
        var a=Measurements.Independent(source,profile.Id,profile.Version,registry.Hash,s=>new ShiftSimulation(s,profile));
        var b=Measurements.Independent(source,profile.Id,profile.Version,registry.Hash,s=>new ShiftSimulation(s,profile));
        if(a.finalStateHash!=b.finalStateHash||a.eventHash!=b.eventHash||a.commandsHash!=b.commandsHash)throw new InvalidOperationException("Probe is not deterministic: "+profile.Id);
        checks.Add(new{test="deterministic-repeat",profile=profile.Id,passed=true,stateHash=a.finalStateHash});
        var baseline=Single(source,profile,new SimulationRules());int delivery=baseline.Orders.Single().CompletedTick;
        if(baseline.Delivered!=1)throw new InvalidOperationException("Single-order golden did not deliver");
        foreach(var c in new[]{(name:"exact-deadline",rules:new SimulationRules(patienceTicks:delivery-1),expected:1),(name:"one-tick-late",rules:new SimulationRules(patienceTicks:delivery-2),expected:0),(name:"exact-closure",rules:new SimulationRules(closeTick:delivery,acceptUntilTick:2),expected:1)})
        {
            var actual=Single(source,profile,c.rules);if(actual.Delivered!=c.expected)throw new InvalidOperationException("Boundary regression: "+profile.Id+" "+c.name);
            checks.Add(new{test=c.name,profile=profile.Id,passed=true,actual=actual.Delivered,expected=c.expected});
        }
    }
    File.WriteAllText(output+"/"+prefix+"checks.json",DataJson.Write(new{passed=true,checks}));
 }
 private static ShiftSnapshot Single(InputCase input,BalanceProfile profile,SimulationRules rules)
 {
    var s=input.Setup();var setup=new ShiftSetup(1,s.Layout,s.Menu,s.Crew,s.Checkpoint,new[]{new DemandRequest(1,1,"salad")},s.Seed,s.CompletedShifts,rules,s.Recipes,s.CatalogVersion,1);
    using var sim=new ShiftSimulation(setup,profile);
    if(!sim.Execute(new ShiftCommand(1,1,ShiftCommandKind.ConfirmPurchase,cart:input.cart.Select(s=>new StockItem(s.zone,s.ingredient,s.quantity)))).Succeeded||!sim.Execute(new ShiftCommand(1,2,ShiftCommandKind.Start)).Succeeded)throw new InvalidOperationException("Boundary fixture start failed");
    while(sim.CanAdvance)sim.Step();return sim.Snapshot;
 }
}
