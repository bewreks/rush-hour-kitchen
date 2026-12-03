# Rush Hour Kitchen · материалы прототипа

- [HTML-интерфейс](ui-prototype/index.html): десять экранов, локальные интерактивные сценарии.
- [Галерея](ui-prototype/references.html): 2D-референсы и реальные рендеры моделей.
- [3D-ассеты](3d-assets-v1/README.md): семь моделей, плотные исходники, упрощённые сетки, цвет/нормали, риг поваров; точная комната и собранная сцена.
- [GDD](GDD.md): правила и план полного игрового прототипа.
- [ТЗ](TECHNICAL-SPEC.md), [аудит изменений UI/Addressables](UI-SYSTEM-QA/CHANGE-IMPACT.md) и [фактические проверки](UI-SYSTEM-QA/REPORT.md).
- [Запросы изображений](visual-kit-v1/PROMPTS.md) и [проверки UI](ui-prototype/QA.md).

HTML-интерфейс — утверждённая основа всего нативного UI Toolkit. G4 технически реализован: шесть смен/рецептов, межсменная экономика, сохранения/recovery/no-save, полный UI и обучение. [G4 QA](G4-QA/REPORT.md): 373 PASS, шесть реальных Web6-смен с headless-совпадением; exact published Web8 прошёл replay6/partial-tutorial Start2 и FHD profile. [Играть](https://bewreks.github.io/rush-hour-kitchen/), [исходники GitHub](https://github.com/bewreks/rush-hour-kitchen): Pages 1a9bfd, HTTP/SHA/MIME 11/11 PASS. [UI-сверка](G4-QA/UI-REFERENCE-AUDIT.md), [контракт](../docs/G4-INTEGRATION-CONTRACT.md), [история G3](G3-QA/REPORT.md). Слуховое утверждение/понимание затора, полная native Chrome/Edge-матрица, содержательность на человеке и формальная ВМ 4 ГБ/G5 остаются открыты; окончательная пользовательская приёмка не заявлена. Локальные генерации/HTML не являются Web-build, Figma перенос не выполнялся.

[Станции под целые плитки — игровые GLB](3d-assets-v1/modular-stations/README.md).

Публичная UI-проверка точного Web8 — [public-browser-smoke.json](G4-QA/public-browser-smoke.json), PASS: HTTPS Home → NewCampaign → Menu → Forecast 67 / Pay 220 → 153 → Kitchen (все 6 поваров/grid/inspector) → Tutorial и Settings open/close. Reload оплаченной подготовки вернул Home 220; Continue → Menu → Shopping восстановил unpaid cart 67, stock 0 и сохранённые количества 1/3/0/6/3/10 по порядку строк отчёта. Это фактическая DEC-029 проверка, без второго списания. Хэшированные loader/framework на реальном URL проверены; warnings/errors пусты для этого конкретного smoke. Свидетельства: `public-ui-home/menu/shopping/kitchen/settings.jpg`, `public-preparation-reloaded.jpg`. Это не полная Chrome/Edge/focus/held matrix и не слуховое утверждение пользователя.
