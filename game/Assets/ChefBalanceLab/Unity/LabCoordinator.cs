using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using RHK.Application;
using RHK.Application.Contracts;
using RHK.Campaign.Contracts;
using RHK.Persistence;
using UnityEngine;

namespace RHK.BalanceLab.Unity
{
    public sealed class LabCoordinator
    {
        private readonly Action restart;
        private CampaignController controller;
        private CampaignSave lastPreparation,scenario;
        private readonly HashSet<string> archived=new HashSet<string>(StringComparer.Ordinal);
        public BalanceRegistry Registry {get;}
        public BalanceProfile Selected {get;private set;}
        public bool Changing {get;private set;}
        public string LastMessage {get;private set;}="Тестовый прогресс хранится отдельно от игры.";
        public event Action Changed;
        private string Prefix=>"rhk.chef-balance-lab.session."+Registry.Hash+".";
        public bool CanChange=>!Changing&&controller!=null&&controller.CurrentSession.Snapshot.Shift.Phase!=ShiftPhase.Running;
        public bool HasScenario=>scenario!=null;
        public string ScenarioSummary=>scenario==null?"Сценарий ещё не сохранён.":"Исходный снимок: смена "+scenario.ShiftNumber+" · seed "+scenario.Seed+" · "+string.Join(" + ",scenario.Plan.Crew.Select(c=>RHK.Staff.StaffRoster.All.Single(p=>p.Id==c.ChefId).Name));
        public LabCoordinator(BalanceRegistry registry,Action restart)
        {
            Registry=registry??throw new ArgumentNullException(nameof(registry));this.restart=restart??throw new ArgumentNullException(nameof(restart));
            Selected=Registry.Get(PlayerPrefs.GetString(Prefix+"selected","baseline"));
            if(PlayerPrefs.HasKey(Prefix+"scenario"))
            {
                var raw=PlayerPrefs.GetString(Prefix+"scenario");var outer=JObject.Parse(raw);
                var source=Registry.Get((string)outer["profileId"]);
                if(!new LabSaveCodec(source).TryDecode(raw,out scenario))throw new InvalidOperationException("Не удалось прочитать исходный сценарий стенда; сохранённые данные не сброшены.");
            }
        }
        public void Attach(CampaignController value){controller=value??throw new ArgumentNullException(nameof(value));}
        public void Observe(GameSnapshot snapshot)
        {
            if(controller==null||Changing)return;
            if(snapshot.Shift.Phase==ShiftPhase.Preparation&&snapshot.CartPaid&&snapshot.CanStart)
                lastPreparation=controller.Export();
            if(snapshot.Shift.Phase==ShiftPhase.Running&&lastPreparation!=null&&(scenario==null||scenario.AttemptId!=snapshot.Shift.AttemptId||scenario.CampaignId!=lastPreparation.CampaignId))
            {
                scenario=CampaignSaveCopy.Clone(lastPreparation);scenario.AttemptId=snapshot.Shift.AttemptId;
                PlayerPrefs.SetString(Prefix+"scenario",new LabSaveCodec(Selected).Encode(scenario));PlayerPrefs.Save();
                Changed?.Invoke();
            }
            if(snapshot.Shift.Phase==ShiftPhase.Closed&&archived.Add(controller.Export().CampaignId+"."+snapshot.Shift.AttemptId))
            {
                var state=snapshot.Shift;string canonical=state.ToCanonicalString();string sha;
                using(var hash=SHA256.Create())sha=BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(canonical))).Replace("-","").ToLowerInvariant();
                var report=new JObject{["profileId"]=Selected.Id,["profileVersion"]=Selected.Version,["configurationHash"]=Registry.Hash,["attemptId"]=state.AttemptId,["seed"]=state.Seed,
                    ["delivered"]=state.Delivered,["lost"]=state.Lost,["missed"]=state.Missed,["money"]=state.Money,["revenue"]=state.Revenue,["purchaseCost"]=state.PurchaseCost,["fixedCosts"]=state.FixedCosts,["fines"]=state.Fines,
                    ["finalStateHash"]=sha,["finalCanonicalState"]=canonical};
                PlayerPrefs.SetString(Prefix+"result."+Selected.Id+"."+controller.Export().CampaignId+"."+state.AttemptId,report.ToString(Newtonsoft.Json.Formatting.None));PlayerPrefs.Save();
            }
        }
        public Task SelectAsync(string id)=>RestartAsync(Registry.Get(id),false);
        public Task ReplayAsync()=>RestartAsync(Selected,true);
        private async Task RestartAsync(BalanceProfile target,bool forceScenario)
        {
            if(!CanChange)throw new InvalidOperationException("Профиль нельзя менять во время активной или приостановленной смены.");
            var snapshot=controller.CurrentSession.Snapshot;
            var source=forceScenario||snapshot.Shift.Phase==ShiftPhase.Closed||snapshot.Campaign?.CurrentResult!=null?scenario:controller.Export();
            if(forceScenario&&source==null)throw new InvalidOperationException("Сначала запустите смену, чтобы сохранить её исходный сценарий.");
            bool restore=forceScenario||snapshot.HasCampaign;
            if(restore&&source==null)throw new InvalidOperationException("Не найден исходный снимок попытки; сброс денег не выполнен.");
            var previous=Selected;bool committed=false;Changing=true;Changed?.Invoke();
            try
            {
                bool paid=restore&&source.Plan.CartPaid;
                if(restore)
                {
                    var copy=CampaignSaveCopy.Clone(source);copy.Phase=0;copy.ResultPending=false;copy.CurrentResult=null;copy.CampaignComplete=false;copy.Plan.CartPaid=false;
                    long next=Math.Max(copy.NextAttemptId,PlayerPrefs.GetInt(Prefix+"nextAttempt",1));copy.AttemptId=next;copy.NextAttemptId=checked(next+1);copy.Revision++;
                    PlayerPrefs.SetInt(Prefix+"nextAttempt",checked((int)copy.NextAttemptId));
                    var saved=await new LabRepository(target).WriteAsync(new LabSaveCodec(target).Encode(copy),null,CancellationToken.None);
                    if(!saved.Succeeded)throw new InvalidOperationException(saved.Error);
                }
                Selected=target;PlayerPrefs.SetString(Prefix+"selected",target.Id);PlayerPrefs.Save();
                lastPreparation=null;restart();committed=true;
                var ready=await controller.WaitForPendingAsync(CancellationToken.None);if(!ready.Succeeded)throw new InvalidOperationException(ready.Detail);
                if(controller.CurrentSession.Snapshot.Campaign.SaveStatus==CampaignSaveStatus.NotLoaded)await Act(new GameAction(GameActionKind.InitializeCampaign));
                if(restore)
                {
                    // The first navigation from MainMenu resumes its previous screen.
                    await Act(new GameAction(GameActionKind.Navigate,page:GamePage.Menu));
                    if(source.Plan.Menu.Length==3)
                    {
                        if(paid){await Act(new GameAction(GameActionKind.Navigate,page:GamePage.Shopping));await Act(new GameAction(GameActionKind.BuyCart));}
                        await Act(new GameAction(GameActionKind.Navigate,page:GamePage.Kitchen));
                    }
                }
                LastMessage=restore?"Исходные деньги, продукты, команда и план восстановлены. Новая попытка: "+Selected.Name:"Выбран профиль: "+Selected.Name;
            }
            catch(Exception e)
            {
                if(!committed){Selected=previous;PlayerPrefs.SetString(Prefix+"selected",previous.Id);PlayerPrefs.Save();}
                LastMessage="Ошибка стенда: "+e.Message;throw;
            }
            finally{Changing=false;Observe(controller.CurrentSession.Snapshot);Changed?.Invoke();}
        }
        private async Task Act(GameAction action)
        {var result=await controller.ExecuteAsync(action,CancellationToken.None);if(!result.Succeeded)throw new InvalidOperationException(action.Kind+": "+result.Failure+" "+result.Detail);}
    }
}
