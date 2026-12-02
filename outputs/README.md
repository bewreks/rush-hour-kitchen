# Rush Hour Kitchen · материалы прототипа

- [HTML-интерфейс](ui-prototype/index.html): десять экранов, локальные интерактивные сценарии.
- [Галерея](ui-prototype/references.html): 2D-референсы и реальные рендеры моделей.
- [3D-ассеты](3d-assets-v1/README.md): семь моделей, плотные исходники, упрощённые сетки, цвет/нормали, риг поваров; точная комната и собранная сцена.
- [GDD](GDD.md): правила и план полного игрового прототипа.
- [ТЗ](TECHNICAL-SPEC.md), [аудит изменений UI/Addressables](UI-SYSTEM-QA/CHANGE-IMPACT.md) и [фактические проверки](UI-SYSTEM-QA/REPORT.md).
- [Запросы изображений](visual-kit-v1/PROMPTS.md) и [проверки UI](ui-prototype/QA.md).

HTML-интерфейс готов как референс. В Unity реализованы архитектурное основание, общая UI-система и адаптер Addressables. В G2 добавлена чистая симуляция кухни; [отчёт QA](G2-QA/REPORT.md) содержит результаты 178 тестов и независимого headless-сценария. Связка симуляции с игровой сценой/UI и полная кампания ещё впереди. [Опубликованный Unity-стенд](https://bewreks.github.io/rush-hour-kitchen/) пока показывает G1/UI/Content, [исходники G2 — на GitHub](https://github.com/bewreks/rush-hour-kitchen). Локальные исходники генераций и HTML-референс не считаются Web-сборкой; перенос в Figma не выполнялся.

[Станции под целые плитки — игровые GLB](3d-assets-v1/modular-stations/README.md).
