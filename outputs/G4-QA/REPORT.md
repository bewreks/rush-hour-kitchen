# G4 — независимый QA полного игрового цикла

**Автотесты373/373 PASS; полный шестисменный Web6 проход PASS. Точный опубликованный Web8:повтор6-й смены/481 без накопления и FHD profile PASS. Fresh tutorial→shift2 и hosted public UI/reload smoke PASS. Human/VM gates открыты.**

3 декабря 2026, Unity6000.3.24f1: EditMode **294/294** (18,094с), PlayMode **79/79** (12,908с),0 failed/skipped. QA независимо прочитал final/delivery-2 XML и сохранил их в этом каталоге. База G1–G3 —243 проверки; новых G4 —130 (110 EditMode,20 PlayMode). Старые условия не ослаблены. Основание: ТЗ0.9/GDD0.29, DEC-029 и G4-INTEGRATION-CONTRACT. Проверены120 layouts восьми страниц и15 Service layouts с9 заказами: полные названия/skills/длинный header, rich replay notice, nonzero bars и их внутренние части. INPUT002 явно REPLAY; реальный Web6 input/all6 и точный опубликованный Web8 replay6 подтверждены отдельными browser артефактами. Финальные browser smoke подтверждены ниже.

Техническая разработка G4 прямо разрешена пользователем параллельно открытым ручным проверкам G3. Это не слуховое утверждение, не доказательство понимания затора и не закрытие полной native browser matrix.

Delivered XML нормализованы в LF согласно `.gitattributes`; исходные Work XML не менялись. QA сравнил разобранные XML до/после и с root-оригиналами: семантика идентична. `test-results-validation.json` содержит SHA именно доставляемых LF-файлов, отдельно raw SHA root-источников и признак semanticEquivalentToRootXml. Это форматирование доставки, не новый запуск тестов и не заявление о byte identity с CRLF-источником.

JSON-доказательства сохраняются в Git без преобразования переводов строк: это обеспечивает точное совпадение bytes с файлами, чьи SHA записаны независимыми проверками. Правило ограничено `outputs/G4-QA`; исходники и Markdown сохраняют обычную нормализацию LF.

## Свидетельства

| Файл | Фактический результат |
|---|---|
| `editmode-results.xml` | 294/294 PASS; исходник — work/g4-editmode-final.xml |
| `playmode-results.xml` | 79/79 PASS; исходник — work/g4-playmode-delivery-2.xml, включая reference UI/120 layouts/semantic images/navigation replay/15 pressure layouts |
| `test-results-validation.json` | Независимо считанные totals/durations/SHA256;373 PASS,0 skip/fail |
| `browser-evidence-independent.json` | Все6 реальные Web6 смены: raw journal/FHD/build/240bins/frame counters/ledger PASS |
| `browser-campaign-headless-comparison.json` | Все9 наблюдаемых итоговых полей каждой browser смены совпали с headless, финал481 |
| `validate-performance.ps1` | Самостоятельная повторная сборка console chunks и аудит recorded indices, обоих FPS averages/95% intervals; выполнен на1–6 |
| `final8-performance-qa-validation.json`, `final8-replay-independent.json` | Exact published build9d593…4245/attempt8:полная6-я смена20/14,57196frames,240/240секунд≥30; деньги340−123+314−50=481==original481 |
| `public-delivery.json`, `public-delivery-independent.json` | Root HTTP report11/11 проверен по local bytes/SHA/critical MIME;127823357 bytes,normal harness flagfalse. Hosted UI проверен отдельным public-browser-smoke.json |
| `final-browser-smoke-independent.json` | Независимая сверка final Web8 tutorial→2 ledger/timers/screens и hosted DOM/delivery/console/reload proof PASS |
| `browser-storage-failure.json`, `browser-storage-failure-independent.json` | Настоящие Aux3 quota errors/explicit consent/reload;4 persistence source hashes неизменны после проверки |
| `*-baseline-361-results.xml` | Сохранён предыдущий полный набор до новых Web/reference регрессий |
| `headless-campaign.json` | Реальный CampaignController + ShiftSimulation + FileRepo + Unity codec: 6 смен завершены, reloadMatches=true, открыты 6 рецептов |
| `headless-campaign-validation.json` | Независимая арифметическая сверка всех шести кошельков, целей, спроса и приобретений — PASS |
| `isolated-zones-scene.png` | Настоящая Unity SceneManager-сцена, отрисованная через Camera/RenderTexture на D3D12/RTX 4070 Ti SUPER; не сгенерированный макет |
| `headless-campaign-first.json` | Сохранён неуспешный первоначальный план; история не заменяет финальный результат |

Последние технические исправления после первого выполнения тестов перепроверены. Отрицательные тесты намеренно вызывают отказы/исключения; отсутствие failed tests не означает отсутствие любых строк Exception в логах.

## REQ/AC → исполненные проверки

