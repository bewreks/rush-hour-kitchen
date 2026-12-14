using RHK.Application.Contracts;
using RHK.UI.Navigation;
using UnityEngine.UIElements;
namespace RHK.UI
{
    public sealed partial class GamePanel
    {
        private void BuildDisplayButton(GameSnapshot state)
        {
            if(gameDisplay==null)return;
            var parent=state.Page==GamePage.MainMenu?screen.Q(className:"home-actions"):screen.Q(className:"game-header");
            if(parent==null)return;
            var button=AddButton(parent,"fullscreen","На весь экран",()=>{
                if(!Background||TutorialInteractionPolicy.Active(current))return;
                if(!gameDisplay.TryToggleFullscreen())ShowFullscreenHelp();
                else if(current.Page==GamePage.Service)FocusWorld();
            });
            bool compact=state.Page==GamePage.Service;
            if(compact){button.AddToClassList("service-icon-action");button.text="";parent.Insert(parent.IndexOf(screen.Q("settings")),button);var icon=new Controls.ServiceActionIcon(button,Controls.ServiceActionIcon.Glyph.Fullscreen);bindings.Own(icon.Dispose);}
            else if(state.Page==GamePage.MainMenu){button.style.marginTop=12;button.style.marginBottom=0;}
            else {parent.Insert(parent.IndexOf(screen.Q("settings")),button);button.style.width=106;button.style.minWidth=106;button.style.fontSize=12;button.style.paddingLeft=8;button.style.paddingRight=8;button.style.flexShrink=0;}
            void Refresh()
            {
                if(disposed)return;
                string label=gameDisplay.IsFullscreen?(state.Page==GamePage.MainMenu?"Выйти из полного экрана":"Оконный режим"):"На весь экран";
                button.text=compact?"":label;button.tooltip=label;
                if(gameDisplay.TakeFullscreenFailure()&&Background)ShowFullscreenHelp();
            }
            Refresh();var task=button.schedule.Execute(Refresh).Every(250);bindings.Own(task.Pause);
        }
        private void ShowFullscreenHelp()
        {
            if(!Background)return;
            session.Execute(new GameAction(GameActionKind.OpenSettings));
            var overlay=CloneUi("WindowShell","shell-overlay");var owned=new Bindings();
            overlay.Q<Label>("shell-title").text="Полный экран";
            overlay.Q<Label>("shell-caption").text="Браузер не разрешил полноэкранный режим. В Safari на iPhone нажмите «Поделиться» → «На экран Домой», затем откройте игру с добавленного значка. В других браузерах проверьте разрешение на полный экран.";
            var close=new Button{name="fullscreen-help-close",text="Понятно"};close.style.width=Length.Percent(100);overlay.Q("shell-content").Add(close);owned.Click(close,()=>Navigation.CloseTopWindow());
            ApplyReferenceTypography(overlay);ApplyPaperSurfaces(overlay,owned);ReferenceButtons(overlay,owned);
            if(!Navigation.PushWindow("fullscreen-help",()=>new ToolkitUiView("fullscreen-help",overlay,host.Windows,()=>{owned.Dispose();if(!disposed)session.Execute(new GameAction(GameActionKind.CloseSettings));}))) {owned.Dispose();session.Execute(new GameAction(GameActionKind.CloseSettings));}
        }
    }
}
