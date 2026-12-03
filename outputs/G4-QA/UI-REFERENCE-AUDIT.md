# Историческая G4 сверка до точной коррекции композиции UI

Этот аудит сохранён как история прежнего Web8: общие art/палитра и техническая видимость данных не доказывают точного совпадения HTML-композиции. Актуальная коррекция: [новый полный сравнительный отчёт](../UI-FIDELITY-QA/README.md).

3 декабря 2026. **Исторический статус: native whole-UI перенос выполнен и десять актуальных FHD-снимков Web8 независимо просмотрены.** Автоматическая база 373 PASS, шесть browser-смен и точный final8 replay подтверждены. Компоненты/иллюстрации/бумажная тема/иерархия и controls узнаваемо следуют утверждённому HTML; фактическое покрытие и ограничения ниже. Это scoped implementation comparison, не user artistic approval/audio/полная responsive/native browser matrix. Runtime/ассеты/tests аудитор не менял.

## 1. Источники и приоритет

- Утверждённая живая структура/оформление: `outputs/ui-prototype/app.js`, `styles.css`, `index.html`; весь набор страниц home/menu/shopping/layout/shift/results/upgrades/campaign и Settings/tutorial.
- Актуальный визуальный снимок кухни: `preview-flush-wall-hatch.jpg`; размещение — `grid-config.json` v6 и socket rev4. `preview-compact-layout.jpg` годится для компоновки, но показывает более старую геометрию выдачи; её возвращать нельзя.
- `preview-shift.jpg` — исторический снимок: прежние dropdown ролей и старое окно не являются целевым поведением/геометрией. Фиксированный ростер и существующие две модели определяют текущий UI.
- Генерированные `visual-kit-v1/ui/*.png` — арт-направление, не экранный runtime и не замена живой разметки. Текст/цены/карточки/прогресс остаются настоящими Toolkit-элементами.
- Механика — актуальные GDD/ТЗ, включая DEC-029. Исторический HTML не авторизует экранный picker/debug results, роль вместо человека, фиктивный спрос, menu-free live reorder, произвольный rollback или повторную оплату.

Проверены исходники `UI/GamePanel.cs`, partial campaign panel, UXML/USS; исходные G4 снимки `local-menu-first.jpg` и `local-placement-first.jpg`. Эти снимки относятся к состоянию **до текущей доработки reference UI**; их нельзя выдавать за её финальный результат. Просмотрены также утверждённые reference layout/upgrades/shift и исходный atlas dishes.

## 2. Главный вывод до доработки

Функциональный Toolkit scaffold использовал плоский кремовый фон, зелёные одинаковые кнопки, текстовые карточки и generic заголовки. Утверждённый HTML имеет выраженную визуальную систему: бумага/слоистые рамки, тёплая текстура, мягкие тени, разные primary/secondary действия, иллюстрации предметов/блюд, line icons, латунные pin/coin детали, ясную композицию каждой страницы. Поэтому прежние функциональные 361 тест и headless campaign не подтверждали faithful whole-UI перенос.

На исходном `local-placement-first.jpg` также виден обрезанный верхний eyebrow/condition. В текущем USS header уже получил auto/min-height96 и flex-shrink0: это положительная source-правка, но новый screenshot/reflow test всё равно обязателен. Прятать проблему overflow clip/hidden нельзя.

## 3. Сверка по экранам

