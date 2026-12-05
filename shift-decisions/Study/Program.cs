using System.Text.Json;
using RHK.Application;
using RHK.ShiftDecisions;
using RHK.DecisionStudy;
using RHK.Staff;
var folder=Environment.GetEnvironmentVariable("RHK_STUDY_OUTPUT")??"outputs/DECISION-LEVER-STUDY";Directory.CreateDirectory(folder);
if(args.Contains("dispatch")){DispatchContracts.Run(folder);return;}
if(args.Contains("verify")){StudyContracts.Verify(folder);return;}
var variants=args.Contains("confirm")?new[]{"none","old-reactive","model-priority","hybrid"}:args.Contains("model")?new[]{"none","old-reactive","model-priority","model-stop","model-both"}:new[]{"none","old-reactive","priority-only","stop-only","earliest","close-hot"};
var timings=args.Contains("bursts")?new[]{"first-compressed","both-compressed"}:new[]{"unchanged"};
var jobs=(from timing in timings from file in Directory.GetFiles("outputs/SHIFT-DECISIONS-QA/inputs","*.json") where !args.Contains("pilot")||JsonSerializer.Deserialize<InputCase>(File.ReadAllText(file),DataJson.Options).seed==(uint)JsonSerializer.Deserialize<InputCase>(File.ReadAllText(file),DataJson.Options).shift
 from variant in variants select new{file,variant,timing}).ToArray();
var results=new System.Collections.Concurrent.ConcurrentBag<object>();int count=0;
Parallel.ForEach(jobs,new ParallelOptions{MaxDegreeOfParallelism=8},j=>{
 var input=JsonSerializer.Deserialize<InputCase>(File.ReadAllText(j.file),DataJson.Options);input.demand=CampaignScenarios.Generate(input.shift,input.seed,input.menu).Select(d=>new DemandInput(d.Id,d.AtTick,d.RecipeId,d.ServingTargetId)).ToArray();
 if(input.shift!=1&&input.shift!=5&&j.timing!="unchanged")input.demand=input.demand.Select(d=>d with{tick=d.tick>=400&&d.tick<800?400+(d.tick-400)/2:j.timing=="both-compressed"&&d.tick>=1100&&d.tick<1500?1100+(d.tick-1100)/2:d.tick}).ToArray();
 var tactic=new LegacyReactive(j.variant=="none"||j.variant=="earliest"||j.variant=="close-hot"?j.variant:"reactive",j.variant!="stop-only"&&j.variant!="hybrid",j.variant!="priority-only");
 var model=new QueueModelPolicy(j.variant!="model-stop",j.variant!="model-priority"&&j.variant!="hybrid");
 void Hybrid(ShiftSimulation sim,InputCase i){tactic.Step(sim,i);model.Step(sim,i);}
 var result=Measurements.Independent(input,j.variant,StaffRoster.BalanceVersion,"ablation-v1",s=>new ShiftSimulation(s),tactic:j.variant=="hybrid"?Hybrid:j.variant.StartsWith("model")?model.Step:tactic.Step);results.Add(new{timing=j.timing,result,actions=j.variant=="hybrid"?tactic.Commands.Concat(model.Commands).ToList():j.variant.StartsWith("model")?model.Commands:tactic.Commands,projections=model.Projections,verifiedForks=model.VerifiedForks});if(Interlocked.Increment(ref count)%100==0)Console.WriteLine(count+"/"+jobs.Length);
});
File.WriteAllLines(folder+(args.Contains("confirm")?"/confirm.jsonl":args.Contains("model")?(args.Contains("pilot")?"/model-pilot.jsonl":"/model.jsonl"):args.Contains("bursts")?"/bursts.jsonl":"/ablation.jsonl"),results.Select(x=>JsonSerializer.Serialize(x,new JsonSerializerOptions(DataJson.Options){WriteIndented=false})));Console.WriteLine("DONE "+count);
