"""Build the public one-page pitch. Uses only public project facts, no applicant data."""
from pathlib import Path
from reportlab.pdfgen import canvas
from reportlab.lib.colors import HexColor
from reportlab.pdfbase import pdfmetrics
from reportlab.pdfbase.ttfonts import TTFont
from reportlab.platypus import Paragraph
from reportlab.lib.styles import ParagraphStyle
from pypdf import PdfReader

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / 'docs/onepager.pdf'
pdfmetrics.registerFont(TTFont('Pitch', 'C:/Windows/Fonts/arial.ttf'))
pdfmetrics.registerFont(TTFont('PitchBold', 'C:/Windows/Fonts/arialbd.ttf'))
pdfmetrics.registerFontFamily('Pitch', normal='Pitch', bold='PitchBold')
W,H = 595.276,841.89
ink, muted, teal, cream, rust = map(HexColor, ['#382C25','#66594F','#28655F','#FAF5E9','#A4492D'])
c = canvas.Canvas(str(OUT), pagesize=(W,H), invariant=1)
c.setTitle('Rush Hour Kitchen | Шеф смены - One-pager')
c.setAuthor('Rush Hour Kitchen')
c.setFillColor(cream);c.rect(0,0,W,H,fill=1,stroke=0)
def label(text,x,y,size=10,color=ink,font='Pitch'):
    c.setFillColor(color);c.setFont(font,size);c.drawString(x,y,text)
def para(text,x,top,width,size=10.4,leading=14,color=ink):
    p=Paragraph(text,ParagraphStyle('p',fontName='Pitch',fontSize=size,leading=leading,textColor=color))
    _,h=p.wrap(width,1000);p.drawOn(c,x,top-h);return top-h
def section(title,text,x,top,width):
    label(title,x,top,11,teal,'PitchBold')
    return para(text,x,top-12,width)-25

label('ОДИНОЧНАЯ ТАКТИКА / УПРАВЛЕНИЕ КУХНЕЙ',34,805,9,teal,'PitchBold')
label('ШЕФ СМЕНЫ',32,765,34,ink,'PitchBold')
label('Rush Hour Kitchen',34,743,14,rust)
para('Тесная кухня. Два повара. Ты решаешь, какой заказ успеет к выдаче.',34,721,W-68,14,19)
c.setFillColor(teal);c.roundRect(34,634,W-68,47,9,fill=1,stroke=0)
label('ИГРАТЬ В БРАУЗЕРЕ',47,662,9,HexColor('#FFFFFF'),'PitchBold')
label('bewreks.github.io/rush-hour-kitchen/',47,644,12,HexColor('#FFFFFF'))
c.linkURL('https://bewreks.github.io/rush-hour-kitchen/',(34,634,W-34,681),relative=0)
label('8 смен  /  6 рецептов  /  6 сотрудников  /  активная пауза',34,615,10,muted)
col=(W-84)/2; lx=34;rx=50+col
left=section('ЧТО ДЕЛАЕТ ИГРОК',
    'До смены выбирает три блюда, закупает продукты, расставляет станции и выводит двух поваров. '
    'Во время наплыва назначает каждый заказ конкретному сотруднику, меняет очередь и закрывает перегруженное блюдо стоп-листом. '
    'Пробел останавливает время для спокойного решения. После смены игрок разбирает задержки, выбирает одно улучшение или повторяет попытку.',lx,585,col)
left=section('ГЛАВНАЯ ИДЕЯ',
    'Меню задаёт нагрузку на кухню. Дорогой бургер может занять плиту и задержать суп; лишняя станция отнимает деньги и место, '
    'а короткий путь повара освобождает время для следующего заказа. Меню, расстановка и ручные назначения работают как одна задача.',lx,left,col)
left=section('ПОЧЕМУ ХОЧЕТСЯ ПОВТОРИТЬ',
    'Цель - выдавать заказы в срок и сохранить деньги. Видимые очереди и отчёт о потерях помогают понять, где возник затор. '
    'Повтор с тем же спросом позволяет сравнить два плана. Новые рецепты, остров в кухне, ограничение закупки мяса и две адресные выдачи меняют задачу по ходу кампании.',lx,left,col)
right=section('АУДИТОРИЯ И ПРОДАЖА',
    'Для любителей компактных управленческих игр и оптимизации процессов. План полной версии - премиальная одиночная игра для Windows в Steam. '
    'Уютная изометрия делает процесс понятным по одному экрану; короткие смены поддерживают повторные попытки. '
    'Коммерческий спрос и цена - гипотезы для проверки демоверсией, внешними тестами и интересом к странице Steam.',rx,585,col)
right=section('ПЛАН ДО 6 МЕСЯЦЕВ',
    '<b>1:</b> внешние тесты, темп и длительность.<br/>'
    '<b>2:</b> редактор смен, стабильные сохранения.<br/>'
    '<b>3:</b> рецепты, оборудование, кухни.<br/>'
    '<b>4:</b> кампания целиком, заморозка контента.<br/>'
    '<b>5:</b> баланс, обучение, графика и звук.<br/>'
    '<b>6:</b> совместимость, исправления, выпуск.<br/>'
    'Потолок: 4 кухни, 18-24 смены, до 12 рецептов и 8 типов оборудования. '
    'Расчёт: один разработчик на полной занятости, AI и точечная помощь по арту/звуку. При отставании сокращается контент.',rx,right,col)
assert min(left,right)>155,(left,right)
c.setStrokeColor(HexColor('#D6CAB9'));c.line(34,155,W-34,155)
para('<b>СЕЙЧАС:</b> WebGL-прототип на Unity 6000.3.24f1 / C#, UI Toolkit, Input System, VContainer. '
     'Восемь смен дают 32 минуты обслуживания; подготовка и повторы добавляют игровое время. '
     '30 минут первого прохождения новым игроком пока не измерены.',34,141,W-68,9.1,12,muted)
para('<b>AI:</b> Codex - код, проверки и документация; TRELLIS - геометрия; ACE-Step 1.5 - музыка. '
     'Blender - обработка моделей; SFX - процедурный синтез. Правила и принятие результатов остаются за автором.',34,91,W-68,9.1,12,muted)
label('ПРОТОТИП / 08.12.2026',34,27,8,muted)
label('github.com/bewreks/rush-hour-kitchen',326,27,8,teal)
c.linkURL('https://github.com/bewreks/rush-hour-kitchen',(324,23,W-34,37),relative=0)
c.showPage();c.save()
reader=PdfReader(OUT)
assert len(reader.pages)==1
text=reader.pages[0].extract_text()
for value in ['ШЕФ СМЕНЫ','ЧТО ДЕЛАЕТ ИГРОК','ПЛАН ДО 6 МЕСЯЦЕВ','32 минуты','30 минут']:
    assert value in text,value
print(f'PASS: one page, embedded Cyrillic fonts, {len(text)} extracted characters; {OUT}')
