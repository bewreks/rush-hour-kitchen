using System;
using System.Linq;
using UnityEngine.UIElements;
using RHK.Application.Contracts;
using RHK.Orders.Contracts;
namespace RHK.UI
{
 public sealed partial class GamePanel
 {
  private string DemandBiasText(DemandBias bias)=>localization.Text(bias==DemandBias.Hot?"text.7905e37165b5":bias==DemandBias.Cold?"text.221907617b5b":"text.2e90a89994e3");
  private string DemandAnnouncement(GameSnapshot state)
  {
   var d=state.DemandOutlook;if(d==null)return state.Campaign?.Condition??"";
   if(state.Shift.Phase==ShiftPhase.Preparation)return (state.Campaign?.Condition??"")+" · "+localization.Text("text.37b656156aca",(d.NextBurstTick??0)/600,(d.NextBurstTick??0)/10%60,d.LastArrivalTick/600,d.LastArrivalTick/10%60);
   if(d.IsWarning)return localization.Text("text.d299f3e35c43",(d.NextBurstTick.Value-d.Tick+9)/10,DemandBiasText(d.NextBias));
   if(d.IsFinishing)return localization.Text("text.c5c2c72a73c6");
   return d.IsBurst?localization.Text("text.720a85506e66",DemandBiasText(d.Bias)):localization.Text("text.a0f4fb963c01");
  }
  private string OrderWaitingText(OrderSnapshot order)
  {
   switch(order.WaitReason)
   {
    case OrderWaitReason.Working:return localization.Text("text.47375978f98a");
    case OrderWaitReason.Transport:return localization.Text("text.4a7facdb2ddf");
    case OrderWaitReason.Station:return localization.Text("text.3e9496d72b4f");
    case OrderWaitReason.Chef:return localization.Text("text.3e934ce0477a");
    case OrderWaitReason.Unavailable:return localization.Text("text.ea97e63e3825");
    case OrderWaitReason.Deadline:return localization.Text("text.69fec840ac5e");
    default:return localization.Text("text.93d8aae664e5");
   }
  }
  private string StopListStatus(GameSnapshot state)
  {
   return "Отказы: стоп-лист "+state.Shift.StopListDeclined+" · прочие "+state.Shift.OtherMissed;
  }
  void UpdateOrderEstimate(UnityEngine.UIElements.VisualElement row,OrderSnapshot order,GameSnapshot state)
  {
   var label=row.Q<UnityEngine.UIElements.Label>("order-slack");var estimate=state.Decisions?.Orders.FirstOrDefault(e=>e.OrderId==order.Id);label.style.display=estimate==null?UnityEngine.UIElements.DisplayStyle.None:UnityEngine.UIElements.DisplayStyle.Flex;
   row.Q<UnityEngine.UIElements.Button>().tooltip="Выбрать заказ, затем нажать повара. Начатый заказ переназначить нельзя.";if(estimate==null)return;
   label.EnableInClassList("slack-risk",estimate.Risk==DecisionRisk.AtRisk||estimate.Risk==DecisionRisk.Impossible||estimate.Risk==DecisionRisk.Unavailable);label.EnableInClassList("slack-tight",estimate.Risk==DecisionRisk.Tight);
   label.text=estimate.Risk==DecisionRisk.Impossible?localization.Text("text.865cff4184cd"):estimate.Risk==DecisionRisk.Unavailable?localization.Text("text.bda050585a00"):!estimate.SlackTicks.HasValue?localization.Text("text.0fd13c627925"):localization.Text("text.50ba351f0e04",estimate.SlackTicks>=0?"+":"−",(Math.Abs(estimate.SlackTicks.Value)+(estimate.SlackTicks<0?9:0))/10);
   label.tooltip=order.AssignedChefId==null?"Назначьте повара, чтобы получить прогноз выдачи. Минимум не включает ожидание команды.":estimate.Risk==DecisionRisk.Impossible?localization.Text("text.52bffca90364",(estimate.MinimumRemainingTicks.Value+9)/10):estimate.Risk==DecisionRisk.Unavailable?localization.Text("text.ad2f1b5a3a2c"):localization.Text("text.f8ff944813a2",Math.Max(0,(estimate.EstimatedFinishTick??state.Shift.Tick)-state.Shift.Tick)/10f,(estimate.SlackTicks??0)/10f);
  }
  static string StockPortionsText(int portions)
  {
   if(portions<=0)return "Продукты закончились";
   if(portions==1)return "Осталось на 1 блюдо";
   int last=portions%10,lastTwo=portions%100;string noun=last==1&&lastTwo!=11?"блюдо":last>=2&&last<=4&&(lastTwo<12||lastTwo>14)?"блюда":"блюд";
   return "Запаса на "+portions+" "+noun;
  }
  void RenderAdmissionData(GameSnapshot state)
  {
   var stop=screen.Q("stop-list");var notice=stop.Q<Label>("admission-assumption");
   if(notice==null){notice=new Label{name="admission-assumption"};notice.AddToClassList("card-detail");stop.Insert(1,notice);notice.style.fontSize=11;notice.style.marginTop=0;notice.style.marginBottom=0;}
   int unassigned=state.Shift.Orders.Count(o=>o.Status==OrderStatus.Active&&o.AssignedChefId==null);
   notice.text="Ещё заказ сейчас · без будущих заявок"+(unassigned>0?" · не учтены неназначенные: "+unassigned:"");
   foreach(var id in state.DraftMenu)
   {
    var button=screen.Q<Button>("close-recipe-"+id);button.parent.style.width=Length.Percent(100);
    var a=state.Decisions?.Admissions.FirstOrDefault(x=>x.RecipeId==id);
    string dish=state.Recipes.FirstOrDefault(r=>r.Id==id)?.Name??id;
    string action=state.Shift.ClosedRecipes.Contains(id)?"Возобновить приём":"Остановить приём";
    string detail=a==null?"Прогноз рассчитывается":StockPortionsText(a.AvailablePortions)+" · в работе "+a.Accepted+"\n"+(state.DemandOutlook?.IsFinishing==true?"Новых гостей больше нет":a.FinishTick.HasValue?"Ещё ≈"+((a.FinishTick.Value-a.SampleTick+9)/10)+" с"+(a.Payment<a.Price?" · риск":"")+"\nОплата ≈"+a.Payment+"/"+a.Price:a.Reason);
    button.text=dish+" · "+action+"\n"+detail;
    button.style.width=Length.Percent(100);button.style.marginLeft=0;button.style.marginBottom=3;button.style.minWidth=0;button.style.flexBasis=StyleKeyword.Auto;button.style.flexGrow=0;button.style.flexShrink=0;button.style.minHeight=62;button.style.paddingTop=4;button.style.paddingBottom=4;button.style.fontSize=12;button.style.whiteSpace=WhiteSpace.Normal;
    button.EnableInClassList("stock-low",a!=null&&a.AvailablePortions==1);button.EnableInClassList("stock-empty",a!=null&&a.AvailablePortions==0);
    button.style.borderLeftWidth=a!=null&&a.AvailablePortions<=1?4:1;button.style.borderLeftColor=a!=null&&a.AvailablePortions==0?(UnityEngine.Color)new UnityEngine.Color32(173,57,38,255):a!=null&&a.AvailablePortions==1?(UnityEngine.Color)new UnityEngine.Color32(190,111,12,255):(UnityEngine.Color)new UnityEngine.Color32(193,163,113,255);
    button.style.color=a!=null&&a.AvailablePortions==0?new UnityEngine.Color(.64f,.17f,.1f):a!=null&&a.AvailablePortions==1?new UnityEngine.Color(.58f,.30f,.02f):new UnityEngine.Color(.28f,.19f,.14f);
    if(a==null)continue;
    button.tooltip="Запас для новых заказов: уже зарезервированные продукты вычтены. Общие ингредиенты расходуются и другими блюдами; количества нельзя складывать. Стоп-лист меняется вручную, принятые заказы сохраняются. Оценка на момент "+(a.SampleTick/10f).ToString("0.0")+" с. Новый заказ назначен в конец очереди; неназначенные заказы не учтены. Локальные продукты, доступная выдача. Будущий спрос неизвестен.";
   }
  }
  void RenderDecisionForecast(GameSnapshot state)
  {
   var legend=screen.Q<UnityEngine.UIElements.Label>("order-forecast-legend");if(legend==null){legend=new UnityEngine.UIElements.Label{name="order-forecast-legend"};legend.AddToClassList("decision-legend");var list=screen.Q("order-list");list.parent.Insert(list.parent.IndexOf(list),legend);}
   legend.text=localization.Text("text.968bd8df14fa");legend.style.display=state.Decisions==null?UnityEngine.UIElements.DisplayStyle.None:UnityEngine.UIElements.DisplayStyle.Flex;
   var line=screen.Q<UnityEngine.UIElements.Label>("station-workloads");if(line==null){line=new UnityEngine.UIElements.Label{name="station-workloads"};line.AddToClassList("decision-loads");var stop=screen.Q("stop-list");stop.Insert(1,line);}
   line.style.display=DisplayStyle.None;if(state.Decisions==null)return;
   var loads=state.Decisions.Workloads.Where(w=>w.WorkTicks>0).ToArray();
   line.text=loads.Length==0?localization.Text(state.Decisions.Orders.Count==0?"text.e5a536e11347":"text.32f165898be9"):localization.Text("text.15d351b662b5",string.Join(" · ",loads.Select(w=>localization.Text("text.1d67d300b1b6",StationName(w.Kind),w.Stations>1?"×"+w.Stations:"",(w.MinimumDrainTicks+9)/10))));
   line.tooltip=string.Join("\n",loads.Select(w=>localization.Text("text.b2be77779d74",StationName(w.Kind)+" ["+w.ZoneId+"]",w.Stations,w.CompatibleChefs,w.PendingOperations,(w.WorkTicks+9)/10)));
  }
 }
}
