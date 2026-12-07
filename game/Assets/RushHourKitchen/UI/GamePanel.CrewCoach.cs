using System.Linq;
using RHK.Application.Contracts;
using UnityEngine.UIElements;
namespace RHK.UI
{
 public sealed partial class GamePanel
 {
  VisualElement crewCoachScreen,crewMentor;Button crewMentorSkip;Controls.AnchoredPopup crewMentorPopup;Controls.TutorialSpotlight crewSpotlight;
  void RenderCrewSelectionCoach(GameSnapshot state)
  {
   bool show=state.Page==GamePage.Kitchen&&state.Campaign?.ShiftNumber==2&&state.Campaign.TutorialVisible&&state.Campaign.Tutorial==TutorialStep.ChooseCrew;
   if(crewCoachScreen!=screen){crewCoachScreen=screen;crewMentor=null;crewMentorPopup=null;crewSpotlight=null;crewMentorSkip=null;}
   if(crewMentor==null&&show)
   {
    var spotlight=crewSpotlight=new Controls.TutorialSpotlight(host.Transients);var mentor=crewMentor=CreateMentorCard("crew-selection-coach",out var speech);speech.Add(new Label{name="crew-selection-instruction"});
    var popup=crewMentorPopup=new Controls.AnchoredPopup(host.Transients,mentor,380,true,accessibility?.LoadAccessibility().ReduceMotion??false);var skip=crewMentorSkip=CreateMentorSkip(host.Transients,"crew-selection-skip",()=>Send(new GameAction(GameActionKind.SkipTutorial)),bindings);
    bindings.Own(()=>{spotlight.Dispose();popup.Dispose();skip.RemoveFromHierarchy();});ApplyReferenceTypography(mentor);
   }
   crewMentorPopup?.SetVisible(show);if(crewMentorSkip!=null)crewMentorSkip.style.display=show?DisplayStyle.Flex:DisplayStyle.None;crewSpotlight?.SetTarget(show?screen.Q("crew-cards"):null,show);
   if(show){crewMentor.Q<Label>("crew-selection-instruction").text=state.DraftCrew.Count==2?"Сегодня больше горячих заказов. Убери повара холодного цеха: к Тимуру лучше взять повара горячего цеха или универсала.":"Выбери повара горячего цеха или универсала. Вместе с Тимуром они смогут быстрее готовить горячие блюда.";crewMentor.Q<Label>("crew-selection-instruction").style.whiteSpace=WhiteSpace.Normal;crewMentorPopup.SetAnchor(screen.Q("crew-cards"),true);}
   foreach(var pair in crewButtons){if(show){pair.Value.SetEnabled(TutorialInteractionPolicy.CanChooseChef(state,pair.Key));pair.Value.tooltip=pair.Value.enabledSelf?"":"В этом уроке выбираем повара горячего цеха или универсала к Тимуру.";}bool target=show&&TutorialInteractionPolicy.CanChooseChef(state,pair.Key);pair.Value.EnableInClassList("crew-tutorial-choice",target);}
  }
 }
}
