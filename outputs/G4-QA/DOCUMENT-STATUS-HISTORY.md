# История промежуточных документальных статусов G4

Это архив наблюдений до финальной Web8-проверки. Слова pending/ожидается относятся к дате соответствующего checkpoint; текущая готовность — GDD0.29/ТЗ0.9 и G4 REPORT. Архив не является реестром решений или новым источником норм.

## docs/GDD.md

### G4 · начало технической разработки

Пользователь прямо разрешил следующий этап G4: техническую разработку кампании, сохранений, экономики и полного UI параллельно открытым ручным проверкам G3. Это согласованное исключение к последовательности gates, а не закрытие G3 или художественное утверждение аудио. Слуховое утверждение пользователя, объяснение затора с повтором и полная нативная Chrome/Edge-матрица остаются pending; финальная приёмка их не обходит. ВМ 4 ГБ по DEC-024 отложена до формальной проверки G5. Объём и исходные численные таблицы MVP не меняются.

Подготовлены контракт и независимый аудит; runtime API и локальные тесты реализованы; Web-результаты ещё ожидаются. Root одобрил technical authoring campaign-technical-v1, сохранив исходные counts/goals/recipes; проходимость/баланс ещё проверяются. По DEC-029 пользователь явно подтвердил reload подготовки после оплаченной закупки: бюджет и запасы возвращаются к post-upgrade checkpoint до закупки; меню, команда, расстановка и желаемая корзина сохраняются, закупка подтверждается заново. Исходная цена/эффект upgrade остаются. Preparation и Running reload восстанавливают неоплаченный план без живых заказов/WIP/выручки текущей попытки. Это confirmed, не рабочее предположение; успешная кампания/закрытый результат сохраняются по своей фазе, а не теряются от этой политики активной попытки.

### История локального checkpoint G4 до whole-UI restyle

[REPORT](../outputs/G4-QA/REPORT.md): EditMode 289/289 (8,3304 с), PlayMode 72/72 (7,759934 с), всего 361 PASS, без пропусков. 243 прежних проверки сохранены, добавлено 118 G4. [headless-campaign.json](../outputs/G4-QA/headless-campaign.json) — настоящий CampaignController/PlayableSession/kernel, файловое хранилище и Unity codec: complete=true, reloadMatches=true, открыты 6 рецептов. Выдачи по сменам 10/9/15/15/18/20, остатки 279/220/243/296/340/481. Конкретный план использует компактную расстановку, upgrades knife→training→assembly→burner и Аню+Тимура на 1–4, Аню+Соню на 5–6; ранняя стратегия проиграла 5-ю без изменения баланса. Это доказательство конкретной стратегии headless, не человеческого интереса/темпа или шести отрендеренных Web-смен.

[isolated-zones-scene.png](../outputs/G4-QA/isolated-zones-scene.png): production renderer на D3D, две комнаты/отдельные окна/два универсала/локальные запасы, поле 20×8. Реальный kernel/scene test проверил пути/подходы/продукты внутри своего цеха и выдачу обоими окнами. Это отдельная техническая fixture изолированных цехов, не замена основной кухни 5×4 м или новая карта кампании. Web build G4 и отдельный quota-failure build ещё проверяются; G4 целиком не закрыт.

### История технической базы 368 после whole-UI restyle

После whole-UI доработки получена новая техническая база: EditMode 290/290 + PlayMode 78/78 = 368 PASS, 0 skipped; 243 прежних + 125 G4. Проверены 120 layout-комбинаций реальных typed данных с 6 рецептами / 6 ингредиентами / 6 сотрудниками и 15 pressure-layout случаев с 9 заказами в рамках максимума сценария. Шестисменный headless probe повторён без изменения результата: выдачи 10/9/15/15/18/20, деньги 279/220/243/296/340/481. Сырые ticks добавлены, независимая QA-валидация продолжается. Это локальные технические доказательства; browser screenshots/fidelity, шесть отрендеренных Web-смен, публикация/HTTP нового build и настоящий quota/native-error profile пока ожидаются.

Фактическая UI-реализация: `UI/ReferenceArtwork.cs` (scoped IUiArtwork и десять импортированных PNG), `GamePanel.Reference.cs`, `ReferencePlanning.uxml` и USS; нативные wordmark/diorama, paper/primary-secondary/buttons, prep tabs/coin, illustrated cards/forecast/inspector/badges, service tickets/progress, result finance/delay bars и campaign/modals. `RecipeOption.Operations` — additive read-model metadata, не копия бизнес-правил. Source/copy provenance и отсутствие embed Windows fonts сами по себе не подтверждают визуальную читаемость. Ручные G3 gates/native Chrome/Edge/ВМ и полная приёмка остаются отдельными.

### История selection/panel-root checkpoint371 G4

Текущая автоматическая база: EditMode 292/292 + PlayMode 79/79 = 371 PASS, 0 failed/skipped; 243 прежних + 128 G4. Две независимые selection-регрессии подтверждают сохранение выбранных станции/повара до candidate.Execute в подготовке и next-plan editor, без добавления presentation selection в SaveDTO. Это исправляет реальную ошибку сброса на холодильник/Аню. Дополнительная input-регрессия воспроизводит source-defined cached-null panel-root fallback: world/null focus, четыре стрелки, Tab/настоящий UI/modal/Dispose; это REPLAY, не полный production InputForUI-provider тест.

[local-keyboard-panel-gap.json](../outputs/G4-QA/local-keyboard-panel-gap.json) фиксирует настоящий Web5 путь: world focus → null → native NAV target panelRoot → фокус Home. Новый guard для world-owned keyboard context прошёл replay; нативная Web6 проверка ещё выполняется. Production-provider проверка, не прошедшая hidden-Editor focus gate, сохранена в `work/diagnostics/g4-production-ui` и не включена в зелёный набор через skip; её отсутствие не скрывается как PASS.

