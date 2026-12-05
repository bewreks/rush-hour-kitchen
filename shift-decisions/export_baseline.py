from pathlib import Path
import subprocess
root=Path(__file__).resolve().parents[1]
commit='bdfc60fdf288623b70792159b5ba8398456c0d96'
modules={'Core','Localization','Application','Application.Contracts','Campaign','Campaign.Contracts','Economy','Economy.Contracts','Kitchen','Kitchen.Contracts','Orders','Orders.Contracts','Staff','Staff.Contracts'}
files=subprocess.check_output(['git','ls-tree','-r','--name-only',commit,'game/Assets/RushHourKitchen'],cwd=root,text=True).splitlines()
for file in files:
 p=Path(file)
 if p.suffix!='.cs' or p.parent.name not in modules:continue
 dest=root/'work/shift-decisions/baseline-src'/p.parent.name/p.name;dest.parent.mkdir(parents=True,exist_ok=True)
 dest.write_bytes(subprocess.check_output(['git','show',commit+':'+file],cwd=root))
print('Exported exact committed baseline domain; no checkout mutation')
