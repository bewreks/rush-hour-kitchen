#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using RHK.Application;
using RHK.Application.Contracts;
using RHK.BalanceLab;
using RHK.BalanceLab.Unity;
using RHK.Bootstrap;
using RHK.Campaign.Contracts;
using RHK.Core;
using RHK.Staff.Contracts;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using VContainer;

namespace RHK.Tests.BalanceLab
{
    public sealed class LabUiTests
    {
        private Scene loaded;
        private GameAppLifetimeScope app;
        private RenderTexture target;
        private BalanceRegistry registry;
        private string oldPrimary,oldBackup,oldSelected,selectedKey,prefix;
        private readonly Dictionary<string,string> priorValues=new Dictionary<string,string>();
        private string scenarioKey,counterKey,testCampaignId;
        private int priorCounter;private bool hadCounter;
        private CampaignController Controller=>app.CurrentCampaign.Controller;
        private VisualElement Root=>app.CurrentCampaign.CurrentShift.GetComponentInChildren<UIDocument>(true).rootVisualElement;
        private LabCoordinator Lab=>app.Container.Resolve<LabCoordinator>();
        [UnitySetUp] public IEnumerator Setup()
        {
            registry=BalanceRegistry.Parse(System.IO.File.ReadAllText("Assets/ChefBalanceLab/Config/chef-balances.json"));prefix=new LabRepository(registry.Get("baseline")).Prefix;
            selectedKey="rhk.chef-balance-lab.session."+registry.Hash+".selected";
            scenarioKey="rhk.chef-balance-lab.session."+registry.Hash+".scenario";counterKey="rhk.chef-balance-lab.session."+registry.Hash+".nextAttempt";
            priorValues.Clear();foreach(var profile in registry.Profiles){var p=new LabRepository(profile).Prefix;priorValues[p+"primary"]=Read(p+"primary");priorValues[p+"backup"]=Read(p+"backup");}
            priorValues[selectedKey]=Read(selectedKey);priorValues[scenarioKey]=Read(scenarioKey);hadCounter=PlayerPrefs.HasKey(counterKey);priorCounter=PlayerPrefs.GetInt(counterKey);
            oldPrimary=Read(prefix+"primary");oldBackup=Read(prefix+"backup");oldSelected=Read(selectedKey);
            PlayerPrefs.SetString(selectedKey,"baseline");
            var initial=Prepared();testCampaignId=initial.CampaignId;
            PlayerPrefs.SetString(prefix+"primary",new LabSaveCodec(registry.Get("baseline")).Encode(initial));PlayerPrefs.Save();new LabPreferences().Save(new AudioPreferences(0,0));
            var operation=EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/ChefBalanceLab/Scenes/ChefBalanceLab.unity",new LoadSceneParameters(LoadSceneMode.Additive));yield return operation;
            loaded=SceneManager.GetSceneByPath("Assets/ChefBalanceLab/Scenes/ChefBalanceLab.unity");app=loaded.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<GameAppLifetimeScope>(true)).Single();
            double deadline=Time.realtimeSinceStartupAsDouble+20;
            while(Time.realtimeSinceStartupAsDouble<deadline&&(app.CurrentCampaign?.CurrentShift==null||app.CurrentCampaign.Controller.CurrentSession.Snapshot.Campaign.SaveStatus==CampaignSaveStatus.NotLoaded||app.CurrentCampaign.CurrentShift.Container.Resolve<GameLoop>().Ui.Loading.IsVisible))yield return null;
            Assert.That(app.CurrentCampaign,Is.Not.Null,"Test scene composition did not initialize.");
            Assert.That(Controller.CurrentSession.Snapshot.Campaign.SaveStatus,Is.EqualTo(CampaignSaveStatus.Ready),string.Join(" | ",Root.Query<Label>().ToList().Select(l=>l.text)));
            Act(new GameAction(GameActionKind.Navigate,page:GamePage.Menu));Act(new GameAction(GameActionKind.Navigate,page:GamePage.Shopping));Act(new GameAction(GameActionKind.BuyCart));Act(new GameAction(GameActionKind.Navigate,page:GamePage.Kitchen));yield return null;yield return null;
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            app?.Dispose();if(loaded.IsValid()&&loaded.isLoaded)yield return SceneManager.UnloadSceneAsync(loaded);
            if(target!=null){target.Release();UnityEngine.Object.Destroy(target);}
            foreach(var pair in priorValues)Restore(pair.Key,pair.Value);
            if(counterKey!=null){if(hadCounter)PlayerPrefs.SetInt(counterKey,priorCounter);else PlayerPrefs.DeleteKey(counterKey);}
            if(registry!=null)foreach(var profile in registry.Profiles)PlayerPrefs.DeleteKey("rhk.chef-balance-lab.session."+registry.Hash+".result."+profile.Id+"."+testCampaignId+".1");
            PlayerPrefs.Save();
        }
        [UnityTest] public IEnumerator SettingsContainsFourProfilesAndFreezesWhileRunningIncludingPause()
        {
            target=new RenderTexture(713,718,24);target.Create();app.CurrentCampaign.CurrentShift.GetComponentInChildren<UIDocument>(true).panelSettings.targetTexture=target;
            Submit(Root.Q<Button>("settings"));yield return null;yield return null;
            var chooser=Root.Q<DropdownField>("balance-lab-profile");CollectionAssert.AreEqual(new[]{"Текущий баланс","Вариант 1","Вариант 2","Вариант 3"},chooser.choices);Assert.That(chooser.enabledInHierarchy,Is.True);
            var card=Root.Q(className:"settings-card");Assert.That(card.worldBound.yMin,Is.GreaterThanOrEqualTo(Root.worldBound.yMin-1));Assert.That(card.worldBound.yMax,Is.LessThanOrEqualTo(Root.worldBound.yMax+1));
            var ruleRows=Root.Query(className:"balance-lab-rule-row").ToList();Assert.That(ruleRows.Count,Is.EqualTo(5));
            for(int i=0;i<ruleRows.Count;i++){Assert.That(ruleRows[i].worldBound.height,Is.GreaterThanOrEqualTo(16));if(i>0)Assert.That(ruleRows[i].worldBound.yMin,Is.GreaterThanOrEqualTo(ruleRows[i-1].worldBound.yMax-0.1f));}
            Assert.That(Root.Q("balance-lab-settings"),Is.Not.Null);Assert.That(Root.Q<Label>("balance-lab-badge").text,Does.Contain("Текущий баланс"));
            Submit(Root.Q<Button>("settings-close"));Act(new GameAction(GameActionKind.Start));Act(new GameAction(GameActionKind.TogglePause));Submit(Root.Q<Button>("settings"));yield return null;yield return null;
            Assert.That(Controller.CurrentSession.Snapshot.Shift.Phase,Is.EqualTo(ShiftPhase.Running));Assert.That(Root.Q<DropdownField>("balance-lab-profile").enabledInHierarchy,Is.False);
            Assert.ThrowsAsync<InvalidOperationException>(async()=>await Lab.SelectAsync("variant-3"));Assert.That(Lab.Selected.Id,Is.EqualTo("baseline"));
        }
        [UnityTest] public IEnumerator ChangingProfileAfterResultRestoresExactlyThePaidOriginalPreparationWithoutRevenue()
        {
            var before=Controller.CurrentSession.Snapshot;var originalSave=Controller.Export();var originalController=Controller;
            Act(new GameAction(GameActionKind.Start));Act(new GameAction(GameActionKind.Resume));Controller.CurrentSession.AdvanceElapsedMilliseconds(0);
            for(int i=0;i<2400&&Controller.CurrentSession.Snapshot.Shift.Phase==ShiftPhase.Running;i++)Controller.CurrentSession.AdvanceElapsedMilliseconds(100);
            Assert.That(Controller.WaitForPendingAsync(CancellationToken.None).GetAwaiter().GetResult().Succeeded,Is.True);Assert.That(Controller.CurrentSession.Snapshot.Shift.Phase,Is.EqualTo(ShiftPhase.Closed));
            string archiveKey="rhk.chef-balance-lab.session."+registry.Hash+".result.baseline."+originalSave.CampaignId+"."+before.Shift.AttemptId;
            var archive=PlayerPrefs.GetString(archiveKey);Assert.That(archive,Does.Contain("staff-specialization-v1").And.Contain(registry.Hash));
            Act(new GameAction(GameActionKind.Navigate,page:GamePage.MainMenu));Submit(Root.Q<Button>("settings"));yield return null;
            Root.Q<DropdownField>("balance-lab-profile").value="Вариант 3";
            for(int i=0;i<100&&(Controller==originalController||Lab.Changing);i++)yield return null;
            Assert.That(Controller,Is.Not.SameAs(originalController));Assert.That(Lab.Selected.Id,Is.EqualTo("variant-3"));Assert.That(Lab.LastMessage,Does.Not.StartWith("Ошибка"));
            var after=Controller.CurrentSession.Snapshot;Assert.That(after.Page,Is.EqualTo(GamePage.Kitchen));Assert.That(after.CartPaid,Is.True);
            Assert.That(after.Shift.Version,Does.Contain("symmetric-specialization-v1"));Assert.That(after.Shift.Money,Is.EqualTo(before.Shift.Money));Assert.That(after.Shift.Seed,Is.EqualTo(before.Shift.Seed));Assert.That(after.Shift.AttemptId,Is.Not.EqualTo(before.Shift.AttemptId));
            CollectionAssert.AreEqual(before.DraftMenu,after.DraftMenu);CollectionAssert.AreEqual(before.DraftCrew,after.DraftCrew);
            CollectionAssert.AreEqual(before.Shift.Stock.Select(s=>s.ZoneId+":"+s.IngredientId+":"+s.Available),after.Shift.Stock.Select(s=>s.ZoneId+":"+s.IngredientId+":"+s.Available));
            CollectionAssert.AreEqual(before.Layout.Stations.Select(s=>s.Id+":"+s.Anchor+":"+s.Rotation),after.Layout.Stations.Select(s=>s.Id+":"+s.Anchor+":"+s.Rotation));
            Assert.That(PlayerPrefs.GetString(archiveKey),Is.EqualTo(archive),"Prior result must not be re-evaluated by the new profile.");
        }
        [UnityTest] public IEnumerator SymmetricProfileChangesColdTeamAvailabilityInUiPreviewAndStart()
        {
            Act(new GameAction(GameActionKind.ToggleChef,"timur"));Act(new GameAction(GameActionKind.ToggleChef,"misha"));yield return null;
            Assert.That(Controller.CurrentSession.Snapshot.CanStart,Is.False);Assert.That(Root.Q<Button>("start-shift").enabledInHierarchy,Is.False);
            var change=Lab.SelectAsync("variant-3");for(int i=0;i<200&&!change.IsCompleted;i++)yield return null;Assert.That(change.IsCompleted,Is.True);change.GetAwaiter().GetResult();yield return null;yield return null;
            Assert.That(Controller.CurrentSession.Snapshot.CanStart,Is.True);Assert.That(Root.Q<Button>("start-shift").enabledInHierarchy,Is.True);
            CollectionAssert.AreEquivalent(new[]{"anya","misha"},Controller.CurrentSession.Snapshot.DraftCrew);
            Submit(Root.Q<Button>("start-shift"));yield return null;
            Assert.That(Controller.CurrentSession.Snapshot.Shift.Phase,Is.EqualTo(ShiftPhase.Running));Assert.That(Controller.CurrentSession.Snapshot.Shift.Version,Does.Contain("symmetric-specialization-v1"));
        }
        private void Act(GameAction action){var result=Controller.ExecuteAsync(action,CancellationToken.None).GetAwaiter().GetResult();Assert.That(result.Succeeded,Is.True,action.Kind+": "+result.Failure+" "+result.Detail);}
        private static void Submit(VisualElement element){Assert.That(element,Is.Not.Null);using(var e=NavigationSubmitEvent.GetPooled()){e.target=element;element.SendEvent(e);}}
        private static string Read(string key)=>PlayerPrefs.HasKey(key)?PlayerPrefs.GetString(key):null;
        private static void Restore(string key,string value){if(key==null)return;if(value==null)PlayerPrefs.DeleteKey(key);else PlayerPrefs.SetString(key,value);}
        private static CampaignSave Prepared()
        {
            // Explicit test-only initial snapshot; the production campaign creation path remains unchanged.
            var save=CampaignRules.NewCampaign("lab-ui-"+Guid.NewGuid().ToString("N"));save.TutorialCompleted=5;
            save.Checkpoint.Money=220;save.Checkpoint.NextEquipmentId=5;save.Checkpoint.Equipment=new[]{new EquipmentSave{Id="equipment-1",Kind=0},new EquipmentSave{Id="equipment-2",Kind=1},new EquipmentSave{Id="equipment-3",Kind=2},new EquipmentSave{Id="equipment-4",Kind=3}};
            // Numeric kinds are assigned from the real enum below, never inferred from ordering.
            var kinds=new[]{RHK.Kitchen.Contracts.StationKind.Fridge,RHK.Kitchen.Contracts.StationKind.Prep,RHK.Kitchen.Contracts.StationKind.Stove,RHK.Kitchen.Contracts.StationKind.Assembly};
            for(int i=0;i<4;i++)save.Checkpoint.Equipment[i].Kind=(int)kinds[i];
            var coordinates=new[]{new[]{0,5,1},new[]{2,5,1},new[]{4,5,2},new[]{6,4,2}};
            save.Plan.Stations=save.Plan.Stations.Concat(kinds.Select((kind,i)=>new StationSave{Id="equipment-"+(i+1),Kind=(int)kind,ZoneId="kitchen",X=coordinates[i][0],Y=coordinates[i][1],Rotation=coordinates[i][2]})).ToArray();
            save.Plan.Menu=new[]{"salad","burger","soup"};save.Plan.ConfirmedMenu=save.Plan.Menu.ToArray();save.Plan.Crew=new[]{new CrewSave{ChefId="anya",ZoneId="kitchen",X=2,Y=0},new CrewSave{ChefId="timur",ZoneId="kitchen",X=3,Y=0}};save.Plan.ConfirmedCrew=save.Plan.Crew.Select(CampaignSaveCopy.Clone).ToArray();
            save.Plan.Cart=new[]{new StockSave{ZoneId="kitchen",IngredientId="vegetables",Quantity=12},new StockSave{ZoneId="kitchen",IngredientId="greens",Quantity=12},new StockSave{ZoneId="kitchen",IngredientId="bun",Quantity=12},new StockSave{ZoneId="kitchen",IngredientId="meat",Quantity=12},new StockSave{ZoneId="kitchen",IngredientId="broth",Quantity=12}};
            Assert.That(CampaignSaveValidator.TryValidate(save,out var reason),Is.True,reason);return save;
        }
    }
}
#endif