Final Aux3 профиль на отдельном localhost реально вызвал native QuotaError; проверены Cancel/Retry/явный no-save consent/постоянный volatile indicator/reload. Свидетельства: [local-quota-console.json](../outputs/G4-QA/local-quota-console.json), [consent](../outputs/G4-QA/local-quota-consent.jpg), [no-save menu](../outputs/G4-QA/local-quota-volatile-menu.jpg), [reload](../outputs/G4-QA/local-quota-reload.jpg). Это отдельный storage-fault build, не доказательство fault поведения всех обычных браузеров или художественной приёмки. UI-полировка paid label/isolated UV/inspector backdrop прошла 135 layouts; финальные screenshots/browser campaign/public delivery ожидаются.

### История локального Web6/Web7 checkpoint 373

Текущая автоматическая база: 294 EditMode + 79 PlayMode = 373 PASS, 0 failed/skipped; 243 прежних + 130 G4. QA021 проверяет исправление скрытой Tutorial-паузы при Start с сохранённым прогрессом обучения 3/4. UI012 сначала честно нашёл progress bar за границей инспектора при small scale; исправлены только dense margins USS, затем полный Play 79/79 PASS без ослабления проверки. Последний headless probe исходного кода завершился exit0, все шесть смен/reload идентичны, итог 481.

Все шесть реальных Web6-смен: Delivered 10/9/15/15/18/20, деньги 279/220/243/296/340/481, все цели выполнены. [Независимое сравнение](../outputs/G4-QA/browser-campaign-headless-comparison.json) подтвердило field-by-field совпадение с headless; [browser results](../outputs/G4-QA/browser-campaign-results.json) и [финал кампании](../outputs/G4-QA/browser-campaign-complete.jpg) сохраняют наблюдаемые данные. [Аудит browser evidence](../outputs/G4-QA/browser-evidence-independent.json): полные FHD-прогоны без пауз 240 с, каждый 240/240 секундных bins ≥ 30 FPS, средний Unity render-loop FPS 236,68..239,90 на мощном хосте. Это не ВМ, не display-present и не вся память браузера/ОС/GPU.

[Нативная клавиатура Web6](../outputs/G4-QA/local-keyboard-native-validation.json) подтверждает пять последовательных клавиш/все четыре переносимые станции и сохранение selection. Это закрывает конкретный ранее обнаруженный panel-root gap на этом build, не полную Chrome/Edge/held/focus matrix и не Editor production-provider diagnostic. [Aux quota evidence](../outputs/G4-QA/local-quota-console.json) остаётся отдельной реальной storage-fault проверкой.

Последний normal Web7: 127 823 293 байт, 44,0385199 с, 0 warnings/errors, fault harness=false; локальная HTTP-проверка 11/11 bytes/MIME и GUID/build separation PASS. Это локальный build: публичный URL пока обслуживает прежний G3, публикация G4 ещё не выполнена. Web7 повтор шестой смены стартовал из checkpoint 340, закупка 123 → 217, все upgrades/план сохранены ([final-replay-start.json](../outputs/G4-QA/final-replay-start.json)); новый итог/no-accumulation пока ожидаются.



Последующее UI-уточнение: восемь FHD-снимков Web7 (включая Service) независимо просмотрены по HTML-основе; Upgrades/Tutorial ещё допроверяются. В промежуточном Menu snapshot найдена неточная контекстная фраза о невыбранных burger/soup; root исправил source на общий текст о горячем этапе, без изменения правил. Web7 сохраняется как проверяемый checkpoint; целевой Web8 и повтор затронутых UI-тестов ещё ожидаются.

### Web8 · текущая проверяемая доставка

373 PASS сохраняются: Edit 294 (18,0935214 с) и последний Play delivery-2 79/79 (12,9077436 с),0 skipped. UI011 проверяет generic menu caption; UI010 включает PreviousAttempt на 15 rich layouts и после scoped notice padding/margin/font12 fix проходит без ослабления. Это локальная техническая база, не пользовательское визуальное утверждение.

Web8 normal: 127 823 357 байт / 42,2533453 с / 0 warnings/errors, локальные 11/11 exact bytes / MIME / GUID/normal-fault isolation PASS; Pages push `1a9bfd747abb5319156eb28217e80b8c137d1403` выполнен. Публичная HTTP-проверка ещё идёт. [Web7 replay proof](../outputs/G4-QA/web7-replay-proof.json): 481→checkpoint 340→purchase 123→final 481, Delivered 20 / Lost 0 / Missed 0, previous attempt виден, revenue не накоплена. Это исторический Web7 до caption correction. Final8 replay стартовал, итог/performance ещё не объявлены.

Перепроверены actual8 [Menu](../outputs/G4-QA/final-ui-menu.jpg) и [Results](../outputs/G4-QA/final-ui-results.jpg): footer теперь говорит «Блюда с горячим этапом делят одну станцию», соответствуя выбранным Salad/Sandwich/Cheese-salad; Results с PreviousAttempt 481 и советом помещаются внутри панели. Остальные7-build snapshots остаются отдельным ранее просмотренным evidence; fresh8 Service/Upgrades/Tutorial ещё ожидаются. G3 audio/comprehension/fullnative Chrome/Edge/ВМ gates открыты.


## docs/TECHNICAL-SPEC.md

### G4 · текущий контракт и ограничения

Пользователь прямо разрешил следующий этап G4: техническую разработку кампании, сохранений, экономики и полного UI параллельно открытым ручным проверкам G3. Это согласованное исключение к последовательности gates, а не закрытие G3 или художественное утверждение аудио. Слуховое утверждение пользователя, объяснение затора с повтором и полная нативная Chrome/Edge-матрица остаются pending; финальная приёмка их не обходит. ВМ 4 ГБ по DEC-024 отложена до формальной проверки G5. Объём и исходные численные таблицы MVP не меняются.

Рабочий интеграционный договор — [G4-INTEGRATION-CONTRACT](G4-INTEGRATION-CONTRACT.md), аудит — [G4 SPEC-AUDIT](../outputs/G4-QA/SPEC-AUDIT.md). Затрагиваются существующие SCOPE/PROGRESS/ECON/ADVANCE/RETRY/PLAN/REPLAY-COMPLETED/DATA/SAVE-RECOVERY/UI/NAV требования. Новые ID/пороги не добавлены. Root одобрил technical authoring campaign-technical-v1 для реализации, но не подтвердил его баланс/проходимость. По DEC-029 пользователь явно подтвердил reload подготовки после оплаченной закупки: бюджет и запасы возвращаются к post-upgrade checkpoint до закупки; меню, команда, расстановка и желаемая корзина сохраняются, закупка подтверждается заново. Исходная цена/эффект upgrade остаются. Preparation и Running reload восстанавливают неоплаченный план без живых заказов/WIP/выручки текущей попытки. Это confirmed, не рабочее предположение; успешная кампания/закрытый результат сохраняются по своей фазе, а не теряются от этой политики активной попытки. Локальные G4 тесты и headless probe прошли; Web/итоговая приёмка ещё in progress, не blanket PASS.

