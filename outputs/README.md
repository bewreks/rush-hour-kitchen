# Rush Hour Kitchen · материалы прототипа

- [HTML-интерфейс](ui-prototype/index.html): десять экранов, локальные интерактивные сценарии.
- [Галерея](ui-prototype/references.html): 2D-референсы и реальные рендеры моделей.
- [3D-ассеты](3d-assets-v1/README.md): семь моделей, плотные исходники, упрощённые сетки, цвет/нормали, риг поваров; точная комната и собранная сцена.
- [GDD](GDD.md): правила и план полного игрового прототипа.
- [ТЗ](TECHNICAL-SPEC.md), [аудит изменений UI/Addressables](UI-SYSTEM-QA/CHANGE-IMPACT.md) и [фактические проверки](UI-SYSTEM-QA/REPORT.md).
- [Запросы изображений](visual-kit-v1/PROMPTS.md) и [проверки UI](ui-prototype/QA.md).

HTML-интерфейс готов как референс. В Unity реализуется архитектурный диагностический стенд: общая система экранов, окон, попапов, загрузок и основа событийного контента через Addressables. Симуляция смены ещё не реализована. [Unity-стенд опубликован на GitHub Pages](https://bewreks.github.io/rush-hour-kitchen/), [исходники — на GitHub](https://github.com/bewreks/rush-hour-kitchen). Локальные исходники генераций и HTML-референс не считаются Web-сборкой; перенос в Figma не выполнялся. Результаты новой доработки уточняются в UI-SYSTEM-QA, наличие файлов не означает приёмку.

[Станции под целые плитки — игровые GLB](3d-assets-v1/modular-stations/README.md).
