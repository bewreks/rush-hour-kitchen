# G1 · Независимый QA

**Статус: локальные проверки 34/34 PASS, публичный старт PASS, ручная проверка RMB/context menu PASS по подтверждению пользователя; полные браузерные профили ещё не зафиксированы.** 2 декабря 2026.

Основание — утверждённые ТЗ 0.4 / GDD 0.24; принятое пользователем уточнение об отсрочке ВМ отражено в ТЗ 0.5 / GDD 0.25. Объём G1 — архитектурное основание Unity и диагностический harness. Полная кухня, экономика и заказы относятся к G2.

## Матрица проверок

| Требование / риск | Конкретная проверка | Результат |
|---|---|---|
| REQ-STACK-001 | Реальный Unity 6000.3.24f1, ProjectVersion, компиляция | PASS |
| REQ-STACK-002 | ProjectContractTests: New Input System, закреплённые пакеты, отсутствие legacy API | PASS |
| REQ-ARCH-002/003 | AssemblyBoundaryTests: граф asmdef без циклов, GUID-ссылки, noEngine и compiled references чистых модулей | PASS |
| REQ-ARCH-001/004 | LifetimeScopeTests: реальные App → Campaign → Shift, десять пересозданий, освобождение старой session/объектов, общие App-адаптеры | PASS — 3 PlayMode-теста |
| Чистый harness | HarnessBehaviorTests: тики, причины паузы, неизменность snapshots, Dispose, замена Audio | PASS — без UI/сцены/DI |
| REQ-UI-002/006 | HarnessPanelTests: настоящий UXML/UIDocument с независимым fake source, повторные подписки, stale source, modal keyboard priority | PASS — 4 PlayMode-теста |
| REQ-UI-005 / INPUT-001 | InputRoutingTests: официальный изолированный InputTestFixture, первый RMB, UI/modal/drag guards, held gesture, Space, Dispose | PASS — 7 PlayMode-тестов; не заменяет native browser gesture |
| Нормализованный wheel | PM_CAMERA_001/002: настоящий CinemachineNavigation, видимый обратимый zoom от ±1, injected bounds, угол камеры; AT_INPUT_003: persisted UniformAcrossAllPlatforms | PASS — Editor и настоящий Web wheel |
| Web AOT/stripping | Целевая Web-сборка запускает DI, 3D и UI | PASS локально; финальная hashed Web4: Succeeded, 0 errors, 0 warnings, 99 189 882 bytes (root) |
| Реальный браузер | UI-команды, пауза/настройки, смена scope, wheel и его приоритеты | PASS для перечисленных ниже действий |
| Native RMB / context menu | Настоящий RMB drag и меню только вне кухни, с учётом UI | PASS — 2 декабря пользователь подтвердил оба действия на опубликованном стенде; это ручное свидетельство, не результат CUA/fixture |
| REQ-DELIVERY-003 / G1 | Публичный GitHub Pages, подпуть репозитория, MIME/encoding, отсутствие LFS pointers | PASS — HTTP-артефакты и настоящий публичный старт в Chromium embedded; полные Chrome/Edge профили не проверены |
| IT-IMPORT-001 | Актуальные игровые модели, оси/метры/пивоты/материалы/риг | Частично PASS: art-import-report.json — 8 FBX, калибровка, 20 костей и 6 named clips у каждого повара; визуальная оценка деформаций отдельно |
| REQ-AUDIO-004 | Web-профиль импорта, кодек, память, первый запуск | NOT RUN в независимом QA; слуховое утверждение кандидатов остаётся G3 |
| DEC-013/023 | Формальный стенд ВМ 4 ГБ, FHD и сырые данные кадров | ACCEPTED DEFERRAL — пользователь подготовит ВМ после локальной реализации и замеров |

## Автоматические результаты

Файлы тестов находятся в game/Assets/Tests/EditMode и game/Assets/Tests/PlayMode. Unity запускает последовательно root; QA самостоятельно параллельный редактор не запускал.

Независимо прочитаны актуальные XML в этой папке:

- EditMode: 18/18 Passed, 0 failed, 0 skipped; 0,0826621 с, timestamp 13:37:33Z.
- PlayMode: все 16 RHK.Tests Passed, 0 failed/skipped. Дополнительно пакет Input System выполнил 2 IntegrationTests и игнорировал 2 Windows mouse-теста с причиной «Unstable due to 1252825».
- Общий PlayMode XML честно имеет статус Skipped:Ignored, total 20 / passed 18 / skipped 2. Пропуски принадлежат upstream, а не нашим проверкам. Собственный итог проекта — **34/34 PASS**.

Следующие штатные запуски рекомендуется фильтровать RHK.Tests. Повторять редактор только ради оформления отчёта не требуется. Эти результаты не доказывают отсутствие всех багов и не закрывают ещё не выполненные условия приёмки.

## Найденные дефекты

