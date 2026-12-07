using System.Linq;
using RHK.Staff.Contracts;
namespace RHK.Application.Contracts
{
 public static class TutorialInteractionPolicy
 {
  public static bool Active(GameSnapshot s)=>s?.Campaign?.DecisionLesson!=null||s?.Campaign?.TutorialVisible==true;
  public static bool Allows(GameSnapshot s,GameAction a)
  {
   if(!Active(s))return true;if(a.Kind==GameActionKind.LoseFocus||a.Kind==GameActionKind.CloseSettings)return true;
   var lesson=s.Campaign.DecisionLesson;
   if(lesson!=null)
   {
    if(a.Kind==GameActionKind.DismissDecisionLesson)return true;
    if(lesson.Step==DecisionLessonStep.ManualAssign)return a.Kind==GameActionKind.AssignOrder&&a.TargetId==lesson.OrderId.ToString();
    if(lesson.Step==DecisionLessonStep.AdmissionHint)return a.Kind==GameActionKind.SetRecipeClosed&&a.TargetId==lesson.RecipeId&&a.Flag;
    if(lesson.Step==DecisionLessonStep.ReopenReady)return a.Kind==GameActionKind.SetRecipeClosed&&a.TargetId==lesson.RecipeId&&!a.Flag;
    return a.Kind==GameActionKind.ContinueDecisionLesson;
   }
   if(a.Kind==GameActionKind.SkipTutorial||a.Kind==GameActionKind.DismissTutorial)return true;
   return s.Campaign.Tutorial==TutorialStep.ChooseCrew&&s.Campaign.ShiftNumber==2&&a.Kind==GameActionKind.ToggleChef&&CanChooseChef(s,a.TargetId);
  }
  public static bool CanChooseChef(GameSnapshot s,string id)
  {
   if(s.DraftCrew.Contains(id))return s.DraftCrew.Count==2&&id!="timur";
   var chef=s.Crew.FirstOrDefault(c=>c.Id==id);
   return s.DraftCrew.Count<2&&chef!=null&&(chef.Specialization==ChefSkill.Stove||chef.Specialization==ChefSkill.Universal);
  }
  public static CommandResult Rejected()=>new CommandResult(FailureCode.InvalidPhase,"Сначала заверши шаг обучения или пропусти его.");
 }
}
