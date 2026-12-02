# G3 — независимый QA интеграции

**Автоматические проверки: 243/243 PASS. G3 целиком ещё не закрыт.**

3 декабря 2026 root последовательно выполнил проверки в Unity 6000.3.24f1: EditMode **184/184** (7,827 с), PlayMode **59/59** (6,761 с), без failed/skipped. QA независимо прочитал свежие XML. Прежние 178 проверок сохранены; новых G3 — 65. Основание: ТЗ 0.7, GDD 0.27, CONTROLS и утверждённый HTML-референс. Это срез одной смены.

## Свидетельства

| Файл | Подтверждённый результат |
|---|---|
| `editmode-results.xml` | 184/184 PASS |
| `playmode-results.xml` | 59/59 PASS, включая INPUT006, WORLD001, SCOPE003, AUDIO006, WORLD005, UI_INPUT001 |
| `headless-integration.json` | Реальный PlayableSession: 2400 тиков, спрос 10, выдано 7, потеряно 3, упущено 0, деньги 205. Цель 6 выполнена |
| `audio-import.json` | Фактический импорт 43 клипов; техническая проверка, без слухового утверждения |
| `web-build-report.json` | Web3: Succeeded, 0 errors/warnings, 113671642 байт, 34,612 с; сцена G3Kitchen.unity |
| `public-delivery.json` | Web3: 11/11 файлов HTTP 200, правильные MIME, без Content-Encoding, SHA256 совпадает с локальными файлами; сумма 113671642 байт |
| `pages-publication.json` | GitHub Pages commit `5b687a500da63dfd74aa87331b66e792e8cfa0d3` |
| `public-performance.json` / `public-performance-validation.json` | Полный public raw journal; независимый пересчёт PASS_WITH_ROUNDING_NOTE, детали ниже |
| `public-browser-smoke.json` | Public full shift, retry, настройки, главное меню и warm reload; warning/error logs пусты |
| `host-context.json` | Ryzen 7 7800X3D, RTX 4070 Ti SUPER, 33,44 ГБ RAM; рабочий ПК, не формальная ВМ |

Финансы probe: **220 − 67 закупка + 108 выручка − 50 фиксированные расходы − 6 штрафы = 205**. Повтор с другой разбивкой elapsed даёт идентичный результат:
`f73a56b810e8fa2a98e76604b732e9d2ae7076d19c0c9f2d241942792ec021cb`.

Это настоящий application/kernel probe. Производительность отрисованной сцены и понимание игрока из него не выводятся. Отрицательные тесты намеренно проверяют отказы и ожидаемые исключения; PASS не означает отсутствие любых строк Exception в логах.

## REQ/AC → исполненные проверки

