# Независимый QA переноса HTML UI и исправления 3D

Текущий статус: **381/381 PASS**, EditMode300/300 (22.052с), PlayMode81/81 (16.554с), без failed/skipped. QA независимо прочитал свежие verified XML и сохранил семантически эквивалентные LF-копии с SHA. Строгие text-fit/no-clip/semantic guards не удалены. Финальные32 controlled captures `final/runtime-portable` проверены по структуре, SHA, профилю3, фактическим SDF и обязательной информации; просмотрены оба inventory листа всех16 состояний, дополнительно полные Menu/Service/LoadingError. Source commit0367cb0. Опубликованная сборка Pages59d421f проверена root в IAB; QA независимо сверил 11 локальных файлов с полученными HTTP SHA, полный raw журнал рендера и опубликованные снимки Menu/Results. Кириллица, ✓ и ◉ читаются в настоящем WebGL. Полная смена2 на рабочем ПК:240.021с,57 507 кадров,239.592 FPS цикла рендера,240/240 секунд ≥30. Это не ВМ4ГБ, не worst-load смена6 и не победный прогон:6/9,8 потерь,130 денег.

## Что является доказательством

- HTML не заменён новым макетом. Все11 состояний исходного picker сравниваются в одинаковых рабочих областях1280×720 и1920×1080 после удаления44px служебной полосы. У оригинального HTML на некоторых страницах1280 есть прокрутка; runtime обязан уместить обязательные данные без неё.
- Capture runner использует production GamePanel/UXML/USS и PlayableKitchenView с контролируемыми DTO. Это не24-минутная кампания и не доказательство корректности экономики по искусственным числам.32 контролируемых снимка:22 пары HTML/runtime и10 дополнительных runtime изображений Recovery/Loader/Error/NewCampaignConfirm/NoSaveConsent.
- Отдельно сохраняются UI/world слои и фактические границы элементов. FontAsset, данные прогнозов и состояния контролов доступны для проверки в metadata. Цветовая палитра и наличие тех же картинок сами по себе не считаются совпадением интерфейса.
- Сцена снимается в настоящем Web profile3:MSAA2/FourBones/HDRoff, три источника света, тень только от key, все27 действительных SH коэффициентов. Это Editor GPU capture с настройками Web, не сам WebGL и не измерение на ВМ.

## Сохранённые и усиленные проверки

373 предыдущие проверки сохранены. Добавлены два контракта ввода, один тест пропорций и четыре теста рендера; отдельный переносимый font guard довёл фактический итог до381. Старые failed XML сохранены как история, а не переименованы в успешные.

UI010/012 сохраняют135 attached layouts на пяти размерах и масштабах0.9/1/1.05: управление и текст внутри владельцев, отсутствие scroll/clipping/пересечений, intrinsic text fit всех Button/Label, внутренние части ProgressBar, девять одновременных заказов и доступность последнего приоритета. UI010/013 теперь также требуют видимые цену/сырьё каждого из6 рецептов, условие вечера на Menu/Shopping и настоящий forecast demand/goal. UI003 проверяет действительно видимое предупреждение без сохранения на9 страницах и в foreground loader, а не только text скрытого Home header.

UI013 проверяет независимые величины оригинального CSS: centered shell max1510;30px наружные отступы обычных страниц; computed Home logo326×165/356×180;285px колонка действий; planning sidebar300/gap22; три колонки/два ряда карточек с15px gap и106px art; одна centered Results paper1000px. Только для ширины карточки разрешены2px между fractional HTML tracks и native flooring/shared wrap guard: наблюдавшаяся ошибка1.333px покрывается пределом<1.667px. Выравнивание рядов, размеры art, gaps и no-clip не ослаблены. Layout использует собственные18px/280px responsive правила исходника, а не универсальный30px отступ.

ART001/002 сохраняют provenance/aspect/contours/owner disposal изображений. Runtime icons проверяются по23 точным paths исходного HTML SVG и реальным прозрачным PNG; painted Status остаётся fallback, не объявляется тем же стилем. Source icon glyph probes и отдельные владельцы Sprite не заменены фиктивными assert.

Новая G4_FONT_001 требует persisted SDF/material/atlas/embedded TTF, режим без DynamicOS, сохранение prewarmed данных при build, настоящие glyph index/rect для кириллицы и символов. ✓/◉ разрешаются через bundled NotoSymbols2. Price Labels должны действительно использовать bundled Bold SDF. Это не проверка наличия файла по имени и не вызов OS fallback.

## Исправления и найденные регрессии

Убрана универсальная шапка Home; возвращены пропорции основного logo/actions/scene. Menu/Shopping снова используют общую paper и отдельную боковую колонку. Results собираются в одной1000px paper. Layout возвращает горизонтальный ростер и280px инспектор; Service — отдельный dark HUD и самостоятельные tickets. Восстановлены карточки улучшений2×2, явное none/one selection, native модали и проценты настроек.