| Экран | Признаки утверждённого UI | Расхождение scaffold / требуемый перенос |
|---|---|---|
| Общее оформление | Paper фон/фактура, cream/cocoa/teal/terracotta/brass, мягкая обводка и вторичный контур, rounded corners; primary teal, secondary cream | Одни плоские зелёные buttons не передают иерархию. Нужны reusable классы/компоненты; disabled/selected/focus различаются помимо цвета |
| Главное меню | Двухчастная композиция: wordmark слева, призыв/действия/мета; справа уютная кухонная диорама и seal | В исходном G4 только центрированная текстовая панель с двумя кнопками. Перенести wordmark, сцену/картинку-диораму, действие кампании/настройки, primary Continue при наличии валидного save |
| Шапка подготовки | «Главное меню», eyebrow смены, крупное название; справа tabs1/2/3 с активным состоянием и coin chip | Generic header+цифра бюджета без чипа и prep tabs не faithful. Tabs вызывают только валидные прикладные переходы; не debug навигация |
| Меню | Большая paper-панель, сетка3×2 карточек с блюдом/ценой/операциями/выбором; справа прогноз/нагрузка общей плиты/подсказка | Текстовые карточки без art/иконок и отдельной сводки теряют основу. Прогноз отображает реальные seeded counts, не старый arbitrary demand percent. Закрытые рецепты видны как locked |
| Закупка | Строки с ingredient art/именем/ценой, stepper, количество/итог; справа заказ/бюджет/прогноз и основной CTA | Перенести осмысленные колонки и сумму/остаток, illustrated rows, ясный paid/draft статус. Grid из generic text+IntegerField не равен макету; поля остаются настоящими и валидируемыми |
| Кухня | Room-stage с округлой рамкой/светлым фоном, компактный paper inspector с изображением станции, названием/размером/поворотом/вердиктом/легендой; ниже все 6 людей | Сцена может оставаться реальной3D, но UI frame/inspector/роль каждого блока переносится. Добавить station preview, skill badges и явный checkbox выбора/снятия; не превратить всю страницу в бесконечный текст |
| Смена | Отдельный service HUD, время/coin/Delivered/Lost; справа tickets с блюдом/текущим этапом/терпением/progress/priority pin; снизу два выбранных человека | Простая строка HUD и плоские order rows теряют визуальную обратную связь. Нужны progress и читаемая ticket-композиция, selected/priority, warning/red + цифра/значок. Никаких live role dropdown |
| Результат | Paper hero с целью/звёздами/итогом; слева выровненные finance rows, справа анализ с bars и советом; нижние CTA | Text dump всех значений не faithful. Bars и совет выводятся из настоящего отчёта, а не копируются56/28/16%. Закупка/consumed показаны раздельно, повторный результат не суммируется |
| Улучшения | Верхняя объясняющая paper-панель, illustrated2×2 cards с radio/installed, отдельный skip, checkout/остаток/предупреждение и primary confirm | Нужны иллюстрации, эффекты, наглядная цена и selected/owned/disabled. Сохраняются максимум1, реальный минимум1порции и warning4порций, никакого старого pay-on-select |
| Кампания/финал | Шесть карточек с номером/миниатюрой/задачей/числом заказов/состоянием/звёздами | Визуальный список переносится, но не произвольный запуск исторической смены. Completed/current/locked определяются текущей кампанией; шестая заканчивает цикл, не открывает7 |
| Settings | Центрированная paper modal, hierarchy заголовка, slider/проценты/scale/доступность, очевидное закрытие | Оформить в той же системе и настоящими controls. Не возвращать HTML-закрытие modal как автоматический refund/restart; Settings владеет только своей паузой |
| Tutorial | Центрированная тёплая paper-подсказка с brass знаком/этапом, большим заголовком, коротким текстом, keycap/primary/skip | Tutorial8 остаётся отдельной причиной паузы; закрытие снимает только её. Стиль не должен скрывать действия/фокус или превратить подсказку в технический debug текст |
| Loading/recovery | Новые G4 окна визуально продолжают paper/token/button систему | HTML не содержал полный save-recovery; это не основание рисовать отдельный чужой стиль. Настоящие progress/error/retry/cancel/backup/no-save и ownership сохраняются |

## 4. Конкретные ассеты и mappings

| Источник относительно `outputs/visual-kit-v1/` | Реальное устройство | Использование |
|---|---|---|
| `ui-elements/27-title-wordmark.png` | RGBA1774×887 | Wordmark home; сохранить пропорции/alpha, не заменить обычным текстом «Шеф смены» |
| `icons/20-dishes.png` | RGBA1536×1024,3×2 ячейки512×512 | salad/burger/soup, затем sandwich/stew/cheese-salad; карточки меню/tickets |
| `icons/21-ingredients.png` | RGBA1536×1024,3×2 | Ingredient icons; индексы сверять по ingredients массива app.js, не по алфавиту enum |
| `icons/28-upgrade-icons.png` | RGBA2172×724,4 горизонтальных области543×724 | knife/burner/assembly/training. Это не четыре квадратных crop543×543; последний CSS использует `background-size:400% auto` |
| `characters/26-staff-portraits.png` | RGBA1774×887,2×1 | Два визуальных архетипа в service cards; это не новые модели/шесть уникальных лиц |
| `equipment/12-fridge.png`..`16-serving-hatch.png` и текущие modular previews | Отдельные предметы | Station inspector. Старый hatch с лампой в equipment исходнике не использовать как актуальную геометрию; предпочтителен preview rev4 |
| `ui-elements/22-ui-skin.png` | Арт-reference sheet | Направление рамки/панели; не готовая нарезанная skin и не bitmap всего интерфейса |

