# QA · Общая система UI и Addressables

**Статус: 72/72 локально PASS; новый публичный UI/Addressables запуск и HTTP-целостность PASS. Холодный запуск имеет описанные console diagnostics; полная приёмка не объявлена.** 2 декабря 2026.

Основание — ТЗ 0.6 §5.2.3 / GDD 0.26, DEC-025/026. Сравнение изменений — с baseline afc3125. Объём: навигация UI Toolkit, runtime loading, Addressables adapter и логические профили событий. Начальный HTML loader сборки проверяется отдельно от runtime UI Toolkit. Диагностические TextAsset не называются готовым праздничным оформлением.

## Фактические результаты

QA независимо прочитал XML в этой папке:

- PlayMode, актуальный повтор: **30/30 Passed**, 0 failed, 0 skipped, 5,1053104 с. Включает настоящие UI Toolkit представления, callbacks/focus, worker-thread marshaling, настоящий Shift teardown и реальный Addressables adapter.
- Первый EditMode: **41/42 Passed**. Единственный fail — AT_INPUT_002 ошибочно считал catalog.Resolve(profile,slot) обращением к DI. Это ложная предпосылка статического теста, не runtime-дефект каталога. Исправлен только анализатор. Фактический повтор EditMode: **42/42 Passed**, 0 failed/skipped, 0,2624122 с (16:05:54Z); QA независимо прочитал обновлённый XML.
- Выполнено **72/72 собственных условия**, без пропусков, включая новую wiring-регрессию после найденного Web-дефекта.
- Unity запускает последовательно root; QA самостоятельно редактор не запускал. Новый Web bundle/public smoke выполнен для перечисленных ниже действий. Старая G1-сборка не используется как доказательство новой реализации.

## Трассировка требований

| REQ / AC | Методы | Результат |
|---|---|---|
| UI-NAV-001: единая навигация, экран/окна/попап/пассивные слои | UiNavigationTests.NAV_001/002/004/005/008 | PASS в первом EditMode |
| UI-NAV-002: владение, rollback, duplicate/reentry, Dispose | NAV_001/002/007/009; ToolkitUiSystemTests.PM_UI_SYSTEM_003; HarnessPanelTests.PM_UI_SYSTEM_006 | PASS |
| UI-NAV-003: Escape, фокус, блокировка нижнего ввода | NAV_003/004/006; PM_UI_SYSTEM_001/005; прежние InputRoutingTests | PASS локально; native browser жесты отдельно |
| UI-LOAD-001: отмена, конкуренция, cleanup, stale owner | UiLoadingTests.LOAD_002/003/005/006; PM_UI_SYSTEM_004; LifetimeScopeTests.PM_UI_SCOPE_004 | PASS |
| UI-LOAD-002: истинный progress, error/retry, результаты | LOAD_001/004/007/008; PM_UI_SYSTEM_002/003; PM_UI_WEB_007 | PASS |
| UI-LOAD-003: HTML bootstrap и runtime UI loader | Реальные templates/UIDocument + новый холодный Web запуск | PASS — runtime toolkit и публичный cold/warm запуск; cold diagnostics описаны отдельно |
| CONTENT-002 / IT-CONTENT-PROFILE-001 | EventContentCatalogTests.CONTENT_CATALOG_001..003; AddressableContentProviderTests.CONTENT_PROVIDER_005 | PASS: overrides/default fallback/deep clone/invalid catalog и реальная authored загрузка |
| CONTENT-003 / IT-CONTENT-LIFETIME-001 | EventContentSessionTests.CONTENT_SESSION_001..003; CONTENT_PROVIDER_001..004/006; PM_UI_SCOPE_004 | PASS локально: error/cancel/Dispose/late completion/lease ownership; Web PASS для перечисленных публичных сценариев |
| CONTENT-004: границы предметной логики | AssemblyBoundaryTests.AT_ARCH_002/004 | PASS: pure Contracts и зависимость adapter только от Contracts/Addressables/ResourceManager |
| Прежние REQ-STACK/ARCH/INPUT/UI | Исходные 34 условия сохранены | PASS — все исходные 34 условия сохранены и прошли в общем прогоне |

