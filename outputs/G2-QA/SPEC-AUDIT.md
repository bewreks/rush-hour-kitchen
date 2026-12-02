# Независимый аудит спецификации G2

**Статус: независимый аудит требований, фактического API и результатов G2-kernel.** Независимо прочитаны финальные XML148/148 EditMode+30/30 PlayMode и headless acceptance probe PASS. Область — чистый kernel, не G3/G4 или полная игра. Основа на старте — ТЗ 0.6/GDD0.26 и актуальные прямые указания пользователя. Runtime и тесты этим аудитом не изменяются. Контракт: [G2-SIMULATION-CONTRACT](../../docs/G2-SIMULATION-CONTRACT.md). Владелец итогов запуска — [QA REPORT](REPORT.md).

## Обязательный объём

G2 закрывается односменной детерминированной чистой C#-симуляцией, без игрового UI/сцены: размещение, рабочие стороны, A* и движение, навыки и диспетчер, локальные сырьё/продукты/буферы, заявки/терпение/операции/выдача, денежный отчёт и повтор исходного снимка. Нельзя заменить это одним таймером/fixture с готовым результатом.

Каталог должен сохранить все 6 рецептов,4 улучшения и 6 сценарных записей исходной базы. Полная playable кампания/волны/обучение/UI-связка/реальный save recovery остаются последующими интеграционными этапами. Уже относящиеся к попытке чистые guards оплаты/улучшения/retry не объявляются проверенными только потому, что существуют заглушки.

G2 напрямую разрешён пользователем. Открытые проверки G1 полного Chrome/Edge/жестов/cold performance, ВМ и аудио не превращаются в PASS из-за начала G2. Ноль неизвестных багов не обещается.

## Численная база: независимая сверка

- 100 мс/tick; shift2400 ticks; newarrivals<2100; patience650; visualthresholds<200/<100; warninglast300 ticks.
- Movement2 cells/s, training×23/20; сырьё pickup и delivery по 10 ticks одинаково всем. Universalwork×6/5, профильный upgrade×4/5, один ceil после всехмодификаторов.
- WIPpickup0 extra только после physicalarrival: фактический выбор пользователя DEC-027, не рекомендация по умолчанию.
- Budget220; salary36+overhead14; Lostacceptedfine2; missednewdemandfine0. Цены 6 ингредиентов 3/2/2/5/4/4; рецепты/операции/цены перенесены в контракт буквально.
- Меню 3 блюда, команда 2 из 6;6 смен со спросом 10/14/16/17/18/20 ицелями 6/9/10/11/12/14. Любая цельтребует balance≥0; nextreadiness отдельно.
- Gridv6:0.5 м,10×8; fridge/prep/stove2×2,assembly3×2; hatch не блокирует внутренний ряд пола. Footprintorigin целый, orientation0..3, access однаклетка.

Подробные таблицы и арифметические примеры — контракт§2/4. Это единственная текущая проверенная база, не новые балансные параметры G2.

## Коллизии и технические решения