После367 PASS добавлен UI012 pressure case:9 active orders,15 layouts (5 размеров ×3 масштаба), те же bounds/intrinsic/scroll проверки, все9 priority buttons, реальный panel hit-test последней кнопки и ровно одна команда её native Submit. Первый `work/g4-playmode-pressure-final.xml`:77/78 PASS,1 FAIL. **G4-QA-013:** priority-9 выходил из order-list на4,26/5,60/12,71 logical units на1366×768/1920×1080/1280×720 при scale1,05. После исправления runtime очереди фактический `pressure-final-2.xml`: **78/78 PASS**,0 skipped/failed,11,1028197с. Условия/границы теста не ослаблялись. Все135 layouts прошли.

Финальный реальный campaign probe содержит raw demandArrivalTicks. QA независимо выполнил sliding-window sweep и отдельный exhaustive count для каждого целого T=0…2400 по условию (T−650,T], то есть [T−649,T]. Оба метода дали4/9/6/6/7/9 и совпали с summary; observed peak active3/7/4/5/3/6 не превышает своих bounds. Это разные величины:9 — безопасная нагрузочная граница экспортированных расписаний, не утверждение о наблюдённом peak9. Свидетельства максимальных окон сохранены в `headless-campaign-validation.json`, source SHA256 `465e1320eb75753f8a4fc48afd2cc562f26d5cdb25de4a61254cb5fa39628a12`. Ledger/reload/шесть успешных смен повторно проверены: финал481,6 unlocked recipes. Старый validation сохранён отдельно.

| Требования | Семейство и независимые оракулы |
|---|---|
| DATA-001, SAVE-RECOVERY-001 | **RootPersistenceTests: 23 случая.** Настоящий Unity JSON codec, Unicode, uint.MaxValue, отсутствие optional объектов, null-array canonical round-trip; SHA и отказ missing/unknown/duplicate полей даже при пересчитанном SHA. Транспорт не авторизует будущую business schema. Repository хранит исходные bytes, caller-validated backup, сохраняет backup при null, проверены fault каждого write и cancellation до/после commit; настоящая UTF-8 замена файлов без временного мусора |
| DATA-001, INV-011, PLAN-001 | **CampaignValidationTests: 41 случай.** Версии, контекст, ID, диапазоны, layout/fixed hatch, prefix progression, финансовый ledger/criteria, partial draft отдельно от confirmed. Отрицательный итог провала валиден при неотрицательном checkpoint. Огромные положительные счётчики не переполняются в маленький спрос. Grid3 → grid6 сбрасывает только расстановку на клонированном DTO, сохраняет экономику/команду/корзину; неизвестная схема/сырьё не «отмываются» миграцией |
| DEMAND/PROGRESS/START, GDD §9 | **CampaignScenarioTests: 12 случаев.** Спрос 10/14/16/17/18/20, cutoff <2100, replay и порядок коллекций; объявленные one/two burst окна и frozen weighted seed3; обычная перегородка не удаляется при смене, удаление прежнего сценарного ограничения требует явного opt-in; клетка (3,4), meat purchase cap5, нет смен0/7. Это проверка versioned technical authoring, не субъективное утверждение баланса |
| ECON-002, RECOVERY-001, ADVANCE-001, RETRY/REPLAY | **CampaignRulesTests: 9 случаев.** 74−60=14 разрешено с carryover овощи1/мясо1; 73−60=13 запрещено полностью. Skip тоже проверяет резерв. Owned/combined upgrade и повторный advance не оплачиваются. Candidate/план/stock не alias. Post-upgrade checkpoint сохраняется при retry; R2 заменяет R1, archived best не открывает прогресс. Шесть чистых переходов открывают sandwich после2, stew после3, cheese-salad после4; нет седьмой смены |
| Полный application/save цикл | **CampaignControllerTests:22 случая PASS.** Настоящие прогноз67/оплата153/Start → Running+Service/Purchase67; reload Running → checkpoint220/unpaid cart67 без WIP. DEC-029 preparation reload также возвращает post-upgrade деньги/stock до закупки и сохраняет draft. Explicit backup/no-save, отсутствие silent reset, persistent Place/Rotate/Reset, немедленный save tutorial, next-plan editor не подменяет исходный replay plan. Pending double pay, cancel-before-commit, positive durable ACK winner, Dispose/late read/write, result-save failure → consent → advance, failed restore → volatile restore, настоящий retry чтения. IsVolatile сохраняется на каждом Busy notification. Non-fridge/timur selection сохраняется через rotate→move и delayed failed ACK отдельно в prep и next editor. Tutorial3/4 из первой смены не блокирует/не продвигается во второй, включая busy inspection/pause/reload |
| SETTINGS/FOCUS/INV008 | **TutorialPauseTests: 2 случая.** Tutorial владеет только своим флагом; закрытие не снимает Manual/Settings/Focus, Resume не обходит Tutorial/Settings; часы стоят до явного допустимого продолжения |
| INPUT/UI/cancellation | **PersistentInputTests: 2 PlayMode случая.** Официальные Input System devices + настоящий router: async persistent drag, exact anchor, pending блокирует новые жесты/камеру; R+arrow не дают два stale commits. Dispose отменяет принадлежащую операцию, поздний ACK не играет audio и не шлёт новую команду |
| Полный UI Toolkit/readmodel | **CampaignPanelTests: 12 случаев.** Настоящий UXML/USS + attached UIDocument с независимым источником и async port: radio/owned/reserve guard, backup и отдельное no-save consent, постоянный badge во всех страницах и Busy, tutorial close/Esc/skip, reattached stale controls,6 карточек/финал без7, saving→saved report, Dispose во время loader. Header18 layouts + вся UI120 layouts с typed operations, intrinsic text fit, clipping/overlap/scroll guards; ещё15 pressure layouts с9 заказами и hit-test/native Submit последнего приоритета. Semantic recipe/ingredient/inspector images и borrowed artwork ownership. MainMenu/Results показывают result wallet74 при checkpoint220 |
| INPUT/UI, focus replay | **CampaignKeyboardScopeTests: 2 случая.** Настоящие G4 scopes/controller/save/UI, official InputSystem keyboard. Immediate/deferred save: Down→R→Right без повторного pointer focus. Explicit Toolkit events всех4 направлений с world target; отдельный cached-null REPLAY с panel.visualTree target при world/null focus, genuine controls/Next, modal и Dispose→successor ownership. Это не full-provider native integration: такой standalone diagnostic в hidden Editor получил0 UI navigation и сохранён вне Assets, без false PASS/skip |
| UI asset provenance/lifecycle | **ReferenceArtworkImportTests + ReferenceArtworkTests:2 случая PASS.**10 approved PNG == runtime bytes/SHA, actual imported textures сохраняют aspect; Dishes/Ingredients3×2 покрыты без повторений/пересечений. Status16 и Upgrades4 проверяются независимыми opaque source contours/semantic centers/whole-body/no-neighbor pixels, без production UV table. Sprite caches раздельны по владельцу, Dispose освобождает только собственные sprites, shared Resources texture и другой adapter остаются живы |
| ARCH004/INV010, RETRY/SAVE | **CampaignScopeTests: 2 случая.** Настоящие App→Campaign→Shift/Controller/GameLoop: authoring failure не меняет живой scope/сохранение/audio и не запрещает последующий корректный retry. Старые session/UI/world уничтожаются после commit. Уничтожение кампании отменяет initial loader; позднее чтение не создаёт/не перезаписывает её замену |
| NAV003/TASK/START/STOCK, IT-ZONES-001 | **IsolatedSceneTests: 1 случай.** Настоящий production renderer + 2400 тиков kernel на20×8: две готовые комнаты, два отдельных окна, два универсала/локальных склада. Проверяются позиции/все task paths/рабочие подходы/продукты внутри своего цеха, оба окна получают Serve. Два бургера выданы, потерь0, consumed meat1 в каждом складе, деньги218. View не вызывает simulation commands/Advance |

