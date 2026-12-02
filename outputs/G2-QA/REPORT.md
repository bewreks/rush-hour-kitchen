# G2 · Независимый QA

**Итог: 178/178 проверок PASS, без пропусков. Из них 106 новых G2 и прежние 72. G2-QA-007 исправлен и подтверждён отдельной регрессией.**

Проверен чистый односменный сценарий, а не весь MVP. Основание: ТЗ 0.7, GDD 0.27, docs/G2-SIMULATION-CONTRACT.md. Численная база — gdd-0.14-v1. DEC-027 задаёт WIP pickup без дополнительного таймера после физического прибытия; DEC-028 требует фактический запас на одну порцию каждого из трёх выбранных блюд при старте. Исходные цены/времена баланса не менялись.

## Фактические результаты

QA независимо прочитал результаты, Unity запускал root последовательно:

| Доказательство | Результат |
|---|---|
| editmode-results.xml, финальный запуск 20:04:59Z | **148/148 Passed**, 0 failed/skipped; 8,0209938 с. Новых RHK.Tests.G2 — 106, прежних EditMode — 42 |
| playmode-results.xml | **30/30 Passed**, 0 failed/skipped; 5,812903 с. Сохранены прежние UI/Content/Scope проверки |
| G2_IDLE_001 | PASS — холодный повар с подходящим навыком, но без пути к физическому буферу другого компонента, получает Unreachable, не StationBusy |
| G2_REPORT_003 | PASS — добавление свободной недостижимой станции того же ZoneId не переклассифицирует ожидание занятой достижимой станции |
| headless-acceptance.json, повтор после исправления G2-QA-007 | PASS — аналитический сценарий, replay и настоящий elapsed accumulator совпали; семантический SHA256 не изменился |

PlayMode log не называется пустым: work/unity-g2-playmode.log:482 содержит ожидаемый InvalidKeyException для qa/intentionally-missing-address. Это существующая негативная проверка Addressables CONTENT_PROVIDER_006 с точным LogAssert.Expect, а не неожиданная ошибка; итог30/30 PASS. Глобального подавления логов нет.

Тесты расположены в game/Assets/Tests/G2, отдельная Editor-only сборка RHK.Tests.G2 с noEngineReferences=true. Прежние 72 условия не удалены и не ослаблены. Новая геометрия, правила, экономика и координация проверены без загрузки игровой сцены или UI.

## Трассировка REQ → AC → выполненные тесты

