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
   if(state.Shift.IsFinishingAfterClose)return "Время смены вышло. Доготавливаем заказы без зачёта в цель смены.";
   var d=state.DemandOutlook;if(d==null)return state.Campaign?.Condition??"";
   if(state.Shift.Phase==ShiftPhase.Preparation)return (state.Campaign?.Condition??"")+" · "+localization.Text("text.37b656156aca",(d.NextBurstTick??0)/600,(d.NextBurstTick??0)/10%60,d.LastArrivalTick/600,d.LastArrivalTick/10%60);
   if(d.IsFinishing)return "Новых гостей больше не будет. Завершаем заказы.";
   if(d.IsBurst)return "Наплыв гостей идёт · "+DemandBiasText(d.Bias);
   if(d.NextBurstTick.HasValue)
   {
    int seconds=Math.Max(0,(d.NextBurstTick.Value-d.Tick+9)/10);
    return "До наплыва гостей "+(seconds/60).ToString("00")+":"+(seconds%60).ToString("00")+" · "+DemandBiasText(d.NextBias);
   }
   return localization.Text("text.a0f4fb963c01");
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
   if(portions<=0)return "Свободных продуктов нет";
   if(portions==1)return "Осталось на 1 блюдо";
   int last=portions%10,lastTwo=portions%100;string noun=last==1&&lastTwo!=11?"блюдо":last>=2&&last<=4&&(lastTwo<12||lastTwo>14)?"блюда":"блюд";
   return "Запаса на "+portions+" "+noun;
  }
  void RenderAdmissionData(GameSnapshot state)
  {
   var stop=screen.Q("stop-list");var notice=stop.Q<Label>("admission-assumption");
   if(notice==null)
   {
    var heading=stop.Q<Label>(className:"card-title");var row=new VisualElement{name="stop-list-heading"};row.style.flexDirection=FlexDirection.Row;row.style.justifyContent=Justify.SpaceBetween;row.style.alignItems=Align.Center;row.style.alignSelf=Align.Stretch;row.style.flexShrink=0;stop.Insert(0,row);
    notice=new Label{name="admission-assumption"};notice.AddToClassList("card-detail");notice.style.fontSize=10.5f;notice.style.marginTop=0;notice.style.marginBottom=0;notice.style.flexShrink=1;row.Add(notice);row.Add(heading);heading.style.fontSize=14;heading.style.marginTop=0;heading.style.marginBottom=0;
   }
   bool allClosed=state.DraftMenu.Count>0&&state.DraftMenu.All(id=>state.Shift.ClosedRecipes.Contains(id));
   int accepted=state.Shift.Orders.Count(o=>o.Status==OrderStatus.Active);
   notice.text=allClosed?"Приём закрыт · принято: "+accepted:"Остаток без резервов";
   notice.tooltip=allClosed?"Приём всех блюд закрыт. Новые заказы не принимаются. Ранее принято: "+accepted+".":"Остаток — свободные порции, без резервов принятых заказов.";
   notice.style.display=DisplayStyle.Flex;
   notice.EnableInClassList("stock-low",allClosed);
   foreach(var id in state.DraftMenu)
   {
    var button=screen.Q<Button>("close-recipe-"+id);button.parent.style.width=Length.Percent(100);
    var a=state.Decisions?.Admissions.FirstOrDefault(x=>x.RecipeId==id);
    string dish=state.Recipes.FirstOrDefault(r=>r.Id==id)?.Name??id;
    bool closed=state.Shift.ClosedRecipes.Contains(id);
    string detail=a==null?"Остаток уточняется":StockPortionsText(a.AvailablePortions)+" · в работе "+a.Accepted;
    button.text=dish+(closed?" · Приём закрыт":"")+"\n"+detail;button.EnableInClassList("selected",closed);button.style.opacity=1;
    button.style.width=Length.Percent(100);button.style.marginLeft=0;button.style.marginBottom=3;button.style.minWidth=0;button.style.flexBasis=StyleKeyword.Auto;button.style.flexGrow=0;button.style.flexShrink=0;button.style.minHeight=48;button.style.paddingTop=4;button.style.paddingBottom=4;button.style.fontSize=12;button.style.whiteSpace=WhiteSpace.Normal;
    button.EnableInClassList("stock-low",a!=null&&a.AvailablePortions==1);button.EnableInClassList("stock-empty",a!=null&&a.AvailablePortions==0);
    button.style.borderLeftWidth=a!=null&&a.AvailablePortions<=1?4:1;button.style.borderLeftColor=a!=null&&a.AvailablePortions==0?(UnityEngine.Color)new UnityEngine.Color32(173,57,38,255):a!=null&&a.AvailablePortions==1?(UnityEngine.Color)new UnityEngine.Color32(190,111,12,255):(UnityEngine.Color)new UnityEngine.Color32(193,163,113,255);
    button.style.color=a!=null&&a.AvailablePortions==0?new UnityEngine.Color(.64f,.17f,.1f):a!=null&&a.AvailablePortions==1?new UnityEngine.Color(.58f,.30f,.02f):new UnityEngine.Color(.28f,.19f,.14f);
    if(a==null)continue;
    button.tooltip=(closed?"Приём закрыт. Нажми, чтобы возобновить.":"Приём открыт. Нажми, чтобы остановить.")+" Принятые заказы сохраняются. Резервы уже вычтены из остатка.";
   }
  }
  void RenderDecisionForecast(GameSnapshot state)
  {
   var legend=screen.Q<UnityEngine.UIElements.Label>("order-forecast-legend");if(legend==null){legend=new UnityEngine.UIElements.Label{name="order-forecast-legend"};legend.AddToClassList("decision-legend");var list=screen.Q("order-list");list.parent.Insert(list.parent.IndexOf(list),legend);}
   legend.text=localization.Text("text.968bd8df14fa");legend.style.display=DisplayStyle.None;
   var line=screen.Q<UnityEngine.UIElements.Label>("station-workloads");if(line==null){line=new UnityEngine.UIElements.Label{name="station-workloads"};line.AddToClassList("decision-loads");var stop=screen.Q("stop-list");stop.Insert(1,line);}
   line.style.display=DisplayStyle.None;if(state.Decisions==null)return;
   var loads=state.Decisions.Workloads.Where(w=>w.WorkTicks>0).ToArray();
   line.text=loads.Length==0?localization.Text(state.Decisions.Orders.Count==0?"text.e5a536e11347":"text.32f165898be9"):localization.Text("text.15d351b662b5",string.Join(" · ",loads.Select(w=>localization.Text("text.1d67d300b1b6",StationName(w.Kind),w.Stations>1?"×"+w.Stations:"",(w.MinimumDrainTicks+9)/10))));
   line.tooltip=string.Join("\n",loads.Select(w=>localization.Text("text.b2be77779d74",StationName(w.Kind)+" ["+w.ZoneId+"]",w.Stations,w.CompatibleChefs,w.PendingOperations,(w.WorkTicks+9)/10)));
  }
 }
}
