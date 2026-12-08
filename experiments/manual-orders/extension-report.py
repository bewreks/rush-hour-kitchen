"""Verify production-command witnesses and write the eight-shift audit. No player data."""
import hashlib
import json
from pathlib import Path
import xml.etree.ElementTree as ET

root = Path(__file__).resolve().parents[2]
folder = root / 'outputs/CAMPAIGN-EXTENSION-QA'
read = lambda name: json.loads((folder / name).read_text(encoding='utf-8-sig'))
witnesses = read('star-witnesses.json')
replay = read('star-public-replay.json')['results']
sensitivity = read('extension-sensitivity.json')
assert len(witnesses) == len(replay) == 8
for i, (w, r) in enumerate(zip(witnesses, replay), 1):
    o, result = w['outcome'], r['actual']
    assert o['shift'] == r['shift'] == i and o['stars'] == result['Stars'] == 3
    assert r['ordersMatchedIndividually'] and r['persistedAndValidated']
    assert result['GoalReached'] and result['Money'] >= 0
    assert o['onTime'] * 5 >= o['demand'] * 4 and o['meanSeconds'] <= 40
    if i >= 7:
        assert o['onTime'] == o['delivered'] == o['demand']
        assert o['lost'] == o['declined'] == o['afterHours'] == 0
        assert w['reactionTicks'] == 20 and w['noFutureKnowledge'] and w['noIntentionalExpiry']
        assert all(q['AssignedChefId'] and q['StartedTick'] >= 0 and q['Status'] == 1 for q in o['orders'])
        assert all(a['kind'] in (3, 5, 11) for a in o['commands']), 'No hidden stop/reorder commands'
    assert w['result']['CampaignComplete'] == (i in (6, 8))  # Archived v6 witness remains a legacy fixture.
    if i >= 7:
        previous = witnesses[i-2]['result']
        assert w['save']['Checkpoint']['Money'] == previous['CurrentResult']['Money']
        assert w['save']['Checkpoint']['Stock'] == previous['CurrentResult']['AvailableStock']
for check in sensitivity:
    assert check['stars'] == 3 and check['lost'] == 0
    if check['reactionSeconds'] <= 5:
        assert check['afterHours'] == 0 and check['delivered'] == (20 if check['shift'] == 7 else 22)
tests = {}
for mode in ('editmode', 'playmode'):
    result = ET.parse(folder / (mode + '.xml')).getroot()
    assert int(result.get('failed')) == 0 and int(result.get('skipped')) == 0
    tests[mode] = {k: int(result.get(k)) for k in ('total', 'passed', 'failed', 'skipped')}
modules = ('Core', 'Application', 'Application.Contracts', 'Campaign', 'Campaign.Contracts', 'Economy', 'Economy.Contracts', 'Kitchen', 'Kitchen.Contracts', 'Orders', 'Orders.Contracts', 'Staff', 'Staff.Contracts')
sources = sorted(p for m in modules for p in (root / 'game/Assets/RushHourKitchen' / m).glob('*.cs'))
audit = dict(version='campaign-eight-shifts-v7', balance='manual-symmetric-v1', lateWindowSeconds=40,
             campaignServiceSeconds=1920, continuousPublicCommandReplay=True, replayShifts=8,
             browserMapSmoke=(folder/'browser-campaign.png').is_file(), newShiftsNoIntentionalExpiry=True, newShiftsNoDeclines=True, decisionReactionSeconds=2,
             decisionUsesFutureArrivals=False, browserManualPlaythrough=False, newHumanPlaytest=False,
             historicalFirstSixUseIntentionalExpiry=True, tests=tests, sensitivity=sensitivity,
             idleTailSeconds={str(w['save']['ShiftNumber']):((2400 if w['save']['ShiftNumber']==7 else 3000)-max(q['CompletedTick'] for q in w['outcome']['orders']))/10 for w in witnesses[6:]},
             runtimeSha256={p.relative_to(root).as_posix():hashlib.sha256(p.read_bytes()).hexdigest() for p in sources})
