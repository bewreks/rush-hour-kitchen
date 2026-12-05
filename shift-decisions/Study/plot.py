import json
from pathlib import Path
import matplotlib
matplotlib.use('Agg')
import matplotlib.pyplot as plt
O=Path('outputs/DECISION-LEVER-STUDY');s=json.loads((O/'summary.json').read_text(encoding='utf-8'));rows=s['summary'];names=['none','old-reactive','priority-only','stop-only'];labels=['Без команд','Старая вместе','Только приоритет','Только стоп-лист'];v=[next(r for r in rows if r['study']=='ablation' and r['tactic']==n) for n in names]
plt.rcParams.update({'font.family':'DejaVu Sans','font.size':10});fig,ax=plt.subplots(1,2,figsize=(11,4));ax[0].bar(labels,[r['money']-v[0]['money'] for r in v],color=['#c8af85','#c89564','#5d9589','#be784d']);ax[0].set_ylabel('Прибавка денег к контролю');ax[1].bar(labels,[v[0]['consumed']-r['consumed'] for r in v],color=['#c8af85','#c89564','#5d9589','#be784d']);ax[1].set_ylabel('Сохранённое сырьё по себестоимости');fig.tight_layout();fig.savefig(O/'ablation.png',dpi=150);plt.close(fig)
fig,ax=plt.subplots(figsize=(8,4));per=s['perShift']
for t,label in [('none','Без команд'),('old-reactive','Старая тактика'),('model-priority','Прогноз текущей очереди')]:
 a=sorted([p for p in per if p['tactic']==t],key=lambda p:p['shift']);ax.plot(range(1,7),[r['goals'] for r in a],marker='o',label=label)
ax.set_xlabel('Смена');ax.set_ylabel('Цель выполнена, из24');ax.set_xticks(range(1,7));ax.grid(alpha=.2);ax.legend();fig.tight_layout();fig.savefig(O/'queue-model.png',dpi=150);plt.close(fig)
