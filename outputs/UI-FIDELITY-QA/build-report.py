"""Build the review PDF from immutable captures and verified run metadata."""
import json, hashlib, html
from pathlib import Path
from reportlab.pdfgen import canvas
from reportlab.lib.pagesizes import A3, landscape
from reportlab.lib.colors import HexColor
from reportlab.pdfbase import pdfmetrics
from reportlab.pdfbase.ttfonts import TTFont
from reportlab.platypus import Paragraph
from reportlab.lib.styles import ParagraphStyle
from reportlab.lib.utils import ImageReader

ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/'outputs/UI-FIDELITY-QA'
proof=json.loads((OUT/'FINAL-VERIFICATION.json').read_text(encoding='utf-8-sig'))
notes=json.loads((OUT/'SCREEN-COMPARISON.json').read_text(encoding='utf-8-sig'))
assert proof['tests']['failed']==0 and proof['tests']['skipped']==0
fonts=ROOT/'game/Assets/RushHourKitchen/UI/Resources/Fonts'
for name,file in [('Regular','Carlito-Regular.ttf'),('Bold','Carlito-Bold.ttf')]:pdfmetrics.registerFont(TTFont(name,str(fonts/file)))
W,H=landscape(A3);M=38;page=0
pdf=canvas.Canvas(str(OUT/'Rush-Hour-Kitchen-UI-Report.pdf'),pagesize=(W,H))
pdf.setTitle('Rush Hour Kitchen - перенос UI и качество рендера')
pdf.setAuthor('Rush Hour Kitchen / Codex')
style=ParagraphStyle('Body',fontName='Regular',fontSize=12,leading=16,textColor=HexColor('#493326'))
small=ParagraphStyle('Small',parent=style,fontSize=10,leading=13)
def text(s,x,y,width,sty=style):
 p=Paragraph(html.escape(s).replace('\n','<br/>'),sty);_,h=p.wrap(width,H);p.drawOn(pdf,x,y-h);return y-h-9
def begin(title,subtitle=''):
 global page
 page+=1;pdf.setFillColor(HexColor('#fffaf0'));pdf.rect(0,0,W,H,fill=1,stroke=0)
 pdf.setFillColor(HexColor('#493326'));pdf.setFont('Bold',24);pdf.drawString(M,H-43,title)
 if subtitle:text(subtitle,M,H-55,W-2*M,small)
 pdf.setStrokeColor(HexColor('#d5b68b'));pdf.line(M,30,W-M,30)
 pdf.setFont('Regular',9);pdf.drawString(M,17,'Rush Hour Kitchen · 3 декабря 2026 · HTML → UI Toolkit');pdf.drawRightString(W-M,17,str(page))
def image(path,x,y,w,h):
 path=Path(path);assert path.is_file(),path
 pdf.drawImage(ImageReader(str(path)),x,y,w,h,preserveAspectRatio=True,anchor='c',mask='auto')
