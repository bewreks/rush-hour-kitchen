using System.Collections.Generic;
using System.Linq;
using RHK.Application.Contracts;
using UnityEngine;
using UnityEngine.UIElements;
namespace RHK.UI
{
 public sealed partial class GamePanel
 {
  readonly Dictionary<Button,bool> tutorialDisabled=new Dictionary<Button,bool>();
  void RestoreTutorialInput(){foreach(var p in tutorialDisabled)if(p.Key!=null)p.Key.SetEnabled(p.Value);tutorialDisabled.Clear();}
  bool TutorialElementAllowed(VisualElement element)
  {
   if(!TutorialInteractionPolicy.Active(current))return true;
   for(var e=element;e!=null;e=e.parent)
   {
    string id=e.name??"";
    if(id=="decision-coach-skip"||id=="decision-coach-next"||id=="tutorial-close"||id=="tutorial-skip"||id=="crew-selection-skip")return true;
    var lesson=current.Campaign.DecisionLesson;
    if(lesson?.Step==DecisionLessonStep.ManualAssign&&(id=="priority-"+lesson.OrderId||id.StartsWith("assign-"+lesson.OrderId+"-")))return true;
    if(lesson?.Step==DecisionLessonStep.AdmissionHint&&id=="close-recipe-"+lesson.RecipeId)return true;
    if(lesson?.Step==DecisionLessonStep.ReopenReady&&id=="close-recipe-"+lesson.RecipeId)return true;
    if(lesson==null&&current.Campaign.ShiftNumber==2&&current.Campaign.Tutorial==TutorialStep.ChooseCrew&&id.StartsWith("chef-"))return TutorialInteractionPolicy.CanChooseChef(current,id.Substring(5));
   }
   return false;
  }
  void ApplyTutorialInput(GameSnapshot state)
  {
   if(!TutorialInteractionPolicy.Active(state))return;
   foreach(var button in screen.Query<Button>().ToList())if(!TutorialElementAllowed(button)){tutorialDisabled[button]=button.enabledSelf;button.SetEnabled(false);}
   if(!TutorialElementAllowed(root.focusController?.focusedElement as VisualElement))AllowedTutorialButtons().FirstOrDefault()?.Focus();
  }
  Button[] AllowedTutorialButtons()=>root.Query<Button>().ToList().Where(b=>b.enabledInHierarchy&&TutorialElementAllowed(b)&&b.worldBound.width>0&&b.worldBound.height>0&&AncestorsVisible(b)).ToArray();
  static bool AncestorsVisible(VisualElement e){for(;e!=null;e=e.parent)if(e.resolvedStyle.display==DisplayStyle.None)return false;return true;}
  void TutorialKeyDown(KeyDownEvent evt)
  {
   if(!TutorialInteractionPolicy.Active(current))return;
   if(evt.keyCode==KeyCode.Tab)
   {
    var buttons=AllowedTutorialButtons();if(buttons.Length>0){int i=System.Array.IndexOf(buttons,root.focusController?.focusedElement as Button);buttons[(i+(evt.shiftKey?-1:1)+buttons.Length)%buttons.Length].Focus();}
    root.focusController?.IgnoreEvent(evt);evt.StopImmediatePropagation();return;
   }
   if(evt.keyCode!=KeyCode.Return&&evt.keyCode!=KeyCode.KeypadEnter){root.focusController?.IgnoreEvent(evt);evt.StopImmediatePropagation();}
  }
  void TutorialClick(ClickEvent evt){if(!TutorialElementAllowed(evt.target as VisualElement))evt.StopImmediatePropagation();}
 }
}
