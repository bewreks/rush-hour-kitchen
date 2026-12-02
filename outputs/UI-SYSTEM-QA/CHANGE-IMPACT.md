# Аудит влияния изменений UI и Addressables

2 декабря 2026 · baseline `afc3125` → рабочие ТЗ 0.6 / GDD 0.26.

**Вывод на текущем срезе:** ранее принятые требования не потеряны, численный баланс не изменён. Новые требования имеют AC и план проверки. Локальная регрессия — 72/72 PASS; повторная проверка исправленной публичной сборки выполнила перечисленные ниже UI/Content-сценарии в IAB. Это не полная приёмка игры/G1 или Chrome/Edge-профилей. Реальная Web-проверка выявила дефект, пропущенный первоначальными 71 тестом; это прямо показывает, почему тесты и чтение кода не гарантируют отсутствие багов. Результаты запусков принадлежат [QA REPORT](REPORT.md); этот файл не заменяет его.

## Сохранность базы

Сравнение выполнено с `git show afc3125:docs/TECHNICAL-SPEC.md` и `docs/GDD.md`.

| Проверка | Результат статического сравнения |
|---|---|
| Формальные REQ/AC | 78 → 87; прежние 78 сохранены, добавлены UI-NAV-001..003, UI-LOAD-001..003, CONTENT-002..004 |
| Решения DEC | 39 → 41; прежние ID сохранены, добавлены DEC-025/026 |
| Матрица REQ → AC → семейство проверки | 87 уникальных требований и соответствующих строк, без пропусков/дубликатов |
| Числовые строки таблиц GDD | Все 26 игровых/плановых строк совпадают буквально. Полный аудит root считает 27 строк с цифрами: дополнительная строка — RHK.Presentation с текстом «3D-представления», а не параметр баланса. Все 27 также сохранены |
| Текущие копии | docs/GDD.md ↔ outputs/GDD.md и docs/TECHNICAL-SPEC.md ↔ outputs/TECHNICAL-SPEC.md идентичны побайтно; полный [машинный аудит](documents-integrity.json) — PASS |
| Объём | Остались 6 смен/6 рецептов; автокалендарь, CDN и готовые праздничные наборы не добавлены |

Сохранены post-upgrade checkpoint, прежнее улучшение на retry, успех при ≥0 отдельно от следующей готовности, previous replay только до ConfirmAdvance, минимальный резерв одной порции против предупреждения четырёх порций, полный резерв сырья/расход после pickup, delivery-first дедлайны, независимые Settings/Focus/Manual, Input System New, Cinemachine и UI Toolkit. Общий loading не получает права менять эти правила.

DEC-024 остаётся в силе: сначала локальная реализация/замеры, потом подготовка ВМ. Формальная цель ВМ с 4 ГБ/FHD, средний FPS ≥30 и ≥228/240 секунд ≥30 FPS обязательна на G5. Локальный хост её не подтверждает. Слуховой gate G3 и hosted Web smoke G1 не отменены.

## Новые требования: код и проверки

Наличие исходника или теста не означает PASS. Независимо прочитаны editmode-results.xml: 42/42 PASS (16:05:54Z), playmode-results.xml: 30/30 PASS (16:11:33Z), без failures/skips. Это 72 локальных проверки; Web/public/browser результаты учитываются отдельно. Addressables 2.10.3 присутствует в manifest/lock; configure Unity по отчёту владельца сборки завершён exit 0. Новые локальные runtime/интеграционные тесты входят в прошедший прогон, перечисленные исправленные публичные UI/Content-потоки проверены; полные браузерные профили не проверены.