| Требования | Тесты и независимый наблюдаемый результат |
|---|---|
| UI-001/002/006, ARCH-002/003 | **G3_UI_001..008**: настоящий UXML/USS + UIDocument, независимый read model без симуляции; типизированные команды, 10 циклов presenter lifecycle. Старые кнопки повторно присоединяются к panel перед native NavigationSubmit: удалённый callback не оживает; старый источник не перезаписывает новый HUD |
| MENU/SHOP/STAFF/START/PLAN/CART-EDIT | **G3_SESSION_001..008**: неполные draft меню/команды не заменяют подтверждённое состояние; ограничения фаз/старта, однократная покупка и возврат, preview/commit, MainMenu/Settings/Focus, retry. Замороженный прогноз seed1: 6 салатов + 3 бургера + 1 суп → 10 овощей, 6 зелени, 3 булки, 3 мяса, 1 бульон; цена 67. Повтор прогноза после оплаченной корзины не считает возвращённую покупку переносимым запасом |
| PLACE001..004, INPUT001, UI005 | **G3_RESET_001..004** (7 случаев): атомарная замена всей расстановки, полный rollback, проверки фазы, ID, вида, цеха и фиксированной выдачи. **G3_INPUT_001..008**: смещение захвата, точный anchor preview, отказ красной позиции без изменения anchor/денег; UI/outside cancel без Place; R/Shift+R, удержание, поля, модификаторы, отмена и Dispose |
| CAMERA001/CAMERA-INPUT001 | Настоящий router с официальной Input System device fixture: UI/модальное окно/перенос приоритетнее камеры; release переноса не пропускает wheel/RMB, панорамирование требует нового нажатия после отмены. Это не подмена native browser gesture приёмки |
| SETTINGS001/FOCUS001/INV008 | Session и настоящие UI settings: независимые Manual/Settings/Focus; Resume при Settings не снимает причины. MainMenu сохраняет attempt и Manual; Continue не снимает её. Таймер не догоняет wall time |
| TASK/NAV/MOVE/TIME, HATCH001/002 | **G3_COORD_001..006** (15 случаев): оси импорта, 80 клеток roundtrip, off-floor, 4 поворота, socket ревизии 4. **G3_WORLD_001..005**: реальные renderer bounds, выдача вне ряда пола, стрелки внутри целого подхода, ray/hit-test, физический progress 50/100, root motion выключен. Источник бросает исключение при попытке renderer вызвать simulation command/Advance |
| PRIORITY/MENU-CLOSE/REPORT | Реальные service/results карточки с независимым read model, удалённая строка заказа не шлёт приоритет; данные берутся из ShiftSnapshot. Экономика, отмены, закрытие меню и исторический report также защищены сохранёнными G2-тестами |
| ARCH004/INV010, RETRY, UI-NAV/UI-LOAD | **G3_SCOPE_001..003**: настоящие App → Campaign → Shift/GameLoop; 10 retry уничтожают прежние world/UI/input/session; отменённая загрузка с поздним завершением не оживляет Campaign. Реальный authoring fault fridge=null сохраняет старые refs/attempt/UI/world/audio при failed NewCampaign/Retry. Старый attached UI работает через native Submit; кандидат очищен; восстановление prefab разрешает успешный retry |
| AUDIO и владение адаптера | **G3_AUDIO_001..006**: дедупликация журнала, generation/stale attempt, critical строго <100 тиков, отсутствие влияния на бизнес-данные, Dispose, объединение native focus и business pause. **GameAudioPlayerTests**, 4 случая: настоящие AudioSources/Mixer и 43 owned fake leases; partial failure/cancel/late completion, раздельный mute, cooldown/варианты/ёмкость пула. Подавленный cue не продвигает вариант |
| UI/input ownership | **G3_UI_INPUT_001**: реальный Input System Space edge от тестового Keyboard + attached native Start submit → Service в том же update без второго Pause; новое нажатие следующего кадра вызывает TogglePause. Это explicit UI consumption integration, не доказательство OS/provider ordering |
| QA/регрессия | Все прежние 178 тестов включены, total 243. Probe подтверждает одинаковый итог при другой разбивке elapsed; сценовый FPS этим не проверяется |

AT_ARCH_003 расширен только точным allowlist чистых value contracts из application read model: UI → Kitchen/Orders/Staff.Contracts, Input → Kitchen/Staff.Contracts, Presentation → Kitchen/Orders/Staff.Contracts, Audio → Content/Kitchen/Orders.Contracts. Запрет concrete implementation, других адаптеров, VContainer вне Bootstrap, циклов, Unity/DI в pure-модулях сохранён.

## Дефекты и верификация

