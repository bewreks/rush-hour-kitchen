"""Validate the frozen witnesses and public campaign replay; write the audit report."""
import hashlib
import json
import subprocess
from pathlib import Path

root = Path(__file__).resolve().parents[2]
folder = root / 'experiments/manual-orders/results'
witnesses = json.loads((folder / 'star-witnesses.json').read_text(encoding='utf-8'))
replay = json.loads((folder / 'star-public-replay.json').read_text(encoding='utf-8'))
assert len(witnesses) == len(replay['results']) == 6
assert [w['outcome']['shift'] for w in witnesses] == list(range(1, 7))
assert all(r['verified'] and r['persistedAndValidated'] and r['ordersMatchedIndividually'] for r in replay['results'])

names = {'burger': 'Бургер', 'salad': 'Салат', 'soup': 'Суп', 'sandwich': 'Сэндвич', 'stew': 'Рагу', 'cheese-salad': 'Сырный салат', 'anya': 'Аня', 'timur': 'Тимур', 'vera': 'Вера', 'sonya': 'Соня', 'lev': 'Лев', 'misha': 'Миша', 'vegetables': 'Овощи', 'greens': 'Зелень', 'bun': 'Булочки', 'meat': 'Мясо', 'broth': 'Бульон', 'cheese': 'Сыр'}
kinds = ['Холодильник', 'Разделка', 'Плита', 'Сборка', 'Выдача']
upgrades = {1: ('Нож', 60), 2: ('Плита', 80), 4: ('Сборка', 60), 8: ('Обучение', 75)}
prices = [80, 60, 80, 60]
summary = []
for w, public in zip(witnesses, replay['results']):
    o, actual = w['outcome'], public['actual']
    assert o['stars'] == actual['Stars'] == 3
    assert o['onTime'] * 5 >= o['demand'] * 4
    assert actual['GoalReached'] and actual['Money'] >= 0
    assert actual['DeliveredElapsedTicks'] <= actual['Delivered'] * 400
    assert o['money'] == actual['Money']
    summary.append(dict(shift=o['shift'], stars=actual['Stars'], goal=[6, 9, 10, 11, 12, 14][o['shift']-1], onTime=o['onTime'], demand=o['demand'], delivered=o['delivered'], lost=o['lost'], afterHours=o['afterHours'], late=actual['LateDelivered'], meanSeconds=o['meanSeconds'], speedMarginSeconds=40-o['meanSeconds'], money=o['money']))

modules = ['Core', 'Localization', 'Application', 'Application.Contracts', 'Campaign', 'Campaign.Contracts', 'Economy', 'Economy.Contracts', 'Kitchen', 'Kitchen.Contracts', 'Orders', 'Orders.Contracts', 'Staff', 'Staff.Contracts']
sources = sorted(p for module in modules for p in (root / 'game/Assets/RushHourKitchen' / module).glob('*.cs'))
manifest = {str(p.relative_to(root)).replace('\\', '/'): hashlib.sha256(p.read_bytes()).hexdigest() for p in sources}
runtime_dirty = subprocess.check_output(['git', 'diff', '--name-only', 'HEAD', '--', 'game/Assets/RushHourKitchen'], cwd=root, text=True).splitlines()
assert not any(p.endswith('.cs') for p in runtime_dirty), 'Runtime C# was edited during audit'
changed_since_audit = subprocess.check_output(['git', 'diff', '--name-only', '84c6413', '--', *manifest], cwd=root, text=True).splitlines()
assert not changed_since_audit, 'Audited runtime differs from pinned 84c6413; run a new audit'
audit = dict(date='2026-12-08', scope='experimental linear L40; six fixed campaign seeds; manual-symmetric-v1', runtimeSourceCommit='84c6413', runtimeChanged=False, compilation='Study.csproj links unchanged gameplay sources; RHK_LINEAR_PAYMENT', method='evolutionary offline assignment/priority search, legal preparation and CampaignRules results, then one new CampaignController campaign replay with persistent repository and individual order comparisons', browserPlaythrough=False, exhaustiveSearch=False, zeroReactionTicks=True, usesIntentionalUnassignedExpiry=True, stockAndWalletContinuous=True, summary=summary, runtimeSha256=manifest, witnessSha256=hashlib.sha256((folder / 'star-witnesses.json').read_bytes()).hexdigest(), publicReplaySha256=hashlib.sha256((folder / 'star-public-replay.json').read_bytes()).hexdigest())
(folder / 'star-audit.json').write_text(json.dumps(audit, ensure_ascii=False, indent=2)+'\n', encoding='utf-8')