Семейства PM-UI-NAV-001 / PM-UI-LOAD-001 раскрыты конкретными методами выше. Это регрессия оснований, а не тестирование ещё не реализованной кухни G2.

## Наблюдаемые инварианты

- Factory/Mount failure освобождает кандидата и сохраняет старый интерактивный экран. Повторный вход и duplicate ID не создают неуправляемых представлений.
- Попап принадлежит верхнему окну или экрану. Escape: loader → popup → ровно одно верхнее окно. Открытие нового окна при попапе отклоняется. Закрытие владельца удаляет его popup; предыдущий конкретный focused element восстанавливается.
- Уведомления/tooltip не блокируют мир. Loader выключает нижние реальные VisualElement. Старый popup-close callback не закрывает replacement.
- Native KeyDown Escape отменяет loader, затем popup и Settings. Manual/Focus при этом сохраняются; менеджер загрузки не принимает решения о паузе или сохранении.
- Worker progress/completion достигает настоящего ToolkitLoadingView только на Unity owner thread. Отмена остаётся видимой до фактического завершения Task. Поздние callbacks не меняют новую UI.
- Progress допускает правдивое уменьшение оценки 0,4 → 0,2; finite ограничены 0..1, NaN/Infinity и неизвестная доля — indeterminate. Искусственных таймерных процентов нет.
- Real Shift replacement отменяет его operation, уничтожает старую UI и не позволяет старому completion закрыть новый loader.
- ContentSession удерживает старую lease до успешной замены. Новый запрос отменяет старый; provider, игнорирующий отмену, возвращает поздний кандидат, который освобождается ровно один раз и не применяется.
- Реальные Addressables TextAsset leases независимы; Dispose делает доступ недействительным, отмена не передаёт lease. Missing key даёт явную ошибку, а не скрытый fallback. В SDK error-тесте ожидается конкретный Error InvalidKeyException; глобальное подавление логов не используется.

## Найденные изменения и исправления

| ID | Наблюдение | Проверка |
|---|---|---|
| UI-QA-001 | Dispose внутри navigation factory мог оставить кандидата живым после освобождения manager | Архитектор ввёл deferred Dispose; NAV_009 PASS |
| UI-QA-002 | Observer exception до try/finally мог оставить loading в running; exception финального observer мог оставить невидимую блокирующую ошибку | Cleanup и отдельный error Render; LOAD_007/008 PASS |
| UI-QA-003 | Старый обработчик закрытого popup мог закрыть новый popup | Owned callbacks освобождаются; PM_UI_SYSTEM_006 PASS |
| UI-QA-004 | Новые overlays сначала создавались C#, хотя буквальный AC-UI-001 требовал UXML | Добавлены reusable UXML shells, bindings остаются C#; AC не ослаблялся |
| CONTENT-QA-001 | Первая демонстрация последовательно читала TextAsset, но не имела активного profile owner/generation для AC-CONTENT-003 | Root добавил EventContentSession; CONTENT_SESSION_001..003 PASS |
| QA-FIX-001 | Source regex ошибочно запрещал любой метод .Resolve, включая immutable catalog lookup | Исправлены только тесты. Generic Resolve<T>, Resolve(typeof(...)) и container/resolver receiver запрещены; независимый declared/compiled VContainer guard добавлен во все runtime модули кроме Bootstrap. Фактический повтор 42/42 PASS |

## Change-impact относительно afc3125

Предыдущие 34 условия не удалены и не заменены фиктивными assert. Единственная корректировка старого source guard устраняет ложное смешение DI и предметного lookup; запрет сервис-локатора дополнительно усилен реальными assembly dependencies. Узкая политика разрешает RHK.UI.Navigation только UI adapter, Input не зависит от конкретного UI. Pure Navigation и Content.Contracts проходят noEngine/compiled dependency audit; прежняя проверка циклов сохранена.

