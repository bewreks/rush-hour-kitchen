using System.Text.Json;
using RHK.Application;
using RHK.Staff;
using RHK.Orders;
using RHK.Kitchen.Contracts;
using RHK.ShiftDecisions;
string output="outputs/SHIFT-DECISIONS-QA";Directory.CreateDirectory(output);
var options=new JsonSerializerOptions(DataJson.Options){WriteIndented=false};
var tactics=new[]{"none","earliest","reactive","close-hot"};
if(args[0]=="prepare")
{
 var templates=JsonSerializer.Deserialize<InputCase[]>(File.ReadAllText("outputs/CHEF-BALANCE-LAB/reference-snapshots.json"),DataJson.Options);
 var inputs=new List<InputCase>();
 foreach(var original in templates)foreach(uint seed in new[]{original.seed,original.seed+16,original.seed+100})
 {
  var d=Inputs.WithSeed(original,seed);
  d.cart=d.demand.SelectMany(request=>PlanningRecipes.All.Single(r=>r.Id==request.recipe).Ingredients.Select(i=>new{zone="kitchen",i.IngredientId,i.Quantity})).GroupBy(x=>x.IngredientId).Select(g=>new StockInput("kitchen",g.Key,Math.Max(1,g.Sum(x=>x.Quantity)-d.initialStock.Where(s=>s.ingredient==g.Key).Sum(s=>s.quantity)))).ToArray();
  foreach(var i in Inputs.Expand(d).Where(i=>i.assignment=="ordinal"&&new[]{"anya+timur","anya+sonya","sonya+timur","lev+sonya"}.Contains(string.Join("+",i.crew.Select(c=>c.id).OrderBy(x=>x)))))inputs.Add(i);
 }
 Directory.CreateDirectory(output+"/inputs");foreach(var i in inputs)File.WriteAllText(output+"/inputs/"+i.id+".json",DataJson.Write(i));
 File.WriteAllText(output+"/plan.json",DataJson.Write(new{version="decisions-experiment-v1",inputs=inputs.Select(i=>new{i.id,hash=i.Fingerprint()}),tactics,tacticCodeHash=DataJson.Hash(File.ReadAllText("shift-decisions/Runner/Tactic.cs")),layouts="Predeclared geometry: minimum vs 25th percentile of 100 connected samples, before outcome measurement.",campaignSeeds="Only actual authored vector1..6; additional seeds are independent snapshots, not legal campaign saves.",procurement="Frozen same forecast-based cart across tactics; prior legitimate preparation snapshots; no per-tactic grants.",rules="none: no commands. earliest: pin earliest deadline every5s when changed. reactive: finish late-stage orders, close worst contribution per bottleneck tick at queue4 / queue3 with public warning; reopen at queue<=1. close-hot: permanently close all hot menu items after start. No hidden demand access."}));
 Console.WriteLine("INPUTS "+inputs.Count);return;
}
#if !BASELINE
if(args[0]=="verify"){VerifyExamples.Run(output);return;}
if(args[0]=="traces"){DecisionTraces.Run(output);return;}
if(args[0]=="meat"){MeatDiagnostics.Run(output);return;}
if(args[0]=="examples"){DecisionExamples.Run(output,args.Length>1?args[1]:null);return;}
#endif
string stage=args.Length>1?args[1]:"baseline";
if(args[0]=="campaigns")
{
 var all=new System.Collections.Concurrent.ConcurrentBag<object>();var pairs=new[]{new[]{"anya","timur"},new[]{"anya","sonya"},new[]{"timur","sonya"},new[]{"sonya","lev"}};
 var jobsCampaign=(from pair in pairs from layout in new[]{"compact","dispersed"} from tactic in tactics select new{pair,layout,tactic}).ToArray();
 Parallel.ForEach(jobsCampaign,new ParallelOptions{MaxDegreeOfParallelism=8},j=>all.Add(new{stage,tactic=j.tactic,campaign=CampaignStrategy.Run("single-balance",StaffRoster.BalanceVersion,"decision-experiment-v1",j.pair,j.layout,false,1,(r,c)=>new CampaignController(r,c),tacticName:j.tactic)}));
 File.WriteAllLines(output+"/"+stage+"-campaigns.jsonl",all.Select(x=>JsonSerializer.Serialize(x,options)));Console.WriteLine("CAMPAIGNS "+all.Count);return;
}
var jobs=(from file in Directory.GetFiles(output+"/inputs","*.json") from tactic in tactics select new{file,tactic}).ToArray();
var results=new System.Collections.Concurrent.ConcurrentBag<object>();int count=0;
Parallel.ForEach(jobs,new ParallelOptions{MaxDegreeOfParallelism=8},j=>
{
 var input=JsonSerializer.Deserialize<InputCase>(File.ReadAllText(j.file),DataJson.Options);
string baseInputHash=input.Fingerprint();
#if !BASELINE
 input.demand=CampaignScenarios.Generate(input.shift,input.seed,input.menu).Select(r=>new DemandInput(r.Id,r.AtTick,r.RecipeId,r.ServingTargetId)).ToArray();
#endif
 var tactic=new Tactic(j.tactic);var result=Measurements.Independent(input,j.tactic,StaffRoster.BalanceVersion,"decision-experiment-v1",s=>new ShiftSimulation(s),tactic:tactic.Step);
 results.Add(new{stage,baseInputHash,result,interventions=tactic.Commands});int done=Interlocked.Increment(ref count);if(done%50==0)Console.WriteLine(done+"/"+jobs.Length);
});
File.WriteAllLines(output+"/"+stage+"-results.jsonl",results.OrderBy(x=>JsonSerializer.Serialize(x).Length).Select(x=>JsonSerializer.Serialize(x,options)));Console.WriteLine("DONE "+results.Count);
