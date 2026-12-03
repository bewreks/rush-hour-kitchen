# HTML → UI Toolkit · строгая карта композиции

Статус: **source mapping выполнен; первый runtime patch сохранён, компиляция и визуальное сравнение ожидаются**. Исходный HTML/CSS не изменяется. Аудитор не запускает Unity или браузер. Числа ниже взяты из `outputs/ui-prototype/app.js`, `styles.css`, `index.html`; геометрические формулы отделены от настоящих DOM-замеров root. Normative GDD/ТЗ, экономика и сохранения не меняются.

Первый патч: `GamePanel.Reference.cs` и `Resources/ReferenceScreens.uss` переводят Home/Menu/Shopping/Campaign/Upgrades/Results на описанную композицию; `GamePanel.Campaign.cs` меняет только визуальную структуру Tutorial. Kitchen/Service/Settings и общая оболочка принадлежат параллельной работе root. Имена существующих контролов, подписки и typed-команды сохранены. Факт сохранения кода не считается успешной компиляцией, проверкой всех размеров или художественной приёмкой.

## 1. Область и координаты сравнения

| Reference browser viewport | Исключённая служебная полоса | Изображение для сравнения / Unity |
|---|---|---|
| 1280×764 CSS px | y=0…43, высота44 | crop x=0,y=44,w=1280,h=720 ↔ Unity1280×720 |
| 1920×1124 CSS px | y=0…43, высота44 | crop x=0,y=44,w=1920,h=1080 ↔ Unity1920×1080 |

Все media queries HTML вычисляются по полному browser viewport764/1124, а не crop720/1080. DPR/OS scale/браузерный zoom фиксируются при capture; viewport и raster screenshot не смешиваются. Обычные экраны сравниваются в системе координат crop с вычитанием44 от browser y. **Диалоги исключение:** native dialog центрируется по полному viewport; после crop его геометрический центр оказывается на22px выше центра игрового crop, а не точно в gameCenter. Это следует измерить и отразить явно, а не молча центрировать иначе.

Активные desktop ветви:

- 1280×764: base rules; `(min-width:851px) and (max-height:820px)`; поздняя layout-ветвь max-height780. Width1100/850/560 ветви не активны.
- 1920×1124: base rules и `(min-width:1600px)`; обе height compact ветви не активны.
- Старый max-height820 блок в основном адресует уже отсутствующие `.sidebar/.direction-pad/.staff-card` экрана layout. Нельзя буквально включить все его эффекты в новую структуру. Его `#screen[data-view="layout"] .station-preview{height:90px}` имеет более высокую специфичность, чем поздний `.layout-inspector .station-preview` height80/65: окончательный размер нужно подтвердить DOM computedStyle, а не правилом «последняя строка всегда выигрывает».

Root измерил неизменённый reference1280×764: document scrollHeight Menu814 (+50), Shift770 (+6), Results787 (+23), Upgrades865 (+101); остальные764. Это **реальные недостатки HTML на этом размере**, не runtime bugs. UI Toolkit обязан сохранить все обязательные данные без прокрутки по действующим требованиям; необходимая компактная адаптация на720px отдельно помечается отличием, а не «pixel-perfect совпало». Не изменять исходный HTML, не скрывать runtime overflow обрезкой.

## 2. Общие правила из фактического CSS