### История локального checkpoint G4 до whole-UI restyle

[REPORT](../outputs/G4-QA/REPORT.md): EditMode 289/289 (8,3304 с), PlayMode 72/72 (7,759934 с), всего 361 PASS, без пропусков. 243 прежних проверки сохранены, добавлено 118 G4. [headless-campaign.json](../outputs/G4-QA/headless-campaign.json) — настоящий CampaignController/PlayableSession/kernel, файловое хранилище и Unity codec: complete=true, reloadMatches=true, открыты 6 рецептов. Выдачи по сменам 10/9/15/15/18/20, остатки 279/220/243/296/340/481. Конкретный план использует компактную расстановку, upgrades knife→training→assembly→burner и Аню+Тимура на 1–4, Аню+Соню на 5–6; ранняя стратегия проиграла 5-ю без изменения баланса. Это доказательство конкретной стратегии headless, не человеческого интереса/темпа или шести отрендеренных Web-смен.

[isolated-zones-scene.png](../outputs/G4-QA/isolated-zones-scene.png): production renderer на D3D, две комнаты/отдельные окна/два универсала/локальные запасы, поле 20×8. Реальный kernel/scene test проверил пути/подходы/продукты внутри своего цеха и выдачу обоими окнами. Это отдельная техническая fixture изолированных цехов, не замена основной кухни 5×4 м или новая карта кампании. Web build G4 и отдельный quota-failure build ещё проверяются; G4 целиком не закрыт.

### История технической базы 368 после whole-UI restyle

После whole-UI доработки получена новая техническая база: EditMode 290/290 + PlayMode 78/78 = 368 PASS, 0 skipped; 243 прежних + 125 G4. Проверены 120 layout-комбинаций реальных typed данных с 6 рецептами / 6 ингредиентами / 6 сотрудниками и 15 pressure-layout случаев с 9 заказами в рамках максимума сценария. Шестисменный headless probe повторён без изменения результата: выдачи 10/9/15/15/18/20, деньги 279/220/243/296/340/481. Сырые ticks добавлены, независимая QA-валидация продолжается. Это локальные технические доказательства; browser screenshots/fidelity, шесть отрендеренных Web-смен, публикация/HTTP нового build и настоящий quota/native-error profile пока ожидаются.

Фактическая UI-реализация: `UI/ReferenceArtwork.cs` (scoped IUiArtwork и десять импортированных PNG), `GamePanel.Reference.cs`, `ReferencePlanning.uxml` и USS; нативные wordmark/diorama, paper/primary-secondary/buttons, prep tabs/coin, illustrated cards/forecast/inspector/badges, service tickets/progress, result finance/delay bars и campaign/modals. `RecipeOption.Operations` — additive read-model metadata, не копия бизнес-правил. Source/copy provenance и отсутствие embed Windows fonts сами по себе не подтверждают визуальную читаемость. Ручные G3 gates/native Chrome/Edge/ВМ и полная приёмка остаются отдельными.

### История selection/panel-root checkpoint371 G4

Текущая автоматическая база: EditMode 292/292 + PlayMode 79/79 = 371 PASS, 0 failed/skipped; 243 прежних + 128 G4. Две независимые selection-регрессии подтверждают сохранение выбранных станции/повара до candidate.Execute в подготовке и next-plan editor, без добавления presentation selection в SaveDTO. Это исправляет реальную ошибку сброса на холодильник/Аню. Дополнительная input-регрессия воспроизводит source-defined cached-null panel-root fallback: world/null focus, четыре стрелки, Tab/настоящий UI/modal/Dispose; это REPLAY, не полный production InputForUI-provider тест.

[local-keyboard-panel-gap.json](../outputs/G4-QA/local-keyboard-panel-gap.json) фиксирует настоящий Web5 путь: world focus → null → native NAV target panelRoot → фокус Home. Новый guard для world-owned keyboard context прошёл replay; нативная Web6 проверка ещё выполняется. Production-provider проверка, не прошедшая hidden-Editor focus gate, сохранена в `work/diagnostics/g4-production-ui` и не включена в зелёный набор через skip; её отсутствие не скрывается как PASS.

Final Aux3 профиль на отдельном localhost реально вызвал native QuotaError; проверены Cancel/Retry/явный no-save consent/постоянный volatile indicator/reload. Свидетельства: [local-quota-console.json](../outputs/G4-QA/local-quota-console.json), [consent](../outputs/G4-QA/local-quota-consent.jpg), [no-save menu](../outputs/G4-QA/local-quota-volatile-menu.jpg), [reload](../outputs/G4-QA/local-quota-reload.jpg). Это отдельный storage-fault build, не доказательство fault поведения всех обычных браузеров или художественной приёмки. UI-полировка paid label/isolated UV/inspector backdrop прошла 135 layouts; финальные screenshots/browser campaign/public delivery ожидаются.

### История локального Web6/Web7 checkpoint 373

Текущая автоматическая база: 294 EditMode + 79 PlayMode = 373 PASS, 0 failed/skipped; 243 прежних + 130 G4. QA021 проверяет исправление скрытой Tutorial-паузы при Start с сохранённым прогрессом обучения 3/4. UI012 сначала честно нашёл progress bar за границей инспектора при small scale; исправлены только dense margins USS, затем полный Play 79/79 PASS без ослабления проверки. Последний headless probe исходного кода завершился exit0, все шесть смен/reload идентичны, итог 481.

