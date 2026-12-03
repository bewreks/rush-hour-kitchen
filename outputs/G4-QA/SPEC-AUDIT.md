# G4 — независимый аудит спецификации и границ

3 декабря 2026. Статус: **технические доказательства G4 подтверждены, итоговая пользовательская приёмка открыта**. G4 технически реализован и проверен в перечисленной области: 373/373 автоматических PASS, все шесть реальных Web6-смен совпали с headless, точный опубликованный Web8 прошёл повтор шестой смены и partial-tutorial Start2. Whole-UI нативного UI Toolkit построен на утверждённой HTML-основе; десять FHD-снимков независимо просмотрены. GitHub Pages 1a9bfd / public HTTP 11/11 bytes/SHA/MIME PASS. Это не пользовательское слуховое утверждение/проверка понятности, не полная нативная Chrome/Edge-матрица и не формальная ВМ 4 ГБ/G5; эти gates остаются открыты. [REPORT](REPORT.md), [контракт](../../docs/G4-INTEGRATION-CONTRACT.md). Публичный UI smoke точного Web8 PASS; scoped evidence приведён ниже.

## 1. Сохранённая граница

**Whole-UI по прямому напоминанию пользователя:** весь runtime UI нативный Toolkit и следует утверждённому HTML по композиции/theme/art/controls/states. [UI-сверка](UI-REFERENCE-AUDIT.md) содержит методику и финальное покрытие 10 FHD-снимков; простая функциональность страниц не использована как замена визуальной проверки. Прежние 361/368/371 checkpoint и их pending-фразы — история в DOCUMENT-STATUS-HISTORY.md, а не текущая готовность.

Пользователь явно разрешил кампанию/сохранения/экономику/полный UI параллельно незакрытым ручным G3 gates. Это scheduling exception, а не факт слухового утверждения, понимания затора или прохождения полной native Chrome/Edge-матрицы. Формальная ВМ 4 ГБ остаётся accepted deferral DEC-024/G5. Новых игровых систем/REQ/DEC/балансных чисел этим разрешением не добавлено; шесть смен/шесть рецептов и 88 REQ / 44 DEC сохраняются.

G3 достиг 243 локальных PASS и полного публичного 240 с прогона; это регрессионная база, не доказательство кампанийных commit/save/recovery. Live kernel середины смены сохранять не требуется: GDD §12.5 задаёт reload к post-upgrade checkpoint. Persistent Continue G4 должен заменить временный memory-only flow G3, не оставить противоречивое предупреждение об отсутствии save.

## 2. Обязательные группы

| Группа | REQ/AC / источник | Что требуется сверх G3 |
|---|---|---|
| Кампания/контент | SCOPE/PROGRESS/DEMAND/GOAL/STARS, GDD §9 | Все 6 переходов/открытия, различные условия, terminal 6, реальное исполнение целей |
| Межсменный commit | ECON/RECOVERY/ADVANCE | Выбор1/skip, reserve 1 vs warning 4, price/effect/checkpoint/progression/replay одной транзакцией |
| Retry/replay | RETRY/PLAN/REPLAY-COMPLETED | Исходный checkpoint, editable plan/unpaid cart, result replacement, отсутствие произвольной истории |
| Persistence/recovery | DATA/SAVE-RECOVERY, GDD §12.5 | Versioned DTO, primary/backup/миграции/отказ записи, явное восстановление/no-save, Web reload |
| Full UI/tutorial | UI/INPUT/UI-NAV/LOAD, GDD §9–10 | Кампания/upgrade/recovery/final, action-based tutorial, независимые причины паузы и scopes |
| Зоны | NAV/TASK/STOCK/START | Отдельный полноценный isolated fixture с локальными запасами/цепочками/выдачами |

## 3. Реальные неоднозначности и опасные усечения