| ID | Найденное место/риск | Решение/граница |
|---|---|---|
| G2-SPEC-001 | WIPpickup не имел отдельной длительности в прежнем тексте | Пользователь фактически выбрал 0 extra после arrival; отражено в DEC-027/AC-TASK-002 и проверять отсутствие teleport/doubleclaim. Вопрос повторно не задаётся |
| G2-SPEC-002 | Старый GDD§10 предлагает выбор любой открытой смены/отдельный replay, тогда как DEC019/021 требуют replacement только justcompleted до ConfirmAdvance | Приоритет актуального ТЗ. Старая строка синхронизирована в GDD0.27 по разрешению root; история rollback и второй доход не добавлены |
| G2-SPEC-003 | Времена волн, веса спроса, jitter и blockedcell четвёртой карты не заданы числами | Не blocker чистого G2: explicit seeded schedule-fixtures. HTML demand82/90/65... — только демонстрационные величины референса, не утверждённые веса игрового каталога. Финальные contentprofiles уточняются в G4 |
| G2-SPEC-004 | Размер/радиус повара для геометрического mesh-fit не задан | Техническая G2-модель: целая свободная клетка 0.5 м,4 соседа, A*. Chef-chef collisions отключены явно в GDD. Логическая проходность не засчитывается как Unitymeshfit/физический radius PASS |
| G2-SPEC-005 | «Выбрать цех по нагрузке» без формулы score | Не утверждать новые веса. Выбор только среди реально выполнимых локальных цепочек с полным stock, затем детерминированный технический tie/score. Нехватка в A не должна отклонять заказ, выполнимый в B |
| G2-SPEC-006 | Busy chef/station можно ошибочно принять за невыполнимость admission | Admission проверяет существование цепочки иполный stock; ресурс free нужен при dispatch. Иначе пропадёт очередьпринятых заказов |
| G2-SPEC-007 | Перечень тика можно прочитать как stopdispatch на 2100 | На 2100 заканчиваются только новые заявки. Dispatch/готовка/доставка продолжаются до 2400. На 2400 deliveryfirst, остальное Lost, новых задач нет |
| G2-SPEC-008 | Длительность движения округляется по каждой клетке | Остаток сохраняется черезрёбра. Oracle5 клеток:25 ticks base,22 ticks training. Независимый ceil каждого ребра ошибочно даст 25 |
| G2-SPEC-009 | Навык cold/hot может стать физическим ZoneId | Разные оси: skillmask независим отцеха. Универсал не пересекает стену; cold+hot из разных изолированных половин не создают общийбургер без локальной цепочки |
| G2-SPEC-010 | Rawpickup/deadline и delivery/deadline имеют разный исход | Delivery на D успех; rawpickup на D после cancel не consumed. Нельзя обобщить «любоеcompletionfirst» из DEC010 |
| G2-SPEC-011 | Отмена текущей операции освобождает станцию сразу или stale callback освобождает новую | Обычная timeout работа дорабатывается, ownTaskId освобождает ресурс, outputdiscarded. Закрытие/Dispose очищает старую попытку без поздних денежных событий |
| G2-SPEC-012 | Двойной денежный расход: purchase и consumed; shallowcopy checkpoint/plan | Receipt оплачен одинраз, consumed толькоотчёт. Snapshot не разделяет изменяемые коллекции спопыткой; Retry возвращает B−U, WIP/busy/oldTaskId очищены, план редактируется отдельно |

Ни одна из этих строк не переоткрывает подтверждённые пользовательские решения. API/enum остаётся ответственностью архитектора. Draft1 прочитан и сопоставлен с источниками; API заморожен, фактические результаты получены:148 EditMode+30 PlayMode PASS и headless probe PASS.

## Проверки инвариантов C#

