"""Rebuild paired CSV tables and scientific figures from the real-kernel JSONL logs."""
import csv, json, statistics, math, sys
from pathlib import Path
from collections import defaultdict, Counter
import matplotlib
matplotlib.use('Agg')
import matplotlib.pyplot as plt
sys.stdout.reconfigure(encoding='utf-8')
ROOT=Path(__file__).resolve().parents[1]
OUT=ROOT/'outputs/CHEF-BALANCE-LAB'
CSV=OUT/'csv'; CSV.mkdir(exist_ok=True)
FIG=OUT/'figures'; FIG.mkdir(exist_ok=True)
PROFILES=['baseline','variant-1','variant-2','variant-3']
NAMES=['Текущий','Вариант 1','Вариант 2','Вариант 3']
def load(name): return [json.loads(s) for s in (OUT/name).read_text(encoding='utf-8-sig').splitlines() if s]
rows=load('independent-results.jsonl'); campaigns=load('campaign-results.jsonl')
def csvout(name, records):
    records=list(records)
    keys=list(dict.fromkeys(k for r in records for k in r))
    with (CSV/(name+'.csv')).open('w',encoding='utf-8-sig',newline='') as f:
        w=csv.DictWriter(f,fieldnames=keys);w.writeheader();w.writerows(records)
def mean(values):
    values=[v for v in values if v is not None]
    return statistics.mean(values) if values else None
def percentile(v,p):
    return sorted(v)[max(0,math.ceil(p*len(v))-1)] if v else None
def enrich(r):
    if r['status']!='COMPLETE':return r
    r['workPersonSeconds']=sum(sum(c['workTicks'].values()) for c in r['chefs'])/10
    r['walkPersonSeconds']=sum(c['walkingTicks'] for c in r['chefs'])/10
    r['idlePersonSeconds']=sum(c['idleTicks'] for c in r['chefs'])/10
    r['workCapacityPercent']=r['workPersonSeconds']/(r['durationTicks']/10*len(r['chefs']))*100
    return r
rows=[enrich(r) for r in rows]
flatkeys=[k for k in rows[0] if k not in ['chefs','stations','deliveredLatencyTicks']]
csvout('independent-results',({k:r.get(k) for k in flatkeys} for r in rows))
csvout('staff',(dict(inputId=r['inputId'],profile=r['profile'],inputHash=r['inputHash'],chef=c['id'],role=c['role'],observedTicks=c['observedTicks'],walkingTicks=c['walkingTicks'],idleTicks=c['idleTicks'],**{'work_'+k:v for k,v in c['workTicks'].items()},**{'completed_'+k:v for k,v in c['completedOperations'].items()},**{'idle_'+k:v for k,v in c['idleReasonTicks'].items()}) for r in rows if r['chefs'] for c in r['chefs']))
csvout('stations',(dict(inputId=r['inputId'],profile=r['profile'],inputHash=r['inputHash'],**s) for r in rows if r['stations'] for s in r['stations']))
csvout('delivered-latencies',(dict(inputId=r['inputId'],profile=r['profile'],deliveredOrdinal=i+1,latencyTicks=t,latencySeconds=t/10) for r in rows if r['deliveredLatencyTicks'] for i,t in enumerate(r['deliveredLatencyTicks'])))
base={r['inputId']:r for r in rows if r['profile']=='baseline'}
metrics=['delivered','lost','missed','money','meanDeliveredSeconds','p95DeliveredSeconds','notDeliveredAcceptedFraction','workPersonSeconds','walkPersonSeconds','idlePersonSeconds','workCapacityPercent']
directions={'delivered':1,'money':1,'lost':-1,'missed':-1,'meanDeliveredSeconds':-1,'p95DeliveredSeconds':-1,'notDeliveredAcceptedFraction':-1}
paired=[]
for r in rows:
    if r['profile']=='baseline':continue
    b=base[r['inputId']]
    assert b['inputHash']==r['inputHash']
    d={k:r[k] for k in ['inputId','inputHash','profile','scenario','pair','pairRoles','seed','layout','assignment']}
    d.update(baselineStatus=b['status'],profileStatus=r['status'])
    for k in metrics:
        bv=b.get(k);rv=r.get(k);delta=None if bv is None or rv is None else rv-bv
        d[k+'_delta']=delta
        d[k+'_relativePercent']=None if delta is None or bv==0 else delta/abs(bv)*100
        if k in directions:d[k+'_meaning']=None if delta is None else 'equal' if delta==0 else 'improved' if delta*directions[k]>0 else 'worsened'
    paired.append(d)
csvout('paired-deltas',paired)
common=[r for r in rows if base[r['inputId']]['status']=='COMPLETE']
def group(records,key):
    g=defaultdict(list)
    for r in records:g[key(r)].append(r)
    return g
