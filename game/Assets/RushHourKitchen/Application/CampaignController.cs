using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using RHK.Application.Contracts;
using RHK.Campaign;
using RHK.Campaign.Contracts;
using RHK.Core;
using RHK.Economy.Contracts;

namespace RHK.Application
{
    public sealed class CampaignController : ICampaignActions,IDisposable
    {
        private readonly ISaveRepository repository;
        internal Staff.Contracts.IChefWorkPolicy WorkPolicy {get;}
        private readonly ICampaignSaveCodec codec;
        private readonly CancellationTokenSource lifetime=new CancellationTokenSource();
        private readonly object cancellationGate=new object();
        private CancellationTokenSource operationCancellation;
        private long operationGeneration;
        private GameAction failedAction;
        private CampaignSave state,backup;
        private CampaignSession current;
        private string validatedPrimary;
        private bool disposed,busy,volatileMode,loaded,hasCampaign;
        private CampaignSaveStatus status=CampaignSaveStatus.NotLoaded;
        private string message;
        private ICampaignTransitionHost host;
        private Task<CommandResult> pending=Task.FromResult(new CommandResult(FailureCode.None));
        public IPlayableSession CurrentSession=>current;
        public Exception LastOperationError {get;private set;}
        public event Action Changed;
        public CampaignController(ISaveRepository repository,ICampaignSaveCodec codec,Staff.Contracts.IChefWorkPolicy workPolicy=null)
        {
            WorkPolicy=workPolicy??new Staff.ChefWorkPolicy();
            this.repository=repository??throw new ArgumentNullException(nameof(repository));this.codec=codec??throw new ArgumentNullException(nameof(codec));
            state=CampaignRules.NewCampaign(Guid.NewGuid().ToString("N"));current=new CampaignSession(this,state,GamePage.MainMenu);
        }
        public void SetTransitionHost(ICampaignTransitionHost host){if(disposed)throw new ObjectDisposedException(nameof(CampaignController));this.host=host;}
        public CampaignSave Export()
        {
            var copy=CampaignSaveCopy.Clone(state);
            if(current!=null&&!current.IsDisposed){copy.Plan=current.ActiveCore.ExportPlan();copy.TutorialCompleted=current.Context.TutorialCompleted;if(copy.ResultPending&&copy.CurrentResult.GoalReached&&copy.ShiftNumber<ShiftDefinition.Count)copy.NextPlan=current.NextPlan;if(copy.Phase!=0)copy.Plan.CartPaid=false;}
            return copy;
        }
        public Task<CommandResult> InitializeAsync(CancellationToken token)=>ExecuteAsync(new GameAction(GameActionKind.InitializeCampaign),token);
        public async Task<CommandResult> WaitForPendingAsync(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();var task=pending;CancellationTokenSource operation;long generation;
            lock(cancellationGate){operation=operationCancellation;generation=operationGeneration;}
            using(token.Register(()=>{lock(cancellationGate)if(!disposed&&generation==operationGeneration&&ReferenceEquals(operationCancellation,operation))operation?.Cancel();}))return await task;
        }
        private void BeginOperation(CancellationTokenSource operation)
        {lock(cancellationGate){operationCancellation=operation;operationGeneration++;}busy=true;Notify();}
        private void EndOperation(CancellationTokenSource operation)
        {lock(cancellationGate)if(ReferenceEquals(operationCancellation,operation))operationCancellation=null;busy=false;if(!disposed)Notify();}
        public Task<CommandResult> ExecuteAsync(GameAction action,CancellationToken token)
        {
            if(disposed)return Task.FromResult(new CommandResult(FailureCode.Disposed));
            if(action==null)return Task.FromResult(new CommandResult(FailureCode.InvalidData));
            if(current!=null&&!TutorialInteractionPolicy.Allows(current.Snapshot,action)&&action.Kind!=GameActionKind.InitializeCampaign)return Task.FromResult(TutorialInteractionPolicy.Rejected());
            if(busy)return Task.FromResult(new CommandResult(FailureCode.InvalidPhase,"Another campaign operation is pending."));
            var retrying=action.Kind==GameActionKind.RetrySave;if(retrying&&failedAction!=null)action=failedAction;
            var completion=new TaskCompletionSource<CommandResult>();pending=completion.Task;_ = CompleteActionAsync(action,token,completion,retrying);return pending;
        }
        private async Task CompleteActionAsync(GameAction action,CancellationToken token,TaskCompletionSource<CommandResult> completion,bool retrying)
        {
            CommandResult result;
            try{result=await RunAndPublishAsync(action,token,retrying);}
            catch(Exception exception)
            {
                LastOperationError=exception;result=new CommandResult(disposed?FailureCode.Disposed:FailureCode.InvalidData,exception.Message);
                // Authoring/prepare errors do not imply a failed storage acknowledgement.
                // Preserve the existing save mode so repairing the asset permits retry.
                if(!disposed){current.LastError=RHK.Localization.DefaultText.Text("text.6b212f8bf09c");Notify();}
            }
            completion.TrySetResult(result);
        }
        private async Task<CommandResult> RunAndPublishAsync(GameAction action,CancellationToken token,bool retrying)
        {
            var result=await RunAsync(action,token,retrying);
            if(!disposed){if(!result.Succeeded&&status==CampaignSaveStatus.WriteBlocked)failedAction=action;else if(result.Succeeded)failedAction=null;current.LastError=result.Succeeded?null:FailureMessage(result);Notify();}
            return result;
        }
        private static string FailureMessage(CommandResult result)
        {
            switch(result.Failure){case FailureCode.InsufficientMoney:return RHK.Localization.DefaultText.Text("text.a89f6ab6aaf0");case FailureCode.InvalidPlacement:return RHK.Localization.DefaultText.Text("text.97426fc18a85");case FailureCode.InvalidMenu:return RHK.Localization.DefaultText.Text("text.1e55eb59f640");case FailureCode.InvalidCrew:return RHK.Localization.DefaultText.Text("text.ab43ceb5a1a9");case FailureCode.InsufficientStock:return RHK.Localization.DefaultText.Text("text.60c439406844");case FailureCode.Unreachable:return RHK.Localization.DefaultText.Text("text.6326585b8a55");default:return result.Detail!=null&&result.Detail.Any(c=>c>='А'&&c<='я')?result.Detail:RHK.Localization.DefaultText.Text("text.868be5f33764");}
        }
        private async Task<CommandResult> RunAsync(GameAction action,CancellationToken token,bool retrying)
        {
            using(var linked=CancellationTokenSource.CreateLinkedTokenSource(token,lifetime.Token))
            try
            {
                BeginOperation(linked);var ct=linked.Token;ct.ThrowIfCancellationRequested();
                if(action.Kind==GameActionKind.InitializeCampaign)return await LoadAsync(ct);
                if(!loaded)return new CommandResult(FailureCode.InvalidPhase);
                if(action.Kind==GameActionKind.AcceptNoSave)
                {
                    volatileMode=true;status=CampaignSaveStatus.Volatile;message=RHK.Localization.DefaultText.Text("text.4dbcc48a42f0");
                    if(current.ActiveCore.Snapshot.Shift.Phase==ShiftPhase.Closed&&!state.ResultPending)
                    {var closed=CampaignRules.RecordResult(Export(),current.ActiveCore.Snapshot.Shift,current.ActiveCore.CurrentReport);if(!closed.Succeeded)return closed.Result;state=closed.Candidate;current.UpdateContext(state);}
                    if(current.OwnedPage==GamePage.Recovery&&backup==null)current.ShowOwned(GamePage.MainMenu);return Ok();
                }
                if(action.Kind==GameActionKind.RestoreBackup)
                {
                    if(backup==null)return new CommandResult(FailureCode.InvalidPhase);
                    return await ReplaceAsync(CampaignSaveCopy.Clone(backup),GamePage.MainMenu,ct,true);
                }
                if(action.Kind==GameActionKind.NewCampaign)return await ReplaceAsync(CampaignRules.NewCampaign(Guid.NewGuid().ToString("N")),GamePage.Menu,ct);
                if(status==CampaignSaveStatus.RecoveryOffered||status==CampaignSaveStatus.InvalidData||status==CampaignSaveStatus.WriteBlocked&&!retrying)return new CommandResult(FailureCode.InvalidPhase,RHK.Localization.DefaultText.Text("text.a3e80cfdedaa"));
                if(action.Kind==GameActionKind.RetrySave)
                {
                    var candidateSave=Export();
                    if(current.ActiveCore.Snapshot.Shift.Phase==ShiftPhase.Closed&&!state.ResultPending)
                    {var closed=CampaignRules.RecordResult(candidateSave,current.ActiveCore.Snapshot.Shift,current.ActiveCore.CurrentReport);if(!closed.Succeeded)return closed.Result;candidateSave=closed.Candidate;}
                    else candidateSave.Revision=checked(state.Revision+1);
                    if(!await PersistAsync(candidateSave,ct))return new CommandResult(disposed?FailureCode.Disposed:FailureCode.InvalidData,message);
                    if(disposed)return new CommandResult(FailureCode.Disposed);state=CampaignSaveCopy.Clone(candidateSave);current.UpdateContext(state);return Ok();
                }
                if(action.Kind==GameActionKind.ReplayCampaignShift)
                {
                    var original=Export();
                    if(!hasCampaign||current.Core.Snapshot.Shift.Phase==ShiftPhase.Running||!CampaignReplayRules.Available(original,action.Value))return new CommandResult(FailureCode.InvalidPhase);
                    int money=original.CurrentResult!=null?CampaignRules.ResultMoney(original):current.Core.Snapshot.Shift.Money;
                    var stock=original.CurrentResult!=null?CampaignRules.ResultStock(original):current.Core.Snapshot.Shift.Stock.Select(i=>new StockSave{ZoneId=i.ZoneId,IngredientId=i.IngredientId,Quantity=i.Available}).ToArray();
                    return await ReplaceAsync(CampaignReplayRules.Begin(original,action.Value,codec.Encode(original),money,stock),GamePage.Menu,ct);
                }
                if(action.Kind==GameActionKind.ReturnToCampaign)
                {
                    var replay=Export();if(!TryReplayResume(replay,out var resume))return new CommandResult(FailureCode.InvalidPhase);
                    var live=current.Core.Snapshot.Shift;int money=replay.CurrentResult?.Money??live.Money;
                    // Leaving an unfinished service settles the ordinary staff cost once; unpicked reserves return to raw stock.
                    if(live.Phase==ShiftPhase.Running&&replay.CurrentResult==null){var settlement=new RHK.Economy.WalletLedger(money);settlement.Close();money=settlement.Money;}
                    var stock=replay.CurrentResult?.AvailableStock??live.Stock.Select(i=>new StockSave{ZoneId=i.ZoneId,IngredientId=i.IngredientId,Quantity=checked(i.Available+i.Reserved)}).ToArray();
                    return await ReplaceAsync(CampaignReplayRules.Return(replay,resume,money,stock),GamePage.Campaign,ct);
                }
                if(action.Kind==GameActionKind.RetryCampaign)
                {
                    if(!hasCampaign||current.Core.Snapshot.Shift.Phase==ShiftPhase.Running)return new CommandResult(FailureCode.InvalidPhase);
                    var original=Export();
                    if(string.IsNullOrEmpty(original.ReplayResumeJson)&&original.CurrentResult?.GoalReached==true)
                        return await ReplaceAsync(CampaignReplayRules.Begin(original,original.ShiftNumber,codec.Encode(original),CampaignRules.ResultMoney(original),CampaignRules.ResultStock(original)),GamePage.Menu,ct);
                    var next=CampaignProgression.Retry(original);if(!CampaignSaveValidator.TryValidate(next,out var retryReason))return new CommandResult(FailureCode.InvalidData,retryReason);return await ReplaceAsync(next,GamePage.Menu,ct);
                }
                if(action.Kind==GameActionKind.ConfirmAdvance)
                {
                    var decision=CampaignRules.ConfirmAdvance(Export(),current.NextPlan,current.SelectedUpgrade,WorkPolicy);
                    if(!decision.Succeeded)return decision.Result;
                    return await ReplaceAsync(decision.Candidate,GamePage.Menu,ct);
                }
                if(action.Kind==GameActionKind.DismissTutorial||action.Kind==GameActionKind.SkipTutorial)
                {
                    var candidateSave=Export();candidateSave.TutorialCompleted=current.NextTutorial(action,current.Snapshot);if(action.Kind==GameActionKind.SkipTutorial)candidateSave.TutorialCompleted=current.TutorialSkipProgress;candidateSave.Revision=checked(state.Revision+1);
                    if(!await PersistAsync(candidateSave,ct))return new CommandResult(disposed?FailureCode.Disposed:FailureCode.InvalidData,message);
                    if(disposed)return new CommandResult(FailureCode.Disposed);state=CampaignSaveCopy.Clone(candidateSave);current.UpdateContext(state);return current.ExecuteDirect(action);
                }
                if(IsEquipmentAction(action.Kind))return await EquipmentTransactionAsync(action,ct);
                if(current.IsEditingNextPlan&&NeedsPersistentPreparation(action.Kind))
                {
                    if(action.Kind==GameActionKind.BuyCart||action.Kind==GameActionKind.Start)return new CommandResult(FailureCode.InvalidPhase);
                    var editor=current.CreateEditorCandidate();try
                    {
                        var result=editor.Execute(action);if(!result.Succeeded)return result;
                        var candidateSave=Export();candidateSave.NextPlan=editor.ExportPlan();candidateSave.TutorialCompleted=current.NextTutorial(action,editor.Snapshot);candidateSave.NextPlan.CartPaid=false;candidateSave.Revision=checked(state.Revision+1);
                        if(!await PersistAsync(candidateSave,ct))return new CommandResult(disposed?FailureCode.Disposed:FailureCode.InvalidData,message);
                        if(disposed)return new CommandResult(FailureCode.Disposed);
                        state=CampaignSaveCopy.Clone(candidateSave);current.ReplaceEditor(editor,state);editor=null;return Ok();
                    }
                    finally{editor?.Dispose();}
                }
                if(current.Core.Snapshot.Shift.Phase==ShiftPhase.Preparation&&current.OwnedPage==null&&NeedsPersistentPreparation(action.Kind))
                {
                    var candidateSave=Export();var candidate=new PlayableSession(candidateSave,current.Core.Snapshot.Page,workPolicy:WorkPolicy);candidate.CopyPresentationSelection(current.Core.Snapshot);
                    try
                    {
                        var result=candidate.Execute(action);if(!result.Succeeded)return result;
                        candidateSave.TutorialCompleted=current.NextTutorial(action,candidate.Snapshot);candidateSave.Plan=candidate.ExportPlan();candidateSave.Phase=(int)candidate.Snapshot.Shift.Phase;candidateSave.Plan.CartPaid=candidateSave.Phase==0&&candidateSave.Plan.CartPaid;
                        candidateSave.Revision=checked(state.Revision+1);
                        if(!await PersistAsync(candidateSave,ct))return new CommandResult(disposed?FailureCode.Disposed:FailureCode.InvalidData,message);
                        if(disposed)return new CommandResult(FailureCode.Disposed);
                        state=CampaignSaveCopy.Clone(candidateSave);hasCampaign=true;current.ReplaceCore(candidate,state,action);candidate=null;
                        return Ok();
                    }
                    finally{candidate?.Dispose();}
                }
                return current.ExecuteDirect(action);
            }
            catch(OperationCanceledException) when(linked.IsCancellationRequested){return new CommandResult(disposed?FailureCode.Disposed:FailureCode.InvalidPhase,RHK.Localization.DefaultText.Text("text.200feb9bf60a"));}
            finally{EndOperation(linked);}
        }
        private static bool IsEquipmentAction(GameActionKind kind)=>kind==GameActionKind.BuyEquipment||kind==GameActionKind.DeployEquipment||kind==GameActionKind.StoreEquipment||kind==GameActionKind.ResetLayout;
        private async Task<CommandResult> EquipmentTransactionAsync(GameAction action,CancellationToken ct)
        {
            if(!hasCampaign||current.Core.Snapshot.Shift.Phase!=ShiftPhase.Preparation||current.OwnedPage!=null||current.Core.Snapshot.Page!=GamePage.Kitchen||current.IsEditingNextPlan&&action.Kind==GameActionKind.BuyEquipment)return new CommandResult(FailureCode.InvalidPhase);
            var candidateSave=Export();bool editing=current.IsEditingNextPlan;
            if(!editing&&candidateSave.ResultPending)return new CommandResult(FailureCode.InvalidPhase);
            int shift=candidateSave.ShiftNumber+(editing?1:0);
            var plan=editing?candidateSave.NextPlan:candidateSave.Plan;
            CampaignKitchenConfigurations.AdaptPlan(plan,shift);
            var applied=EquipmentRules.Apply(candidateSave,current.Core.Snapshot,action,shift,plan);if(!applied.Succeeded)return applied;
            candidateSave.Revision=checked(state.Revision+1);
            if(!CampaignSaveValidator.TryValidate(candidateSave,out var reason))return new CommandResult(FailureCode.InvalidData,reason);
            PlayableSession candidate=null;
            try
            {
                // Recreate the preparation kernel with the new identity set; live state changes only after storage acknowledgement.
                if(editing)candidate=current.CreateEditorCandidate(plan);
                else candidate=new PlayableSession(candidateSave,current.Core.Snapshot.Page,workPolicy:WorkPolicy);
                candidate.CopyPresentationSelection(current.Core.Snapshot);
                if(action.Kind==GameActionKind.DeployEquipment)candidate.Execute(new GameAction(GameActionKind.SelectStation,action.TargetId));
                candidateSave.TutorialCompleted=current.NextTutorial(action,candidate.Snapshot);
                if(!await PersistAsync(candidateSave,ct))return new CommandResult(disposed?FailureCode.Disposed:FailureCode.InvalidData,message);
                if(disposed)return new CommandResult(FailureCode.Disposed);
                state=CampaignSaveCopy.Clone(candidateSave);
                if(editing)current.ReplaceEditor(candidate,state);else current.ReplaceCore(candidate,state,action);
                candidate=null;return Ok();
            }
            finally{candidate?.Dispose();}
        }
        private async Task<CommandResult> LoadAsync(CancellationToken ct)
        {
            if(loaded&&(status==CampaignSaveStatus.Ready||status==CampaignSaveStatus.Volatile))return Ok();
            var read=await repository.ReadAsync(ct);if(disposed)return new CommandResult(FailureCode.Disposed);ct.ThrowIfCancellationRequested();loaded=true;
            if(!read.Succeeded){status=CampaignSaveStatus.WriteBlocked;message=RHK.Localization.DefaultText.Text("text.410c4c2e57c9");current.ShowOwned(GamePage.Recovery);return new CommandResult(FailureCode.InvalidData,read.Error);}
            if(string.IsNullOrEmpty(read.Primary)&&string.IsNullOrEmpty(read.Backup)){status=CampaignSaveStatus.Ready;return Ok();}
            if(TryRead(read.Primary,out var primary))
            {
                validatedPrimary=read.Primary;primary.Plan.CartPaid=false;primary.Phase=primary.ResultPending?2:0;
                Adopt(primary,GamePage.MainMenu);status=CampaignSaveStatus.Ready;return Ok();
            }
            if(TryRead(read.Backup,out var validBackup)){backup=validBackup;status=CampaignSaveStatus.RecoveryOffered;message=RHK.Localization.DefaultText.Text("text.01f8c8776e08");}
            else {status=CampaignSaveStatus.InvalidData;message=RHK.Localization.DefaultText.Text("text.88b801930504");}
            current.ShowOwned(GamePage.Recovery);return new CommandResult(FailureCode.InvalidData,message);
        }
        private bool TryRead(string wire,out CampaignSave save)
        {
            save=null;if(string.IsNullOrEmpty(wire)||!codec.TryDecode(wire,out var decoded))return false;
            if(!CampaignSaveValidator.TryMigrate(decoded,out save,out _))return false;
            return string.IsNullOrEmpty(save.ReplayResumeJson)||TryReplayResume(save,out _);
        }
        private bool TryReplayResume(CampaignSave replay,out CampaignSave resume)
        {
            resume=null;
            if(string.IsNullOrEmpty(replay.ReplayResumeJson)||!codec.TryDecode(replay.ReplayResumeJson,out var decoded)||!CampaignSaveValidator.TryMigrate(decoded,out var candidate,out _))return false;
            if(!string.IsNullOrEmpty(candidate.ReplayResumeJson)||candidate.CampaignId!=replay.CampaignId||candidate.ShiftNumber!=replay.ReplayProgressShift||candidate.Phase==1||candidate.NextAttemptId>replay.AttemptId||candidate.Revision>=replay.Revision||!CampaignReplayRules.Available(candidate,replay.ShiftNumber))return false;
            resume=candidate;return true;
        }
        private async Task<bool> PersistAsync(CampaignSave candidate,CancellationToken ct,bool restoring=false)
        {
            if(!CampaignSaveValidator.TryValidate(candidate,out var reason))throw new InvalidOperationException(reason);
            if(!string.IsNullOrEmpty(candidate.ReplayResumeJson)&&!TryReplayResume(candidate,out _))throw new InvalidOperationException("Invalid replay return snapshot.");
            if(volatileMode)return true;
            string wire=codec.Encode(CampaignSaveCopy.Clone(candidate));
            var write=await repository.WriteAsync(wire,restoring?null:validatedPrimary,ct);
            if(disposed)return false;
            if(!write.Succeeded){status=CampaignSaveStatus.WriteBlocked;message=RHK.Localization.DefaultText.Text("text.e666a1f5f6f7");return false;}
            validatedPrimary=wire;status=CampaignSaveStatus.Ready;message=null;return true;
        }
        private async Task<CommandResult> ReplaceAsync(CampaignSave candidate,GamePage page,CancellationToken ct,bool restoring=false)
        {
            candidate.Plan.CartPaid=false;if(candidate.Phase==1)candidate.Phase=0;
            var next=new CampaignSession(this,candidate,page);IPreparedCampaignTransition transition=null;
            try
            {
                transition=host?.Prepare(next);
                if(!await PersistAsync(candidate,ct,restoring))return new CommandResult(disposed?FailureCode.Disposed:FailureCode.InvalidData,message);
                if(disposed)return new CommandResult(FailureCode.Disposed);
                var old=current;state=CampaignSaveCopy.Clone(candidate);current=next;hasCampaign=true;backup=null;
                if(transition!=null)transition.Commit();else old?.Dispose();
                Notify();return Ok();
            }
            finally{transition?.Dispose();if(current!=next)next.Dispose();}
        }
        private void Adopt(CampaignSave candidate,GamePage page)
        {
            var next=new CampaignSession(this,candidate,page);using(var transition=host?.Prepare(next))
            {var old=current;state=CampaignSaveCopy.Clone(candidate);current=next;hasCampaign=true;if(transition!=null)transition.Commit();else old?.Dispose();}
        }
        internal void ObserveTutorial(CampaignSession source)
        {
            if(disposed||busy||source!=current)return;
            var completion=new TaskCompletionSource<CommandResult>();pending=completion.Task;_ = SaveTutorialAsync(completion);
        }
        private async Task SaveTutorialAsync(TaskCompletionSource<CommandResult> completion)
        {
            using var operation=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);BeginOperation(operation);CommandResult result;
            try
            {
                var candidate=Export();candidate.Revision=checked(state.Revision+1);
                if(await PersistAsync(candidate,operation.Token)){state=candidate;current.UpdateContext(state);result=Ok();}
                else result=new CommandResult(disposed?FailureCode.Disposed:FailureCode.InvalidData,message);
            }
            catch(OperationCanceledException) when(operation.IsCancellationRequested){result=new CommandResult(disposed?FailureCode.Disposed:FailureCode.InvalidPhase);if(!disposed){status=CampaignSaveStatus.WriteBlocked;message=RHK.Localization.DefaultText.Text("text.382aa9ec78b5");}}
            catch(Exception exception){LastOperationError=exception;result=new CommandResult(FailureCode.InvalidData,exception.Message);if(!disposed){status=CampaignSaveStatus.WriteBlocked;message=RHK.Localization.DefaultText.Text("text.3f76c27ed05e");}}
            finally{EndOperation(operation);}
            completion.TrySetResult(result);
        }
        internal void ObserveClosed(CampaignSession source)
        {
            if(disposed||busy||source!=current||state.ResultPending)return;
            var completion=new TaskCompletionSource<CommandResult>();pending=completion.Task;_ = CompleteClosedAsync(completion);
        }
        private async Task CompleteClosedAsync(TaskCompletionSource<CommandResult> completion)
        {
            CommandResult result;
            try{result=await SaveClosedAsync();}
            catch(Exception exception){LastOperationError=exception;result=new CommandResult(disposed?FailureCode.Disposed:FailureCode.InvalidData,exception.Message);if(!disposed){status=CampaignSaveStatus.WriteBlocked;message=RHK.Localization.DefaultText.Text("text.69242d3c35cf");Notify();}}
            completion.TrySetResult(result);
        }
        private async Task<CommandResult> SaveClosedAsync()
        {
            using var operation=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);BeginOperation(operation);
            try
            {
                var decision=CampaignRules.RecordResult(Export(),current.ActiveCore.Snapshot.Shift,current.ActiveCore.CurrentReport);
                if(!decision.Succeeded)return decision.Result;
                if(!await PersistAsync(decision.Candidate,operation.Token))return new CommandResult(disposed?FailureCode.Disposed:FailureCode.InvalidData,message);
                if(disposed)return new CommandResult(FailureCode.Disposed);
                state=decision.Candidate;current.UpdateContext(state);return Ok();
            }
            catch(OperationCanceledException) when(operation.IsCancellationRequested){if(!disposed){status=CampaignSaveStatus.WriteBlocked;message=RHK.Localization.DefaultText.Text("text.98385d8363f8");}return new CommandResult(disposed?FailureCode.Disposed:FailureCode.InvalidPhase);}
            finally{EndOperation(operation);}
        }
        internal CampaignSnapshot View(CampaignSession owner)
        {
            var context=owner.Context;var quote=owner.QuoteUpgrade();var result=context.CurrentResult;int displayShift=owner.IsEditingNextPlan?context.ShiftNumber+1:context.ShiftNumber;
            return new CampaignSnapshot(displayShift,CampaignScenarios.Title(displayShift),CampaignScenarios.Condition(displayShift),ShiftDefinition.Baseline[displayShift-1].DemandCount,ShiftDefinition.Baseline[displayShift-1].Goal,
                context.CampaignComplete&&string.IsNullOrEmpty(context.ReplayResumeJson),CampaignProgression.CanReplay(context),CampaignProgression.CanAdvance(context)&&quote?.Allowed==true,owner.SelectedUpgrade,(UpgradeFlags)context.Checkpoint.Upgrades,quote,
                busy?CampaignSaveStatus.Busy:status,message,owner.CurrentTutorial,owner.TutorialVisible,context.CompletedResults.Select(r=>new CampaignResultView(r)),result==null?null:new CampaignResultView(result),owner.IsEditingNextPlan,backup!=null,context.PreviousAttempts.Length==0?null:new CampaignResultView(context.PreviousAttempts[0]),volatileMode,ShiftDefinition.Baseline.Select(d=>new CampaignShiftView(d.Number,d.DemandCount,d.Goal,CampaignKitchenConfigurations.Id(d.Number),CampaignKitchenConfigurations.Name(d.Number))),owner.DecisionLesson,context.BestResults.Select(r=>new CampaignResultView(r)),!string.IsNullOrEmpty(context.ReplayResumeJson),context.ReplayProgressShift,busy==false&&owner.Core.Snapshot.Shift.Phase!=ShiftPhase.Running,result!=null?CampaignRules.ResultMoney(context):owner.Core.Snapshot.Shift.Money);
        }
        internal bool HasCampaign=>hasCampaign;
        internal bool NeedsAsync(GameActionKind kind)=>IsEquipmentAction(kind)||NeedsPersistentPreparation(kind)||kind==GameActionKind.InitializeCampaign||kind==GameActionKind.NewCampaign||kind==GameActionKind.RetryCampaign||kind==GameActionKind.ReplayCampaignShift||kind==GameActionKind.ReturnToCampaign||kind==GameActionKind.ConfirmAdvance||kind==GameActionKind.RestoreBackup||kind==GameActionKind.AcceptNoSave||kind==GameActionKind.DismissTutorial||kind==GameActionKind.SkipTutorial||kind==GameActionKind.RetrySave;
        private static bool NeedsPersistentPreparation(GameActionKind kind)=>kind==GameActionKind.BuyCart||kind==GameActionKind.ToggleRecipe||kind==GameActionKind.ToggleChef||kind==GameActionKind.SetCartQuantity||kind==GameActionKind.ForecastCart||kind==GameActionKind.Start||kind==GameActionKind.PlaceStation||kind==GameActionKind.RotateStation||kind==GameActionKind.ResetLayout;
        private static CommandResult Ok()=>new CommandResult(FailureCode.None);
        private void Notify(){if(disposed)return;current?.Refresh();Changed?.Invoke();}
        public void Dispose(){if(disposed)return;disposed=true;lifetime.Cancel();current?.Dispose();Changed=null;lifetime.Dispose();}
    }
}