| Требования и критерии | Фактические методы / файлы |
|---|---|
| PLACE-001/002/004, логическая часть HATCH-001 | GeometryAndTimingTests.G2_PLACE_001..006/008/009; NavigationTests.G2_PLACE_007: четыре поворота, целые основания/подходы, lower-index tie, касания, обе стороны access collision, 20 000 обратимых перемещений, hatch вне пола |
| PLACE-003 | Общий pure PlacementRules проверен; новая связь Unity мышь/клавиатура/цвет остаётся G3, не засчитана по headless тесту |
| NAV-001..003, TASK-002 | NavigationTests.G2_NAV_001..007; TransportAndZonesTests.G2_NAV_008/G2_ZONES_001/G2_TRANSPORT_001..002: A* против независимого BFS, карман/диагональная щель/корпуса, ZoneId≠связность, физические источники и две локальные выдачи |
| MOVE-001, TIME-001, STAFF-002 | G2_TIME_001..003, G2_MOVE_001..003, G2_TRANSPORT_001: рациональное округление один раз, 20 клеток за100/87 тиков; единая двухколенная transport-задача сохраняет остаток и проходит за9, не10 тиков |
| STAFF-001, TASK-001, INV-003/004 | StockAndEconomyTests.G2_STAFF_001/G2_TASK_001; G2_TASK_002; G2_ORDER_001; G2_IDLE_001: фиксированные навыки, атомарные claims, stale owner, unlimited buffer, один продукт/повар/ресурс на задачу, приоритет только следующей работы |
| STOCK-001, CONSUME-001 | G2_STOCK_001..005; G2_EVENT_002: последний полный набор, отсутствие partial reserve, локальные запасы, переход reserve→consumed только на завершении pickup; отмена до/на/после границы |
| EVENT-ORDER-001, DEADLINE-001, INV-005 | EventTimingTests.G2_EVENT_001..006: доставка до/на/после дедлайна и закрытия; обычная отмена дорабатывает собственную операцию; терминальный исход/деньги однократны; на закрытии нового dispatch нет |
| MENU-001, SHOP-001, ECON-001, CART-EDIT-001, START-001 | CommandAndRetryTests.G2_COMMAND_001..008/G2_START_001; StockAndEconomyTests.G2_ECON_003..005: фазы/ID/диапазоны, locked content, duplicate/conflict/stale, receipt/refund, отсутствие частичной оплаты, actual-stock guard без paid flag и без предрезервирования меню |
| RECOVERY-001, финансовая арифметика ECON-002 | G2_ECON_001/002: общий набор22, недостающее14, баланс74/73 после улучшения60; прогноз четырёх порций — warning. Полный межсменный commit/выбор одного улучшения — G4 |
| RETRY-001, PLAN-001, INV-010 | G2_RETRY_001/G2_LIFETIME_001: post-upgrade/pre-purchase checkpoint, сохранённый план, unpaid cart, без накопления payout; deep immutable snapshots и старая попытка не меняет новую |
| SETTINGS-001, FOCUS-001, INV-008 | PausePriorityAndDemandTests.G2_PAUSE_001..003: пауза всех часов, допустимый priority, sticky Focus, запрещённый Resume при Settings, отсутствие catch-up |
| PRIORITY-001, MENU-CLOSE-001, DEMAND-001, REPORT-002 | G2_ORDER_001..003; G2_DEMAND_001/002: максимум один приоритет, непрерываемая работа, закрытие не перераспределяет спрос, missed≠Lost, AtTick0 и строгий cutoff2100 |
| GOAL-001, STARS-001 | G2_GOAL_001: деньги−1/0/+1; первая звезда требует пройденную смену, остальные независимы; G2_ORDER_003: ноль выданных не даёт mean-time бонус |
| REPORT-001/002 | HistoricalReportTests.G2_REPORT_001..003: реальные непересекающиеся интервалы причин, reservation≠operating, consumed cost отдельно от cash; pause не добавляет интервалы; удалённая станция не искажает cause |
| SIM-001, INV-009/012 | G2_DATA_001/G2_STAFF_001; ReplayAndRunnerTests.G2_REPLAY_001..003/G2_FRAME_001..002: точные каталоги, stable permutations, seed/trace replay, чужой RNG/просмотр/задержки не меняют результат, настоящий integer elapsed accumulator |
| ARCH-002/003, QA-001..004 | Прежние AT_ARCH и новый G2 noEngine прогон: compiled references без Unity/VContainer/UI/Addressables, отсутствие циклов. Declared domain implementation dependencies просмотрены отдельно: межмодульные рёбра идут через Contracts, координация — Application |

Реальный mesh radius/масштаб/рендер, UI цвет/стрелка и реальная кадровая интеграция не становятся PASS от логической модели одной клетки 0,5 м. Chef-chef collisions по дизайну отключены; рабочие ресурсы эксклюзивны.

## Независимые численные оракулы

- Work: 70×4/5×6/5 →68 тиков, одно округление вверх; отдельно exact/below/above и overflow.
- Movement: 20 клеток →100 базовых или87 обученных тиков. Две one-cell legs одной задачи →9 обученных тиков с сохранением остатка.
- Salad на baseline карте, arrival1: pickup1..11, prep31..101, assembly126..156, serving201..211. Полная попытка без закупки: 220+14−50=184.
- Burger на той же карте, arrival0: delivery370; movement180 +work190 =370, queue0. Station reservation/work: fridge10/10, prep50/30, stove150/100, assembly105/40, hatch55/10.
- Второй salad, arrival2: life449 =74 station wait +110 chef wait +145 transport +120 work. Одновременные причины не дают двойной счёт. Недостижимая свободная Prep не меняет эти числа.
- Technical seeded schedule v1, seed1/count3: 1:348:burger, 2:1038:salad, 3:2032:salad. Это версия технического генератора, не утверждённые волны всех шести смен.