def absolute(rs):
    done=[r for r in rs if r['status']=='COMPLETE'];lat=[t/10 for r in done for t in r['deliveredLatencyTicks']]
    accepted=sum(r['accepted'] for r in done)
    return dict(n=len(rs),complete=len(done),invalid=len(rs)-len(done),goalRate=mean([int(r['goalReached']) for r in done]),**{k:mean(r.get(k) for r in done) for k in metrics},pooledMeanDeliveredSeconds=mean(lat),pooledP95DeliveredSeconds=percentile(lat,.95),pooledNotDeliveredFraction=sum(r['notDeliveredAccepted'] for r in done)/accepted if accepted else None)
ab=[dict(profile=p,**absolute([r for r in common if r['profile']==p])) for p in PROFILES]
csvout('common-absolute',ab)
sc=[dict(scenario=s,profile=p,**absolute(rs)) for (s,p),rs in group(common,lambda r:(r['scenario'],r['profile'])).items()]
csvout('scenario-absolute',sc)
team=[dict(scenario=s,pairRoles=t,profile=p,**absolute(rs)) for (s,t,p),rs in group(rows,lambda r:(r['scenario'],r['pairRoles'],r['profile'])).items()]
csvout('team-absolute',team)
delta=[dict(scenario=s,profile=p,n=len(rs),**{k+'_delta':mean(r[k+'_delta'] for r in rs) for k in metrics},deliveredImproved=sum(r['delivered_delta'] is not None and r['delivered_delta']>0 for r in rs),deliveredWorsened=sum(r['delivered_delta'] is not None and r['delivered_delta']<0 for r in rs)) for (s,p),rs in group(paired,lambda r:(r['scenario'],r['profile'])).items()]
csvout('scenario-paired-deltas',delta)
csvout('seed-layout-id-sensitivity',(dict(scenario=s,profile=p,pair=pair,seed=seed,layout=layout,assignment=a,**absolute(rs)) for (s,p,pair,seed,layout,a),rs in group(rows,lambda r:(r['scenario'],r['profile'],r['pair'],r['seed'],r['layout'],r['assignment'])).items()))
csvout('campaign-results',({k:v for k,v in c.items() if k not in ['shifts','preparations','failureSnapshot','actualSeedVector','requestedSeedVector']}|{'actualSeedVector':json.dumps(c['actualSeedVector']),'requestedSeedVector':json.dumps(c['requestedSeedVector'])} for c in campaigns))
csvout('campaign-shifts',(dict(campaignId=c['id'],profile=c['profile'],campaignStatus=c['status'],**{k:v for k,v in enrich(r).items() if k not in ['profile','chefs','stations','deliveredLatencyTicks']}) for c in campaigns for r in c['shifts']))
campaignSummary=[dict(profile=p,legal=sum(c['seedBase']==1 for c in campaigns if c['profile']==p),complete=sum(c['complete'] for c in campaigns if c['profile']==p),statuses=dict(Counter(c['status'] for c in campaigns if c['profile']==p)),meanCompletedMoney=mean(c['finalMoney'] for c in campaigns if c['profile']==p and c['complete'])) for p in PROFILES]
# Sensitivity is paired within identical non-varied conditions, never a comparison of differing teams.
def sensitivity(field,values):
    lookup={(r['scenario'],r['profile'],r['pair'],r['seed'],r['layout'],r['assignment']):r for r in common}
    diffs=[]
    index={'seed':3,'layout':4,'assignment':5}[field]
    for key,r in lookup.items():
        if key[index]!=values[0]:continue
        other=list(key);other[index]=values[1];b=lookup.get(tuple(other))
        if b:diffs.append(dict(profile=r['profile'],scenario=r['scenario'],pair=r['pair'],fromValue=values[0],toValue=values[1],deliveredDelta=b['delivered']-r['delivered'],moneyDelta=b['money']-r['money']))
    csvout('sensitivity-'+field,diffs)
    return dict(n=len(diffs),changed=sum(d['deliveredDelta']!=0 for d in diffs),meanAbsDelivered=mean(abs(d['deliveredDelta']) for d in diffs),maxAbsDelivered=max((abs(d['deliveredDelta']) for d in diffs),default=None))
