using System;
using System.Linq;
using System.Threading.Tasks;
using RHK.Application.Contracts;
using RHK.Core;
using RHK.Economy.Contracts;
using RHK.UI.Navigation;
using UnityEngine.UIElements;

namespace RHK.UI
{
    public sealed partial class GamePanel
    {
        private string LoadingTitle(string title)=>current?.Campaign?.IsVolatile==true?"Без сохранения · "+title:title;
        private static bool PersistentAction(GameActionKind kind)=>kind==GameActionKind.BuyEquipment||kind==GameActionKind.DeployEquipment||kind==GameActionKind.StoreEquipment||kind==GameActionKind.BuyCart||kind==GameActionKind.ToggleRecipe||kind==GameActionKind.ToggleChef||kind==GameActionKind.SetCartQuantity||kind==GameActionKind.ForecastCart||kind==GameActionKind.Start||kind==GameActionKind.PlaceStation||kind==GameActionKind.RotateStation||kind==GameActionKind.ResetLayout||kind==GameActionKind.ConfirmAdvance||kind==GameActionKind.InitializeCampaign||kind==GameActionKind.NewCampaign||kind==GameActionKind.RetryCampaign||kind==GameActionKind.RestoreBackup||kind==GameActionKind.AcceptNoSave||kind==GameActionKind.DismissTutorial||kind==GameActionKind.SkipTutorial||kind==GameActionKind.RetrySave;
        private VisualElement CampaignContent()
        {var template=UiTemplates.Clone("CampaignContent","campaign-content");content.Add(template);return template;}
        private void BuildCampaignPage(GameSnapshot state)
        {
            var view=state.Campaign;if(view==null)return;var panel=CampaignContent();var summary=panel.Q<Label>("campaign-summary");var cards=panel.Q("campaign-cards");
            if(state.Page==GamePage.Upgrades)
            {
                summary.text="Не больше одного нового улучшения между сменами. Выберите вариант или откажитесь. Оплата — только после «Готовиться к смене».";
                var flags=new[]{UpgradeFlags.None,UpgradeFlags.SharpKnife,UpgradeFlags.PowerfulBurner,UpgradeFlags.Assembly,UpgradeFlags.Training};
                foreach(var flag in flags)
                {
                    var card=Card(UpgradeName(flag),UpgradeDescription(flag));card.AddToClassList("upgrade-card");cards.Add(card);
                    var radio=new RadioButton {name="upgrade-"+(int)flag,label=flag==UpgradeFlags.None?"Без покупки":UpgradeCost(flag)+" · Выбрать"};card.Q("card-content").Add(radio);
                    radio.SetEnabled(flag==UpgradeFlags.None||(view.OwnedUpgrades&flag)==0);bindings.Change(radio,(ChangeEvent<bool> evt)=>{if(evt.newValue)Send(new GameAction(GameActionKind.SelectUpgrade,value:(int)flag));});
                }
                AddButton(actions,"edit-next-plan","Изменить план",()=>Send(new GameAction(GameActionKind.Navigate,page:GamePage.Kitchen)));
                AddButton(actions,"replay-completed","Переиграть завершённую",RetryShift,view.CanReplayCompleted);
                AddButton(actions,"confirm-advance","Готовиться к смене",()=>Send(new GameAction(GameActionKind.ConfirmAdvance)),view.CanAdvance);
            }
            else if(state.Page==GamePage.Campaign)
            {
                summary.text=view.IsComplete?"Кампания завершена. Все шесть вечеров позади!":"Шесть вечеров. Новые рецепты открываются после успешных смен 2, 3 и 4. Звёзды не блокируют продолжение.";
                for(int number=1;number<=6;number++)
                {var result=view.Results.FirstOrDefault(x=>x.ShiftNumber==number)??(view.CurrentResult?.ShiftNumber==number?view.CurrentResult:null);cards.Add(Card("Смена "+number,result!=null?new string('★',result.Stars)+$" · {result.Delivered} выдано · {result.Money} ◉":number==view.ShiftNumber?"Текущая смена":"Впереди"));}
            }
            else
            {
                summary.text=view.SaveMessage??"Выберите способ продолжения. Исходные данные не изменяются автоматически.";
                cards.Add(Card("Прогресс требует внимания","Восстановление использует только проверенную копию. Режим без сохранения может потерять прогресс при перезагрузке."));
                if(view.HasValidBackup)AddButton(actions,"restore-backup","Восстановить резервную копию",()=>Send(new GameAction(GameActionKind.RestoreBackup)));
                AddButton(actions,"reload-save","Повторить чтение",()=>Send(new GameAction(GameActionKind.InitializeCampaign)));
                AddButton(actions,"recovery-new","Новая кампания",ConfirmNewGame);
                AddButton(actions,"recovery-volatile","Играть без сохранения",ShowVolatileConsent);
            }
        }
        private void BuildCampaignResults(GameSnapshot state)
        {
            var result=state.Campaign.CurrentResult;
            if(result==null)
            {Text(content,"Сохраняем итог смены…","page-title");return;}
            var finances=new VisualElement();finances.AddToClassList("report-column");content.Add(finances);
            Text(finances,state.Campaign.IsComplete?"Кампания завершена!":result.GoalReached?"Смена пройдена":"Попробуем другой план","page-title");
            Text(finances,$"Выдано {result.Delivered} / цель {state.Campaign.Goal} · потеряно {result.Lost}\nУпущенный спрос: {result.Missed}\nЗвёзды: {new string('★',result.Stars)}\n\nВыручка: +{result.Revenue}\nЗакупка: −{result.PurchaseCost}\nЗарплата и накладные: −{result.FixedCosts}\nШтрафы: −{result.Fines}\nОстаток: {result.Money}\nСтоимость расхода продуктов: {result.ConsumedIngredientCost} (уже в закупке)","card-detail");
            var delays=new VisualElement();delays.AddToClassList("report-column");content.Add(delays);Text(delays,"Что задерживало заказы","card-title");
            Text(delays,$"Ожидание станций: {result.WaitingStationTicks/10f:0.0} заказо-с\nОжидание поваров: {result.WaitingChefTicks/10f:0.0} заказо-с\nПеренос: {result.TransportTicks/10f:0.0} заказо-с\nРабота: {result.WorkingTicks/10f:0.0} заказо-с\nПричины не пересекаются внутри одного заказа.","card-detail");
            if(state.Campaign.PreviousAttempt!=null)Text(delays,$"Прошлая попытка: {state.Campaign.PreviousAttempt.Delivered} выдано, остаток {state.Campaign.PreviousAttempt.Money} ◉.","card-detail");
            Text(delays,result.GoalReached?"До подтверждения следующей подготовки можно переиграть этот вечер: новый результат заменит прежний, выручка не суммируется.":"Повтор вернёт деньги и запасы к началу подготовки. Подтверждённое улучшение останется.","card-detail");
            AddButton(actions,"retry-shift","Изменить план и повторить",RetryShift);
            if(result.GoalReached&&!state.Campaign.IsComplete)AddButton(actions,"open-upgrades","Выбрать улучшение",()=>Send(new GameAction(GameActionKind.Navigate,page:GamePage.Upgrades)));
        }
        private void RenderCampaign(GameSnapshot state)
        {
            var campaign=state.Campaign;var condition=screen.Q<Label>("shift-condition");if(condition!=null)condition.text=campaign.Condition;screen.Q<Button>("continue-game")?.SetEnabled(state.HasCampaign);var progressButton=screen.Q<Button>("campaign-progress");if(progressButton!=null)progressButton.style.display=state.HasCampaign?DisplayStyle.Flex:DisplayStyle.None;var badge=screen.Q<Label>("save-status");
            if(badge!=null)badge.text=campaign.IsVolatile?"БЕЗ СОХРАНЕНИЯ":campaign.SaveStatus==CampaignSaveStatus.WriteBlocked?"НЕ СОХРАНЕНО":campaign.SaveStatus==CampaignSaveStatus.Busy?"Сохраняем…":"";
            if(campaign.IsVolatile)feedback.text="Без сохранения: перезагрузка страницы потеряет прогресс. "+feedback.text;
            if(campaign.SaveStatus==CampaignSaveStatus.WriteBlocked)feedback.text=campaign.SaveMessage;
            if(campaign.CurrentResult!=null&&(state.Page==GamePage.Results||state.Page==GamePage.Upgrades||state.Page==GamePage.Campaign||state.Page==GamePage.MainMenu))hud.text=campaign.CurrentResult.Money+" ◉";
            if(state.Page==GamePage.Upgrades)
            {
                foreach(var flag in new[]{UpgradeFlags.None,UpgradeFlags.SharpKnife,UpgradeFlags.PowerfulBurner,UpgradeFlags.Assembly,UpgradeFlags.Training})
                {
                    var radio=screen.Q<RadioButton>("upgrade-"+(int)flag);radio?.SetValueWithoutNotify(campaign.SelectedUpgrade==flag);
                    var card=radio?.parent;while(card!=null&&!card.ClassListContains("upgrade-card"))card=card.parent;
                    if(card!=null){card.EnableInClassList("chosen",campaign.SelectedUpgrade==flag);card.EnableInClassList("bought",flag!=UpgradeFlags.None&&(campaign.OwnedUpgrades&flag)!=0);card.Q("html-paper-face")?.MarkDirtyRepaint();}
                }
                var detail=screen.Q<Label>("campaign-detail");var quote=campaign.UpgradeQuote;
                if(detail!=null)detail.text=quote==null?"Сначала исправьте план следующего вечера: меню, команда и полный путь должны быть доступны.":$"После выбора останется {quote.RemainingMoney} ◉. Минимум на недостающие продукты: {quote.MinimumCost} ◉.\nОриентир на четыре порции каждого блюда: {quote.ForecastCost} ◉. "+(!quote.Allowed?"Подтверждение запрещено: не останется на минимальную закупку.":quote.WarnForecast?"На полный ориентир не хватает. Можно продолжить, но победа не гарантирована.":"Резерв достаточен; стоимость спишется при подтверждении.");
                screen.Q<Button>("confirm-advance")?.SetEnabled(campaign.CanAdvance);
            }
            if(campaign.IsEditingNextPlan)feedback.text="План следующего вечера: меню, команда и расстановка. Покупки и переход подтвердятся только на экране улучшений.";
            var recovery=screen.Q<Button>("save-problem");
            if(recovery==null){recovery=AddButton(actions,"save-problem","Проблема сохранения",ShowVolatileConsent);}
            recovery.style.display=campaign.SaveStatus==CampaignSaveStatus.WriteBlocked?DisplayStyle.Flex:DisplayStyle.None;
            var retrySave=screen.Q<Button>("retry-save");if(retrySave==null)retrySave=AddButton(actions,"retry-save","Повторить сохранение",()=>Send(new GameAction(GameActionKind.RetrySave)));retrySave.style.display=campaign.SaveStatus==CampaignSaveStatus.WriteBlocked?DisplayStyle.Flex:DisplayStyle.None;
            if(!Loading.IsVisible&&campaign.SaveStatus==CampaignSaveStatus.Busy&&!waitingForSave){waitingForSave=true;_ = ShowPendingSaveAsync();}
            if(!Loading.IsVisible&&!Navigation.IsWorldInputBlocked&&campaign.SaveStatus==CampaignSaveStatus.WriteBlocked&&!consentShown)ShowVolatileConsent();
            if(!Loading.IsVisible&&!Navigation.IsWorldInputBlocked&&campaign.TutorialVisible&&tutorialShown!=(int)campaign.Tutorial)ShowTutorial(campaign.Tutorial);
        }
        private async Task ShowPendingSaveAsync()
        {
            try{await Loading.RunAsync(LoadingTitle("Сохраняем прогресс"),async(ct,p)=>{await campaignActions.WaitForPendingAsync(ct);});}
            finally{waitingForSave=false;if(!disposed)Render(session.Snapshot);}
        }
        private void ShowVolatileConsent()
        {
            if(disposed||Loading.IsVisible||Navigation.IsWorldInputBlocked)return;consentShown=true;
            var overlay=UiTemplates.Clone("WindowShell","shell-overlay");overlay.style.display=DisplayStyle.Flex;overlay.Q<Label>("shell-title").text="Продолжить без сохранения?";overlay.Q<Label>("shell-caption").text="Прогресс этого сеанса может потеряться при перезагрузке. Исходное сохранение не будет автоматически перезаписано. Вы можете отменить и повторить сохранение позже.";
            var owned=new Bindings();var cancel=new Button {name="volatile-cancel",text="Отмена"};overlay.Q("shell-content").Add(cancel);owned.Click(cancel,()=>Navigation.CloseTopWindow());var accept=new Button {name="volatile-confirm",text="Согласен, без сохранения"};overlay.Q("shell-content").Add(accept);owned.Click(accept,()=>{Navigation.CloseTopWindow();_ = RunCampaignActionAsync(new GameAction(GameActionKind.AcceptNoSave));});
            ApplyReferenceTypography(overlay);ApplyPaperSurfaces(overlay,owned);ReferenceButtons(overlay,owned);
            if(!Navigation.PushWindow("volatile-consent",()=>new ToolkitUiView("volatile-consent",overlay,host.Windows,owned.Dispose)))owned.Dispose();
        }
        private void ShowTutorial(TutorialStep step)
        {
            tutorialShown=(int)step;var overlay=UiTemplates.Clone("WindowShell","shell-overlay");overlay.style.display=DisplayStyle.Flex;overlay.AddToClassList("reference-tutorial");
            var tutorialTitle=overlay.Q<Label>("shell-title");string[] titles={"Рабочая сторона станции","Команда на вечер","Проверьте подготовку","Работа станции","Активная пауза"};tutorialTitle.text=titles[(int)step];
            var tutorialCard=overlay.Q(className:"shell-card")??tutorialTitle.parent;var symbol=new Label("!");symbol.AddToClassList("tutorial-symbol");tutorialCard.Insert(tutorialCard.IndexOf(tutorialTitle),symbol);var eyebrow=new Label("СОВЕТ ШЕФА · "+((int)step+1)+" ИЗ 5");eyebrow.AddToClassList("eyebrow");tutorialCard.Insert(tutorialCard.IndexOf(tutorialTitle),eyebrow);
            string[] hints={"Поставьте или поверните стол. Синий подход должен оставаться свободным: сюда придёт повар.","Выберите двух поваров. Холодный быстрее режет и собирает. Горячий готовит на плите, а режет и собирает медленнее. Универсал умеет всё со временем ×1,2.","Проверьте продукты и проходы, затем начните смену. Подсказки можно пропустить — решения остаются за вами.","Когда у станции появится работа, выберите её. Инспектор показывает занятость, очередь и причину ожидания.","Закройте подсказку и включите паузу. Время остановится, а приоритет заказа можно изменить без окна настроек."};if(step==TutorialStep.PlaceStation&&current?.Equipment!=null){tutorialTitle.text="Первая линия кухни";hints[0]="Откройте «Установить оборудование»: покупка сразу включает размещение под курсором. ЛКМ — поставить, R — повернуть, Esc — оставить на складе. Синий подход должен оставаться свободным.";}
            overlay.Q<Label>("shell-caption").text=hints[(int)step];
            var owned=new Bindings();bool handled=false,admitted=false;
            void Close(GameActionKind kind){handled=true;Navigation.CloseTopWindow();_ = RunCampaignActionAsync(new GameAction(kind));}
            var next=new Button {name="tutorial-close",text="Понятно"};overlay.Q("shell-content").Add(next);owned.Click(next,()=>Close(GameActionKind.DismissTutorial));var skip=new Button {name="tutorial-skip",text="Пропустить обучение"};overlay.Q("shell-content").Add(skip);owned.Click(skip,()=>Close(GameActionKind.SkipTutorial));
            ApplyReferenceTypography(overlay);ApplyPaperSurfaces(overlay,owned);ReferenceButtons(overlay,owned);
            admitted=Navigation.PushWindow("tutorial",()=>new ToolkitUiView("tutorial",overlay,host.Windows,()=>{owned.Dispose();if(!disposed&&admitted&&!handled)root.schedule.Execute(()=>{if(!disposed)_ = RunCampaignActionAsync(new GameAction(GameActionKind.DismissTutorial));});}));
            if(!admitted)owned.Dispose();
        }
        private static string UpgradeName(UpgradeFlags flag)=>flag==UpgradeFlags.SharpKnife?"Острый инструмент":flag==UpgradeFlags.PowerfulBurner?"Мощная конфорка":flag==UpgradeFlags.Assembly?"Удобная сборка":flag==UpgradeFlags.Training?"Обучение команды":"Без нового улучшения";
        private static int UpgradeCost(UpgradeFlags flag)=>flag==UpgradeFlags.PowerfulBurner?80:flag==UpgradeFlags.Training?75:flag==UpgradeFlags.None?0:60;
        private static string UpgradeDescription(UpgradeFlags flag)=>flag==UpgradeFlags.SharpKnife?"Разделка быстрее на 20%":flag==UpgradeFlags.PowerfulBurner?"Плита быстрее на 20%":flag==UpgradeFlags.Assembly?"Сборка быстрее на 20%":flag==UpgradeFlags.Training?"Движение быстрее на 15%":"Сохранить больше денег на продукты";
    }
}