Паузы Settings/Manual/Focus проверены через настоящую HarnessSession и единый native UI event route. Нет новой фоновой автопаузы или сохранения по решению loader. Старые input/camera guards остаются в прогоне.

## Что ещё не доказано

Новая Web-проверка выявила UI-WEB-001; его исправление подтверждено повторной локальной и публичной сборкой. Addressables bundles, публичный cold/warm запуск и перечисленные UI-действия PASS. Полные Chrome/Edge профили и cold-start performance остаются NOT RUN. Реальные RMB drag/context menu остаются ручной проверкой; fixture не подменяет native browser gesture. ВМ 4 ГБ отложена пользователем; аппаратная приёмка и финальная музыка G3 не закрываются этими тестами. Полные 6 смен/экономика/рецепты относятся к последующим этапам.


## Реальный Web: UI-WEB-001

В настоящем single-thread Unity Web диагностическое задание на Task.Delay(350, CancellationToken) не завершалось после более 25 секунд: тики выросли с 214 до 470, экран оставался indeterminate, ошибок не было. Escape запрашивал отмену. **Этот дефект не был выявлен 71 локальным Editor-тестом.** Общий async manager и настоящий Addressables Completed не признаны виновными без доказательства.

Архитектор заменил только диагностическое ожидание на Unity Awaitable.NextFrameAsync с unscaled временем. Добавлена новая локальная wiring-регрессия PM_UI_WEB_007: реальные UXML-кнопки failure → видимая ошибка → retry → success и success → второй экран при Time.timeScale=0; finally восстанавливает глобальную настройку. Она проверяет конечные наблюдаемые состояния и отсутствие новых бизнес-команд, не зеркалит число шагов/константу задержки. Фактический повтор PlayMode: **30/30 PASS**, 0 failed/skipped, 5,1053104 с; конкретно PM_UI_WEB_007 Passed. QA независимо прочитал обновлённый XML. Вместе с EditMode 42/42 итог **72/72 локально PASS**.

Обязательная регрессия именно в реальной Web-сборке: success → экран, failure → ошибка → retry, indeterminate → завершение и cancel → cleanup. До этих наблюдений UI-WEB-001 не получает FIX VERIFIED. Editor wiring-тест не заменяет Web timer-проверку.

## Первая настоящая Web-сборка: частичная регрессия

Root наблюдал в реальном embedded Chromium, отдельно от Editor:

- Настоящие Addressables bundle загрузки прошли через общий Content loader для default/new-year/halloween; соответствующие EVENT_CONTENT_LOADED записи, captured errors пусты.
- Settings → nested window → popup: Escape закрывает по одному слою; Settings сохраняется на промежуточных шагах (ticks 63), окончательное закрытие возвращает None.
- Notification и tooltip не блокируют wheel: сцена реально увеличивается.
- Escape отменяет unknown diagnostic job и возвращает «Отменено; экран сохранён».

Эти наблюдения получают PASS только для перечисленных действий. Исправление Task.Delay/UI-WEB-001 подтверждено последующим Web2 (ниже); полные browser profiles/native RMB/public delivery остаются отдельными проверками.


## Web2: UI-WEB-001 FIX VERIFIED

Root наблюдал в новой настоящей локальной Web-сборке:

- Success button → loader → второй экран.
- Back → failure button → видимая ошибка с Retry/Dismiss.
- Retry → loader → главный экран с «Задание завершено».
- Captured errors/warnings пусты.

Сборка Web2: Succeeded, 0 errors, 0 warnings, 102 644 353 bytes. Это наблюдаемая регрессия в целевом single-thread Web, поэтому UI-WEB-001 получает **FIX VERIFIED**, а не только Editor PASS. Предыдущий Web-проход отдельно подтвердил настоящие bundle загрузки трёх content profiles. Последующая публичная поставка и её cold/warm проверки подтверждены ниже. Полные Chrome/Edge профили и новая native RMB held-gesture matrix не заявлены пройденными.

