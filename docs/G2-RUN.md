# Запуск проверок G2

Открыть `game/` в Unity **6000.3.24f1**. Симуляция — чистые C# сборки; стартовая сцена пока остаётся диагностикой G1/UI/Content. API и границы этапа описаны в [контракте](G2-SIMULATION-CONTRACT.md), результаты — в [QA](../outputs/G2-QA/REPORT.md).

В Test Runner выполнить все RHK EditMode (148 случаев) и PlayMode (30 случаев). Не запускать одновременно несколько Unity-процессов для одного проекта. Для воспроизведения команд ниже закрыть Editor; пути рассчитаны на корень репозитория в PowerShell.

```powershell
$unityEditor = 'C:/Program Files/Unity/Hub/Editor/6000.3.24f1/Editor/Unity.exe'
& $unityEditor -batchmode -nographics -projectPath "$PWD/game" -runTests -testPlatform EditMode -testResults "$PWD/outputs/G2-QA/editmode-results.xml" -logFile "$PWD/work/unity-g2-editmode.log"
& $unityEditor -batchmode -projectPath "$PWD/game" -runTests -testPlatform PlayMode -testResults "$PWD/outputs/G2-QA/playmode-results.xml" -logFile "$PWD/work/unity-g2-playmode.log"
& $unityEditor -batchmode -nographics -quit -projectPath "$PWD/game" -executeMethod RHK.G2.Editor.G2HeadlessAcceptance.Run -logFile "$PWD/work/unity-g2-acceptance.log"
```

Проверять exit code каждого процесса и XML до следующего запуска. Headless probe записывает `outputs/G2-QA/headless-acceptance.json`: одна техническая заявка на бургер, закупка, 2400 тиков, выдача на тике 370, итог 172, совпадение replay и разных порций elapsed time. Цель fixture равна одному заказу: это независимая арифметическая проверка, а не приёмка баланса кампании, графики или FPS.

Формальная ВМ с 4 ГБ, полная браузерная матрица, сохранения кампании и слуховая приёмка аудио остаются отдельными проверками. Этот прогон не публикует новую Web-сборку.