Архитектурные проверки сохранены: pure-модули без Unity/VContainer/Addressables, направленный граф без циклов, DI только Bootstrap. Узкий allowlist расширен для Persistence→Campaign.Contracts и UI→Economy.Contracts — это транспортные/value контракты, не concrete implementations.

## Фактическое прохождение шести смен

Это реальный application/kernel/file/codec probe. Он не использует выдачу денег, изменение длительностей операций или искусственный пропуск смен.

| Смена | Выдано / цель | Потеряно | Закупка | Выручка | Новое улучшение | Итог денег |
|---|---:|---:|---:|---:|---:|---:|
| 1 | 10 / 6 | 0 | 67 | 176 | — | 279 |
| 2 | 9 / 9 | 5 | 113 | 174 | инструмент60 | 220 |
| 3 | 15 / 10 | 1 | 110 | 260 | обучение75 | 243 |
| 4 | 15 / 11 | 2 | 105 | 272 | сборка60 | 296 |
| 5 | 18 / 12 | 0 | 132 | 306 | конфорка80 | 340 |
| 6 | 20 / 14 | 0 | 123 | 314 | — | 481 |

QA пересчитал каждую строку: предыдущий итог − новое улучшение − закупка + выручка −50 −2×Lost. Спрос/цели и итоговые owned flags согласованы. Меню по мере открытия использует все 6 рецептов. Для рагу в четвёртой смене технический seed даёт 6 заявок при только2 Lost: минимум4 рагу выданы; начальные блюда обслужены в первой смене без потерь, sandwich/cheese-salad — в последних сменах без потерь.

Игроковый план применён явно, а не исправлен автоматически: компактные станции по северной стороне, knife→training→assembly→burner; Аня+Тимур на1–4, Аня+Соня на5–6 для разгрузки холодных операций. Ранний план с прежней командой провалил5-ю смену; это сохранённая история выбора, не доказательство дефекта или разрешение менять баланс. Содержательность/длительность прохождения на человеке этим probe не измерены.