| REQ / AC | Код или граница | Проверка |
|---|---|---|
| UI-NAV-001 | UiNavigationManager: ShowScreen/PushWindow/ShowPopup/ShowTransient | NAV_001/004/005/008; PM-UI-NAV-001 |
| UI-NAV-002 | Prepare/Enter/Dispose, ToolkitUiView | NAV_001/002/007/009; ToolkitUiSystemTests, Shift disposal |
| UI-NAV-003 | HandleEscape/RefreshInputState, HarnessPanel.OnKeyDown/input gate, CaptureFocus | NAV_003/004/006; PM_UI_SYSTEM_001; PM-INPUT-001; новая Web-регрессия |
| UI-LOAD-001 | UiLoadingManager.RunCoreAsync/Cancel/Dispose/generation | LOAD_002/003/005/006; PM_UI_SCOPE_004; late completion и ownership |
| UI-LOAD-002 | LoadProgress, RetryAsync/DismissError, LoadingShell/ToolkitLoadingView | LOAD_001/004; LOAD_007/008 observer-failure регрессии прошли локально; повторные перечисленные публичные Web-потоки прошли |
| UI-LOAD-003 | Web template до движка, затем ToolkitUiHost/LoadingShell | WEB-HOSTED-001: cold/warm старт новой публичной сборки выполнен, cold diagnostics отражены отдельно |
| CONTENT-002 | EventContentSettings, AddressableContentProvider, semantic profiles | IT-CONTENT-PROFILE-001; CONTENT_CATALOG_001..003 PASS; реальная SDK-загрузка проверена локально и в первой Web-сборке |
| CONTENT-003 | IContentLease, handle cleanup, contentOperation → UI-loader | IT-CONTENT-LIFETIME-001; CONTENT_SESSION_001..003, CONTENT_PROVIDER_001..006 PASS; перечисленные публичные Content/UI-потоки после исправления UI-WEB-001 прошли |
| CONTENT-004 | Контракт контента/адаптер вне предметных модулей | AT-ASSEMBLIES-001, IT-RNG-001; AT_ARCH_004 и связанные compiled/declaration boundaries прошли; gameplay RNG полноценно проверяется на этапах симуляции |

Исходники: [UiNavigationManager](../../game/Assets/RushHourKitchen/UI.Navigation/UiNavigationManager.cs), [UiLoadingManager](../../game/Assets/RushHourKitchen/UI.Navigation/UiLoadingManager.cs), [ToolkitUiHost](../../game/Assets/RushHourKitchen/UI/ToolkitUiHost.cs), [HarnessPanel](../../game/Assets/RushHourKitchen/UI/HarnessPanel.cs), [NAV](../../game/Assets/Tests/EditMode/UiNavigationTests.cs), [LOAD](../../game/Assets/Tests/EditMode/UiLoadingTests.cs), [Toolkit](../../game/Assets/Tests/PlayMode/ToolkitUiSystemTests.cs).

Слои: screen → passive transient → windows → popup владельца → loading. Esc: loader → popup → top window. PushWindow при popup отклоняется. Во время транзакции навигации Run/Retry loading отклоняется; пока loading виден, переход навигации отклоняется. Loader не назначает паузу и не сохраняет игру. Эти контракты не ослаблялись ради PASS.

## Найденные риски

| ID | Наблюдение | Действие / статус |
|---|---|---|
| IMPACT-001 | Initial Publish до try/finally мог при исключении Changed оставить running/CTS; final observer error мог рассогласовать manager и скрытый UI | Исправление проверено чтением: Publish внутри try, cleanup сохранён, Failed/Exception возвращается; final error повторно отрисовывается без падающего observer. LOAD_007/008 прошли в актуальном локальном прогоне |
| IMPACT-002 | Общий determinate loader называл любую работу диагностическим заданием | В коде заменено на «Прогресс операции»; диагностика осталась в caller title. Локальные Toolkit-проверки прошли; перечисленные публичные Web-потоки прошли |
| IMPACT-003 | Программные shell-представления не обеспечивали буквальный AC-UI-001 о UXML | По независимому QA/root добавлены настоящие Loading/Window/Popup/Transient/SecondaryScreen UXML. Файлы присутствуют; исходный AC не ослаблен; новые Toolkit PlayMode прошли, повторный публичный smoke перечисленных потоков выполнен |
| IMPACT-004 | Reentrant Dispose во время factory/Mount не должен оставлять живые принятые views | NAV_009 прошёл локально; поведение подтверждено тестом, а не изменением контракта |
| IMPACT-005 | UI/Addressables async могут пережить старый scope/профиль | Сохранены owner/generation guards, кооперативная отмена и поздняя очистка handles. EventContentSession реализован; 3 session-теста и 6 реальных provider-тестов прошли локально |

