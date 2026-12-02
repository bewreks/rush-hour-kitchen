# G1 · Независимый QA

**Статус: актуальные локальные серии проекта 34/34 PASS; новая браузерная регрессия в проверке, G1 не принят.** 2 декабря 2026.

Основание — утверждённые ТЗ 0.4 и GDD 0.24; отсрочка подготовки ВМ отражена root в ТЗ 0.5 / GDD 0.25. Текущий объём — архитектурное основание Unity-проекта, а не реализация игровой симуляции G2.

| Требование / риск | Проверка | Текущий результат |
|---|---|---|
| REQ-STACK-001 | Реальный редактор 6000.3.24f1, ProjectVersion, открытие/компиляция | PASS — batch configure и EditMode |
| REQ-STACK-002 | New Input System; закреплённые пакеты; отсутствие старого игрового Input | PASS — EditMode; реальная UI/Web-интеграция отдельно |
| REQ-ARCH-002/003 | `AssemblyBoundaryTests`: runtime `.asmdef` graph, циклы, GUID-ссылки, noEngine и реальные compiled references чистых модулей | PASS — EditMode |
| REQ-ARCH-001/004 | `LifetimeScopeTests`: реальные App → Campaign → Shift, 10 пересозданий, old session disposed, GameObject cleanup, общие App-адаптеры | PASS — 3 PlayMode lifecycle-теста после исправления DI-конфликта |
| REQ-UI-002/006 | `HarnessPanelTests`: реальный UXML/UIDocument с независимым fake read model; 10 show/dispose циклов, старый источник не меняет новую панель | PASS — 4 PlayMode UI-теста |
| REQ-UI-005 / INPUT-001 | PlayMode `InputRoutingTests`: изолированный официальный `InputTestFixture`, fake-devices, UI/modal/drag guards, первый RMB без hover, отмена held-pan, Space guards и Dispose | PASS — 7 PlayMode-тестов; actual UI/Web не заменён изолированным fixture |
| Web AOT/stripping | Реальная целевая Web-сборка запускает DI/harness | Первая сборка запустила 3D/UI в браузере (сообщение root); Web2 запускает DI/harness без новых HID-ошибок; camera-wheel дефект G1-QA-004 в исправлении |
| REQ-DELIVERY-003 / G1 | Реальный GitHub Pages URL, подпуть репозитория, MIME/encoding, отсутствие LFS pointers | NOT RUN |
| IT-IMPORT-001 | Фактический импорт актуальных игровых моделей, оси/метры/пивоты/материалы/риг | Частично PASS — root представил `art-import-report.json`: 8 FBX, калибровка и 20 костей/6 клипов каждого повара; визуальная оценка отдельно |
| REQ-AUDIO-004 | Web-профиль импорта/кодек/память/первый запуск | NOT RUN |
| DEC-013/023 | Протокол конкретной ВМ с 4 ГБ, FHD и сырые данные кадров | ACCEPTED DEFERRAL — пользователь подготовит ВМ после локальной реализации и замеров |

Автотесты помещены в `game/Assets/Tests/EditMode` и `game/Assets/Tests/PlayMode`. `HarnessBehaviorTests` дополнительно проверяет чистый прикладной harness без сцены/DI: дискретные тики, независимые причины паузы, неизменность старых снимков, запрет команд после Dispose и замену Audio тихим адаптером. Это не тесты ещё не реализованной кухни G2.

Запуск Unity координируется корневым агентом: одновременно несколько процессов редактора для этого проекта не запускаются. PlayMode требует предварительного `G1ProjectSetup.Configure`, создающего `HarnessPanelSettings`/theme/сцену.

Пользователь уточнил: «пока не готова. Сначала проведешь реализацию, сделаешь замеры и только после этого я настрою виртуалку». Отсутствие конфигурации ВМ не блокирует начало работ и локальное основание G1. Локальные замеры на рабочем ПК допускаются как предварительные, но не закрывают формальный критерий 4 ГБ / FHD / 30 FPS.

Отсутствие результата обозначено `NOT RUN`, а не `PASS`. Статический анализ и Editor-тесты не заменяют Web, импортную или аппаратную приёмку. Игровые проверки экономики/заказов/резервирования относятся к G2 после появления соответствующих правил и здесь не подменяются тестами пустых заглушек.

## Найденные дефекты и замечания

| ID | Наблюдение | Состояние / регрессия |
|---|---|---|
| G1-QA-001 | Первоначальный modal overlay закрывал сцену для мыши, но оставлял фоновые кнопки активными для клавиатурного submit | FIX VERIFIED — архитектор добавил disable фоновой панели и управление фокусом; `PM_UI_004_SettingsOwnInputAndBackgroundCommandsStayInactive` PASS в первом PlayMode запуске |
| G1-QA-002 | Все три composition roots вручную регистрировали `this`, хотя VContainer 1.19 автоматически делает `RegisterInstance<LifetimeScope>(this).AsSelf()` в InstallTo; App не мог собрать контейнер | FIX VERIFIED — архитектор убрал три ручные саморегистрации; повторные 3 lifecycle-теста PASS, весь PlayMode 14/14 |

| G1-QA-003 | В настоящем Web-запуске Input System попытался создать подключённый flight joystick T.A320 Copilot 044f/0406 и выдал ошибку state bit 511 / offset 544 | Архитектор закрепляет persisted InputSettings с Keyboard/Mouse. FIX VERIFIED Web2 — новых HID-ошибок нет с подключённой периферией (root); AT_INPUT_003 PASS в предыдущем EditMode18/18 |
| G1-QA-004 | В реальном Web2 wheel-zoom слишком слабый: Presentation использовал масштаб legacy delta120, Input System1.20 передаёт нормализованный шаг1 | Локальная регрессия PASS: PM_CAMERA_001/002 проверили настоящий Cinemachine adapter, AT_INPUT_003 — UniformAcrossAllPlatforms. Повтор реального Web wheel ожидается |

