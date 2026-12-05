import csv,json,statistics,hashlib
from pathlib import Path
O=Path('outputs/SHIFT-DECISIONS-QA');O.mkdir(exist_ok=True,parents=True)
def rows(stage):return [json.loads(l) for l in (O/(stage+'-results.jsonl')).read_text(encoding='utf-8-sig').splitlines()]
def csvout(name,records):
 records=list(records)
 if not records:return
 keys=list(dict.fromkeys(k for r in records for k in r))
 with (O/name).open('w',encoding='utf-8-sig',newline='') as f:w=csv.DictWriter(f,keys);w.writeheader();w.writerows(records)
stages=['baseline','waves-only','waves-feasibility','baseline-v2','final-v2','baseline-v3','final-v3','baseline-v4','final-v4','final-v5','final-v6','before-recovery','recovery-trial','recovery-v8','recovery-v9','recovery-minimal','baseline-final','final']
summaries=[]
for stage in stages:
 for t in ['none','earliest','reactive','close-hot']:
  a=[x for x in rows(stage) if x['result']['profile']==t];v=[x['result'] for x in a];assert len(v)==144 and all(r['status']=='COMPLETE' and not r['zoneViolation'] for r in v)
  summaries.append(dict(stage=stage,tactic=t,cases=len(v),goals=sum(r['goalReached'] for r in v),meanDelivered=statistics.mean(r['delivered'] for r in v),meanMoney=statistics.mean(r['money'] for r in v),meanActions=statistics.mean(len(x['interventions']) for x in a)))
csvout('iterations.csv',summaries)
flat=[];chef=[];station=[];actions=[];per=[];queues=[]
for stage in ['baseline-final','final']:
 a=rows(stage)
 for x in a:
  r=x['result'];common=dict(stage=stage,inputId=r['inputId'],tactic=r['profile'],shift=r['shift'],seed=r['seed'],pair=r['pair'],layout=r['layout'])
  flat.append(common|{k:v for k,v in r.items() if not isinstance(v,(list,dict))})
  queues.extend(common|q for q in r.get('queue',[]))
  chef.extend(common|c|{'workTicks':sum(c['workTicks'].values()),'workByKind':json.dumps(c['workTicks']),'completedOperations':json.dumps(c['completedOperations']),'idleByReason':json.dumps(c['idleReasonTicks'])} for c in r['chefs'])
  station.extend(common|s for s in r['stations'])
  actions.extend(common|{k:v for k,v in c.items() if k!='beforeState'} for c in x['interventions'])
 for n in range(1,7):
  for t in ['none','earliest','reactive','close-hot']:
   v=[x['result'] for x in a if x['result']['shift']==n and x['result']['profile']==t];cmd=[x for x in a if x['result']['shift']==n and x['result']['profile']==t]
   lat=sorted(z/10 for r in v for z in r['deliveredLatencyTicks'])
   per.append(dict(stage=stage,shift=n,tactic=t,cases=len(v),goals=sum(r['goalReached'] for r in v),**{k:statistics.mean(r[k] for r in v) for k in ['delivered','lost','stopListDeclined','otherMissed','revenue','purchaseCost','fines','money']},meanDeliveredSeconds=statistics.mean(lat) if lat else None,p95DeliveredSeconds=lat[__import__('math').ceil(len(lat)*.95)-1] if lat else None,acceptedLossFraction=sum(r['notDeliveredAccepted'] for r in v)/sum(r['accepted'] for r in v),unfulfilledDemandFraction=sum(r['potentialDemand']-r['delivered'] for r in v)/sum(r['potentialDemand'] for r in v),actions=statistics.mean(len(x['interventions']) for x in cmd)))
 for inputid in {x['result']['inputId'] for x in a}:
  group=[x for x in a if x['result']['inputId']==inputid];assert len({x['result']['inputHash'] for x in group})==1,'Within-stage tactic inputs differ'
csvout('queues.csv',queues);csvout('runs.csv',flat);csvout('chefs.csv',chef);csvout('stations.csv',station);csvout('interventions.csv',actions);csvout('per-shift.csv',per)
paired=[];a=rows('final');d={(x['result']['inputId'],x['result']['profile']):x for x in a}
for (i,t),x in d.items():
 if t=='none':continue
 b=d[i,'none']['result'];r=x['result'];paired.append(dict(inputId=i,shift=r['shift'],pair=r['pair'],layout=r['layout'],tactic=t,deliveredDelta=r['delivered']-b['delivered'],moneyDelta=r['money']-b['money'],goalDelta=int(r['goalReached'])-int(b['goalReached']),actions=len(x['interventions']),inputHash=r['inputHash']))