## Найденные дефекты и повторная проверка

| ID | Нарушение | Верификация исправления |
|---|---|---|
| G4-QA-001 | Unity inline JSON создавал пустые CurrentResult/NextPlan вместо отсутствующих объектов; codec round-trip формально работал, Application отвергал сохранение | Presence flags под SHA/canonical wire; CODEC006 теперь проверяет Initial → Encode/Decode → actual validator, оба поля null. Reload/recovery cases прошли |
| G4-QA-002 | Tutorial step менялся после Persist и терялся при немедленном reload | Step вычисляется в candidate до write; FLOW004 проверяет немедленный reload, последующие qty/pay не превращаются в Start |
| G4-QA-003 | Поздний durable ACK disposed preparation возвращал InvalidData вместо Disposed | Типизированный результат исправлен; late owner read/write и отсутствие публикации/новой мутации прошли |
| G4-QA-004 | Failed backup write → consent no-save скрывал валидный backup из-за смешения save mode/recovery status; повтор чтения после первой ошибки был no-op | HasValidBackup независимо, explicit restore доступен в volatile, retry действительно читает. SAVE_FLOW008/009 прошли |
| G4-QA-005 | Будущий editor мог подменить исходный план повторяемой смены; возврат существующего editor из Menu/Shopping не переводил Core в Kitchen | Active/NextPlan разделены, правильный page flow. FLOW005 использует Menu→выбор stew→Kitchen→Place→Retry3 и получает исходный незаблокированный план. Первый вариант fixture исправлен: ToggleRecipe разрешён в Menu, это ограничение не ослаблялось |
| G4-QA-006 | Busy перекрывал Volatile и убирал постоянное предупреждение | Независимый IsVolatile: каждый Controller notification и настоящий UI badge при pending job проверены |
| G4-QA-007 | Authoring/prefab exception до storage ошибочно переводил систему в WriteBlocked и запрещал корректный retry после восстановления prefab | Причина отделена от write failure, старый save mode сохранён; фактический G4_SCOPE001 прошёл после исправления |
| G4-QA-008 | Три строки header обрезались фиксированной высотой72px в реальной Web UI | Runtime header/flex исправлен; UI00918 layouts и UI010120 layouts PASS |
| G4-QA-009 | Native directional navigation уводила focus с кухни на chef-anya, последующие команды станции блокировались | Реальный scope/input/save/UI fixture воспроизвёл дефект; после адресного world-navigation fix immediate/deferred save,4 направления, Next/Tab и обычный UI control PASS |
| G4-QA-010 | Reference restyle удалял сообщение завершённой кампании на Results | Именованный result-headline восстановлен; финал6 без седьмой смены и paired delivered/goal проверены UI006 |
| G4-QA-011 | Results/другие страницы выходили за доступный layout: finance/campaign-back, world hint/tags, wrapped Shopping, typed-operation Menu cards | Исправлены runtime иерархия/flex/natural sizes; UI010 проверяет120 layouts восьми страниц, без name exemptions, с literal metadata и intrinsic text fit — PASS |
| G4-QA-012 | MainMenu после reload показывал checkpoint220, Results — принятый итог205 | Header wallet берётся из CurrentResult; UI006 намеренно разделяет checkpoint220/result74, MainMenu и Results показывают74 без мутации источника |
| G4-QA-013 | При9 активных заказах последний приоритет выходил из order-list на трёх layouts при scale1,05 | Runtime pressure grid исправлен; UI01215 layouts с real panel hit-test/native Submit priority-9 PASS |
| G4-QA-014 | Реальный Web: Settings/Button.text и HUD145 рисуются за маленькими чипами; Image children внутри TextElement нарушают его intrinsic measure | QA просмотрел исходный defect JPG. Childless background artwork и Button/Label NoWrap guard PASS. На независимом просмотре Web6 local-keyboard-native-fixed.jpg Settings и трёхзначный wallet220 помещаются в свои реальные chip bounds |
| G4-QA-015 | Status PNG не является равномерным4×4 атласом: crops следующего ряда включали края clock/pause, видимые как лишние линии | Прежний QA oracle ошибочно считал равномерную сетку утверждённым требованием и подтверждал алгоритм. Он заменён source-contour oracle без production rectangle table. Архитектор задал отдельные UV по реальным subjects; polish78/78 PASS, сам contour case0,414309с |
| G4-QA-016 | После оплаты Shopping sidebar продолжал говорить «К оплате67», хотя повторная покупка отключена и153 уже списаны | UI011 усилен readmodel переходом unpaid→paid с тем же CartCost: «К оплате»→«Оплачено», disabled Buy; runtime caption fix и фактический polish повтор PASS |
| G4-QA-017 | Persistent preparation/editor candidate сбрасывал selection на fridge/anya до Rotate(null), поэтому действие могло менять чужую станцию | Valid presentation selection сохраняется до candidate.Execute, не в SaveDTO. Оба FLOW006 cases (prep/next editor) с non-fridge/timur, rotate→move и delayed failed ACK фактически PASS |
| G4-QA-018 | Реальная Web последовательность roof→Down→R→Down→Up иногда передаёт фокус prep-menu/Home; synthetically targeted world-area NavigationMove этого не воспроизводит | Web5 trace подтвердил FocusOut→null, panel-root Key/Nav fallback мимо UIDocument root, затем Home focus и captured R. Адресный panel-root guard и cached-null REPLAY PASS; отдельно реальный Web6 Up/ShiftR/Down/Up/R без re-click прошёл, все5 inputs capture=False. Logs, intermediate state transitions и первый null-focus/panel-root guard независимо разобраны в local-keyboard-native-validation.json; screenshot подтверждает90°. Unsupported hidden-Editor diagnostic сохранён отдельно, не выдан за native PASS |
| G4-QA-019 | Native ProgressBar theme minima выходят из patience/forecast; усиленная проверка также выявила4,064px выхода station-progress за inspector на1280×720/1,05 | Scoped inner min-height/height fix и dense-order margin3→2 устранили оба случая. Сохранены full text,62px tickets,9 priority buttons; все inner/outer/owner bounds, range/nonzero fills в120+15 layouts PASS. Первый отказ сохранён в history/progress-owner-first-failure.* |
| G4-QA-020 | Uniform quarter Burner crop в Upgrades захватывает левый фрагмент Assembly | Отдельные4 UV без изменения PNG; независимые source subjects/semantic centers/whole-body/no-neighbor проверки PASS в финальном79 PlayMode |
| G4-QA-021 | Tutorial3/4 из первой смены мог поставить невидимую Tutorial pause во второй | Display/pause/advance tutorial ограничены первой сменой. Оба FLOW007(3)/(4) actual PASS: Controller advance→pay→Start2, tick, busy fridge inspection, Manual pause/resume и reload с неизменным progress/без Tutorial pause. Целевой Web8 сценарий actual PASS: Dismiss (не Skip) в первой смене, advance2/Start2 без скрытой паузы, таймер240→217→210; отдельная Manual pause подтверждена |
| G4-QA-022 | Static Menu footer упоминал Burger/Soup даже при выбранных salad/sandwich/cheese-salad | Общая формулировка про горячий этап/станцию; UI011 legal menu без burger/soup проверяет отсутствие выдуманных названий и нужный смысл, без копирования всей caption. Финальный delivery-2 Play79 PASS; pure294 не затронуты |
| G4-QA-023 | Обязательный comparison notice прошлой попытки добавлял плотность Results и выводил последнюю подсказку за content на3 layouts/1,05 | Rich Results теперь содержит previousAttempt и требует видимый comparison. Scoped notice padding/margins/font исправлены без удаления текста; все120 layouts, включая replay report, прошли delivery-2. Первый отказ сохранён в history/replay-result-first-failure.* |

