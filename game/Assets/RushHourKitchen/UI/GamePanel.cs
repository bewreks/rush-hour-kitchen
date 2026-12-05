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
        private readonly bool ownsArtwork;
        private readonly ISettingsRepository preferences;
        private readonly Action newCampaign,retry;
        private readonly Action<float> applyScale;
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
        private ProgressBar operationProgress;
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
        public bool IsModalOpen=>!disposed&&Navigation.IsWorldInputBlocked;
        public bool IsStationDragging=>dragging;
        public bool IsKeyboardCaptured=>!disposed&&(keyboardFrame==Time.frameCount||(root.focusController?.focusedElement!=null&&root.focusController.focusedElement!=worldArea));

        public GamePanel(VisualElement root,IPlayableSession session,IGameAudio audio,Action requestNewCampaign,Action requestRetry,ISettingsRepository preferences=null,Action<float> applyScale=null,IAccessibilitySettingsRepository accessibility=null,bool deferAudioInitialization=false,ICampaignActions campaignActions=null,IUiArtwork artwork=null)
        {
            this.artwork=artwork??new ReferenceArtwork();ownsArtwork=artwork==null;this.campaignActions=campaignActions;this.root=root;this.session=session;this.audio=audio;newCampaign=requestNewCampaign;retry=requestRetry;this.preferences=preferences;this.applyScale=applyScale;this.accessibility=accessibility;
            scale=accessibility?.LoadAccessibility().UiScale??1;applyScale?.Invoke(scale);
            host=new ToolkitUiHost(root.Q("game-root")??root);
            loadingView=new ToolkitLoadingView(host.Loading,()=>Loading.Cancel(),RetryLoading,()=>Loading.DismissError());
            var bodyFont=Resources.Load<UnityEngine.TextCore.Text.FontAsset>("Fonts/SourceSans3-Regular-SDF");if(bodyFont!=null)root.style.unityFontDefinition=FontDefinition.FromSDFFont(bodyFont);ApplyReferenceTypography(root);
            Loading=new UiLoadingManager(loadingView,SynchronizationContext.Current,()=>Navigation?.IsMutating??false);Navigation=new UiNavigationManager(()=>Loading.IsVisible);
            Loading.Changed+=LoadingChanged;
            Navigation.Changed+=RefreshBackdrop;
            if(!deferAudioInitialization)ApplyAudioPreferences();
            ConfigurePanelInput(true);ConfigureInputDiagnostics(true);root.RegisterCallback<NavigationMoveEvent>(WorldNavigationMove,TrickleDown.TrickleDown);root.RegisterCallback<NavigationSubmitEvent>(NavigationSubmit,TrickleDown.TrickleDown);root.RegisterCallback<KeyDownEvent>(KeyDown);root.RegisterCallback<PointerDownEvent>(PointerDown,TrickleDown.TrickleDown);root.RegisterCallback<WheelEvent>(Wheel,TrickleDown.TrickleDown);
            session.Changed+=Render;Render(session.Snapshot);
        }
        private bool Background=>!disposed&&!Navigation.IsWorldInputBlocked;
        public void ApplyAudioPreferences()
        {if(preferences!=null){var levels=preferences.Load();audio.SetLevels(levels.MusicPercent/100f,levels.EffectsPercent/100f);}}
        private void Send(GameAction action,GamePage? navigateAfter=null)
        {
            if(!Background)return;long attempt=session.Snapshot.Shift.AttemptId;var sourcePage=session.Snapshot.Page;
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
            await Loading.RunAsync(LoadingTitle("Готовим главное меню"),async(ct,p)=>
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
            var loading=await Loading.RunAsync(LoadingTitle("Сохраняем изменения"),async(ct,progress)=>{result=await campaignActions.ExecuteAsync(action,ct);});
            if(disposed)return new CommandResult(FailureCode.Disposed);
            if(loading.Outcome==LoadOutcome.Success)audio.Play(result.Succeeded?"ui-confirm":"ui-denied");
            Render(session.Snapshot);
            if(loading.Outcome==LoadOutcome.Success)FinishShoppingNavigation(navigateAfter,sourcePage,attempt,result);
            return loading.Outcome==LoadOutcome.Success?result:new CommandResult(FailureCode.InvalidData);
        }
        private void Build(GameSnapshot state)
        {
            var candidate=UiTemplates.Clone("GameScreen","game-screen");var owned=new Bindings();
            var screenId="game."+state.Page+(state.Page==GamePage.Results&&state.Campaign!=null?(state.Campaign.CurrentResult==null?".saving":".saved"):"");
            if(!Navigation.ShowScreen(screenId,()=>new ToolkitUiView(screenId,candidate,host.Screens,owned.Dispose))){owned.Dispose();return;}
            builtCampaignResult=state.Campaign?.CurrentResult!=null;screen=candidate;bindings=owned;renderedPage=state.Page;orderRows.Clear();orderBindings.Clear();recipeCards.Clear();crewButtons.Clear();quantities.Clear();
            content=screen.Q("content");worldArea=screen.Q("world-area");inspector=screen.Q("inspector");crewBar=screen.Q("crew-bar");actions=screen.Q("actions");tagLayer=screen.Q("station-tags");hud=screen.Q<Label>("hud");feedback=screen.Q<Label>("feedback");
            ConfigureReferenceShell(state);
            owned.Click(screen.Q<Button>("home"),()=>Send(new GameAction(GameActionKind.Navigate,page:GamePage.MainMenu)));
            owned.Click(screen.Q<Button>("settings"),OpenSettings);
            bool world=state.Page==GamePage.Kitchen||state.Page==GamePage.Service;
            content.style.display=world?DisplayStyle.None:DisplayStyle.Flex;worldArea.style.display=world?DisplayStyle.Flex:DisplayStyle.None;inspector.style.display=world?DisplayStyle.Flex:DisplayStyle.None;
            screen.Q<Label>("eyebrow").text=state.Page==GamePage.Service?"СМЕНА 1 · ПЕРВЫЙ ВЕЧЕР":"ШЕФ СМЕНЫ · ТВОЯ КОМАНДА. ТВОЯ КУХНЯ.";
            screen.Q<Label>("page-title").text=Title(state.Page);
            if(state.Campaign!=null){screen.Q<Label>("eyebrow").text=$"СМЕНА {state.Campaign.ShiftNumber} ИЗ 6 · {state.Campaign.Title}";var condition=new Label {name="shift-condition",text=state.Campaign.Condition};condition.AddToClassList("shift-condition");screen.Q("page-title").parent.Add(condition);var badge=new Label {name="save-status"};badge.AddToClassList("save-status");screen.Q("hud").parent.Add(badge);}
            if(state.Page==GamePage.MainMenu)
            {
                var center=new VisualElement();center.AddToClassList("center-card");content.Add(center);
                Text(center,"Выбери меню. Организуй кухню. Справься с вечерним потоком.","page-title");
                Text(center,state.Campaign==null?"Одна смена · 4 минуты · цель: "+state.Shift.Goal+" заказов и деньги ≥ 0. Прогресс этого среза хранится только до перезагрузки страницы.":"Шесть вечеров, три блюда в меню, два повара. Сохраняются прогресс и план. После перезагрузки незаконченная смена возвращается к подготовке: корзину нужно оплатить заново.","card-detail");
                AddButton(center,"new-game","Новая игра",()=>{if(!Background)return;if(current.HasCampaign)ConfirmNewGame();else PrepareAudio(true);});
                AddButton(center,"continue-game","Продолжить",()=>PrepareAudio(false),state.HasCampaign);
                if(state.Campaign!=null)AddButton(center,"campaign-progress","Кампания",()=>Send(new GameAction(GameActionKind.Navigate,page:GamePage.Campaign)));
            }
            else if(state.Page==GamePage.Menu)
            {
                foreach(var recipe in state.Recipes)
                {
                    var card=Card(recipe.Name,$"Цена {recipe.Price} · продукты {recipe.Cost}\n{recipe.Steps}"+(recipe.Unlocked?"":"\nОткроется в кампании"));content.Add(card);recipeCards.Add(recipe.Id,card);if(!recipe.Unlocked)card.AddToClassList("locked");
                    AddButton(card.Q("card-content"),"recipe-"+recipe.Id,"Выбрать",()=>Send(new GameAction(GameActionKind.ToggleRecipe,recipe.Id)),recipe.Unlocked);
                }
                AddButton(actions,"next-menu","К закупке",()=>Send(new GameAction(GameActionKind.Navigate,page:GamePage.Shopping)));
            }
            else if(state.Page==GamePage.Shopping)
            {
                foreach(var line in state.Cart)
                {
                    var row=new VisualElement();row.AddToClassList("shopping-row");content.Add(row);var label=Text(row,line.Name+" · цена "+line.Price+"\nНа складе: "+line.Available,"shopping-label");label.name="stock-"+line.IngredientId;
                    AddButton(row,"minus-"+line.IngredientId,"−",()=>Send(new GameAction(GameActionKind.SetCartQuantity,line.IngredientId,value:Math.Max(0,current.Cart.First(i=>i.IngredientId==line.IngredientId).Quantity-1))));
                    var quantity=new IntegerField {name="qty-"+line.IngredientId};quantity.AddToClassList("quantity");row.Add(quantity);quantities.Add(line.IngredientId,quantity);owned.Change(quantity,(ChangeEvent<int> evt)=>Send(new GameAction(GameActionKind.SetCartQuantity,line.IngredientId,value:evt.newValue)));
                    AddButton(row,"plus-"+line.IngredientId,"+",()=>Send(new GameAction(GameActionKind.SetCartQuantity,line.IngredientId,value:current.Cart.First(i=>i.IngredientId==line.IngredientId).Quantity+1)));
                }
                AddButton(actions,"forecast-cart","Закупить по прогнозу",()=>Send(new GameAction(GameActionKind.ForecastCart)));
                AddButton(actions,"buy-cart","Оплатить и к расстановке",ConfirmCartAndPrepare);
                AddButton(actions,"to-menu","Меню",()=>Send(new GameAction(GameActionKind.Navigate,page:GamePage.Menu)));
                AddButton(actions,"to-kitchen","Кухня",()=>Send(new GameAction(GameActionKind.Navigate,page:GamePage.Kitchen)));
            }
            else if(state.Page==GamePage.Kitchen)
            {
                Text(inspector,"Рабочая станция","card-title");
                var choice=new DropdownField(state.Shift.Stations.Select(s=>StationDisplayName(state,s)).ToList(),0){name="station-choice"};inspector.Add(choice);
                owned.Change(choice,(ChangeEvent<string> evt)=>{var stations=current.Shift.Stations.ToArray();int index=Array.FindIndex(stations,s=>StationDisplayName(current,s)==evt.newValue);if(index>=0)Send(new GameAction(GameActionKind.SelectStation,stations[index].Id));});
                stationInfo=Text(inspector,"","card-detail");
                AddButton(inspector,"rotate-station","Повернуть 90° · R",()=>Send(new GameAction(GameActionKind.RotateStation,value:1)));
                if(state.Equipment!=null){AddButton(inspector,"equipment-open","Установить оборудование",OpenEquipment);AddButton(inspector,"store-selected-equipment","На склад",StoreSelectedEquipment);}
                AddButton(inspector,"reset-layout","Сбросить план",()=>Send(new GameAction(GameActionKind.ResetLayout)));
                Text(inspector,"Зелёный/красный — варианты опорной клетки. Контур — корпус. Синий квадрат и стрелка — подход; не занимать.","card-detail");
                serviceStatus=Text(inspector,"","card-detail");
                foreach(var chef in state.Crew)
                {var button=AddButton(crewBar,"chef-"+chef.Id,chef.Name+"\n"+chef.Skills,()=>Send(new GameAction(GameActionKind.ToggleChef,chef.Id)));button.AddToClassList("crew-card");crewButtons.Add(chef.Id,button);}
                AddButton(actions,"prep-menu","Меню",()=>Send(new GameAction(GameActionKind.Navigate,page:GamePage.Menu)));
                AddButton(actions,"prep-shopping","Закупка",()=>Send(new GameAction(GameActionKind.Navigate,page:GamePage.Shopping)));
                AddButton(actions,"start-shift",state.Campaign?.IsEditingNextPlan==true?"К улучшениям":"Начать смену",()=>Send(state.Campaign?.IsEditingNextPlan==true?new GameAction(GameActionKind.Navigate,page:GamePage.Upgrades):new GameAction(GameActionKind.Start)));
                screen.Q<Label>("world-hint").text="ЛКМ — выбор/перенос; стрелки — шаг 0,5 м; R/Shift+R — поворот. ПКМ — камера; колесо — масштаб.";
            }
            else if(state.Page==GamePage.Service)
            {
                var orderHeading=new VisualElement();orderHeading.AddToClassList("order-heading");inspector.Add(orderHeading);Text(orderHeading,"Заказы","card-title");var orderCount=Text(orderHeading,"","order-count");orderCount.name="order-count";var queue=new VisualElement {name="order-list"};inspector.Add(queue);
                stationInfo=Text(inspector,"","card-detail");operationProgress=new ProgressBar{name="station-progress",title="",lowValue=0,highValue=100,pickingMode=PickingMode.Ignore};inspector.Add(operationProgress);
                foreach(var id in state.DraftCrew){var button=AddButton(crewBar,"select-"+id,"",()=>Send(new GameAction(GameActionKind.SelectChef,id)));button.AddToClassList("crew-card");crewButtons.Add(id,button);}
                foreach(var id in state.DraftMenu)AddButton(actions,"close-recipe-"+id,"",()=>Send(new GameAction(GameActionKind.SetRecipeClosed,id,flag:!current.Shift.ClosedRecipes.Contains(id))));
                AddButton(actions,"pause-shift","Пауза · Пробел",()=>Send(new GameAction(GameActionKind.TogglePause)));
                screen.Q<Label>("world-hint").text="Space — активная пауза; срочно — приоритет заказа; 1/2 — выбор повара. ПКМ/колесо — камера. Расстановка в смене недоступна.";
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
                var finances=new VisualElement();finances.AddToClassList("report-column");content.Add(finances);Text(finances,state.Shift.GoalReached?"Смена пройдена":"Попробуем другой план","page-title");
                Text(finances,$"Выдано {state.Shift.Delivered} / цель {state.Shift.Goal} · потеряно {state.Shift.Lost}\nУпущенный спрос: {state.Shift.Missed}\nЗвёзды: {new string('★',state.Shift.Stars)}\n\nВыручка: +{state.Shift.Revenue}\nЗакупка: −{state.Shift.PurchaseCost}\nЗарплата и накладные: −{state.Shift.FixedCosts}\nШтрафы: −{state.Shift.Fines}\nОстаток: {state.Shift.Money}\nСтоимость расхода продуктов: {state.Report?.ConsumedIngredientCost??0} (уже в закупке)","card-detail");
                var delays=new VisualElement();delays.AddToClassList("report-column");content.Add(delays);Text(delays,"Что задерживало заказы","card-title");
                if(state.Report!=null)Text(delays,$"Ожидание станций: {state.Report.OrderDelays.Sum(d=>d.WaitingStationTicks)/10f:0.0} заказо-с\nОжидание поваров: {state.Report.OrderDelays.Sum(d=>d.WaitingChefTicks)/10f:0.0} заказо-с\nПеренос: {state.Report.OrderDelays.Sum(d=>d.TransportTicks)/10f:0.0} заказо-с\nРабота: {state.Report.OrderDelays.Sum(d=>d.WorkingTicks)/10f:0.0} заказо-с\nПричины не пересекаются внутри одного заказа.","card-detail");
                if(state.PreviousAttempt!=null)Text(delays,$"Прошлая попытка: {state.PreviousAttempt.Delivered} выдано, остаток {state.PreviousAttempt.Money}. Повтор заменяет результат; выручка не суммируется.","card-detail");
                Text(delays,"Сейчас доступен первый вечер. Измените план и попробуйте обслужить больше гостей.","card-detail");
                AddButton(actions,"retry-shift","Изменить план и повторить",RetryShift);AddButton(actions,"results-home","Главное меню",()=>Send(new GameAction(GameActionKind.Navigate,page:GamePage.MainMenu)));
            }
            ApplyReferencePresentation(state);
        }
        private void Render(GameSnapshot state)
        {
            if(disposed)return;if(!dragging)placementPreview=null;current=state;if(state.Page!=GamePage.Kitchen)EquipmentToPlaceId=null;if(renderedPage!=state.Page||state.Page==GamePage.Results&&state.Campaign!=null&&builtCampaignResult!=(state.Campaign.CurrentResult!=null))Build(state);if(renderedPage!=state.Page)return;
            hud.text=state.Page==GamePage.Service?$"{Math.Max(0,2400-state.Shift.Tick)/10f:0} с · {state.Shift.Money} ◉ · ✓{state.Shift.Delivered}/{state.Shift.Goal} · ×{state.Shift.Lost}":state.Shift.Money+" ◉";
            feedback.text=state.Error??(state.Page==GamePage.Shopping?"К оплате: "+state.CartCost+(state.CartPaid?" · закупка оплачена. Изменение корзины отменит эту оплату.":" · оставьте продукты на все три блюда."):state.Page==GamePage.Menu?"Выбрано "+state.DraftMenu.Count+" из 3 · ожидается "+state.Shift.PotentialDemand+" заказов.":state.Page==GamePage.Service?(state.Shift.PauseReasons==PauseReason.None?"Активная смена. Приоритет доступен и на паузе.":PauseText(state.Shift.PauseReasons)):"Изменяйте план между сменами. Каждый свободный проход сокращает путь повара.");
            if(state.Error==null&&state.Page==GamePage.Menu&&state.DraftMenu.Count==3)feedback.text+=$" Горячие операции: {state.ForecastStoveTicks/10f:0.#} с базовой работы по прогнозу.";
            if(state.Error==null&&state.Page==GamePage.Service&&state.Shift.Tick>=2100)feedback.text="Закрытие через "+Math.Max(0,2400-state.Shift.Tick)/10f+" с: новых заявок больше нет, заканчиваем принятые. "+(state.Shift.PauseReasons==PauseReason.None?"":PauseText(state.Shift.PauseReasons));
            foreach(var pair in recipeCards){pair.Value.EnableInClassList("selected",state.DraftMenu.Contains(pair.Key));pair.Value.Q<Button>().text=state.DraftMenu.Contains(pair.Key)?"✓ Выбрано":"Выбрать";var option=state.Recipes.First(r=>r.Id==pair.Key);pair.Value.Q<Label>("card-detail").text=(option.Operations.Count>0?$"Продукты: {option.Cost} ◉\n":$"Цена {option.Price} · продукты {option.Cost}\n{option.Steps}\n")+(option.Unlocked?(option.ForecastCount<0?"Выберите три блюда для прогноза":"Ожидается заказов: "+option.ForecastCount):"Откроется в кампании");}
            var forecastButton=screen.Q<Button>("forecast-cart");if(forecastButton!=null)forecastButton.SetEnabled(state.DraftMenu.Count==3);
            var next=screen.Q<Button>("next-menu");if(next!=null)next.SetEnabled(state.DraftMenu.Count==3);
            foreach(var line in state.Cart){if(quantities.TryGetValue(line.IngredientId,out var field))field.SetValueWithoutNotify(line.Quantity);var label=screen.Q<Label>("stock-"+line.IngredientId);if(label!=null)label.text=line.Name+" · цена "+line.Price+"\nНа складе: "+line.Available;}
            var buy=screen.Q<Button>("buy-cart");if(buy!=null){buy.SetEnabled(state.CartPaid||state.CartCost<=state.Shift.Money);buy.text=state.CartPaid?"К расстановке":"Оплатить и к расстановке";if(state.Campaign?.IsEditingNextPlan==true)buy.style.display=DisplayStyle.None;}
            if(state.Page==GamePage.Kitchen)
            {
                UpdateStationPicker(state);
                foreach(var pair in crewButtons)pair.Value.EnableInClassList("selected",state.DraftCrew.Contains(pair.Key));
                var selected=state.Shift.Stations.FirstOrDefault(s=>s.Id==state.SelectedStationId);if(selected!=null){stationInfo.text=StationDisplayName(state,selected)+$"\n{selected.Width}×{selected.Height} клеток · {selected.Rotation*90}°\n"+(selected.IsFixed?"Выдача встроена в стену. Не переносится.":"Подход — синяя клетка перед станцией.");screen.Q<Button>("rotate-station").SetEnabled(!selected.IsFixed);}
                serviceStatus.text=state.Equipment!=null?"До смены: "+string.Join("\n",state.Issues.Take(4).GroupBy(i=>i.Failure).Select(group=>{
                    var texts=group.Select(i=>IssueText(i,state)).Distinct().ToArray();int colon=texts[0].IndexOf(':');
                    return "! "+(colon<0?texts[0]:texts[0].Substring(0,colon+1)+" "+string.Join(", ",texts.Select(t=>t.Substring(t.IndexOf(':')+1).Trim()).Distinct()));
                })):state.DraftCrew.Count+" из 2 поваров\n"+string.Join("\n",state.Issues.Take(4).Select(i=>(i.BlocksStart?"! ":"△ ")+IssueText(i,state)));screen.Q<Button>("start-shift").SetEnabled(state.Campaign?.IsEditingNextPlan==true||state.CanStart);
            }
            if(state.Page==GamePage.Service)
            {
                RenderOrders(state);
                foreach(var pair in crewButtons){var chef=state.Shift.Chefs.FirstOrDefault(c=>c.Id==pair.Key);var option=state.Crew.FirstOrDefault(c=>c.Id==pair.Key);pair.Value.text=(option?.Name??"Повар")+" · "+(chef?.TaskId>0?"Работает":IdleText(chef?.IdleReason??IdleReason.NoAcceptedOrder))+"\n"+option?.Skills;pair.Value.EnableInClassList("selected",state.SelectedChefId==pair.Key);}
                foreach(var id in state.DraftMenu){var recipe=state.Recipes.FirstOrDefault(r=>r.Id==id);screen.Q<Button>("close-recipe-"+id).text=(recipe?.Name??id)+(state.Shift.ClosedRecipes.Contains(id)?"\nВ стоп-листе":"\nПринимаем заказы");}
                screen.Q<Button>("pause-shift").text=state.Shift.PauseReasons==PauseReason.None?"Пауза · Пробел":"Продолжить · Пробел";
                var selected=state.Shift.Stations.FirstOrDefault(s=>s.Id==state.SelectedStationId);if(selected!=null){var task=state.Shift.Tasks.FirstOrDefault(t=>t.StationId==selected.Id);stationInfo.text="<b>"+StationDisplayName(state,selected)+"</b>\n"+(task==null?"Свободна":task.Phase==TaskPhase.Working?"Работает "+(state.Crew.FirstOrDefault(c=>c.Id==task.ChefId)?.Name??"повар"):"Повар идёт к станции")+" · ждут этап: "+QueueFor(state,selected.Kind);operationProgress.value=task?.Phase==TaskPhase.Working?100f*(state.Shift.Tick-task.StartTick)/Math.Max(1,task.EndTick-task.StartTick):0;var icon=screen.Q<Image>("station-callout-icon");if(icon!=null)icon.sprite=artwork.GetSprite("icon."+(selected.Kind==StationKind.Fridge?"box":selected.Kind==StationKind.Prep?"knife":selected.Kind==StationKind.Stove?"pot":selected.Kind==StationKind.Assembly?"plate":"bell"));operationProgress.style.display=task?.Phase==TaskPhase.Working?DisplayStyle.Flex:DisplayStyle.None;var callout=screen.Q("station-callout");if(callout!=null)callout.style.display=task?.Phase==TaskPhase.Working?DisplayStyle.Flex:DisplayStyle.None;}
            }
            if(state.Campaign!=null)RenderCampaign(state);UpdateReferencePresentation(state);UpdateFidelityPresentation(state);
        }
        private static int QueueFor(GameSnapshot state,StationKind kind)=>state.Shift.Orders.Count(o=>o.Status==OrderStatus.Active&&!state.Shift.Tasks.Any(t=>t.OrderId==o.Id)&&ExpectedStation(state,o)==kind);
        private static StationKind ExpectedStation(GameSnapshot state,OrderSnapshot order)
        {if(order.Stage<0)return StationKind.Fridge;var recipe=state.Recipes.FirstOrDefault(r=>r.Id==order.RecipeId);return recipe!=null&&order.Stage<recipe.Stations.Count?recipe.Stations[order.Stage]:StationKind.Hatch;}
        private void RenderOrders(GameSnapshot state)
        {
            var active=state.Shift.Orders.Where(o=>o.Status==OrderStatus.Active).OrderBy(o=>o.DeadlineTick).ThenBy(o=>o.Id).ToArray();var list=screen.Q("order-list");
            var orderCount=screen.Q<Label>("order-count");if(orderCount!=null)orderCount.text=active.Length+" в работе";
            bool dense=active.Length>3;list.EnableInClassList("dense-orders",dense);inspector.style.width=dense?560:280;
            foreach(var id in orderRows.Keys.Where(id=>!active.Any(o=>o.Id==id)).ToArray()){orderBindings[id].Dispose();orderBindings.Remove(id);orderRows[id].RemoveFromHierarchy();orderRows.Remove(id);}
            foreach(var order in active)
            {
                if(!orderRows.TryGetValue(order.Id,out var row))
                {
                    row=Controls.OrderTicket.Create(order.Id,artwork.GetSprite("dish."+order.RecipeId));
                    var rowOwned=new Bindings();bindings.Own(rowOwned.Dispose);var button=row.Q<Button>();IconBackground(button,"icon.star",14,7);rowOwned.Click(button,()=>Send(new GameAction(GameActionKind.TogglePriority,order.Id.ToString())));
                    list.Add(row);orderRows.Add(order.Id,row);orderBindings.Add(order.Id,rowOwned);
                }
                int remaining=Math.Max(0,order.DeadlineTick-state.Shift.Tick);
                row.Q<Label>("order-title").text=state.Recipes.FirstOrDefault(r=>r.Id==order.RecipeId)?.Name??order.RecipeId;
                row.Q<Label>("order-stage").text=StationName(ExpectedStation(state,order));
                row.Q<Label>("order-time").text=remaining/10f+" с";
                row.Q<Label>("order-note").text=remaining<200?"Гость скоро уйдёт":"Гость ждёт";
                bool priority=state.Shift.PriorityOrderId==order.Id;var priorityButton=row.Q<Button>();priorityButton.text=priority?"В приоритете":"Приоритет";priorityButton.EnableInClassList("selected",priority);
                row.Q<ProgressBar>().value=100f*remaining/Math.Max(1,order.DeadlineTick-order.ArrivalTick);
                row.EnableInClassList("urgent",remaining<100);row.EnableInClassList("warning",remaining>=100&&remaining<200);row.style.width=dense?Length.Percent(31.5f):Length.Percent(100);
            }
        }
        private async void PrepareAudio(bool newGame)
        {if(!Background)return;pendingNew=newGame;loadingCompleted=EnterPrepared;var result=await Loading.RunAsync(LoadingTitle("Готовим кухню"),async(ct,p)=>{await audio.PrepareAsync(ct,new AudioProgress(p));ct.ThrowIfCancellationRequested();if(newGame){if(campaignActions!=null){var changed=await campaignActions.ExecuteAsync(new GameAction(GameActionKind.NewCampaign),ct);if(!changed.Succeeded)return;}else newCampaign();}});if(!disposed&&result.Outcome==LoadOutcome.Success)EnterPrepared();}
        private async void RetryLoading(){if(disposed)return;var result=await Loading.RetryAsync();if(!disposed&&result.Outcome==LoadOutcome.Success)loadingCompleted?.Invoke();}
        private void EnterPrepared(){if(!pendingNew)session.Execute(new GameAction(GameActionKind.Navigate,page:current.ContinuePage));}
        private async void RetryShift()
        {if(!Background)return;if(campaignActions!=null){await RunCampaignActionAsync(new GameAction(GameActionKind.RetryCampaign));return;}pendingNew=true;await Loading.RunAsync(LoadingTitle("Готовим повтор смены"),(ct,p)=>{ct.ThrowIfCancellationRequested();retry();return System.Threading.Tasks.Task.CompletedTask;});}
        private void ConfirmNewGame()
        {
            var overlay=UiTemplates.Clone("WindowShell","shell-overlay");overlay.style.display=DisplayStyle.Flex;overlay.Q<Label>("shell-title").text="Начать новую кампанию?";overlay.Q<Label>("shell-caption").text="Текущий игровой прогресс будет сброшен. Настройки сохранятся.";var owned=new Bindings();
            var cancel=new Button {text="Отмена",name="new-game-cancel"};overlay.Q("shell-content").Add(cancel);owned.Click(cancel,()=>Navigation.CloseTopWindow());var confirm=new Button {text="Начать заново",name="new-game-confirm"};overlay.Q("shell-content").Add(confirm);owned.Click(confirm,()=>{Navigation.CloseTopWindow();PrepareAudio(true);});
            ApplyReferenceTypography(overlay);ApplyPaperSurfaces(overlay,owned);ReferenceButtons(overlay,owned);
            if(!Navigation.PushWindow("confirm-new-game",()=>new ToolkitUiView("confirm-new-game",overlay,host.Windows,owned.Dispose)))owned.Dispose();
        }
        private void OpenSettings()
        {
            if(!Background)return;session.Execute(new GameAction(GameActionKind.OpenSettings));var overlay=UiTemplates.Clone("GameSettings","game-settings");var owned=new Bindings();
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
        private void RefreshBackdrop(){if(!disposed)host.SetBackdropBlur(Navigation.IsWorldInputBlocked);}
        private void LoadingChanged(){if(!disposed){Navigation.RefreshInputState();RefreshBackdrop();ApplyReferenceTypography(root);loadingView.RestoreFocus();if(!Loading.IsVisible)Render(session.Snapshot);}}
        private void KeyDown(KeyDownEvent evt){if(!disposed&&evt.keyCode==KeyCode.Escape&&(Loading.HandleEscape()||Navigation.HandleEscape()))evt.StopImmediatePropagation();}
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
        private static string InputElement(VisualElement element)=>element==null?"null":element.GetType().Name+"/"+element.name+"#"+element.GetHashCode();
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
            PlayButtonClick(evt.target as VisualElement);
            // Preserve UI ownership even when the submitted action replaces the page
            // and transfers focus to the kitchen during this same input update.
            for(var element=evt.target as VisualElement;element!=null;element=element.parent)
                if(element.ClassListContains("input-blocker")){keyboardFrame=Time.frameCount;return;}
        }
        private void PointerDown(PointerDownEvent evt){Record(evt.target as VisualElement);if(evt.button==0)PlayButtonClick(evt.target as VisualElement);}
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
            var callout=screen.Q("station-callout");if(callout==null||current==null||!positions.TryGetValue(current.SelectedStationId,out var position))return;
            var point=RuntimePanelUtils.ScreenToPanel(root.panel,new Vector2(position.x,Screen.height-position.y));var local=worldArea.WorldToLocal(point);
            float w=callout.resolvedStyle.width,h=callout.resolvedStyle.height;
            callout.style.left=Mathf.Clamp(local.x+12,8,Mathf.Max(8,worldArea.layout.width-w-8));
            callout.style.top=Mathf.Clamp(local.y-36,8,Mathf.Max(8,worldArea.layout.height-h-8));
        }
        public void Dispose(){if(disposed)return;disposed=true;session.Changed-=Render;ConfigurePanelInput(false);ConfigureInputDiagnostics(false);root.UnregisterCallback<NavigationMoveEvent>(WorldNavigationMove,TrickleDown.TrickleDown);root.UnregisterCallback<NavigationSubmitEvent>(NavigationSubmit,TrickleDown.TrickleDown);root.UnregisterCallback<KeyDownEvent>(KeyDown);root.UnregisterCallback<PointerDownEvent>(PointerDown,TrickleDown.TrickleDown);root.UnregisterCallback<WheelEvent>(Wheel,TrickleDown.TrickleDown);Loading.Changed-=LoadingChanged;Navigation.Changed-=RefreshBackdrop;Loading.Dispose();Navigation.Dispose();host.Dispose();if(ownsArtwork)artwork.Dispose();}
        private VisualElement Card(string title,string detail){var card=UiTemplates.Clone("GameCard","card-root");card.Q<Label>("card-title").text=title;card.Q<Label>("card-detail").text=detail;return card;}
        private Button AddButton(VisualElement parent,string name,string text,Action action,bool enabled=true){var button=new Button {name=name,text=text};parent.Add(button);button.SetEnabled(enabled);bindings.Click(button,action);return button;}
        private static Label Text(VisualElement parent,string text,string style){var label=new Label(text);label.AddToClassList(style);parent.Add(label);return label;}
        private static string Title(GamePage page)=>page==GamePage.Campaign?"Неделя на кухне":page==GamePage.Upgrades?"Улучшения кухни":page==GamePage.Recovery?"Восстановление прогресса":page==GamePage.MainMenu?"Шеф смены":page==GamePage.Menu?"Меню на вечер":page==GamePage.Shopping?"Закупка продуктов":page==GamePage.Kitchen?"Расстановка кухни":page==GamePage.Service?"Вечерняя смена":"Итоги смены";
        private static string StationName(StationKind kind)=>kind==StationKind.Fridge?"Холодильник":kind==StationKind.Prep?"Разделка":kind==StationKind.Stove?"Плита":kind==StationKind.Assembly?"Сборка":"Выдача";
        private static string IdleText(IdleReason reason)
        {switch(reason){case IdleReason.WaitingForProduct:return "Нужен продукт";case IdleReason.StationBusy:return "Станция занята";case IdleReason.Unreachable:return "Нет пути";case IdleReason.NoCompatibleSkill:return "Нет нужного навыка";default:return "Нет задач";}}
        private static string PauseText(PauseReason reason)
        {if((reason&PauseReason.Tutorial)!=0)return "Подсказка остановила смену. Закройте её, чтобы продолжить.";if((reason&PauseReason.Settings)!=0)return "Открыты настройки. Закройте их, чтобы продолжить.";if((reason&PauseReason.Focus)!=0)return "Пауза после ухода из вкладки. Нажмите «Продолжить».";return "Ручная пауза. Приоритеты доступны; нажмите «Продолжить».";}
        private static string IssueText(PreparationIssue issue,GameSnapshot state)
        {
            var id=(issue.EntityId??"").Split(':')[0];var station=state.Shift.Stations.FirstOrDefault(s=>s.Id==id);var recipe=state.Recipes.FirstOrDefault(r=>r.Id==id);string name=station!=null?StationDisplayName(state,station):recipe?.Name??"Станция";
            switch(issue.Failure){case FailureCode.InvalidCrew:return "Выберите двух поваров";case FailureCode.InvalidMenu:return "Выберите три блюда";case FailureCode.InsufficientStock:return "Нужны продукты на одну порцию каждого блюда";case FailureCode.MissingSkill:return "Не хватает навыка: "+name;case FailureCode.Unreachable:return "Нет доступного пути: "+name;case FailureCode.InvalidPlacement:return "Проверьте корпус и подход: "+name;default:return "Проверьте выбранный план";}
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
