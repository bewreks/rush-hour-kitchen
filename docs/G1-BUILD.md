# Воспроизведение G1

1. Установить Unity **6000.3.24f1** с WebGL Build Support. Открыть `game/`; дождаться разрешения закреплённых UPM-пакетов.
2. Открыть готовую `Assets/RushHourKitchen/Scenes/G1Foundation.unity`. Для обычного запуска её пересоздавать не нужно. Нативные FBX/PNG уже входят в исходники, TRELLIS/Blender/генерационные веса не требуются.
3. В Unity Test Runner запустить EditMode и PlayMode. Для изолированного отчёта проекта фильтр `RHK.Tests`: пакет Input System также предоставляет собственные integration tests, включая два upstream Ignore. Не выдавать их за наши пропущенные сценарии.
4. Для доработки UI/Addressables сначала выполнить `RHK.Content.Editor.EventContentSetup.Configure`: он создаёт локальную диагностическую группу Addressables и редактируемые профили `default`, `new-year`, `halloween`, не пересоздавая сцену. В существующей конфигурации не перезаписывает пользовательские профили. Группа содержит только диагностические TextAsset, не праздничные арт-наборы. Затем собрать методом `RHK.G1Import.Editor.G1WebBuild.BuildUiSystem`; выход — `work/ui-system-web/`, JSON — `outputs/UI-SYSTEM-QA/web-build-report.json`. Исторический метод `Build` остаётся для G1 с путями `work/g1-web-pages/` и `outputs/G1-QA/web-build-report.json`.
5. Проверить локальный HTTP-запуск. `file://` не поддерживается. HTML является только загрузчиком Unity; игровой UI остаётся UI Toolkit.
6. Addressables настроен на локальные build/load paths и сборку вместе с Player. В отдельном checkout ветки `gh-pages` разместить `.nojekyll`, `index.html`, текущие файлы `Build/` и `StreamingAssets/` с каталогом и локальными bundles из одного согласованного результата. Отсутствие `StreamingAssets/aa` у новой сборки с Addressables — ошибка поставки; один Unity wasm не заменяет контент. Не копировать `Library/`, окружения, LFS-указатели или файлы другого build. Исходники `main` сохранять.
7. Отправить ветку, дождаться успешного Pages deployment и проверить фактический URL `https://bewreks.github.io/rush-hour-kitchen/`. Настройка Pages: Deploy from branch `gh-pages`, `/`.
8. Проверить HTTP 200 и подходящие MIME для loader/framework/data/wasm, отсутствие неожиданного Content-Encoding и совпадение байтов с локальными файлами. Повторно загрузить страницу, проверить команды, паузы, настройки, scope recreation и управление камерой по `game/README.md`. Сохранить результат/браузер/ограничения в QA-отчёте.

Пример batch-запуска (заменить пути на свои; один процесс Unity на проект):

```powershell
$unityEditor = 'C:/Program Files/Unity/Hub/Editor/6000.3.24f1/Editor/Unity.exe'
$gameProject = 'E:/Work/rush-hour-kitchen/game'
Start-Process -FilePath $unityEditor -ArgumentList '-batchmode','-quit','-projectPath',$gameProject,'-buildTarget','WebGL','-executeMethod','RHK.G1Import.Editor.G1WebBuild.BuildUiSystem','-logFile','E:/Work/rush-hour-kitchen/work/build.log' -WindowStyle Hidden -Wait
```

Если сцена повреждена, полное восстановление импортного стенда: `RHK.G1Import.Editor.G1ArtImportProbe.ConfigureAndReport`. Низкоуровневый `RHK.Editor.G1ProjectSetup.Configure` создаёт только основу без импортного preview. Для восстановления одного профиля ввода использовать `ConfigureInputSettings` — он не пересоздаёт сцену.

Размещённый development build и размеры его загрузки — исходная техническая база. Они не подтверждают 30 FPS на ВМ и не заменяют полный 240-секундный сценарий наиболее нагруженной смены G5. ВМ пользователь подготовит после локальной реализации и замеров по DEC-024.