HTML line icons определены путями `app.js` (`paths`, viewBox24×24), CSS stroke1.8/currentColor/round caps. Переносить единой иконографикой в Toolkit (vector/подготовленные asset equivalents), не смешивать случайные emoji с разными платформенными шрифтами. Coin/clock/knife/pot/plate/pin/check/lock/gear/star/reset/play/pause — функциональные подсказки, а не только декор.

CSS HTML использует Trebuchet MS / Segoe UI fallback, а `design-tokens.json` требует читаемый rounded Cyrillic sans с выбранной лицензией. В источниках, проверенных до restyle, отдельного UI-font asset не было. Выбор доступного лицензированного кириллического font и его license фиксируется реализацией; наличие Windows font не является доказательством права embed. Не выдавать невыбранное семейство за ранее утверждённое.

Фактические CSS tokens (первый :root): paper#F8E9CD, paper-light#FFF7E7, ink#493326, muted#806852, teal#416E64, terracotta#B96547, gold#DDA94C, line#D5B68B. `design-tokens.json` помечен design targets, не измеренные цвета; разные оттенки следует согласовать единым theme, а не случайными hardcoded цветами в каждой UXML. Desktop reference: body16, secondary14, buttons18, section24, title32 как иерархия; адаптация не должна свести всё к text12/buttons33px. HTML primary target обычно46px, token minimum44px.

USS не обязан поддерживать CSS gradients/shadows/grid буквально. Допустимы Toolkit layers, sliced panel art и flex layout для эквивалентного вида, но нельзя объявить отсутствие CSS-фич оправданием полностью плоского scaffold. Текст, hit targets, live progress и controls остаются нативными.

## 5. Поведенческие guards, которые оформление не меняет

### Фактическое происхождение подготовленного Unity art

Root скопировал десять существующих PNG в `game/Assets/RushHourKitchen/UI/Resources/UIReference/`; manifest — `provenance.json`. Независимый [provenance audit](ui-reference-provenance-audit.json) подтвердил 10/10: source SHA = manifest SHA = Unity-copy SHA. Ключи: TitleWordmark/Dishes/Ingredients/Upgrades/Status/HomePreview/Fridge/Prep/Stove/Assembly. Суммарный размер PNG — 13 683 215 байт; это размер файлов, не Unity/Web RAM. HomePreview визуально сверён: текущая выдача без лампы в стене. Проверка копий не подтверждает Unity texture import, корректный atlas crop, реальную загрузку в Web или целостность screen composition.

В этих десяти PNG нет двухпортретного `characters/26-staff-portraits.png`; если service cards используют эти портреты, требуется отдельная запись provenance существующего исходника. Новые лица/3D-модели не требуются. Полный интерфейс не обязан использовать неактуальный hatch equipment art с лампой; геометрия rev4 имеет приоритет.

Независимый [no-loss audit](ui-reference-no-loss.json): 88 существующих REQ, 88 AC, 44 DEC, ни одной утраченной REQ/AC/DEC; все 27 числовых строк GDD сохранены. Единственное новое решение против старого git baseline — прямой ответ пользователя DEC-029, если его ещё не было в baseline. Canonical GDD/ТЗ и outputs-копии байтово идентичны; при следующих правках аудит запускается заново. Это документальная целостность, не утверждение отсутствия неизвестных багов.

### Неизменные правила взаимодействия

