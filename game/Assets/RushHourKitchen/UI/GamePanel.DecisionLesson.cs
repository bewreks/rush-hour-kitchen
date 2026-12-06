using System;
using RHK.Application.Contracts;
using RHK.UI.Navigation;
using UnityEngine.UIElements;
namespace RHK.UI
{
 public sealed partial class GamePanel
 {
  bool decisionLessonShown;
  void ShowDecisionLesson(DecisionLessonView view)
  {
   var overlay=CloneUi("WindowShell","shell-overlay");overlay.style.display=DisplayStyle.Flex;
   var box=overlay.Q("shell-content");var title=overlay.Q<Label>("shell-title");overlay.Q<Label>("shell-caption").text=localization.Text("text.641e9c19faca");
   int page=0;bool priority=false,closed=false,reopened=false,handled=false,admitted=false;Bindings pageBindings=null;long attempt=current.Shift.AttemptId;
   void Finish(){handled=true;Navigation.CloseTopWindow();Send(new GameAction(GameActionKind.DismissDecisionLesson));}
   void Draw()
   {
    pageBindings?.Dispose();pageBindings=new Bindings();box.Clear();title.text=localization.Text("text.9e88ad5cd2c2",page+1);
    void Button(string name,string label,Action click){var b=new Button{name=name,text=localization.Text(label)};box.Add(b);pageBindings.Click(b,click);}
    if(page==0)
    {
     Text(box,localization.Text("text.e16965b69581"),"card-detail");Text(box,localization.Text("text.a98c222f48ed",view.SoupWorkTicks/10,view.BurgerWorkTicks/10),"card-detail");
     Text(box,priority?localization.Text("text.6a109a795578",view.PriorityServed,view.BurgerWorkTicks/10):localization.Text("text.493a4c603e04",view.DefaultServed),"notice");
     Button("lesson-priority","text.9867c2bbdc1c",()=>{priority=true;Draw();});
    }
    else if(page==1)
    {
     Text(box,localization.Text("text.8f520334acfc"),"card-detail");Text(box,closed?localization.Text("text.2bf46f625c31",view.ExistingWorkTicks/10,view.OpenWorkTicks/10,view.FutureSoupPrice):localization.Text("text.780273dc9ebb",view.OpenWorkTicks/10),"notice");
     Button("lesson-stop","text.9d7c0286b71d",()=>{closed=true;Draw();});
    }
    else
    {
     Text(box,localization.Text("text.7e7186ec0370"),"card-detail");Text(box,localization.Text(reopened?"text.61fecccd14f2":"text.670d7176111d"),"notice");
     Button("lesson-reopen","text.4d5739526fbc",()=>{reopened=true;Draw();});Text(box,localization.Text("text.ca79ac4691de"),"card-detail");
    }
    Button("lesson-next",page==2?"text.39d4d43b2791":"text.ea58bb0bc6d4",()=>{if(page==2)Finish();else {page++;Draw();}});
    Button("lesson-skip","text.2e307acc5c0d",Finish);
    ApplyReferenceTypography(overlay);ApplyPaperSurfaces(overlay,pageBindings);ReferenceButtons(overlay,pageBindings);
   }
   Draw();admitted=Navigation.PushWindow("decision-lesson",()=>new ToolkitUiView("decision-lesson",overlay,host.Windows,()=>{pageBindings?.Dispose();if(!disposed&&admitted&&!handled)root.schedule.Execute(()=>{if(!disposed&&session.Snapshot.Shift.AttemptId==attempt&&session.Snapshot.Campaign?.DecisionLesson!=null)Send(new GameAction(GameActionKind.DismissDecisionLesson));});}));
   decisionLessonShown=admitted;if(!admitted)pageBindings?.Dispose();
  }
 }
}