| ID аудита | Наблюдение | Рекомендация / статус |
|---|---|---|
| G4-SPEC-001 | Reload подготовки после оплаченной закупки | Разрешено прямым ответом пользователя DEC-029: post-upgrade бюджет/запасы до закупки + сохранённые меню/команда/расстановка/корзина, paid=false, покупка подтверждается заново; новый REQ не добавлен |
| G4-SPEC-002 | Смены 2/6 имеют наплывы, 3 — горячий bias, 4 — закрытое место, 5 — meat cap | Root одобрил campaign-technical-v1 для реализации, seed = номер смены; counts/goals/recipes сохранены. Проходимость/баланс ещё должны быть доказаны probe/play |
| G4-SPEC-003 | В сохранении отрицательный money может быть валидным результатом провала | Проверять phase-specific invariants; ResultMoney −1 не автоматическая corruption, checkpoint отдельный тип |
| G4-SPEC-004 | BestResults можно ошибочно использовать как основание текущего прохождения/выручки после replay | Статистика отдельно; активный результат/экономика/открытия замещаются по исходному checkpoint, не R1+R2 |
| G4-SPEC-005 | Draft next preparation можно ошибочно использовать как план replay предыдущей смены | Разделить original completed-attempt setup и preview next setup; replay восстанавливает контекст повторяемой смены |
| G4-SPEC-006 | Успех storage вызова ещё не означает завершённую durable запись Web | Async repository сообщает фактический результат; codec/domain чистые, fault injection + настоящий browser reload |
| G4-SPEC-007 | Ошибка записи после частичного бизнес-commit создаёт деньги/upgrade без checkpoint | Candidate transaction и save revision/generation; подтверждённый no-save явно допускает volatile commit, а не скрытый partial success |
| G4-SPEC-008 | Tutorial закрывает чужую паузу либо обещает приоритет через блокирующий Settings | Caller-owned tutorial pause, закрытие снимает только её; active pause остаётся без модалки |
| G4-SPEC-009 | Новая blocked cell пересекает сохранённый layout | Не молча переносить станцию; draft сохраняется, предупреждение/Start guard требуют исправления |
| G4-SPEC-010 | Meat cap превращается в ограничение carryover или обходится перезаказом | Cap для приобретаемого количества подготовки, не всего stock; receipt edit removes only purchased units |

Ни один пункт не требует повторно спрашивать уже утверждённый Unity/VContainer/UI Toolkit/Input System/Cinemachine или post-upgrade retry. Точный публичный API согласует архитектор; source rename ради совпадения с предположительным enum не требуется.

Независимый review DTO выявил два конкретных пропуска: отсутствие отдельного observational BestResults и агрегата DeliveredElapsedTicks для среднего/третьей звезды после reload. Архитектор добавил оба поля и defensive copy; CompletedResults хранит подтверждённый префикс, CurrentResult снимается с business progression при retry, BestResults не даёт денег/открытий. Контроллер/валидация теперь прошли перечисленные локальные проверки; Web storage и итоговая приёмка требуют отдельных доказательств.

## 4. Доказательства и приёмка

Изначально QA согласовал семьи G4_CAMPAIGN / ADVANCE / RETRY / SAVE / UI / ZONES. Минимальные риски: шесть реальных смен и unlocks; −1 / 0 / +1; upgrade/skip при 74/73; failed commit unchanged; replay R2 без R1; paidreceipt refund/carryover; valid/corrupt primary и backup, interrupted write, version migration/unsupported version, storage denied до/после согласия no-save; late callback после NewGame/reload; реальный isolated kitchen; attached Toolkit UI и native binding/lifetime; Web reload/recovery/publication. Полный перечень test IDs и PASS/FAIL ведёт `REPORT.md` после реализации.

Нельзя сделать G4 зелёным скрытой выдачей денег/снижением goal/добавлением auto-success. Технические облегчённые fixtures маркируются, исходный авторский сценарий проверяется отдельно. Если прогрессия/темп/баланс не проходят, требуется отдельная согласованная итерация, не редактирование baseline под тест.

Техническая область G4 теперь подтверждена 373 автотестами, six-shift browser/headless сравнением, точным final8 replay/performance и реальной quota-recovery проверкой. Пользовательское слуховое утверждение, понимание затора, полная native Chrome/Edge-матрица и ВМ остаются открыты.

Техническая детализация обучения: `PauseReason.Tutorial = 8`, отдельный владелец UI-подсказки. Открытие добавляет Tutorial, закрытие снимает только Tutorial; Manual/Settings/Focus остаются. Это реализация уже требуемой остановки времени подсказкой, не новая механика. BestResults — статистика без повторной награды/открытий. Async Read/Write и JSON envelope1 с SHA/canonical payload прошли перечисленные локальные/reload/fault проверки; отдельный Aux3 native quota-recovery и публичный DEC-029 reload подтверждены. Это не подмена полной платформенной матрицы одним профилем.

DEC-029 зафиксирован как 44-е решение по прямому ответу пользователя; ранее объявленное working assumption теперь confirmed. Трассировка остаётся в существующих RETRY/PLAN/DATA и их AC; пограничные reload/paidreceipt проверки обязательны, но их PASS не выводится из принятого решения.

### Финальная техническая проверка G4 · опубликованный Web8

Автотесты: 294 EditMode (18,0935214 с) + 79 PlayMode delivery-2 (12,9077436 с) = 373 PASS, 0 failed/skipped; 243 прежних + 130 G4. UI011 проверяет generic menu caption; UI010 включает rich Results с PreviousAttempt на 15 layouts. Честно обнаруженные overflow на scale 1.05 и hidden Tutorial-pause исправлены и проверены без ослабления тестов. Исходные recipe/time/economy/count/goal таблицы не изменены.

