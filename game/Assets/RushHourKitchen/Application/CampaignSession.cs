using System;
using System.Linq;
using RHK.Application.Contracts;
using RHK.Campaign;
using RHK.Campaign.Contracts;
using RHK.Core;
using RHK.Economy.Contracts;
using RHK.Orders;

namespace RHK.Application
{
    internal sealed class CampaignSession:IPlayableSession,IRetryCandidateSource,IOrderAssignmentPreview
    {
        private readonly CampaignController owner;
        private PlayableSession active,editor;
        private CampaignSave context;
        private PlanSave nextPlan;
        private GamePage? ownedPage;
        private GamePage resumeOwnedPage;
        private bool disposed,tutorialVisible;
        private readonly ShiftDecisionLesson decisionLesson=new ShiftDecisionLesson();
        private GameSnapshot decisionObserved;
        internal DecisionLessonView DecisionLesson=>decisionLesson.View;
        private GameSnapshot cached;
        public PlayableSession Core=>editor??active;
        public PlayableSession ActiveCore=>active;
        public CampaignSave Context=>context;
        public GamePage? OwnedPage=>ownedPage;
        public PlanSave NextPlan
        {
            get {var plan=CampaignSaveCopy.Clone(editor!=null?editor.ExportPlan():nextPlan??active.ExportPlan());if(context.ShiftNumber<ShiftDefinition.Count)CampaignKitchenConfigurations.AdaptPlan(plan,context.ShiftNumber+1);return plan;}
        }
        public UpgradeFlags SelectedUpgrade {get;private set;}
        public bool IsDisposed=>disposed;
        public bool IsEditingNextPlan=>editor!=null;
        internal string LastError {get;set;}
        public event Action<GameSnapshot> Changed;
        public CampaignSession(CampaignController owner,CampaignSave context,GamePage page)
        {
            this.owner=owner;this.context=CampaignSaveCopy.Clone(context);nextPlan=CampaignSaveCopy.Clone(context.NextPlan);active=new PlayableSession(context,page==GamePage.MainMenu?GamePage.MainMenu:GamePage.Menu,workPolicy:owner.WorkPolicy);active.Changed+=CoreChanged;
            if(page==GamePage.MainMenu){ownedPage=GamePage.MainMenu;resumeOwnedPage=context.ResultPending?GamePage.Results:GamePage.Menu;}
            else if(page==GamePage.Campaign)ownedPage=GamePage.Campaign;
            else if(context.ResultPending)ownedPage=GamePage.Results;
            tutorialVisible=TutorialPending;
        }
        public GameSnapshot Snapshot
        {
            get
            {
                if(cached!=null)return cached;var source=Core.Snapshot;var campaign=owner.View(this);
                return cached=new GameSnapshot(ownedPage??source.Page,source.Shift,source.Layout,source.Recipes,source.Crew,source.Cart,source.DraftMenu,source.DraftCrew,source.Issues,source.SelectedStationId,source.SelectedChefId,LastError??source.Error,
                    owner.HasCampaign,source.ContinuePage,source.CanStart,source.CartPaid,source.PreviousAttempt,source.Report,source.ForecastStoveTicks,campaign,EquipmentRules.View(context,source,source.Shift.Phase==ShiftPhase.Preparation&&ownedPage==null,source.Shift.Phase==ShiftPhase.Preparation&&ownedPage==null&&editor==null&&!context.ResultPending),CampaignKitchenConfigurations.Id(editor!=null?context.ShiftNumber+1:context.ShiftNumber),CampaignKitchenConfigurations.Name(editor!=null?context.ShiftNumber+1:context.ShiftNumber),source.DemandOutlook,source.Decisions);
            }
        }
        public System.Collections.Generic.IReadOnlyList<OrderAssignmentEstimate> PreviewAssignment(long id)=>Core.PreviewAssignment(id);
        public CommandResult Execute(GameAction action)
        {
            if(disposed)return new CommandResult(FailureCode.Disposed);
            if(action==null)return new CommandResult(FailureCode.InvalidData);
            if(owner.NeedsAsync(action.Kind))return new CommandResult(FailureCode.InvalidPhase,"This action requires the campaign transaction port.");
            return ExecuteDirect(action);
        }
        internal CommandResult ExecuteDirect(GameAction action)
        {
            if(!TutorialInteractionPolicy.Allows(Snapshot,action))return TutorialInteractionPolicy.Rejected();
            if(disposed)return new CommandResult(FailureCode.Disposed);
            if(action.Kind==GameActionKind.Navigate&&action.Page==GamePage.Campaign)
            {if(context.ResultPending&&ownedPage!=GamePage.MainMenu&&ownedPage!=GamePage.Campaign)resumeOwnedPage=ownedPage??(editor!=null?editor.Snapshot.Page:GamePage.Results);if(active.Snapshot.Shift.Phase==ShiftPhase.Running)active.Execute(new GameAction(GameActionKind.Navigate,page:GamePage.MainMenu));ownedPage=GamePage.Campaign;Refresh();return Ok();}
            if(ownedPage==GamePage.Campaign&&action.Kind==GameActionKind.Navigate&&action.Page==GamePage.MainMenu)
            {ownedPage=GamePage.MainMenu;Refresh();return Ok();}
            if(action.Kind==GameActionKind.SelectUpgrade)
            {
                if(!context.ResultPending||ownedPage!=GamePage.Upgrades)return new CommandResult(FailureCode.InvalidPhase);
                var flag=(UpgradeFlags)action.Value;if(flag!=UpgradeFlags.None&&flag!=UpgradeFlags.SharpKnife&&flag!=UpgradeFlags.PowerfulBurner&&flag!=UpgradeFlags.Assembly&&flag!=UpgradeFlags.Training||((UpgradeFlags)context.Checkpoint.Upgrades&flag)!=0)return new CommandResult(FailureCode.InvalidData);
                SelectedUpgrade=flag;Refresh();return Ok();
            }
            if(action.Kind==GameActionKind.DismissDecisionLesson)
            {decisionLesson.Skip();Core.SetTutorialPause(TutorialVisible);Refresh();return Ok();}
            if(action.Kind==GameActionKind.ContinueDecisionLesson)
            {if(!decisionLesson.Continue())return new CommandResult(FailureCode.InvalidPhase);decisionObserved=null;ObserveDecisionLesson();return Ok();}
            if(action.Kind==GameActionKind.DismissTutorial||action.Kind==GameActionKind.SkipTutorial)
            {
                tutorialVisible=false;if(action.Kind==GameActionKind.SkipTutorial){context.TutorialCompleted=TutorialSkipProgress;decisionLesson.Skip();}Core.SetTutorialPause(decisionLesson.NeedsPause);Refresh();return Ok();
            }
            if(context.ResultPending&&action.Kind==GameActionKind.Navigate)
            {
                if(action.Page==GamePage.MainMenu){resumeOwnedPage=ownedPage??(editor!=null?editor.Snapshot.Page:GamePage.Results);ownedPage=GamePage.MainMenu;Refresh();return Ok();}
                if(action.Page==GamePage.Upgrades&&CampaignProgression.CanAdvance(context)){EndEditor();ownedPage=GamePage.Upgrades;Refresh();return Ok();}
                if(action.Page==GamePage.Campaign){ownedPage=GamePage.Campaign;Refresh();return Ok();}
                if(action.Page==GamePage.Results){EndEditor();ownedPage=GamePage.Results;Refresh();return Ok();}
                if(action.Page==GamePage.Kitchen&&CampaignProgression.CanAdvance(context)){if(editor==null)BeginEditor();else {var moved=editor.Execute(action);if(!moved.Succeeded)return moved;}ownedPage=null;Refresh();return Ok();}
                if(ownedPage==GamePage.MainMenu){ownedPage=editor!=null&&(resumeOwnedPage==GamePage.Menu||resumeOwnedPage==GamePage.Shopping||resumeOwnedPage==GamePage.Kitchen)?(GamePage?)null:resumeOwnedPage;Refresh();return Ok();}
            }
            if(ownedPage==GamePage.Recovery)return new CommandResult(FailureCode.InvalidPhase);
            if(ownedPage==GamePage.MainMenu&&action.Kind==GameActionKind.Navigate)ownedPage=null;
            if(editor!=null&&action.Kind==GameActionKind.Start)return new CommandResult(FailureCode.InvalidPhase,"Return to upgrades before confirming the next shift.");
            bool leavingCampaign=ownedPage==GamePage.Campaign&&action.Kind==GameActionKind.Navigate;
            var result=Core.Execute(action);
            if(result.Succeeded&&leavingCampaign){ownedPage=null;Refresh();}
            if(result.Succeeded){AdvanceTutorial(action);ObserveDecisionLesson();}
            return result;
        }
        internal PlayableSession CreateEditorCandidate(PlanSave plan=null)
        {
            var next=NextContext();if(plan!=null)next.Plan=CampaignSaveCopy.Clone(plan);var candidate=new PlayableSession(next,Core.Snapshot.Page,workPolicy:owner.WorkPolicy);
            candidate.CopyPresentationSelection(Core.Snapshot);return candidate;
        }
        internal void ReplaceEditor(PlayableSession next,CampaignSave newContext)
        {editor.Changed-=CoreChanged;editor.Dispose();editor=next;editor.Changed+=CoreChanged;nextPlan=next.ExportPlan();UpdateContext(newContext);}
        private void BeginEditor()
        {
            if(editor!=null)return;
            var previous=Core.Snapshot;var preview=NextContext();editor=new PlayableSession(preview,GamePage.Kitchen,workPolicy:owner.WorkPolicy);editor.CopyPresentationSelection(previous);editor.Changed+=CoreChanged;tutorialVisible=TutorialPending;
        }
        private void EndEditor()
        {if(editor==null)return;nextPlan=editor.ExportPlan();editor.Changed-=CoreChanged;editor.Dispose();editor=null;tutorialVisible=TutorialPending;}
        private CampaignSave NextContext()
        {
            var next=CampaignSaveCopy.Clone(context);next.ShiftNumber++;next.Seed=CampaignScenarios.Seed(next.ShiftNumber);next.CompletedResults=context.CompletedResults.Concat(new[]{context.CurrentResult}).Select(CampaignSaveCopy.Clone).ToArray();
            next.CurrentResult=null;next.ResultPending=false;next.Phase=0;next.CampaignComplete=false;next.Plan=NextPlan;next.Plan.CartPaid=false;
            if(next.Plan.Menu.Length==3)next.Plan.ConfirmedMenu=next.Plan.Menu.ToArray();if(next.Plan.Crew.Length==2)next.Plan.ConfirmedCrew=next.Plan.Crew.Select(CampaignSaveCopy.Clone).ToArray();
            next.Checkpoint=new CheckpointSave {Money=CampaignRules.ResultMoney(context),Equipment=context.Checkpoint.Equipment.Select(CampaignSaveCopy.Clone).ToArray(),NextEquipmentId=context.Checkpoint.NextEquipmentId,Upgrades=context.Checkpoint.Upgrades,IntershiftChoiceCommitted=true,Stock=CampaignRules.ResultStock(context).Select(CampaignSaveCopy.Clone).ToArray()};
            CampaignRules.ClearResultResources(next);CampaignKitchenConfigurations.AdaptPlan(next.Plan,next.ShiftNumber);return next;
        }
        public ResourceQuote QuoteUpgrade()
        {
            if(!CampaignProgression.CanAdvance(context)||NextPlan.Menu.Length!=3||NextPlan.Crew.Length!=2)return null;
            try
            {using(var next=new PlayableSession(NextContext(),workPolicy:owner.WorkPolicy))return next.QuoteMinimum(SelectedUpgrade);}
            catch(InvalidOperationException){return null;}
            catch(ArgumentException){return null;}
        }
        internal int DisplayShift=>editor!=null?context.ShiftNumber+1:context.ShiftNumber;
        private bool TutorialPending=>DisplayShift==1&&context.TutorialCompleted<5||DisplayShift==2&&context.TutorialCompleted<7;
        internal int TutorialSkipProgress=>Math.Max(context.TutorialCompleted,DisplayShift==2?7:5);
        internal TutorialStep CurrentTutorial=>DisplayShift==2&&context.TutorialCompleted<7?(context.TutorialCompleted<6?TutorialStep.ChooseCrew:TutorialStep.SecondStove):(TutorialStep)Math.Min(5,context.TutorialCompleted==1?2:context.TutorialCompleted);
        internal bool TutorialVisible=>tutorialVisible&&TutorialPending&&(DisplayShift==2?SnapshotPage==GamePage.Kitchen:SnapshotPage==GamePage.Kitchen||SnapshotPage==GamePage.Service);
        private GamePage SnapshotPage=>ownedPage??Core.Snapshot.Page;
        internal int NextTutorial(GameAction action,GameSnapshot prospective)
        {
            int step=context.TutorialCompleted;
            if(DisplayShift==2&&step==6&&action.Kind==GameActionKind.DismissTutorial)return 7;
            if(DisplayShift==2&&step<6&&action.Kind==GameActionKind.ToggleChef&&prospective.DraftCrew.Count==2&&prospective.DraftCrew.All(id=>(prospective.Crew.First(c=>c.Id==id).Specialization==Staff.Contracts.ChefSkill.Stove||prospective.Crew.First(c=>c.Id==id).Specialization==Staff.Contracts.ChefSkill.Universal))&&!prospective.DraftCrew.OrderBy(x=>x).SequenceEqual(Core.Snapshot.Shift.CrewAssignments.Select(c=>c.ChefId).OrderBy(x=>x)))return 6;
            if(DisplayShift!=1)return step;
            if(action.Kind==GameActionKind.Start&&step<5)return 5;
            if(step==0&&(action.Kind==GameActionKind.PlaceStation||action.Kind==GameActionKind.RotateStation||action.Kind==GameActionKind.DeployEquipment))return 2;
            return step==1?2:step;
        }
        private void AdvanceTutorial(GameAction action)
        {
            int next=NextTutorial(action,Core.Snapshot);if(next==context.TutorialCompleted)return;
            context.TutorialCompleted=next;tutorialVisible=TutorialPending;Core.SetTutorialPause(TutorialVisible||decisionLesson.NeedsPause);Refresh();owner.ObserveTutorial(this);
        }
        internal void ReplaceCore(PlayableSession next,CampaignSave newContext,GameAction committedAction)
        {
            var previousTutorial=CurrentTutorial;bool wasVisible=tutorialVisible;
            active.Changed-=CoreChanged;active.Dispose();active=next;active.Changed+=CoreChanged;
            context=CampaignSaveCopy.Clone(newContext);
            // Rebuilding a preparation kernel is not a new lesson. Publish the coherent
            // visibility with its new context, preserving acknowledgement of this step.
            tutorialVisible=TutorialPending&&(wasVisible||previousTutorial!=CurrentTutorial);
            if(next.Snapshot.Shift.Phase==ShiftPhase.Running)next.SetTutorialPause(TutorialVisible||decisionLesson.NeedsPause);
            Refresh();
        }
        internal void UpdateContext(CampaignSave newContext){context=CampaignSaveCopy.Clone(newContext);Refresh();}
        internal void ShowOwned(GamePage page){ownedPage=page;Refresh();}
        private void CoreChanged(GameSnapshot ignored){Refresh();}
        internal void Refresh(){if(disposed)return;cached=null;Changed?.Invoke(Snapshot);}
        public int AdvanceElapsedMilliseconds(long milliseconds)
        {
            if(disposed||ownedPage!=null||editor!=null)return 0;int count=active.AdvanceElapsedMilliseconds(milliseconds);
            ObserveDecisionLesson();
            if(active.Snapshot.Shift.Phase==ShiftPhase.Closed)owner.ObserveClosed(this);return count;
        }
        private void ObserveDecisionLesson()
        {
            if(!string.IsNullOrEmpty(context.ReplayResumeJson)||context.ShiftNumber!=1||TutorialVisible)return;
            var source=active.Snapshot;if(ReferenceEquals(decisionObserved,source))return;decisionObserved=source;
            var before=decisionLesson.View;decisionLesson.Observe(source,active.PreviewPriority);var after=decisionLesson.View;
            bool paused=(active.Snapshot.Shift.PauseReasons&PauseReason.Tutorial)!=0;
            if(paused!=decisionLesson.NeedsPause)active.SetTutorialPause(decisionLesson.NeedsPause);
            else if(before==null?after!=null:after==null||before.Step!=after.Step||before.OrderId!=after.OrderId||before.RecipeId!=after.RecipeId||before.Declined!=after.Declined||before.QueueBefore!=after.QueueBefore||before.QueueNow!=after.QueueNow||before.AfterSlack!=after.AfterSlack)Refresh();
        }
        public PlacementPreview PreviewPlacement(string stationId,Cell anchor,int rotation)
        {
            if(Snapshot.Page!=GamePage.Kitchen)return new PlacementPreview(null,false,RHK.Localization.DefaultText.Text("text.f5ed30fbe793"));
            if(Core.Snapshot.Layout.Stations.Any(s=>s.Id==stationId))return Core.PreviewPlacement(stationId,anchor,rotation);
            return EquipmentRules.PreviewDeployment(context,Snapshot,stationId,anchor,rotation);
        }
        public IPlayableSession CreateRetry()=>throw new InvalidOperationException("Campaign retry must use the persistent campaign transaction port.");
        public IPlayableSession CreateRetryCandidate()=>throw new InvalidOperationException("Campaign retry must use the persistent campaign transaction port.");
        private static CommandResult Ok()=>new CommandResult(FailureCode.None);
        public void Dispose(){if(disposed)return;disposed=true;active.Changed-=CoreChanged;active.Dispose();if(editor!=null){editor.Changed-=CoreChanged;editor.Dispose();}Changed=null;}
    }
}