| ID | Найденное нарушение | Исправление и проверка |
|---|---|---|
| G3-QA-001 | Digit2 не выбирал повара. Контролы Input System 1.20 называются `1`/`2`, runtime использовал `digit1`/`digit2` | Пути `/1`, `/2`; INPUT006 проверяет Digit2 → Тимур и Digit1 → Аня. Фактический PASS, ожидания не ослаблены |
| G3-QA-002 | Горизонтальная глубина холодильника 1,799902 м вместо 1 м: высота FBX оказалась на Z после overwrite импортированного root rotation | Нейтральный логический wrapper сохраняет родную basis child для оборудования/поваров. WORLD001 PASS для всех переносимых станций/4 поворотов и выдачи в стене. Допуск 0,012 м сохранён |
| G3-QA-003 | Старый scope уничтожался до успешной подготовки замены | Две фазы: candidate Prepare → commit/Activate. Недеструктивный IRetryCandidateSource сохраняет старый kernel; прежний CreateRetry сохраняет свою семантику. Реальный fault case SCOPE003 PASS, включая native UI и отсутствие StopOldAudio от неактивного кандидата |
| G3-QA-004 | В Web1 green/red grid скрывался полом: верх настоящей плитки 0,0175 м, overlay 0,015 м | Overlay поднят. WORLD005 измеряет поверхность настоящего imported room через MeshCollider/ray и требует clearance >1 мм. PASS; константа исправления в ожидании не зеркалится. Визуальный Web2 подтверждён screenshot local-kitchen.jpg |
| G3-QA-005 | После Start фокус оставался на Home; новое Space не включало паузу | Диагностика доказала attached Home и gate captured при настоящем Pause edge/value1. World focus proxy + NavigationSubmit frame latch. Rerun: same-frame captured, следующий кадр свободен и новое Space работает. UI_INPUT001 PASS с обоими исходными ожиданиями |

AUDIO006 также фактически подтверждает duck при потере native focus в подготовке, сохранение его при repaint, снятие после возвращения в подготовку и сохранение sticky Focus в смене до Resume. Поздний callback disposed observer не трогает новый audio.

WORLD003 с настоящей G3-камерой (-7,9,10), lookAt (0,0.65,0), ortho 3.5 и cropped viewport выбирает крышу холодильника даже при off-floor plane hit. Наблюдение Web1 «roof click» пока не объявлено дефектом ray: цепочка реального UI/input проверяется отдельно. Web1 также обнаружил белый текст выбранных поваров на светлом фоне; stylesheet исправлен; QA независимо просмотрел local-kitchen.jpg: выбранные Аня/Тимур читаются тёмным текстом на светлом фоне.

## История

1. Edit183 PASS, Play54/56: два реальных runtime failure — INPUT006/WORLD001.
2. После исправлений и SCOPE003: 183+57 = 240 PASS.
3. После Web1 добавлены AUDIO006/WORLD005/UI_INPUT001: Edit184 PASS, Play58/59; новый UI focus failure диагностирован по настоящему focusedElement и InputAction edge.
4. После focus proxy/latch: **184+59 = 243 PASS**, probe4 сохраняет 7/3/0 и деньги 205.

Старый probe до исправления прогнозной корзины имел 5 выдач / 3 потери / 2 упущенных и не достигал цели. Это исторический checkpoint, не актуальный результат.

## Публикация и измерения

