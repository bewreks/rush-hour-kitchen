using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;
using RHK.Application;
using RHK.BalanceLab;
using RHK.Staff;

namespace RHK.BalanceLab.Runner;
public static class SweepDriver
{
 public const string Output="outputs/CHEF-BALANCE-LAB";
 private static readonly JsonSerializerOptions Lines=new(DataJson.Options){WriteIndented=false};
 private static void Write(string name,object value)=>File.WriteAllText(Path.Combine(Output,name),JsonSerializer.Serialize(value,DataJson.Options));
 public static int Run(string[] args)
 {
    var registry=BalanceRegistry.Parse(File.ReadAllText("game/Assets/ChefBalanceLab/Config/chef-balances.json"));
    string mode=args.FirstOrDefault()??"help";
    string Option(string name,string fallback=null){int index=Array.IndexOf(args,"--"+name);return index>=0&&index+1<args.Length?args[index+1]:fallback;}
    int workers=int.Parse(Option("workers","8"));if(workers<1||workers>32)throw new ArgumentException("workers must be 1..32.");
    Directory.CreateDirectory(Output);
    if(mode=="dispatch-audit")DispatchAudit.Run(registry);
    else if(mode=="prepare")Prepare(registry);
    else if(mode=="sweep")Sweep(registry,workers);
    else if(mode=="campaign-sweep")EnrichCampaigns(registry,workers);
    else if(mode=="case")
    {
        var input=ReadInputs(registry).Single(i=>i.id==Option("input"));var profile=registry.Get(Option("profile","baseline"));
        Console.WriteLine(DataJson.Write(Measurements.Independent(input,profile.Id,profile.Version,registry.Hash,s=>new ShiftSimulation(s,profile),Path.Combine(Output,"manual-replays"))));
    }
    else if(mode=="campaign")
    {
        var p=registry.Get(Option("profile","baseline"));var result=CampaignStrategy.Run(p.Id,p.Version,registry.Hash,Option("pair","anya+timur").Split('+'),Option("layout","compact"),Option("assignment","ordinal")=="swapped",int.Parse(Option("seed-base","1")),(r,c)=>new CampaignController(r,c,p),evidenceFolder:Path.Combine(Output,"manual-campaign-replays"));Write("manual-campaign-result.json",result);Console.WriteLine(DataJson.Write(result));
    }
    else if(mode=="verify-control")VerifyControl(registry);
    else Console.WriteLine("Modes: prepare | sweep --workers 8 | case --input ID --profile baseline | campaign --profile baseline --pair anya+timur --layout compact --assignment ordinal --seed-base 1 | verify-control");
    return 0;
 }
 public static InputCase[] ReadInputs(BalanceRegistry registry)
 {
    using var plan=JsonDocument.Parse(File.ReadAllText(Path.Combine(Output,"experiment-plan.json")));
    if(plan.RootElement.GetProperty("configurationHash").GetString()!=registry.Hash)throw new InvalidOperationException("Configuration changed after input declaration; rerun prepare explicitly.");
    return plan.RootElement.GetProperty("inputs").EnumerateArray().Select(e=>
    {
        string id=e.GetProperty("id").GetString();var input=JsonSerializer.Deserialize<InputCase>(File.ReadAllText(Path.Combine(Output,"inputs",id+".json")),DataJson.Options);
        if(input.Fingerprint()!=e.GetProperty("hash").GetString())throw new InvalidOperationException("Frozen input changed: "+id);return input;
    }).ToArray();
 }
 private static void RequireSame(RunResult a,RunResult b,string reason)
 {
    if(a.inputHash!=b.inputHash||a.status!=b.status||a.failure!=b.failure||a.finalStateHash!=b.finalStateHash||a.eventHash!=b.eventHash||a.commandsHash!=b.commandsHash)
        throw new InvalidOperationException(reason+": "+a.inputId+" / "+a.profile+" vs "+b.profile);
 }
 private static void RequireSameCampaign(CampaignOutcome a,CampaignOutcome b,string reason)
 {
    if(a.status!=b.status||a.failure!=b.failure||a.complete!=b.complete||a.finalMoney!=b.finalMoney||a.shifts.Count!=b.shifts.Count)throw new InvalidOperationException(reason+": "+a.id);
    for(int i=0;i<a.shifts.Count;i++)
    {
        var x=a.shifts[i];var y=b.shifts[i];
        if(x.inputHash!=y.inputHash||x.status!=y.status||x.failure!=y.failure||x.finalStateHash!=y.finalStateHash||x.eventHash!=y.eventHash)throw new InvalidOperationException(reason+": "+a.id+" shift "+(i+1));
    }
 }
 private static void Prepare(BalanceRegistry registry)
 {
    var snapshots=new List<InputCase>();
    var reference=CampaignStrategy.Run("production-reference",StaffRoster.BalanceVersion,registry.Hash,new[]{"anya","timur"},"reference",false,1,(r,c)=>new CampaignController(r,c),snapshots,Path.Combine(Output,"reference-campaign"));
    Write("reference-campaign.json",reference);if(!reference.complete||snapshots.Count!=6)throw new InvalidOperationException("Published reference strategy no longer completes all six shifts: "+reference.failure);
    Write("reference-snapshots.json",snapshots);
    var templates=Inputs.Diagnostics().Concat(snapshots.SelectMany(original=>new[]{original.seed,original.seed+16,original.seed+100}.Select(seed=>
    {
        var copy=Inputs.WithSeed(original,seed);if(seed!=original.seed)copy.kind="independent-official-snapshot-with-synthetic-seed";return copy;
    }))).ToArray();
    var inputs=templates.SelectMany(Inputs.Expand).OrderBy(i=>i.id,StringComparer.Ordinal).ToArray();
    if(inputs.Select(i=>i.id).Distinct().Count()!=inputs.Length)throw new InvalidOperationException("Duplicate input IDs.");
    Directory.CreateDirectory(Path.Combine(Output,"inputs"));foreach(var input in inputs)File.WriteAllText(Path.Combine(Output,"inputs",input.id+".json"),DataJson.Write(input));
    Write("experiment-plan.json",new{
        schema=1,configurationHash=registry.Hash,baselineCommit=registry.BaselineCommit,inputCount=inputs.Length,profileIds=registry.Profiles.Select(p=>p.Id),pairs=Inputs.Pairs(),diagnosticSeeds=Inputs.Seeds,
        independentScenarios="5 synthetic diagnostics plus 6 snapshots from a legitimately completed baseline campaign; original and two explicitly synthetic seed variants per shift",
        layouts="100 connected legal geometric candidates per room/inventory; fixed Random(46201); compact minimizes and dispersed maximizes shortest raw+hot transport route cost, without simulating a profile",
        assignments=new[]{"ordinal","swapped"},campaignSeedBases=new[]{1,17,101},campaignSeedConstraint="Only base1 / authored vector1..6 is legal in CampaignSaveValidator. Other requested vectors are NOT_RUN, never fake campaigns.",
        campaignStrategy=new{initialMoney=500,initiallyEmpty=true,buyFirstLine=new[]{"Fridge","Prep","Stove","Assembly"},buyExtraPrepAtShift=5,menus=Enumerable.Range(1,6).Select(CampaignStrategy.Menu),upgradesAfter=Enumerable.Range(1,5).Select(CampaignStrategy.UpgradeAfter),procurement="real ForecastCart, using carried stock and money; no grants, sales, retries or adaptive purchases",crew="same concrete pair throughout each compared campaign",failure="stop if goal, budget, chain or transition is invalid"},
        persistenceAdapter="RunnerSaveCodec System.Text.Json plus real CampaignSaveValidator and in-memory ISaveRepository; real kernel/controller/rules; Unity save codec tested separately in lab tests",
        inputs=inputs.Select(i=>new{i.id,hash=i.Fingerprint(),i.kind,i.scenario,i.seed,i.layout,i.geometricTransportCost,i.assignment})});
    Console.WriteLine("PREDECLARED "+inputs.Length+" inputs × 4 profiles; profile outcomes were not used to select layouts.");
 }
 private static void Sweep(BalanceRegistry registry,int workers)
 {
    var inputs=ReadInputs(registry);var results=new ConcurrentBag<RunResult>();var equivalents=new ConcurrentBag<object>();var repeats=new ConcurrentBag<object>();var timer=Stopwatch.StartNew();int completed=0;
    var sourcePaths=new[]{"Core","Localization","Application","Application.Contracts","Campaign","Campaign.Contracts","Economy","Economy.Contracts","Kitchen","Kitchen.Contracts","Orders","Orders.Contracts","Staff","Staff.Contracts"}
        .SelectMany(folder=>Directory.GetFiles("game/Assets/RushHourKitchen/"+folder,"*.cs")).Concat(Directory.GetFiles("game/Assets/ChefBalanceLab/Core","*.cs")).OrderBy(x=>x,StringComparer.Ordinal).ToArray();
    Write("execution-start.json",new{configurationHash=registry.Hash,inputManifestHash=DataJson.Hash(File.ReadAllText(Path.Combine(Output,"experiment-plan.json"))),runtime=System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription,os=System.Runtime.InteropServices.RuntimeInformation.OSDescription,workers,started=DateTimeOffset.UtcNow,simulationSources=sourcePaths.Select(p=>new{path=p,sha256=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(p))).ToLowerInvariant()})});
    Parallel.ForEach(inputs,new ParallelOptions{MaxDegreeOfParallelism=workers},input=>
    {
        foreach(var profile in registry.Profiles)
        {
            var pair=input.crew.Select(c=>c.id).OrderBy(x=>x,StringComparer.Ordinal).ToArray();bool sample=pair.SequenceEqual(new[]{"lev","sonya"})&&input.assignment=="ordinal"&&input.layout=="compact";
            var result=Measurements.Independent(input,profile.Id,profile.Version,registry.Hash,s=>new ShiftSimulation(s,profile),sample?Path.Combine(Output,"replays"):null);results.Add(result);
            if(profile.Id=="baseline")
            {
                var production=Measurements.Independent(input,"production",StaffRoster.BalanceVersion,registry.Hash,s=>new ShiftSimulation(s));RequireSame(production,result,"JSON baseline differs from actual production policy");
                equivalents.Add(new{input.id,passed=true,result.status,result.finalStateHash});
            }
            if(input.assignment=="ordinal"&&(pair.SequenceEqual(new[]{"lev","sonya"})||pair.SequenceEqual(new[]{"anya","timur"})||pair.SequenceEqual(new[]{"anya","misha"})))
            {
                var replay=Measurements.Independent(input,profile.Id,profile.Version,registry.Hash,s=>new ShiftSimulation(s,profile));RequireSame(result,replay,"Deterministic repeat differs");repeats.Add(new{input.id,profile=profile.Id,passed=true});
            }
        }
        int done=Interlocked.Increment(ref completed);if(done%50==0)Console.WriteLine("INPUTS "+done+"/"+inputs.Length+" elapsed="+timer.Elapsed);
    });
    var ordered=results.OrderBy(r=>r.inputId,StringComparer.Ordinal).ThenBy(r=>r.profile,StringComparer.Ordinal).ToArray();
    File.WriteAllLines(Path.Combine(Output,"independent-results.jsonl"),ordered.Select(r=>JsonSerializer.Serialize(r,Lines)));
    Write("baseline-equivalence.json",new{passed=true,count=equivalents.Count,cases=equivalents.OrderBy(x=>JsonSerializer.Serialize(x))});Write("deterministic-repeats.json",new{passed=true,count=repeats.Count,cases=repeats.OrderBy(x=>JsonSerializer.Serialize(x))});
    Console.WriteLine("INDEPENDENT COMPLETE "+ordered.Length+" rows, "+timer.Elapsed);
    var orderedCampaigns=CampaignPhase(registry,workers);
    Write("execution-complete.json",new{passed=true,configurationHash=registry.Hash,independentRows=ordered.Length,completedIndependent=ordered.Count(r=>r.status=="COMPLETE"),invalidStarts=ordered.Count(r=>r.status=="INVALID_START"),campaignRows=orderedCampaigns.Length,campaignNotRun=orderedCampaigns.Count(c=>c.status=="NOT_RUN"),campaignCompleted=orderedCampaigns.Count(c=>c.complete),campaignBaselineEquivalenceCases=60,campaignDeterministicReplayCases=16,zoneViolations=ordered.Count(r=>r.zoneViolation),seconds=timer.Elapsed.TotalSeconds,finished=DateTimeOffset.UtcNow});
    Console.WriteLine("SWEEP COMPLETE "+timer.Elapsed);
 }
 private static CampaignOutcome[] CampaignPhase(BalanceRegistry registry,int workers)
 {
    var timer=Stopwatch.StartNew();
    var campaigns=new ConcurrentBag<CampaignOutcome>();int count=0;
    var jobs=(from pair in Inputs.Pairs() from layout in new[]{"compact","dispersed"} from swapped in new[]{false,true} from seed in new[]{1,17,101} from profile in registry.Profiles select new{pair,layout,swapped,seed,profile}).ToArray();
    Parallel.ForEach(jobs,new ParallelOptions{MaxDegreeOfParallelism=workers},job=>
    {
        var p=job.profile;var result=CampaignStrategy.Run(p.Id,p.Version,registry.Hash,job.pair,job.layout,job.swapped,job.seed,(r,c)=>new CampaignController(r,c,p));campaigns.Add(result);
        if(p.Id=="baseline"&&job.seed==1)
        {var normal=CampaignStrategy.Run(p.Id,p.Version,registry.Hash,job.pair,job.layout,job.swapped,1,(r,c)=>new CampaignController(r,c));RequireSameCampaign(normal,result,"Production vs JSON campaign differs");}
        if(job.seed==1&&job.pair.SequenceEqual(new[]{"lev","sonya"}))
        {var replay=CampaignStrategy.Run(p.Id,p.Version,registry.Hash,job.pair,job.layout,job.swapped,1,(r,c)=>new CampaignController(r,c,p));RequireSameCampaign(result,replay,"Campaign repeat differs");}
        int done=Interlocked.Increment(ref count);if(done%40==0)Console.WriteLine("CAMPAIGNS "+done+"/"+jobs.Length+" elapsed="+timer.Elapsed);
    });
    var orderedCampaigns=campaigns.OrderBy(c=>c.id,StringComparer.Ordinal).ThenBy(c=>c.profile,StringComparer.Ordinal).ToArray();File.WriteAllLines(Path.Combine(Output,"campaign-results.jsonl"),orderedCampaigns.Select(c=>JsonSerializer.Serialize(c,Lines)));
    return orderedCampaigns;
 }
 private static void EnrichCampaigns(BalanceRegistry registry,int workers)
 {
    var prior=File.ReadLines(Path.Combine(Output,"campaign-results.jsonl")).Select(line=>JsonSerializer.Deserialize<CampaignOutcome>(line,DataJson.Options)).ToDictionary(c=>c.id+"/"+c.profile);
    var timer=Stopwatch.StartNew();var rows=CampaignPhase(registry,workers);
    foreach(var row in rows)
    {
        var old=prior[row.id+"/"+row.profile];
        if(old.status!=row.status||old.failure!=row.failure||old.finalMoney!=row.finalMoney||old.complete!=row.complete||old.shifts.Count!=row.shifts.Count)throw new InvalidOperationException("Campaign outcomes changed while capturing input snapshots.");
        for(int i=0;i<row.shifts.Count;i++)if(old.shifts[i].finalStateHash!=row.shifts[i].finalStateHash||old.shifts[i].eventHash!=row.shifts[i].eventHash)throw new InvalidOperationException("Campaign game state changed during snapshot enrichment.");
        if(row.status=="NOT_RUN"&&row.actualSeedVector!=null)throw new InvalidOperationException("NOT_RUN cannot have actual seed vector.");
        foreach(var input in row.preparations)if(input.Fingerprint()!=row.shifts.Single(r=>r.inputId==input.id).inputHash)throw new InvalidOperationException("Captured campaign input hash does not reconcile.");
    }
    Write("campaign-input-capture.json",new{passed=true,configurationHash=registry.Hash,outcomes=rows.Length,inputSnapshots=rows.Sum(c=>c.preparations.Count),sameGameStatesAndEventsAsFirstPass=true,seconds=timer.Elapsed.TotalSeconds,metadata="Explicit requested vs actual seed vectors; full prepared inputs/failure checkpoint; derived geometry cost. No game rules/results changed."});
 }
 private static void VerifyControl(BalanceRegistry registry)
 {
    var current=File.ReadLines(Path.Combine(Output,"independent-results.jsonl")).Select(line=>JsonSerializer.Deserialize<RunResult>(line,DataJson.Options)).Where(r=>r.profile=="baseline").ToDictionary(r=>r.inputId);
    var control=File.ReadLines(Path.Combine(Output,"original-production-results.jsonl")).Select(line=>JsonSerializer.Deserialize<RunResult>(line,DataJson.Options)).ToArray();
    foreach(var row in control)RequireSame(row,current[row.inputId],"Original commit vs refactored JSON baseline differs");if(control.Length!=current.Count)throw new InvalidOperationException("Original control sweep is incomplete.");
    var campaignCurrent=File.ReadLines(Path.Combine(Output,"campaign-results.jsonl")).Select(line=>JsonSerializer.Deserialize<CampaignOutcome>(line,DataJson.Options)).Where(c=>c.profile=="baseline"&&c.seedBase==1).ToDictionary(c=>c.id);
    var campaignControl=File.ReadLines(Path.Combine(Output,"original-production-campaigns.jsonl")).Select(line=>JsonSerializer.Deserialize<CampaignOutcome>(line,DataJson.Options)).ToArray();
    foreach(var row in campaignControl)RequireSameCampaign(row,campaignCurrent[row.id],"Original commit campaign differs");if(campaignControl.Length!=campaignCurrent.Count)throw new InvalidOperationException("Original campaigns are incomplete.");
    Write("original-control-equivalence.json",new{passed=true,baselineCommit=registry.BaselineCommit,independentCases=control.Length,campaignCases=campaignControl.Length,scope="Unmodified pure C# sources read from git baseline commit, compiled independently; canonical final states/events/commands/ledger and campaign outcomes match."});Console.WriteLine("ORIGINAL CONTROL PASS");
 }
}