- Номер текущей смены, прогноз, деньги, выбор команды, звёзды и задержки берутся из реального read model; static examples HTML не импортируются как данные.
- Primary/secondary/selected не меняют command routing. Одно действие — одна команда; UI/fields/modal/pending/drag выше камеры. Tab focus/Space не запускают одновременно button и pause.
- Clipboard screenshot и layer-картинка не должны становиться сплошным UI, перекрывающим сцену или выдающим ложный world hit-test. Декоративные слои picking Ignore, interactive blocks отмечены корректно.
- MainMenu/Continue/NewGame/retry/save guards сохраняют DEC-029 и двухфазные scopes; закрытие окна не снимает чужую паузу. Не использовать художественный restyle как повод отключить recovery/no-save badge.
- Весь нужный UI виден на целевых desktop размерах без скролла/обрезки: меню, закупка, кухня+инспектор+6 людей+CTA, service tickets, результаты и upgrades. Небольшой atlas preview не оправдывает исчезновение объяснений/фокуса.

## 6. Приёмка после доработки

Нужны новые screenshots одной версии build для home/menu/shopping/kitchen/service/results/upgrades/campaign/Settings/tutorial/loading/recovery. Прямая сверка по матрице выше на1366×768 и1280×720/FHD; UI scale отдельно в доступном диапазоне. Изменяемый текст/много заказов/длинное имя/пауза/ошибка сохранения не должны прятать данные. Не принимать одно зелёное style-source наличие за визуальный PASS.

Повторить затронутые реальные Toolkit/input/scope/recovery тесты и Web smoke; пути к иллюстрациям/fonts проверяются в build и GitHub Pages, не только Editor. Старые361tests относятся к предыдущей функциональной базе, новый результат публикует QA. Если новый art импортирован в Resources, подтвердить размер/память/читабельность, не считать добавленные PNG бесплатными по Web RAM.

Manual gates G3, audio listening, full native Chrome/Edge и VM остаются открыты до собственных доказательств. Этот аудит не утверждает художественный набор от имени пользователя и не инициирует выключение компьютера; завершение/сохранение/публикация/выключение координируются root.

## 7. Метод проверки

Применена read-only сверка текущих исходников, metadata размеров PNG и визуальный просмотр перечисленных локальных файлов. Руководства modern-web-guidance `css-layout`/`responsive-design` просмотрены для принципов responsive/overflow; их DOM/CSS APIs в Unity не переносились. Проверка не изменяла runtime, ассеты или тесты. Итоговая поэкранная FHD-сверка выполнена в указанной ниже области; пользовательская художественная/полная platform-приёмка не объявлена.

### Финальная техническая проверка G4 · опубликованный Web8

Автотесты: 294 EditMode (18,0935214 с) + 79 PlayMode delivery-2 (12,9077436 с) = 373 PASS, 0 failed/skipped; 243 прежних + 130 G4. UI011 проверяет generic menu caption; UI010 включает rich Results с PreviousAttempt на 15 layouts. Честно обнаруженные overflow на scale 1.05 и hidden Tutorial-pause исправлены и проверены без ослабления тестов. Исходные recipe/time/economy/count/goal таблицы не изменены.

Шесть реально отрендеренных Web6-смен: Delivered 10/9/15/15/18/20, остатки 279/220/243/296/340/481, все цели выполнены. [Независимое browser/headless сравнение](browser-campaign-headless-comparison.json) и [browser evidence audit](browser-evidence-independent.json) подтверждают конкретную стратегию; полные 240 с FHD-прогоны имеют 240/240 секундных bins ≥ 30 FPS. Targeted native keyboard Web6/selection и production isolated 20×8 scene с двумя локальными цепочками подтверждены отдельно, без замены всей browser matrix.