lines = ['# Проверка трёх звёзд · эксперимент L40 · 8 декабря 2026', '',
'Все шесть смен достижимы на три звезды в одном последовательном прохождении. Изменений игрового баланса, начисления звёзд, сроков, спроса, движения и денег нет. Проверена экспериментальная ветка `codex/manual-order-assignment`, runtime исходного коммита `84c6413`; основной баланс `recipe-specialization-v1` и контрольный вариант без окна просрочки этим результатом не проверены.', '',
'Подтверждение выполнено на реальных C#-источниках игры, включённых в .NET harness, затем отдельным воспроизведением всех шести смен через `CampaignController` с новой кампании. Проверены успешность каждой команды, покупка и размещение принадлежащего оборудования, доступность рецептов, один платный апгрейд между сменами, фактическая закупка, перенос денег/остатков, каждый заказ (рецепт, исполнитель, приём, начало, выдача/отмена, оплата), результат и кодирование/декодирование сохранения. Это проверка игровой логики и команд, не ручное прохождение WebGL и не проверка удобства интерфейса.', '',
'| Смена | Цель в срок | В срок / весь спрос | Средняя выдача, с | Звёзды | Отменено | После смены | Деньги |',
'|---|---:|---:|---:|---:|---:|---:|---:|']
for o in summary:
    lines.append(f"| {o['shift']} | {o['goal']} | {o['onTime']} / {o['demand']} | {o['meanSeconds']:.2f} | 3 | {o['lost']} | {o['afterHours']} | {o['money']} |")
