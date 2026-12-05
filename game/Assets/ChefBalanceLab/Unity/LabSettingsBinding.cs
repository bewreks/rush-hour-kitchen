using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using RHK.Application;
using RHK.Application.Contracts;
using RHK.Staff;
using RHK.Staff.Contracts;
using RHK.UI;
using RHK.UI.Controls;
using UnityEngine;
using UnityEngine.UIElements;

namespace RHK.BalanceLab.Unity
{
    public sealed class LabSettingsBinding:IDisposable
    {
        private readonly LabCoordinator coordinator;
        private readonly BalanceProfile boundProfile;
        private readonly GamePanel panel;
        private readonly IPlayableSession session;
        private readonly VisualElement root;
        private readonly Label badge;
        private readonly List<IDisposable> controls=new List<IDisposable>();
        private bool disposed;
        public LabSettingsBinding(LabCoordinator coordinator,GamePanel panel,IPlayableSession session,VisualElement root,CampaignController controller)
        {
            this.coordinator=coordinator;this.panel=panel;this.session=session;this.root=root;boundProfile=coordinator.Selected;
            coordinator.Attach(controller);
            badge=new Label{name="balance-lab-badge"};badge.style.position=Position.Absolute;badge.style.top=0;badge.style.right=10;badge.style.fontSize=11;
            badge.style.color=(Color)new Color32(73,51,38,255);badge.style.backgroundColor=(Color)new Color32(255,244,218,255);badge.pickingMode=PickingMode.Ignore;root.Add(badge);
            panel.SettingsOpened+=Settings;session.Changed+=Observe;coordinator.Changed+=Refresh;Observe(session.Snapshot);
        }
        private void Observe(GameSnapshot value)
        {
            coordinator.Observe(value);
            foreach(var label in root.Query<Label>(className:"crew-skills").ToList())label.text="Правила поваров: "+boundProfile.Name+". Таблица — в настройках стенда.";
            foreach(var crew in value.Crew)
            {
                var button=root.Q<Button>("select-"+crew.Id)??root.Q<Button>("chef-"+crew.Id);
                if(button!=null)button.tooltip="Специализация фиксирована. Профиль: "+boundProfile.Name+"; правила — в настройках. Во время смены выбор показывает занятие повара, задания назначаются автоматически.";
            }
            Refresh();
        }
        private void Refresh()
        {if(!disposed){badge.text="СТЕНД · "+boundProfile.Name+" · "+coordinator.Registry.Hash.Substring(0,8);badge.tooltip=coordinator.LastMessage;badge.BringToFront();}}
        private void Settings(VisualElement overlay)
        {
            foreach(var old in controls)old.Dispose();controls.Clear();
            var card=overlay.Q(className:"settings-card");card.style.paddingTop=18;card.style.paddingBottom=18;
            var scale=card.Q(className:"settings-scale-row");if(scale!=null){scale.style.marginTop=8;scale.style.marginBottom=8;}
            var section=new VisualElement{name="balance-lab-settings"};section.style.marginTop=10;section.style.marginBottom=10;section.style.flexShrink=0;
            card.Insert(card.IndexOf(card.Q<Button>("settings-close")),section);
            var heading=new Label("СТЕНД БАЛАНСА · отдельные сохранения");heading.AddToClassList("eyebrow");section.Add(heading);
            var selected=new DropdownField("Профиль",coordinator.Registry.Profiles.Select(p=>p.Name).ToList(),coordinator.Registry.Profiles.ToList().FindIndex(p=>p.Id==boundProfile.Id)){name="balance-lab-profile"};
            selected.SetEnabled(coordinator.CanChange);section.Add(selected);
            var help=new Label(coordinator.CanChange?"Выбор создаст новую попытку с теми же исходными ресурсами. Множители — время, не скорость.":"Смена активна или на паузе: профиль зафиксирован до её завершения.");help.style.whiteSpace=WhiteSpace.Normal;help.style.fontSize=12;help.style.marginTop=5;section.Add(help);
            void Row(string title,string a,string b,string c)
            {
                var row=new VisualElement();row.AddToClassList("balance-lab-rule-row");row.style.flexDirection=FlexDirection.Row;row.style.height=17;row.style.minHeight=17;row.style.flexShrink=0;section.Add(row);
                var parts=new[]{title,a,b,c};for(int i=0;i<4;i++){var label=new Label(parts[i]);label.style.width=Length.Percent(i==0?40:20);label.style.fontSize=12;label.style.unityTextAlign=i==0?TextAnchor.MiddleLeft:TextAnchor.MiddleRight;row.Add(label);}
            }
            string Time(ChefSkill role,ChefSkill op,bool hot)
            {var chef=StaffRoster.All.First(c=>c.Skills==role);return boundProfile.CanWork(chef,op,hot)?"×"+(boundProfile.DurationTenths(chef,op,hot)/10m).ToString("0.#",CultureInfo.GetCultureInfo("ru-RU")):"—";}
            Row("Время операции","Разделка","Плита","Сборка");
            void Role(string title,ChefSkill role,bool hot)=>Row(title,Time(role,ChefSkill.Prep,hot),Time(role,ChefSkill.Stove,hot),Time(role,ChefSkill.Assembly,hot));
            Role("Холодный",ChefSkill.Cold,false);Role("Горячий / гор. блюдо",ChefSkill.Stove,true);Role("Горячий / хол. блюдо",ChefSkill.Stove,false);Role("Универсал",ChefSkill.Universal,false);
            var logistics=new Label("Забор: 1 с · выдача: 0,5 с · горячее блюдо содержит этап плиты.");logistics.style.fontSize=11;logistics.style.whiteSpace=WhiteSpace.Normal;section.Add(logistics);
            var scenario=new Label(coordinator.ScenarioSummary);scenario.style.fontSize=11;scenario.style.whiteSpace=WhiteSpace.Normal;section.Add(scenario);
            var replay=new Button{name="balance-lab-replay",text="Повторить исходный сценарий"};replay.style.height=36;replay.style.marginTop=6;replay.SetEnabled(coordinator.CanChange&&coordinator.HasScenario);section.Add(replay);controls.Add(new HtmlButtonSurface(replay,false));
            var message=new Label(coordinator.LastMessage){name="balance-lab-message"};message.style.fontSize=11;message.style.whiteSpace=WhiteSpace.Normal;section.Add(message);
            section.style.color=(Color)new Color32(73,51,38,255);
            var font=overlay.Q<Label>(className:"page-title").style.unityFontDefinition;
            foreach(var text in section.Query<TextElement>().ToList())text.style.unityFontDefinition=font;
            selected.RegisterValueChangedCallback(e=>{if(disposed)return;var profile=coordinator.Registry.Profiles.Single(p=>p.Name==e.newValue);Run(()=>coordinator.SelectAsync(profile.Id),message);});
            replay.clicked+=()=>Run(coordinator.ReplayAsync,message);
            overlay.RegisterCallback<DetachFromPanelEvent>(_=>{foreach(var control in controls)control.Dispose();controls.Clear();});
        }
        private static async void Run(Func<Task> operation,Label message)
        {try{await operation();}catch(Exception e){message.text="Ошибка стенда: "+e.Message;Debug.LogError("RHK_BALANCE_LAB "+e.Message);}}
        public void Dispose()
        {
            if(disposed)return;disposed=true;panel.SettingsOpened-=Settings;session.Changed-=Observe;coordinator.Changed-=Refresh;
            foreach(var control in controls)control.Dispose();controls.Clear();badge.RemoveFromHierarchy();
        }
    }
}