| Элемент | Точное source значение | Значение/следствие в двух размерах |
|---|---|---|
| `:root` | font-size `calc(16px * var(--ui-scale))`, scale1; Trebuchet MS → Segoe UI → sans-serif, weight500 | rem=16 в обоих reference captures |
| `#screen` | min-height `100svh−44px`, padding22px30px24px | внутренний доступный width1220/1860; у обычных страниц это **min-height**, не fixed full-height grid |
| `.game-shell` | max-width1510, margin auto | x30,w1220 на1280; x205,w1510 на1920 |
| `.view-header` | flex row, gap20, margin-bottom20; heading gap16, header-actions gap12 | **нет фиксированного96px header**; высота следует реальной типографике/контенту |
| h1 | clamp(1.7rem,2.4vw,2.25rem), weight900, line-height1.1, letter-spacing−.045em |30.72px на1280;36px на1920 |
| h2 / p | h2 1.2rem/line1.25/800; p line1.55 | h2 19.2px; естественные высоты текста измеряются с фактическим font |
| eyebrow | .77rem/800/letter .13em/uppercase |12.32px; terracotta |
| regular button | min-height46,padding12×23,border1,radius13,weight800,gap10 | secondary cream gradient/inset top white/shadow bottom3; не все кнопки primary |
| small / home button | small40,padding8×14,font .85rem; home .8rem,padding10×12 | header Home сохраняет отдельные размеры/вес |
| primary button | gradient#628e80→#3e6c62, border#31584e, inner highlight#acd0b2,bottom#294f47 | не плоская зелёная pill без depth; hover/pressed/focus отдельны |
| `.paper` | padding24,border1,radius21,inset frame4, shadow0 12px30 | border-box; внутренний width=наружный−50 |
| `.two-column` | `minmax(0,1fr) 300px`,gap22 | left898/1188; sidebar x950/1415,w300 |
| `.foot-actions` | row space-between,gap16,margin-top22 | natural flow; **не универсальный fixed-bottom footer70px** |
| SVG `.icon` |24×24,fill none,stroke currentColor1.8,round cap/join; исходные paths в app.js15–39 | 3D Status.png не визуальный эквивалент. Root готовит monochrome raster из этих exact paths |

Цвета фактического CSS: paper#F8E9CD, light#FFF7E7, ink#493326, muted#806852, teal#416E64, terracotta#B96547,gold#DDA94C,line#D5B68B. `design-tokens.json` содержит ориентиры, а не окончательный computed CSS. Text rendering Carlito не совпадает полностью с Trebuchet: это **явное допустимое техническое расхождение для отчёта**, не повод заявлять точное совпадение glyphs. Root выбирает и подключает лицензированный font; системные файлы Windows без прав на redistribution не копируются.

## 3. Экранная карта · десять экранов

### Home

- `home()` **не вызывает header()**. Нет header Home/счёта/смены/Settings сверху и общего нижнего feedback footer. Четыре действия внутри левой колонки: Continue primary, NewGame, Campaign, Settings.
- `.home-layout`: grid340px/remaining,gap10,min-height`100svh−130px` =634/994. На width≥1600 left370px. `.home-copy` padding22px4px22px10px.
- Logo330×165 на1280,360×180 на1920, object-fit contain; intro max290px,font15.2px,margin14px0 28px. Home actions max285px,gap12; button min54px,padding15×20. Meta margin-top24,font11.68px,icon15.
- Scene располагается справа, margin-left−40; source`kitchen-scene/preview.png`,aspect1600/1100. `.home-seal`115×115,right5%,top9%,rotate9deg,round frame2+inset5; не прибитый к верхнему правому углу всего viewport.
- Runtime: скрыть универсальные header/footer только на Home; сохранить реальные Continue/save/new-campaign guards и bindings. Не раздувать left/logo пропорциональноFHD всему экрану.

### Menu

- Общий header + prep tabs1/2/3 + coin chip. Под ним `.two-column`, слева **одна paper-панель**, внутри section heading («Что будем готовить?»/selected pill), затем recipe grid, затем inline foot-actions с summary и primary CTA. Sidebar состоит из paper forecast и **отдельной notice под ней**.
- Recipe grid3×2,gap15. Наружная panel left898/1188,inner848/1138 ⇒ при трёх столбцах card≈272.67/369.33px. Card border2,padding16,radius16,min-height200/230; selected inset ring2 + outline, не вся карточка зелёная.
- Карточка: selection check25×25 top11/right12, art-top row, иллюстрация106px, price16.8px с coin, title16.48px/min-height2.4em, operations row border-top1/margin-top12/padding-top11/gap7/font14.
- В HTML выбор — **вся recipe card**, без дополнительной giant «Выбрать» кнопки внизу; сохранить доступный typed handler/selected status. Locked recipe/game truth — актуальные MVP данные, не demo state.
- Forecast rows gap16, bars8px, section rule margin18; source percentages являются demo. В runtime показывать настоящий forecast counts, но сохранять композицию/ширину/высоту/typography. Общая плита — separate notice, не повтор одинакового текста в глобальном footer.
- Reference overflow50px при1280: compact runtime вариант/изменения gaps явно показать в comparison.