(folder / 'extension-verified.json').write_text(json.dumps(audit, ensure_ascii=False, indent=2)+'\n', encoding='utf-8')
names = {'anya':'Аня','misha':'Миша','timur':'Тимур','vera':'Вера','sonya':'Соня','lev':'Лев',
         'salad':'Салат','sandwich':'Холодный сэндвич','cheese-salad':'Сырный салат','burger':'Бургер'}
lines = ['# Две новые смены · 8 декабря 2026', '',
'Пользователь отдельно разрешил расширить кампанию двумя сменами. Версия `campaign-eight-shifts-v7`, прежний баланс `manual-symmetric-v1`, оплата L40 и правила звёзд сохранены. Первые шесть расписаний, целей, меню и комнат не менялись.', '',
'7. **Холодный приём**: 4 минуты, 20 гостей, цель 14 выдач в срок. Минимум два холодных блюда; вес холодных в спросе 3 против 1. Два холодных наплыва, общий акцент на разделке и сборке. Дополнительная станция разрешена, но не обязательна.',
'8. **Смена ритма**: 5 минут, 22 гостя, цель 16 выдач в срок. Обязательно холодное и горячее в меню. Горячая волна 00:30–01:40, холодная 02:10–03:30, затем смешанные заказы до 04:30; закрытие 05:00. Это перераспределение нагрузки, а не удлинённый пустой таймер.', '',
'Обе проходят в существующей кухне C с двумя адресными окнами. Кампания теперь содержит 32 минуты обслуживания: 3 + 6×4 + 5. Внешний замер интереса и первого прохождения новым игроком не заявляется.', '',
'## Доказанные прохождения', '',
'Все восемь смен воспроизведены с новой кампании через `CampaignController`: законные покупки, расстановка, реальные деньги и запас, поштучное совпадение заказов, кодирование/декодирование и сохранённый результат. Для старых шести использованы прежние свидетельства с их ограничениями: там встречаются намеренно неназначенные заказы. Для новых смен такой приём не используется.', '',
'| Смена | Команда | В срок | Среднее, с | Деньги до закупки / после смены | Звёзды |',
'|---|---|---:|---:|---:|---:|']
for w in witnesses[6:]:
    o, s = w['outcome'], w['save']
    lines.append(f"| {o['shift']} | {' + '.join(names[c['ChefId']] for c in s['Plan']['Crew'])} | {o['onTime']}/{o['demand']} | {o['meanSeconds']:.2f} | {s['Checkpoint']['Money']} / {o['money']} | 3 |")