csvout('paired.csv',paired)
# Before/after frozen preparations are identical; demand timing is the explicit variable.
b={x['result']['inputId']:x for x in rows('baseline-final') if x['result']['profile']=='none'}
assert all(x['baseInputHash']==b[x['result']['inputId']]['baseInputHash'] for x in a)
campaign=[]
for stage in ['baseline-final','final']:
 for x in [json.loads(l) for l in (O/(stage+'-campaigns.jsonl')).read_text().splitlines()]:
  c=x['campaign'];campaign.append(dict(stage=stage,tactic=x['tactic'],pair=c['pair'],layout=c['layout'],status=c['status'],reached=len(c['shifts']),completed=sum(bool(r['goalReached']) for r in c['shifts']),finalMoney=c['finalMoney'],failure=c['failure']))
csvout('campaigns.csv',campaign)
summary={'independent':per,'campaigns':campaign,'iterations':summaries,'caseExamplesRanked':sorted(paired,key=lambda x:(x['goalDelta'],x['moneyDelta']),reverse=True)[:12],'limitations':['Performance and engagement are not established by simulation.','Station ready backlog is shared by station type; do not sum it over duplicate stations.','Mean/p95 latency uses delivered only; failure fractions are alongside.','Independent seeds span three values per shift. Coupled campaigns use the sole valid authored seed vector1..6.','Layouts preselected geometrically; no per-tactic grants or replay farming.','Mixed-meat diagnostics are separate synthetic stock conditions; main shift5 controls remain all cold.']}
(O/'summary.json').write_text(json.dumps(summary,ensure_ascii=False,indent=2),encoding='utf-8')
import matplotlib
matplotlib.use('Agg')
import matplotlib.pyplot as plt
plt.rcParams.update({'font.family':'DejaVu Sans','font.size':10})
fig,axs=plt.subplots(1,2,figsize=(11,4))
for st,t,label in [('baseline-final','none','До: без команд'),('final','none','После: без команд'),('final','reactive','После: реактивная')]:
 v=sorted([x for x in per if x['stage']==st and x['tactic']==t],key=lambda x:x['shift']);axs[0].plot(range(1,7),[x['goals'] for x in v],marker='o',label=label);axs[1].plot(range(1,7),[x['money'] for x in v],marker='o',label=label)
axs[0].set_ylabel('Успешные случаи из24');axs[1].set_ylabel('Средние деньги после смены')
for ax in axs:ax.set_xlabel('Смена');ax.set_xticks(range(1,7));ax.grid(alpha=.2);ax.legend(fontsize=8)
fig.tight_layout();fig.savefig(O/'before-after.png',dpi=150);plt.close(fig)
print('CSV/JSON/PNG generated; paired input hashes verified')
# Counterfactual queue trajectory, sampled every5s. Lost/declined are retained in raw frames.
case='official-shift-6-s6-dispersed-anya+sonya-ordinal'
fig,axs=plt.subplots(2,1,figsize=(10,5),sharex=True)
for tactic,label in [('none','Без команд'),('reactive','Временный стоп-лист')]:
 d=json.loads((O/'examples'/(case+'-'+tactic+'.json')).read_text(encoding='utf-8-sig'));v=d['frames']
 axs[0].plot([x['tick']/10 for x in v],[x['active'] for x in v],label=label)
 axs[1].plot([x['tick']/10 for x in v],[x['delivered'] for x in v],label=label)
axs[0].set_ylabel('Принятых в работе');axs[1].set_ylabel('Выдано накопительно');axs[1].set_xlabel('Секунды смены')
for ax in axs:
 ax.axvspan(80,110,color='green',alpha=.06);ax.grid(alpha=.2);ax.legend(fontsize=8)
fig.suptitle('Смена6, seed6, Аня+Соня, разнесённая кухня');fig.tight_layout();fig.savefig(O/'queue-counterfactual.png',dpi=150);plt.close(fig)