### Shopping

- Header+tabs; two-column left table paper/right pinned forecast paper + separate stock/money notice. CTA «К меню»/«Оплатить и к расстановке» стоит **под колонками**, не слипается с forecast action в sidebar.
- `.shopping-paper`padding12×22. Table width100%,caption padding12px0 18px;font13.28; header font14,padding10×8; tbody td/row th вертикальный padding8 (data-view override),horizontal8. Ingredient art46×46; name gap10.
- Четыре настоящих колонки: ingredient / price / quantity / sum; шесть строк в исходном ingredient порядке. Stepper button44×44, gap10, output font14; не IntegerField60px с label «На складе» внутри всех клеток, растягивающий строку.
- Sidebar width300,padding24,pinned header, forecast action, totals font .9rem/1.1rem, paid pill; stock notice отдельно. Реальный forecast/receipt/DEC029 остаются из Application.

### Layout

- Единственный fixed-height экран: `#screen[data-view="layout"]`height`100dvh−44px`,min-height0. Padding compact10×18 на1280; desktop14×20 на1920. `.game-shell`height100%,rows`auto minmax(0,1fr) auto auto`,gap12.
- Workspace columns minmax+280px; gap12 compact/16 desktop. Shell x18,w1244 на1280; x205,w1510 на1920. Workspace left952/1214; inspector x982/1435,w280. Эти размеры отличаются от обычного two-column.
- Room stage padding8×12,border1,radius22; rows toolbar/natural remaining scene/hint. Scene1600/1100, height100%,widthauto,max100%; не растягивать 3D viewport до всех свободных пикселей вокруг персонажей.
- Inspector padding13/gap9 compact; padding16/gap12 desktop. Heading columns82px/remaining,gap10; image/SVG82×80 по новым правилам, но compact preview outer height90 может победить по старой ID-specificity — подтвердить DOM. Compact SVGheight65; title16.64/line1.2; label10.4; tiles12.8/meta12.16; rotation ±90/вердикт/legend/reset.
- Crew section ниже workspace: header + шесть карточек в одну строку,gap10; compact padding8/desktop10; skill badge28/icon18,checkbox20,person14.4/12. Отдельная skills line font12.16/margin-top8. Не вертикальный полный ростер3×2 наdesktop.
- Footer: back/center plan status/primary Start; margin0,gap12,не отдельный универсальный feedback+actions70px. Реальные рабочие подходы/поворот/reachability guards неизменны.

### Shift

- `shift()` использует **свой** `.shift-header` dark HUD, не общий main-menu header: слева Shift/coin/time, справа Delivered/Lost/tutorial/settings/pause. Padding12×16,gap12,margin-bottom20; title19.2px,Hudvalue17.6px,groupgap18,divider30px. Не выводить главным заголовком огромную «Вечернюю смену» плюс condition под ним.
- `.shift-grid`: left920/1210,right280,gap20. Left: room-stage → team heading + **две**staff cards → bottom explanation/action. Right: side header и отдельные paper tickets,gap13. Не общий crew-bar на всю ширину под sidebar.
- Reference scene `.room-stage .rendered-scene` data-view shift width`min(100%,(100svh−355px)*1.4545)`; cap≈594.89/1118.51px,aspect1600/1100,margin0 auto. Высота≈409/769,требует фактического DOM подтверждения при overflow6px на1280.
- Ticket padding18px16px14px,pin12px,food65px,title17.12px,time14px,bar9px with margin10px0; footer font14 после позднего override,priority min44px. Не компактный row6px с маленькой art/кнопкой и спрятанным status.
- Staff row gap12,margin-top14; card padding10×14,gap9,skill badge36, name13.92. В reference выбранные фиксированные сотрудники, **без исторических role dropdown**. Runtime закрытие блюд/реальные9active orders допустимы только как явные functional differences, не причина перекомпоновать обычные3tickets.