Дополнительно Root review исправил ownership исполняемого paid kernel на Start; live153/P67 и serialized checkpoint220 — разные проверенные срезы. Domain validation переведена на безопасную арифметику/границы счётчиков. Отменённая до commit операция не меняет state; положительный durable ACK после поздней отмены остаётся победившим commit.

Renderer больше не предполагает единственный hatch socket/10×8 grid: диагностическая сцена использует два готовых room-модуля и окна по своим anchors. QA просмотрел настоящий PNG: две комнаты, перегородка, две существующие модели поваров и локальная готовка. Левое окно частично закрыто перегородкой при выбранном ракурсе; полная видимость обоих на одном PNG не заявляется. Их отдельные mesh bounds/socket и обе рабочие цепочки проверены автоматически. Это отдельный проверочный сценарий, не новая карта шестисменной кампании.

## История и границы

- Ранний Persistence запуск206/206 PASS; затем268/268 с pure G4.
- Controller интеграция выявила nullable wire/reload и typed disposed проблемы; следующий повтор — tutorial precommit и некорректную страницу fixture.
- После корректного page flow и исправлений Edit286/286 + Play69/69 PASS.
- Последняя реальная scope-проверка выявила ошибочную классификацию authoring fault как storage failure; после исправления финально **Edit289 + Play72 =361 PASS**, без skipped.

## Открытые проверки

Полный реальный Web6 проход, buildGUID `016153d96c494c67ba0aa18ae5d4448f`: все6 смен завершены физическим UI в embedded Chromium/FHD,10/9/15/15/18/20 выдач при целях6/9/10/11/12/14, кошельки279/220/243/296/340/481. QA независимо восстановил bounded console chunks и дополнительно проверил исходные frame indices/timestamps, build/размер/сценарий, endFrame−beginFrame, точные240 bins и финансовый ledger. Все9 наблюдаемых итоговых полей каждой смены совпали с headless (`browser-campaign-headless-comparison.json`). Это не заявление о полном per-tick state equality. `browser-evidence-independent.json` содержит SHA и результаты:

