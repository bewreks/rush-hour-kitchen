from pathlib import Path
import json,csv,statistics,zipfile,hashlib
from collections import defaultdict
root=Path(__file__).resolve().parents[2]
f=Path(__file__).resolve().parent/'results'
rows=json.loads((f/'summary.json').read_text(encoding='utf-8-sig'))
side=json.loads((f/'side.json').read_text(encoding='utf-8-sig'))
def avg(rs,k):return statistics.mean(r[k] for r in rs) if rs else 0
def get(c,w=0,shift=None):return [r for r in rows if r['condition']==c and r['window']==w and (shift is None or r['shift']==shift)]
def table(groups):
 out=['| Условие | n | Успех | В срок | Поздно | Выручка | Опер. прибыль |','|---|---:|---:|---:|---:|---:|---:|']
 for name,rs in groups:out.append(f"| {name} | {len(rs)} | {sum(r['passed'] for r in rs)} | {avg(rs,'onTime'):.2f} | {avg(rs,'late'):.2f} | {avg(rs,'revenue'):.2f} | {avg(rs,'operatingProfit'):.2f} |")
 return '\n'.join(out)
for name,data in [('summary.csv',rows),('side.csv',side)]:
 with (f/name).open('w',newline='',encoding='utf-8-sig') as file:
  w=csv.DictWriter(file,fieldnames=list(data[0]),lineterminator='\n');w.writeheader();w.writerows(data)
base={r['id']:r for r in get('D-manual-pause')}
text='# Измерения экспериментальных очередей\n\nСредние на независимую смену. Денежная единица — целая монета. См. основной [отчёт](../../../docs/MANUAL-ORDER-EXPERIMENT.md) для правил и ограничений.\n\n## Вторая смена, разделение эффектов\n\n'
text+=table([('А: исходный баланс / этапы',get('A-original-stages')),('Б: новый баланс / этапы',get('B-symmetric-stages')),('В: авто целые заказы',get('auto-whole')),('Г: команды на паузе',get('D-manual-pause',shift=2))]+[(f'Д: задержка {d/10:g} с',[r for r in get('E-real-time') if r['reaction']==d]) for d in [10,30,50]])
invalid=[r for r in get('A-original-stages') if r['status']!='completed']
text+=f'\n\nУ А {len(invalid)} недопустимых запусков: исходным двум холодным недоступна плита. Для А–Б по общим допустимым снимкам они исключаются:\n\n'
valid={r['id'] for r in get('A-original-stages') if r['status']=='completed'}
text+=table([(c,[r for r in get(c) if r['id'] in valid]) for c in ['A-original-stages','B-symmetric-stages']])
text+='\n\n## Парный replay: все 240 снимков\n\n'+table([('Обычный срок',list(base.values()))]+[(f'L={w/10:g} с',get('fixed-replay',w)) for w in [200,400,600]])
text+='\n\n| L | Выручка Δ | Опер. прибыль Δ | В срок Δ | Спасён успех | Потерян успех | Успех при зачёте ≥50% |\n|---|---:|---:|---:|---:|---:|---:|\n'
examples=[]
for window in [200,400,600]:
 rs=get('fixed-replay',window)
 rescued=sum(r['passed'] and not base[r['id']]['passed'] for r in rs);harmed=sum(base[r['id']]['passed'] and not r['passed'] for r in rs)
 eligible=0
 for row in rs:
  data=json.loads((f/'raw'/f"{row['id']}-fixed-replay-L{window}-r0.json").read_text(encoding='utf-8-sig'))
  eligible+=row['goal50']>=data['input']['goal'] and row['money']>=0
 text+=f"| {window/10:g} с | {avg(rs,'revenue')-avg(list(base.values()),'revenue'):+.2f} | {avg(rs,'operatingProfit')-avg(list(base.values()),'operatingProfit'):+.2f} | {avg(rs,'onTime')-avg(list(base.values()),'onTime'):+.2f} | {rescued} | {harmed} | {eligible}/{len(rs)} |\n"
 if window==400:
  for label,key in [('additional-income',lambda r:r['operatingProfit']-base[r['id']]['operatingProfit']),('late-head-delays-next-orders',lambda r:base[r['id']]['onTime']-r['onTime'])]:
   row=max(rs,key=key);examples.append({'label':label,'baseline':base[row['id']],'linear':row})
text+='\n\n## Адаптивный L40 — отдельная серия\n\n'+table([('Г: обычный срок',get('D-manual-pause',shift=2)),('Адаптивно L40',get('adaptive-linear',400))])
roles={'anya':'холодный','misha':'холодный','timur':'горячий','vera':'горячий','sonya':'универсал','lev':'универсал'}
groups=defaultdict(list)
for row in get('D-manual-pause',shift=2):groups[' + '.join(sorted(roles[x] for x in row['pair'].split('+')))].append(row)
text+='\n\n## Роли, вторая смена\n\n'+table(sorted(groups.items()))
text+='\n\nВсе 15 конкретных пар ID сохранены в CSV, спавны — в raw. Это не доказательство глобального доминирования пары на всех планах.\n\n## Очередь и стоп-лист, 24 снимка\n\n'+table([(c,[r for r in side if r['condition']==c]) for c in sorted(set(r['condition'] for r in side))])
text+='\n\n## Сквозные кампании\n\n| L | Условия | Полностью пройдено | Всего |\n|---|---|---:|---:|\n'
for window in [0,400]:
 campaigns=json.loads((f/f'campaign-L{window}.json').read_text(encoding='utf-8-sig'))
 for upgrades in [False,True]:
  rs=[r for r in campaigns if r['upgrades']==upgrades]
  text+=f"| {window/10:g} с | {'с улучшениями' if upgrades else 'без улучшений'} | {sum(r['status']=='complete' for r in rs)} | {len(rs)} |\n"
text+='\n\nВсе непройденные кампании останавливаются на фактическом stopShift; их последние сохранения и команды находятся в campaign-L*.json. Неудачный следующий план не заменяется независимым снимком.\n'
(f/'MEASUREMENTS.md').write_text(text,encoding='utf-8')
(f/'examples.json').write_text(json.dumps(examples,ensure_ascii=False,indent=2),encoding='utf-8')
with zipfile.ZipFile(f/'raw-evidence.zip','w',zipfile.ZIP_DEFLATED,compresslevel=9) as archive:
 for sub in ['raw','side']:
  for path in sorted((f/sub).glob('*.json')):archive.write(path,str(Path(sub)/path.name))
(f/'evidence-sha256.json').write_text(json.dumps({p.name:hashlib.sha256(p.read_bytes()).hexdigest() for p in [f/'summary.json',f/'summary.csv',f/'side.json',f/'raw-evidence.zip']},indent=2),encoding='utf-8')
print('Report generated:',len(rows),'main runs;',len(side),'side runs')