| REQ/AC | Независимый результат/конфликт |
|---|---|
| PLACE001..004 | Касание/поворот/опорныйугол/access одна и та же клетка, запрещённая крайняя клетка не подменяется соседней |
| NAV001..003, MOVE001 | A*reachability/cost против BFSoracle; закрытыйкарман/диагональнаящель/Zoneboundary; longpathboost25→22 |
| STAFF001/002,TIME001 | Все 6skills; allmodifiers до ceil; pickup/delivery одинаковы; worker наоперации целиком |
| STOCK001,CONSUME001,EVENTORDER001 | Последний bundle двумзаявкам; нехватка одного компонента не оставляет частичных резервов; pickupD−1/D/D+1 |
| TASK001/002 | Один chef/product/stationowner; WIP physical arrival+atomicclaim0; unlimitedbuffer с 2 продуктами; orphanedWIP нет |
| DEADLINE001,TIME001 | DeliveryD−1/D/D+1; ровно 2400; noearlyclose/duplicatefine/newtask на close |
| PRIORITY001,MENUCLOSE001 | Единственный priority, doubletoggle, следующий dispatch после currentwork; closednewdemand≠Lostaccepted |
| ECON001/002,SHOP001,REPORT001/002 | Receiptdoubleconfirm, overflow/negativequantity, R−P−50−F; отказбез мутаций; missed отдельно |
| RETRY001,PLAN001,CARTEDIT001 | Snapshot deep copy, B−U, refundonlycurrentreceipt, oldWIP/tasks не оживают |
| START001 | Actualrawдля1порцииselected3/shared/zones; Startнеплатит/нерезервирует; carryoverбезreceipt; отказбезмутаций |
| STARS001 | Первая — Closed&&GoalReached, дведругие независимы; zeroDeliveredнебонус |
| RECOVERY001,GOAL001,ADVANCE001 | G2: чистая арифметика 74/73 при U60/missing14, общий stock без doublecount, balance−1/0/+1. Полный ConfirmAdvance/skipflow — G4 |
| REPLAYCOMPLETED001 | Полный campaign replay относится к G4; контракт R2 заменяет R1 до ConfirmAdvance сохраняется, но G2 currentRetry не является проверкой этого flow |
| QA/RNG | Одинаковые initialstate/seed/commands/data→одинаковый eventlog/snapshot при перестановке inputcollection/FPS; UI/audioRNG не потребляет gameRNG |

Граничные fixtures вправе явно менять терпение/карты/длительности ради независимого oracle. Отдельный golden-catalogtest обязан сохранять утверждённую базу; изменённая fixture не доказывает базовый баланс.

## API и фактический статус

Прочитан draft1 `work/g2/ARCHITECTURE-CONTRACT.md`; entrypoints/состояния/ownership добавлены в контракт§7, без переименования кода. Фактические DTO/entrypoints прочитаны в Application.Contracts/ShiftContracts.cs, ShiftReport.cs, Application/ShiftSimulation.cs, FixedStepRunner.cs и ShiftReplay.cs; конкретные методы тестов и финальные XML связаны в QA REPORT. G2-kernel подтверждён в этой области, без заявления полной игры. Отчёт запусков ведёт QA. По прямому разрешению root каноника обновлена до GDD0.27/ТЗ 0.7: прежние 87REQ/41DEC сохранены, добавлены DEC027/028 и отдельные REQ/AC-START-001. Итого 88REQ/AC и 43DEC. Балансные таблицы прежние.


## Уточнение Start, выявленное проверкой draft API

G2-SPEC-013: draft API предлагал hardguard1 порция каждого блюда на Start, тогда как прежний явный guard1 порция относился к денежному резерву upgrade/ConfirmAdvance. Усиление не было принято молча: root задал один вопрос, пользователь фактически выбрал «Да, требовать минимум по одной порции каждого блюда (рекомендую)». Теперь DEC-028 и REQ/AC-START-001 закрепляют отдельный actual-stock guard. Он не списывает/не резервирует три набора, не требует новой покупки при достаточном carryover и учитывает совместное распределение по локальным цехам.

Draft public API сопоставлен: one-shift facade, typed sequence/idempotency/stalecontext, immutable snapshots, A*, rawstock→fridgebuffer→qualifiedwork→stationbuffer→delivery, fixedpoint route remainder и post-upgrade Retry соответствуют исходному смыслу. Строка draft о WIP-duration pending устарела после окончательного DEC-027: default0 extra уже подтверждён, архитектор уведомлён. Нового интервью по решённым пунктам нет.


G2-SPEC-014: GDD§9 сокращал первую звезду до«минимальнаяцель», что могло дать OrdersOnly-star при отрицательном остатке. Root подтвердил приведение к существующим REQ-GOAL-001/AC-STARS-001: firststar — смена завершена и пройдена (ordersgoal+Money≥0). Две другие метрики независимы, при 0Delivered нет mean0bonus. Формулировка GDD синхронизирована без новых чисел/DEC.


