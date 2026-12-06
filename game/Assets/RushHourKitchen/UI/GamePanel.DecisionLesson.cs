using RHK.Application.Contracts;
using UnityEngine.UIElements;
namespace RHK.UI
{
 public sealed partial class GamePanel
 {
  void RenderDecisionCoach(GameSnapshot state)
  {
   var hint=screen.Q<Label>("manual-queue-help");if(hint==null){hint=new Label{name="manual-queue-help"};hint.AddToClassList("card-detail");inspector.Insert(1,hint);}
   var title=screen.Q<Label>("page-title");title.text=SimulationRules.DefaultLateWindowTicks==0?"Тест · срок":"Тест · L40";title.tooltip="Эксперимент: ручное назначение, "+(SimulationRules.DefaultLateWindowTicks==0?"обычный дедлайн":"линейная оплата L=40 секунд");title.style.flexShrink=1;title.style.maxWidth=130;
   hint.text="Выберите заказ, затем повара внизу. ↑ ↓ меняют очередь, «Вернуть» снимает назначение. После начала исполнитель закреплён. Команды доступны на паузе. Стоп-лист закрывает только будущий спрос.";
  }
 }
}
