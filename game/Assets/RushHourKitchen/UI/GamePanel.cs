using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using RHK.Application.Contracts;
using RHK.Core;
using RHK.Economy.Contracts;
using RHK.Kitchen.Contracts;
using RHK.Orders.Contracts;
using RHK.UI.Navigation;
using UnityEngine;
using UnityEngine.UIElements;

namespace RHK.UI
{
    public sealed partial class GamePanel : IPlayableInputGate,IStationPlacementUi,IDisposable
    {
        private readonly VisualElement root;
        private readonly IPlayableSession session;
        private readonly IGameAudio audio;
        private readonly ICampaignActions campaignActions;
        private readonly IUiArtwork artwork;
        private readonly RHK.Localization.ILocalization localization;
        private readonly bool ownsArtwork;
        private readonly ISettingsRepository preferences;
        private readonly Action newCampaign,retry;
        private readonly Action<float> applyScale;
        private readonly IGameDisplay gameDisplay;
        private readonly IAccessibilitySettingsRepository accessibility;
        private readonly ToolkitUiHost host;
        private readonly ToolkitLoadingView loadingView;
        private readonly Dictionary<long,VisualElement> orderRows=new Dictionary<long,VisualElement>();
        private readonly Dictionary<long,Bindings> orderBindings=new Dictionary<long,Bindings>();
        private readonly Dictionary<string,VisualElement> recipeCards=new Dictionary<string,VisualElement>();
        private readonly Dictionary<string,Button> crewButtons=new Dictionary<string,Button>();
        private readonly Dictionary<string,IntegerField> quantities=new Dictionary<string,IntegerField>();
        private VisualElement screen,content,worldArea,inspector,crewBar,actions,tagLayer,inputPanelRoot;
        private Label hud,feedback,stationInfo,serviceStatus;
        private readonly Dictionary<string,VisualElement> stationProgressBars=new Dictionary<string,VisualElement>();
        private Bindings bindings;
        private GameSnapshot current;
        private GamePage? renderedPage;
        private int pointerFrame=-1,keyboardFrame=-1,tutorialShown=-1;
        private bool builtCampaignResult;
        private bool consentShown,waitingForSave;
        private bool disposed,dragging,pendingNew;
        private Action loadingCompleted;
        private float scale=1;
        public UiNavigationManager Navigation { get; }
        public UiLoadingManager Loading { get; }
        public bool IsModalOpen=>!disposed&&(Navigation.IsWorldInputBlocked||TutorialInteractionPolicy.Active(current));
        public bool IsStationDragging=>dragging;
        public bool IsKeyboardCaptured=>!disposed&&(keyboardFrame==Time.frameCount||(root.focusController?.focusedElement!=null&&root.focusController.focusedElement!=worldArea));