Все шесть реальных Web6-смен: Delivered 10/9/15/15/18/20, деньги 279/220/243/296/340/481, все цели выполнены. [Независимое сравнение](../outputs/G4-QA/browser-campaign-headless-comparison.json) подтвердило field-by-field совпадение с headless; [browser results](../outputs/G4-QA/browser-campaign-results.json) и [финал кампании](../outputs/G4-QA/browser-campaign-complete.jpg) сохраняют наблюдаемые данные. [Аудит browser evidence](../outputs/G4-QA/browser-evidence-independent.json): полные FHD-прогоны без пауз 240 с, каждый 240/240 секундных bins ≥ 30 FPS, средний Unity render-loop FPS 236,68..239,90 на мощном хосте. Это не ВМ, не display-present и не вся память браузера/ОС/GPU.

[Нативная клавиатура Web6](../outputs/G4-QA/local-keyboard-native-validation.json) подтверждает пять последовательных клавиш/все четыре переносимые станции и сохранение selection. Это закрывает конкретный ранее обнаруженный panel-root gap на этом build, не полную Chrome/Edge/held/focus matrix и не Editor production-provider diagnostic. [Aux quota evidence](../outputs/G4-QA/local-quota-console.json) остаётся отдельной реальной storage-fault проверкой.

Последний normal Web7: 127 823 293 байт, 44,0385199 с, 0 warnings/errors, fault harness=false; локальная HTTP-проверка 11/11 bytes/MIME и GUID/build separation PASS. Это локальный build: публичный URL пока обслуживает прежний G3, публикация G4 ещё не выполнена. Web7 повтор шестой смены стартовал из checkpoint 340, закупка 123 → 217, все upgrades/план сохранены ([final-replay-start.json](../outputs/G4-QA/final-replay-start.json)); новый итог/no-accumulation пока ожидаются.



Последующее UI-уточнение: восемь FHD-снимков Web7 (включая Service) независимо просмотрены по HTML-основе; Upgrades/Tutorial ещё допроверяются. В промежуточном Menu snapshot найдена неточная контекстная фраза о невыбранных burger/soup; root исправил source на общий текст о горячем этапе, без изменения правил. Web7 сохраняется как проверяемый checkpoint; целевой Web8 и повтор затронутых UI-тестов ещё ожидаются.

### Web8 · текущая проверяемая доставка

373 PASS сохраняются: Edit 294 (18,0935214 с) и последний Play delivery-2 79/79 (12,9077436 с),0 skipped. UI011 проверяет generic menu caption; UI010 включает PreviousAttempt на 15 rich layouts и после scoped notice padding/margin/font12 fix проходит без ослабления. Это локальная техническая база, не пользовательское визуальное утверждение.

Web8 normal: 127 823 357 байт / 42,2533453 с / 0 warnings/errors, локальные 11/11 exact bytes / MIME / GUID/normal-fault isolation PASS; Pages push `1a9bfd747abb5319156eb28217e80b8c137d1403` выполнен. Публичная HTTP-проверка ещё идёт. [Web7 replay proof](../outputs/G4-QA/web7-replay-proof.json): 481→checkpoint 340→purchase 123→final 481, Delivered 20 / Lost 0 / Missed 0, previous attempt виден, revenue не накоплена. Это исторический Web7 до caption correction. Final8 replay стартовал, итог/performance ещё не объявлены.

Перепроверены actual8 [Menu](../outputs/G4-QA/final-ui-menu.jpg) и [Results](../outputs/G4-QA/final-ui-results.jpg): footer теперь говорит «Блюда с горячим этапом делят одну станцию», соответствуя выбранным Salad/Sandwich/Cheese-salad; Results с PreviousAttempt 481 и советом помещаются внутри панели. Остальные7-build snapshots остаются отдельным ранее просмотренным evidence; fresh8 Service/Upgrades/Tutorial ещё ожидаются. G3 audio/comprehension/fullnative Chrome/Edge/ВМ gates открыты.


## docs/G4-INTEGRATION-CONTRACT.md

### История локального checkpoint G4 до whole-UI restyle

[REPORT](../outputs/G4-QA/REPORT.md): EditMode 289/289 (8,3304 с), PlayMode 72/72 (7,759934 с), всего 361 PASS, без пропусков. 243 прежних проверки сохранены, добавлено 118 G4. [headless-campaign.json](../outputs/G4-QA/headless-campaign.json) — настоящий CampaignController/PlayableSession/kernel, файловое хранилище и Unity codec: complete=true, reloadMatches=true, открыты 6 рецептов. Выдачи по сменам 10/9/15/15/18/20, остатки 279/220/243/296/340/481. Конкретный план использует компактную расстановку, upgrades knife→training→assembly→burner и Аню+Тимура на 1–4, Аню+Соню на 5–6; ранняя стратегия проиграла 5-ю без изменения баланса. Это доказательство конкретной стратегии headless, не человеческого интереса/темпа или шести отрендеренных Web-смен.

[isolated-zones-scene.png](../outputs/G4-QA/isolated-zones-scene.png): production renderer на D3D, две комнаты/отдельные окна/два универсала/локальные запасы, поле 20×8. Реальный kernel/scene test проверил пути/подходы/продукты внутри своего цеха и выдачу обоими окнами. Это отдельная техническая fixture изолированных цехов, не замена основной кухни 5×4 м или новая карта кампании. Web build G4 и отдельный quota-failure build ещё проверяются; G4 целиком не закрыт.

### Whole-UI перенос утверждённой основы

По прямому запросу пользователя все экраны/окна/попапы продолжают утверждённый HTML-прототип: композиция, paper theme, арт/иконки, типографика, visual states и иерархия действий. Весь runtime остаётся нативным UI Toolkit в RHK.UI; историческая демонстрационная механика HTML не заменяет кампанию/сохранения/ростер. [UI-REFERENCE-AUDIT](../outputs/G4-QA/UI-REFERENCE-AUDIT.md) даёт поэкранную матрицу и проверку источников десяти подготовленных PNG. Их SHA/copy PASS не заменяет новую визуальную/браузерную приёмку и повтор затронутых тестов после restyle.

### История технической базы 368 после whole-UI restyle

