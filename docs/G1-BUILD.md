# Воспроизведение G1

1. Установить Unity **6000.3.24f1** с WebGL Build Support. Открыть `game/`; дождаться разрешения закреплённых UPM-пакетов.
2. Открыть готовую `Assets/RushHourKitchen/Scenes/G1Foundation.unity`. Для обычного запуска её пересоздавать не нужно. Нативные FBX/PNG уже входят в исходники, TRELLIS/Blender/генерационные веса не требуются.
3. В Unity Test Runner запустить EditMode и PlayMode. Для изолированного отчёта проекта фильтр `RHK.Tests`: пакет Input System также предоставляет собственные integration tests, включая два upstream Ignore. Не выдавать их за наши пропущенные сценарии.
4. Собрать сцену методом `RHK.G1Import.Editor.G1WebBuild.Build`. Он использует существующую сцену, профиль WebGL, development build, один поток, несжатые файлы и имена по хешу содержимого. Выход — `work/g1-web-pages/` относительно корня репозитория; JSON build summary — `outputs/G1-QA/web-build-report.json`.
5. Проверить локальный HTTP-запуск. `file://` не поддерживается. HTML является только загрузчиком Unity; игровой UI остаётся UI Toolkit.
6. В отдельном checkout ветки `gh-pages` разместить `.nojekyll`, `index.html` и папку `Build/` из одного согласованного результата сборки. Не копировать `Library/`, окружения, LFS-указатели или файлы другого build. При обновлении удалять из публикуемого checkout только устаревшие артефакты этой ветки; исходники `main` сохранять.
7. Отправить ветку, дождаться успешного Pages deployment и проверить фактический URL `https://bewreks.github.io/rush-hour-kitchen/`. Настройка Pages: Deploy from branch `gh-pages`, `/`.
8. Проверить HTTP 200 и подходящие MIME для loader/framework/data/wasm, отсутствие неожиданного Content-Encoding и совпадение байтов с локальными файлами. Повторно загрузить страницу, проверить команды, паузы, настройки, scope recreation и управление камерой по `game/README.md`. Сохранить результат/браузер/ограничения в QA-отчёте.

Пример batch-запуска (заменить пути на свои; один процесс Unity на проект):

```powershell
$unityEditor = 'C:/Program Files/Unity/Hub/Editor/6000.3.24f1/Editor/Unity.exe'
$gameProject = 'E:/Work/rush-hour-kitchen/game'
Start-Process -FilePath $unityEditor -ArgumentList '-batchmode','-quit','-projectPath',$gameProject,'-buildTarget','WebGL','-executeMethod','RHK.G1Import.Editor.G1WebBuild.Build','-logFile','E:/Work/rush-hour-kitchen/work/build.log' -WindowStyle Hidden -Wait
```

Если сцена повреждена, полное восстановление импортного стенда: `RHK.G1Import.Editor.G1ArtImportProbe.ConfigureAndReport`. Низкоуровневый `RHK.Editor.G1ProjectSetup.Configure` создаёт только основу без импортного preview. Для восстановления одного профиля ввода использовать `ConfigureInputSettings` — он не пересоздаёт сцену.

Размещённый development build и размеры его загрузки — исходная техническая база. Они не подтверждают 30 FPS на ВМ и не заменяют полный 240-секундный сценарий наиболее нагруженной смены G5. ВМ пользователь подготовит после локальной реализации и замеров по DEC-024.
