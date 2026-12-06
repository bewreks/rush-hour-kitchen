using System.Linq;
using RHK.Application.Contracts;
using UnityEngine.UIElements;
namespace RHK.UI
{
 public sealed partial class GamePanel
 {
  void RenderCrewSelectionCoach(GameSnapshot state)
  {
   bool show=state.Page==GamePage.Kitchen&&state.Campaign?.ShiftNumber==2&&state.Campaign.TutorialVisible&&state.Campaign.Tutorial==TutorialStep.ChooseCrew;
   var hint=screen.Q("crew-selection-coach");if(hint==null&&show){hint=new VisualElement{name="crew-selection-coach"};hint.AddToClassList("crew-selection-coach");hint.Add(new Label{name="crew-selection-instruction"});AddButton(hint,"crew-selection-skip",localization.Text("text.35716d53aa28"),()=>Send(new GameAction(GameActionKind.SkipTutorial)));crewBar.Insert(1,hint);ApplyReferenceTypography(hint);ReferenceButtons(hint);}
   if(hint!=null){hint.style.display=show?DisplayStyle.Flex:DisplayStyle.None;hint.Q<Label>("crew-selection-instruction").text=localization.Text(state.DraftCrew.Count==2?"text.ab382f8a8340":"text.14dd8b039e5b");}
   foreach(var pair in crewButtons){bool target=show&&(state.DraftCrew.Count==2?state.DraftCrew.Contains(pair.Key):!state.Shift.CrewAssignments.Any(c=>c.ChefId==pair.Key));pair.Value.EnableInClassList("crew-tutorial-choice",target);}
  }
 }
}