| Смена | Engine frames | Wall seconds | Средний engine-loop FPS | Секундных интервалов≥30 | Click→console END |
|---|---:|---:|---:|---:|---:|
| 1 | 57581 | 240,027 | 239,893845 | 240/240 | 240,103с |
| 2 | 56809 | 240,021 | 236,683457 | 240/240 | 240,089с |
| 3 | 57486 | 240,025 | 239,500052 | 240/240 | 240,424с |
| 4 | 57506 | 240,027 | 239,581380 | 240/240 | 240,420с |
| 5 | 57548 | 240,021 | 239,762354 | 240/240 | 240,515с |
| 6 | 57214 | 240,011 | 238,380741 | 240/240 | 240,408с |

Все6 записей uninterrupted/2400 ticks, каждая полная смена; суммарно1440/1440 секундных интервалов≥30. В третьей и четвёртой есть по1 Running frame на границе240с, до фактического Closed. Они не потеряны: в третьей точное окно[0,240) содержит57485frames/FPS239,520833, ещё1 frame учтён отдельно; whole-shift FPS239,500052. Аналогично четвёртая:57505+1. Порог≥30 применяется и к целому наблюдаемому запуску, и отдельно к точным240с,95% секунд не меняются. Первая дополнительная QA предпосылка «всеindices<240» была исправлена по фактическому sampler contract, а не скрыта ради PASS. В шестой12 rounded timestamps имеют floor, отличный от записанного до округления index; все они укладываются в полмикросекунды и точные bins воспроизводятся из сохранённых indices.

Это локальные render-loop diagnostics на RTX4070TiSUPER, не display-present FPS и не полная память браузера/формальная ВМ4ГБ. Web6 предшествует поздним USS/art/Tutorial fixes; итоговая Web7 сборка проверяется отдельно целевыми сценариями, её версия не подменяется названием Web6. Полный шестисменный проход повторно не приписывается Web7.

Воспроизводимый standalone аудит не требует Unity/Python:

```powershell
./outputs/G4-QA/validate-performance.ps1 -InputPath outputs/G4-QA/browser-shift-3-performance-console.json -OutputPath outputs/G4-QA/browser-shift-3-qa-validation.json -ExpectedBuildGuid 016153d96c494c67ba0aa18ae5d4448f -ExpectedShift 3
```

Он заново собирает numbered chunks/UTF16 length, сохраняет raw wire JSON/SHA, проверяет реальные recorded indices, все bins и отдельно учитывает хвост. Фактически выполнен QA на сменах1–6, все проверки PASS; тайминги/данные не обрезались до удобного результата.

Точный опубликованный Web8 (`9d593f82a0df468d854aad76edee4245`, attempt8) отдельно прошёл реальный повтор6-й смены:20/14, lost/missed0, бюджет вернулся к checkpoint340, закупка123→217, выручка314−фикс50→481. Старый итог481 не добавился. QA независимо пересчитал ledger, raw chunks/indices/frame counters:57196frames/240,012с, whole238,304751FPS, exact240238,316667FPS,240/240секунд≥30,tail0, Unity allocated88750923/reserved101042569B. `final8-replay-results.jpg` независимо просмотрен:previous20/481 и обе подсказки полностью видны, тонкие bars внутри карточки, header fits. Это один целевой повтор финальной версии, не новый полный шестисменный проход.

Публичные11 файлов уже доставлены:127823357 bytes, Root HTTP/SHA/MIME report PASS. QA повторно вычислил SHA всех local artifact bytes и сравнил с reported remote digests/status200, critical wasm/JS/HTML MIME; normalBuildHarness=false. Самостоятельные повторные HTTP requests QA не заявляет. Реальный hosted UI startup/paid-preparation reload smoke PASS: public-browser-smoke.json; DOM loader/framework совпали с Web8 delivery, public warning/error records пусты. Это embedded Chromium, не отдельные полные Chrome/Edge profiles.

Isolated **Aux3** проверил настоящий browser Storage quota failure (`browser-storage-failure.json`):два `QuotaExceededError` от setItem primary в00:13:40/00:13:55UTC. Это не fake ISaveRepository: диагностическая обёртка намеренно пишет10МБ через обычный WebCampaignTextStorage; в нормальном build её нет. Cancel не включил Continue, Retry снова отказал, отдельное consent→volatile NewGame показало постоянное предупреждение, reload не предложил Continue. QA сверил raw console hash и LF-normalized hashes всех4 persistence файлов:они остались неизменны после Aux3. Поздние UI/input/tutorial изменения проверены своим373-тестовым набором; новый whole auxiliary на Web8 не приписывается. Это не доказательство любого отказа доступа/повреждения на всех браузерах.