После whole-UI доработки получена новая техническая база: EditMode 290/290 + PlayMode 78/78 = 368 PASS, 0 skipped; 243 прежних + 125 G4. Проверены 120 layout-комбинаций реальных typed данных с 6 рецептами / 6 ингредиентами / 6 сотрудниками и 15 pressure-layout случаев с 9 заказами в рамках максимума сценария. Шестисменный headless probe повторён без изменения результата: выдачи 10/9/15/15/18/20, деньги 279/220/243/296/340/481. Сырые ticks добавлены, независимая QA-валидация продолжается. Это локальные технические доказательства; browser screenshots/fidelity, шесть отрендеренных Web-смен, публикация/HTTP нового build и настоящий quota/native-error profile пока ожидаются.

Фактическая UI-реализация: `UI/ReferenceArtwork.cs` (scoped IUiArtwork и десять импортированных PNG), `GamePanel.Reference.cs`, `ReferencePlanning.uxml` и USS; нативные wordmark/diorama, paper/primary-secondary/buttons, prep tabs/coin, illustrated cards/forecast/inspector/badges, service tickets/progress, result finance/delay bars и campaign/modals. `RecipeOption.Operations` — additive read-model metadata, не копия бизнес-правил. Source/copy provenance и отсутствие embed Windows fonts сами по себе не подтверждают визуальную читаемость. Ручные G3 gates/native Chrome/Edge/ВМ и полная приёмка остаются отдельными.

### История selection/panel-root checkpoint371 G4

Текущая автоматическая база: EditMode 292/292 + PlayMode 79/79 = 371 PASS, 0 failed/skipped; 243 прежних + 128 G4. Две независимые selection-регрессии подтверждают сохранение выбранных станции/повара до candidate.Execute в подготовке и next-plan editor, без добавления presentation selection в SaveDTO. Это исправляет реальную ошибку сброса на холодильник/Аню. Дополнительная input-регрессия воспроизводит source-defined cached-null panel-root fallback: world/null focus, четыре стрелки, Tab/настоящий UI/modal/Dispose; это REPLAY, не полный production InputForUI-provider тест.

[local-keyboard-panel-gap.json](../outputs/G4-QA/local-keyboard-panel-gap.json) фиксирует настоящий Web5 путь: world focus → null → native NAV target panelRoot → фокус Home. Новый guard для world-owned keyboard context прошёл replay; нативная Web6 проверка ещё выполняется. Production-provider проверка, не прошедшая hidden-Editor focus gate, сохранена в `work/diagnostics/g4-production-ui` и не включена в зелёный набор через skip; её отсутствие не скрывается как PASS.

Final Aux3 профиль на отдельном localhost реально вызвал native QuotaError; проверены Cancel/Retry/явный no-save consent/постоянный volatile indicator/reload. Свидетельства: [local-quota-console.json](../outputs/G4-QA/local-quota-console.json), [consent](../outputs/G4-QA/local-quota-consent.jpg), [no-save menu](../outputs/G4-QA/local-quota-volatile-menu.jpg), [reload](../outputs/G4-QA/local-quota-reload.jpg). Это отдельный storage-fault build, не доказательство fault поведения всех обычных браузеров или художественной приёмки. UI-полировка paid label/isolated UV/inspector backdrop прошла 135 layouts; финальные screenshots/browser campaign/public delivery ожидаются.

### История локального Web6/Web7 checkpoint 373

Текущая автоматическая база: 294 EditMode + 79 PlayMode = 373 PASS, 0 failed/skipped; 243 прежних + 130 G4. QA021 проверяет исправление скрытой Tutorial-паузы при Start с сохранённым прогрессом обучения 3/4. UI012 сначала честно нашёл progress bar за границей инспектора при small scale; исправлены только dense margins USS, затем полный Play 79/79 PASS без ослабления проверки. Последний headless probe исходного кода завершился exit0, все шесть смен/reload идентичны, итог 481.

Все шесть реальных Web6-смен: Delivered 10/9/15/15/18/20, деньги 279/220/243/296/340/481, все цели выполнены. [Независимое сравнение](../outputs/G4-QA/browser-campaign-headless-comparison.json) подтвердило field-by-field совпадение с headless; [browser results](../outputs/G4-QA/browser-campaign-results.json) и [финал кампании](../outputs/G4-QA/browser-campaign-complete.jpg) сохраняют наблюдаемые данные. [Аудит browser evidence](../outputs/G4-QA/browser-evidence-independent.json): полные FHD-прогоны без пауз 240 с, каждый 240/240 секундных bins ≥ 30 FPS, средний Unity render-loop FPS 236,68..239,90 на мощном хосте. Это не ВМ, не display-present и не вся память браузера/ОС/GPU.

[Нативная клавиатура Web6](../outputs/G4-QA/local-keyboard-native-validation.json) подтверждает пять последовательных клавиш/все четыре переносимые станции и сохранение selection. Это закрывает конкретный ранее обнаруженный panel-root gap на этом build, не полную Chrome/Edge/held/focus matrix и не Editor production-provider diagnostic. [Aux quota evidence](../outputs/G4-QA/local-quota-console.json) остаётся отдельной реальной storage-fault проверкой.

Последний normal Web7: 127 823 293 байт, 44,0385199 с, 0 warnings/errors, fault harness=false; локальная HTTP-проверка 11/11 bytes/MIME и GUID/build separation PASS. Это локальный build: публичный URL пока обслуживает прежний G3, публикация G4 ещё не выполнена. Web7 повтор шестой смены стартовал из checkpoint 340, закупка 123 → 217, все upgrades/план сохранены ([final-replay-start.json](../outputs/G4-QA/final-replay-start.json)); новый итог/no-accumulation пока ожидаются.



Последующее UI-уточнение: восемь FHD-снимков Web7 (включая Service) независимо просмотрены по HTML-основе; Upgrades/Tutorial ещё допроверяются. В промежуточном Menu snapshot найдена неточная контекстная фраза о невыбранных burger/soup; root исправил source на общий текст о горячем этапе, без изменения правил. Web7 сохраняется как проверяемый checkpoint; целевой Web8 и повтор затронутых UI-тестов ещё ожидаются.

### Web8 · текущая проверяемая доставка

373 PASS сохраняются: Edit 294 (18,0935214 с) и последний Play delivery-2 79/79 (12,9077436 с),0 skipped. UI011 проверяет generic menu caption; UI010 включает PreviousAttempt на 15 rich layouts и после scoped notice padding/margin/font12 fix проходит без ослабления. Это локальная техническая база, не пользовательское визуальное утверждение.

