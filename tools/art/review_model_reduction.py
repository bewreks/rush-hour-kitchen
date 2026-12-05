"""Matched before/after contact sheets and silhouette measurements, no asset edits."""
from pathlib import Path
from PIL import Image,ImageDraw,ImageFont,ImageChops,ImageStat
import json
R=Path(__file__).resolve().parents[2];ROOT=R/'outputs/GEOMETRY-QA/reduction';font=ImageFont.truetype('C:/Windows/Fonts/arial.ttf',18)
metrics=[]
for folder in ROOT.iterdir():
 if not folder.is_dir():continue
 for before in sorted(folder.glob('*-before.png')):
  after=before.with_name(before.name.replace('-before','-after'))
  if not after.exists():continue
  a=Image.open(before).convert('RGBA');b=Image.open(after).convert('RGBA');ma=a.getchannel('A').point(lambda x:255 if x>127 else 0);mb=b.getchannel('A').point(lambda x:255 if x>127 else 0)
  inter=ImageChops.darker(ma,mb);union=ImageChops.lighter(ma,mb);iou=sum(inter.getdata())/max(1,sum(union.getdata()))
  diff=ImageChops.difference(a.convert('RGB'),b.convert('RGB'));mean=sum(ImageStat.Stat(diff,inter).mean)/3
  metrics.append({'id':folder.name,'view':before.stem.removesuffix('-before'),'silhouetteIoU':iou,'meanColorDifference255':mean})
def sheet(name,rows):
 out=Image.new('RGB',(1024,len(rows)*280),(238,230,212));d=ImageDraw.Draw(out)
 for row,(folder,view) in enumerate(rows):
  for column,version in enumerate(['before','after']):
   image=Image.open(ROOT/folder/(view+'-'+version+'.png')).convert('RGBA');image.thumbnail((512,256));bg=Image.new('RGBA',image.size,(214,204,182,255));bg.alpha_composite(image)
   out.paste(bg.convert('RGB'),(column*512+(512-image.width)//2,row*280+24));d.text((column*512+10,row*280+3),folder+' / '+view+' / '+version,font=font,fill=(38,36,32))
 out.save(ROOT/(name+'.jpg'),quality=92)
sheet('stations-comparison',[(n,'rest-0') for n in ['fridge','prep-counter','single-stove','assembly-counter']])
for chef in ['chef-prep','chef-cook']:sheet(chef+'-comparison',[(chef,p) for p in ['rest-0','rest-90','walk-0','prep-0','cook-0','assembly-0','carry-0']])
roomrows=[(n,'front') for n in ['room','kitchen-a','kitchen-b','kitchen-c'] if (ROOT/n/'front-after.png').exists()]
if roomrows:sheet('rooms-comparison',roomrows)
(ROOT/'visual-metrics.json').write_text(json.dumps(metrics,indent=2));print(json.dumps({'views':len(metrics),'minimumSilhouetteIoU':min(m['silhouetteIoU'] for m in metrics),'maximumMeanColorDifference255':max(m['meanColorDifference255'] for m in metrics)},indent=2))