G2-SPEC-015: одного Snapshot.IdleReason/eventlog недостаточно для исторических чисел GDD§3/7. Чистые order/station counters/report входят в G2, UI-диаграммы остаются будущему слою. Требуется явное непересекающееся primary-cause accounting или interval union; operationT→T+N должна дать ровноNworkticks, пауза ничего не добавляет. Это не новый баланс, а проверяемое выполнение уже принятого отчёта. Root/архитектор/QA уведомлены; контракт§5.1 содержит минимальный набор.


## Проверка сохранности относительно86216aa

Статически проверены исходники канонических документов через git show86216aa. Прежние87REQ и41DEC сохранены: добавлен только REQ-START-001 (итого88REQ/AC/строк матрицы), DEC-027/028 (итого43DEC). Каждый REQ имеет ровно одну соответствующую строку AC→план проверки. Все27 прежних строк GDD с цифрами сохранены буквально; цены, длительности рецептов, размеры, цели и таблица кампании не перенастроены.

Копии docs/outputs для GDD и ТЗ идентичны; локальные ссылки проверены в обоих каталогах, включая технический G2-контракт. Уточнения WIP0 и actual Start stock — прямые пользовательские ответы, не незаметные assumptions; firststar приведена к уже существующему GoalReached по разрешению root, без новых чисел/DEC. Это проверка документа, не PASS симуляции.


## Финальная сверка реализации и выполнения

Runtime заморожен. [G2-SIMULATION-CONTRACT](../../docs/G2-SIMULATION-CONTRACT.md) теперь описывает фактический API, а не только draft. Проверены публичные ShiftSimulation/ShiftSetup/ShiftCommand/ShiftSnapshot/ShiftReport, FixedStepRunner и ShiftReplay. Дополнения snapshots включают Menu/ClosedRecipes/CrewAssignments/Upgrades/Seed/OrderDelays/StationUsage/personTicks. Priority — OrderId; raw and work handoff физические, WIP0 сохраняет fixed-point остаток через source milestone одной задачи.

Historical report реализован: один активный order interval — одна причина WaitingStation/WaitingChef/Transport/Working; при одновременной занятости station/chef классифицируется station один раз. ReservationTicks и WorkTicks станции различаются. Одноимённая ZoneId не доказывает связность: недостижимая свободная станция фильтруется перед классификацией ожидания. G2_IDLE_001 и G2_REPORT_003 закрывают найденный независимо G2-QA-007; тесты не ослаблялись.

Финальные XML независимо прочитаны: EditMode148/148 PASS(20:04:59Z), PlayMode30/30 PASS(19:57:52Z), failures/skips0. Это106новых G2+72прежних условия, всего178. Конкретные методы/исправления — [REPORT](REPORT.md). Ожидаемые SDK InvalidKey diagnostics отрицательного теста не выдаются за отсутствие любых сообщений в логах.

[Headless acceptance](headless-acceptance.json) PASS: fixture one-burger-procurement-replay-v1 с goal1 и2400тиками, delivery370, money172, revenue24, procurement22, fixed50, fines0, consumedCost10. Order transport180+working190=370; canonical replay и elapsed partitions совпали. State SHA-256 `ae3f00e5e6d30390546b12ab72a8fbc6fadb1798d565a02cb8a10865831cca9c`. Goal1 иодин гость — явно техническая fixture, не замена baselineпервойсмены или доказательство6смен. Stopwatch — только headless Step-loop, не FPS.

G1 fullChrome/Edge/native-gesture/cold-performance carryovers, настоящая G3-сцена/ходьба/UI/аудио, G4-кампания/сохранения и ВМ/performance не становятся PASS от этих тестов. Подтверждена проверенная чистая область G2, отсутствие неизвестных багов не обещается. Цены, времена рецептов, таблицы и пользовательские решения не менялись ради PASS.