Тесты выявили настоящие переполнения Campaign/Upgrades/Results и лишний ряд Menu после уменьшения native wrap guard. Реализация исправлена; generic containment сохранён. Отдельно исправлены скрытые при рестайле raw cost/условия вечера и недостаточный контраст clock на dark HUD. Эффективные glyph в Web оказались важнее Editor OS fallback: отсутствие ✓/◉ обнаружено реальным Web smoke, а не объявлено исправленным по Editor.

3D: устранена неверная передача source-linear solid colors в gamma material properties, сохранены текстуры/normal maps; освещение изменено по действительным сценовым источникам, добавлены ограниченные MSAA/skin weights и корректный straight-alpha overlay. Подтверждён и исправлен настоящий self-coplanar hatch:16 rear-backing vertices отодвинуты внутрь на1мм,11 перекрытий площадью0.302456м² исчезли; монтаж, front/back bounds, проём, размеры и29 остальных источников неизменны. `hatch-repair-independent.json` независимо сверяет фактические hashes/дельты/границы с отчётами Blender. Сам Blender/ray audit выполнял архитектор.

## Границы и история

Первые BEFORE кадры сохраняются с явными ограничениями: потерянный RunFinished callback при domain reload, неверное преобразование Y меток и full-RT aspect вместо viewport aspect. Это ошибки capture orchestration, не доказательство испорченной production геометрии. Последующие captures исправляют их. Перезаписанные изображения могут кэшироваться viewer по пути; финальная проверка использует immutable paths/SHA.

Carlito/Noto под OFL заменяют недоступный для свободного распространения системный Trebuchet. Формы glyph и native rasterization не объявляются pixel-identical. Дополнительные runtime controls, фактические цели/прогнозы/ограничения и5 onboarding steps отличаются от демонстрационных данных HTML по утверждённому MVP. Эти отличия отделены от произвольной перекомпоновки.

Слуховое утверждение музыки, объяснение затора новым игроком, полная native Chrome/Edge/RMB matrix, формальная ВМ4ГБ и слабый физический ноутбук не закрываются ни capture, ни380/381 автотестами. Новых моделей персонажей и платных сервисов не использовано.


## Финальные доказательства

`test-results-validation.json` связывает300+81 с source и delivered LF SHA. `final-capture-validation.json` связывает32 неизменяемых composite SHA с96 PNG файлами и32 geometry records;22 HTML пары и10 дополнительных runtime кадров указаны отдельно. Все6 price/raw-cost пары, условия Menu/Shopping и forecast10/goal6 видимы в обоих размерах. Controlled forecast согласован с собственными GDD literals:3×100+3×120=660ticks=66с; RecipeOption.Stations заполнены, поэтому Service показывает действительный следующий этап вместо ошибочного fallback «Выдача» в искусственных данных.

В captured geometry для price labels реально записан `Carlito-Bold-SDF`; PanelTextSettings persisted. Profile3/MSAA2/FourBones/HDRoff/3lights/1shadow/27SH подтверждены независимо. Реальная Web проверка теперь дополняет Editor-доказательства: browser-smoke.json, public-delivery.json, final/render/public-portable-*.jpg и published-proof-independent.json. Полная браузерная матрица и формальная ВМ остаются открытыми.

## Опубликованный WebGL: независимая сверка

Source0367cb0, Pages59d421f. Root прошёл через реальный UI Home → Continue → Menu → Shopping → Kitchen → Settings → Service → Results в IAB1920×1080; отмеченных console warning/error нет. QA просмотрел полные опубликованные Menu и Results: ✓/◉ и кириллица читаются, цены/сырьё видны. Локальные11 файлов независимо проверены по размеру и SHA против HTTP200/полученных SHA/MIME из отчёта root; loader/framework browser smoke входят в этот набор. QA не повторял сетевые запросы и жесты браузера.

127 консольных частей независимо собраны в raw JSON после удаления завершающего transport newline каждой записи;57 507 timestamps/indices соответствуют begin/end frame и всем240 bins. Bins пересчитаны точно из сохранённых индексов, времена монотонны; округление timestamp6digits проверено с допуском0.51мкс у границ. Полное окно240.021с/2400ticks непрерывно; FPS цикла рендера239.5915357, все240 секунд ≥30. Peak Unity allocated61 965 396B/reserved74 103 306B не являются памятью всего браузера. GPU — RTX4070TiSUPER; формальная ВМ4ГБ и worst-load смена6 на новом рендере не проверены.

Итоги фактически неудачного прогона:6/9,8 потерь,0 упущенного спроса. Арифметика193−113+116−50−16=130 согласуется со снимком. Прогон подтверждает завершение цикла и работу рендера, не победу и не качество баланса. Слуховая приёмка, понятность затора новым игроком и полная native Chrome/Edge/RMB matrix остаются открытыми.