## Новая публичная сборка

Публичный сайт https://bewreks.github.io/rush-hour-kitchen/ обновлён до gh-pages a82b9de; исходники — main 5a5e820 (root). Root наблюдал настоящую новую UI и загрузку default/new-year/halloween из StreamingAssets bundle с ожидаемыми EVENT_CONTENT_LOADED текстами. Success job перешёл на второй экран; возврат и failure job показали устойчивую ошибку с Retry/Dismiss. Повтор Retry завершился возвратом на главный экран с «Задание завершено». Warm reload подтвердил новую UI без новых errors/warnings; три прежних cold-сообщения сохранили исходный timestamp 16:16:17 UTC.

QA независимо прочитал pages-http-report.json (2026-12-02T16:17:10Z): **10/10 файлов PASS**, HTTP 200 без авторизации, соответствующий MIME, Content-Encoding null, точный SHA256 match локальным байтам, LFS pointers отсутствуют. Проверены не только engine files, но и Addressables settings/catalog/hash/link.xml/реальный bundle. Это доказательство целостности поставки, не замер browser cold-start или FPS.

### Ограничение холодного старта

У публичного cold bootstrap зафиксированы **три console.error сообщения** в 16:16:17 UTC: «still waiting on run dependencies:», «dependency: wasm-instantiate», «(end of list)». Движок затем нормально запустился и проверенные действия работали; новых последующих ошибок не наблюдалось. **Логи холодного публичного старта не являются пустыми.**

QA независимо нашёл эти строки в generated framework.js: runDependencyWatcher каждые 10000 мс выводит err() для незавершённых зависимостей. Это согласуется с диагностикой ожидания wasm-instantiate; сообщение не скрыто и не заменено утверждением об отсутствии console.error. WASM имеет размер 76 217 387 bytes; 60,178 с в HTTP-отчёте — время отдельной загрузки urllib, не измеренный cold-start браузера. Производительность холодного запуска ещё не принята как формальный gate.

Проверки относятся к embedded Chromium. Полный Chrome/Edge профиль, native RMB held-gesture/context menu и аппаратная приёмка ВМ не получают PASS от этого smoke.

## Итог публичной регрессии

Root подтвердил на gh-pages a82b9de в embedded Chromium:

- Настоящие bundle загрузки трёх профилей, success → второй экран, failure → видимая ошибка → retry → главный экран — PASS.
- Warm reload запускает новую UI без новых errors/warnings; три cold diagnostics сохраняются только как исторические записи с исходным timestamp.
- После warm reload unknown loading → Escape → «Отменено; экран сохранён» — PASS.
- Settings (189 ticks) → nested → popup → три последовательных Escape закрывают строго по одному слою; Settings снят, None, затем 190 ticks — PASS.
- В текущем viewport 1080×884 canvas/document совпадают с viewport, overflow отсутствует. Это один наблюдаемый размер, не доказательство всех разрешений.

Скриншоты: public-window-stack.png, public-loading-error.png, public-main.png. Публичный launcher использует новый loader dbbbf52068905b8440ed84b6175ff6ae.loader.js; HTTP-целостность всех 10 файлов проверена отдельно. **Новая поставка и перечисленные UI/Content сценарии проверены публично.**

Сохранённые ограничения: три cold console.error diagnostics, не принятая cold-start performance, полные Chrome/Edge профили, native RMB/context menu и ВМ 4 ГБ. Ни один из этих пунктов не считается пройденным по embedded smoke. Итог автоматической регрессии остаётся 72/72; runtime после проверенного исправления не менялся, последние правки двух test-файлов только удалили лишний пустой EOF и не требуют повторного Unity-прогона.