Игра опубликована: [GitHub Pages](https://bewreks.github.io/rush-hour-kitchen/), deployment commit `5b687a500da63dfd74aa87331b66e792e8cfa0d3`. QA независимо прочитал metadata и public delivery: все 11 записей pass/identical, HTTP 200, сумма размеров совпадает с Web3 build. В отличие от Web2 изменена только диагностическая выгрузка журнала кадров частями; нового изменения правил/ввода/игровых ассетов нет. Последний фактический набор автотестов остаётся 243/243.

### Финальный публичный замер

Публичная Web3 завершила полный непрерывный запуск **1920×1080, 240,003 с, 2400 тиков** в embedded Chromium на рабочем ПК. Полный JSON собран из 87 пронумерованных частей, 430318 символов; buildGuid `6103369a54424c428170b6a38a68efbf`, beginFrame 56728, endFrame 114318. Сохранены **57590 монотонных timestamp**, все 240 секундных интервалов.

QA независимо пересчитал:

- число timestamp = 57590 = frames = endFrame − beginFrame;
- средний Unity render-loop FPS = **239,9553338916597**;
- **240/240** интервалов ≥30 FPS, минимум/максимум промежутка между timestamp — около 1/9 мс;
- все значения конечны, неотрицательны, строго возрастают; итоговое elapsed/window/FHD согласованы;
- peak allocated 83434422 байт, reserved 95707084 байт — показатели Unity Profiler, не память процесса браузера/VRAM.

**Особенность округления сохранена явно:** `binsExactlyReproduced=false`. В 8 секундных bins пересчёт экспортированных timestamp отличается от summary на один кадр. Source классифицирует `floor(elapsed)` до округления, а экспортирует `Round(elapsed,6)`. Независимое ограниченное доказательство разрешает перенос только существующего sample на границе ±0,5 мкс в предыдущий bin: требуются ровно 7 имеющихся samples на границах 27, 28, 56, 57, 58, 86, 115 с. Все расхождения объяснены этим правилом; число кадров, средний FPS и все решения ≥30 неизменны. Результат аудита — **PASS_WITH_ROUNDING_NOTE**, не ложное точное совпадение. Воспроизведение: `validate-performance.ps1`; источник SHA256 `ec7cd03687ead4432dacc9c6ffbd17183b6467572ab855d9d59960765f06d53b`.

Это счётчик Unity render loop на мощном рабочем ПК, не display-present FPS и не формальная приёмка ВМ 4 ГБ/слабого ноутбука/самой нагруженной смены полного MVP. Предварительный `local-performance-first.json` сохранён как история: одиночный console transport обрезал raw export на 8191 символе; финальный публичный журнал полный.

Публичный smoke (`public-browser-smoke.json`): полная смена 7 выдач / 3 потери / 0 упущенного спроса / 205 денег / 2 звезды; retry возвращает меню, бюджет 220 и тот же прогноз без накопления выручки; отдельные настройки открываются/закрываются в подготовке; главное меню показывает Continue до reload. Warm reload загрузил меню без Continue — G3 хранит прогресс в памяти, что явно написано на экране; сохранения относятся к G4. В свежих warning/error logs записей нет. Это embedded Chromium, не полные native Chrome/Edge-профили.
### Ограниченная независимая визуальная проверка

QA просмотрел `local-kitchen.jpg` (1366×768): зелёные/красные клетки и синие подходы видимы, выбранные Аня/Тимур читаются, все 6 карточек, инспектор и нижние действия находятся в кадре. `local-results.jpg` (1920×1080): 7 выдач при цели 6, 3 потери, 0 упущенного спроса, остаток 205, 2 звезды; финансы +108−67−50−6, причины 49,5/92,9/160,5/136,3 заказо-с; кнопки повторения/главного меню доступны. QA также независимо просмотрел public-results.jpg: те же 7/3/0/205 и 2 звезды, доступные report/retry/Home. Это ограниченный screenshot PASS, не все разрешения и не пользовательское понимание затора.
## Оставшиеся проверки

- **Закрыты технически:** actual local/public full shift → результаты, публичные retry/settings/main menu/warm reload, доставка сборки и полный raw render-loop journal. Ограничения округления и рабочего стенда указаны выше. Это не подмена открытых human/native gates.
- **Частично проверено:** реальные экраны при 1366×768 и 1920×1080; кухня/инспектор/6 поваров/нижние действия и результаты помещаются без прокрутки на просмотренных кадрах. **Pending:** полная матрица целевых экранов/разрешений, полные Chrome/Edge-профили, native RMB drag/context menu и cross-focus held matrix. Device fixture этого не подтверждает.
- **NOT RUN:** слуховое утверждение пользователем музыки, петель и микса. Технический PASS не подтверждает художественное качество.
- **NOT RUN:** пользователь самостоятельно объясняет затор по UI и улучшает результат повтором. Probe 7/10 не подменяет этот gate.
- **Deferred пользователем, G5:** формальная ВМ 4 ГБ/FHD30 после локальной реализации и замеров. Рабочий ПК не подтверждает эту цель; физически слабый ноутбук остаётся неподтверждённой целью.
- Полная кампания из 6 смен и сохранения — G4, не объявлены реализацией G3.

Unity/tests/Web запускает только root. QA менял Tests/G3, узкий architecture guard и этот REPORT. Runtime исправляли архитектор/root. G3 PASS до соответствующих реальных/manual gates не объявлен.