Ожидания заданы по геометрии/арифметике/контракту, не вычисляются вызовом проверяемой реализации. Для A* используется независимый BFS oracle всех свободных пар фиксированной карты. Изменённые fixture timings/карты/goal помечены и не заменяют проверки утверждённой базы.

## Отдельный headless acceptance probe

Источник: game/Assets/G2Tools/Editor/G2HeadlessAcceptance.cs. Fixture one-burger-procurement-replay-v1: Unity6000.3.24f1, seed912345, Attempt1, baseline map10×8; Аня(2,6)/Тимур(4,5); menu salad/burger/soup; исходные220 и пустой склад. На tick0 команды EditCart(seq1), ConfirmPurchase(seq2), Start(seq3); корзина vegetables3/greens1/bun1/meat1/broth1 стоит22. Один burger приходит на tick0, fixture goal=1.

Фактический результат: 2400 ticks, delivery370, cash172 =220−22+24−50; procurement22, revenue24, fixed50, fines0, consumedCost10 отдельно. Replay и разные elapsed partitions совпали. State SHA256: ae3f00e5e6d30390546b12ab72a8fbc6fadb1798d565a02cb8a10865831cca9c — одинаков до и после исправления G2-QA-007.

Последний Stopwatch:32,4187 мс только для headless Step loop. **Это не FPS, не измерение рендера/Web и не приёмка ВМ4ГБ.** JSON содержит журнал событий и реальные reservation/work counters для воспроизведения.

## Обнаруженные риски и регрессии

| ID | Наблюдение | Итог |
|---|---|---|
| G2-QA-001 | Refund доверял новому price вместо receipt; overflow мог занять receipt до commit | FIX VERIFIED — G2_ECON_003/005 |
| G2-QA-002 | ReplayTrace.AsReadOnly удерживал live mutable list | FIX VERIFIED — G2_REPLAY_003 |
| G2-QA-003 | Read model не содержала Menu/ClosedRecipes/Upgrades/CrewAssignments | Immutable API дополнен; command/canonical/retry проверки PASS |
| G2-QA-004 | Первоначально авторенный hatch мог занять последнюю строку пола | FIX VERIFIED — G2_PLACE_009 |
| G2-QA-005 | Маска могла обходить sticky Focus; Resume при Settings скрыто снимал причины | FIX VERIFIED — G2_PAUSE_001/003 |
| G2-QA-006 | Null crew/default StockItem обходили constructors и ломали command sequence/валидацию | FIX VERIFIED — G2_COMMAND_007/008: typed refusal без mutation, повтор и следующий нормальный Start |
| G2-QA-007 | Свободная недостижимая станция того же ZoneId искажала исторический Station/Chef wait | FIX VERIFIED — G2_REPORT_003, фактический финальный прогон. Dispatch/деньги/маршруты не менялись; baseline hash сохранён |

Риски найдены QA, root и архитектором в перекрёстном review; ни один не назван косметикой или скрыт зелёными проверками другой fixture. В пределах выполненного набора открытых нарушений не обнаружено; это не гарантия отсутствия неизвестных ошибок.

## История выполнений

Первый EditMode146/146 (104 G2 +42 старых), затем прежний PlayMode30/30. Добавлены G2_IDLE_001 и усиление Start: EditMode147/147. После обнаружения G2-QA-007 добавлена metamorphic регрессия и выполнен финальный EditMode148/148; probe повторён с прежним semantic hash. Последнее изменение runtime касалось только pure eligibility исторических причин/idle; G1 UI/Content не переподключались. Все актуальные тесты и probe прошли; повторять несвязанные проверки без нового изменения не требуется.

## Границы приёмки

Подтверждена pure основа одной смены G2. Полная кампания шести смен, окончательные demand patterns, ConfirmAdvance/ReplayJustCompleted, сохранения/восстановление и no-save — последующие этапы. Новая симуляция ещё не считается подключённой к игровым UI/анимации/аудио; G3 должен проверить реальные adapter bindings и Web/AOT. Предыдущие G1/UI/Content ограничения полного Chrome/Edge-профиля, native gestures и cold performance сохраняются. ВМ4ГБ отложена пользователем; слуховое утверждение музыки остаётся G3. Успех headless тестов не закрывает эти проверки и не является приёмкой всего MVP.
