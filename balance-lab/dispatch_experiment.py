"""Generate an explicitly isolated ETA counterfactual; never edits the Unity runtime."""
import hashlib,json,argparse
from pathlib import Path
R=Path(__file__).resolve().parents[1]
p=R/'game/Assets/RushHourKitchen/Application/ShiftSimulation.cs';source=p.read_text(encoding='utf-8-sig')
parser=argparse.ArgumentParser();parser.add_argument('--mode',choices=['eta','feasible','specialist','chain','chain-only'],default='eta');mode=parser.parse_args().mode
old='path.Length-1,order.Id,order.Stage,station.Id,chef.Definition.Id'
assert source.count(old)==1
replacement='EstimatedTaskTicks(path.Length-1,order,chef,station),order.Id,order.Stage,station.Id,chef.Definition.Id'
method='''        private int EstimatedTaskTicks(int cells,OrderRecord order,ChefAgent chef,StationPlacement station)
        {
            int walk=checked((cells*100+(Trained?22:19))/(Trained?23:20));
            int work=order.Stage<0?setup.Rules.PickupTicks:order.Stage==order.Recipe.Steps.Count?setup.Rules.DeliveryTicks:
                OperationTiming.WorkTicks(order.Recipe.Steps[order.Stage].BaseTicks,workPolicy.DurationTenths(chef.Definition,order.Recipe.Steps[order.Stage].RequiredSkill,UsesStove(order.Recipe)),IsUpgraded(station.Kind));
            return checked(walk+work);
        }
'''
marker='        private void Dispatch()';assert source.count(marker)==1
trial=source.replace(old,replacement).replace(marker,method+marker)
if mode=='specialist':
    trial=trial.replace('return checked(walk+work);','return checked(work*10000+walk);')
if mode=='feasible':
    trial=trial.replace('                        yield return new Candidate','                        if(Tick+EstimatedTaskTicks(path.Length-1,order,chef,station)>Math.Min(order.DeadlineTick,setup.Rules.CloseTick))continue;\n                        yield return new Candidate')
if mode in ['chain','chain-only']:
    chain='''        private readonly Dictionary<(string recipe,string zone,string source,int stage,string hatch),int> remainingBounds=new Dictionary<(string,string,string,int,string),int>();
        private int RemainingBound(RecipeDefinition recipe,string zone,StationPlacement source,int stage,string servingTargetId)
        {
            var key=(recipe.Id,zone,source.Id,stage,servingTargetId);
            if(remainingBounds.TryGetValue(key,out var cached))return cached;
            int best=int.MaxValue/4;
            bool serve=stage==recipe.Steps.Count;
            var kind=serve?StationKind.Hatch:recipe.Steps[stage].Station;
            var skill=serve?ChefSkill.None:recipe.Steps[stage].RequiredSkill;
            var workers=chefs.Values.Where(c=>c.Assignment.ZoneId==zone&&CanWork(c.Definition,skill,recipe)).ToArray();
            if(workers.Length==0)return best;
            foreach(var next in layout.Stations.Where(s=>s.ZoneId==zone&&s.Kind==kind&&(!serve||servingTargetId==null||s.Id==servingTargetId)))
            {
                var path=KitchenNavigation.FindPath(layout,zone,source.Access,next.Access);if(path.Count==0)continue;
                int walk=((path.Count-1)*100+(Trained?22:19))/(Trained?23:20);
                int work=serve?setup.Rules.DeliveryTicks:workers.Min(c=>OperationTiming.WorkTicks(recipe.Steps[stage].BaseTicks,workPolicy.DurationTenths(c.Definition,skill,UsesStove(recipe)),IsUpgraded(next.Kind)));
                int remaining=serve?0:RemainingBound(recipe,zone,next,stage+1,servingTargetId);
                best=Math.Min(best,walk+work+remaining);
            }
            remainingBounds[key]=best;return best;
        }
'''
    trial=trial.replace(marker,chain+marker)
    trial=trial.replace('                        yield return new Candidate','                        if(Tick+EstimatedTaskTicks(path.Length-1,order,chef,station)+(order.Stage==order.Recipe.Steps.Count?0:RemainingBound(order.Recipe,order.ZoneId,station,order.Stage+1,order.ServingTargetId))>Math.Min(order.DeadlineTick,setup.Rules.CloseTick))continue;\n                        yield return new Candidate')
    if mode=='chain-only':trial=trial.replace(replacement,old)
target=R/'work/dispatch-investigation';target.mkdir(parents=True,exist_ok=True)
(target/'ShiftSimulation.cs').write_bytes(trial.encode('utf-8'))
out=R/'outputs/DISPATCH-INVESTIGATION';out.mkdir(exist_ok=True)
(out/(mode+'-counterfactual.json')).write_text(json.dumps(dict(mode=mode,source=str(p.relative_to(R)),sourceSha256=hashlib.sha256(p.read_bytes()).hexdigest(),trialSha256=hashlib.sha256(trial.encode()).hexdigest(),change='ETA: integer walk+work. Feasible: reject impossible current stage. Chain: reject impossible optimistic remaining recipe. Specialist: minimize work ticks before walk. Pinned/deadline/arrival precede these tie-breaks. No permissions/speeds/catalog/economy/seed changes.',scope='CLI counterfactual only; Unity runtime and published builds untouched'),indent=2),encoding='utf-8')