- **AOT/HTTP/public UI PASS:** Web8 build0errors/warnings,11/11 network artifact report, hosted Home/Menu/Shopping/Kitchen/Tutorial/Settings и reload paid preparation проверены. Reload вернул220/stock0, сохранил unpaid cart67; normal build без диагностического quota harness. Настоящий Aux3 quota/consent/reload поддерживается отдельными артефактами/unchanged persistence hashes.
- **Web6 all6 + Web8 replay6/tutorial→2 PASS:** полный шестисменный browser проход подтверждён отдельно от headless; точная опубликованная финальная версия повторила6-ю без накопления дохода. Fresh Web8 первая смена с индивидуальным Dismiss, не Skip:220−67+108−50−6=205,7/6; None→вторая закупка113→92, Start2 без Tutorial popup, таймер240→217→210, одна выдача+14→106; затем явная Manual pause. QA сверил proof/арифметику/пустые console records и просмотрел pause screenshot. Повторный полный24-минутный проход на этой версии не заявляется.
- **Editor layouts / перечисленные Web smoke PASS:** attached UI Toolkit135 layouts на5 нормативных размерах и3 масштабах, включая9-order pressure, проходят bounds/intrinsic/clipping/hit-test. Финальные rendered screenshots/replay/public preparation проверены отдельно; full native Chrome/Edge/RMB/held-input profiles остаются NOT RUN. Fake device tests и отдельный scene render не заменяют native browser matrix.
- **Открыты прежние human gates G3:** слуховое утверждение конкретных треков/петель/микса, самостоятельное объяснение затора и улучшение повтором. Техническое разрешение G4 не даёт им PASS.
- **G5, deferred пользователем:** формальная ВМ4ГБ/FHD30 после её подготовки; рабочий ПК и engine FPS не подтверждают её. Слабый физический ноутбук остаётся неподтверждённой целью.
- **Pending:** измерение содержательного прохождения новым игроком около30мин. 24 минуты симуляции и быстрый автоматический probe не подтверждают интерес/время подготовки.

Unity/tests/Web запускает только root. QA менял Tests/G4, узкие architecture guards и этот REPORT/валидационные артефакты. Runtime исправляли архитектор/root. G4 PASS до соответствующих фактических gates не объявлен.

## История Web/reference UI регрессий после набора361

Ниже сохранены промежуточные результаты и тогдашние pending/fail. На том промежуточном checkpoint итог был367/367; актуальный итог373/373 приведён в начале: header, native focus, completion/result wallet, finance/campaign/menu layout, typed metadata и120 layouts прошли. Новая Web-сборка и peak-pressure проверка ещё не следуют из этих Editor результатов.

Normal G4 Web build: 114019216 байт, 99,511651 с, 0 errors/warnings; auxiliary fault build: 114020661 байт, 36,923156 с, 0 errors/warnings. Эти сборки не включают последующее исправление шапки.

В normal embedded Chromium root проверил New → прогноз67 → оплата153 → reload → бюджет220 → Continue → Shopping с прежней неоплаченной корзиной67 и stock0; warning/error logs пусты в данном smoke. QA независимо просмотрел `local-menu-first.jpg` (1366×768): eyebrow выходит за верх экрана, текст условия отрезан нижней границей72px. Это **G4-QA-008, открытый существенный UI-дефект**, не принятая косметика.

Архитектор заменил фиксированную высоту на содержимое с отдельными ограничениями flex/margins. Добавлен G4_UI_009: attached UIDocument на настоящих RenderTexture panels 1366×768,1280×720,1920×1080 при scale1/1.05, страницы MainMenu/Kitchen/Service —18 layouts. Проверяются размеры panel, реальные bounds трёх labels внутри header/screen, отсутствие пересечений labels/header/body/Home/Settings. Число96 и новая высота в ожидании не зеркалятся. Фактический узкий повтор `work/g4-playmode-focus-repro.xml`: G4_UI_009 PASS на всех18 layouts. Первоначальный тестовый panel имел высоту0; fixture исправлен на production PanelSettings и полноразмерный canvas, проверки containment сохранены. Визуальный повтор Web после fix пока NOT RUN.

**G4-QA-009 — воспроизведённая потеря фокуса клавиатурного управления.** Новый G4_UI_INPUT_001 использует настоящий GameApp/GameLoop/Controller, реальное сохранение и native Toolkit NavigationMove после физического InputSystem Down. При положительной геометрии панели default Down переводит focus с world-area на chef-anya, `IsKeyboardCaptured=True`; следующее действие станции блокируется. Это фактический FAIL, не гипотеза о loader. Вариант только с fake-device без native NavigationMove ранее проходил и не воспроизводил default UI path. Архитектор готовит адресное исправление. Тест расширен на четыре направления, Next/Tab и обычный UI control: world arrows сохраняют игровой focus, настоящая UI-навигация остаётся доступной. Расширение и runtime fix пока NOT RUN. Полный ожидаемый набор363, предыдущие361 PASS сохранены как история.