Точный опубликованный Web8: GUID `9d593f82a0df468d854aad76edee4245`, 127 823 357 байт, 42,2533453 с сборки, 0 warnings/errors, normal fault-harness=false. [Публичный HTTP/SHA/MIME](public-delivery.json) — 11/11 PASS, GitHub Pages `1a9bfd747abb5319156eb28217e80b8c137d1403`, [игра](https://bewreks.github.io/rush-hour-kitchen/). [Final8 replay proof](final8-replay-proof.json), [независимая сверка](final8-replay-independent.json), [результат](final8-replay-results.jpg): attempt 8, шестая смена 20/14, 481 → checkpoint 340 → purchase 123 / paid 217 → result 481. Выручка не накапливается; прежний план/улучшения сохранены.

[Final8 performance audit](final8-performance-audit.json) и [QA validation](final8-performance-qa-validation.json): 57 196 кадров за 240,012 с, среднее 238,304751 FPS Unity render-loop, 240/240 bins ≥ 30 FPS, 1920×1080/uninterrupted. Это текущий мощный хост/engine-loop, не hardware display-present, не вся память браузера/ОС/GPU и не формальная ВМ 4 ГБ. Прежние журналы Web1/Web6/Web7 — история других build, не подмена точного опубликованного sample.

[Partial Tutorial browser proof](partial-tutorial-browser-proof.json): hints dismiss 0/3 без Skip, реальная первая смена 7/6/3 Lost/205, затем skip-upgrade/ConfirmAdvance, закупка 113 → paid 92, Start2 timer 240 → 217 → 210 / 1 выдача / 106 денег, ManualPause без modal. Это проверяет реальный переход с незавершённым tutorial и отсутствие скрытой паузы; не новый шестисменный прогон на этом origin. [Aux3 quota evidence](local-quota-console.json) подтверждает настоящий native QuotaError с Cancel/Retry/явным no-save consent/reload на отдельном localhost профиле.

Независимо просмотрены все десять actual8 FHD screenshots `final-ui-home/settings/menu/shopping/kitchen/service/results/campaign/upgrades/tutorial.jpg`: paper/art/icon/button hierarchy, обязательные данные/действия/модалки находятся в кадре. Generic menu footer исправлен; Results с PreviousAttempt помещается в панели; все четыре upgrade atlas regions чистые и пропорциональные. Это проверка конкретных 1920×1080 снимков; 135 автоматических layout/pressure cases расширяют техническое покрытие, но не заменяют пользовательское художественное утверждение/полную платформенную матрицу. [UI-reference audit](UI-REFERENCE-AUDIT.md).

Открытые gates: слуховое утверждение пользователя, объяснение затора/самостоятельный улучшенный повтор, полная native Chrome/Edge/held-focus матрица, формальная ВМ 4 ГБ/G5 и измерение содержательности человеком. Прямое разрешение технического G4 не отменяет их. Ни полного отсутствия неизвестных багов, ни окончательной пользовательской приёмки всей игры не заявлено. Последний public UI smoke точного Web8 PASS; фактическая область описана ниже, новых features/правил не добавлено.

Промежуточные документальные статусы/ожидания до Web8 сохранены в [DOCUMENT-STATUS-HISTORY](DOCUMENT-STATUS-HISTORY.md); нормативные правила/ID/численные таблицы остаются в текущих GDD/ТЗ.

Дополнительный source-контракт: IUiArtwork/ReferenceArtwork — заменяемый UI-only Resources bootstrap с десятью исходными PNG и provenance; это не обещание праздничного UI набора. CONTENT-002..004 не требуют отдельного Addressables slot для каждого статичного PNG: если конкретный UI art становится profile-specific, он подключается semantic slot/Addressables/loader/owned lease с default missing-entry fallback и явной ошибкой load, а не молчаливым Resources catch. Новогодние/хэллоуинские модели/календарь/CDN не объявлены готовыми.


Публичная UI-проверка точного Web8 — [public-browser-smoke.json](public-browser-smoke.json), PASS: HTTPS Home → NewCampaign → Menu → Forecast 67 / Pay 220 → 153 → Kitchen (все 6 поваров/grid/inspector) → Tutorial и Settings open/close. Reload оплаченной подготовки вернул Home 220; Continue → Menu → Shopping восстановил unpaid cart 67, stock 0 и сохранённые количества 1/3/0/6/3/10 по порядку строк отчёта. Это фактическая DEC-029 проверка, без второго списания. Хэшированные loader/framework на реальном URL проверены; warnings/errors пусты для этого конкретного smoke. Свидетельства: `public-ui-home/menu/shopping/kitchen/settings.jpg`, `public-preparation-reloaded.jpg`. Это не полная Chrome/Edge/focus/held matrix и не слуховое утверждение пользователя.