Web8 normal: 127 823 357 байт / 42,2533453 с / 0 warnings/errors, локальные 11/11 exact bytes / MIME / GUID/normal-fault isolation PASS; Pages push `1a9bfd747abb5319156eb28217e80b8c137d1403` выполнен. Публичная HTTP-проверка ещё идёт. [Web7 replay proof](../outputs/G4-QA/web7-replay-proof.json): 481→checkpoint 340→purchase 123→final 481, Delivered 20 / Lost 0 / Missed 0, previous attempt виден, revenue не накоплена. Это исторический Web7 до caption correction. Final8 replay стартовал, итог/performance ещё не объявлены.

Перепроверены actual8 [Menu](../outputs/G4-QA/final-ui-menu.jpg) и [Results](../outputs/G4-QA/final-ui-results.jpg): footer теперь говорит «Блюда с горячим этапом делят одну станцию», соответствуя выбранным Salad/Sandwich/Cheese-salad; Results с PreviousAttempt 481 и советом помещаются внутри панели. Остальные7-build snapshots остаются отдельным ранее просмотренным evidence; fresh8 Service/Upgrades/Tutorial ещё ожидаются. G3 audio/comprehension/fullnative Chrome/Edge/ВМ gates открыты.


## outputs/G4-QA/SPEC-AUDIT.md

### История локального checkpoint G4 до whole-UI restyle

[REPORT](REPORT.md): EditMode 289/289 (8,3304 с), PlayMode 72/72 (7,759934 с), всего 361 PASS, без пропусков. 243 прежних проверки сохранены, добавлено 118 G4. [headless-campaign.json](headless-campaign.json) — настоящий CampaignController/PlayableSession/kernel, файловое хранилище и Unity codec: complete=true, reloadMatches=true, открыты 6 рецептов. Выдачи по сменам 10/9/15/15/18/20, остатки 279/220/243/296/340/481. Конкретный план использует компактную расстановку, upgrades knife→training→assembly→burner и Аню+Тимура на 1–4, Аню+Соню на 5–6; ранняя стратегия проиграла 5-ю без изменения баланса. Это доказательство конкретной стратегии headless, не человеческого интереса/темпа или шести отрендеренных Web-смен.

[isolated-zones-scene.png](isolated-zones-scene.png): production renderer на D3D, две комнаты/отдельные окна/два универсала/локальные запасы, поле 20×8. Реальный kernel/scene test проверил пути/подходы/продукты внутри своего цеха и выдачу обоими окнами. Это отдельная техническая fixture изолированных цехов, не замена основной кухни 5×4 м или новая карта кампании. Web build G4 и отдельный quota-failure build ещё проверяются; G4 целиком не закрыт.

### История технической базы 368 после whole-UI restyle

После whole-UI доработки получена новая техническая база: EditMode 290/290 + PlayMode 78/78 = 368 PASS, 0 skipped; 243 прежних + 125 G4. Проверены 120 layout-комбинаций реальных typed данных с 6 рецептами / 6 ингредиентами / 6 сотрудниками и 15 pressure-layout случаев с 9 заказами в рамках максимума сценария. Шестисменный headless probe повторён без изменения результата: выдачи 10/9/15/15/18/20, деньги 279/220/243/296/340/481. Сырые ticks добавлены, независимая QA-валидация продолжается. Это локальные технические доказательства; browser screenshots/fidelity, шесть отрендеренных Web-смен, публикация/HTTP нового build и настоящий quota/native-error profile пока ожидаются.

Фактическая UI-реализация: `UI/ReferenceArtwork.cs` (scoped IUiArtwork и десять импортированных PNG), `GamePanel.Reference.cs`, `ReferencePlanning.uxml` и USS; нативные wordmark/diorama, paper/primary-secondary/buttons, prep tabs/coin, illustrated cards/forecast/inspector/badges, service tickets/progress, result finance/delay bars и campaign/modals. `RecipeOption.Operations` — additive read-model metadata, не копия бизнес-правил. Source/copy provenance и отсутствие embed Windows fonts сами по себе не подтверждают визуальную читаемость. Ручные G3 gates/native Chrome/Edge/ВМ и полная приёмка остаются отдельными.

### История selection/panel-root checkpoint371 G4

Текущая автоматическая база: EditMode 292/292 + PlayMode 79/79 = 371 PASS, 0 failed/skipped; 243 прежних + 128 G4. Две независимые selection-регрессии подтверждают сохранение выбранных станции/повара до candidate.Execute в подготовке и next-plan editor, без добавления presentation selection в SaveDTO. Это исправляет реальную ошибку сброса на холодильник/Аню. Дополнительная input-регрессия воспроизводит source-defined cached-null panel-root fallback: world/null focus, четыре стрелки, Tab/настоящий UI/modal/Dispose; это REPLAY, не полный production InputForUI-provider тест.

[local-keyboard-panel-gap.json](local-keyboard-panel-gap.json) фиксирует настоящий Web5 путь: world focus → null → native NAV target panelRoot → фокус Home. Новый guard для world-owned keyboard context прошёл replay; нативная Web6 проверка ещё выполняется. Production-provider проверка, не прошедшая hidden-Editor focus gate, сохранена в `work/diagnostics/g4-production-ui` и не включена в зелёный набор через skip; её отсутствие не скрывается как PASS.

Final Aux3 профиль на отдельном localhost реально вызвал native QuotaError; проверены Cancel/Retry/явный no-save consent/постоянный volatile indicator/reload. Свидетельства: [local-quota-console.json](local-quota-console.json), [consent](local-quota-consent.jpg), [no-save menu](local-quota-volatile-menu.jpg), [reload](local-quota-reload.jpg). Это отдельный storage-fault build, не доказательство fault поведения всех обычных браузеров или художественной приёмки. UI-полировка paid label/isolated UV/inspector backdrop прошла 135 layouts; финальные screenshots/browser campaign/public delivery ожидаются.

### История локального Web6/Web7 checkpoint 373