Фактический последующий `work/g4-playmode-focus-fixed.xml`: INPUT001 PASS1/1 после исправления обработчика world-area. Это подтверждает исходный Down/Right сценарий immediate/deferred save; добавленные позже Up/Left/Next/genuine UI checks ещё не запускались. Не выдаём предыдущий PASS за проверку нового расширения.

Параллельно идёт отдельный аудит соответствия всей UI утверждённому HTML-референсу. Успех функциональных проверок не означает завершённое визуальное соответствие.

Подготовлены дополнительные проверки, пока **NOT RUN**: ART001 сверяет10 approved-source PNG с runtime-копиями/SHA/provenance и реальным импортированным aspect; ART002 проверяет semantic atlas rectangles, отсутствие повторных/пересекающихся tiles, полное покрытие атласа, cache/disposal per owner без удаления общих Resources textures. UI010 проверяет8 экранов на5 нормативных размерах1366×768/1920×1080/1280×720/1058×844/1024×768 при scale0,9/1/1,05 —120 layouts. Независимый readmodel содержит6 рецептов,6 ингредиентов,6 сотрудников и3 активных заказа; проверяются настоящие bounds управления/текста/иллюстраций, clipping/пересечения/необходимость scroll. UI010 требует готовую новую UI, его ожидания не выводятся из выбранных CSS/USS размеров. Расширение диапазона настроек до0,85/1,25 не вводилось. Текущий ожидаемый полный набор367; успех существующего361 не переносится на эти новые сценарии.

UI010 также измеряет собственную необходимую высоту многострочного Label через MeasureTextSize при фактической content width: геометрически помещённый, но обрезанный внутри себя текст не считается успехом. UI011 проверяет соответствие semantic artwork рецептам/ингредиентам/смене выбранной станции, сохранение единственной команды от иллюстрированной кнопки и borrowed ownership внедрённого IUiArtwork. Эти случаи пока NOT RUN.

Промежуточный фактический повтор после импорта reference artwork: `work/g4-editmode-reference-2.xml` — **290/290 EditMode PASS**, 0 skipped/failed,16,4904116с. ART001 проверен на настоящих импортированных10 текстурах. Первый compile этой пачки обнаружил неверное тестовое предположение о public IResolvedStyle.overflow; fixture исправлен на более строгий containment каждого текста/control во всех предках до screen. Эта ошибка fixture не названа дефектом runtime. Новый PlayMode пакет пока ожидает запуска; предыдущие361 не выдаются за итог restyle.

Следующий фактический `work/g4-playmode-reference.xml`: **73/77 PASS,4 FAIL**,0 skipped,8,9907468с. ART002 и расширенный native INPUT001 прошли: все четыре направления остаются в world focus, Next/Tab и обычный UI control сохраняют UI-навигацию, immediate/deferred save не создают новую потерю фокуса. Две настоящие регрессии restyle: **G4-QA-010** потерялось сообщение завершённой кампании на Results; **G4-QA-011** Results finance artwork выходит за экран уже при1366×768/scale0,9. Архитектор исправил completion headline и иерархию hero/columns; фактический повтор ещё pending.

Остальные два отказа этой пачки — адаптация fixture к представлению/маршрутизации: UI007 больше не ищет прежний объединённый Label, а проверяет название и точные delivered/goal в именованной finance row; UI011 требует единственную persistent-команду через campaign async port и ноль прямых session-команд. Условия смысла и количества не ослаблены. UI010 теперь сохраняет ошибку каждого layout и продолжает все120, итоговый assert требует пустой список — первая ошибка больше не скрывает остальные размеры/страницы.

Повтор `work/g4-playmode-reference-2.xml`: **75/77 PASS**, UI010 собрал28 проблемных layouts, UI011 указал ошибочный fixture station ID (`stove` вместо существующего `single-stove`). ID исправлен, semantic artwork key остаётся `station.stove`. UI010 выявил настоящий выход campaign-back за низ экрана, переполнение wrapped world-hint/station tags/Shopping и небольшой выход Results retry за owner bounds. Они переданы архитектору, исключений из проверки не добавлено.

Отдельно проверена точность intrinsic oracle: Unity6000.3 учитывает расхождение measured text и pixel-aligned contentRect. Для строки без перевода строки, у которой natural unwrapped width отличается максимум на1 физический пиксель, измерение получает только эту погрешность ширины; она рассчитывается по фактическим canvas/RenderTexture. Полные многострочные tags и реально wrapped paragraphs сохраняют прежнюю строгую ширину. Это устраняет ложную вторую строку короткого autosized headline, сохраняя проверку действительной обрезки. Основание: [Unity TextElement.cs](https://raw.githubusercontent.com/Unity-Technologies/UnityCsReference/6000.3/Modules/UIElements/Core/TextElement.cs), ElideText pixel alignment. Последующие исправления/повтор pending.