def label(s,x,y):pdf.setFillColor(HexColor('#416e64'));pdf.setFont('Bold',12);pdf.drawString(x,y,s)
begin('Перенос интерфейса и качество моделей','Полный сравнительный отчёт: 11 состояний × 2 разрешения. Исходный HTML сохранён.')
y=H-105
for s in [
 'Что сделано: перенесены отдельные композиции экранов из HTML в модуль RHK.UI на UI Toolkit. Исправлены размеры колонок, сетки карточек, панели, команды, диалоги, типографика и иконки.',
 f"Проверки: {proof['tests']['edit_passed']} EditMode + {proof['tests']['play_passed']} PlayMode = {proof['tests']['passed']} PASS, 0 ошибок и пропусков. Проверки включают сохранение игровой логики, отсутствие переполнений, ввод и параметры рендера.",
 'Отдельно исправлены импорт цветов Blender, освещение внутренней стороны комнаты, сглаживание, четыре веса костей и прозрачность сетки. Новые модели персонажей не создавались.',
 'Снимки UI ниже сняты с производственных UXML/USS и GamePanel в контролируемых состояниях. Это проверка представления, а не утверждение, что вся кампания была пройдена на каждом кадре. Данные фикстур не служат примером расчёта экономики.',
 'Это близкий перенос композиции, а не пиксельная копия: Carlito отличается от Trebuchet; CSS и UI Toolkit по-разному рисуют градиенты и текст; настоящий игровой цикл содержит обязательные данные и команды, которых нет в статическом демо.',
]:y=text(s,M,y,W-2*M)
label('Прежний рендер',M,373);label('Исправленный рендер',W/2+10,373)
image(OUT/'final/render/before-material-0.jpg',M,62,(W-2*M-20)/2,300)
image(OUT/'final/render/after-material-0.jpg',W/2+10,62,(W-2*M-20)/2,300)
pdf.showPage()
begin('Как читать сравнения','Одинаковая рабочая область; служебная полоса прототипа исключена, изображения не растянуты.')
y=H-110
for s in [
 '1280×720: HTML открыт в viewport 1280×764; вырезан прямоугольник x=0, y=44, width=1280, height=720. Для Full HD: viewport 1920×1124 и такой же вырез 1920×1080.',
 'На 720p исходный HTML сам переполняется: меню +50 px, смена +6 px, итоги +23 px, улучшения +101 px. В игре сохранён весь обязательный контент без прокрутки; локальное уплотнение объяснено отдельно. Исходный HTML ради совпадения не менялся.',
 'Дом, меню и прочие страницы сравниваются относительно начала игрового выреза. HTML-dialog центрируется в полном viewport, поэтому после выреза его центр выше центра игрового кадра на 22 px. Native-dialog центрирован по игровому окну.',
 'Нативные снимки используют зафиксированный Web-профиль High (3), MSAA 2×, четыре веса костей, три источника света, Gamma и LDR. Это Editor-capture профиля, а не самостоятельное доказательство FPS браузера или слабого ноутбука.',
 'Исторический thumbnail показывает прежнюю верстку. У начальной серии before известна ошибка проекции подписей станций в диагностическом инструменте; по этим старым подписям геометрию моделей не оцениваем. Финальная серия эту ошибку исправляет.',
 'Допуск ширины карточек до 2 px учитывает округление дробных CSS-размеров в UI Toolkit и запас от переноса строки при масштабе 90–105%. Три колонки, два ряда, интервалы, видимость контролов и отсутствие перекрытий проверяются отдельно.',
 'Деньги, номера смен, доступность рецептов, выбранная станция и содержимое заказов зависят от состояния. Не заменяем данные настоящей игры числами HTML-демо. Контролируемые фикстуры намеренно содержат длинные условия для проверки границ.',
]:y=text(s,M,y,W-2*M)
text('Оригиналы кадров, геометрии, XML и хэши приложены к отчёту. Слуховая приёмка, пользовательская проверка понимания затора, полная Chrome/Edge-матрица и формальная ВМ 4 ГБ остаются открыты.',M,y,W-2*M)
pdf.showPage()
for screen in notes['screens']:
 for pair in screen['pairs']:
  size=pair['size'];begin(screen['title']+' · '+size,screen['reference_composition'])
  iw=(W-2*M-20)/2;ih=iw*9/16;top=H-103;bottom=top-ih
  label('Утверждённый HTML',M,top+9);label('UI Toolkit · новая версия',M+iw+20,top+9)
  image(ROOT/pair['reference'],M,bottom,iw,ih);image(ROOT/pair['after'],M+iw+20,bottom,iw,ih)
  bw=300;bh=bw*9/16;label('Историческая верстка',M,bottom-27);image(ROOT/pair['before'],M,bottom-42-bh,bw,bh)
  x=M+bw+26;tw=W-M-x;y=bottom-17
  y=text('Изменено: '+' '.join(screen['implementation_changes']),x,y,tw)
  y=text('Различия: '+' '.join(screen['residual_or_intentional_differences']),x,y,tw,small)
  y=text('Проверено: производственные UI-шаблоны, реальные размеры и состояния контролов; полный снимок без скрытого перекрытия. Числа и фон отражают указанную фикстуру.',x,y,tw,small)
  if screen['id'] in ['settings','tutorial']:y=text('Сравниваем устройство диалога; контекст за затемнением и этап подсказки у демо и реальной игры различаются.',x,y,tw,small)
  assert y>42,(screen['id'],size,y)
  pdf.showPage()
