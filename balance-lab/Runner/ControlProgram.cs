using System.Collections.Concurrent;
using System.Text.Json;
using RHK.Application;
using RHK.BalanceLab.Runner;
using RHK.Staff;

const string Output="outputs/CHEF-BALANCE-LAB";
var manifest=JsonDocument.Parse(File.ReadAllText(Path.Combine(Output,"experiment-plan.json")));string hash=manifest.RootElement.GetProperty("configurationHash").GetString();
var options=new JsonSerializerOptions(DataJson.Options){WriteIndented=false};int workers=args.FirstOrDefault(a=>int.TryParse(a,out _)) is string worker?int.Parse(worker):4;bool campaignOnly=args.Contains("--campaign-only");
var inputs=manifest.RootElement.GetProperty("inputs").EnumerateArray().Select(e=>
{
    var input=JsonSerializer.Deserialize<InputCase>(File.ReadAllText(Path.Combine(Output,"inputs",e.GetProperty("id").GetString()+".json")),DataJson.Options);
    if(input.Fingerprint()!=e.GetProperty("hash").GetString())throw new InvalidOperationException("Frozen input mismatch.");return input;
}).ToArray();
int independentCount=0;
if(!campaignOnly)
{
var results=new ConcurrentBag<RunResult>();int count=0;
Parallel.ForEach(inputs,new ParallelOptions{MaxDegreeOfParallelism=workers},input=>
{
    results.Add(Measurements.Independent(input,"baseline",StaffRoster.BalanceVersion,hash,s=>new ShiftSimulation(s)));
    int done=Interlocked.Increment(ref count);if(done%100==0)Console.WriteLine("ORIGINAL INPUTS "+done+"/"+inputs.Length);
});
File.WriteAllLines(Path.Combine(Output,"original-production-results.jsonl"),results.OrderBy(r=>r.inputId,StringComparer.Ordinal).Select(r=>JsonSerializer.Serialize(r,options)));
independentCount=results.Count;
}
var campaigns=new ConcurrentBag<CampaignOutcome>();
var jobs=(from pair in Inputs.Pairs() from layout in new[]{"compact","dispersed"} from swapped in new[]{false,true} select new{pair,layout,swapped}).ToArray();
Parallel.ForEach(jobs,new ParallelOptions{MaxDegreeOfParallelism=workers},j=>campaigns.Add(CampaignStrategy.Run("baseline",StaffRoster.BalanceVersion,hash,j.pair,j.layout,j.swapped,1,(r,c)=>new CampaignController(r,c))));
File.WriteAllLines(Path.Combine(Output,"original-production-campaigns.jsonl"),campaigns.OrderBy(c=>c.id,StringComparer.Ordinal).Select(c=>JsonSerializer.Serialize(c,options)));
Console.WriteLine("ORIGINAL COMPLETE "+independentCount+" independent / "+campaigns.Count+" campaigns");
