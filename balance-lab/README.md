# Chef balance lab

Уточнение назначения: [расследование провала варианта3](../outputs/DISPATCH-INVESTIGATION/REPORT.md). Прежняя рекомендация по балансам относится к старому диспетчеру; результаты отдельных кандидатных алгоритмов нельзя смешивать с основной матрицей. Повтор расследования: `powershell -NoProfile -File balance-lab/dispatch-investigation.ps1` (или `-Quick` без720 сквозных запусков). Trial компилируется с `-p:DispatchExperiment=true` из сгенерированного файла в `work`, в отдельных bin/obj; без этого свойства используется только штатная симуляция. Патч не применяется к Unity автоматически.

Четыре профиля без изменения штатного баланса. [Отчёт](../outputs/CHEF-BALANCE-LAB/REPORT.md), [контракт](../docs/CHEF-BALANCE-LAB.md), [единый конфиг](../game/Assets/ChefBalanceLab/Config/chef-balances.json).

## Повтор измерений

Из корня репозитория, .NET SDK8 и Python3.11+:

```powershell
python -m venv work/chef-balance-lab/python
work/chef-balance-lab/python/Scripts/python.exe -m pip install -r balance-lab/plot-requirements.txt
# Если предыдущие результаты уже есть, сначала сохраните папку outputs/CHEF-BALANCE-LAB вне этого пути.
# Скрипт откажется молча перезаписывать имеющийся independent-results.jsonl.
powershell -NoProfile -File balance-lab/reproduce.ps1 -Workers 8
work/chef-balance-lab/python/Scripts/python.exe balance-lab/analyze.py
work/chef-balance-lab/python/Scripts/python.exe balance-lab/report.py
```

`reproduce.ps1` в конце вызывает `python`; активируйте соответствующий venv в PATH или повторите analyze.py явным путём, как выше. Полный эксперимент на текущей машине занял около18мин только для новой матрицы, плюс независимый исходный контроль. Он экспортирует настоящие старые чистые `.cs` из baselineCommit, объявляет входы до результатов, выполняет4 профиля на каждом входе, сквозные кампании, детерминированные повторы и сверку с отдельно скомпилированным контролем. Старый commit должен быть доступен локально (`git fetch` при shallow clone).

Для анализа без повторной симуляции распакуйте `outputs/CHEF-BALANCE-LAB/raw-evidence.zip` **в эту же папку** и запустите analyze.py/report.py. Все сырые входы, JSONL, CSV, seed, команды репрезентативных повторов и снимки подготовки кампаний сохраняются. Архив содержит и CSV; скрипт может пересоздать их из JSONL. `artifact-manifest.json` фиксирует SHA/размер файлов архива. `archive.py` пересобирает архив из локальных результатов.

Повтор одного входа:

```powershell
dotnet run -c Release --project balance-lab/Runner/RHK.BalanceLab.Runner.csproj -- case --input cold-s1-compact-anya+lev-ordinal --profile variant-1
dotnet run -c Release --project balance-lab/Runner/RHK.BalanceLab.Runner.csproj -- campaign --profile baseline --pair anya+timur --layout compact --assignment ordinal --seed-base 1
```

`case` сверяет замороженный inputHash. Изменённый конфиг требует нового явно подготовленного набора. Запрещённые кампанией seeds17/101 записываются NOT_RUN, не превращаются в разрешённую кампанию.

## Unity / WebGL

Unity6000.3.24f1, доступный WebGL module. Закройте другой Unity Editor этого проекта перед batch-запуском:

```powershell
powershell -NoProfile -File balance-lab/build.ps1
powershell -NoProfile -File balance-lab/build.ps1 -NormalOnly
```

Первая команда включает **явный** `RHK_BALANCE_LAB`, готовит отдельную сцену, запускает26 EditMode/3 PlayMode теста и создаёт `work/chef-balance-lab-web`. В `finally` define выключается и открывается штатная сцена. Вторая команда проверяет379/120 штатных тестов и собирает обычный `work/ui-fidelity-web` с guard отсутствия Lab assemblies/assets/parser references. Development Build сам по себе стенд не включает. Скрипт требует каждый раз успешного exitcode; исходный конфиг единственный, без ручного переписывания кода.

Интерактивно: настройки → профиль (текущий/1/2/3). Во время активной/приостановленной попытки переключение запрещено. После смены повтор или выбор другого профиля создаёт новую попытку с тем же исходным меню/командой/ресурсами/расстановкой/спросом. Сохранения и аудионастройки стенда в отдельном namespace; громкости по умолчанию0. Существующие обычные сохранения не читаются/не пишутся. Стандартная игра не получает лабораторного UI.

## Публикация

Только после проверки обоих build reports/isolation и source push:

```powershell
python balance-lab/publish.py publish
# Дождаться успешного GitHub Pages deployment.
python balance-lab/publish.py verify
```

Публикуются оба каталога одновременно: штатный root и отдельный `chef-balance-lab/`. Изолированный Git index не меняет рабочие деревья исходников/deployment. Повторный запуск требует нового пустого `work/chef-balance-lab/publication-stage` (предыдущий сохраните вне этого пути). Обычный прежний publisher, заменяющий всё дерево Pages одним root, удалит тестовый путь: для этого выпуска используйте общий publisher. Проверка сверяет HTTP/SHA-256/MIME обоих наборов. Не публикуйте экспериментальный каталог в корень обычной игры.