Шесть реально отрендеренных Web6-смен: Delivered 10/9/15/15/18/20, остатки 279/220/243/296/340/481, все цели выполнены. [Независимое browser/headless сравнение](browser-campaign-headless-comparison.json) и [browser evidence audit](browser-evidence-independent.json) подтверждают конкретную стратегию; полные 240 с FHD-прогоны имеют 240/240 секундных bins ≥ 30 FPS. Targeted native keyboard Web6/selection и production isolated 20×8 scene с двумя локальными цепочками подтверждены отдельно, без замены всей browser matrix.

Точный опубликованный Web8: GUID `9d593f82a0df468d854aad76edee4245`, 127 823 357 байт, 42,2533453 с сборки, 0 warnings/errors, normal fault-harness=false. [Публичный HTTP/SHA/MIME](public-delivery.json) — 11/11 PASS, GitHub Pages `1a9bfd747abb5319156eb28217e80b8c137d1403`, [игра](https://bewreks.github.io/rush-hour-kitchen/). [Final8 replay proof](final8-replay-proof.json), [независимая сверка](final8-replay-independent.json), [результат](final8-replay-results.jpg): attempt 8, шестая смена 20/14, 481 → checkpoint 340 → purchase 123 / paid 217 → result 481. Выручка не накапливается; прежний план/улучшения сохранены.

[Final8 performance audit](final8-performance-audit.json) и [QA validation](final8-performance-qa-validation.json): 57 196 кадров за 240,012 с, среднее 238,304751 FPS Unity render-loop, 240/240 bins ≥ 30 FPS, 1920×1080/uninterrupted. Это текущий мощный хост/engine-loop, не hardware display-present, не вся память браузера/ОС/GPU и не формальная ВМ 4 ГБ. Прежние журналы Web1/Web6/Web7 — история других build, не подмена точного опубликованного sample.

[Partial Tutorial browser proof](partial-tutorial-browser-proof.json): hints dismiss 0/3 без Skip, реальная первая смена 7/6/3 Lost/205, затем skip-upgrade/ConfirmAdvance, закупка 113 → paid 92, Start2 timer 240 → 217 → 210 / 1 выдача / 106 денег, ManualPause без modal. Это проверяет реальный переход с незавершённым tutorial и отсутствие скрытой паузы; не новый шестисменный прогон на этом origin. [Aux3 quota evidence](local-quota-console.json) подтверждает настоящий native QuotaError с Cancel/Retry/явным no-save consent/reload на отдельном localhost профиле.

Независимо просмотрены все десять actual8 FHD screenshots `final-ui-home/settings/menu/shopping/kitchen/service/results/campaign/upgrades/tutorial.jpg`: paper/art/icon/button hierarchy, обязательные данные/действия/модалки находятся в кадре. Generic menu footer исправлен; Results с PreviousAttempt помещается в панели; все четыре upgrade atlas regions чистые и пропорциональные. Это проверка конкретных 1920×1080 снимков; 135 автоматических layout/pressure cases расширяют техническое покрытие, но не заменяют пользовательское художественное утверждение/полную платформенную матрицу. [UI-reference audit](UI-REFERENCE-AUDIT.md).

Открытые gates: слуховое утверждение пользователя, объяснение затора/самостоятельный улучшенный повтор, полная native Chrome/Edge/held-focus матрица, формальная ВМ 4 ГБ/G5 и измерение содержательности человеком. Прямое разрешение технического G4 не отменяет их. Ни полного отсутствия неизвестных багов, ни окончательной пользовательской приёмки всей игры не заявлено. Последний public UI smoke точного Web8 PASS; фактическая область описана ниже, новых features/правил не добавлено.

Промежуточные документальные статусы/ожидания до Web8 сохранены в [DOCUMENT-STATUS-HISTORY](DOCUMENT-STATUS-HISTORY.md); нормативные правила/ID/численные таблицы остаются в текущих GDD/ТЗ.


Публичная UI-проверка точного Web8 — [public-browser-smoke.json](public-browser-smoke.json), PASS: HTTPS Home → NewCampaign → Menu → Forecast 67 / Pay 220 → 153 → Kitchen (все 6 поваров/grid/inspector) → Tutorial и Settings open/close. Reload оплаченной подготовки вернул Home 220; Continue → Menu → Shopping восстановил unpaid cart 67, stock 0 и сохранённые количества 1/3/0/6/3/10 по порядку строк отчёта. Это фактическая DEC-029 проверка, без второго списания. Хэшированные loader/framework на реальном URL проверены; warnings/errors пусты для этого конкретного smoke. Свидетельства: `public-ui-home/menu/shopping/kitchen/settings.jpg`, `public-preparation-reloaded.jpg`. Это не полная Chrome/Edge/focus/held matrix и не слуховое утверждение пользователя.

## Коррекция композиции HTML → UI Toolkit · GDD 0.30 / ТЗ 0.10

**Текущая native-проверка коррекции UI: 381/381 PASS**, 300 EditMode + 81 PlayMode, 0 failed/skipped. Свежие XML независимо прочитаны; прежние 373 проверки сохранены, добавлены регрессии ввода, композиции, рендера и переносимых шрифтов. Встроены Carlito Regular/Bold SDF и NotoSansSymbols2 fallback без зависимости от шрифтов ОС. Сохранены 32 неизменяемых controlled-capture изображения (16 состояний × 2 размера) в `outputs/UI-FIDELITY-QA/final/runtime-portable`; это production UI/сцена на контролируемых DTO, а не заново сыгранная кампания. Исходник `0367cb042150c6f002130078faaaa4a95f02bc1b`. Фактический статус новой Web-сборки, glyph/browser smoke, публикации, PDF и доставки проверяется по [FINAL-VERIFICATION](../UI-FIDELITY-QA/FINAL-VERIFICATION.json); native PASS не подменяет Web или отправку отчёта. Пользовательские audio/comprehension gates, полная native Chrome/Edge-матрица и формальная ВМ 4 ГБ/G5 остаются открыты.

Пользователь прямо потребовал точного переноса утверждённого HTML в Unity и полного сравнительного отчёта. Исправлена реализация существующих UI-требований: общая оболочка и отдельные композиции Home/Menu/Shopping/Kitchen/Service/Results/Upgrades/Campaign, Settings/Tutorial и активной паузы. Runtime остаётся UI Toolkit в RHK.UI. HTML не изменён; экономика, сохранения, управление, REQ/AC/DEC и балансовые таблицы не менялись.

**Историческая проверка до коррекции переносимых SDF-шрифтов.** Фактические XML независимо прочитаны: `work/ui-fidelity/verified-editmode.xml` — **299/299 PASS**, `verified-playmode.xml` — **81/81 PASS**, итого **380/380**, 0 failed/skipped. Повторно проверены все прежние тесты; UI010 сохраняет containment без прокрутки на 135 layout-сценариях, UI013 добавляет 8 проверок пропорций. Округление ширин сетки сохраняет ограниченный пиксельный бюджет; проверки не ослаблены. Эта строка относится к историческому набору 380 до переносимых SDF-шрифтов; актуальная native-проверка и capture-серия указаны выше.

Область сравнения: HTML browser 1280×764/1920×1124 с исключением только служебных 44 px → native 1280×720/1920×1080. Парных состояний 11; ещё пять технических окон проверяются отдельно. [Полный отчёт](../UI-FIDELITY-QA/README.md), [данные сравнения](../UI-FIDELITY-QA/SCREEN-COMPARISON.json), [PDF](../UI-FIDELITY-QA/Rush-Hour-Kitchen-UI-Report.pdf). Статус финальной доставки исправленного UI фиксирует FINAL-VERIFICATION; старые HTTP/FPS Web8 относятся только к старому build.

**Ограничения точности:** лицензированный Carlito заменяет системные Trebuchet/Segoe без копирования шрифтов с неподтверждёнными правами; формы букв/метрики отличаются. Градиенты/тени и rasterization Toolkit могут отличаться от CSS. Реальные MVP-данные/команды не подменяются статическими числами HTML. На 720 px reference имеет собственный overflow (Menu +50, Shift +6, Results +23, Upgrades +101 px); native компактно сохраняет обязательные данные без прокрутки. Поэтому pixel-perfect тождество и пользовательское художественное утверждение не заявляются.

Старый G4 Web8 / 373 теста и десять просмотренных FHD-снимков остаются **исторической технической проверкой**, а не доказательством точного совпадения композиции исправленного UI. Текущий перенос проверяется новыми парами/геометриями, а не только палитрой и общими картинками. Отдельная диагностика 3D-рендера описана в [render-audit](render-audit/): согласованная коррекция геометрического перекрытия выдачи не меняет front/socket/bounds или игровые размеры.

Открытые gates сохранены: слуховое утверждение пользователя, пользовательское объяснение затора и улучшенный повтор, полная нативная Chrome/Edge/held-focus матрица, формальная ВМ 4 ГБ/G5 и измерение содержательности человеком. Автотесты, исправление UI и старая Web-доставка не закрывают их. Не заявляется отсутствие неизвестных багов.