Это не обещание отсутствия неизвестных дефектов. Несоответствие обязательным AC не допускается как «косметика»; закрытие доработки требует фактических регрессий.

## Addressables и границы контента

Официальная таблица Unity 6000.3 указывает released Addressables **2.10.3**. Registry по проверке владельца сборки: Unity 6000.0, Scriptable Build Pipeline 2.6.2. Текущие manifest/lock действительно содержат Addressables 2.10.3/SBP 2.6.2; root сообщил успешный configure Unity exit 0. Отдельный результат новых runtime/интеграционных тестов теперь также имеется: они входят в 72/72 локального прогона. [Официальная таблица](https://docs.unity.com/en-us/engine/6000.3/manual/packages-list/packages-all/pack-safe/com-unity-addressables).

Точные case-sensitive ID: `default`, `new-year`, `halloween`. EventContentSettings содержит технические TextAsset-слоты diagnostic.message (overrides) и diagnostic.shared (default fallback), а не готовые art/audio-наборы. Неизвестный профиль/слот — ошибка. Только missing override использует default; ошибка существующего address проходит общий error/retry.

Provider работает на главном потоке, возвращает IContentLease.Value с Dispose; для WebGL использует Completed/TCS, не предполагает Handle.Task. Отменённая ожидающая загрузка дожидается фактического завершения SDK и освобождает handle в finally. UI не владеет SDK handles, domain не знает Unity/Addressables. Автодаты/CDN/генерация моделей не добавлены.

## Итоговая публичная проверка

Исходный commit: `5a5e820`; опубликованный Pages commit: `a82b9de`. URL — [публичный стенд](https://bewreks.github.io/rush-hour-kitchen/). Действия выполнены root в IAB; независимый QA сверил артефакты и область доказательства в REPORT.

- Настоящий холодный запуск дошёл до нового Unity/UI. В 16:16:17 UTC зарегистрированы **три console.error diagnostics** ожидания движка `still waiting…wasm-instantiate`. Холодные логи **не пустые**. Повторная тёплая загрузка не дала **новых** ошибок; это не стирает cold-свидетельство.
- Профили `default`/`new-year`/`halloween` загрузили правильные диагностические TextAsset из StreamingAssets bundle. Это не готовые праздничные art/audio-наборы.
- Success loader завершился переходом на второй экран. Failure показал видимую ошибку, Retry завершился успехом с возвратом в главный экран. Cancel через Esc сохранил прежний экран после окончания отменённой операции.
- Settings → nested window → popup: Esc обрабатывал по одному верхнему слою. Часы оставались на 189 во время действующей паузы и продолжились до 190 после None. UI/loading не сняли чужую причину паузы.
- [HTTP-отчёт](pages-http-report.json) проверен: **10/10** файлов без авторизации, HTTP 200, правильные MIME/SHA-256, без LFS pointers. Проверены loader/wasm/data и Addressables settings/catalog/bundle. Это целостность поставки, не FPS.
- Свидетельства: [главный экран](public-main.png), [стек окон](public-window-stack.png), [видимая ошибка](public-loading-error.png).

Доработка UI/Content проверена локально и в перечисленных реальных публичных IAB-потоках. Полная Chrome/Edge-матрица, нативные жесты новой UI-сборки, холодный performance-профиль, ВМ/FHD/30 FPS и слуховое утверждение аудио остаются NOT RUN либо явно отложенными этапами. Старое подтверждение двух RMB/context-menu действий не объявляется новой полной регрессией. Полная игра и G1 целиком этим аудитом не принимаются; отсутствие неизвестных багов не обещается.

## Сопутствующие документы

Повторное чтение после обновлений владельцами:

- AGENTS фиксирует Addressables, profiles/default fallback, ownership и отсутствие автокалендаря/CDN.
- outputs/CONTROLS.md теперь содержит Esc loader → popup → window, ожидание завершения cancel и сохранение причин паузы; HTML/Unity разделены.
- game/README.md описывает UI.Navigation/loading, ownership и content-operation delegate. Старое общее «RMB pending» заменено точным фактом двух подтверждённых действий на прежней сборке; полный профиль Chrome/Edge и регрессия нового UI не заявлены.
- docs/G1-BUILD.md содержит реальную EventContentSetup.Configure, BuildUiSystem и доставку StreamingAssets/aa вместе с Build. Наличие одного wasm не считается доставкой Addressables-контента.
- Корневой README перечисляет Addressables 2.10.3, новую UI-систему, диагностический характер профилей и ссылку на её QA.
- TECHNICAL-SPEC-QA.md имеет актуальный header 0.6/0.26, 87 требований/41 решение и верный hash; исторический блок сохранён отдельно. История прежних результатов не заменяет актуальные 72 теста и Web-свидетельства; обновление итогов принадлежит владельцу отчёта. Этим аудитом файл не редактируется.

Дополнительные исходники контента уже присутствуют: [EventContentCatalog](../../game/Assets/RushHourKitchen/Content.Contracts/EventContentCatalog.cs), [AddressableContentProvider](../../game/Assets/RushHourKitchen/Content/AddressableContentProvider.cs), [EventContentSettings](../../game/Assets/RushHourKitchen/Content/EventContentSettings.cs). Каталог явно проверяет неизвестный профиль/слот; provider использует Completed/TCS, owner-thread checks, lease Dispose и finally-release не переданного handle. Это прочитанный код, не runtime PASS. [EventContentSession](../../game/Assets/RushHourKitchen/Content.Contracts/EventContentSession.cs) и CONTENT_SESSION_001..003 теперь присутствуют и включены в прошедший EditMode-прогон.

Runtime, тесты, чужой QA REPORT и README данным аудитом не изменялись. GDD/ТЗ актуализированы по прямым решениям пользователя; контракты не подгонялись под ожидаемый PASS.

Дополнительный риск IMPACT-006: demo-only профиль не обеспечивал жизненный цикл активного профиля по AC-CONTENT-003. Root реализовал EventContentSession<T> с current lease/latest generation/atomic commit; отмена и ошибка сохраняют прежнее значение, stale candidate только освобождается. Три независимых pure-теста с управляемым provider прошли; AC не ослаблен.


## Реальный Web-дефект UI-WEB-001 и повторная проверка

Первоначальные EditMode 42/42 и PlayMode 29/29 (71 тест) прошли, но настоящий single-thread Web выявил зависание диагностической загрузки: ожидание Task.Delay не завершало прикладной демонстрационный поток. Это реальный платформенный дефект, не предупреждение статического анализатора. Он не был скрыт успешным локальным прогоном.

Архитектор заменил ожидание в HarnessPanel на Unity Awaitable.NextFrameAsync с Time.unscaledTimeAsDouble. Ожидание UI-операции теперь привязано к доступному engine loop и не зависит от timeScale; loader при этом не получает права менять симуляционную паузу. Для engine-loop ожидания данной Web-демонстрации Task.Delay больше не используется.

Добавлен реальный button-flow регрессионный тест PM_UI_WEB_007 в HarnessPanelTests: завершение/ошибка/retry/переход при остановленном scaled time. Новый PlayMode XML независимо прочитан: 30/30 PASS; вместе с EditMode 42/42 — 72/72. Повторный публичный smoke после исправления выполнен на Pages a82b9de; локальные 72 теста учитываются отдельно от браузерных действий.

Первая новая Web-сборка уже действительно загружала Addressables-профили default/new-year/halloween с EVENT_CONTENT_LOADED и без captured errors по сообщению root. После исправления публичная сборка также загрузила все три TextAsset и завершила success/failure/retry/cancel-потоки. Это не проверка обоих полных Chrome/Edge-профилей, ВМ или художественная приёмка аудио.
