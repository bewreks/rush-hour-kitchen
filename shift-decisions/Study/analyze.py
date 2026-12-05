import json,csv,statistics,hashlib,subprocess,zipfile
from pathlib import Path
O=Path('outputs/DECISION-LEVER-STUDY');r={n:[json.loads(l) for l in (O/(n+'.jsonl')).read_text(encoding='utf-8-sig').splitlines()] for n in ['ablation','bursts','model-pilot','confirm']}
def writecsv(name,rows):
 rows=list(rows)
 with (O/name).open('w',encoding='utf-8-sig',newline='') as f:w=csv.DictWriter(f,fieldnames=list(rows[0]));w.writeheader();w.writerows(rows)
summary=[];pairs=[]
for study,rows in r.items():
 for timing in sorted({x.get('timing','unchanged') for x in rows}):
  a=[x for x in rows if x.get('timing','unchanged')==timing]
  index={(x['result']['inputId'],x['result']['profile']):x for x in a}
  for tactic in sorted({x['result']['profile'] for x in a}):
   v=[x for x in a if x['result']['profile']==tactic];z=[x['result'] for x in v]
   summary.append(dict(study=study,timing=timing,tactic=tactic,cases=len(z),goals=sum(x['goalReached'] for x in z),delivered=statistics.mean(x['delivered'] for x in z),lost=statistics.mean(x['lost'] for x in z),money=statistics.mean(x['money'] for x in z),consumed=statistics.mean(x['consumedIngredientCost'] for x in z),actions=statistics.mean(len(x['actions']) for x in v),verifiedForks=sum(x.get('verifiedForks',0) for x in v)))
   for x in v:
    q=x['result'];b=index[q['inputId'],'none']['result'];assert q['inputHash']==b['inputHash'];assert q['status']=='COMPLETE' and not q['zoneViolation']
    pairs.append(dict(study=study,timing=timing,tactic=tactic,inputId=q['inputId'],shift=q['shift'],seed=q['seed'],pair=q['pair'],layout=q['layout'],goalDelta=int(q['goalReached'])-int(b['goalReached']),deliveredDelta=q['delivered']-b['delivered'],moneyDelta=q['money']-b['money'],consumedDelta=q['consumedIngredientCost']-b['consumedIngredientCost'],stockAtCostWealthDelta=q['money']-b['money']-q['consumedIngredientCost']+b['consumedIngredientCost'],actions=len(x['actions'])))
writecsv('summary.csv',summary);writecsv('paired.csv',pairs)
per=[]
for n in range(1,7):
 for t in ['none','old-reactive','model-priority','hybrid']:
  a=[x for x in r['confirm'] if x['result']['shift']==n and x['result']['profile']==t];v=[x['result'] for x in a];per.append(dict(shift=n,tactic=t,cases=len(v),goals=sum(x['goalReached'] for x in v),money=statistics.mean(x['money'] for x in v),delivered=statistics.mean(x['delivered'] for x in v),actions=statistics.mean(len(x['actions']) for x in a)))
writecsv('per-shift.csv',per)
# The full matrix validates the algorithm also on the two seed variants outside the pilot.
held=[]
for pilot in [True,False]:
 for t in ['none','old-reactive','model-priority','hybrid']:
  a=[x['result'] for x in r['confirm'] if x['result']['profile']==t and (x['result']['seed']==x['result']['shift'])==pilot];held.append(dict(pilot=pilot,tactic=t,cases=len(a),goals=sum(x['goalReached'] for x in a),money=statistics.mean(x['money'] for x in a)))
writecsv('heldout.csv',held)
(O/'summary.json').write_text(json.dumps(dict(summary=summary,perShift=per,heldout=held,bestExamples=sorted([p for p in pairs if p['study']=='confirm' and p['tactic']=='model-priority'],key=lambda x:(x['goalDelta'],x['moneyDelta']),reverse=True)[:5]),ensure_ascii=False,indent=2),encoding='utf-8')
plan={'baselineCommit':'6963334','date':'2026-12-06','rules':'recipe-specialization-v1; prices/counts/goals/patience/routes unchanged; compressed arrival windows only in explicitly isolated rejected burst experiment','methods':{'ablation':'144 same frozen preparations x6 controllers','bursts':'144 x2 linear timestamp-compression variants x6 controllers; shifts1/5 unchanged','pilot':'48 authored-seed preparations x5 controllers','confirm':'144 preparations x4 controllers; 96 preparations use the two seeds outside pilot','queueModel':'Exact known-queue projection through next65.1s, all future actual arrivals removed. Artificial one-order admission probe at next tick only for rejected model-stop pilot. Model priority uses no future demand or probes. Every fork must match current canonical state except potential-total and must leave live state untouched. Research controller, not a cheap player heuristic or runtime AI.','hybrid':'Same model priorities + unchanged old stop-list policy; future waves only via existing public coarse outlook','runtimeChange':'Compact shared order cards only; no automatic controller added to game; staffing policy unchanged'},'sourceSha256':{str(p).replace('\\','/'):hashlib.sha256(p.read_bytes()).hexdigest() for p in Path('shift-decisions/Study').glob('*.cs')},'staffFilesUnchanged':subprocess.check_output(['git','diff','6963334','--','game/Assets/RushHourKitchen/Staff','game/Assets/RushHourKitchen/Staff.Contracts'],text=True)==''}
assert plan['staffFilesUnchanged'];(O/'plan.json').write_text(json.dumps(plan,ensure_ascii=False,indent=2),encoding='utf-8')
with zipfile.ZipFile(O/'raw-results.zip','w',zipfile.ZIP_DEFLATED,compresslevel=7) as z:
 manifest={}
 for name in ['ablation','bursts','model-pilot','confirm']:
  p=O/(name+'.jsonl');z.write(p,p.name);manifest[p.name]=hashlib.sha256(p.read_bytes()).hexdigest()
 for p in Path('outputs/SHIFT-DECISIONS-QA/inputs').glob('*.json'):z.write(p,'inputs/'+p.name);manifest['inputs/'+p.name]=hashlib.sha256(p.read_bytes()).hexdigest()
 z.writestr('sha256.json',json.dumps(manifest,indent=2))
print('Matched-input comparisons verified; raw archive bytes', (O/'raw-results.zip').stat().st_size)