        public GamePanel(VisualElement root,IPlayableSession session,IGameAudio audio,Action requestNewCampaign,Action requestRetry,ISettingsRepository preferences=null,Action<float> applyScale=null,IAccessibilitySettingsRepository accessibility=null,bool deferAudioInitialization=false,ICampaignActions campaignActions=null,IUiArtwork artwork=null,RHK.Localization.ILocalization localization=null,IGameDisplay gameDisplay=null)
        {
            this.localization=localization??RHK.Localization.LocalizationCatalog.Russian();this.gameDisplay=gameDisplay;
            this.artwork=artwork??new ReferenceArtwork(this.localization);ownsArtwork=artwork==null;this.campaignActions=campaignActions;this.root=root;this.session=session;this.audio=audio;newCampaign=requestNewCampaign;retry=requestRetry;this.preferences=preferences;this.applyScale=applyScale;this.accessibility=accessibility;
            scale=accessibility?.LoadAccessibility().UiScale??1;applyScale?.Invoke(scale);
            host=new ToolkitUiHost(root.Q("game-root")??root);
            loadingView=new ToolkitLoadingView(host.Loading,()=>Loading.Cancel(),RetryLoading,()=>Loading.DismissError(),this.localization);
            var bodyFont=Resources.Load<UnityEngine.TextCore.Text.FontAsset>("Fonts/SourceSans3-Regular-SDF");if(bodyFont!=null)root.style.unityFontDefinition=FontDefinition.FromSDFFont(bodyFont);ApplyReferenceTypography(root);
            Loading=new UiLoadingManager(loadingView,SynchronizationContext.Current,()=>Navigation?.IsMutating??false);Navigation=new UiNavigationManager(()=>Loading.IsVisible);
            Loading.Changed+=LoadingChanged;
            Navigation.Changed+=RefreshBackdrop;
            if(!deferAudioInitialization)ApplyAudioPreferences();
            ConfigurePanelInput(true);ConfigureInputDiagnostics(true);root.RegisterCallback<KeyDownEvent>(TutorialKeyDown,TrickleDown.TrickleDown);root.RegisterCallback<ClickEvent>(TutorialClick,TrickleDown.TrickleDown);root.RegisterCallback<NavigationMoveEvent>(WorldNavigationMove,TrickleDown.TrickleDown);root.RegisterCallback<NavigationSubmitEvent>(NavigationSubmit,TrickleDown.TrickleDown);root.RegisterCallback<KeyDownEvent>(KeyDown);root.RegisterCallback<PointerDownEvent>(PointerDown,TrickleDown.TrickleDown);root.RegisterCallback<WheelEvent>(Wheel,TrickleDown.TrickleDown);
            session.Changed+=Render;Render(session.Snapshot);
        }
        private bool Background=>!disposed&&!Navigation.IsWorldInputBlocked;
        public void ApplyAudioPreferences()
        {if(preferences!=null){var levels=preferences.Load();audio.SetLevels(levels.MusicPercent/100f,levels.EffectsPercent/100f);}}
        private void Send(GameAction action,GamePage? navigateAfter=null)
        {
            if(!Background||!TutorialInteractionPolicy.Allows(current,action))return;long attempt=session.Snapshot.Shift.AttemptId;var sourcePage=session.Snapshot.Page;
            if(campaignActions!=null&&PersistentAction(action.Kind)){_ = RunCampaignActionAsync(action,navigateAfter);return;}var result=session.Execute(action);
            audio.Play(result.Succeeded?(action.Kind==GameActionKind.PlaceStation?"station-place":action.Kind==GameActionKind.RotateStation?"station-rotate":"ui-confirm"):"ui-denied");
            FinishShoppingNavigation(navigateAfter,sourcePage,attempt,result);
        }
        private void ConfirmCartAndPrepare()
        {if(current.CartPaid)Send(new GameAction(GameActionKind.Navigate,page:GamePage.Kitchen));else Send(new GameAction(GameActionKind.BuyCart),GamePage.Kitchen);}
        private void FinishShoppingNavigation(GamePage? next,GamePage sourcePage,long attempt,CommandResult result)
        {
            if(!next.HasValue||!result.Succeeded||!Background||sourcePage!=GamePage.Shopping)return;
            var snapshot=session.Snapshot;if(snapshot.Page!=sourcePage||snapshot.Shift.AttemptId!=attempt||!snapshot.CartPaid)return;
            var navigation=session.Execute(new GameAction(GameActionKind.Navigate,page:next.Value));if(!navigation.Succeeded)audio.Play("ui-denied");
        }
        public async void BeginCampaignInitialization()
        {
            if(disposed||Loading.IsVisible)return;
            loadingCompleted=null;
            await Loading.RunAsync(LoadingTitle(localization.Text("text.368814c62f70")),async(ct,p)=>
            {
                await audio.PrepareAsync(ct,new AudioProgress(p));ct.ThrowIfCancellationRequested();
                if(campaignActions!=null&&session.Snapshot.Campaign?.SaveStatus==CampaignSaveStatus.NotLoaded)
                    await campaignActions.ExecuteAsync(new GameAction(GameActionKind.InitializeCampaign),ct);
            });
        }
        private async System.Threading.Tasks.Task<CommandResult> RunCampaignActionAsync(GameAction action,GamePage? navigateAfter=null)
        {
            loadingCompleted=null;
            long attempt=session.Snapshot.Shift.AttemptId;var sourcePage=session.Snapshot.Page;
            CommandResult result=new CommandResult(FailureCode.None);
            var loading=await Loading.RunAsync(LoadingTitle(localization.Text("text.5300f7137d26")),async(ct,progress)=>{result=await campaignActions.ExecuteAsync(action,ct);});
            if(disposed)return new CommandResult(FailureCode.Disposed);
            if(loading.Outcome==LoadOutcome.Success)audio.Play(result.Succeeded?"ui-confirm":"ui-denied");
            Render(session.Snapshot);
            if(loading.Outcome==LoadOutcome.Success)FinishShoppingNavigation(navigateAfter,sourcePage,attempt,result);
            return loading.Outcome==LoadOutcome.Success?result:new CommandResult(FailureCode.InvalidData);
        }
        private void Build(GameSnapshot state)
        {
            var candidate=CloneUi("GameScreen","game-screen");var owned=new Bindings();
            var screenId="game."+state.Page+(state.Page==GamePage.Results&&state.Campaign!=null?(state.Campaign.CurrentResult==null?".saving":".saved"):"");
            if(!Navigation.ShowScreen(screenId,()=>new ToolkitUiView(screenId,candidate,host.Screens,owned.Dispose))){owned.Dispose();return;}
            builtCampaignResult=state.Campaign?.CurrentResult!=null;screen=candidate;bindings=owned;renderedPage=state.Page;orderRows.Clear();orderBindings.Clear();recipeCards.Clear();crewButtons.Clear();quantities.Clear();stationProgressBars.Clear();
            content=screen.Q("content");worldArea=screen.Q("world-area");inspector=screen.Q("inspector");crewBar=screen.Q("crew-bar");actions=screen.Q("actions");tagLayer=screen.Q("station-tags");hud=screen.Q<Label>("hud");feedback=screen.Q<Label>("feedback");
            ConfigureReferenceShell(state);
            owned.Click(screen.Q<Button>("home"),()=>Send(current.Campaign?.IsReplay==true?new GameAction(GameActionKind.ReturnToCampaign):new GameAction(GameActionKind.Navigate,page:GamePage.MainMenu)));
            owned.Click(screen.Q<Button>("settings"),OpenSettings);
            bool world=state.Page==GamePage.Kitchen||state.Page==GamePage.Service;
            content.style.display=world?DisplayStyle.None:DisplayStyle.Flex;worldArea.style.display=world?DisplayStyle.Flex:DisplayStyle.None;inspector.style.display=world?DisplayStyle.Flex:DisplayStyle.None;
            screen.Q<Label>("eyebrow").text=state.Page==GamePage.Service?localization.Text("text.2803e4574ad7"):localization.Text("text.59e00066b6fa");
            screen.Q<Label>("page-title").text=Title(state.Page);
            if(state.Campaign!=null){screen.Q<Label>("eyebrow").text=localization.Text("text.7fce3839c7b8", state.Campaign.ShiftNumber, state.Campaign.Title);var condition=new Label {name="shift-condition",text=state.Campaign.Condition};condition.AddToClassList("shift-condition");screen.Q("page-title").parent.Add(condition);var badge=new Label {name="save-status"};badge.AddToClassList("save-status");screen.Q("hud").parent.Add(badge);}
            if(state.Page==GamePage.MainMenu)
            {
                var center=new VisualElement();center.AddToClassList("center-card");content.Add(center);
                Text(center,localization.Text("text.efd2896ec635"),"page-title");
                Text(center,state.Campaign==null?localization.Text("text.25aa90b57cd5", state.Shift.Goal):localization.Text("text.30ff3485420b"),"card-detail");
                AddButton(center,"new-game",localization.Text("text.6f7120a639d3"),()=>{if(!Background)return;if(current.HasCampaign)ConfirmNewGame();else PrepareAudio(true);});
                AddButton(center,"continue-game",localization.Text("text.a42aee58d60a"),()=>PrepareAudio(false),state.HasCampaign);
                if(state.Campaign!=null)AddButton(center,"campaign-progress",state.Campaign.IsReplay?"Вернуться в кампанию":localization.Text("text.e6be02acc133"),()=>Send(current.Campaign.IsReplay?new GameAction(GameActionKind.ReturnToCampaign):new GameAction(GameActionKind.Navigate,page:GamePage.Campaign)));
            }
            else if(state.Page==GamePage.Menu)
            {
                foreach(var recipe in state.Recipes)
                {
                    var card=Card(localization.Known(recipe.Name),localization.Text("text.8391da809dd9", localization.Text("text.41aaa3c95b44", recipe.Price, recipe.Cost, recipe.Steps), (recipe.Unlocked?"":localization.Text("text.d5aad85a1e9b"))));content.Add(card);recipeCards.Add(recipe.Id,card);if(!recipe.Unlocked)card.AddToClassList("locked");
                    AddButton(card.Q("card-content"),"recipe-"+recipe.Id,localization.Text("text.38aa0ac1ffe1"),()=>Send(new GameAction(GameActionKind.ToggleRecipe,recipe.Id)),recipe.Unlocked);
                }
                AddButton(actions,"next-menu",localization.Text("text.8ba7761ad684"),()=>Send(new GameAction(GameActionKind.Navigate,page:GamePage.Shopping)));
            }
            else if(state.Page==GamePage.Shopping)
            {
                foreach(var line in state.Cart)
                {
                    var row=new VisualElement();row.AddToClassList("shopping-row");content.Add(row);var label=Text(row,localization.Text("text.3c083b174fd7", localization.Known(line.Name), line.Price, line.Available),"shopping-label");label.name="stock-"+line.IngredientId;
                    AddButton(row,"minus-"+line.IngredientId,"−",()=>Send(new GameAction(GameActionKind.SetCartQuantity,line.IngredientId,value:Math.Max(0,current.Cart.First(i=>i.IngredientId==line.IngredientId).Quantity-1))));
                    var quantity=new IntegerField {name="qty-"+line.IngredientId};quantity.AddToClassList("quantity");row.Add(quantity);quantities.Add(line.IngredientId,quantity);owned.Change(quantity,(ChangeEvent<int> evt)=>Send(new GameAction(GameActionKind.SetCartQuantity,line.IngredientId,value:evt.newValue)));
                    AddButton(row,"plus-"+line.IngredientId,"+",()=>Send(new GameAction(GameActionKind.SetCartQuantity,line.IngredientId,value:current.Cart.First(i=>i.IngredientId==line.IngredientId).Quantity+1)));
                }
                AddButton(actions,"forecast-cart",localization.Text("text.ab08ff2cb152"),()=>Send(new GameAction(GameActionKind.ForecastCart)));
                AddButton(actions,"buy-cart",localization.Text("text.a9c87413e02f"),ConfirmCartAndPrepare);
                AddButton(actions,"to-menu",localization.Text("text.122f71765026"),()=>Send(new GameAction(GameActionKind.Navigate,page:GamePage.Menu)));
                AddButton(actions,"to-kitchen",localization.Text("text.535971f5724e"),()=>Send(new GameAction(GameActionKind.Navigate,page:GamePage.Kitchen)));
            }
            else if(state.Page==GamePage.Kitchen)
            {
                Text(inspector,localization.Text("text.48c4a555744f"),"card-title");
                var choice=new DropdownField(state.Shift.Stations.Select(s=>StationDisplayName(state,s)).ToList(),0){name="station-choice"};inspector.Add(choice);
                owned.Change(choice,(ChangeEvent<string> evt)=>{var stations=current.Shift.Stations.ToArray();int index=Array.FindIndex(stations,s=>StationDisplayName(current,s)==evt.newValue);if(index>=0)Send(new GameAction(GameActionKind.SelectStation,stations[index].Id));});
                stationInfo=Text(inspector,"","card-detail");
                AddButton(inspector,"rotate-station",localization.Text("text.2f6f7db605c2"),()=>Send(new GameAction(GameActionKind.RotateStation,value:1)));
                if(state.Equipment!=null){AddButton(inspector,"equipment-open",localization.Text("text.43df17c2895a"),OpenEquipment);AddButton(inspector,"store-selected-equipment",localization.Text("text.5d31dd9dd4c8"),StoreSelectedEquipment);}
                AddButton(inspector,"reset-layout",localization.Text("text.e43b5bcb915f"),()=>Send(new GameAction(GameActionKind.ResetLayout)));
                Text(inspector,localization.Text("text.1d304e871f2f"),"card-detail");
                serviceStatus=Text(inspector,"","card-detail");
                foreach(var chef in state.Crew)
                {var button=AddButton(crewBar,"chef-"+chef.Id,localization.Known(chef.Name)+"\n"+chef.Skills,()=>Send(new GameAction(GameActionKind.ToggleChef,chef.Id)));button.AddToClassList("crew-card");crewButtons.Add(chef.Id,button);}
                AddButton(actions,"prep-menu",localization.Text("text.122f71765026"),()=>Send(new GameAction(GameActionKind.Navigate,page:GamePage.Menu)));
                AddButton(actions,"prep-shopping",localization.Text("text.479326c91ee0"),()=>Send(new GameAction(GameActionKind.Navigate,page:GamePage.Shopping)));
                AddButton(actions,"start-shift",state.Campaign?.IsEditingNextPlan==true?localization.Text("text.c91be5960b82"):localization.Text("text.50d5856c5475"),()=>Send(state.Campaign?.IsEditingNextPlan==true?new GameAction(GameActionKind.Navigate,page:GamePage.Upgrades):new GameAction(GameActionKind.Start)));
                screen.Q<Label>("world-hint").text=localization.Text("text.590453817510");
            }
            else if(state.Page==GamePage.Service)
            {
                var orderHeading=new VisualElement();orderHeading.AddToClassList("order-heading");inspector.Add(orderHeading);Text(orderHeading,localization.Text("text.5b1d42386b6d"),"card-title");var orderCount=Text(orderHeading,"","order-count");orderCount.name="order-count";var queue=new ScrollView {name="order-scroll"};queue.style.flexShrink=1;queue.style.minHeight=0;var orderList=new VisualElement{name="order-list"};queue.Add(orderList);inspector.Add(queue);
                stationInfo=Text(inspector,"","card-detail");
                foreach(var id in state.DraftCrew){var button=AddButton(crewBar,"select-"+id,"",()=>InspectChef(id));button.AddToClassList("crew-card");crewButtons.Add(id,button);}
                foreach(var id in state.DraftMenu)AddButton(actions,"close-recipe-"+id,"",()=>Send(new GameAction(GameActionKind.SetRecipeClosed,id,flag:!current.Shift.ClosedRecipes.Contains(id))));
                AddButton(actions,"pause-shift",localization.Text("text.21391816d995"),()=>Send(new GameAction(GameActionKind.TogglePause)));
                screen.Q<Label>("world-hint").text=localization.Text("text.8577dc67d7fb");
                // Starting/continuing service hands default keyboard ownership to
                // the kitchen; otherwise the framework's first Home button would
                // consume the first Space as a menu click instead of active pause.
                FocusWorld();
            }
            else if(state.Page==GamePage.Campaign||state.Page==GamePage.Upgrades||state.Page==GamePage.Recovery)
            {BuildCampaignPage(state);}
            else if(state.Page==GamePage.Results)
            {
                if(state.Campaign!=null){BuildCampaignResults(state);ApplyReferencePresentation(state);return;}
                var finances=new VisualElement();finances.AddToClassList("report-column");content.Add(finances);Text(finances,state.Shift.GoalReached?localization.Text("text.22ff31063012"):localization.Text("text.97f4a055a3c8"),"page-title");
                Text(finances,localization.Text("text.0a02756f3eef", state.Shift.Delivered, state.Shift.Goal, state.Shift.Lost, state.Shift.Missed, new string('★',state.Shift.Stars), state.Shift.Revenue, state.Shift.PurchaseCost, state.Shift.FixedCosts, state.Shift.Fines, state.Shift.Money, state.Report?.ConsumedIngredientCost??0),"card-detail");
                var delays=new VisualElement();delays.AddToClassList("report-column");content.Add(delays);Text(delays,localization.Text("text.8fe6704575ee"),"card-title");
                if(state.Report!=null)Text(delays,localization.Text("text.59bc66f1856c", state.Report.OrderDelays.Sum(d=>d.WaitingStationTicks)/10f, state.Report.OrderDelays.Sum(d=>d.WaitingChefTicks)/10f, state.Report.OrderDelays.Sum(d=>d.TransportTicks)/10f, state.Report.OrderDelays.Sum(d=>d.WorkingTicks)/10f),"card-detail");
                if(state.PreviousAttempt!=null)Text(delays,localization.Text("text.673218bd2d53", state.PreviousAttempt.Delivered, state.PreviousAttempt.Money),"card-detail");
                Text(delays,localization.Text("text.0943061ffecf"),"card-detail");
                AddButton(actions,"retry-shift",localization.Text("text.00d0f8b49686"),RetryShift);AddButton(actions,"results-home",localization.Text("text.758944d74b3e"),()=>Send(new GameAction(GameActionKind.Navigate,page:GamePage.MainMenu)));
            }
            ApplyReferencePresentation(state);
        }
        private void Render(GameSnapshot state)
        {
            if(disposed)return;RestoreTutorialInput();if(!dragging)placementPreview=null;current=state;if(state.Page!=GamePage.Kitchen)EquipmentToPlaceId=null;if(renderedPage!=state.Page||state.Page==GamePage.Results&&state.Campaign!=null&&builtCampaignResult!=(state.Campaign.CurrentResult!=null))Build(state);if(renderedPage!=state.Page)return;
            hud.text=state.Page==GamePage.Service?localization.Text("text.8412c91f42ed", Math.Max(0,state.Shift.CloseTick-state.Shift.Tick)/10f, state.Shift.Money, state.Shift.Delivered, state.Shift.Goal, state.Shift.Lost):state.Shift.Money+" ◉";
            feedback.text=state.Error??(state.Page==GamePage.Shopping?localization.Text("text.f56a7166d5fe", state.CartCost, (state.CartPaid?localization.Text("text.796e516119ca"):localization.Text("text.571b7a06a63c"))):state.Page==GamePage.Menu?localization.Text("text.9711c94cb9aa", state.DraftMenu.Count, state.Shift.PotentialDemand):state.Page==GamePage.Service?(state.Shift.PauseReasons==PauseReason.None?"Ручные очереди доступны и на паузе.":PauseText(state.Shift.PauseReasons)):localization.Text("text.2df4ed0ecb25"));
            if(state.Error==null&&state.Page==GamePage.Menu&&state.DraftMenu.Count==3)feedback.text+=localization.Text("text.0e67e2e8a0dc", state.ForecastStoveTicks/10f);
            if(state.Error==null&&state.Page==GamePage.Service&&state.Shift.Tick>=state.Shift.CloseTick-300)feedback.text=localization.Text("text.683ca8ff2140", Math.Max(0,state.Shift.CloseTick-state.Shift.Tick)/10f, (state.Shift.PauseReasons==PauseReason.None?"":PauseText(state.Shift.PauseReasons)));
            foreach(var pair in recipeCards){pair.Value.EnableInClassList("selected",state.DraftMenu.Contains(pair.Key));pair.Value.Q<Button>().text=state.DraftMenu.Contains(pair.Key)?localization.Text("text.0a99640799c4"):localization.Text("text.38aa0ac1ffe1");var option=state.Recipes.First(r=>r.Id==pair.Key);pair.Value.Q<Label>("card-detail").text=(option.Operations.Count>0?localization.Text("text.58bccb5fda54", option.Cost):localization.Text("text.98ef8ed90f74", option.Price, option.Cost, option.Steps))+(option.Unlocked?(option.ForecastCount<0?localization.Text("text.89655d15c0c4"):localization.Text("text.5e6aed76c6e3", option.ForecastCount)):localization.Text("text.719da05bf914"));}
            var forecastButton=screen.Q<Button>("forecast-cart");if(forecastButton!=null)forecastButton.SetEnabled(state.DraftMenu.Count==3);
            var next=screen.Q<Button>("next-menu");if(next!=null)next.SetEnabled(state.DraftMenu.Count==3);
            foreach(var line in state.Cart){if(quantities.TryGetValue(line.IngredientId,out var field))field.SetValueWithoutNotify(line.Quantity);var label=screen.Q<Label>("stock-"+line.IngredientId);if(label!=null)label.text=localization.Text("text.3c083b174fd7", localization.Known(line.Name), line.Price, line.Available);}
            var buy=screen.Q<Button>("buy-cart");if(buy!=null){buy.SetEnabled(state.CartPaid||state.CartCost<=state.Shift.Money);buy.text=state.CartPaid?localization.Text("text.8c575f05f7f8"):localization.Text("text.a9c87413e02f");if(state.Campaign?.IsEditingNextPlan==true)buy.style.display=DisplayStyle.None;}
            if(state.Page==GamePage.Kitchen)
            {
                UpdateStationPicker(state);
                foreach(var pair in crewButtons)pair.Value.EnableInClassList("selected",state.DraftCrew.Contains(pair.Key));
                var selected=state.Shift.Stations.FirstOrDefault(s=>s.Id==state.SelectedStationId);if(selected!=null){stationInfo.text=localization.Text("text.f25b2ceba8a5", StationDisplayName(state,selected), localization.Text("text.db5b1cf78ad4", selected.Width, selected.Height, selected.Rotation*90), (selected.IsFixed?localization.Text("text.3027f1702e34"):localization.Text("text.bf381e8cb717")));screen.Q<Button>("rotate-station").SetEnabled(!selected.IsFixed);}
                serviceStatus.text=state.Equipment!=null?localization.Text("text.a2d14b7f3a41", string.Join("\n",state.Issues.Take(4).GroupBy(i=>i.Failure).Select(group=>{
                    var texts=group.Select(i=>IssueText(i,state)).Distinct().ToArray();int colon=texts[0].IndexOf(':');
                    return "! "+(colon<0?texts[0]:texts[0].Substring(0,colon+1)+" "+string.Join(", ",texts.Select(t=>t.Substring(t.IndexOf(':')+1).Trim()).Distinct()));
                }))):localization.Text("text.4c87274224c6", state.DraftCrew.Count, string.Join("\n",state.Issues.Take(4).Select(i=>(i.BlocksStart?"! ":"△ ")+IssueText(i,state))));screen.Q<Button>("start-shift").SetEnabled(state.Campaign?.IsEditingNextPlan==true||state.CanStart);
            }
            if(state.Page==GamePage.Service)
            {
                RenderOrders(state);RenderDecisionForecast(state);
                foreach(var pair in crewButtons){var chef=state.Shift.Chefs.FirstOrDefault(c=>c.Id==pair.Key);var option=state.Crew.FirstOrDefault(c=>c.Id==pair.Key);pair.Value.text=localization.Text("text.1fd54b926781", (option?.Name??localization.Text("text.76f7f37026c6")), (chef?.TaskId>0?localization.Text("text.0232a305412b"):IdleText(chef?.IdleReason??IdleReason.NoAcceptedOrder)), option?.Skills);var queue=state.Shift.Orders.Where(o=>o.Status==OrderStatus.Active&&o.AssignedChefId==pair.Key).OrderBy(o=>o.QueueIndex).ToArray();pair.Value.text+="\nОчередь: "+(queue.Length==0?"—":string.Join(" → ",queue.Select(o=>"#"+o.Id)));
                pair.Value.EnableInClassList("selected",selectedOrder>0);}
                var stopStatus=screen.Q<Label>(className:"stop-list-hint");if(stopStatus!=null){stopStatus.text=StopListStatus(state);stopStatus.tooltip=localization.Text("text.6060f2420b12");}
                foreach(var id in state.DraftMenu){var recipe=state.Recipes.FirstOrDefault(r=>r.Id==id);screen.Q<Button>("close-recipe-"+id).text=(recipe?.Name??id)+(state.Shift.ClosedRecipes.Contains(id)?localization.Text("text.9f023910f405"):localization.Text("text.87c9e3d56df0"));}
                RenderAdmissionData(state);
                screen.Q<Button>("pause-shift").text=(state.Shift.PauseReasons&PauseReason.Tutorial)!=0?"Обучение":state.Shift.PauseReasons==PauseReason.None?localization.Text("text.21391816d995"):localization.Text("text.82f90475ec2b");screen.Q<Button>("pause-shift").SetEnabled((state.Shift.PauseReasons&(PauseReason.Tutorial|PauseReason.Settings))==0);
                RefreshStationProgress(state);
            }
            if(state.Campaign!=null)RenderCampaign(state);UpdateReferencePresentation(state);UpdateFidelityPresentation(state);if(state.Page==GamePage.Service)RenderDecisionCoach(state);ApplyTutorialInput(state);
        }
        private int QueueFor(GameSnapshot state,StationKind kind)=>state.Shift.Orders.Count(o=>o.Status==OrderStatus.Active&&!state.Shift.Tasks.Any(t=>t.OrderId==o.Id)&&ExpectedStation(state,o)==kind);
        private StationKind ExpectedStation(GameSnapshot state,OrderSnapshot order)
        {if(order.Stage<0)return StationKind.Fridge;var recipe=state.Recipes.FirstOrDefault(r=>r.Id==order.RecipeId);return recipe!=null&&order.Stage<recipe.Stations.Count?recipe.Stations[order.Stage]:StationKind.Hatch;}
        private long selectedOrder;
        private void RenderOrders(GameSnapshot state)
        {
            var active=state.Shift.Orders.Where(o=>o.Status==OrderStatus.Active).OrderBy(o=>o.ArrivalTick).ThenBy(o=>o.Id).ToArray();var list=screen.Q("order-list");
            if(!active.Any(o=>o.Id==selectedOrder))selectedOrder=0;UpdateAssignmentOffers(state);
            var orderCount=screen.Q<Label>("order-count");if(orderCount!=null)orderCount.text="Ожидают: "+active.Count(o=>o.AssignedChefId==null);
            list.AddToClassList("compact-orders");inspector.style.width=280;
            foreach(var id in orderRows.Keys.Where(id=>!active.Any(o=>o.Id==id)).ToArray()){orderBindings[id].Dispose();orderBindings.Remove(id);orderRows[id].RemoveFromHierarchy();orderRows.Remove(id);}
            foreach(var order in active)
            {
                if(!orderRows.TryGetValue(order.Id,out var row))
                {
                    row=Controls.OrderTicket.Create(order.Id,artwork.GetSprite("dish."+order.RecipeId));
                    var rowOwned=new Bindings();bindings.Own(rowOwned.Dispose);var button=row.Q<Button>();button.style.width=66;button.style.minWidth=66;
                    rowOwned.Click(button,()=>SelectQueueOrder(order.Id));
                    rowOwned.Click(row.Q<Button>("up-"+order.Id),()=>Send(new GameAction(GameActionKind.ReorderOrder,order.Id.ToString(),value:Math.Max(0,current.Shift.Orders.Single(o=>o.Id==order.Id).QueueIndex-1))));
                    rowOwned.Click(row.Q<Button>("down-"+order.Id),()=>Send(new GameAction(GameActionKind.ReorderOrder,order.Id.ToString(),value:current.Shift.Orders.Single(o=>o.Id==order.Id).QueueIndex+1)));
                    rowOwned.Click(row.Q<Button>("return-"+order.Id),()=>Send(new GameAction(GameActionKind.ReturnOrder,order.Id.ToString())));
                    var optionRow=new VisualElement{name="order-chefs-"+order.Id};optionRow.style.flexDirection=FlexDirection.Row;optionRow.style.marginTop=4;row.Insert(row.IndexOf(row.Q("queue-actions")),optionRow);
                    foreach(var chef in state.DraftCrew)
                    {
                        var pick=new Button{name="assign-"+order.Id+"-"+chef,text=state.Crew.First(c=>c.Id==chef).Name};pick.style.flexGrow=1;pick.style.flexBasis=0;pick.style.minWidth=0;pick.style.minHeight=30;pick.style.marginLeft=0;pick.style.marginRight=3;pick.style.fontSize=13;
                        optionRow.Add(pick);rowOwned.Click(pick,()=>Send(new GameAction(GameActionKind.AssignOrder,order.Id.ToString(),chefId:chef)));
                    }
                    list.Add(row);orderRows.Add(order.Id,row);orderBindings.Add(order.Id,rowOwned);ReferenceButtons(optionRow,rowOwned);
                }
                bool selected=selectedOrder==order.Id,editable=order.StartedTick<0;
                row.Q<Label>("order-title").text=(state.Recipes.FirstOrDefault(r=>r.Id==order.RecipeId)?.Name??order.RecipeId)+(state.Shift.IsFinishingAfterClose?" · без зачёта":"");
                row.Q<Label>("order-time").text=localization.Text("text.4e3722729b4f",Math.Max(0,order.DeadlineTick-state.Shift.Tick)/10f);
                var guest=row.Q<Label>("order-stage");guest.text=order.Preference==Orders.Contracts.GuestPreference.Hot?"Просит горячее":order.Preference==Orders.Contracts.GuestPreference.Cold?"Просит холодное":"";guest.style.display=order.Preference==Orders.Contracts.GuestPreference.Exact?DisplayStyle.None:DisplayStyle.Flex;row.Q("order-slack").style.display=DisplayStyle.None;row.Q<ProgressBar>().style.display=DisplayStyle.None;
                var destination=order.AssignedChefId==null?list:selected?screen.Q("selected-order-detail"):screen.Q("order-parking");if(row.parent!=destination)destination.Add(row);row.BringToFront();
                var select=row.Q<Button>("priority-"+order.Id);select.text=selected?"Выбран":"Выбрать";select.SetEnabled(editable);select.EnableInClassList("selected",selected);
                var owner=row.Q<Label>("order-queue");owner.text=state.Crew.FirstOrDefault(c=>c.Id==order.AssignedChefId)?.Name??"";owner.style.display=order.AssignedChefId==null?DisplayStyle.None:DisplayStyle.Flex;
                row.Q("queue-actions").style.display=selected&&editable&&order.AssignedChefId!=null?DisplayStyle.Flex:DisplayStyle.None;
                var choices=row.Q("order-chefs-"+order.Id);choices.style.display=selected&&editable?DisplayStyle.Flex:DisplayStyle.None;
                foreach(var chef in state.DraftCrew)
                {
                    var pick=row.Q<Button>("assign-"+order.Id+"-"+chef);var offer=selectedOffers.FirstOrDefault(o=>o.ChefId==chef);pick.SetEnabled(editable&&order.AssignedChefId!=chef&&(!selected||offer==null||offer.Failure==FailureCode.None));pick.tooltip=offer?.Failure!=FailureCode.None?offer?.Reason:"";
                }
                var rules=new SimulationRules();bool late=state.Shift.Tick>order.DeadlineTick&&rules.LateWindowTicks>0;var payment=row.Q<Label>("order-payment");payment.style.display=late?DisplayStyle.Flex:DisplayStyle.None;
                Controls.OrderTicket.UpdateLateWindow(row,state.Shift.Tick-order.DeadlineTick,rules.LateWindowTicks,order.FullPrice);
                if(late)row.Q<Label>("order-time").text="+"+((state.Shift.Tick-order.DeadlineTick)/10m).ToString("0.#",System.Globalization.CultureInfo.InvariantCulture).Replace('.',',')+" с";
                var finish=state.Decisions?.Orders.FirstOrDefault(e=>e.OrderId==order.Id)?.EstimatedFinishTick;
                int net=rules.Payment(order.FullPrice,order.DeadlineTick,finish??state.Shift.Tick);payment.text=late?((finish.HasValue?"Прогноз: ":"Сейчас: ")+(net<0?"штраф ≈"+(-net):"оплата ≈"+net+"/"+order.FullPrice)):"";
                row.tooltip=editable?"Выберите заказ, затем имя повара.":"Заказ уже готовится. Исполнителя изменить нельзя.";
                row.EnableInClassList("urgent",late);row.RemoveFromClassList("warning");row.style.width=Length.Percent(100);row.style.marginLeft=0;row.style.marginRight=0;row.style.paddingBottom=5;row.style.minHeight=38;row.style.flexDirection=FlexDirection.Column;row.style.alignItems=Align.Stretch;row.style.flexShrink=0;
            }
            Controls.LateOrderAlerts.Update(screen.Q("late-orders"),state,new SimulationRules());
        }
        private async void PrepareAudio(bool newGame)
        {if(!Background)return;pendingNew=newGame;loadingCompleted=EnterPrepared;var result=await Loading.RunAsync(LoadingTitle(localization.Text("text.5fc67b99c7a0")),async(ct,p)=>{await audio.PrepareAsync(ct,new AudioProgress(p));ct.ThrowIfCancellationRequested();if(newGame){if(campaignActions!=null){var changed=await campaignActions.ExecuteAsync(new GameAction(GameActionKind.NewCampaign),ct);if(!changed.Succeeded)return;}else newCampaign();}});if(!disposed&&result.Outcome==LoadOutcome.Success)EnterPrepared();}
        private async void RetryLoading(){if(disposed)return;var result=await Loading.RetryAsync();if(!disposed&&result.Outcome==LoadOutcome.Success)loadingCompleted?.Invoke();}
        private void EnterPrepared(){if(!pendingNew)session.Execute(new GameAction(GameActionKind.Navigate,page:current.ContinuePage));}
        private async void RetryShift()
        {if(!Background)return;if(campaignActions!=null){await RunCampaignActionAsync(new GameAction(GameActionKind.RetryCampaign));return;}pendingNew=true;await Loading.RunAsync(LoadingTitle(localization.Text("text.677687513a64")),(ct,p)=>{ct.ThrowIfCancellationRequested();retry();return System.Threading.Tasks.Task.CompletedTask;});}
        private void ConfirmNewGame()
        {
            var overlay=CloneUi("WindowShell","shell-overlay");overlay.style.display=DisplayStyle.Flex;overlay.Q<Label>("shell-title").text=localization.Text("text.bf36cd229a66");overlay.Q<Label>("shell-caption").text=localization.Text("text.23cf4891e4f0");var owned=new Bindings();
            var cancel=new Button {text=localization.Text("text.8fbe9b75cbdf"),name="new-game-cancel"};overlay.Q("shell-content").Add(cancel);owned.Click(cancel,()=>Navigation.CloseTopWindow());var confirm=new Button {text=localization.Text("text.9a885083e026"),name="new-game-confirm"};overlay.Q("shell-content").Add(confirm);owned.Click(confirm,()=>{Navigation.CloseTopWindow();PrepareAudio(true);});
            ApplyReferenceTypography(overlay);ApplyPaperSurfaces(overlay,owned);ReferenceButtons(overlay,owned);
            if(!Navigation.PushWindow("confirm-new-game",()=>new ToolkitUiView("confirm-new-game",overlay,host.Windows,owned.Dispose)))owned.Dispose();
        }
        private void OpenSettings()
        {
            if(!Background||TutorialInteractionPolicy.Active(current))return;session.Execute(new GameAction(GameActionKind.OpenSettings));var overlay=CloneUi("GameSettings","game-settings");var owned=new Bindings();
            Slider music=overlay.Q<Slider>("music-level"),sfx=overlay.Q<Slider>("sfx-level");var uiScale=overlay.Q<DropdownField>("ui-scale");
            var accessibilityValue=accessibility?.LoadAccessibility()??new AccessibilityPreferences(scale);
            uiScale.choices=new List<string>{"90%","100%","105%"};uiScale.SetValueWithoutNotify(Mathf.RoundToInt(scale*100)+"%");
            music.SetValueWithoutNotify(audio.MusicLevel);sfx.SetValueWithoutNotify(audio.SfxLevel);
            var musicTrack=new Controls.HtmlSliderTrack(music);var effectsTrack=new Controls.HtmlSliderTrack(sfx);
            owned.Own(musicTrack.Dispose);owned.Own(effectsTrack.Dispose);
            void Percentages(){overlay.Q<Label>("music-value").text=Mathf.RoundToInt(music.value*100)+"%";overlay.Q<Label>("sfx-value").text=Mathf.RoundToInt(sfx.value*100)+"%";}
            Percentages();
            ApplyReferenceTypography(overlay);ApplyPaperSurfaces(overlay,owned);ReferenceButtons(overlay,owned);
            overlay.Q<Label>(className:"page-title").style.fontSize=Mathf.Clamp(root.worldBound.width*.024f,27.2f,36);
            void Levels(){audio.SetLevels(music.value,sfx.value);preferences?.Save(new AudioPreferences(Mathf.RoundToInt(music.value*100),Mathf.RoundToInt(sfx.value*100)));Percentages();}
            void SaveAccessibility()=>accessibility?.SaveAccessibility(new AccessibilityPreferences(scale,accessibilityValue.ReduceMotion,accessibilityValue.ReduceFlashes));
            owned.Change(music,(ChangeEvent<float> evt)=>Levels());owned.Change(sfx,(ChangeEvent<float> evt)=>Levels());
            owned.Change(uiScale,(ChangeEvent<string> evt)=>{scale=int.Parse(evt.newValue.TrimEnd('%'))/100f;applyScale?.Invoke(scale);SaveAccessibility();});
            owned.Click(overlay.Q<Button>("settings-close"),()=>Navigation.CloseTopWindow());
            owned.Click(overlay.Q<Button>("settings-home"),()=>{Navigation.CloseTopWindow();Send(new GameAction(GameActionKind.Navigate,page:GamePage.MainMenu));});
            if(!Navigation.PushWindow("settings",()=>new ToolkitUiView("settings",overlay,host.Windows,()=>{owned.Dispose();if(!disposed)session.Execute(new GameAction(GameActionKind.CloseSettings));}))) {owned.Dispose();session.Execute(new GameAction(GameActionKind.CloseSettings));}
        }
        private void RefreshBackdrop(){if(!disposed){if(Navigation.IsWorldInputBlocked)CloseQueuePopup(false);host.SetBackdropBlur(Navigation.IsWorldInputBlocked);}}
        private void LoadingChanged(){if(!disposed){Navigation.RefreshInputState();RefreshBackdrop();ApplyReferenceTypography(root);loadingView.RestoreFocus();if(!Loading.IsVisible)Render(session.Snapshot);}}
        private void KeyDown(KeyDownEvent evt){if(disposed||evt.keyCode!=KeyCode.Escape)return;if(queuePopup!=null){CloseQueuePopup();keyboardFrame=Time.frameCount;evt.StopImmediatePropagation();return;}if(Loading.HandleEscape()||Navigation.HandleEscape())evt.StopImmediatePropagation();}
        private void ConfigurePanelInput(bool register)
        {
            if(register)
            {
                root.RegisterCallback<AttachToPanelEvent>(InputAttached);
                root.RegisterCallback<DetachFromPanelEvent>(InputDetached);AttachPanelInput();
            }
            else
            {
                root.UnregisterCallback<AttachToPanelEvent>(InputAttached);
                root.UnregisterCallback<DetachFromPanelEvent>(InputDetached);DetachPanelInput();
            }
        }
        private void InputAttached(AttachToPanelEvent evt){if(evt.target==root)AttachPanelInput();}
        private void InputDetached(DetachFromPanelEvent evt){if(evt.target==root)DetachPanelInput();}
        private void AttachPanelInput()
        {
            var panelRoot=root.panel?.visualTree;if(panelRoot==inputPanelRoot)return;
            DetachPanelInput();inputPanelRoot=panelRoot;
            panelRoot?.RegisterCallback<NavigationMoveEvent>(PanelWorldNavigationMove,TrickleDown.TrickleDown);
        }
        private void DetachPanelInput()
        {
            inputPanelRoot?.UnregisterCallback<NavigationMoveEvent>(PanelWorldNavigationMove,TrickleDown.TrickleDown);inputPanelRoot=null;
        }
        private void PanelWorldNavigationMove(NavigationMoveEvent evt)
        {
            if(disposed||worldArea==null||current==null||(current.Page!=GamePage.Kitchen&&current.Page!=GamePage.Service)||IsModalOpen||IsKeyboardCaptured)return;
            if(evt.target!=inputPanelRoot&&evt.target!=worldArea)return;
            if(evt.direction!=NavigationMoveEvent.Direction.Left&&evt.direction!=NavigationMoveEvent.Direction.Right&&evt.direction!=NavigationMoveEvent.Direction.Up&&evt.direction!=NavigationMoveEvent.Direction.Down)return;
            // The Input System can cache an empty leaf focus before the save loader hands
            // ownership back to the world, then target the panel root later in this update.
            // Match the gameplay keyboard gate; actual controls and Tab remain UI-owned.
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            Debug.Log("RHK_PANEL_WORLD_GUARD frame="+Time.frameCount+" direction="+evt.direction+" target="+InputElement(evt.target as VisualElement)+InputContext());
#endif
            inputPanelRoot.focusController?.IgnoreEvent(evt);evt.StopImmediatePropagation();
            if(root.focusController?.focusedElement==null)FocusWorld();
        }
        private void ConfigureInputDiagnostics(bool register)
        {
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            if(register)
            {
                root.RegisterCallback<KeyDownEvent>(TraceKeyboard,TrickleDown.TrickleDown);
                root.RegisterCallback<AttachToPanelEvent>(TraceAttached);
                root.RegisterCallback<DetachFromPanelEvent>(TraceDetached);
                AttachPanelDiagnostics();
            }
            else
            {
                root.UnregisterCallback<KeyDownEvent>(TraceKeyboard,TrickleDown.TrickleDown);
                root.UnregisterCallback<AttachToPanelEvent>(TraceAttached);
                root.UnregisterCallback<DetachFromPanelEvent>(TraceDetached);
                DetachPanelDiagnostics();
            }
#endif
        }
#if DEVELOPMENT_BUILD || UNITY_EDITOR
        private VisualElement diagnosticPanelRoot;
        private void TraceAttached(AttachToPanelEvent evt){if(evt.target==root)AttachPanelDiagnostics();}
        private void TraceDetached(DetachFromPanelEvent evt){if(evt.target==root)DetachPanelDiagnostics();}
        private void AttachPanelDiagnostics()
        {
            var panelRoot=root.panel?.visualTree;if(panelRoot==diagnosticPanelRoot)return;
            DetachPanelDiagnostics();diagnosticPanelRoot=panelRoot;if(panelRoot==null)return;
            panelRoot.RegisterCallback<NavigationMoveEvent>(TracePanelNavigation,TrickleDown.TrickleDown);
            panelRoot.RegisterCallback<KeyDownEvent>(TracePanelKeyboard,TrickleDown.TrickleDown);
            panelRoot.RegisterCallback<FocusInEvent>(TraceFocusIn,TrickleDown.TrickleDown);
            panelRoot.RegisterCallback<FocusOutEvent>(TraceFocusOut,TrickleDown.TrickleDown);
        }
        private void DetachPanelDiagnostics()
        {
            if(diagnosticPanelRoot==null)return;
            diagnosticPanelRoot.UnregisterCallback<NavigationMoveEvent>(TracePanelNavigation,TrickleDown.TrickleDown);
            diagnosticPanelRoot.UnregisterCallback<KeyDownEvent>(TracePanelKeyboard,TrickleDown.TrickleDown);
            diagnosticPanelRoot.UnregisterCallback<FocusInEvent>(TraceFocusIn,TrickleDown.TrickleDown);
            diagnosticPanelRoot.UnregisterCallback<FocusOutEvent>(TraceFocusOut,TrickleDown.TrickleDown);
            diagnosticPanelRoot=null;
        }
        private string InputContext()=>" focus="+InputElement(root.focusController?.focusedElement as VisualElement)+" world="+InputElement(worldArea)+" modal="+IsModalOpen+" capture="+IsKeyboardCaptured+" keyboardFrame="+keyboardFrame+" page="+current?.Page;
        private void TracePanelNavigation(NavigationMoveEvent evt)
        {
            if(evt.direction!=NavigationMoveEvent.Direction.Left&&evt.direction!=NavigationMoveEvent.Direction.Right&&evt.direction!=NavigationMoveEvent.Direction.Up&&evt.direction!=NavigationMoveEvent.Direction.Down)return;
            Debug.Log("RHK_PANEL_NAV frame="+Time.frameCount+" direction="+evt.direction+" target="+InputElement(evt.target as VisualElement)+InputContext());
        }
        private void TracePanelKeyboard(KeyDownEvent evt)
        {
            if(evt.keyCode!=KeyCode.R&&evt.keyCode!=KeyCode.LeftArrow&&evt.keyCode!=KeyCode.RightArrow&&evt.keyCode!=KeyCode.UpArrow&&evt.keyCode!=KeyCode.DownArrow)return;
            Debug.Log("RHK_PANEL_KEY frame="+Time.frameCount+" key="+evt.keyCode+" target="+InputElement(evt.target as VisualElement)+InputContext());
        }
        private void TraceFocusIn(FocusInEvent evt)=>Debug.Log("RHK_PANEL_FOCUS_IN frame="+Time.frameCount+" target="+InputElement(evt.target as VisualElement)+" related="+InputElement(evt.relatedTarget as VisualElement)+InputContext());
        private void TraceFocusOut(FocusOutEvent evt)=>Debug.Log("RHK_PANEL_FOCUS_OUT frame="+Time.frameCount+" target="+InputElement(evt.target as VisualElement)+" related="+InputElement(evt.relatedTarget as VisualElement)+InputContext());
        private string InputElement(VisualElement element)=>element==null?"null":element.GetType().Name+"/"+element.name+"#"+element.GetHashCode();
        private void TraceKeyboard(KeyDownEvent evt)
        {
            if(evt.keyCode!=KeyCode.R&&evt.keyCode!=KeyCode.LeftArrow&&evt.keyCode!=KeyCode.RightArrow&&evt.keyCode!=KeyCode.UpArrow&&evt.keyCode!=KeyCode.DownArrow)return;
            Debug.Log("RHK_UI_KEY frame="+Time.frameCount+" key="+evt.keyCode+" target="+InputElement(evt.target as VisualElement)+" focus="+InputElement(root.focusController?.focusedElement as VisualElement)+" world="+InputElement(worldArea)+" modal="+IsModalOpen+" capture="+IsKeyboardCaptured+" keyboardFrame="+keyboardFrame+" page="+current?.Page);
        }
#endif
        private void WorldNavigationMove(NavigationMoveEvent evt)
        {
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            if(evt.direction==NavigationMoveEvent.Direction.Left||evt.direction==NavigationMoveEvent.Direction.Right||evt.direction==NavigationMoveEvent.Direction.Up||evt.direction==NavigationMoveEvent.Direction.Down)
                Debug.Log("RHK_UI_NAV frame="+Time.frameCount+" direction="+evt.direction+" target="+InputElement(evt.target as VisualElement)+" focus="+InputElement(root.focusController?.focusedElement as VisualElement)+" world="+InputElement(worldArea)+" modal="+IsModalOpen+" capture="+IsKeyboardCaptured);
#endif
            if(disposed||evt.target!=worldArea||IsModalOpen)return;
            if(evt.direction!=NavigationMoveEvent.Direction.Left&&evt.direction!=NavigationMoveEvent.Direction.Right&&evt.direction!=NavigationMoveEvent.Direction.Up&&evt.direction!=NavigationMoveEvent.Direction.Down)return;
            // Arrow keys belong to the kitchen while its proxy owns the event.
            // Keep native Tab/Next/Previous and navigation in actual controls intact.
            worldArea.focusController?.IgnoreEvent(evt);evt.StopImmediatePropagation();
        }
        private void NavigationSubmit(NavigationSubmitEvent evt)
        {
            if(!TutorialElementAllowed(evt.target as VisualElement)){evt.StopImmediatePropagation();return;}PlayButtonClick(evt.target as VisualElement);
            // Preserve UI ownership even when the submitted action replaces the page
            // and transfers focus to the kitchen during this same input update.
            for(var element=evt.target as VisualElement;element!=null;element=element.parent)
                if(element.ClassListContains("input-blocker")){keyboardFrame=Time.frameCount;return;}
        }
        private void PointerDown(PointerDownEvent evt){if(evt.button==0)DismissQueuePopupOutside(evt.target as VisualElement);Record(evt.target as VisualElement);if(evt.button==0)PlayButtonClick(evt.target as VisualElement);}
        private void PlayButtonClick(VisualElement element)
        {for(;element!=null;element=element.parent)if(element is Button button){if(button.enabledInHierarchy)audio.Play("ui-click");return;}}
        private void Wheel(WheelEvent evt)=>Record(evt.target as VisualElement);
        private void Record(VisualElement element){for(;element!=null;element=element.parent)if(element.ClassListContains("input-blocker")){pointerFrame=Time.frameCount;return;}}
        public bool IsPointerOverUI(float x,float y){if(disposed||root.panel==null)return false;if(pointerFrame==Time.frameCount)return true;var point=RuntimePanelUtils.ScreenToPanel(root.panel,new Vector2(x,Screen.height-y));for(var e=root.panel.Pick(point);e!=null;e=e.parent)if(e.ClassListContains("input-blocker"))return true;return false;}
        public void FocusWorld(){if(worldArea!=null&&worldArea.resolvedStyle.display!=DisplayStyle.None)worldArea.Focus();else root.focusController?.focusedElement?.Blur();}
        public void SetDragState(bool value){if(dragging==value)return;dragging=value;if(current?.Page==GamePage.Kitchen)UpdateFidelityPresentation(current);}
        public Rect WorldViewport
        {get{if(worldArea==null||worldArea.resolvedStyle.display==DisplayStyle.None||root.worldBound.width<=0||root.worldBound.height<=0)return new Rect(0,0,1,1);var rect=worldArea.worldBound;var all=root.worldBound;return new Rect((rect.x-all.x)/all.width,1-(rect.y+rect.height-all.y)/all.height,rect.width/all.width,rect.height/all.height);}}
        public void PositionStationLabels(IReadOnlyDictionary<string,Vector2> positions)
        {
            if(disposed||root.panel==null||worldArea==null)return;
            foreach(var pair in stationProgressBars)
            {
                var callout=pair.Value;
                if(!positions.TryGetValue(pair.Key,out var position)){callout.style.display=DisplayStyle.None;continue;}
                callout.style.display=DisplayStyle.Flex;
                var point=RuntimePanelUtils.ScreenToPanel(root.panel,new Vector2(position.x,Screen.height-position.y));var local=worldArea.WorldToLocal(point);
                float w=96,h=12;
                callout.style.left=Mathf.Clamp(local.x-w/2,8,Mathf.Max(8,worldArea.layout.width-w-8));
                callout.style.top=Mathf.Clamp(local.y-36,8,Mathf.Max(8,worldArea.layout.height-h-8));
            }
        }
        public void Dispose(){if(disposed)return;disposed=true;session.Changed-=Render;ConfigurePanelInput(false);ConfigureInputDiagnostics(false);root.UnregisterCallback<KeyDownEvent>(TutorialKeyDown,TrickleDown.TrickleDown);root.UnregisterCallback<ClickEvent>(TutorialClick,TrickleDown.TrickleDown);root.UnregisterCallback<NavigationMoveEvent>(WorldNavigationMove,TrickleDown.TrickleDown);root.UnregisterCallback<NavigationSubmitEvent>(NavigationSubmit,TrickleDown.TrickleDown);root.UnregisterCallback<KeyDownEvent>(KeyDown);root.UnregisterCallback<PointerDownEvent>(PointerDown,TrickleDown.TrickleDown);root.UnregisterCallback<WheelEvent>(Wheel,TrickleDown.TrickleDown);Loading.Changed-=LoadingChanged;Navigation.Changed-=RefreshBackdrop;Loading.Dispose();Navigation.Dispose();host.Dispose();if(ownsArtwork)artwork.Dispose();}
        private VisualElement Card(string title,string detail){var card=CloneUi("GameCard","card-root");card.Q<Label>("card-title").text=title;card.Q<Label>("card-detail").text=detail;return card;}
        private Button AddButton(VisualElement parent,string name,string text,Action action,bool enabled=true){var button=new Button {name=name,text=localization.Known(text)};parent.Add(button);button.SetEnabled(enabled);bindings.Click(button,action);return button;}
        private Label Text(VisualElement parent,string text,string style){var label=new Label(localization.Known(text));label.AddToClassList(style);parent.Add(label);return label;}
        private string Title(GamePage page)=>page==GamePage.Campaign?localization.Text("text.1990841fbcb9"):page==GamePage.Upgrades?localization.Text("text.d04cfd9e2bb5"):page==GamePage.Recovery?localization.Text("text.7188791af402"):page==GamePage.MainMenu?localization.Text("text.021ded1636d2"):page==GamePage.Menu?localization.Text("text.153ca6558f7b"):page==GamePage.Shopping?localization.Text("text.ef6f31ba424c"):page==GamePage.Kitchen?localization.Text("text.8779b3ccbd8b"):page==GamePage.Service?localization.Text("text.41477f2aa594"):localization.Text("text.537dbc601138");
        private string StationName(StationKind kind)=>kind==StationKind.Fridge?localization.Text("text.9ac26d16d02d"):kind==StationKind.Prep?localization.Text("text.3fdf7bc304ae"):kind==StationKind.Stove?localization.Text("text.ceca0b6fe220"):kind==StationKind.Assembly?localization.Text("text.8c39bb691b95"):localization.Text("text.eba0254cb6ac");
        private string IdleText(IdleReason reason)
        {switch(reason){case IdleReason.NoFeasibleDeadline:return localization.Text("text.69fec840ac5e");case IdleReason.WaitingForProduct:return localization.Text("text.968ca3b9d820");case IdleReason.StationBusy:return localization.Text("text.ba5616c97284");case IdleReason.Unreachable:return localization.Text("text.f0509dc7a30e");case IdleReason.NoCompatibleSkill:return localization.Text("text.af30f432b657");default:return localization.Text("text.996d33152c52");}}
        private string PauseText(PauseReason reason)
        {if((reason&PauseReason.Tutorial)!=0)return localization.Text("text.00e9ad0bb1c3");if((reason&PauseReason.Settings)!=0)return localization.Text("text.e66b945a2d41");if((reason&PauseReason.Focus)!=0)return localization.Text("text.d831c030e3c6");return localization.Text("text.49e94329806c");}
        private string IssueText(PreparationIssue issue,GameSnapshot state)
        {
            var ids=(issue.EntityId??"").Split(':');var station=state.Shift.Stations.FirstOrDefault(s=>ids.Contains(s.Id));var recipe=state.Recipes.FirstOrDefault(r=>ids.Contains(r.Id));string name=station!=null?StationDisplayName(state,station):recipe?.Name??"Рабочая цепочка";
            if(issue.Failure==FailureCode.Unreachable)
            {
                if(station!=null)return "Нет пути: «"+name+"» · подход "+(station.Access.X+1)+", "+(station.Access.Y+1)+".";
                if(recipe!=null)return "Нет пути: «"+recipe.Name+"» · "+string.Join(" → ",new[]{"Холодильник"}.Concat(recipe.Stations.Select(StationName)).Concat(new[]{"Выдача"}))+".";
                return "Нет доступной цепочки до выдачи. Проверьте проходы к рабочим сторонам станций.";
            }
            switch(issue.Failure){case FailureCode.InvalidCrew:return localization.Text("text.b357922e80a8");case FailureCode.InvalidMenu:return localization.Text("text.dfccb65ce5e7");case FailureCode.InsufficientStock:return localization.Text("text.5a72adf8499b");case FailureCode.MissingSkill:return localization.Text("text.46b364435752", name);case FailureCode.Unreachable:return localization.Text("text.9c7dd4f17cbe", name);case FailureCode.InvalidPlacement:return localization.Text("text.77d74be43edd", name);default:return localization.Text("text.bf83b3e8daff");}
        }
        private sealed class AudioProgress:IProgress<float?> {private readonly IProgress<LoadProgress> target;public AudioProgress(IProgress<LoadProgress> target){this.target=target;}public void Report(float? value)=>target.Report(new LoadProgress(value));}
        private sealed class Bindings:IDisposable
        {
            private readonly List<Action> release=new List<Action>();private bool disposed;
            public void Own(Action cleanup)=>release.Add(cleanup);
            public void Click(Button button,Action callback){Action guarded=()=>{if(!disposed)callback();};button.clicked+=guarded;release.Add(()=>button.clicked-=guarded);}
            public void Change<T>(INotifyValueChanged<T> field,EventCallback<ChangeEvent<T>> callback){var element=(VisualElement)field;EventCallback<ChangeEvent<T>> guarded=evt=>{if(!disposed)callback(evt);};element.RegisterCallback(guarded);release.Add(()=>element.UnregisterCallback(guarded));}
            public void Dispose(){if(disposed)return;disposed=true;foreach(var unbind in release)unbind();release.Clear();}
        }
    }
}