lines += ['', 'Все принятые заказы обслуживаются; стоп-лист, ручная отмена, перестановка очередей и скрытые средства не используются. Назначение — через 2 секунды после заявки, по текущей оценке загрузки поваров; будущие заявки не читаются. Расстановка подобрана техническим поиском, не выдана за обычный план начинающего игрока. Отдельно проверены задержки 0/2/5/10 секунд: везде три звезды; до 5 секунд все заказы в срок, при 10 секундах по одному доготовлено после закрытия и правильно исключено из выданного. Проверка разных составов с тем же меню/кухней — `extension-crews.json`; единственная обязательная пара не требуется.', '',
'При двухсекундной реакции последнее блюдо выдано за 6,5 с и 4,2 с до закрытия соответственно: минутного пустого ожидания в этих прохождениях нет.', '', '## План для повторения', '',
'В обеих новых сменах из этого прохождения уже куплены все четыре улучшения (по одному на прежних переходах); новые улучшения и оборудование не покупаются. Это продолжение с деньгами/запасами предыдущих смен, а не независимый старт с подаренным бюджетом. Не обещаем выигрыш после любой неудачной истории закупок.', '',
'Координаты — опорный угол в плитках 0,5 м, поворот 0–3. Одна плита, одна разделка, одна сборка, один холодильник; оставшаяся купленная ранее плита хранится на складе. Все подходы и пути проверяются штатным стартом.']
for w in witnesses[6:]:
    s = w['save']
    lines += ['', f"### Смена {s['ShiftNumber']}", '', 'Меню: '+', '.join(names[x] for x in s['Plan']['Menu'])+'.', '',
              '| Станция | ID | X | Y | Поворот |', '|---|---|---:|---:|---:|']
    for st in s['Plan']['Stations']:
        lines.append(f"| {['Холодильник','Разделка','Плита','Сборка','Выдача'][st['Kind']]} | {st['Id']} | {st['X']} | {st['Y']} | {st['Rotation']} |")
    lines += ['', 'Точный список закупки: '+', '.join(f"{x['IngredientId']} ×{x['Quantity']}" for x in s['Plan']['Cart'] if x['Quantity'])+'.', '', '| Время, с | Назначение |', '|---:|---|']
    for a in w['outcome']['commands']:
        if a['chef']: lines.append(f"| {a['tick']/10:.1f} | #{a['target']} → {names[a['chef']]} |")
lines += ['', '## Переход, сохранения и интерфейс', '',
'Завершённое старое сохранение шестой смены проходит проверку прежней версии и мигрирует без изменения результата, денег, запасов и оборудования. Финальный флаг снимается, открывается обычный переход к седьмой. Только восьмая завершает новую кампанию. Проверены повтор, новый AttemptId, откат к тому же финансовому снимку и запрет ложного финала на шестой/седьмой.', '',
'Карта показывает восемь карточек; нативная прокрутка позволяет добраться до финальной на 800×600, 1280×720 и 1920×1080. Проверены hit-test и действие продолжения. UI Toolkit, исходные изображения комнат, библиотека карточек и ширина панели заказов сохранены. Снимки карты — UI fixtures, не браузерное ручное прохождение.', '',
'## Проверки и воспроизведение', '',
f"Unity L40: {tests['editmode']['passed']} EditMode + {tests['playmode']['passed']} PlayMode, без падений и пропусков. Каталог локализации, структура расписания, допустимые меню, прогнозы, границы фаз и пять seed проверены отдельно от фиксированных seed реальной кампании.", '',
'`outputs/CAMPAIGN-EXTENSION-QA/star-witnesses.json` — входы и команды; `star-public-replay.json` — независимое воспроизведение; `extension-verified.json` — проверки и хеши runtime. Новые смены имеют запас по скорости при 5-секундной реакции, но это автоматизированная проверка, а не оценка удобства живым игроком.', '',
'```powershell',
'python experiments/manual-orders/export-controls.py',
'dotnet run -c Release --project experiments/manual-orders/Study.csproj -p:DefineConstants=RHK_LINEAR_PAYMENT -p:BaseOutputPath=bin/extension/ -p:BaseIntermediateOutputPath=obj/extension/ -- outputs/CAMPAIGN-EXTENSION-QA --extension',
'# Unity: EditMode RHK.Tests.Localization + CampaignExtensionTests + ManualExperimentPersistenceTests + CampaignMapExposesAllEightRealDemandCounts',
'# PlayMode: CampaignExtension + CampaignPreviewsFollowTheThreeApprovedHtmlSources + ManualExperiment + PlayableWorldTests + PersistentInputTests',
'# Для native-тестов исторических L40-сохранений временно включить RHK_LINEAR_PAYMENT для активной платформы; после проверки вернуть настройки.',
'python experiments/manual-orders/extension-report.py',
'```', '']
(root / 'docs/CAMPAIGN-EXTENSION.md').write_text('\n'.join(lines), encoding='utf-8')
print('PASS: eight public campaign replays; two new fair 3-star witnesses; reaction, continuity, native tests and source hashes.')