## Выполнение и исправления

- Первый фактический batch-компилятор Unity остановился до запуска тестов: в QA-коде короткое имя `Application` разрешилось в `RHK.Application`, а установленный NUnit не поддерживал `Is.AnyOf`. Исправлены только тесты: `UnityEngine.Application` и эквивалентный `CollectionAssert.Contains`. Это исправление совместимости тестового кода, не успешный результат тестов.
- В том же запуске выявлена недостающая ссылка VContainer в editor-сборке; исправление находится в зоне ответственности архитектора. Повторный запуск координирует root.
- Второй batch configure завершился успешно (сообщение root, `work/unity-g1-configure-2.log`). Первый фактический EditMode-запуск: **24 случая, 21 pass, 3 fail** (`editmode-results.xml`). Три падения относились к edge-вводу RMB/Space в EditMode, а не к матрице приоритетов.
- Проверка исходника установленного Input System 1.20.1 показала неверную предпосылку теста: официальный `InputTestFixture` предназначен для PlayMode, а `InputActionState` не обрабатывает Editor update как игровые state change notifications. Первоначальный тест использовал ручной InputSystem.Update без изоляции. Все семь input-тестов перенесены в PlayMode с официальным `InputTestFixture`, который сбрасывает/восстанавливает Input System и изолирует физические устройства/внешние UI actions. Все ожидания сохранены, runtime edge-логику ради pass не меняли. Архитектор добавил официальный `testables` recipe; последующий PlayMode подтвердил все 7 input-тестов.
- Повторный EditMode: **17/17 PASS**, `editmode-results.xml`, 0,072 с исполнения тестов. Первый PlayMode после исправления fixture: **11/14 PASS**, `playmode-results.xml`. Все 7 input и 4 UI-теста прошли; три lifecycle-теста остановились в Setup из-за реального DI-дефекта G1-QA-002. Это не ошибка ожиданий теста: VContainerException подтверждён в `work/unity-g1-playmode.log` и автоматическая регистрация — в установленном `LifetimeScope.InstallTo`. После удаления трёх саморегистраций фактический повтор PlayMode: **14/14 PASS**, 1,098 с, 0 skipped. QA независимо прочитал актуальные XML: EditMode **17/17**, PlayMode **14/14**, отсутствуют непрошедшие test-case. Повторный лог — `work/unity-g1-playmode-2.log`; тестовые ожидания не ослаблялись.

## Технические основания проверок UI

`HarnessPanelTests` отправляет нативный `NavigationSubmitEvent` реальному `Button`, а не вызывает приватный обработчик презентера. Связь этого события с `Button.clicked` проверена в [официальном исходнике Unity 6000.3](https://github.com/Unity-Technologies/UnityCsReference/blob/6000.3/Modules/UIElements/Core/Controls/Button.cs). Проверка кнопки не заменяет отдельные реальные mouse/focus/Web проверки адаптеров.


Новый AT_INPUT_003 проверяет настоящий InputSystem.settings, ссылку из EditorBuildSettings, сохранённый asset и сериализованный список устройств. Он не воспроизводит сломанный HID-дескриптор; отсутствие ошибки и работа мыши/клавиатуры должны быть подтверждены повторным запуском Web с подключённой периферией. После добавления проверки и ConfigureInputSettings актуальный EditMode XML: 18/18 PASS, 0 failed/0 skipped, 0,0753585 с; конкретно AT_INPUT_003 Passed. Предыдущий PlayMode14/14 сохранён, его код с тех пор не менялся. Итого32/32 локальных случая. При компиляции нового теста устранена неоднозначность PackageInfo явным using alias; утверждённые ожидания не изменены.




## Реальный браузерный Web2 smoke

Root проверил в запущенной Web-сборке: Interact добавляет ровно1; Pause останавливает1420ticks; Settings добавляет отдельную причину паузы, Escape удаляет только Settings, сохраняя Manual; Space после клика сцены переключает Manual/None; RecreateScope меняет поколение1→2, Interact новой смены снова1. Новых ошибок HID с persisted Keyboard/Mouse нет. Это факты браузерного запуска, отдельно от fixture-тестов.

RMB drag реальным указателем NOT RUN: доступный CUA API не предоставляет выбор правой кнопки для drag. Изолированные device-тесты не подменяют эту проверку. Wheel реальным браузером обнаружил G1-QA-004; требуется повтор после исправления и замеров. GitHub Pages остаётся NOT RUN.


## Последняя локальная регрессия после camera-fix

Актуальный EditMode XML 13:37:33Z: 18/18 Passed, 0 failed, 0 skipped (0,0826621 с). PlayMode XML 13:37:52Z содержит 20 случаев: все 16 RHK.Tests Passed, дополнительно 2 upstream IntegrationTests Passed и 2 upstream Skipped с причиной «Unstable due to 1252825». Это известные WindowsInput_MouseMovements_AreDetected / WindowsInput_RemoteDesktopMouseMovements_AreDetected пакета Input System, подключённые через официальный testables. Общий XML status Skipped:Ignored не скрывается; у собственных проверок проекта 0 skipped/failed. Итого собственные проверки 34/34 PASS. Повтор ради оформления не требуется; следующие штатные запуски рекомендуется фильтровать RHK.Tests.


