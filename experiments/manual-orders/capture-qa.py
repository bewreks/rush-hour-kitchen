from pathlib import Path
from PIL import Image
import hashlib,json
root=Path(__file__).resolve().parent
captures=root/'results/captures'
frames=[];bounds=[]
for i in range(24):
    im=Image.open(captures/f'arrow-{i:02d}-1280x720.png').convert('RGB')
    w,h=im.size;pixels=list(im.get_flattened_data());pending={n for n,p in enumerate(pixels) if p==(232,173,67)};components=[]
    while pending:
        queue=[pending.pop()];component=[]
        while queue:
            n=queue.pop();component.append(n)
            for neighbor in (n-1,n+1,n-w,n+w):
                if neighbor in pending:pending.remove(neighbor);queue.append(neighbor)
        components.append(component)
    largest=max(components,key=len);xs=[n%w for n in largest];ys=[n//w for n in largest];box=(min(xs),min(ys),max(xs)+1,max(ys)+1)
    assert box[2]-box[0]<95 and box[3]-box[1]<95,('arrow escaped its local bounds',box)
    bounds.append(box);frames.append(im.crop((870,330,1278,655)))
assert max(b[3] for b in bounds)-min(b[3] for b in bounds)>=10,'arrow did not visibly move'
frames[0].save(captures/'mentor-arrow.gif',save_all=True,append_images=frames[1:],duration=120,loop=0,optimize=True)
clouds=[Image.open(captures/f'chef-arrival-{i:02d}.png').convert('RGB') for i in range(40)]
assert len({hashlib.sha256(im.tobytes()).hexdigest() for im in clouds})>25,'arrival did not animate'
clouds[0].save(captures/'chef-arrival.gif',save_all=True,append_images=clouds[1:],duration=50,loop=0,optimize=True)
(root/'results/animation-qa.json').write_text(json.dumps({'arrowFrames':24,'arrowFrameMs':120,'arrowGoldComponentBounds':bounds,'arrowTravelPx':max(b[3] for b in bounds)-min(b[3] for b in bounds),'arrivalFrames':40,'arrivalFrameMs':50,'arrivalDurationSeconds':1.6,'revealAtSeconds':.3},indent=2))
print('Animation captures verified, arrow travel',max(b[3] for b in bounds)-min(b[3] for b in bounds),'px')