### Results

- Общий header остаётся в game-shell; под ним `.results-shell`max1000,margin12auto. x140 на1280,x460 на1920,w1000. **Нельзя заполнить всю1510px ширину двумя отдельными панелями**.
- Внутри одна `.paper`padding24: centered result-top/eyebrow/headline28px,stars44,gap10,summary12.8; margin-bottom26. Затем две колонки inner950,gap42 ⇒454px каждая. Finance rows padding13px0,font14.4/19.2; total отдельная tinted row,font27.2.
- Analysis title margin-bottom20,blocks margin-bottom22,bar10; notice-сoвет внутри правой колонки. Footer «Изменить план»/«К улучшениям» **внутри общейpaper**, а не fixed нижняя полоса экрана.
- Replay comparison/consumed cost/Missed являются реальными MVP данными: включать аккуратно, не заменять HTMLdemo числами. Reference overflow23px на1280 требует отмеченного компактного runtime варианта.

### Upgrades

- Общий header; explanatory `.paper.upgrade-summary`padding17×22,margin-bottom20; затем radio fieldset + grid2×2,gap20. Card width600/745,padding22,gap18,art120×120 view; иллюстрация сохраняет aspect действительногоatlas543×724.
- Заголовок17.6px/effect13.6/radio14.4; radio22. Installed pill/selected outline/disabled visibility различны.
- Skip — **отдельная строка**, margin20px0,min44,radio22. Checkout отдельная paper padding18×22 с оплатой/остатком, warning font13.6/line1.5;margin-top12. Footer natural flow послеcheckout margin22,back/confirm.
- Reference overflow101px при1280, не замалчивать. Runtime сокращает только presentation spacing/illustration высоты, показывая все обязательные данные; не меняет цены/лимит1/guard1/forecast4/atomic commit.

### Campaign

- Общий header. Grid3×2,gap20; card width393.33/490,rounded18,padding0,preview150/190px высотой/object-fit cover. Thumbnail занимает **всю ширину карточки**, не маленькая центрированная диорама60–100px в пустойpanel.
- Badge30px top12/left12; bodypadding17,title16px/800,description11.84/line1.5; footerstatus margin-top15,font12.48,stars18. Есть title/condition/count/status,не только «СменаN» и кошелёк.
- Исторический произвольный выбор старой смены НЕ переносится: live campaign controls/read model только актуальные permitted действия.

### Settings

- Native HTML dialogwidth460,max viewport−32,border1,radius23. Modal-paper padding30,border4,radius22. Heading centered,eyebrow/large h1,margin-bottom24.
- Range row grid label/output,gap10,margin20px0,font15.2; output13.6; range width100% следующейстрокой. Check-options rowpadding16px0,borders; checkbox19; scale rowfont13.6/margin20,dropdownpadding7.
- Нижние actions stacked gap12: primary Done, secondary preparation, text Home. Эти labels/layout — reference; runtime действия только при разрешённых guards, не молчаливый сброс/возврат receipt.
- Диалогцентр послеcrop сдвинут на−22px; можно зафиксировать explicit runtimecenter как reported difference, но не заявлять идентичность. Root владеет реализацией Settings.

### Tutorial

- Тот же dialog460, paper centered; tutorial icon52×52/radius16/font32,marginbottom18; eyebrow12.32; h1font28.8/margin12px0 16px; body15.2.
- Key hint row gap12,margin24px0; keycapfont13.12,padding8×12,bottom border3; next fullwidth primary + отдельная text close. В currentruntime Skip — реальная функциональная добавка, её различать от native close.
- Pause ownership Tutorial8/Manual/Settings/Focus остаётся приложению. Не копировать demo3step state поверх сохранённого tutorial progress.