for extra,title in [('recovery','Восстановление сохранения'),('loading','Загрузка'),('loading-error','Ошибка загрузки'),('new-campaign-confirm','Подтверждение новой кампании'),('no-save-consent','Согласие на игру без сохранения')]:
 begin(title,'Дополнительное runtime-состояние: прямого аналога в HTML нет. Два размера производственного UI.')
 iw=(W-2*M-20)/2;ih=iw*9/16;top=H-105
 for column,size in enumerate(['1280x720','1920x1080']):
  x=M+column*(iw+20);label(size,x,top+8);image(OUT/f'final/runtime-portable/{size}-{extra}.png',x,top-ih,iw,ih)
 text('Это контролируемый вызов настоящей системы экранов, окон и лоадеров. Для ошибки загрузки используется намеренно отказавший тестовый порт; это не сообщение о дефекте опубликованной игры. Для восстановления и режима без сохранения показываются явные варианты действий, без молчаливого сброса прогресса.',M,top-ih-25,W-2*M)
 text('В этих кадрах проверяем принадлежность общей визуальной системе, читаемость, действия, владение и блокировку фонового ввода. Прямое пиксельное сравнение с отсутствующим HTML-экраном не заявляется.',M,top-ih-112,W-2*M)
 pdf.showPage()
begin('Почему модели выглядели плохо','Разделяем данные импорта, настройки рендера и исходную геометрию.')
y=H-105
for s in [
 '1. В Web-профиле было отключено сглаживание. Теперь MSAA 2×; это уменьшает ступеньки на краях. Профиль проверяется отдельно от более мощного Editor Ultra.',
 '2. Внутренние стороны стен не получали основной свет. Направление исправлено, добавлены два мягких заполняющих источника без теней. Только ключевой свет создаёт мягкую тень; дистанция 20 м покрывает комнату от фактической позиции камеры.',
 '3. Цвета нетекстурных материалов Blender экспортировались как scene-linear RGB и ошибочно попадали напрямую в Gamma-проект. Импорт теперь преобразует их из исходного manifest. Повторный запуск не умножает коррекцию; текстурные материалы и PNG не перекрашены.',
 '4. Web ограничивал персонажей двумя весами костей при импорте четырёх. Теперь используются четыре. Это исправляет качество деформации, а не заменяет проверку рига.',
 '5. Для сетки и маркеров введён явный shader с прямой альфой, без записи в depth. Зелёный и красный слои стали полупрозрачными; геометрические правила расстановки не менялись.',
 '6. Найдено и исправлено мерцание задней части окна выдачи: 11 перекрытий двух поверхностей самого модуля устранены смещением 16 вершин на 1 мм. Сквозной проём, монтажная точка, габариты, подход и остальные модели сохранены. Синхронизированы blend/GLB/FBX; проверены 72 луча проёма в двух вариантах сборки.',
 '7. Неровности ручек, лица и мелких силуэтов частично присутствуют в исходных моделях. Нормали и UV существуют; автоматическое упрощение Unity не было причиной такого силуэта. Карта нормалей не восстановит потерянную форму. Эти ограничения сохранены явно, без генерации новых персонажей.',
 'Blender-preview использует AgX и большие area lights; Unity здесь сохраняет Gamma/LDR. Поэтому даже исправленная сцена не объявляется идентичной офлайн-рендеру. Следующий художественный шаг при необходимости - адресная правка силуэта/ретопология существующих моделей и согласованная настройка света, а не слепое увеличение плотности сетки.',
]:y=text(s,M,y,W-2*M)
pdf.showPage()
begin('Проверка моделей со сторон','Одинаковые материалы, масштаб и камера; финальные диагностические ракурсы.')
for i,angle in enumerate([0,90,180,270]):
 x=M+(i%2)*(W/2-M+8);y=H-107-(i//2)*345
 label(str(angle)+'°',x,y+8);image(OUT/f'final/render/after-material-{angle}.jpg',x,y-310,(W-2*M-20)/2,310)
pdf.showPage()
begin('Опубликованная WebGL-сборка','Настоящий браузер, 1920×1080; исходник 0367cb0, Pages 59d421f. Контролируемые фикстуры здесь не используются.')
iw=(W-2*M-20)/2;ih=iw*9/16;top=H-105
for col,(name,title) in enumerate([('layout','Подготовка кухни'),('service','Рабочая смена')]):
 x=M+col*(iw+20);label(title,x,top+8);image(OUT/f'final/render/public-portable-{name}.jpg',x,top-ih,iw,ih)
y=top-ih-25
for s in proof.get('browser_summary',[]):y=text(s,M,y,W-2*M)
text('Проверены все 11 файлов опубликованной сборки: HTTP 200, совпадающий SHA-256 и корректные MIME. Наблюдавшиеся warning/error в консоли отсутствуют. Это ограниченный smoke-прогон; полную пользовательскую приёмку и формальную ВМ он не заменяет.',M,y,W-2*M)
pdf.showPage()
begin('Проверки, доставка и оставшиеся границы','Автотесты не заменяют слуховую и пользовательскую приёмку.')
y=H-110
for s in [
 f"Автотесты: {proof['tests']['passed']} PASS. EditMode {proof['tests']['edit_passed']}; PlayMode {proof['tests']['play_passed']}. Нет failed/skipped. Файлы XML, build GUID, размеры, HTTP/SHA и область browser-smoke доступны в FINAL-VERIFICATION.json.",
 'Повторно проверены контракты UI, владение окнами и лоадерами, экономика/сохранения, Input System и расстановка. Добавлены проверки реальных пропорций референса, SVG-иконок, совместимого Navigate и графического импорта/альфа-смешивания.',
 'Нативные снимки и build относятся к новой версии. Прежние 373 теста, Web8 и полный шестисменный browser-прогон сохранены как исторические доказательства своих сборок; их FPS не переносится автоматически на новый свет и сглаживание.',
 'Источник на GitHub: https://github.com/bewreks/rush-hour-kitchen . Игра: https://bewreks.github.io/rush-hour-kitchen/ . Точные commit/build идентификаторы находятся в сопроводительном отчёте.',
 'Не закрыты этим отчётом: слуховое утверждение музыки/эффектов пользователем; объяснение затора и улучшенный повтор; полная native Chrome/Edge focus/held-матрица; формальная ВМ с 4 ГБ; длительность содержательной игры человеком. Наличие неизвестных ошибок исключить автотестами нельзя.',
 'Шрифты: встроенные Carlito Regular/Bold SDF и Noto Sans Symbols 2 под SIL OFL. Проверено покрытие кириллицы и символов без шрифтов ОС; исправлена обнаруженная в Web замена галочек и валюты квадратиками. Линейные иконки растеризованы из SVG paths HTML. Генерация новых 3D-моделей не выполнялась.',
]:y=text(s,M,y,W-2*M)
for s in proof.get('browser_summary',[]):y=text(s,M,y,W-2*M)
pdf.showPage();pdf.save()
print(json.dumps({'pages':page,'pdf':str(OUT/'Rush-Hour-Kitchen-UI-Report.pdf'),'bytes':(OUT/'Rush-Hour-Kitchen-UI-Report.pdf').stat().st_size},ensure_ascii=False))
