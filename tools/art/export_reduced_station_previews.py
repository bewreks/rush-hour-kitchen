from pathlib import Path
from PIL import Image
import json,hashlib
R=Path(__file__).resolve().parents[2];UI=R/'outputs/ui-prototype/assets';OUT=R/'game/Assets/RushHourKitchen/UI/Resources/UIReference/StationPreviews';records=[]
for name,key in [('fridge','fridge'),('prep-counter','prep'),('single-stove','stove'),('assembly-counter','assembly')]:
 for turn in range(4):
  source=UI/(name+'-layer.png' if turn==0 else name+'-r'+str(turn*90)+'-layer.png');image=Image.open(source).convert('RGBA');box=image.getchannel('A').getbbox();assert box
  image=image.crop(box);image.thumbnail((480,480),Image.Resampling.LANCZOS);canvas=Image.new('RGBA',(512,512));canvas.alpha_composite(image,((512-image.width)//2,(512-image.height)//2));target=OUT/(key+'-'+str(turn)+'.png');canvas.save(target)
  records.append({'id':key,'rotation':turn,'source':str(source.relative_to(R)),'sha256':hashlib.sha256(target.read_bytes()).hexdigest()})
(R/'outputs/GEOMETRY-QA/reduction/station-preview-provenance.json').write_text(json.dumps(records,indent=2));print('STATION_PREVIEWS_REFRESHED',len(records))