## 4. Главные отличия текущего Toolkit, которые требуется убрать

Прочитаны `GameScreen.uxml`, `GameScreen.uss`, `GamePanel.cs`, `GamePanel.Reference.cs`, `GamePanel.Campaign.cs`. Старое представление имеет универсальные full-width header/body/crew/footer, раздуваемую reference-grid и картинки вместо SVG line icons; это не прямой перенос композиции. Критические изменения: убрать Home shellheader/footer; ограничить общий контент1510; ограничить Results1000 и общийpaper; CTA вернуть внутрь правильного контейнера; вернуть table4columns; Campaign thumbnailsfullwidth; удалить лишние card «Выбрать» controls из визуальнойкомпозиции, сохранив handler и testable name.

Мой следующий implementation scope: Home/Menu/Shopping/Campaign/Upgrades/Results через `GamePanel.Reference.cs` и новый `ReferenceScreens.uss`; сохранение bindings/names/business truth. Root: shell/scaling/Kitchen/Service/Settings/иконки/fonts/render diagnosis. **UI source пока не сохранён:** before screenshots должны быть сняты root до применения patch.

## 5. Proposed visual acceptance · не ранее утверждённые численные KPI

1. Сначала paired screenshots одного viewport/DPR/zoom/state; отдельно1280×720 и1920×1080. State manifest фиксирует chosen3/team/upgrade/paid/pause/tutorial/date/locale; demo/live числа с разными строками помечаются, не сравниваются как пиксельная ошибка.
2. Geometry overlays проверяют header/главныеpanels/sidebar/footer/CTA/cards/modal rectangles. Предлагаемый технический ориентир: ≤2CSSpx для фиксированных границ иgap; natural text/linebreak/font mismatch отдельно, без заявления нулевойошибки по SSIM.
3. Нельзя получить «PASS» общейперекраской, уменьшением всего runtime uniformly или использованием screenshot всегоUI. Соблюдаются relative hierarchy и конкретные width/max-width/gaps, каждый реальный control кликается, фокус/валидация работают.
4. Для reference overflow четырёхстраниц при720px обязательны две оценки: source-composition similarity и runtime no-scroll completeness. Компактные отступления документируются поэлементно, не скрываютсяcrop.
5. Typography: фактический browser Trebuchet/Segoe resolver и runtimeCarlito записаны как разныешрифты; font sizes/weights/lineheight/letterspacing максимально переносимы, glyph-perfect не предполагается. Иконки rasterizedизexactSVGpaths, background/paper/градиенты/тенине заменяют структуру.
6. Modal focus/dismiss/cancel, paid/unpaid/selected/locked/installed, высокий order pressure и предыдущаяпопытка проверяются отдельно от defaultscreens. Passed screenshots не закрывают runtimeповедение; passed tests не закрывают визуальнуюсверку.
7. ОтчётTelegramSavedMessages должен содержать все10пар, targetresolution, source/runtime build hashes, до/после и честные executed/notexecuted/known differences. Отправляетroot черезnativeTelegramDesktop; этот агент не отправляет сообщения пользователю/другим людям.

## 6. Повторяемость и артефакты

- `reference-css-rules.json`: полный ordered CSSparse с source line/media/declarations и SHA источника.
- `reference-selector-cascade.json`: exact-selector own-properties на1280×764/1920×1124; **не computedStyle** (inheritance/specificity разныхmatchingselectors не вычислялись).
- Reference capture path root: `outputs/UI-FIDELITY-QA/reference/1280x720/*.jpg` и аналогичныйFHD. Current/before/after должно иметьраздельныеpaths, не перетиратьдо.
- Финальные DOM metrics root: document scrollWidth/Height,computedfont,rootbounds иBCR основныхselectors. Без этихметрик natural contentheight не выдумывается изскриншота.

Текущий status: source mapping DONE; exact Unity patch BEFORE-SAVE; paired before/after comparison NOT RUN; Telegram report NOT SENT; render quality диагностика уархитектора. Норматив/баланс/HTML/чужиеисходники не изменены.
