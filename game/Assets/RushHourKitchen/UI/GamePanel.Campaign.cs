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
        private string LoadingTitle(string title)=>current?.Campaign?.IsVolatile==true?localization.Text("text.57518e7baa6a", title):title;
        private bool PersistentAction(GameActionKind kind)=>kind==GameActionKind.BuyEquipment||kind==GameActionKind.DeployEquipment||kind==GameActionKind.StoreEquipment||kind==GameActionKind.BuyCart||kind==GameActionKind.ToggleRecipe||kind==GameActionKind.ToggleChef||kind==GameActionKind.SetCartQuantity||kind==GameActionKind.ForecastCart||kind==GameActionKind.Start||kind==GameActionKind.PlaceStation||kind==GameActionKind.RotateStation||kind==GameActionKind.ResetLayout||kind==GameActionKind.ConfirmAdvance||kind==GameActionKind.InitializeCampaign||kind==GameActionKind.NewCampaign||kind==GameActionKind.RetryCampaign||kind==GameActionKind.ReplayCampaignShift||kind==GameActionKind.ReturnToCampaign||kind==GameActionKind.RestoreBackup||kind==GameActionKind.AcceptNoSave||kind==GameActionKind.DismissTutorial||kind==GameActionKind.SkipTutorial||kind==GameActionKind.RetrySave;
        private VisualElement CampaignContent()
        {var template=CloneUi("CampaignContent","campaign-content");content.Add(template);return template;}
        private void BuildCampaignPage(GameSnapshot state)
        {
            var view=state.Campaign;if(view==null)return;var panel=CampaignContent();var summary=panel.Q<Label>("campaign-summary");var cards=panel.Q("campaign-cards");
            if(state.Page==GamePage.Upgrades)
            {
                summary.text=localization.Text("text.8ff9d54d2d9d");
                var flags=new[]{UpgradeFlags.None,UpgradeFlags.SharpKnife,UpgradeFlags.PowerfulBurner,UpgradeFlags.Assembly,UpgradeFlags.Training};
                foreach(var flag in flags)
                {
                    var card=Card(UpgradeName(flag),UpgradeDescription(flag));card.AddToClassList("upgrade-card");cards.Add(card);
                    var radio=new RadioButton {name="upgrade-"+(int)flag,label=flag==UpgradeFlags.None?localization.Text("text.9bb577c878e9"):localization.Text("text.8281992fadab", UpgradeCost(flag))};card.Q("card-content").Add(radio);
                    radio.SetEnabled(flag==UpgradeFlags.None||(view.OwnedUpgrades&flag)==0);bindings.Change(radio,(ChangeEvent<bool> evt)=>{if(evt.newValue)Send(new GameAction(GameActionKind.SelectUpgrade,value:(int)flag));});
                }
                AddButton(actions,"edit-next-plan",localization.Text("text.b29165de787d"),()=>Send(new GameAction(GameActionKind.Navigate,page:GamePage.Kitchen)));
                AddButton(actions,"replay-completed",localization.Text("text.cebe5b8d9390"),RetryShift,view.CanReplayCompleted);
                AddButton(actions,"confirm-advance",localization.Text("text.0642753d8b27"),()=>Send(new GameAction(GameActionKind.ConfirmAdvance)),view.CanAdvance);
            }
            else if(state.Page==GamePage.Campaign)
            {
                summary.text=view.IsComplete?localization.Text("text.853941b68979"):localization.Text("text.a18f6672c98c");
                foreach(var definition in view.Shifts)
                {int number=definition.Number;var result=view.Results.FirstOrDefault(x=>x.ShiftNumber==number)??(view.CurrentResult?.ShiftNumber==number?view.CurrentResult:null);cards.Add(Card(localization.Text("text.b21f4b69b58e", number),result!=null?localization.Text("text.8391da809dd9", new string('★',result.Stars), localization.Text("text.412722909a60", result.Delivered, result.Money)):number==view.ShiftNumber?localization.Text("text.43bb8c36f208"):localization.Text("text.8edfbfbacdcf")));}
            }
            else
            {
                summary.text=view.SaveMessage??localization.Text("text.2265ba9d4662");
                cards.Add(Card(localization.Text("text.ffcd776d97ea"),localization.Text("text.e8a25ca57953")));
                if(view.HasValidBackup)AddButton(actions,"restore-backup",localization.Text("text.f029f720f887"),()=>Send(new GameAction(GameActionKind.RestoreBackup)));
                AddButton(actions,"reload-save",localization.Text("text.eb9946b15efd"),()=>Send(new GameAction(GameActionKind.InitializeCampaign)));
                AddButton(actions,"recovery-new",localization.Text("text.8db64e1b1cb1"),ConfirmNewGame);
                AddButton(actions,"recovery-volatile",localization.Text("text.484ebffbcb1e"),ShowVolatileConsent);
            }
        }
        private void BuildCampaignResults(GameSnapshot state)
        {
            var result=state.Campaign.CurrentResult;
            if(result==null)
            {Text(content,localization.Text("text.5015ae1e745d"),"page-title");return;}
            var finances=new VisualElement();finances.AddToClassList("report-column");content.Add(finances);
            Text(finances,state.Campaign.IsComplete?localization.Text("text.00656dab4550"):result.GoalReached?localization.Text("text.22ff31063012"):localization.Text("text.97f4a055a3c8"),"page-title");
            Text(finances,localization.Text("text.0a02756f3eef", result.Delivered, state.Campaign.Goal, result.Lost, result.Missed, new string('★',result.Stars), result.Revenue, result.PurchaseCost, result.FixedCosts, result.Fines, result.Money, result.ConsumedIngredientCost),"card-detail");
            var delays=new VisualElement();delays.AddToClassList("report-column");content.Add(delays);Text(delays,localization.Text("text.8fe6704575ee"),"card-title");
            Text(delays,localization.Text("text.59bc66f1856c", result.WaitingStationTicks/10f, result.WaitingChefTicks/10f, result.TransportTicks/10f, result.WorkingTicks/10f),"card-detail");
            if(state.Campaign.PreviousAttempt!=null)Text(delays,localization.Text("text.77c76462c64b", state.Campaign.PreviousAttempt.Delivered, state.Campaign.PreviousAttempt.Money),"card-detail");
            Text(delays,result.GoalReached?localization.Text("text.b1a673b16c02"):localization.Text("text.41ab56601581"),"card-detail");
            AddButton(actions,"retry-shift",localization.Text("text.00d0f8b49686"),RetryShift);
            if(state.Campaign.IsReplay){var back=AddButton(actions,"return-campaign","Вернуться в кампанию",()=>Send(new GameAction(GameActionKind.ReturnToCampaign)));back.AddToClassList("primary");}
            if(result.GoalReached&&!state.Campaign.IsComplete&&!state.Campaign.IsReplay)AddButton(actions,"open-upgrades",localization.Text("text.57819a0d704d"),()=>Send(new GameAction(GameActionKind.Navigate,page:GamePage.Upgrades)),state.Campaign.Wallet==null||state.Campaign.Wallet>=0);
        }
        private void RenderCampaign(GameSnapshot state)
        {
            var campaign=state.Campaign;var condition=screen.Q<Label>("shift-condition");if(condition!=null)condition.text=DemandAnnouncement(state);screen.Q<Button>("continue-game")?.SetEnabled(state.HasCampaign);var progressButton=screen.Q<Button>("campaign-progress");if(progressButton!=null)progressButton.style.display=state.HasCampaign?DisplayStyle.Flex:DisplayStyle.None;var badge=screen.Q<Label>("save-status");
            screen.Q<Button>("open-upgrades")?.SetEnabled(campaign.Wallet==null||campaign.Wallet>=0);
            foreach(var button in screen.Query<Button>().ToList().Where(b=>b.name?.StartsWith("campaign-replay-",StringComparison.Ordinal)==true))button.SetEnabled(campaign.CanSelectReplay);
            if(badge!=null)badge.text=campaign.IsVolatile?localization.Text("text.d11f55d19b11"):campaign.SaveStatus==CampaignSaveStatus.WriteBlocked?localization.Text("text.a08cbcbf0e76"):campaign.SaveStatus==CampaignSaveStatus.Busy?localization.Text("text.9c27c381dd8b"):"";
            if(campaign.IsVolatile)feedback.text=localization.Text("text.015c0316e05e", feedback.text);
            if(campaign.SaveStatus==CampaignSaveStatus.WriteBlocked)feedback.text=campaign.SaveMessage;
            if(campaign.CurrentResult!=null&&(state.Page==GamePage.Results||state.Page==GamePage.Upgrades||state.Page==GamePage.Campaign||state.Page==GamePage.MainMenu))hud.text=(campaign.Wallet??campaign.CurrentResult.Money)+" ◉";
            if(state.Page==GamePage.Upgrades)
            {
                foreach(var flag in new[]{UpgradeFlags.None,UpgradeFlags.SharpKnife,UpgradeFlags.PowerfulBurner,UpgradeFlags.Assembly,UpgradeFlags.Training})
                {
                    var radio=screen.Q<RadioButton>("upgrade-"+(int)flag);radio?.SetValueWithoutNotify(campaign.SelectedUpgrade==flag);
                    var card=radio?.parent;while(card!=null&&!card.ClassListContains("upgrade-card"))card=card.parent;
                    if(card!=null){card.EnableInClassList("chosen",campaign.SelectedUpgrade==flag);card.EnableInClassList("bought",flag!=UpgradeFlags.None&&(campaign.OwnedUpgrades&flag)!=0);card.Q("html-paper-face")?.MarkDirtyRepaint();}
                }
                var detail=screen.Q<Label>("campaign-detail");var quote=campaign.UpgradeQuote;
                if(detail!=null)detail.text=quote==null?localization.Text("text.0f932b64a3f0"):localization.Text("text.8391da809dd9", localization.Text("text.ce4fdfcc8fb9", quote.RemainingMoney, quote.MinimumCost, quote.ForecastCost), (!quote.Allowed?localization.Text("text.4723ee096921"):quote.WarnForecast?localization.Text("text.33c944637b4b"):localization.Text("text.f7672879bdef")));
                screen.Q<Button>("confirm-advance")?.SetEnabled(campaign.CanAdvance);
            }
            if(campaign.IsEditingNextPlan)feedback.text=localization.Text("text.2c7315b1ca3b");
            var recovery=screen.Q<Button>("save-problem");
            if(recovery==null){recovery=AddButton(actions,"save-problem",localization.Text("text.bb120f6fa2c2"),ShowVolatileConsent);}
            recovery.style.display=campaign.SaveStatus==CampaignSaveStatus.WriteBlocked?DisplayStyle.Flex:DisplayStyle.None;
            var retrySave=screen.Q<Button>("retry-save");if(retrySave==null)retrySave=AddButton(actions,"retry-save",localization.Text("text.3c320d7fe3f0"),()=>Send(new GameAction(GameActionKind.RetrySave)));retrySave.style.display=campaign.SaveStatus==CampaignSaveStatus.WriteBlocked?DisplayStyle.Flex:DisplayStyle.None;
            if(!Loading.IsVisible&&campaign.SaveStatus==CampaignSaveStatus.Busy&&!waitingForSave){waitingForSave=true;_ = ShowPendingSaveAsync();}
            if(!Loading.IsVisible&&!Navigation.IsWorldInputBlocked&&campaign.SaveStatus==CampaignSaveStatus.WriteBlocked&&!consentShown)ShowVolatileConsent();
            if(!Loading.IsVisible&&!Navigation.IsWorldInputBlocked&&campaign.TutorialVisible&&!(campaign.ShiftNumber==2&&campaign.Tutorial==TutorialStep.ChooseCrew)&&tutorialShown!=(int)campaign.Tutorial)ShowTutorial(campaign.Tutorial);
        }
        private async Task ShowPendingSaveAsync()
        {
            try{await Loading.RunAsync(LoadingTitle(localization.Text("text.de3bd43d68b8")),async(ct,p)=>{await campaignActions.WaitForPendingAsync(ct);});}
            finally{waitingForSave=false;if(!disposed)Render(session.Snapshot);}
        }
        private void ShowVolatileConsent()
        {
            if(disposed||Loading.IsVisible||Navigation.IsWorldInputBlocked)return;consentShown=true;
            var overlay=CloneUi("WindowShell","shell-overlay");overlay.style.display=DisplayStyle.Flex;overlay.Q<Label>("shell-title").text=localization.Text("text.fd328402539c");overlay.Q<Label>("shell-caption").text=localization.Text("text.b5438138d294");
            var owned=new Bindings();var cancel=new Button {name="volatile-cancel",text=localization.Text("text.8fbe9b75cbdf")};overlay.Q("shell-content").Add(cancel);owned.Click(cancel,()=>Navigation.CloseTopWindow());var accept=new Button {name="volatile-confirm",text=localization.Text("text.339678c45706")};overlay.Q("shell-content").Add(accept);owned.Click(accept,()=>{Navigation.CloseTopWindow();_ = RunCampaignActionAsync(new GameAction(GameActionKind.AcceptNoSave));});
            ApplyReferenceTypography(overlay);ApplyPaperSurfaces(overlay,owned);ReferenceButtons(overlay,owned);
            if(!Navigation.PushWindow("volatile-consent",()=>new ToolkitUiView("volatile-consent",overlay,host.Windows,owned.Dispose)))owned.Dispose();
        }
        private void ShowTutorial(TutorialStep step)
        {
            tutorialShown=(int)step;var overlay=CloneUi("WindowShell","shell-overlay");overlay.style.display=DisplayStyle.Flex;
            overlay.Q("shell-card").RemoveFromHierarchy();
            var mentor=CreateMentorCard("preparation-mentor",out var speech);mentor.style.width=440;mentor.style.maxWidth=Length.Percent(95);mentor.style.alignSelf=Align.Center;overlay.Add(mentor);
            string[] hints={"Давай подготовим кухню. Выбери станцию и попробуй передвинуть или повернуть её. Синий квадрат показывает место повара.","В смену выходят два повара. Сначала убери одного из выбранных, затем выбери замену.","На первой смене работают Аня и Тимур. Когда закончишь расстановку оборудования, нажми «Начать смену».","Над занятой станцией виден прогресс работы. Так можно понять, где повар сейчас готовит.","Пробел останавливает время. На паузе можно спокойно распределить заказы и изменить очереди."};
            if(step==TutorialStep.PlaceStation&&current?.Equipment!=null)hints[0]="Давай подготовим кухню. Открой «Установить оборудование», выбери свободную станцию и поставь её так, чтобы синий подход был доступен повару.";
            var text=new Label(step==TutorialStep.SecondStove?"Горячих заказов сегодня больше. Вторая плита позволит двум поварам готовить параллельно. Если деньги позволяют, установи её через «Установить оборудование». Покупать её для продолжения обучения необязательно.":hints[(int)step]){name="tutorial-text"};text.style.whiteSpace=WhiteSpace.Normal;text.style.fontSize=13;speech.Add(text);
            var owned=new Bindings();bool handled=false,admitted=false;
            void Close(GameActionKind kind){handled=true;Navigation.CloseTopWindow();_ = RunCampaignActionAsync(new GameAction(kind));}
            var next=new Button {name="tutorial-close",text="Понятно"};next.style.marginTop=8;speech.Add(next);owned.Click(next,()=>Close(GameActionKind.DismissTutorial));CreateMentorSkip(overlay,"tutorial-skip",()=>Close(GameActionKind.SkipTutorial),owned);
            ApplyReferenceTypography(overlay);ReferenceButtons(mentor,owned);
            admitted=Navigation.PushWindow("tutorial",()=>new ToolkitUiView("tutorial",overlay,host.Windows,()=>{owned.Dispose();if(!disposed&&admitted&&!handled)root.schedule.Execute(()=>{if(!disposed)_ = RunCampaignActionAsync(new GameAction(GameActionKind.DismissTutorial));});}));
            if(!admitted)owned.Dispose();
        }
        private string UpgradeName(UpgradeFlags flag)=>flag==UpgradeFlags.SharpKnife?localization.Text("text.feffaaff8c42"):flag==UpgradeFlags.PowerfulBurner?localization.Text("text.0260ba4f8d76"):flag==UpgradeFlags.Assembly?localization.Text("text.8cae42cc793a"):flag==UpgradeFlags.Training?localization.Text("text.03f22e576c82"):localization.Text("text.cd59c9f2b374");
        private int UpgradeCost(UpgradeFlags flag)=>flag==UpgradeFlags.PowerfulBurner?80:flag==UpgradeFlags.Training?75:flag==UpgradeFlags.None?0:60;
        private string UpgradeDescription(UpgradeFlags flag)=>flag==UpgradeFlags.SharpKnife?localization.Text("text.d468d25b0de5"):flag==UpgradeFlags.PowerfulBurner?localization.Text("text.6b51dbbd0d50"):flag==UpgradeFlags.Assembly?localization.Text("text.a1a3329346ab"):flag==UpgradeFlags.Training?localization.Text("text.25d6e39cc3d4"):localization.Text("text.951d33c59292");
    }
}
