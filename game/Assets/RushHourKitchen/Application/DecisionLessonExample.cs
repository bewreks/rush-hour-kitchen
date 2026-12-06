using System.Linq;
using RHK.Application.Contracts;
using RHK.Orders;
using RHK.Staff;
using RHK.Staff.Contracts;
using RHK.Kitchen.Contracts;
namespace RHK.Application
{
 public static class DecisionLessonExample
 {
  public static DecisionLessonView Create(IChefWorkPolicy policy=null)
  {
   policy=policy??new ChefWorkPolicy();var chef=StaffRoster.All.Single(c=>c.Id=="timur");
   int Duration(string id){var recipe=PlanningRecipes.All.Single(r=>r.Id==id);var step=recipe.Steps.Single(s=>s.Station==StationKind.Stove);return OperationTiming.WorkTicks(step.BaseTicks,policy.DurationTenths(chef,ChefSkill.Stove,true),false);}
   int soup=Duration("soup"),burger=Duration("burger");
   // Schematic: two prepared dishes share a stove, then the burger needs 6 s elsewhere.
   // Earlier deadline alone selects soup, but burger has less completion slack.
   int Served(bool urgentFirst){int clock=0,count=0;var work=urgentFirst?new[]{burger,soup}:new[]{soup,burger};var deadlines=urgentFirst?new[]{270,250}:new[]{250,270};var tails=urgentFirst?new[]{60,0}:new[]{0,60};for(int i=0;i<2;i++){clock+=work[i];if(clock+tails[i]<=deadlines[i])count++;}return count;}
   return new DecisionLessonView(soup,burger,Served(false),Served(true),PlanningRecipes.All.Single(r=>r.Id=="soup").Price);
  }
 }
}