sens={'layout':sensitivity('layout',['compact','dispersed']),'assignment':sensitivity('assignment',['ordinal','swapped'])}
roleById={'anya':'cold','misha':'cold','timur':'hot','vera':'hot','sonya':'universal','lev':'universal'}
inputDocs={r['inputId']:json.loads((OUT/'inputs'/(r['inputId']+'.json')).read_text()) for r in rows if r['profile']=='baseline'}
identityGroups=group([r for r in rows if r['status']=='COMPLETE'],lambda r:(r['scenario'],r['profile'],r['seed'],r['layout'],tuple(sorted((roleById[c['id']],c['zone'],c['x'],c['y']) for c in inputDocs[r['inputId']]['crew']))))
identity=[dict(scenario=k[0],profile=k[1],seed=k[2],layout=k[3],rolePositions=json.dumps(k[4]),inputs=';'.join(r['inputId'] for r in rs),n=len(rs),deliveredRange=max(r['delivered'] for r in rs)-min(r['delivered'] for r in rs)) for k,rs in identityGroups.items() if len(rs)>1]
csvout('identity-with-fixed-role-positions',identity)
sens['identityFixedRolePositions']=dict(n=len(identity),changed=sum(r['deliveredRange']>0 for r in identity),maxDeliveredRange=max(r['deliveredRange'] for r in identity))
seedGroups=group(common,lambda r:(r['scenario'],r['profile'],r['pair'],r['layout'],r['assignment']))
seedRanges=[dict(scenario=k[0],profile=k[1],pair=k[2],layout=k[3],assignment=k[4],seedCount=len(rs),minDelivered=min(r['delivered'] for r in rs),maxDelivered=max(r['delivered'] for r in rs)) for k,rs in seedGroups.items() if len(rs)==3]
csvout('seed-ranges',seedRanges)
sens['seed']=dict(n=len(seedRanges),changed=sum(r['maxDelivered']!=r['minDelivered'] for r in seedRanges),meanRange=mean(r['maxDelivered']-r['minDelivered'] for r in seedRanges),maxRange=max(r['maxDelivered']-r['minDelivered'] for r in seedRanges))
ops=[]
for (s,p,role),rs in group([dict(scenario=r['scenario'],profile=r['profile'],**c) for r in common for c in r['chefs']],lambda c:(c['scenario'],c['profile'],c['role'])).items():
    ops.append(dict(scenario=s,profile=p,role=role,chefAppearances=len(rs),**{op:mean(c['completedOperations'].get(op,0) for c in rs) for op in ['prep','stove','assembly','pickup','serve']}))
csvout('operations-by-role',ops)
summary={'profiles':ab,'campaigns':campaignSummary,'statuses':dict(Counter(r['status'] for r in rows)),'commonInputs':len(common)//4,'newlyValid':{p:sum(r['status']=='COMPLETE' and base[r['inputId']]['status']!='COMPLETE' for r in rows if r['profile']==p) for p in PROFILES},'sensitivity':sens,'pairedOverall':[dict(profile=p,**{k:mean(d[k+'_delta'] for d in paired if d['profile']==p) for k in metrics}) for p in PROFILES[1:]]}
(OUT/'analysis-summary.json').write_text(json.dumps(summary,ensure_ascii=False,indent=2),encoding='utf-8')
plt.rcParams.update({'font.family':'DejaVu Sans','font.size':10})
colors=['#416e64','#c68c43','#8a659d','#b95d41']
diagnostics=['cold','hot','mixed','hot-rush','split']
fig,axes=plt.subplots(1,2,figsize=(13,5),layout='constrained')
for j,p in enumerate(PROFILES):
    vals=[next(x['delivered'] for x in sc if x['scenario']==s and x['profile']==p) for s in diagnostics]
    axes[0].bar([i+j*.19 for i in range(5)],vals,width=.19,label=NAMES[j],color=colors[j])
    vals=[next(x['pooledNotDeliveredFraction'] for x in sc if x['scenario']==s and x['profile']==p)*100 for s in diagnostics]
    axes[1].bar([i+j*.19 for i in range(5)],vals,width=.19,color=colors[j])
for a in axes:a.set_xticks([i+.285 for i in range(5)],['Холод','Горячее','Смешанное','Наплыв','Два цеха']);a.spines[['top','right']].set_visible(False)
axes[0].set_ylabel('Среднее выданных заказов / смена');axes[1].set_ylabel('Не выдано из принятых, % (суммарная доля)');axes[0].legend(fontsize=9)
fig.suptitle('Одинаковые допустимые входы baseline: диагностические нагрузки')
for ext in ['png','svg']:fig.savefig(FIG/('diagnostics.'+ext),dpi=160)
plt.close(fig)
fig,axes=plt.subplots(1,2,figsize=(12,4.7),layout='constrained')
for j,p in enumerate(PROFILES):
    r=ab[j];bottom=0
    for key,color,label in [('workPersonSeconds','#416e64','Работа'),('walkPersonSeconds','#c68c43','Ходьба'),('idlePersonSeconds','#ddd2b0','Простой')]:
        axes[0].bar(j,r[key],bottom=bottom,color=color,label=label if j==0 else None);bottom+=r[key]
axes[0].set_xticks(range(4),NAMES);axes[0].set_ylabel('Среднее человеко-секунд / смена (всего 480)');axes[0].legend()
axes[1].bar(range(4),[c['complete'] for c in campaignSummary],color=colors);axes[1].set_xticks(range(4),NAMES);axes[1].set_ylim(0,60);axes[1].set_ylabel('Пройдено кампаний / 60 допустимых попыток');axes[1].set_title('Одна фиксированная стратегия и постоянная пара')
for a in axes:a.spines[['top','right']].set_visible(False)
for ext in ['png','svg']:fig.savefig(FIG/('staff-and-campaign.'+ext),dpi=160)
plt.close(fig)
print(json.dumps(summary,ensure_ascii=False,indent=2))