Текущая автоматическая база: 294 EditMode + 79 PlayMode = 373 PASS, 0 failed/skipped; 243 прежних + 130 G4. QA021 проверяет исправление скрытой Tutorial-паузы при Start с сохранённым прогрессом обучения 3/4. UI012 сначала честно нашёл progress bar за границей инспектора при small scale; исправлены только dense margins USS, затем полный Play 79/79 PASS без ослабления проверки. Последний headless probe исходного кода завершился exit0, все шесть смен/reload идентичны, итог 481.

Все шесть реальных Web6-смен: Delivered 10/9/15/15/18/20, деньги 279/220/243/296/340/481, все цели выполнены. [Независимое сравнение](browser-campaign-headless-comparison.json) подтвердило field-by-field совпадение с headless; [browser results](browser-campaign-results.json) и [финал кампании](browser-campaign-complete.jpg) сохраняют наблюдаемые данные. [Аудит browser evidence](browser-evidence-independent.json): полные FHD-прогоны без пауз 240 с, каждый 240/240 секундных bins ≥ 30 FPS, средний Unity render-loop FPS 236,68..239,90 на мощном хосте. Это не ВМ, не display-present и не вся память браузера/ОС/GPU.

[Нативная клавиатура Web6](local-keyboard-native-validation.json) подтверждает пять последовательных клавиш/все четыре переносимые станции и сохранение selection. Это закрывает конкретный ранее обнаруженный panel-root gap на этом build, не полную Chrome/Edge/held/focus matrix и не Editor production-provider diagnostic. [Aux quota evidence](local-quota-console.json) остаётся отдельной реальной storage-fault проверкой.

Последний normal Web7: 127 823 293 байт, 44,0385199 с, 0 warnings/errors, fault harness=false; локальная HTTP-проверка 11/11 bytes/MIME и GUID/build separation PASS. Это локальный build: публичный URL пока обслуживает прежний G3, публикация G4 ещё не выполнена. Web7 повтор шестой смены стартовал из checkpoint 340, закупка 123 → 217, все upgrades/план сохранены ([final-replay-start.json](final-replay-start.json)); новый итог/no-accumulation пока ожидаются.



Последующее UI-уточнение: восемь FHD-снимков Web7 (включая Service) независимо просмотрены по HTML-основе; Upgrades/Tutorial ещё допроверяются. В промежуточном Menu snapshot найдена неточная контекстная фраза о невыбранных burger/soup; root исправил source на общий текст о горячем этапе, без изменения правил. Web7 сохраняется как проверяемый checkpoint; целевой Web8 и повтор затронутых UI-тестов ещё ожидаются.

### Web8 · текущая проверяемая доставка

373 PASS сохраняются: Edit 294 (18,0935214 с) и последний Play delivery-2 79/79 (12,9077436 с),0 skipped. UI011 проверяет generic menu caption; UI010 включает PreviousAttempt на 15 rich layouts и после scoped notice padding/margin/font12 fix проходит без ослабления. Это локальная техническая база, не пользовательское визуальное утверждение.

Web8 normal: 127 823 357 байт / 42,2533453 с / 0 warnings/errors, локальные 11/11 exact bytes / MIME / GUID/normal-fault isolation PASS; Pages push `1a9bfd747abb5319156eb28217e80b8c137d1403` выполнен. Публичная HTTP-проверка ещё идёт. [Web7 replay proof](web7-replay-proof.json): 481→checkpoint 340→purchase 123→final 481, Delivered 20 / Lost 0 / Missed 0, previous attempt виден, revenue не накоплена. Это исторический Web7 до caption correction. Final8 replay стартовал, итог/performance ещё не объявлены.

Перепроверены actual8 [Menu](final-ui-menu.jpg) и [Results](final-ui-results.jpg): footer теперь говорит «Блюда с горячим этапом делят одну станцию», соответствуя выбранным Salad/Sandwich/Cheese-salad; Results с PreviousAttempt 481 и советом помещаются внутри панели. Остальные7-build snapshots остаются отдельным ранее просмотренным evidence; fresh8 Service/Upgrades/Tutorial ещё ожидаются. G3 audio/comprehension/fullnative Chrome/Edge/ВМ gates открыты.


## outputs/G4-QA/UI-REFERENCE-AUDIT.md

### История технической базы 368 после whole-UI restyle

После whole-UI доработки получена новая техническая база: EditMode 290/290 + PlayMode 78/78 = 368 PASS, 0 skipped; 243 прежних + 125 G4. Проверены 120 layout-комбинаций реальных typed данных с 6 рецептами / 6 ингредиентами / 6 сотрудниками и 15 pressure-layout случаев с 9 заказами в рамках максимума сценария. Шестисменный headless probe повторён без изменения результата: выдачи 10/9/15/15/18/20, деньги 279/220/243/296/340/481. Сырые ticks добавлены, независимая QA-валидация продолжается. Это локальные технические доказательства; browser screenshots/fidelity, шесть отрендеренных Web-смен, публикация/HTTP нового build и настоящий quota/native-error profile пока ожидаются.

Фактическая UI-реализация: `UI/ReferenceArtwork.cs` (scoped IUiArtwork и десять импортированных PNG), `GamePanel.Reference.cs`, `ReferencePlanning.uxml` и USS; нативные wordmark/diorama, paper/primary-secondary/buttons, prep tabs/coin, illustrated cards/forecast/inspector/badges, service tickets/progress, result finance/delay bars и campaign/modals. `RecipeOption.Operations` — additive read-model metadata, не копия бизнес-правил. Source/copy provenance и отсутствие embed Windows fonts сами по себе не подтверждают визуальную читаемость. Ручные G3 gates/native Chrome/Edge/ВМ и полная приёмка остаются отдельными.

### История selection/panel-root checkpoint371 G4

Текущая автоматическая база: EditMode 292/292 + PlayMode 79/79 = 371 PASS, 0 failed/skipped; 243 прежних + 128 G4. Две независимые selection-регрессии подтверждают сохранение выбранных станции/повара до candidate.Execute в подготовке и next-plan editor, без добавления presentation selection в SaveDTO. Это исправляет реальную ошибку сброса на холодильник/Аню. Дополнительная input-регрессия воспроизводит source-defined cached-null panel-root fallback: world/null focus, четыре стрелки, Tab/настоящий UI/modal/Dispose; это REPLAY, не полный production InputForUI-provider тест.