| ID | Дефект | Подтверждение исправления |
|---|---|---|
| G1-QA-001 | Settings overlay блокировал мышь, но оставлял фоновые кнопки активными для keyboard submit | FIX VERIFIED: disable фоновой панели, управление фокусом; PM_UI_004 PASS |
| G1-QA-002 | Ручная саморегистрация трёх scopes конфликтовала с автоматическим LifetimeScope.InstallTo в VContainer 1.19 | FIX VERIFIED: убраны три регистрации; настоящие lifecycle-тесты PASS, Web запускает DI |
| G1-QA-003 | Подключённый flight joystick T.A320 Copilot 044f/0406 вызывал ошибку state bit 511 / offset 544 при Web auto-discovery | FIX VERIFIED: persisted Keyboard/Mouse profile; AT_INPUT_003 PASS. После двух реальных reload новых HID errors нет при физически подключённом joystick. Историческая запись 13:27 остаётся в истории вкладки, не относится к новым запускам |
| G1-QA-004 | Wheel zoom почти незаметен: gain предполагал legacy delta 120, Input System передавал нормализованный шаг 1 | FIX VERIFIED: PM_CAMERA_001/002 и AT_INPUT_003 PASS; настоящий Web3 wheel заметно увеличивает сцену, UI и modal блокируют изменение |

## Реальный браузерный smoke

Ниже — наблюдения root в настоящей локальной Web-сборке; QA не подменяет их результатами fake-device fixture:

- Interact добавляет ровно 1.
- Pause останавливает тики (наблюдение на 1420 ticks).
- Settings добавляет отдельную причину паузы. Escape снимает Settings, возвращая прежнее None или сохраняя Manual.
- Space после клика сцены переключает Manual/None.
- RecreateScope меняет поколение #1 → #2; затем Interact новой смены равен 1.
- В Web3 один wheel-шаг расширил видимую сцену с x=378…903 до x=354…927 (также y=102…540 → 79…557): масштаб заметно увеличился.
- Wheel над UI (x=150, y=457) не меняет камеру; wheel над сценой при открытых Settings также не меняет камеру.
- После двух reload нет новых HID errors/warnings; подключённая периферия оставалась на месте.

Автоматизированный CUA smoke не выполнял Native RMB drag (API не предоставляет правую кнопку для drag) и не проверял native context menu (IAB не отображает такое меню). Эти ограничения не подменены результатом fixture. После публикации пользователь отдельно выполнил запрошенную ручную проверку и подтвердил оба действия — см. свидетельство ниже.

## Поставка и оставшиеся условия

Исходники опубликованы: https://github.com/bewreks/rush-hour-kitchen, main 9a0f227 (сообщение root). Pages commit 8aa8f23 опубликован: https://bewreks.github.io/rush-hour-kitchen/. Публичный cold load и reload показали настоящие Unity 3D/UI в IAB Chromium embedded, свежие captured logs пусты. Это не проверка полного установленного Chrome/Edge профиля. Публикация main 9a0f227 не включает Unity caches/веса (root).

Пользователь явно отложил подготовку ВМ: «пока не готова. Сначала проведешь реализацию, сделаешь замеры и только после этого я настрою виртуалку». Отсутствие конфигурации ВМ не блокирует локальное основание G1. Локальные замеры мощного рабочего ПК не закрывают формальный критерий 4 ГБ / FHD / 30 FPS.

## Достоверность тестов

Первичные compile-ошибки QA исправлены явными UnityEngine.Application / PackageInfo alias и совместимым NUnit constraint. Ожидания ради PASS не ослаблялись. Первоначальные input-тесты в EditMode имели неверную предпосылку: официальный InputTestFixture предназначен для PlayMode. Они перенесены в PlayMode с официальной изоляцией; runtime edge-логику ради тестов не меняли.

HarnessPanelTests посылает нативный NavigationSubmitEvent настоящему Button. Механизм сверён с официальным Unity 6000.3 исходником: https://github.com/Unity-Technologies/UnityCsReference/blob/6000.3/Modules/UIElements/Core/Controls/Button.cs. Это не заменяет настоящие browser mouse/focus проверки.

## Проверка публичной поставки

QA независимо прочитал pages-http-report.json (2026-12-02T13:43:52Z): все 5 файлов доступны без авторизации с HTTP 200; index.html, loader.js, framework.js, data и wasm имеют соответствующий MIME, Content-Encoding отсутствует; SHA256 совпадает с локальными артефактами, LFS pointers отсутствуют. Отчёт проверяет целостность поставки, не FPS.

Root выполнил настоящий публичный smoke в IAB Chromium embedded: cold load и reload — 3D/UI без captured errors/warnings; Interact → 1; Pause → Manual; Settings → Manual,Settings; Escape → Manual при неизменных 274 ticks; RecreateScope → #2 и Interact → 1; Space над сценой → Manual; wheel заметно меняет zoom. Скриншот — pages-preview.png. Публичный запуск и проверенные действия PASS.

### Ручное подтверждение пользователя · 2 декабря 2026

Проверяемый URL — https://bewreks.github.io/rush-hour-kitchen/, опубликованный Pages commit 8aa8f23. На вопрос о двух действиях пользователь ответил: «Оба действия работают».

- Удержание правой кнопки и перетаскивание над кухней двигает камеру — PASS по сообщению пользователя.
- Контекстное меню браузера сохраняется над левой панелью и не появляется над кухней — PASS по сообщению пользователя.

В вопросе предлагались Chrome или Edge; конкретный браузер и версия в ответе не указаны. Подтверждение закрывает эти два ручных сценария, но не доказывает проверку обоих браузеров, всех жестов отмены захвата или полной матрицы фокуса. Полные браузерные профили Chrome/Edge остаются NOT RUN; не присваивать им PASS на основании embedded Chromium или fixture. Полные музыкальные импорты и слуховая приёмка остаются G3. **G1 пока не объявляется полностью закрытым.**