lines += ['', '## Что ограничивает вывод', '',
'Поиск не исчерпывающий: достаточно одного воспроизводимого примера достижимости. Не утверждаем, что это лучшие или единственные планы. Назначение выполняется на первом доступном тике (100 мс) после появления заявки, все команды на одном тике применяются без продвижения времени. Активная пауза разрешена игрой, но человеческая скорость и ошибки здесь не моделируются.', '',
'В сменах 1–4 и 6 найденный план намеренно оставляет отдельные принятые заказы без назначения до личного истечения срока. Отмена и штраф происходят обычными правилами, показатели не подменяются. Это существенный результат проверки: нынешние звёзды допускают такую тактику, а цель скорости не штрафует средним временем невыданные заказы. Стоп-лист в этих свидетельствах не использован; отказ до приёма и отмена принятого заказа не смешиваются. Пятая смена проходит без отмен. В четвёртой один заказ доготовлен после закрытия и по утверждённому правилу исключён из выданного и среднего времени.', '',
'В первой смене запас по среднему времени — 1,34 с на выданный заказ, в шестой — 0,44 с. Поэтому формальная достижимость подтверждена, но комфортность и запас на действия игрока не подтверждены. Для человеческого плейтеста особенно важны смены 1 и 6. Баланс автоматически не исправлялся.', '',
'## Условия звёзд', '',
'Три независимых условия должны выполняться одновременно: цель по выдаче в срок и неотрицательные деньги; минимум 80% всего запланированного спроса выдано в срок; среднее от принятия до выдачи не больше 40 с среди заказов, выданных до/на закрытии. Заказы с опозданием внутри смены входят в среднее; отменённые и доготовленные после смены — нет. Эти же условия повторно проверены в `star-audit-report.py` по результатам реальной кампании.', '',
'## Воспроизводимые планы', '',
'Координаты станций — опорный угол в целых плитках 0,5 м, поворот 0–3. Окна фиксированы. Список запасов и закупки приведён для всего прохождения; нельзя воспроизводить позднюю смену с произвольными деньгами/складом. В журнале ниже время — игровое, без пауз. Номер заявки равен ID в полном JSON, он сохраняется при отменах. Неназначенные заявки не обслуживать. Звёзды и деньги берутся из результата игры, не пересчитываются отдельной моделью.']
prev_upgrade = 0
prev_equipment = set()
previous_money = 500
for w, o in zip(witnesses, summary):
    save = w['save']; plan = save['Plan']; cp = save['Checkpoint']; new_flags = cp['Upgrades'] & ~prev_upgrade
    bought = [e for e in cp['Equipment'] if e['Id'] not in prev_equipment]
    lines += ['', f"### Смена {o['shift']}", '', f"Меню: {', '.join(names[i] for i in plan['Menu'])}. Команда: {', '.join(names[c['ChefId']] for c in plan['Crew'])}.", '',
              f"До подготовки {previous_money}; улучшение: {', '.join(upgrades[b][0]+' за '+str(upgrades[b][1]) for b in upgrades if new_flags & b) or 'нет'}; новое оборудование: {', '.join(kinds[e['Kind']]+' за '+str(prices[e['Kind']]) for e in bought) or 'нет'}; перед закупкой {cp['Money']}; продукты {w['outcome']['purchase']}; перед началом {cp['Money']-w['outcome']['purchase']}; после смены {o['money']}.", '',
              'Остатки до закупки: '+(', '.join(names[s['IngredientId']]+' ×'+str(s['Quantity']) for s in cp['Stock'] if s['Quantity']) or 'нет')+'.', '',
              'Купить: '+', '.join(names[s['IngredientId']]+' ×'+str(s['Quantity']) for s in plan['Cart'] if s['Quantity'])+'.', '',
              '| Станция | ID | X | Y | Поворот |', '|---|---|---:|---:|---:|']
    for s in plan['Stations']:
        lines.append(f"| {kinds[s['Kind']]} | {s['Id']} | {s['X']} | {s['Y']} | {s['Rotation']} |")
    lost = [q['Id'] for q in w['outcome']['orders'] if q['Status'] == 2]
    assert all(q['StartedTick'] == -1 for q in w['outcome']['orders'] if q['Status'] == 2)
    lines += ['', 'Оставить без назначения до отмены: '+(', '.join(map(str, lost)) or 'нет')+'.', '', '| Время, с | Действие |', '|---:|---|']
    for a in w['outcome']['commands']:
        # Enum values are taken from the unchanged public contract.
        if a['chef']:
            text = f"Заказ #{a['target']} → {names[a['chef']]}"
        elif a['kind'] == 13:
            text = f"Заказ #{a['target']} → позиция очереди {a['index']} (индекс с нуля)"
        else:
            continue
        lines.append(f"| {a['tick']/10:.1f} | {text} |")
    prev_upgrade = cp['Upgrades']; prev_equipment = {e['Id'] for e in cp['Equipment']}; previous_money = o['money']
lines += ['', '## Файлы и повторная проверка', '',
'`experiments/manual-orders/results/star-witnesses.json` содержит входы всех шести смен, результаты, команды и поштучные заказы. `star-public-replay.json` — отдельное прохождение через команды кампании и валидируемый репозиторий сохранений. `star-audit.json` — итоговые проверки, ограничения и SHA-256 всех скомпилированных предметных/прикладных исходников. `star-attempts.json` — только сохранённая часть поиска после последнего продолжения, не полный перебор.', '',
'```powershell',
'dotnet run -c Release --project experiments/manual-orders/Study.csproj -p:DefineConstants=RHK_LINEAR_PAYMENT -p:BaseOutputPath=bin/stars-replay/ -p:BaseIntermediateOutputPath=obj/stars-replay/ -- experiments/manual-orders/results --stars-replay',
'python experiments/manual-orders/star-audit-report.py',
'```', '',
'Для нового поиска с нуля использовать пустой каталог результатов и `--stars` вместо `--stars-replay`. Поиск детерминирован по своим seed, но не обещает найти тот же план при изменении программы поиска. Сохранённые команды — основание воспроизводимости текущего отчёта. Изменение игровой логики требует нового аудита.']
(root / 'docs/THREE-STAR-FEASIBILITY-EXPERIMENT.md').write_text('\n'.join(lines)+'\n', encoding='utf-8')
print('Verified all six shifts at 3 stars; public command replay, wallet/stock continuity, individual orders and persisted results.')