[local-keyboard-panel-gap.json](local-keyboard-panel-gap.json) фиксирует настоящий Web5 путь: world focus → null → native NAV target panelRoot → фокус Home. Новый guard для world-owned keyboard context прошёл replay; нативная Web6 проверка ещё выполняется. Production-provider проверка, не прошедшая hidden-Editor focus gate, сохранена в `work/diagnostics/g4-production-ui` и не включена в зелёный набор через skip; её отсутствие не скрывается как PASS.

Final Aux3 профиль на отдельном localhost реально вызвал native QuotaError; проверены Cancel/Retry/явный no-save consent/постоянный volatile indicator/reload. Свидетельства: [local-quota-console.json](local-quota-console.json), [consent](local-quota-consent.jpg), [no-save menu](local-quota-volatile-menu.jpg), [reload](local-quota-reload.jpg). Это отдельный storage-fault build, не доказательство fault поведения всех обычных браузеров или художественной приёмки. UI-полировка paid label/isolated UV/inspector backdrop прошла 135 layouts; финальные screenshots/browser campaign/public delivery ожидаются.

### История локального Web6/Web7 checkpoint 373

Текущая автоматическая база: 294 EditMode + 79 PlayMode = 373 PASS, 0 failed/skipped; 243 прежних + 130 G4. QA021 проверяет исправление скрытой Tutorial-паузы при Start с сохранённым прогрессом обучения 3/4. UI012 сначала честно нашёл progress bar за границей инспектора при small scale; исправлены только dense margins USS, затем полный Play 79/79 PASS без ослабления проверки. Последний headless probe исходного кода завершился exit0, все шесть смен/reload идентичны, итог 481.

Все шесть реальных Web6-смен: Delivered 10/9/15/15/18/20, деньги 279/220/243/296/340/481, все цели выполнены. [Независимое сравнение](browser-campaign-headless-comparison.json) подтвердило field-by-field совпадение с headless; [browser results](browser-campaign-results.json) и [финал кампании](browser-campaign-complete.jpg) сохраняют наблюдаемые данные. [Аудит browser evidence](browser-evidence-independent.json): полные FHD-прогоны без пауз 240 с, каждый 240/240 секундных bins ≥ 30 FPS, средний Unity render-loop FPS 236,68..239,90 на мощном хосте. Это не ВМ, не display-present и не вся память браузера/ОС/GPU.

[Нативная клавиатура Web6](local-keyboard-native-validation.json) подтверждает пять последовательных клавиш/все четыре переносимые станции и сохранение selection. Это закрывает конкретный ранее обнаруженный panel-root gap на этом build, не полную Chrome/Edge/held/focus matrix и не Editor production-provider diagnostic. [Aux quota evidence](local-quota-console.json) остаётся отдельной реальной storage-fault проверкой.

Последний normal Web7: 127 823 293 байт, 44,0385199 с, 0 warnings/errors, fault harness=false; локальная HTTP-проверка 11/11 bytes/MIME и GUID/build separation PASS. Это локальный build: публичный URL пока обслуживает прежний G3, публикация G4 ещё не выполнена. Web7 повтор шестой смены стартовал из checkpoint 340, закупка 123 → 217, все upgrades/план сохранены ([final-replay-start.json](final-replay-start.json)); новый итог/no-accumulation пока ожидаются.

### Независимый визуальный просмотр Web7 · фактические границы

Просмотрены восемь FHD-снимков1920×1080: `final-ui-home/settings/results/campaign/menu/shopping/kitchen/service.jpg`. Home: wordmark/диорама/seal и cream/teal hierarchy; Menu:6illustrated recipe cards/tabs/forecast; Shopping:6ingredient rows/steppers/paid summary; Kitchen:scene/illustrated inspector/6fixed crew; Results:stars/finance/delay bars; Campaign:6illustrated cards; Settings:paper modal/настоящие controls; Service:dark HUD/illustrated tickets/patience bars/2crew/inspector progress. Основных выходов обязательных блоков за кадр на этих снимках не обнаружено; inspector bar Service находится внутри панели. Это проверка конкретных FHD-снимков, не всех разрешений/всех динамических состояний и не пользовательское художественное утверждение.

Upgrades и Tutorial ещё ожидаются на свежем сеансе. Menu footer в этом промежуточном Web7 неверно называл burger/soup при выбранных salad/sandwich/cheese-salad; root изменил только текст на «Блюда с горячим этапом делят одну станцию». Свежие UI-регрессии и целевой Web8 должны подтвердить этот исправленный вариант. Геймплейные числа/баланс не меняются.

### Web8 · текущая проверяемая доставка

373 PASS сохраняются: Edit 294 (18,0935214 с) и последний Play delivery-2 79/79 (12,9077436 с),0 skipped. UI011 проверяет generic menu caption; UI010 включает PreviousAttempt на 15 rich layouts и после scoped notice padding/margin/font12 fix проходит без ослабления. Это локальная техническая база, не пользовательское визуальное утверждение.

Web8 normal: 127 823 357 байт / 42,2533453 с / 0 warnings/errors, локальные 11/11 exact bytes / MIME / GUID/normal-fault isolation PASS; Pages push `1a9bfd747abb5319156eb28217e80b8c137d1403` выполнен. Публичная HTTP-проверка ещё идёт. [Web7 replay proof](web7-replay-proof.json): 481→checkpoint 340→purchase 123→final 481, Delivered 20 / Lost 0 / Missed 0, previous attempt виден, revenue не накоплена. Это исторический Web7 до caption correction. Final8 replay стартовал, итог/performance ещё не объявлены.

Перепроверены actual8 [Menu](final-ui-menu.jpg) и [Results](final-ui-results.jpg): footer теперь говорит «Блюда с горячим этапом делят одну станцию», соответствуя выбранным Salad/Sandwich/Cheese-salad; Results с PreviousAttempt 481 и советом помещаются внутри панели. Остальные7-build snapshots остаются отдельным ранее просмотренным evidence; fresh8 Service/Upgrades/Tutorial ещё ожидаются. G3 audio/comprehension/fullnative Chrome/Edge/ВМ gates открыты.
