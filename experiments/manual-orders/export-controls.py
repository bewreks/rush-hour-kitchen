from pathlib import Path
import subprocess
root=Path(__file__).resolve().parents[2]
out=Path(__file__).resolve().parent/'generated'
out.mkdir(exist_ok=True)
def source(path):
 return subprocess.check_output(['git','show','587a56f6c46218132d6de882a5a932a7f36a1b9d:game/Assets/RushHourKitchen/'+path],cwd=root).decode('utf-8-sig')
s=source('Application/ShiftSimulation.cs').replace('ShiftSimulation','StageControlSimulation')
(out/'StageControlSimulation.cs').write_text(s,encoding='utf-8')
s=source('Staff/ChefWorkPolicy.cs').replace('class ChefWorkPolicy','class LegacyChefWorkPolicy').replace('StaffRoster.BalanceVersion','"recipe-specialization-v1"').replace('StaffRoster.CanWork(chef, operation)','(((chef.Skills==ChefSkill.Stove?ChefSkill.Universal:chef.Skills)&operation)==operation)')
(out/'LegacyChefWorkPolicy.cs').write_text(s,encoding='utf-8')
