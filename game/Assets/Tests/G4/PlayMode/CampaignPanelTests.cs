using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using RHK.Application;
using RHK.Application.Contracts;
using RHK.Campaign.Contracts;
using RHK.Core;
using RHK.Economy.Contracts;
using RHK.Kitchen.Contracts;
using RHK.Orders.Contracts;
using RHK.Orders;
using RHK.Staff.Contracts;
using RHK.UI;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace RHK.Tests.G4
{
    public sealed class CampaignPanelTests
    {
        private GameObject uiObject; private PanelSettings settings; private UIDocument document; private GamePanel panel;
        private Source source; private Flow flow;
        private RenderTexture headerTarget;
        private VisualElement Root=>document.rootVisualElement;
        [UnitySetUp] public IEnumerator Setup()
        {
            var authored=Resources.Load<PanelSettings>("GamePanelSettings");Assert.That(authored,Is.Not.Null);
            settings=UnityEngine.Object.Instantiate(authored);settings.clearColor=true;settings.colorClearValue=Color.clear;
            uiObject=new GameObject("QA campaign UI");uiObject.SetActive(false);document=uiObject.AddComponent<UIDocument>();document.panelSettings=settings;
            document.visualTreeAsset=Resources.Load<VisualTreeAsset>("GameRoot");Assert.That(document.visualTreeAsset,Is.Not.Null);
            uiObject.SetActive(true);
            Root.style.width=Length.Percent(100);Root.style.height=Length.Percent(100);Root.style.flexGrow=1;
            yield return null;source=new Source();flow=new Flow();
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            panel?.Dispose();flow.Pending.TrySetResult(new CommandResult(FailureCode.None));
            if(settings!=null)settings.targetTexture=null;
            if(headerTarget!=null){headerTarget.Release();UnityEngine.Object.Destroy(headerTarget);}
            if(uiObject!=null)UnityEngine.Object.Destroy(uiObject);if(settings!=null)UnityEngine.Object.Destroy(settings);yield return null;
        }
        private void Create(bool actualSettings=false)=>panel=new GamePanel(Root,source,new Audio(),()=>Assert.Fail("G4 must use its campaign command port."),()=>Assert.Fail("G4 retry must use its campaign port."),campaignActions:flow,accessibility:actualSettings?new RHK.Persistence.PlayerPrefsSettingsRepository():null);
        private void CaptureMentor(string name,Vector2Int size)
        {
            var previous=RenderTexture.active;RenderTexture.active=headerTarget;var image=new Texture2D(size.x,size.y,TextureFormat.RGBA32,false);image.ReadPixels(new Rect(0,0,size.x,size.y),0,0);image.Apply();RenderTexture.active=previous;
            System.IO.Directory.CreateDirectory("../experiments/manual-orders/results/captures");System.IO.File.WriteAllBytes("../experiments/manual-orders/results/captures/"+name+"-"+size.x+"x"+size.y+".png",image.EncodeToPNG());UnityEngine.Object.Destroy(image);
        }
        private sealed class DisplayStub:IGameDisplay
        {
            public float PixelRatio {get;set;}=1;public bool IsFullscreen {get;set;}public bool Allowed=true;public int Requests;
            public bool TryToggleFullscreen(){Requests++;if(!Allowed)return false;IsFullscreen=!IsFullscreen;return true;}
            public bool TakeFullscreenFailure()=>false;
        }
        [UnityTest] public IEnumerator ManualExperiment_RetinaKeepsLogicalLayoutAndFullscreenHelpRestoresInput()
        {
            var display=new DisplayStub();var fit=new ViewportUiScale(settings,()=>display.PixelRatio);
            Vector2 reference=Vector2.zero;
            foreach(int density in new[]{1,2,3})
            {
                panel?.Dispose();settings.targetTexture=null;if(headerTarget!=null){headerTarget.Release();UnityEngine.Object.Destroy(headerTarget);}headerTarget=new RenderTexture(844*density,390*density,24);headerTarget.Create();settings.targetTexture=headerTarget;
                display.PixelRatio=density;source.Publish(Data(GamePage.MainMenu,richFixture:true));panel=new GamePanel(Root,source,new Audio(),()=>{},()=>{},applyScale:fit.SetPreferred,campaignActions:flow,gameDisplay:display);fit.Refresh();for(int frame=0;frame<4;frame++)yield return null;
                var button=Root.Q<Button>("fullscreen");RequireVisibleGeometry(button,"fullscreen main menu");Contained(button.worldBound,Root.worldBound,"fullscreen main menu on screen");
                if(density==1)reference=Root.worldBound.size;else{Assert.That(Root.worldBound.width,Is.EqualTo(reference.x).Within(1));Assert.That(Root.worldBound.height,Is.EqualTo(reference.y).Within(1));}
                Assert.That(settings.scale/density,Is.EqualTo(390f*1.05f/720).Within(.001f));
                if(density==3)CaptureMentor("retina-home",new Vector2Int(844*density,390*density));
            }
            Submit(Root.Q<Button>("fullscreen"));yield return new WaitForSecondsRealtime(.3f);Assert.That(display.IsFullscreen,Is.True);Assert.That(Root.Q<Button>("fullscreen").text,Does.StartWith("Выйти"));
            display.IsFullscreen=false;display.Allowed=false;source.Publish(Data(GamePage.Service,richFixture:true));for(int frame=0;frame<4;frame++)yield return null;
            var headerButton=Root.Q<Button>("fullscreen");RequireVisibleGeometry(headerButton,"fullscreen service header");Contained(headerButton.worldBound,Root.worldBound,"fullscreen header inside screen");
            Submit(headerButton);yield return null;Assert.That(panel.Navigation.IsWorldInputBlocked,Is.True);Assert.That(Root.Q<Label>("shell-caption").text,Does.Contain("На экран Домой"));Assert.That(source.Actions.Last().Kind,Is.EqualTo(GameActionKind.OpenSettings));
            Submit(Root.Q<Button>("fullscreen-help-close"));yield return null;Assert.That(panel.Navigation.IsWorldInputBlocked,Is.False);Assert.That(source.Actions.Last().Kind,Is.EqualTo(GameActionKind.CloseSettings));
        }
        [UnityTest] public IEnumerator ManualExperiment_OverdueAlertsStayAboveStopListWithoutSelection()
        {
            foreach(var size in new[]{new Vector2Int(1280,720),new Vector2Int(800,600)})
            {
                panel?.Dispose();settings.targetTexture=null;if(headerTarget!=null){headerTarget.Release();UnityEngine.Object.Destroy(headerTarget);}headerTarget=new RenderTexture(size.x,size.y,24);headerTarget.Create();settings.targetTexture=headerTarget;
                var orders=new[]{new OrderSnapshot(1,"salad","kitchen",0,650,0,1,OrderStatus.Active,assignedChefId:"anya",queueIndex:0,startedTick:1,fullPrice:14),new OrderSnapshot(2,"burger","kitchen",10,700,0,0,OrderStatus.Active,assignedChefId:"timur",queueIndex:0,fullPrice:24),new OrderSnapshot(3,"soup","kitchen",20,1200,0,0,OrderStatus.Active,assignedChefId:"anya",queueIndex:1,fullPrice:20)};
                GameSnapshot View(int tick,IEnumerable<OrderSnapshot> active=null)=>Data(GamePage.Service,richFixture:true,campaignShift:1,customOrders:(active??orders).ToArray(),customTick:tick);
                source.Publish(View(800));Create();for(int frame=0;frame<4;frame++)yield return null;
                var alerts=Root.Q("late-orders");var rules=new SimulationRules(lateWindowTicks:400);RHK.UI.Controls.LateOrderAlerts.Update(alerts,source.Snapshot,rules);for(int frame=0;frame<3;frame++)yield return null;
                Assert.That(Root.Q("selection-scroll").resolvedStyle.display,Is.EqualTo(DisplayStyle.None));
                Assert.That(Root.Q<Label>("late-orders-heading").text,Does.EndWith("2"));Assert.That(alerts.Q("late-order-1").Q<Label>("late-order-elapsed").text,Is.EqualTo("+15 с"));Assert.That(alerts.Q("late-order-1").Q<Label>("late-order-payment").text,Is.EqualTo("Оплата сейчас: 3 / 14"));Assert.That(alerts.Q("late-order-2").Q<Label>("late-order-payment").text,Is.EqualTo("Оплата сейчас: 12 / 24"));
                RequireVisibleGeometry(alerts,"overdue alerts without selected card");Assert.That(alerts.worldBound.yMax,Is.LessThanOrEqualTo(Root.Q("stop-list").worldBound.yMin+1));Contained(Root.Q("stop-list").worldBound,Root.worldBound,"stop list remains on screen");
                Submit(Root.Q<Button>("queue-chip-3"));RHK.UI.Controls.LateOrderAlerts.Update(alerts,source.Snapshot,rules);for(int frame=0;frame<3;frame++)yield return null;
                Assert.That(Root.Q("selected-order-detail").Contains(Root.Q("order-3")),Is.True);Assert.That(alerts.Q("late-order-1"),Is.Not.Null);Assert.That(alerts.Q("late-order-2"),Is.Not.Null);Contained(Root.Q("stop-list").worldBound,Root.worldBound,"stop list with another selected card");CaptureMentor("overdue-alerts",size);
                source.Publish(View(900));RHK.UI.Controls.LateOrderAlerts.Update(alerts,source.Snapshot,rules);yield return null;
                Assert.That(alerts.Q("late-order-1").Q<Label>("late-order-payment").text,Is.EqualTo("Оплата сейчас: −4 / 14 · штраф"));Assert.That(alerts.Q("late-order-2").Q<Label>("late-order-payment").text,Is.EqualTo("Оплата сейчас: 0 / 24"));
                source.Publish(View(901,new[]{orders[2]}));RHK.UI.Controls.LateOrderAlerts.Update(alerts,source.Snapshot,rules);yield return null;Assert.That(alerts.resolvedStyle.display,Is.EqualTo(DisplayStyle.None));Assert.That(alerts.Q("late-order-1"),Is.Null);
                RHK.UI.Controls.LateOrderAlerts.Update(alerts,View(900),new SimulationRules(lateWindowTicks:0));Assert.That(alerts.style.display.value,Is.EqualTo(DisplayStyle.None));
            }
        }
        [UnityTest] public IEnumerator ManualExperiment_LatenessMidpointUsesElapsedTimeAndFitsTicket()
        {
            foreach(var size in new[]{new Vector2Int(1280,720),new Vector2Int(800,600)})
            {
                panel?.Dispose();settings.targetTexture=null;if(headerTarget!=null){headerTarget.Release();UnityEngine.Object.Destroy(headerTarget);}headerTarget=new RenderTexture(size.x,size.y,24);headerTarget.Create();settings.targetTexture=headerTarget;
                source.Publish(Data(GamePage.Service,richFixture:true,campaignShift:1));Create();for(int frame=0;frame<4;frame++)yield return null;
                var ticket=Root.Q("order-1");
                RHK.UI.Controls.OrderTicket.UpdateLateWindow(ticket,0,400,20);Assert.That(ticket.Q("late-window").style.display.value,Is.EqualTo(DisplayStyle.None));
                RHK.UI.Controls.OrderTicket.UpdateLateWindow(ticket,199,400,20);yield return null;
                Assert.That(ticket.Q<Label>("late-status").text,Is.EqualTo("До нулевой оплаты: 0,1 с"));Assert.That(ticket.Q<Label>("late-zero").text,Is.EqualTo("20 с · оплата 0"));Assert.That(ticket.Q<Label>("late-end").text,Is.EqualTo("40 с"));Assert.That(ticket.Q("late-fill").style.width.value.value,Is.EqualTo(49.75f));
                RHK.UI.Controls.OrderTicket.UpdateLateWindow(ticket,200,400,20);for(int frame=0;frame<3;frame++)yield return null;
                Assert.That(ticket.Q<Label>("late-status").text,Is.EqualTo("Оплата 0 · дальше начнётся штраф"));Assert.That(ticket.Q("late-fill").style.width.value.value,Is.EqualTo(50f));
                foreach(var name in new[]{"late-zero","late-status","late-track"}){RequireVisibleGeometry(ticket.Q(name),name);Contained(ticket.Q(name).worldBound,ticket.worldBound,name+" inside ticket");}
                Assert.That(ticket.Q("late-midpoint").worldBound.center.x-ticket.Q("late-cursor").worldBound.center.x,Is.EqualTo(0).Within(2));
                CaptureMentor("late-midpoint",size);
                RHK.UI.Controls.OrderTicket.UpdateLateWindow(ticket,201,400,20);Assert.That(ticket.Q<Label>("late-status").text,Is.EqualTo("Штраф · до предела: 19,9 с"));Assert.That(ticket.Q("late-window").ClassListContains("late-penalty"),Is.True);
                RHK.UI.Controls.OrderTicket.UpdateLateWindow(ticket,500,400,20);Assert.That(ticket.Q("late-fill").style.width.value.value,Is.EqualTo(100f));
                RHK.UI.Controls.OrderTicket.UpdateLateWindow(ticket,101,0,20);Assert.That(ticket.Q("late-window").style.display.value,Is.EqualTo(DisplayStyle.None));
                RHK.UI.Controls.OrderTicket.UpdateLateWindow(ticket,50,100,20);Assert.That(ticket.Q<Label>("late-zero").text,Is.EqualTo("5 с · оплата 0"));
            }
        }
        [UnityTest] public IEnumerator ManualExperiment_AfterHoursShowsNoCreditAndSeparateResult()
        {
            foreach(var size in new[]{new Vector2Int(1280,720),new Vector2Int(800,600)})
            {
                panel?.Dispose();settings.targetTexture=null;if(headerTarget!=null){headerTarget.Release();UnityEngine.Object.Destroy(headerTarget);}headerTarget=new RenderTexture(size.x,size.y,24);headerTarget.Create();settings.targetTexture=headerTarget;
                source.Publish(Data(GamePage.Service,richFixture:true,campaignShift:1,afterHours:true));Create();for(int frame=0;frame<4;frame++)yield return null;
                Assert.That(Root.Q<Label>("service-time").text,Is.EqualTo("00:00"));Assert.That(Root.Q<Label>("shift-condition").text,Does.Contain("Доготавливаем"));Assert.That(Root.Q("order-1").Q<Label>("order-title").text,Does.Contain("без зачёта"));Assert.That(Root.Q("order-1").Q<Label>("order-time").text,Does.Contain("21"));CaptureMentor("after-hours-service",size);
                source.Publish(Data(GamePage.Results,richFixture:true,campaignShift:1,afterHours:true));for(int frame=0;frame<4;frame++)yield return null;
                var row=Root.Q("result-after-hours");RequireVisibleGeometry(row,"separate after-hours result");Assert.That(row.Q<Label>("finance-value").text,Is.EqualTo("2"));Assert.That(Root.Q("result-delivered").Q<Label>("finance-value").text,Is.EqualTo("6"));Contained(row.worldBound,Root.worldBound,"after-hours result on screen");CaptureMentor("after-hours-result",size);
            }
        }
        [UnityTest] public IEnumerator ManualExperiment_DemandCountdownIsVisibleAndUpdates()
        {
            foreach(var size in new[]{new Vector2Int(1280,720),new Vector2Int(800,600)})
            {
                panel?.Dispose();settings.targetTexture=null;if(headerTarget!=null){headerTarget.Release();UnityEngine.Object.Destroy(headerTarget);}headerTarget=new RenderTexture(size.x,size.y,24);headerTarget.Create();settings.targetTexture=headerTarget;
                GameSnapshot View(int tick,bool burst=false,bool finishing=false)=>Data(GamePage.Service,richFixture:true,campaignShift:1,outlook:new DemandOutlook(burst?800:500,burst?1400:800,burst,finishing,DemandBias.Hot,burst||finishing?(int?)null:800,DemandBias.Hot,150,tick,1400));
                source.Publish(View(500));Create();for(int frame=0;frame<4;frame++)yield return null;
                var banner=Root.Q<Label>("shift-condition");RequireVisibleGeometry(banner,"countdown above orders");Assert.That(banner.text,Does.Contain("До наплыва гостей 00:30"));Assert.That(Root.Q(className:"game-footer").Contains(banner),Is.False,"Countdown must not live in hidden footer");Assert.That(Root.Q(className:"order-heading").worldBound.yMin,Is.GreaterThanOrEqualTo(banner.worldBound.yMax));Contained(banner.worldBound,Root.worldBound,"countdown on screen");
                source.Publish(View(650));yield return null;Assert.That(banner.text,Does.Contain("00:15"));CaptureMentor("demand-countdown",size);
                source.Publish(View(800,true));yield return null;Assert.That(banner.text,Does.Contain("Наплыв гостей идёт"));
                source.Publish(View(1400,false,true));yield return null;Assert.That(banner.text,Does.Contain("Новых гостей больше не будет"));
            }
        }
        [UnityTest] public IEnumerator ManualExperiment_AdmissionDataAndCoach()
        {
            foreach(var size in new[]{new Vector2Int(1280,720),new Vector2Int(800,600)})
            {
                panel?.Dispose();settings.targetTexture=null;if(headerTarget!=null){headerTarget.Release();UnityEngine.Object.Destroy(headerTarget);}
                headerTarget=new RenderTexture(size.x,size.y,24);headerTarget.Create();settings.targetTexture=headerTarget;
                var admissions=new[]{new RecipeAdmissionEstimate("salad",1,0,"anya",350,14,14,100),new RecipeAdmissionEstimate("burger",2,1,"timur",850,18,24,100),new RecipeAdmissionEstimate("soup",3,2,"timur",900,12,20,100)};
                var forecast=new DecisionForecast(100,new OrderDecisionEstimate[0],new StationWorkload[0],admissions:admissions);
                source.Publish(Data(GamePage.Service,richFixture:true,campaignShift:1,decisions:forecast,lesson:new DecisionLessonView(DecisionLessonStep.ManualAssign,1)));Create(true);for(int i=0;i<6;i++)yield return null;
                Assert.That(Root.Q<Label>("decision-coach-text").text,Does.Contain("Продукты уже зарезервированы"));
                Assert.That(Root.Q<Button>("close-recipe-soup").text,Does.Contain("в работе 3"));Assert.That(Root.Q<Button>("close-recipe-soup").text,Does.Not.Contain("Оплата"));
                Assert.That(Root.Q<Button>("close-recipe-burger").text,Does.Contain("Осталось на 1 блюдо"));Assert.That(Root.Q<Button>("close-recipe-burger").ClassListContains("stock-low"),Is.True);Assert.That(Root.Q<Button>("close-recipe-salad").text,Does.Contain("Свободных продуктов нет"));Assert.That(Root.Q<Button>("close-recipe-salad").ClassListContains("stock-empty"),Is.True);
                Assert.That(Root.Q("decision-coach-skip").worldBound.yMin,Is.GreaterThan(size.y-70),"Skip stays in bottom left");Assert.That(Root.Q("decision-coach-skip").worldBound.xMin,Is.LessThan(20));Assert.That(Root.Q<Button>("pause-shift").enabledInHierarchy,Is.False,"Header cannot bypass tutorial pause");Assert.That(Root.Q<Button>("close-recipe-soup").enabledInHierarchy,Is.False,"Other actions are blocked while assigning");var firstButton=Root.Q<Button>("priority-1");Assert.That(Root.Q("decision-coach").Contains(Root.Q("decision-coach-skip")),Is.False);Assert.That(Root.Q<Image>("tutorial-chef").sprite,Is.Not.Null);Assert.That(Root.Q("decision-coach-portrait-frame").Contains(Root.Q<Image>("tutorial-chef")),Is.True);
                var picked=Root.panel.Pick(firstButton.worldBound.center);Assert.That(picked==firstButton||firstButton.Contains(picked),Is.True,"Real select button stays clickable through spotlight");
                Assert.That(Root.panel.Pick(Root.Q("world-area").worldBound.center).name,Does.StartWith("tutorial-shade-"),"Dimmed background shields accidental clicks");CaptureMentor("mentor-order",size);
                Submit(firstButton);for(int i=0;i<4;i++)yield return null;Assert.That(Root.Q<Label>("decision-coach-text").text,Does.Contain("имя повара прямо в карточке"));
                var pickChef=Root.Q<Button>("assign-1-anya");Assert.That(pickChef.text,Is.EqualTo("Аня"));Assert.That(Root.Q("order-1").Contains(pickChef),Is.True);picked=Root.panel.Pick(pickChef.worldBound.center);Assert.That(picked==pickChef||pickChef.Contains(picked),Is.True,"Inline chef button stays clickable");CaptureMentor("mentor-chef",size);
                var coach=Root.Q("decision-coach");Assert.That(coach.worldBound.xMin,Is.GreaterThanOrEqualTo(0));Assert.That(coach.worldBound.yMin,Is.GreaterThanOrEqualTo(0));
                Assert.That(Root.Q("world-area").worldBound.height,Is.GreaterThan(size.y==600?250:350),"Kitchen keeps usable height");
                var stop=Root.Q<Button>("close-recipe-soup");Assert.That(stop.worldBound.yMax,Is.LessThanOrEqualTo(Root.worldBound.yMax+1),"Stop-list remains visible");
                source.Publish(Data(GamePage.Service,richFixture:true,campaignShift:1,manualQueue:true,lesson:new DecisionLessonView(DecisionLessonStep.ManualAssigned,1)));for(int frame=0;frame<4;frame++)yield return null;
                coach=Root.Q("decision-coach");Contained(coach.worldBound,Root.worldBound,"Distribution lesson stays on screen");
                var next=Root.Q<Button>("decision-coach-next");picked=Root.panel.Pick(next.worldBound.center);Assert.That(picked==next||next.Contains(picked),Is.True,"Distribution lesson can be continued through its dimming");
                CaptureMentor("mentor-distribution",size);Submit(next);yield return null;Assert.That(source.Actions.Last().Kind,Is.EqualTo(GameActionKind.ContinueDecisionLesson));
                source.Publish(Data(GamePage.Service,richFixture:true,campaignShift:1,decisions:forecast,lesson:new DecisionLessonView(DecisionLessonStep.AdmissionHint,recipeId:"burger")));for(int i=0;i<4;i++)yield return null;
                var close=Root.Q<Button>("close-recipe-burger");picked=Root.panel.Pick(close.worldBound.center);Assert.That(picked==close||close.Contains(picked),Is.True,"Stop-list button stays clickable before action");Assert.That(Root.Q<Label>("decision-coach-text").text,Does.Contain("Оба повара заняты"));CaptureMentor("mentor-stop",size);if(size.x==1280){for(int frame=0;frame<24;frame++){yield return new WaitForSecondsRealtime(.12f);CaptureMentor("arrow-"+frame.ToString("D2"),size);}}
                source.Publish(Data(GamePage.Service,richFixture:true,campaignShift:1,decisions:forecast,closedRecipes:new[]{"burger"},lesson:new DecisionLessonView(DecisionLessonStep.ReopenReady,recipeId:"burger")));for(int frame=0;frame<4;frame++)yield return null;
                var reopen=Root.Q<Button>("close-recipe-burger");Assert.That(reopen.enabledInHierarchy,Is.True);picked=Root.panel.Pick(reopen.worldBound.center);Assert.That(picked==reopen||reopen.Contains(picked),Is.True,"Reopen action must be visible and clickable through dimming");Assert.That(Root.Q<Button>("decision-coach-next").resolvedStyle.display,Is.EqualTo(DisplayStyle.None));Assert.That(Root.Q<Label>("decision-coach-text").text,Does.Contain("Один заказ уже выдали"));CaptureMentor("mentor-reopen",size);Submit(reopen);yield return null;Assert.That(source.Actions.Last().Kind,Is.EqualTo(GameActionKind.SetRecipeClosed));Assert.That(source.Actions.Last().TargetId,Is.EqualTo("burger"));Assert.That(source.Actions.Last().Flag,Is.False);
                source.Publish(Data(GamePage.Service,richFixture:true,campaignShift:1,decisions:forecast));yield return null;Assert.That(Root.Q("tutorial-spotlight").resolvedStyle.display,Is.EqualTo(DisplayStyle.None));Assert.That(Root.Q("decision-coach-skip").resolvedStyle.display,Is.EqualTo(DisplayStyle.None));
                var previous=RenderTexture.active;RenderTexture.active=headerTarget;var image=new Texture2D(size.x,size.y,TextureFormat.RGBA32,false);image.ReadPixels(new Rect(0,0,size.x,size.y),0,0);image.Apply();RenderTexture.active=previous;
                System.IO.Directory.CreateDirectory("../experiments/manual-orders/results/captures");System.IO.File.WriteAllBytes("../experiments/manual-orders/results/captures/coach-admission-"+size.x+"x"+size.y+".png",image.EncodeToPNG());UnityEngine.Object.Destroy(image);
            }
        }
        [UnityTest] public IEnumerator ManualExperiment_SelectOrderThenChefAndCapture()
        {
            foreach(var size in new[]{new Vector2Int(1280,720),new Vector2Int(1920,1080),new Vector2Int(800,600)})
            {
                panel?.Dispose();settings.targetTexture=null;if(headerTarget!=null){headerTarget.Release();UnityEngine.Object.Destroy(headerTarget);}
                headerTarget=new RenderTexture(size.x,size.y,24);headerTarget.Create();settings.targetTexture=headerTarget;
                source.Actions.Clear();source.Publish(Data(GamePage.Service,activeCount:9,richFixture:true));Create();for(int i=0;i<5;i++)yield return null;
                var order=Root.Q<Button>("priority-1");Assert.That(order,Is.Not.Null);Assert.That(order.text,Is.EqualTo("Выбрать"));Submit(order);yield return null;
                var chef=Root.Q<Button>("assign-1-anya");Assert.That(chef.enabledInHierarchy,Is.True);Submit(chef);yield return null;
                Assert.That(source.Actions.Last().Kind,Is.EqualTo(GameActionKind.AssignOrder));Assert.That(source.Actions.Last().TargetId,Is.EqualTo("1"));Assert.That(source.Actions.Last().ChefId,Is.EqualTo("anya"));
                source.Publish(Data(GamePage.Service,activeCount:9,richFixture:true,manualQueue:true));yield return null;Submit(Root.Q<Button>("queue-chip-2"));yield return null;Assert.That(Root.Q("selected-order-detail").Contains(Root.Q<Button>("up-2")),Is.True);Assert.That(Root.Q("order-2").Q(className:"order-head").worldBound.width,Is.GreaterThan(220));Assert.That(Root.Q("order-2").Q<Label>("order-title").worldBound.width,Is.GreaterThan(55));Submit(Root.Q<Button>("up-2"));Assert.That(source.Actions.Last().Kind,Is.EqualTo(GameActionKind.ReorderOrder));Submit(Root.Q<Button>("return-2"));Assert.That(source.Actions.Last().Kind,Is.EqualTo(GameActionKind.ReturnOrder));Assert.That(Root.Q<Button>("priority-1").enabledInHierarchy,Is.False);
                Assert.That(Root.Q("order-list").Contains(Root.Q("order-1")),Is.False);Assert.That(Root.Q("order-list").Contains(Root.Q("order-2")),Is.False);Assert.That(Root.Q("chef-queue-anya").Contains(Root.Q("queue-chip-2")),Is.True);
                Assert.That(Root.Q<ScrollView>("order-scroll"),Is.Not.Null);Assert.That(Root.Q("manual-queue-help"),Is.Not.Null);
                var previous=RenderTexture.active;RenderTexture.active=headerTarget;var image=new Texture2D(size.x,size.y,TextureFormat.RGBA32,false);image.ReadPixels(new Rect(0,0,size.x,size.y),0,0);image.Apply();RenderTexture.active=previous;
                System.IO.Directory.CreateDirectory("../experiments/manual-orders/results/captures");System.IO.File.WriteAllBytes("../experiments/manual-orders/results/captures/manual-"+size.x+"x"+size.y+".png",image.EncodeToPNG());UnityEngine.Object.Destroy(image);
            }
        }
        [UnityTest] public IEnumerator ShoppingAdvancesOnlyAfterSuccessfulPersistedPaymentAndNeverPaysTwice()
        {
            source.Publish(Data(GamePage.Shopping,richFixture:true,shiftMoney:220));flow.Hold=true;Create();yield return null;
            Submit(Root.Q<Button>("buy-cart"));yield return null;
            Assert.That(flow.Actions.Single().Kind,Is.EqualTo(GameActionKind.BuyCart));Assert.That(source.Actions,Is.Empty,"No navigation while payment is pending.");
            source.Publish(Data(GamePage.Shopping,richFixture:true,cartPaid:true,shiftMoney:153));
            flow.Pending.SetResult(new CommandResult(FailureCode.None));for(int i=0;i<4;i++)yield return null;
            Assert.That(source.Actions.Single().Kind,Is.EqualTo(GameActionKind.Navigate));Assert.That(source.Actions.Single().Page,Is.EqualTo(GamePage.Kitchen));
            int paidCommands=flow.Actions.Count;Submit(Root.Q<Button>("buy-cart"));yield return null;
            Assert.That(flow.Actions.Count,Is.EqualTo(paidCommands),"An already-paid cart can only navigate, never issue a second purchase.");
            foreach(bool cancelled in new[]{false,true})
            {
                source.Actions.Clear();flow.Actions.Clear();flow.Pending=new TaskCompletionSource<CommandResult>();
                source.Publish(Data(GamePage.Shopping,richFixture:true,shiftMoney:220));yield return null;
                Submit(Root.Q<Button>("buy-cart"));yield return null;
                if(cancelled)Assert.That(panel.Loading.Cancel(),Is.True);
                source.Publish(Data(GamePage.Shopping,richFixture:true,cartPaid:true,shiftMoney:153));
                flow.Pending.SetResult(new CommandResult(cancelled?FailureCode.None:FailureCode.InsufficientMoney));for(int i=0;i<4;i++)yield return null;
                Assert.That(source.Actions,Is.Empty,cancelled?"Late cancelled completion cannot navigate.":"A failed purchase cannot navigate, even if a newer snapshot is paid.");
            }
        }
        [UnityTest] public IEnumerator UpgradeChoiceUsesSourceRadioAndWholeCardClickWithoutRetiredCallbacks()
        {
            headerTarget=new RenderTexture(1280,720,24);headerTarget.Create();settings.targetTexture=headerTarget;
            source.Publish(Data(GamePage.Upgrades));Create();yield return null;yield return null;
            var radio=Root.Q<RadioButton>("upgrade-8");var card=radio.parent;
            while(card!=null&&!card.ClassListContains("game-card"))card=card.parent;
            Assert.That(card,Is.Not.Null);var paint=radio.Q("html-radio-paint");Assert.That(paint,Is.Not.Null);
            Assert.That(paint.worldBound.width,Is.EqualTo(22).Within(1));Assert.That(paint.worldBound.height,Is.EqualTo(22).Within(1));
            Assert.That(radio.labelElement.worldBound.xMin-paint.worldBound.xMax,Is.EqualTo(9).Within(1),"Source circle precedes its label.");
            using(var click=PointerUpEvent.GetPooled(new Event{type=EventType.MouseUp,button=0})){click.target=card;card.SendEvent(click);}
            Assert.That(source.Actions.Count(a=>a.Kind==GameActionKind.SelectUpgrade),Is.EqualTo(1));
            Assert.That(source.Actions.Last().Value,Is.EqualTo((int)UpgradeFlags.Training));Assert.That(flow.Actions,Is.Empty,"Selection must not pay or advance.");
            source.Publish(Data(GamePage.Menu));yield return null;
            radio.SetValueWithoutNotify(false);
            using(var retired=PointerUpEvent.GetPooled(new Event{type=EventType.MouseUp,button=0})){retired.target=card;card.SendEvent(retired);}
            Assert.That(radio.value,Is.False,"Disposed choice paint must release its whole-card callback.");Assert.That(radio.Q("html-radio-paint"),Is.Null);
            Assert.That(source.Actions.Count(a=>a.Kind==GameActionKind.SelectUpgrade),Is.EqualTo(1));
        }
        [UnityTest] public IEnumerator G4_UI_001_UpgradeSelectionIsNotPaymentAndOwnedOrUnaffordableChoicesCannotConfirm()
        {
            source.Publish(Data(GamePage.Upgrades,selected:UpgradeFlags.SharpKnife,owned:UpgradeFlags.PowerfulBurner));Create();yield return null;
            Assert.That(Root.Q<Label>("campaign-summary").text,Does.Contain("одного"));
            Assert.That(Root.Q<Label>("campaign-detail").text,Does.Contain("14"));
            int commands=source.Actions.Count;Submit(Root.Q<RadioButton>("upgrade-2"));Assert.That(source.Actions.Count,Is.EqualTo(commands));
            Submit(Root.Q<RadioButton>("upgrade-8"));Assert.That(source.Actions.Last().Kind,Is.EqualTo(GameActionKind.SelectUpgrade));Assert.That(source.Actions.Last().Value,Is.EqualTo(8));
            Assert.That(flow.Actions,Is.Empty);Assert.That(source.Snapshot.Shift.Money,Is.EqualTo(74));
            source.Publish(Data(GamePage.Upgrades,selected:UpgradeFlags.Training,allowed:false,owned:UpgradeFlags.PowerfulBurner));yield return null;
            Submit(Root.Q<Button>("confirm-advance"));Assert.That(flow.Actions,Is.Empty);
            source.Publish(Data(GamePage.Upgrades,selected:UpgradeFlags.Assembly,owned:UpgradeFlags.PowerfulBurner));yield return null;
            var before=source.Snapshot;Submit(Root.Q<Button>("confirm-advance"));yield return null;
            Assert.That(flow.Actions.Single().Kind,Is.EqualTo(GameActionKind.ConfirmAdvance));Assert.That(source.Snapshot,Is.SameAs(before));
        }
        [UnityTest] public IEnumerator CampaignPreviewsFollowTheThreeApprovedHtmlSources()
        {
            source.Publish(Data(GamePage.Campaign));Create();yield return null;
            for(int number=1;number<=ShiftDefinition.Count;number++)
            {
                var image=Root.Q<Image>("campaign-art-"+number);Assert.That(image,Is.Not.Null);
                string resource=number==1?"CampaignFirst":number==2?"HomePreview":"CampaignLayout";
                Assert.That(image.sprite.texture,Is.SameAs(Resources.Load<Texture2D>("UIReference/"+resource)),"Campaign preview "+number);
                Assert.That(image.scaleMode,Is.EqualTo(ScaleMode.ScaleAndCrop));
            }
        }
        [UnityTest] public IEnumerator CampaignExtension_AllEightCardsAndCurrentFinaleAreReachable()
        {
            foreach(var size in new[]{new Vector2Int(1280,720),new Vector2Int(1920,1080),new Vector2Int(800,600)})
            {
                panel?.Dispose();settings.targetTexture=null;if(headerTarget!=null){headerTarget.Release();UnityEngine.Object.Destroy(headerTarget);}
                headerTarget=new RenderTexture(size.x,size.y,24);headerTarget.Create();settings.targetTexture=headerTarget;
                var fit=new ViewportUiScale(settings);fit.Refresh();source.Publish(Data(GamePage.Campaign,campaignShift:8,includeResult:false));Create();
                for(int frame=0;frame<5;frame++)yield return null;
                Assert.That(Root.Query(className:"illustrated-campaign").ToList().Count,Is.EqualTo(8));
                var last=Root.Q<Button>("campaign-continue-8");Assert.That(last,Is.Not.Null);
                var scroll=Root.Q<ScrollView>("campaign-scroll");Assert.That(scroll,Is.Not.Null);Assert.That(scroll.contentViewport.worldBound.height,Is.GreaterThan(200));
                scroll.ScrollTo(last);for(int frame=0;frame<4;frame++)yield return null;
                Assert.That(scroll.contentViewport.worldBound.Contains(last.worldBound.center),Is.True,"Final shift is reachable at "+size);
                var picked=Root.panel.Pick(last.worldBound.center);Assert.That(picked==last||last.Contains(picked),Is.True,"Final card hit-test at "+size);
                var previous=RenderTexture.active;RenderTexture.active=headerTarget;var image=new Texture2D(size.x,size.y,TextureFormat.RGBA32,false);
                image.ReadPixels(new Rect(0,0,size.x,size.y),0,0);image.Apply();RenderTexture.active=previous;
                System.IO.Directory.CreateDirectory("../outputs/CAMPAIGN-EXTENSION-QA");System.IO.File.WriteAllBytes("../outputs/CAMPAIGN-EXTENSION-QA/campaign-map-"+size.x+"x"+size.y+".png",image.EncodeToPNG());UnityEngine.Object.Destroy(image);
                Submit(last);Assert.That(source.Actions.Last().Kind,Is.EqualTo(GameActionKind.Navigate));
            }
        }
        [UnityTest] public IEnumerator G4_UI_002_NoSaveRequiresASeparateConfirmAndValidatedBackupRemainsAnExplicitAction()
        {
            source.Publish(Data(GamePage.Recovery,status:CampaignSaveStatus.RecoveryOffered,hasBackup:true));Create();yield return null;
            Assert.That(Root.Q<Button>("restore-backup"),Is.Not.Null);Assert.That(flow.Actions,Is.Empty);
            Submit(Root.Q<Button>("recovery-volatile"));yield return null;Assert.That(flow.Actions,Is.Empty);
            Submit(Root.Q<Button>("volatile-cancel"));yield return null;Assert.That(flow.Actions,Is.Empty);
            Submit(Root.Q<Button>("recovery-volatile"));yield return null;Submit(Root.Q<Button>("volatile-confirm"));yield return null;
            Assert.That(flow.Actions.Count(a=>a.Kind==GameActionKind.AcceptNoSave),Is.EqualTo(1));
            source.Publish(Data(GamePage.Campaign));yield return null;
            source.Publish(Data(GamePage.Recovery,status:CampaignSaveStatus.Volatile,hasBackup:true));yield return null;
            Submit(Root.Q<Button>("restore-backup"));yield return null;
            Assert.That(flow.Actions.Count(a=>a.Kind==GameActionKind.RestoreBackup),Is.EqualTo(1));
        }
        [UnityTest] public IEnumerator G4_UI_003_NoSaveWarningRemainsVisibleAcrossEveryPageAndWhileASeparateSaveJobIsPending()
        {
            headerTarget=new RenderTexture(1366,768,24);headerTarget.Create();settings.targetTexture=headerTarget;
            source.Publish(Data(GamePage.Menu,status:CampaignSaveStatus.Volatile));Create();yield return null;yield return null;
            foreach(var page in new[]{GamePage.MainMenu,GamePage.Menu,GamePage.Shopping,GamePage.Kitchen,GamePage.Service,GamePage.Results,GamePage.Upgrades,GamePage.Campaign,GamePage.Recovery})
            {
                source.Publish(Data(page,status:CampaignSaveStatus.Volatile));yield return null;yield return null;
                Assert.That(Root.Q<Label>("save-status").text,Does.Contain("БЕЗ СОХРАНЕНИЯ"),page.ToString());AssertVisibleNoSaveWarning(page.ToString());
            }
            source.Publish(Data(GamePage.Kitchen,status:CampaignSaveStatus.Busy,volatileMode:true));yield return null;yield return null;
            Assert.That(panel.Loading.IsRunning,Is.True);Assert.That(Root.Q<Label>("save-status").text,Does.Contain("БЕЗ СОХРАНЕНИЯ"));AssertVisibleNoSaveWarning("Busy no-save loader");
            source.Publish(Data(GamePage.Kitchen,status:CampaignSaveStatus.Volatile));flow.Pending.SetResult(new CommandResult(FailureCode.None));yield return null;yield return null;
            Assert.That(panel.Loading.IsVisible,Is.False);Assert.That(Root.Q<Label>("save-status").text,Does.Contain("БЕЗ СОХРАНЕНИЯ"));AssertVisibleNoSaveWarning("After no-save operation");
        }
        [UnityTest] public IEnumerator G4_UI_004_TutorialBlocksEscapeAndUsesExplicitActionsWithoutClearingOtherPauseReasons()
        {
            EquipmentViewport();source.Publish(Data(GamePage.Kitchen,tutorial:TutorialStep.PlaceStation,tutorialVisible:true,pause:PauseReason.Manual|PauseReason.Focus));Create();for(int i=0;i<5;i++)yield return null;Assert.That(Root.Q("preparation-mentor"),Is.Not.Null);Assert.That(Root.Q("preparation-mentor").Contains(Root.Q("tutorial-skip")),Is.False);CaptureMentor("mentor-preparation",new Vector2Int(1280,720));
            Assert.That(Root.Q<Button>("tutorial-close").ClassListContains("primary"),Is.True,"The shared surface must paint the source primary fill behind the light tutorial label.");
            Submit(Root.Q<Button>("tutorial-close"));yield return null;Assert.That(flow.Actions.Count(a=>a.Kind==GameActionKind.DismissTutorial),Is.EqualTo(1));
            source.Publish(Data(GamePage.Kitchen,tutorial:TutorialStep.ChooseCrew,tutorialVisible:true,pause:PauseReason.Manual|PauseReason.Focus));yield return null;
            using(var escape=KeyDownEvent.GetPooled(new Event{type=EventType.KeyDown,keyCode=KeyCode.Escape})){escape.target=Root;Root.SendEvent(escape);}yield return null;yield return null;
            Assert.That(flow.Actions.Count(a=>a.Kind==GameActionKind.DismissTutorial),Is.EqualTo(1),"Escape cannot dismiss or open unrelated screens during teaching");
            source.Publish(Data(GamePage.Kitchen,tutorial:TutorialStep.StartShift,tutorialVisible:true,pause:PauseReason.Manual|PauseReason.Focus));yield return null;
            Submit(Root.Q<Button>("tutorial-skip"));yield return null;Assert.That(flow.Actions.Count(a=>a.Kind==GameActionKind.SkipTutorial),Is.EqualTo(1));
            Assert.That(source.Snapshot.Shift.PauseReasons,Is.EqualTo(PauseReason.Manual|PauseReason.Focus));Assert.That(source.Actions.Any(a=>a.Kind==GameActionKind.Resume),Is.False);
        }
        [UnityTest] public IEnumerator FirstCrewIsReadOnlyAndSecondCrewLessonIsInline()
        {
            EquipmentViewport();source.Publish(Data(GamePage.Kitchen,richFixture:true,campaignShift:1));Create();yield return null;yield return null;
            var first=Root.Q("crew-cards").Query<Button>().ToList();Assert.That(first.Count,Is.EqualTo(2));foreach(var b in first)Assert.That(b.enabledInHierarchy,Is.False);
            source.Publish(Data(GamePage.MainMenu));yield return null;
            source.Publish(Data(GamePage.Kitchen,richFixture:true,campaignShift:2,tutorial:TutorialStep.ChooseCrew,tutorialVisible:true));yield return null;yield return null;
            Assert.That(Root.Q("crew-cards").Query<Button>().ToList().Count,Is.EqualTo(6));Assert.That(panel.Navigation.IsWorldInputBlocked,Is.False);Assert.That(Displayed(Root.Q("crew-selection-coach")),Is.True);
            Assert.That(Root.Q<Button>("chef-timur").enabledInHierarchy,Is.False,"Keep Timur during the lesson");Assert.That(Root.Q<Button>("chef-misha").enabledInHierarchy,Is.False,"Cold replacement forbidden");var pick=Root.Q<Button>("chef-anya");Assert.That(pick.enabledInHierarchy,Is.True);Submit(pick);Assert.That(flow.Actions.Last().Kind,Is.EqualTo(GameActionKind.ToggleChef));
            Assert.That(Root.Q("shell-content"),Is.Null);Assert.That(Root.Q("crew-selection-coach-portrait-frame"),Is.Not.Null);CaptureMentor("mentor-crew",new Vector2Int(1280,720));ValidateReferenceScreen(new Vector2Int(1280,720),1,GamePage.Kitchen);
        }
        [UnityTest] public IEnumerator ManualExperiment_SecondStoveLessonIsOptionalAndAcknowledges()
        {
            EquipmentViewport();source.Publish(Data(GamePage.Kitchen,richFixture:true,campaignShift:2,tutorial:TutorialStep.SecondStove,tutorialVisible:true));Create();yield return null;yield return null;
            Assert.That(Root.Q<Label>("tutorial-text").text,Does.Contain("Вторая плита"));Assert.That(Root.Q<Label>("tutorial-text").text,Does.Contain("необязательно"));
            var button=Root.Q<Button>("tutorial-close");Assert.That(button.enabledInHierarchy,Is.True);CaptureMentor("mentor-second-stove",new Vector2Int(1280,720));Submit(button);yield return null;
            Assert.That(flow.Actions.Count(a=>a.Kind==GameActionKind.DismissTutorial),Is.EqualTo(1));Assert.That(flow.Actions.Any(a=>a.Kind==GameActionKind.BuyEquipment),Is.False);
        }
        [UnityTest] public IEnumerator G4_UI_005_RemovedRadioAndRecoveryControlsCannotSendAfterBeingReattachedToANewPage()
        {
            source.Publish(Data(GamePage.Upgrades));Create();var radio=Root.Q<RadioButton>("upgrade-8");
            source.Publish(Data(GamePage.Recovery,status:CampaignSaveStatus.RecoveryOffered,hasBackup:true));yield return null;
            radio.RemoveFromHierarchy();Root.Add(radio);radio.SetEnabled(true);Assert.That(radio.panel,Is.Not.Null);int count=source.Actions.Count;Submit(radio);Assert.That(source.Actions.Count,Is.EqualTo(count));
            var restore=Root.Q<Button>("restore-backup");source.Publish(Data(GamePage.Campaign));yield return null;
            restore.RemoveFromHierarchy();Root.Add(restore);restore.SetEnabled(true);Assert.That(restore.panel,Is.Not.Null);Submit(restore);yield return null;Assert.That(flow.Actions,Is.Empty);
        }
        [UnityTest] public IEnumerator CampaignResumesOnlyTheCurrentAvailableShift()
        {
            source.Publish(Data(GamePage.Campaign,includeResult:false));Create();yield return null;
            var resume=Root.Q<Button>("campaign-continue-1");Assert.That(resume,Is.Not.Null);
            Assert.That(resume.style.backgroundImage.value.sprite,Is.Null,"A card hit target must not acquire the generic campaign/chart icon.");
            Assert.That(Root.Query<Button>(className:"campaign-hit").ToList().Count,Is.EqualTo(1));
            Submit(resume);yield return null;
            Assert.That(source.Actions.Single().Kind,Is.EqualTo(GameActionKind.Navigate));
            Assert.That(source.Actions.Single().Page,Is.EqualTo(source.Snapshot.ContinuePage));
        }
        [UnityTest] public IEnumerator G4_UI_006_CampaignCardsAndFinalResultFollowTheCatalog()
        {
            source.Publish(Data(GamePage.Campaign,complete:true));Create();yield return null;
            var shifts=source.Snapshot.Campaign.Shifts;
            Assert.That(Root.Query<Label>(className:"campaign-number").ToList().Select(label=>label.text),Is.EqualTo(shifts.Select(s=>s.Number.ToString())));
            Assert.That(Root.Query<VisualElement>(className:"illustrated-campaign").ToList().Count,Is.EqualTo(shifts.Count));
            source.Publish(Data(GamePage.Results,complete:true));yield return null;
            Assert.That(Text(),Does.Contain("Кампания завершена"));AssertDeliveredResult(14,14);
            Assert.That(Root.Q<Button>("open-upgrades"),Is.Null);Assert.That(Root.Q<Button>("confirm-advance"),Is.Null);
            Assert.That(Root.Q<Button>("retry-shift"),Is.Not.Null);
            source.Publish(Data(GamePage.MainMenu,complete:true,shiftMoney:220));yield return null;
            Assert.That(source.Snapshot.Shift.Money,Is.EqualTo(220),"The preparation checkpoint intentionally differs from the accepted result.");
            AssertAcceptedWallet(74,"Main menu must use the accepted result wallet, not the preparation checkpoint.");
            source.Publish(Data(GamePage.Results,complete:true,shiftMoney:220));yield return null;
            AssertAcceptedWallet(74,"Results wallet and semantic coin");AssertDeliveredResult(14,14);
        }
        [UnityTest] public IEnumerator G4_UI_007_AResultThatFinishesSavingOnTheSamePageRebuildsItsReportAndBindingsOnce()
        {
            source.Publish(Data(GamePage.Results,includeResult:false));Create();yield return null;
            Assert.That(Text(),Does.Contain("Сохраняем итог смены"));Assert.That(Root.Q<Button>("retry-shift"),Is.Null);
            source.Publish(Data(GamePage.Results));yield return null;
            AssertDeliveredResult(6,6);Submit(Root.Q<Button>("retry-shift"));yield return null;
            Assert.That(flow.Actions.Count(a=>a.Kind==GameActionKind.RetryCampaign),Is.EqualTo(1));
        }
        [UnityTest] public IEnumerator G4_UI_008_DisposeDuringARealLoaderPreventsLatePortCompletionFromTouchingTheReplacement()
        {
            source.Publish(Data(GamePage.Upgrades));flow.Hold=true;Create();Submit(Root.Q<Button>("confirm-advance"));
            Assert.That(panel.Loading.IsRunning,Is.True);Assert.That(flow.Token.CanBeCanceled,Is.True);
            panel.Dispose();Assert.That(flow.Token.IsCancellationRequested,Is.True);flow.Pending.SetResult(new CommandResult(FailureCode.None));yield return null;yield return null;
            Assert.That(source.Subscriptions,Is.Zero);Assert.That(flow.Actions.Count,Is.EqualTo(1));
        }
        [UnityTest] public IEnumerator G4_UI_009_RealHeaderLabelsStayInsideTheHeaderAndNeverOverlapAtTargetResolutionsAndUiScales()
        {
            source.Publish(Data(GamePage.MainMenu));Create();
            foreach(var size in new[]{new Vector2Int(1366,768),new Vector2Int(1280,720),new Vector2Int(1920,1080)})
            {
                settings.targetTexture=null;if(headerTarget!=null){headerTarget.Release();UnityEngine.Object.Destroy(headerTarget);}
                headerTarget=new RenderTexture(size.x,size.y,24);headerTarget.Create();settings.targetTexture=headerTarget;
                Vector2 basePanelSize=default;
                foreach(float uiScale in new[]{1f,1.05f})
                {
                    settings.scale=uiScale;
                    foreach(var page in new[]{GamePage.MainMenu,GamePage.Kitchen,GamePage.Service})
                    {
                        source.Publish(Data(page,campaignTitle:"Ограниченная поставка",campaignCondition:"Можно купить не более 5 единиц мяса за подготовку. Остатки прошлой смены доступны."));
                        yield return null;yield return null;
                        string context=size+" scale="+uiScale+" page="+page;
                    if(page==GamePage.Service)
                    {
                        Assert.That(Root.Q<Label>("service-money"),Is.Null,context+" budget omitted during service");
                        Assert.That(Root.Q<Label>("service-delivered").text,Is.EqualTo(source.Snapshot.Shift.OnTimeDelivered+"/"+source.Snapshot.Shift.Goal),context+" delivered counter retains the real goal");
                        Assert.That(Root.Q<Label>("service-lost").text,Is.EqualTo(source.Snapshot.Shift.Lost.ToString()),context+" separate lost counter");
                    }
                        var canvas=Root.panel.visualTree.worldBound;
                        Assert.That(canvas.width,Is.GreaterThan(0),context+" target canvas width");Assert.That(canvas.height,Is.GreaterThan(0),context+" target canvas height");
                        Assert.That(Root.worldBound.width,Is.EqualTo(canvas.width).Within(2),context+" document must fill its actual target canvas.");
                        Assert.That(Root.worldBound.height,Is.EqualTo(canvas.height).Within(2),context+" document must fill its actual target canvas.");
                        Assert.That(canvas.width/canvas.height,Is.EqualTo((float)size.x/size.y).Within(.01f),context+" target aspect");
                        if(uiScale==1f)basePanelSize=canvas.size;
                        else {Assert.That(canvas.width,Is.EqualTo(basePanelSize.x/uiScale).Within(2),context+" actual UI scale width");Assert.That(canvas.height,Is.EqualTo(basePanelSize.y/uiScale).Within(2),context+" actual UI scale height");}
                        var screen=Root.Q("game-screen");var header=Root.Q(className:"game-header");var body=Root.Q(className:"game-body");
                        if(page==GamePage.MainMenu)
                        {
                            Assert.That(Displayed(header),Is.False,context+" approved Home has no universal header");
                            var homeActions=new[]{"new-game","continue-game","campaign-progress","home-settings"}.Select(id=>Root.Q<Button>(id)).ToArray();
                            foreach(var button in homeActions){Assert.That(button,Is.Not.Null,context);Assert.That(Displayed(button),Is.True,context+" Home action "+button.name);Contained(button.worldBound,screen.worldBound,context+" Home action "+button.name);}
                            for(int i=0;i<homeActions.Length;i++)for(int j=i+1;j<homeActions.Length;j++)
                                Assert.That(homeActions[i].worldBound.Overlaps(homeActions[j].worldBound),Is.False,context+" distinct Home actions");
                            continue;
                        }
                        Assert.That(Displayed(header),Is.True,context+" kitchen/service header");
                        var labels=new[]{Root.Q<Label>("eyebrow"),Root.Q<Label>("page-title")}.Where(Displayed).ToArray();
                        Assert.That(labels.Length,page==GamePage.Service?Is.EqualTo(0):Is.GreaterThan(0),context+" service uses counters rather than a title");
                        foreach(var label in labels)
                        {
                            Assert.That(label.worldBound.height,Is.GreaterThan(0),context+" "+label.name);
                            Contained(label.worldBound,header.worldBound,context+" "+label.name+"/header");Contained(label.worldBound,screen.worldBound,context+" "+label.name+"/screen");
                        }
                        if(labels.Length==2)Assert.That(labels[0].worldBound.yMax,Is.LessThanOrEqualTo(labels[1].worldBound.yMin+.5f),context+" eyebrow/title overlap");
                        var conditions=screen.Query<Label>().ToList().Where(label=>Displayed(label)&&label.text==source.Snapshot.Campaign.Condition).ToArray();
                        Assert.That(conditions.Length,Is.GreaterThan(0),context+" actual scenario condition must remain visibly available, not erased to match a header");
                        foreach(var condition in conditions){Contained(condition.worldBound,screen.worldBound,context+" scenario condition");for(var ancestor=condition.parent;ancestor!=null&&ancestor!=screen;ancestor=ancestor.parent)Contained(condition.worldBound,ancestor.worldBound,context+" condition owner "+ancestor.name);}
                        if(page==GamePage.Service)Contained(header.worldBound,Root.Q("inspector-backdrop").worldBound,context+" toolbar/right column");
                        else Assert.That(header.worldBound.yMax,Is.LessThanOrEqualTo(body.worldBound.yMin+.5f),context+" header/body overlap");
                        var home=Root.Q<Button>("home");var settingsButton=Root.Q<Button>("settings");
                        if(Displayed(home)&&labels.Length>0)Assert.That(labels.Min(label=>label.worldBound.xMin),Is.GreaterThanOrEqualTo(home.worldBound.xMax-.5f),context+" labels/Home overlap");
                        if(Displayed(settingsButton)&&labels.Length>0)Assert.That(labels.Max(label=>label.worldBound.xMax),Is.LessThanOrEqualTo(settingsButton.worldBound.xMin+.5f),context+" labels/Settings overlap");
                    }
                }
            }
        }
        [UnityTest] public IEnumerator CampaignTerminalAndUnsavedStatesRemainVisibleAtCompactScale()
        {
            foreach(var size in new[]{new Vector2Int(1280,720),new Vector2Int(1024,768)})
            {
                settings.targetTexture=null;if(headerTarget!=null){headerTarget.Release();UnityEngine.Object.Destroy(headerTarget);}
                headerTarget=new RenderTexture(size.x,size.y,24);headerTarget.Create();settings.targetTexture=headerTarget;settings.scaleMode=PanelScaleMode.ConstantPixelSize;settings.scale=1.05f;
                foreach(var flags in new[]{(true,false),(false,true),(true,true)})
                {
                    panel?.Dispose();panel=null;source.Publish(Data(GamePage.Campaign,complete:flags.Item1,volatileMode:flags.Item2));Create();
                    yield return null;yield return null;yield return null;
                    ValidateReferenceScreen(size,1.05f,GamePage.Campaign);
                }
            }
        }
        [UnityTest] public IEnumerator CampaignEveryCardAndLastShiftRemainReachableThroughNativeScrolling()
        {
            var fit=new ViewportUiScale(settings);int lastShift=ShiftDefinition.Baseline.Last().Number;
            foreach(var size in new[]{new Vector2Int(713,718),new Vector2Int(800,600),new Vector2Int(844,390),new Vector2Int(1280,720),new Vector2Int(1920,940)})
            foreach(float scale in new[]{.9f,1.05f})
            {
                panel?.Dispose();settings.targetTexture=null;if(headerTarget!=null){headerTarget.Release();UnityEngine.Object.Destroy(headerTarget);}headerTarget=new RenderTexture(size.x,size.y,24);headerTarget.Create();settings.targetTexture=headerTarget;fit.SetPreferred(scale);
                source.Publish(Data(GamePage.Campaign,richFixture:true,campaignShift:lastShift,includeResult:false));Create();for(int frame=0;frame<4;frame++)yield return null;
                var scroll=Root.Q<ScrollView>("campaign-scroll");Contained(scroll.worldBound,Root.worldBound,"campaign viewport");
                var cards=Root.Query(className:"illustrated-campaign").ToList();Assert.That(cards.Count,Is.EqualTo(source.Snapshot.Campaign.Shifts.Count));
                foreach(var card in cards)
                {
                    scroll.ScrollTo(card);for(int frame=0;frame<3;frame++)yield return null;
                    Contained(card.worldBound,scroll.contentViewport.worldBound,"Reachable full campaign card "+card.Q<Label>(className:"campaign-number").text+" at "+size);
                }
                var resume=Root.Q<Button>("campaign-continue-"+lastShift);var hit=Root.panel.Pick(resume.worldBound.center);Assert.That(hit==resume||resume.Contains(hit),Is.True,"Last shift is clickable after scrolling.");
                int count=source.Actions.Count;Submit(resume);Assert.That(source.Actions.Count,Is.EqualTo(count+1));Assert.That(source.Actions.Last().Kind,Is.EqualTo(GameActionKind.Navigate));Assert.That(source.Actions.Last().Page,Is.EqualTo(source.Snapshot.ContinuePage));
                System.IO.Directory.CreateDirectory("../outputs/UI-REGRESSION-QA");
                if(scale==1.05f)CaptureTo("../outputs/UI-REGRESSION-QA/campaign-last-"+size.x+"x"+size.y+".png",size);
                scroll.verticalScroller.value=0;for(int frame=0;frame<3;frame++)yield return null;Contained(cards[0].worldBound,scroll.contentViewport.worldBound,"Can scroll back to the first shift");
            }
        }
        private void CaptureTo(string path,Vector2Int size)
        {
            var previous=RenderTexture.active;RenderTexture.active=headerTarget;var image=new Texture2D(size.x,size.y,TextureFormat.RGBA32,false);image.ReadPixels(new Rect(0,0,size.x,size.y),0,0);image.Apply();RenderTexture.active=previous;System.IO.File.WriteAllBytes(path,image.EncodeToPNG());UnityEngine.Object.Destroy(image);
        }
        [UnityTest] public IEnumerator G4_UI_010_AllIllustratedScreensRespectViewportAndApprovedScrollRegions()
        {
            source.Publish(Data(GamePage.MainMenu));Create();var failures=new List<string>();
            foreach(var size in new[]{new Vector2Int(1366,768),new Vector2Int(1920,1080),new Vector2Int(1280,720),new Vector2Int(1058,844),new Vector2Int(1024,768)})
            {
                settings.targetTexture=null;if(headerTarget!=null){headerTarget.Release();UnityEngine.Object.Destroy(headerTarget);}
                headerTarget=new RenderTexture(size.x,size.y,24);headerTarget.Create();settings.targetTexture=headerTarget;
                foreach(float uiScale in new[]{.9f,1f,1.05f})
                foreach(var page in new[]{GamePage.MainMenu,GamePage.Menu,GamePage.Shopping,GamePage.Kitchen,GamePage.Service,GamePage.Results,GamePage.Upgrades,GamePage.Campaign})
                {
                    settings.scale=uiScale;source.Publish(Data(page,richFixture:true));yield return null;yield return null;
                    try { ValidateReferenceScreen(size,uiScale,page); }
                    catch(AssertionException failure){failures.Add(size+" scale="+uiScale+" page="+page+" :: "+failure.Message);}
                }
            }
            Assert.That(failures,Is.Empty,string.Join("\n\n",failures));
        }
        private void ValidateReferenceScreen(Vector2Int size,float uiScale,GamePage page)
        {
                    string context=size+" scale="+uiScale+" page="+page;var screen=Root.Q("game-screen");
                    bool ApprovedScroll(ScrollView scroll)=>scroll.name=="result-report-scroll"||scroll.name=="campaign-scroll"||scroll.name=="order-scroll"||scroll.name=="selection-scroll";
                    bool ScrollingReport(VisualElement element)
                    {for(var owner=element.parent;owner!=null&&owner!=screen;owner=owner.parent)if(owner is ScrollView scroll&&ApprovedScroll(scroll))return true;return false;}
                    bool ScrollBoundary(VisualElement owner)=>owner is ScrollView scroll&&ApprovedScroll(scroll)||screen.Query<ScrollView>().ToList().Any(s=>ApprovedScroll(s)&&owner==s.contentViewport);
                    // Pressed buttons intentionally translate 2px. Owner layout uses the resting box;
                    // screen containment and overlap checks still use the actual painted bounds.
                    Rect LayoutBounds(VisualElement element)=>element.parent.LocalToWorld(element.layout);
                    Rect VisibleBounds(VisualElement element)
                    {
                        var box=element.worldBound;
                        for(var owner=element.parent;owner!=null;owner=owner.parent)if(owner is ScrollView view)
                        {var clip=view.contentViewport.worldBound;float x=Mathf.Max(box.xMin,clip.xMin),y=Mathf.Max(box.yMin,clip.yMin);box=Rect.MinMaxRect(x,y,Mathf.Max(x,Mathf.Min(box.xMax,clip.xMax)),Mathf.Max(y,Mathf.Min(box.yMax,clip.yMax)));}
                        return box;
                    }
                    Assert.That(screen.worldBound.height,Is.GreaterThan(0),context);Contained(screen.worldBound,Root.worldBound,context+" screen");
                    AssertPlanningInformation(screen,page,context);
                    if(page==GamePage.Results)
                    {
                        var previousNotice=screen.Query<Label>(className:"notice").ToList().SingleOrDefault(label=>label.text!=null&&label.text.StartsWith("Прошлая попытка:",StringComparison.Ordinal));
                        Assert.That(previousNotice,Is.Not.Null,context+" retry comparison notice");Assert.That(Displayed(previousNotice),Is.True,context+" retry comparison must remain visible");
                        Assert.That(previousNotice.text,Does.Contain("6"));Assert.That(previousNotice.text,Does.Contain("224"));
                    }
                    if(page==GamePage.Menu)
                    {
                        foreach(var step in new[]{GamePage.Menu,GamePage.Shopping,GamePage.Kitchen})
                        {
                            var tab=screen.Q<Button>("step-"+step);var badge=tab.Q<Label>("step-"+step+"-number");
                            Assert.That(badge,Is.Not.Null,context+" shared numbered preparation step "+step);
                            Assert.That(badge.pickingMode,Is.EqualTo(PickingMode.Ignore),"The decoration must not capture button input.");
                            Assert.That(badge.worldBound.width,Is.GreaterThanOrEqualTo(21),context+" complete step badge");
                        }
                        foreach(string id in new[]{"salad","burger","soup","sandwich","stew","cheese-salad"})
                        {
                            var operations=screen.Q("recipe-operations-"+id);Assert.That(operations,Is.Not.Null,context+" typed operation row "+id);
                            Assert.That(operations.Query<Image>().ToList().Count,Is.EqualTo(3),context+" three station columns "+id);
                        }
                        CollectionAssert.AreEqual(new[]{"7с","Безплиты","3с"},screen.Q("recipe-operations-salad").Query<Label>().ToList().Select(label=>label.text.Replace(" ","").Replace("\u00a0","")),context+" salad timings");
                        CollectionAssert.AreEqual(new[]{"3с","10с","4с"},screen.Q("recipe-operations-burger").Query<Label>().ToList().Select(label=>label.text.Replace(" ","").Replace("\u00a0","")),context+" burger timings");
                    }
                    var controls=screen.Query<VisualElement>().ToList().Where(e=>(e is Button||e is IntegerField||e is RadioButton||e is DropdownField)&&Displayed(e)).ToArray();
                    Assert.That(controls.Length,Is.GreaterThan(0),context+" real interactive controls");
                    foreach(var control in controls)
                    {
                        Assert.That(control.worldBound.width,Is.GreaterThan(0),context+" "+control.name);Assert.That(control.worldBound.height,Is.GreaterThan(0),context+" "+control.name);
                        if(!ScrollingReport(control))Contained(control.worldBound,screen.worldBound,context+" control "+control.name);
                        for(var ancestor=control.parent;ancestor!=null&&ancestor!=screen;ancestor=ancestor.parent)
                        {
                            if(ScrollBoundary(ancestor))break;
                            Contained(LayoutBounds(control),ancestor.worldBound,context+" control outside owner "+control.name+" / "+ancestor.name);
                        }
                    }
                    for(int i=0;i<controls.Length;i++)for(int j=i+1;j<controls.Length;j++)
                    {
                        if(controls[i].Contains(controls[j])||controls[j].Contains(controls[i]))continue;
                        var a=VisibleBounds(controls[i]);var b=VisibleBounds(controls[j]);
                        float overlapX=Mathf.Min(a.xMax,b.xMax)-Mathf.Max(a.xMin,b.xMin),overlapY=Mathf.Min(a.yMax,b.yMax)-Mathf.Max(a.yMin,b.yMin);
                        Assert.That(overlapX<=.5f||overlapY<=.5f,Is.True,context+" overlapping controls "+controls[i].name+" / "+controls[j].name);
                    }
                    var images=screen.Query<Image>().ToList().Where(Displayed).ToArray();
                    Assert.That(images.Length,Is.GreaterThan(0),context+" illustrated screen must render real artwork");
                    foreach(var image in images){Assert.That(image.sprite!=null||image.image!=null,Is.True,context+" empty image "+image.name);if(!ScrollingReport(image))Contained(image.worldBound,screen.worldBound,context+" artwork "+image.name);}
                    foreach(var bar in screen.Query<ProgressBar>().ToList().Where(Displayed))
                    {
                        Assert.That(bar.value,Is.InRange(0f,100f),context+" progress value "+bar.name);
                        Assert.That(bar.worldBound.width,Is.GreaterThan(0),context+" outer progress width "+bar.name);Assert.That(bar.worldBound.height,Is.GreaterThan(0),context+" outer progress height "+bar.name);
                        var background=bar.Q(className:AbstractProgressBar.backgroundUssClassName);var fill=bar.Q(className:AbstractProgressBar.progressUssClassName);var container=bar.Q(className:AbstractProgressBar.containerUssClassName);
                        Assert.That(background,Is.Not.Null);Assert.That(fill,Is.Not.Null);Assert.That(container,Is.Not.Null);
                        Contained(container.worldBound,bar.worldBound,context+" progress container "+bar.name);
                        Contained(background.worldBound,bar.worldBound,context+" progress background "+bar.name);
                        Contained(fill.worldBound,bar.worldBound,context+" progress fill "+bar.name);
                        Assert.That(background.worldBound.width,Is.GreaterThan(0));Assert.That(background.worldBound.height,Is.GreaterThan(0));
                        if(bar.value>0){Assert.That(fill.worldBound.width,Is.GreaterThan(0),context+" nonzero progress must be visible "+bar.name);Assert.That(fill.worldBound.height,Is.GreaterThan(0),context+" nonzero progress height "+bar.name);}
                        for(var ancestor=bar.parent;ancestor!=null&&ancestor!=screen;ancestor=ancestor.parent)
                        {
                            if(ScrollBoundary(ancestor))break;
                            Contained(background.worldBound,ancestor.worldBound,context+" progress background outside owner "+bar.name+" / "+ancestor.name);
                            Contained(fill.worldBound,ancestor.worldBound,context+" progress fill outside owner "+bar.name+" / "+ancestor.name);
                        }
                    }
                    foreach(var label in screen.Query<TextElement>().ToList().Where(e=>(e is Label||e is Button)&&Displayed(e)&&!string.IsNullOrEmpty(e.text)))
                    {
                        if(!ScrollingReport(label))Contained(label.worldBound,screen.worldBound,context+" text "+label.name+" "+label.text);
                        Assert.That(label.contentRect.width,Is.GreaterThan(0),context+" text has usable width: "+label.name+" "+label.text);
                        float pixel=Root.panel.visualTree.worldBound.width/settings.targetTexture.width;
                        var natural=label.MeasureTextSize(label.text,0,VisualElement.MeasureMode.Undefined,0,VisualElement.MeasureMode.Undefined);
                        if(label.resolvedStyle.whiteSpace==WhiteSpace.Normal)
                        {
                            float measuredWidth=label.contentRect.width;
                            // Unity's TextElement permits one physical pixel when measured
                            // text and the final pixel-aligned content rectangle differ.
                            // Only a naturally single-line string within that rounding
                            // distance qualifies; real wrapped paragraphs/tags stay strict.
                            if(!label.text.Contains("\n")&&natural.x<=measuredWidth+pixel)measuredWidth+=pixel;
                            var intrinsic=label.MeasureTextSize(label.text,measuredWidth,VisualElement.MeasureMode.Exactly,0,VisualElement.MeasureMode.Undefined);
                            Assert.That(intrinsic.y,Is.LessThanOrEqualTo(label.contentRect.height+1.5f),context+" intrinsic text is clipped inside its own box: "+label.name+" "+label.text);
                        }
                        else
                        {
                            Assert.That(natural.x,Is.LessThanOrEqualTo(label.contentRect.width+pixel),context+" NoWrap text is clipped horizontally: "+label.name+" "+label.text);
                            Assert.That(natural.y,Is.LessThanOrEqualTo(label.contentRect.height+1.5f),context+" NoWrap text is clipped vertically: "+label.name+" "+label.text);
                        }
                        for(var ancestor=label.parent;ancestor!=null&&ancestor!=screen;ancestor=ancestor.parent)
                        {
                            if(ScrollBoundary(ancestor))break;
                            Contained(LayoutBounds(label),ancestor.worldBound,context+" text outside owner "+label.name+" ["+label.text+"] / "+ancestor.name);
                        }
                    }
                    foreach(var scroll in screen.Query<ScrollView>().ToList().Where(Displayed))
                    {
                        Contained(scroll.worldBound,screen.worldBound,context+" scroll viewport "+scroll.name);
                        if(!ApprovedScroll(scroll))Assert.That(scroll.contentContainer.worldBound.height,Is.LessThanOrEqualTo(scroll.contentViewport.worldBound.height+.5f),context+" must not require vertical scrolling: "+scroll.name);
                        Assert.That(scroll.contentContainer.worldBound.width,Is.LessThanOrEqualTo(scroll.contentViewport.worldBound.width+.5f),context+" must not require horizontal scrolling: "+scroll.name);
                    }
        }
        private void AssertDeliveredResult(int delivered,int goal)
        {
            var row=Root.Q("result-delivered");Assert.That(row,Is.Not.Null,"Total delivery must be separate from the on-time goal.");
            Assert.That(row.Q<Label>(className:"finance-name").text,Is.EqualTo("Всего выдано до закрытия"));
            Assert.That(row.Q<Label>(className:"finance-value").text,Is.EqualTo(delivered.ToString()));
            Assert.That(Root.Q("result-on-time").Q<Label>("finance-value").text,Does.EndWith(" / "+goal));
        }
        [UnityTest] public IEnumerator G4_UI_013_ResizeWithoutPublishingAnotherSnapshotReflowsTheWholeOrderPanel()
        {
            settings.scaleMode=PanelScaleMode.ConstantPixelSize;settings.scale=1;
            headerTarget=new RenderTexture(1920,1080,24);headerTarget.Create();settings.targetTexture=headerTarget;
            yield return null;yield return null;
            source.Publish(Data(GamePage.Service,richFixture:true,activeCount:3));Create();yield return null;yield return null;
            var snapshot=source.Snapshot;var first=Root.Q(className:"source-order-ticket");float oldHeight=first.worldBound.height;
            settings.targetTexture=null;headerTarget.Release();UnityEngine.Object.Destroy(headerTarget);
            headerTarget=new RenderTexture(1280,720,24);headerTarget.Create();settings.targetTexture=headerTarget;
            yield return null;yield return null;yield return null;
            Assert.That(source.Snapshot,Is.SameAs(snapshot),"A paused resize must not depend on another simulation tick.");
            Assert.That(first.worldBound.height,Is.EqualTo(oldHeight).Within(1),"One compact card keeps its height across these viewports.");
            ValidateReferenceScreen(new Vector2Int(1280,720),1,GamePage.Service);
        }
        [UnityTest] public IEnumerator CompactTicketsKeepKitchenStableAndAssignThroughInlineChef()
        {
            headerTarget=new RenderTexture(1280,720,24);headerTarget.Create();settings.targetTexture=headerTarget;settings.scaleMode=PanelScaleMode.ConstantPixelSize;settings.scale=1.05f;
            source.Publish(Data(GamePage.Service,richFixture:true,activeCount:4));Create();yield return null;yield return null;yield return null;
            Assert.That(Root.Q("order-list").ClassListContains("compact-orders"),Is.True);
            var rows=Root.Query(className:"source-order-ticket").ToList();
            Assert.That(rows.Count,Is.EqualTo(4));
            for(int i=0;i<rows.Count;i++){Assert.That(rows[i].worldBound.height,Is.LessThan(90));Assert.That(rows[i].worldBound.x,Is.EqualTo(rows[0].worldBound.x).Within(1));if(i>0)Assert.That(rows[i].worldBound.yMin,Is.GreaterThanOrEqualTo(rows[i-1].worldBound.yMax));}
            Assert.That(rows[0].Q<Button>().parent.ClassListContains("order-head"),Is.True);
            var unchangedMenu=source.Snapshot.DraftMenu.ToArray();var stableKitchen=Root.Q("world-area").worldBound;var stablePanel=Root.Q("inspector-backdrop").worldBound;
            var previousTexture=RenderTexture.active;RenderTexture.active=headerTarget;var capture=new Texture2D(1280,720,TextureFormat.RGBA32,false);capture.ReadPixels(new Rect(0,0,1280,720),0,0);capture.Apply();RenderTexture.active=previousTexture;System.IO.Directory.CreateDirectory("../outputs/DECISION-LEVER-STUDY/ui-checks");System.IO.File.WriteAllBytes("../outputs/DECISION-LEVER-STUDY/ui-checks/orders-4.png",capture.EncodeToPNG());UnityEngine.Object.Destroy(capture);
            source.Publish(Data(GamePage.Service,richFixture:true,activeCount:3,draftMenu:unchangedMenu,includeResult:false));yield return null;yield return null;
            Assert.That(Root.Q<Button>("priority-1").parent.ClassListContains("order-head"),Is.True);Assert.That(Root.Q("world-area").worldBound.width,Is.EqualTo(stableKitchen.width).Within(1));Assert.That(Root.Q("inspector-backdrop").worldBound.width,Is.EqualTo(stablePanel.width).Within(1));
            source.Publish(Data(GamePage.Service,richFixture:true,activeCount:6,draftMenu:unchangedMenu,includeResult:false));yield return null;yield return null;
            var compactButton=Root.Q<Button>("priority-1");Assert.That(compactButton.parent.ClassListContains("order-head"),Is.True);int sent=source.Actions.Count;Submit(compactButton);yield return null;Assert.That(source.Actions.Count,Is.EqualTo(sent),"Choosing a ticket is local UI state, not an assignment command.");Submit(Root.Q<Button>("assign-1-timur"));Assert.That(source.Actions.Count,Is.EqualTo(sent+1));Assert.That(source.Actions.Last().Kind,Is.EqualTo(GameActionKind.AssignOrder));yield return new WaitForSecondsRealtime(.2f);


            Assert.That(Root.Q("station-callout"),Is.Not.Null);
            var percent=Root.Q<ProgressBar>("station-progress");
            Assert.That(percent.value,Is.EqualTo(50));Assert.That(percent.worldBound.width,Is.LessThanOrEqualTo(100));Assert.That(percent.worldBound.height,Is.LessThanOrEqualTo(14));Assert.That(Displayed(percent),Is.True,"The station percentage must remain visible after the source callout composition.");
            ValidateReferenceScreen(new Vector2Int(1280,720),1.05f,GamePage.Service);
        }
        [UnityTest] public IEnumerator OrderCountNeverChangesKitchenWidthOrCompactTemplate()
        {
            headerTarget=new RenderTexture(1280,720,24);headerTarget.Create();settings.targetTexture=headerTarget;settings.scaleMode=PanelScaleMode.ConstantPixelSize;settings.scale=1;
            source.Publish(Data(GamePage.Service,richFixture:true,activeCount:1));Create();yield return null;yield return null;
            float kitchen=Root.Q("world-area").worldBound.width,panel=Root.Q("inspector-backdrop").worldBound.width;
            foreach(int count in new[]{3,4,9,1})
            {
                source.Publish(Data(GamePage.Service,richFixture:true,activeCount:count,draftMenu:new[]{"salad","burger","soup"}));yield return null;yield return null;
                Assert.That(Root.Q("world-area").worldBound.width,Is.EqualTo(kitchen).Within(1),"Kitchen width at "+count);
                Assert.That(Root.Q("inspector-backdrop").worldBound.width,Is.EqualTo(panel).Within(1),"Panel width at "+count);
                var rows=Root.Query(className:"source-order-ticket").ToList();Assert.That(rows.Count,Is.EqualTo(count));
                foreach(var row in rows){Assert.That(row.worldBound.width,Is.EqualTo(rows[0].worldBound.width).Within(1));Assert.That(row.Q<Button>().parent.ClassListContains("order-head"),Is.True);Assert.That(row.Q(className:"order-footer"),Is.Null);}
            }
        }
        [UnityTest] public IEnumerator G4_UI_012_LastAssignmentRemainsReachableWhenOrdersNeedScrolling()
        {
            source.Publish(Data(GamePage.Service,richFixture:true,activeCount:9,shiftMoney:481,decisions:GuidanceForecast(9)));Create();
            Assert.That(Root.Q<Label>("order-count").text,Is.EqualTo("Ожидают: 9"));
            Assert.That(Root.Query<Label>(className:"station-tag").ToList().Count(Displayed),Is.LessThanOrEqualTo(1),"Only the selected relevant station gets a scene callout; the kitchen is not covered with duplicate inspector labels.");
            foreach(var size in new[]{new Vector2Int(1366,768),new Vector2Int(1920,1080),new Vector2Int(1280,720),new Vector2Int(1058,844),new Vector2Int(1024,768)})
            {
                settings.targetTexture=null;if(headerTarget!=null){headerTarget.Release();UnityEngine.Object.Destroy(headerTarget);}
                headerTarget=new RenderTexture(size.x,size.y,24);headerTarget.Create();settings.targetTexture=headerTarget;
                foreach(float uiScale in new[]{.9f,1f,1.05f})
                {
                    settings.scale=uiScale;source.Publish(Data(GamePage.Service,richFixture:true,activeCount:9,shiftMoney:481,decisions:GuidanceForecast(9)));yield return new WaitForSecondsRealtime(.2f);yield return null;
                        ValidateReferenceScreen(size,uiScale,GamePage.Service);
                        Assert.That(Root.Query<Button>().ToList().Count(button=>button.name.StartsWith("priority-",StringComparison.Ordinal)),Is.EqualTo(9));
                        var last=Root.Q<Button>("priority-9");Assert.That(last,Is.Not.Null);Assert.That(last.enabledInHierarchy,Is.True);
                        Root.Q<ScrollView>("order-scroll").ScrollTo(Root.Q("order-9"));for(int frame=0;frame<3;frame++)yield return null;
                        var picked=Root.panel.Pick(last.worldBound.center);Assert.That(picked==last||last.Contains(picked),Is.True,"The last priority control must be physically reachable through the panel hit-test.");
                        int before=source.Actions.Count;Submit(last);yield return null;Root.Q<ScrollView>("order-scroll").ScrollTo(Root.Q("order-9"));for(int frame=0;frame<3;frame++)yield return null;
                        var assign=Root.Q<Button>("assign-9-timur");picked=Root.panel.Pick(assign.worldBound.center);Assert.That(picked==assign||assign.Contains(picked),Is.True,"Last ticket's inline chef button must be physically reachable after scrolling.");Submit(assign);
                        Assert.That(source.Actions.Count,Is.EqualTo(before+1));Assert.That(source.Actions.Last().Kind,Is.EqualTo(GameActionKind.AssignOrder));Assert.That(source.Actions.Last().TargetId,Is.EqualTo("9"));Assert.That(source.Actions.Last().ChefId,Is.EqualTo("timur"));
                        Assert.That(flow.Actions,Is.Empty,"Live priority must not start a persistent preparation transaction.");
                }
            }
        }
        [UnityTest] public IEnumerator ResultsActionsStayVisibleWithEveryReportRowAcrossViewportAndScaleChanges()
        {
            var fit=new ViewportUiScale(settings);
            foreach(var size in new[]{new Vector2Int(1920,940),new Vector2Int(1920,901),new Vector2Int(1920,900),new Vector2Int(1920,1080),new Vector2Int(1280,720),new Vector2Int(800,600),new Vector2Int(844,390)})
            foreach(float scale in new[]{1f,1.05f})
            {
                panel?.Dispose();settings.targetTexture=null;if(headerTarget!=null){headerTarget.Release();UnityEngine.Object.Destroy(headerTarget);}
                headerTarget=new RenderTexture(size.x,size.y,24);headerTarget.Create();settings.targetTexture=headerTarget;fit.SetPreferred(scale);
                source.Publish(Data(GamePage.Results,richFixture:true,decisionFixture:true,afterHours:true));Create();
                for(int frame=0;frame<5;frame++)yield return null;
                foreach(string id in new[]{"retry-shift","open-upgrades"})
                {
                    var button=Root.Q<Button>(id);Assert.That(button,Is.Not.Null);RequireVisibleGeometry(button,id);
                    Contained(button.worldBound,Root.worldBound,size+" scale="+scale+" "+id);
                    var picked=Root.panel.Pick(button.worldBound.center);Assert.That(picked==button||button.Contains(picked),Is.True,"Clickable results action "+id);
                }
                if(size==new Vector2Int(1920,940)&&scale==1)
                {
                    var previous=RenderTexture.active;RenderTexture.active=headerTarget;var image=new Texture2D(size.x,size.y,TextureFormat.RGBA32,false);
                    image.ReadPixels(new Rect(0,0,size.x,size.y),0,0);image.Apply();RenderTexture.active=previous;
                    System.IO.Directory.CreateDirectory("../outputs/RESULTS-VIEWPORT-QA");System.IO.File.WriteAllBytes("../outputs/RESULTS-VIEWPORT-QA/results-top-1920x940.png",image.EncodeToPNG());UnityEngine.Object.Destroy(image);
                }
                var scroll=Root.Q<ScrollView>("result-report-scroll");Assert.That(scroll,Is.Not.Null);
                Assert.That(scroll.contentViewport.worldBound.height,Is.GreaterThan(80));
                var total=Root.Q("result-money");scroll.ScrollTo(total);for(int frame=0;frame<4;frame++)yield return null;
                Assert.That(scroll.contentViewport.worldBound.Contains(total.worldBound.center),Is.True,"Final money row is reachable");
                var before=source.Actions.Count;Submit(Root.Q<Button>("open-upgrades"));Assert.That(source.Actions.Count,Is.EqualTo(before+1));Assert.That(source.Actions.Last().Page,Is.EqualTo(GamePage.Upgrades));
                if(size==new Vector2Int(1920,940)&&scale==1)
                {
                    var previous=RenderTexture.active;RenderTexture.active=headerTarget;var image=new Texture2D(size.x,size.y,TextureFormat.RGBA32,false);
                    image.ReadPixels(new Rect(0,0,size.x,size.y),0,0);image.Apply();RenderTexture.active=previous;
                    System.IO.Directory.CreateDirectory("../outputs/RESULTS-VIEWPORT-QA");System.IO.File.WriteAllBytes("../outputs/RESULTS-VIEWPORT-QA/results-1920x940.png",image.EncodeToPNG());UnityEngine.Object.Destroy(image);
                }
            }
        }
        [UnityTest] public IEnumerator ResultsRetryIsReachableForFailedAndFinalShifts()
        {
            headerTarget=new RenderTexture(1920,940,24);headerTarget.Create();settings.targetTexture=headerTarget;var fit=new ViewportUiScale(settings);fit.SetPreferred(1.05f);
            foreach(bool final in new[]{false,true})
            {
                panel?.Dispose();source.Publish(Data(GamePage.Results,richFixture:true,decisionFixture:true,afterHours:true,complete:final,failedResult:!final));Create();
                for(int frame=0;frame<5;frame++)yield return null;
                Assert.That(Root.Q<Button>("open-upgrades"),Is.Null);
                var button=Root.Q<Button>("retry-shift");RequireVisibleGeometry(button,"retry after failed/final shift");Contained(button.worldBound,Root.worldBound,"retry after failed/final shift");
                var picked=Root.panel.Pick(button.worldBound.center);Assert.That(picked==button||button.Contains(picked),Is.True);
                var before=flow.Actions.Count;Submit(button);yield return null;Assert.That(flow.Actions.Count,Is.EqualTo(before+1));Assert.That(flow.Actions.Last().Kind,Is.EqualTo(GameActionKind.RetryCampaign));
            }
        }
        [UnityTest] public IEnumerator DecisionResultBreakdownFitsAtNarrowAndFullHdSizes()
        {
            var viewport=new ViewportUiScale(settings);
            foreach(var size in new[]{new Vector2Int(713,718),new Vector2Int(800,600),new Vector2Int(1920,1080)})
            {
                panel?.Dispose();settings.targetTexture=null;if(headerTarget!=null){headerTarget.Release();UnityEngine.Object.Destroy(headerTarget);}
                headerTarget=new RenderTexture(size.x,size.y,24);headerTarget.Create();settings.targetTexture=headerTarget;viewport.SetPreferred(1);
                source.Publish(Data(GamePage.Results,richFixture:true,decisionFixture:true));
                panel=new GamePanel(Root,source,new Audio(),()=>{},()=>{},applyScale:viewport.SetPreferred,campaignActions:flow);yield return null;yield return null;yield return null;
                Assert.That(Root.Q("result-stop-declined").Q<Label>("finance-value").text,Is.EqualTo("3"));
                Assert.That(Root.Q("result-missed").Q<Label>("finance-value").text,Is.EqualTo("1"));
                ValidateReferenceScreen(size,1,GamePage.Results);
            }
        }
        [UnityTest] public IEnumerator DemandCountdownAndManualAssignmentStayVisibleAtNarrowAndFullHdSizes()
        {
            var viewport=new ViewportUiScale(settings);
            foreach(var size in new[]{new Vector2Int(713,718),new Vector2Int(1920,1080)})
            {
                panel?.Dispose();settings.targetTexture=null;if(headerTarget!=null){headerTarget.Release();UnityEngine.Object.Destroy(headerTarget);}
                headerTarget=new RenderTexture(size.x,size.y,24);headerTarget.Create();settings.targetTexture=headerTarget;viewport.SetPreferred(1);
                source.Publish(Data(GamePage.Service,richFixture:true,activeCount:6,outlook:CampaignScenarios.Outlook(6,150),decisionFixture:true));
                panel=new GamePanel(Root,source,new Audio(),()=>{},()=>{},applyScale:viewport.SetPreferred,campaignActions:flow);yield return null;yield return null;yield return null;
                var warning=Root.Q<Label>("shift-condition");Assert.That(warning.text,Does.Contain("До наплыва гостей 00:25"));Contained(warning.worldBound,Root.worldBound,"public wave warning");
                foreach(var ticket in Root.Query(className:"source-order-ticket").ToList())
                {Assert.That(Displayed(ticket.Q("order-stage")),Is.False,"An exact guest request has no extra preference line.");Assert.That(ticket.Q<Label>("order-title").text,Is.Not.Empty);}
                var stop=Root.Q<Label>(className:"stop-list-hint");Assert.That(stop.text,Does.Contain("Отказы: стоп-лист"));Contained(stop.worldBound,Root.worldBound,"admission states");
                Submit(Root.Q<Button>("priority-1"));yield return null;Submit(Root.Q<Button>("assign-1-timur"));Assert.That(source.Actions.Last().Kind,Is.EqualTo(GameActionKind.AssignOrder));
                var close=Root.Query<Button>().ToList().First(b=>b.name.StartsWith("close-recipe-"));Submit(close);Assert.That(source.Actions.Last().Kind,Is.EqualTo(GameActionKind.SetRecipeClosed));Assert.That(source.Actions.Last().Flag,Is.True);
                yield return null;var previous=RenderTexture.active;RenderTexture.active=headerTarget;var image=new Texture2D(size.x,size.y,TextureFormat.RGBA32,false);image.ReadPixels(new Rect(0,0,size.x,size.y),0,0);image.Apply();RenderTexture.active=previous;
                string target="../outputs/SHIFT-DECISIONS-QA/ui/";System.IO.Directory.CreateDirectory(target);System.IO.File.WriteAllBytes(target+size.x+"x"+size.y+".png",image.EncodeToPNG());UnityEngine.Object.Destroy(image);
            }
        }
        private static DecisionForecast GuidanceForecast(int count)=>new DecisionForecast(600,Enumerable.Range(1,count).Select(i=>new OrderDecisionEstimate(i,100,650+i*10,i==1?-1:i==2?50:200,i==1?DecisionRisk.AtRisk:i==2?DecisionRisk.Tight:DecisionRisk.Comfortable)),new[]{new StationWorkload("kitchen",StationKind.Prep,2,2,6,400),new StationWorkload("kitchen",StationKind.Stove,1,1,3,330),new StationWorkload("kitchen",StationKind.Assembly,1,2,5,220),new StationWorkload("kitchen",StationKind.Fridge,1,2,4,40),new StationWorkload("kitchen",StationKind.Hatch,1,2,9,45)});
        [UnityTest] public IEnumerator ForecastRiskDoesNotMasqueradeAsActualOverduePayment()
        {
            var viewport=new ViewportUiScale(settings);
            foreach(int count in new[]{3,9})
            foreach(var size in new[]{new Vector2Int(713,718),new Vector2Int(800,600),new Vector2Int(1280,720),new Vector2Int(1920,1080)})
            {
                panel?.Dispose();settings.targetTexture=null;if(headerTarget!=null){headerTarget.Release();UnityEngine.Object.Destroy(headerTarget);}headerTarget=new RenderTexture(size.x,size.y,24);headerTarget.Create();settings.targetTexture=headerTarget;viewport.SetPreferred(1);
                source.Publish(Data(GamePage.Service,richFixture:true,activeCount:count,decisionFixture:true,decisions:GuidanceForecast(count),outlook:CampaignScenarios.Outlook(6,150)));
                panel=new GamePanel(Root,source,new Audio(),()=>{},()=>{},applyScale:viewport.SetPreferred,campaignActions:flow);yield return null;yield return null;yield return null;
                Assert.That(Displayed(Root.Q("order-forecast-legend")),Is.False);Assert.That(Displayed(Root.Q("station-workloads")),Is.False,"The approved compact UI does not expose the old forecast panel.");
                var slack=Root.Query<Label>("order-slack").ToList();Assert.That(slack.Count,Is.EqualTo(count));
                foreach(var e in slack)Assert.That(Displayed(e),Is.False,"Predicted negative slack must not masquerade as an actual overdue alert.");
                Assert.That(Displayed(Root.Q("late-orders")),Is.False,"A forecast at risk does not mean an order is already late.");
                ValidateReferenceScreen(size,1,GamePage.Service);CaptureGuidance(size,"service-"+count);
            }
        }
        [UnityTest] public IEnumerator KitchenCameraBackgroundIsMaskedOutsideAllFourRoundedCorners()
        {
            EquipmentViewport();source.Publish(Data(GamePage.Service,richFixture:true));Create();yield return null;yield return null;yield return new WaitForSecondsRealtime(.2f);yield return null;
            var area=Root.Q("world-area").worldBound;
            var previous=RenderTexture.active;RenderTexture.active=headerTarget;var image=new Texture2D(1280,720,TextureFormat.RGBA32,false);image.ReadPixels(new Rect(0,0,1280,720),0,0);image.Apply();RenderTexture.active=previous;
            try
            {
                foreach(var p in new[]{new Vector2(area.xMin+3,area.yMin+3),new Vector2(area.xMax-3,area.yMin+3),new Vector2(area.xMin+3,area.yMax-3),new Vector2(area.xMax-3,area.yMax-3)})
                    Assert.That(image.GetPixel(Mathf.RoundToInt(p.x),719-Mathf.RoundToInt(p.y)).grayscale,Is.GreaterThan(.4f),"Paper must cover the camera outside the rounded corner at "+p);
                Assert.That(image.GetPixel(Mathf.RoundToInt(area.center.x),719-Mathf.RoundToInt(area.center.y)).grayscale,Is.LessThan(.1f),"The actual kitchen viewport remains transparent to the camera.");
                System.IO.Directory.CreateDirectory("../outputs/LESSON-POPUP-QA/ui");System.IO.File.WriteAllBytes("../outputs/LESSON-POPUP-QA/ui/rounded-kitchen-1280x720.png",image.EncodeToPNG());
            }
            finally{UnityEngine.Object.Destroy(image);}
        }
        [UnityTest] public IEnumerator InShiftLessonsShieldOtherActionsAndKeepTheirRealControlsReachable()
        {
            var viewport=new ViewportUiScale(settings);
            foreach(var size in new[]{new Vector2Int(713,718),new Vector2Int(800,600),new Vector2Int(1920,1080)})
            {
                panel?.Dispose();panel=null;settings.targetTexture=null;if(headerTarget!=null){headerTarget.Release();UnityEngine.Object.Destroy(headerTarget);}headerTarget=new RenderTexture(size.x,size.y,24);headerTarget.Create();settings.targetTexture=headerTarget;viewport.SetPreferred(1);
                foreach(var step in new[]{DecisionLessonStep.ManualAssign,DecisionLessonStep.ManualAssigned,DecisionLessonStep.PaymentRisk,DecisionLessonStep.PaymentDelivered,DecisionLessonStep.AdmissionHint,DecisionLessonStep.AdmissionStopped,DecisionLessonStep.ReopenReady})
                {
                    var lesson=new DecisionLessonView(step,1,"salad");source.Publish(Data(GamePage.Service,richFixture:true,lesson:lesson,pause:PauseReason.Tutorial,decisions:GuidanceForecast(3),closedRecipes:step==DecisionLessonStep.AdmissionStopped||step==DecisionLessonStep.ReopenReady?new[]{"salad"}:null));
                    if(panel==null)panel=new GamePanel(Root,source,new Audio(),()=>{},()=>{},applyScale:viewport.SetPreferred,campaignActions:flow);yield return null;yield return null;yield return null;
                    var popup=Root.Q("decision-coach");Assert.That(popup.parent.name,Is.EqualTo("transients-layer"));Assert.That(Displayed(popup),Is.True);Contained(popup.worldBound,Root.worldBound,"lesson "+step);ValidateReferenceScreen(size,settings.scale,GamePage.Service);
                    Assert.That(Root.Q<Button>("pause-shift").enabledInHierarchy,Is.False);Assert.That(Root.Q<Button>("close-recipe-burger").enabledInHierarchy,Is.False);Assert.That(Root.panel.Pick(Root.Q("world-area").worldBound.center).name,Does.StartWith("tutorial-shade-"),"The dimmed kitchen blocks stray clicks.");
                    Button action;
                    if(step==DecisionLessonStep.ManualAssign)
                    {
                        action=Root.Q<Button>("priority-1");var picked=Root.panel.Pick(action.worldBound.center);Assert.That(picked==action||action.Contains(picked),Is.True);Submit(action);for(int frame=0;frame<3;frame++)yield return null;action=Root.Q<Button>("assign-1-timur");
                    }
                    else action=Root.Q<Button>(step==DecisionLessonStep.AdmissionHint||step==DecisionLessonStep.ReopenReady?"close-recipe-salad":"decision-coach-next");
                    Assert.That(action.enabledInHierarchy,Is.True);var hit=Root.panel.Pick(action.worldBound.center);Assert.That(hit==action||action.Contains(hit),Is.True,"Real lesson action reachable: "+step);Submit(action);
                    Assert.That(source.Actions.Last().Kind,Is.EqualTo(step==DecisionLessonStep.ManualAssign?GameActionKind.AssignOrder:step==DecisionLessonStep.AdmissionHint||step==DecisionLessonStep.ReopenReady?GameActionKind.SetRecipeClosed:GameActionKind.ContinueDecisionLesson));
                    if(step==DecisionLessonStep.AdmissionHint||step==DecisionLessonStep.ReopenReady)Assert.That(source.Actions.Last().Flag,Is.EqualTo(step==DecisionLessonStep.AdmissionHint));
                    var previous=RenderTexture.active;RenderTexture.active=headerTarget;var image=new Texture2D(size.x,size.y,TextureFormat.RGBA32,false);image.ReadPixels(new Rect(0,0,size.x,size.y),0,0);image.Apply();RenderTexture.active=previous;string target="../outputs/IN-SHIFT-LESSON-QA/ui/";System.IO.Directory.CreateDirectory(target);System.IO.File.WriteAllBytes(target+step+"-"+size.x+"x"+size.y+".png",image.EncodeToPNG());UnityEngine.Object.Destroy(image);
                }
                source.Publish(Data(GamePage.Service,richFixture:true,lesson:new DecisionLessonView(DecisionLessonStep.ManualAssign,1,"salad")));yield return null;
                Submit(Root.Q<Button>("decision-coach-skip"));Assert.That(source.Actions.Last().Kind,Is.EqualTo(GameActionKind.DismissDecisionLesson));source.Publish(Data(GamePage.Service,richFixture:true));yield return null;Assert.That(Displayed(Root.Q("decision-coach")),Is.False);Assert.That(Root.Query<Button>(className:"tutorial-target").ToList(),Is.Empty);
            }
            source.Publish(Data(GamePage.MainMenu));yield return null;yield return null;Assert.That(Root.Q("decision-coach"),Is.Null,"Leaving the screen disposes its popup.");Assert.That(Root.Q("decision-coach-arrow"),Is.Null);
        }
        private void CaptureGuidance(Vector2Int size,string name)
        {
            var previous=RenderTexture.active;RenderTexture.active=headerTarget;var image=new Texture2D(size.x,size.y,TextureFormat.RGBA32,false);image.ReadPixels(new Rect(0,0,size.x,size.y),0,0);image.Apply();RenderTexture.active=previous;
            string target="../outputs/DECISION-GUIDANCE-QA/ui/";System.IO.Directory.CreateDirectory(target);System.IO.File.WriteAllBytes(target+name+"-"+size.x+"x"+size.y+".png",image.EncodeToPNG());UnityEngine.Object.Destroy(image);
        }
        private static bool Displayed(VisualElement element)
        {
            for(var current=element;current!=null;current=current.parent)if(current.resolvedStyle.display==DisplayStyle.None||current.resolvedStyle.visibility==Visibility.Hidden)return false;
            return true;
        }
        [UnityTest] public IEnumerator G4_UI_011_IllustrationsFollowSemanticReadModelAndBorrowedArtworkDoesNotOwnGameCommandsOrDisposal()
        {
            var artwork=new ArtworkSpy();
            try
            {
                source.Publish(Data(GamePage.Menu));
                panel=new GamePanel(Root,source,new Audio(),()=>Assert.Fail("Unexpected new campaign"),()=>Assert.Fail("Unexpected retry"),campaignActions:flow,artwork:artwork);
                yield return null;
                foreach(string id in new[]{"salad","burger","soup","sandwich","stew","cheese-salad"})
                {
                    var image=Root.Q<Image>("recipe-art-"+id);Assert.That(image,Is.Not.Null,id);
                    Assert.That(image.sprite,Is.SameAs(artwork.GetSprite("dish."+id)),id+" must use its semantic recipe artwork.");
                }
                Submit(Root.Q<Button>("recipe-soup"));yield return null;
                Assert.That(source.Actions,Is.Empty,"Persistent commands use the campaign port, not a second direct session call.");Assert.That(flow.Actions.Count,Is.EqualTo(1));Assert.That(flow.Actions[0].Kind,Is.EqualTo(GameActionKind.ToggleRecipe));Assert.That(flow.Actions[0].TargetId,Is.EqualTo("soup"));
                source.Publish(Data(GamePage.Menu,richFixture:true,draftMenu:new[]{"salad","sandwich","cheese-salad"}));yield return null;
                CollectionAssert.AreEquivalent(new[]{"salad","sandwich","cheese-salad"},source.Snapshot.DraftMenu);
                string menuAdvice=Root.Q<Label>("feedback").text.ToLowerInvariant();
                Assert.That(menuAdvice,Does.Not.Contain("бургер"));Assert.That(menuAdvice,Does.Not.Contain("суп"));
                Assert.That(menuAdvice,Does.Contain("горяч"));Assert.That(menuAdvice,Does.Contain("операц"),"Explain total hot work without inventing a fixed station count.");Assert.That(menuAdvice,Does.Not.Contain("делят одну"));
                source.Publish(Data(GamePage.Shopping,richFixture:true,shiftMoney:220));yield return null;
                foreach(string id in new[]{"vegetables","greens","bun","meat","broth","cheese"})Assert.That(Root.Q<Image>("ingredient-art-"+id).sprite,Is.SameAs(artwork.GetSprite("ingredient."+id)));
                int cartCost=source.Snapshot.CartCost;Assert.That(Root.Q<Label>("shopping-total").text,Is.EqualTo(cartCost.ToString()));Assert.That(Root.Q<Label>("shopping-total-title").text,Is.EqualTo("К оплате"));
                source.Publish(Data(GamePage.Shopping,richFixture:true,cartPaid:true,shiftMoney:153));yield return null;
                Assert.That(source.Snapshot.CartCost,Is.EqualTo(cartCost));Assert.That(source.Snapshot.Shift.Money,Is.EqualTo(153));
                Assert.That(Root.Q<Label>("shopping-total").text,Is.EqualTo(cartCost.ToString()));Assert.That(Root.Q<Label>("shopping-total-title").text,Is.EqualTo("Оплачено"),"A paid cart must not be presented as a second payable charge.");
                Assert.That(Root.Q<Button>("buy-cart").text,Is.EqualTo("К расстановке"));Assert.That(Root.Q<Button>("buy-cart").enabledInHierarchy,Is.True);
                source.Publish(Data(GamePage.Kitchen,selectedStation:"fridge"));yield return null;
                Assert.That(Root.Q<Image>("station-preview").sprite,Is.SameAs(artwork.GetSprite("station.fridge")));
                source.Publish(Data(GamePage.Kitchen,selectedStation:"single-stove"));yield return null;
                Assert.That(Root.Q<Image>("station-preview").sprite,Is.SameAs(artwork.GetSprite("station.stove")),"Same-page selection updates the existing image binding.");
                Assert.That(artwork.Disposals,Is.Zero);panel.Dispose();Assert.That(artwork.Disposals,Is.Zero,"An injected UI artwork adapter is borrowed.");Assert.That(source.Subscriptions,Is.Zero);
            }
            finally { artwork.Dispose(); }
        }
        private static void Contained(Rect item,Rect container,string context)
        {
            Assert.That(item.xMin,Is.GreaterThanOrEqualTo(container.xMin-.5f),context+" left");
            Assert.That(item.yMin,Is.GreaterThanOrEqualTo(container.yMin-.5f),context+" top");
            Assert.That(item.xMax,Is.LessThanOrEqualTo(container.xMax+.5f),context+" right");
            Assert.That(item.yMax,Is.LessThanOrEqualTo(container.yMax+.5f),context+" bottom");
        }
        [UnityTest] public IEnumerator G4_UI_013_PrototypeCompositionUsesPixelScaleAndReferenceRegionProportions()
        {
            // Numerical targets are independent original HTML/CSS values, not the current USS.
            // Compact-height adaptations stay under existing full no-clip assertions.
            source.Publish(Data(GamePage.MainMenu,richFixture:true));Create();
            foreach(var size in new[]{new Vector2Int(1280,720),new Vector2Int(1920,1080)})
            {
                settings.targetTexture=null;if(headerTarget!=null){headerTarget.Release();UnityEngine.Object.Destroy(headerTarget);}
                headerTarget=new RenderTexture(size.x,size.y,24);headerTarget.Create();settings.targetTexture=headerTarget;settings.scale=1;
                Assert.That(settings.scaleMode,Is.EqualTo(PanelScaleMode.ConstantPixelSize),"HTML has a fixed16px base font; FHD must not magnify the entire1366 canvas.");
                foreach(var page in new[]{GamePage.MainMenu,GamePage.Menu,GamePage.Shopping,GamePage.Results})
                {
                    source.Publish(Data(page,richFixture:true));yield return null;yield return null;yield return null;
                    string context=size+" "+page;var screen=Root.Q("game-screen");var shell=Root.Q("game-shell");Assert.That(shell,Is.Not.Null);
                    AssertPlanningInformation(screen,page,context);
                    Assert.That(Root.worldBound.width,Is.EqualTo(size.x).Within(1),context+" actual pixel canvas");Assert.That(Root.worldBound.height,Is.EqualTo(size.y).Within(1));
                    float expectedWidth=Mathf.Min(size.x-60,1510);
                    Assert.That(shell.worldBound.width,Is.EqualTo(expectedWidth).Within(1),context+" HTML shell max1510 and30px outer horizontal padding");
                    Assert.That(shell.worldBound.xMin,Is.EqualTo((size.x-expectedWidth)/2).Within(1),context+" centered shell");
                    Assert.That(shell.worldBound.yMin,Is.EqualTo(22).Within(1),context+" HTML outer top padding");
                    if(page==GamePage.MainMenu)
                    {
                        Assert.That(Displayed(screen.Q(className:"game-header")),Is.False,context+" no generic Home header");
                        var logo=screen.Q<Image>("home-logo");float copyWidth=size.x>=1600?370:340;
                        // Preserve desktop logo size while centering it on the introduction column.
                        Assert.That(logo.worldBound.width,Is.EqualTo(copyWidth-14).Within(1));Assert.That(logo.worldBound.height,Is.EqualTo(size.x>=1600?180:165).Within(1));
                        Assert.That(logo.worldBound.center.x,Is.EqualTo(screen.Q(className:"home-intro").worldBound.center.x).Within(1),context+" logo centered on introduction");Assert.That(screen.Q(className:"home-seal"),Is.Null,context+" stamp removed by user request");
                        var actions=screen.Q(className:"home-actions");Assert.That(actions.worldBound.width,Is.EqualTo(285).Within(1),context+" Home action column is not scaled with viewport");
                        foreach(var button in actions.Children().OfType<Button>().Where(Displayed)){Assert.That(button.worldBound.width,Is.EqualTo(285).Within(1));Assert.That(button.worldBound.height,Is.GreaterThanOrEqualTo(53.5f));}
                    }
                    else if(page==GamePage.Menu||page==GamePage.Shopping)
                    {
                        var side=screen.Q(className:"reference-side-column");var paper=screen.Q(page==GamePage.Menu?"menu-paper":"shopping-table");
                        Assert.That(side.worldBound.width,Is.EqualTo(300).Within(1),context+" reference planning sidebar");
                        Assert.That(side.worldBound.xMin-paper.worldBound.xMax,Is.EqualTo(22).Within(1),context+" reference two-column gap");
                        if(page==GamePage.Menu)
                        {
                            var cards=screen.Query<VisualElement>(className:"recipe-card").ToList().Where(Displayed).ToArray();Assert.That(cards.Length,Is.EqualTo(6));
                            var grid=cards[0].parent;
                            for(int i=0;i<6;i++)
                            {
                                // Original source uses 16px gaps and 125px dish art;
                                // the short viewport uses its 95px source art adaptation.
                                // Explicit no-wrap rows preserve fractional tracks without a width guard.
                                Assert.That(cards[i].worldBound.width,Is.EqualTo((grid.contentRect.width-32)/3).Within(1),context+" three recipe columns (native pixel snapping only)");
                                Assert.That(cards[i].worldBound.xMin,Is.EqualTo(cards[i%3].worldBound.xMin).Within(1),context+" row column alignment");
                                Assert.That(cards[i].worldBound.yMin,Is.EqualTo(cards[i/3*3].worldBound.yMin).Within(1),context+" row baseline");
                                if(i%3>0)Assert.That(cards[i].worldBound.xMin-cards[i-1].worldBound.xMax,Is.EqualTo(16).Within(1),context+" recipe card gap");
                                float artSize=size.y<900?95:125;var art=cards[i].Q<Image>();Assert.That(art.worldBound.width,Is.EqualTo(artSize).Within(1));Assert.That(art.worldBound.height,Is.EqualTo(artSize).Within(1));
                            }
                        }
                    }
                    else
                    {
                        var paper=screen.Q(className:"result-reference-layout");Assert.That(paper,Is.Not.Null);
                        Assert.That(paper.worldBound.width,Is.EqualTo(1000).Within(1),context+" one centered1000px result paper");
                        Assert.That(paper.worldBound.center.x,Is.EqualTo(size.x/2f).Within(1),context+" result paper centering");
                        foreach(var column in paper.Query<VisualElement>(className:"report-column").ToList())
                            Assert.That(column.resolvedStyle.backgroundColor.a,Is.LessThan(.01f),context+" finance/analysis are columns inside one paper, not two independent cards");
                    }
                }
            }
        }

        [UnityTest] public IEnumerator V2_UI_001_EquipmentCatalogUsesSharedWindowAndDisablesUnaffordableOffers()
        {
            EquipmentViewport();
            var equipment=new EquipmentSnapshot(new[]{
                new EquipmentOffer(StationKind.Fridge,"Холодильник",80,true),new EquipmentOffer(StationKind.Prep,"Стол разделки",60,true),
                new EquipmentOffer(StationKind.Stove,"Плита",80,false,"Оставьте резерв"),new EquipmentOffer(StationKind.Assembly,"Стол сборки",60,true)},
                Array.Empty<EquipmentItem>(),302,true,"Склад постоянный");
            source.Publish(Data(GamePage.Kitchen,shiftMoney:500,equipment:equipment));Create();yield return null;
            Submit(Root.Q<Button>("equipment-open"));yield return null;yield return null;
            var window=AssertEquipmentWindow("equipment-buy-0","equipment-buy-1","equipment-buy-2","equipment-buy-3");Assert.That(panel.IsModalOpen,Is.True);
            // Fault injection reproduces the former CSS display:none regression: the oracle must reject it.
            window.style.display=DisplayStyle.None;yield return null;
            Assert.Throws<AssertionException>(()=>AssertEquipmentWindow("equipment-buy-1"),"A hidden DOM tree cannot count as a visible equipment modal.");
            window.style.display=DisplayStyle.Flex;yield return null;yield return null;
            window=AssertEquipmentWindow("equipment-buy-0","equipment-buy-1","equipment-buy-2","equipment-buy-3");
            Assert.That(window.Q<Button>("equipment-buy-1").enabledInHierarchy,Is.True);
            Assert.That(window.Q<Label>("equipment-wallet").text,Does.Contain("500"));Assert.That(window.Q<Label>("equipment-reserve").text,Does.Contain("302"));
            Assert.That(window.Q<Button>("equipment-buy-2").enabledInHierarchy,Is.False);
            Submit(window.Q<Button>("equipment-buy-1"));for(int i=0;i<4;i++)yield return null;
            Assert.That(flow.Actions.Count,Is.EqualTo(1));Assert.That(flow.Actions[0].Kind,Is.EqualTo(GameActionKind.BuyEquipment));Assert.That(flow.Actions[0].Value,Is.EqualTo((int)StationKind.Prep));
            Assert.That(source.Actions,Is.Empty,"Money and ownership commands must go through the campaign transaction port.");
        }
        [UnityTest] public IEnumerator V2_UI_002_SameNameWarehouseItemsDispatchTheirOwnIdsAndStoreNeverIssuesAPurchase()
        {
            EquipmentViewport();
            var equipment=new EquipmentSnapshot(Array.Empty<EquipmentOffer>(),new[]{
                new EquipmentItem("equipment-1",StationKind.Prep,"Стол разделки",false,true,false),
                new EquipmentItem("equipment-2",StationKind.Prep,"Стол разделки",true,false,true)},22,true);
            source.Publish(Data(GamePage.Kitchen,equipment:equipment));Create();yield return null;
            Submit(Root.Q<Button>("equipment-open"));yield return null;
            AssertEquipmentWindow("equipment-deploy-equipment-1");
            Assert.That(Root.Query(className:"equipment-card").ToList().Count,Is.EqualTo(1));Assert.That(Text(),Does.Contain("На складе: 1 · На кухне: 1"));Assert.That(Root.Q("equipment-buy-1"),Is.Null);
            Submit(Root.Q<Button>("equipment-deploy-equipment-1"));for(int i=0;i<4;i++)yield return null;
            Assert.That(flow.Actions,Is.Empty,"Warehouse selection only starts a preview; it cannot deploy before a world click.");Assert.That(panel.EquipmentToPlaceId,Is.EqualTo("equipment-1"));Assert.That(panel.IsModalOpen,Is.False);panel.EndEquipmentPlacement();
            Assert.That(flow.Actions.Any(a=>a.Kind==GameActionKind.BuyEquipment||a.Kind==GameActionKind.StoreEquipment),Is.False);

        }
        [UnityTest] public IEnumerator V2_UI_003_StoredCopiesCollapseIntoOneCardWithoutTabsOrPagination()
        {
            EquipmentViewport();var owned=Enumerable.Range(1,6).Select(n=>new EquipmentItem("equipment-"+n,StationKind.Prep,"Стол разделки",false,true,false));
            source.Publish(Data(GamePage.Kitchen,equipment:new EquipmentSnapshot(new[]{new EquipmentOffer(StationKind.Prep,"Разделка",60,false,"Нет денег")},owned,22,true)));Create();yield return null;
            Submit(Root.Q<Button>("equipment-open"));yield return null;
            var window=AssertEquipmentWindow("equipment-deploy-equipment-1");Assert.That(window.Q<Button>("equipment-deploy-equipment-1").text,Is.EqualTo("Поставить"));Assert.That(window.Q<Button>("equipment-deploy-equipment-1").enabledInHierarchy,Is.True,"Owned deployment does not require funds for a new purchase.");
            Assert.That(window.Query(className:"equipment-card").ToList().Count,Is.EqualTo(1));Assert.That(Text(),Does.Contain("На складе: 6 · На кухне: 0"));Assert.That(window.Q("equipment-next"),Is.Null);Assert.That(window.Q("equipment-tab-owned"),Is.Null);Assert.That(window.Query<ScrollView>().ToList(),Is.Empty);
            Submit(window.Q<Button>("equipment-deploy-equipment-1"));yield return null;Assert.That(panel.EquipmentToPlaceId,Is.EqualTo("equipment-1"));Assert.That(flow.Actions,Is.Empty);
        }

        [UnityTest] public IEnumerator V2_UI_004_EquipmentActionsAndReserveFitTheMinimumViewportAt105Percent()
        {
            settings.scaleMode=PanelScaleMode.ConstantPixelSize;settings.scale=1.05f;
            headerTarget=new RenderTexture(1280,720,24);headerTarget.Create();settings.targetTexture=headerTarget;
            var offers=new[]{new EquipmentOffer(StationKind.Fridge,"Холодильник",80,true),new EquipmentOffer(StationKind.Prep,"Стол разделки",60,true),
                new EquipmentOffer(StationKind.Stove,"Плита",80,false,"Нужно оставить деньги на продукты и обязательное оборудование"),new EquipmentOffer(StationKind.Assembly,"Стол сборки",60,true)};
            source.Publish(Data(GamePage.Kitchen,shiftMoney:500,equipment:new EquipmentSnapshot(offers,Array.Empty<EquipmentItem>(),302,true,
                "Оборудование остаётся в кампании. Размещение и склад бесплатны. Резерв:302.")));Create();yield return null;yield return null;
            Submit(Root.Q<Button>("equipment-open"));yield return null;yield return null;
            var window=AssertEquipmentWindow("equipment-buy-0","equipment-buy-1","equipment-buy-2","equipment-buy-3");var card=window.Q("shell-card");var viewport=Root.panel.visualTree.worldBound;
            AssertEquipmentGrid(window,4);
            Contained(card.worldBound,viewport,"equipment modal minimum viewport");
            foreach(string name in new[]{"equipment-buy-0","equipment-buy-1","equipment-buy-2","equipment-buy-3","equipment-close"})Contained(window.Q(name).worldBound,card.worldBound,"equipment action "+name);
            foreach(string name in new[]{"equipment-wallet","equipment-reserve","equipment-message"})Contained(window.Q(name).worldBound,card.worldBound,"equipment information "+name);
            Assert.That(window.Query<ScrollView>().ToList(),Is.Empty);
            var owned=Enumerable.Range(1,6).Select(n=>new EquipmentItem("equipment-"+n,StationKind.Prep,"Стол разделки",false,true,false));
            source.Publish(Data(GamePage.Kitchen,shiftMoney:140,equipment:new EquipmentSnapshot(offers,owned,22,true,"Оборудование остаётся в кампании. Размещение и склад бесплатны.")));yield return null;
            yield return null;yield return null;
            window=AssertEquipmentWindow("equipment-buy-0","equipment-deploy-equipment-1","equipment-buy-2","equipment-buy-3");AssertEquipmentGrid(window,4);
            Assert.That(window.Q("equipment-prev"),Is.Null);Assert.That(window.Q("equipment-tab-catalog"),Is.Null);

        }
        [UnityTest] public IEnumerator V2_UI_005_PlanningInspectorEquipmentAndStorageActionsStayVisibleWithoutOverlapAt105Percent()
        {
            settings.scaleMode=PanelScaleMode.ConstantPixelSize;settings.scale=1.05f;
            headerTarget=new RenderTexture(1280,720,24);headerTarget.Create();settings.targetTexture=headerTarget;
            source.Publish(Data(GamePage.Kitchen,richFixture:true,equipment:new EquipmentSnapshot(Array.Empty<EquipmentOffer>(),
                new[]{new EquipmentItem("fridge",StationKind.Fridge,"Холодильник",true,false,true)},22,true)));Create();yield return null;yield return null;
            var inspector=Root.Q("inspector");RequireVisibleGeometry(inspector,"105% planning inspector");
            var buttons=new[]{"rotate-station","equipment-open","store-selected-equipment","reset-layout"}.Select(name=>Root.Q<Button>(name)).ToArray();
            foreach(var button in buttons){RequireVisibleGeometry(button,"105% inspector action "+button?.name);Contained(button.worldBound,inspector.worldBound,button.name+" inside inspector");Contained(button.worldBound,Root.panel.visualTree.worldBound,button.name+" inside viewport");}
            for(int i=0;i<buttons.Length;i++)for(int j=i+1;j<buttons.Length;j++)Assert.That(buttons[i].worldBound.Overlaps(buttons[j].worldBound),Is.False,buttons[i].name+" overlaps "+buttons[j].name);
        }

        private void AssertEquipmentGrid(VisualElement window,int expectedCards)
        {
            string Box(VisualElement element)=>element.name+" world="+element.worldBound+" layout="+element.layout+" height="+element.resolvedStyle.height+" flexShrink="+element.resolvedStyle.flexShrink;
            bool Overlaps(VisualElement a,VisualElement b)=>Math.Min(a.worldBound.xMax,b.worldBound.xMax)-Math.Max(a.worldBound.xMin,b.worldBound.xMin)>.1f&&Math.Min(a.worldBound.yMax,b.worldBound.yMax)-Math.Max(a.worldBound.yMin,b.worldBound.yMin)>.1f;
            var grid=window.Q("equipment-grid");RequireVisibleGeometry(grid,"equipment grid");
            var cards=grid.Query<VisualElement>(className:"equipment-card").ToList();
            Assert.That(cards.Count,Is.EqualTo(expectedCards),"Every expected catalog/warehouse card must be present.");
            foreach(var item in cards)
            {
                RequireVisibleGeometry(item,item.name);Contained(item.worldBound,grid.worldBound,item.name+" inside its grid");
                foreach(var content in item.Query<Label>().ToList().Cast<VisualElement>().Concat(item.Query<Image>().ToList()).Concat(item.Query<Button>().ToList()))
                {
                    RequireVisibleGeometry(content,item.name+" content "+content.name);
                    Contained(content.worldBound,item.worldBound,item.name+" content/action inside its own card "+content.name);
                }
                Assert.That(item.Query<Button>().ToList().Count,Is.EqualTo(1),item.name+" mandatory action");
            }
            for(int i=0;i<cards.Count;i++)for(int j=i+1;j<cards.Count;j++)
                Assert.That(Overlaps(cards[i],cards[j]),Is.False,Box(cards[i])+" overlaps "+Box(cards[j]));
            foreach(var sibling in new[]{window.Q("equipment-message"),window.Q("equipment-close")})
            {
                if(!Displayed(sibling))continue; // Skip hidden status elements.
                RequireVisibleGeometry(sibling,"equipment grid sibling "+sibling.name);
                Debug.Log("RHK_EQUIPMENT_GRID "+Box(grid)+"; "+Box(sibling)+"; vertical gap="+(sibling.worldBound.yMin-grid.worldBound.yMax));
                Assert.That(Overlaps(grid,sibling),Is.False,"Equipment grid overlaps sibling; "+Box(grid)+"; "+Box(sibling)+"; vertical gap="+(sibling.worldBound.yMin-grid.worldBound.yMax)+"; parent "+Box(grid.parent));
                foreach(var item in cards)Assert.That(Overlaps(item,sibling),Is.False,Box(item)+" overlaps "+Box(sibling));
            }
        }

        private void EquipmentViewport()
        {
            settings.scaleMode=PanelScaleMode.ConstantPixelSize;settings.scale=1;
            headerTarget=new RenderTexture(1280,720,24);headerTarget.Create();settings.targetTexture=headerTarget;
        }
        private VisualElement AssertEquipmentWindow(params string[] actions)
        {
            var window=Root.Q("equipment-window");RequireVisibleGeometry(window,"equipment overlay");
            var card=window.Q("shell-card");RequireVisibleGeometry(card,"equipment card");
            Assert.That(card.worldBound.width,Is.GreaterThan(500));Assert.That(card.worldBound.height,Is.GreaterThan(300));
            Contained(card.worldBound,Root.panel.visualTree.worldBound,"equipment visible viewport");
            foreach(string name in new[]{"equipment-close","equipment-wallet","equipment-reserve","equipment-message"}.Concat(actions))
            {
                var element=window.Q(name);RequireVisibleGeometry(element,name);
                Contained(element.worldBound,card.worldBound,name+" inside visible card");
            }
            return window;
        }
        private static void RequireVisibleGeometry(VisualElement element,string context)
        {
            Assert.That(element,Is.Not.Null,context);Assert.That(element.panel,Is.Not.Null,context+" attached panel");
            for(var owner=element;owner!=null;owner=owner.parent)
            {
                Assert.That(owner.resolvedStyle.display,Is.Not.EqualTo(DisplayStyle.None),context+" displayed ancestor "+owner.name);
                Assert.That(owner.resolvedStyle.visibility,Is.EqualTo(Visibility.Visible),context+" visible ancestor "+owner.name);
                Assert.That(owner.resolvedStyle.opacity,Is.GreaterThan(0),context+" nonzero ancestor opacity "+owner.name);
            }
            Assert.That(element.worldBound.width,Is.GreaterThan(1),context+" positive width");
            Assert.That(element.worldBound.height,Is.GreaterThan(1),context+" positive height");
        }

        [UnityTest] public IEnumerator NarrowEmbeddedViewportPreservesAllScreensAndRestoresPreferredScaleAfterResize()
        {
            var viewportScale=new ViewportUiScale(settings);
            foreach(var size in new[]{new Vector2Int(713,718),new Vector2Int(800,600)})
            {
                settings.targetTexture=null;if(headerTarget!=null){headerTarget.Release();UnityEngine.Object.Destroy(headerTarget);}
                headerTarget=new RenderTexture(size.x,size.y,24);headerTarget.Create();settings.targetTexture=headerTarget;
                viewportScale.SetPreferred(1.05f);
                Assert.That(settings.scale,Is.LessThan(1.05f));
                foreach(var page in new[]{GamePage.MainMenu,GamePage.Menu,GamePage.Shopping,GamePage.Kitchen,GamePage.Service,GamePage.Results,GamePage.Upgrades,GamePage.Campaign})
                {
                    panel?.Dispose();panel=null;source.Publish(Data(page,richFixture:true));
                    panel=new GamePanel(Root,source,new Audio(),()=>{},()=>{},applyScale:viewportScale.SetPreferred,campaignActions:flow);
                    viewportScale.SetPreferred(1.05f);yield return null;yield return null;yield return null;
                    ValidateReferenceScreen(size,settings.scale,page);
                    if(page==GamePage.Menu)
                    {
                        var title=Root.Q<Label>("page-title");Assert.That(title.worldBound.width,Is.GreaterThan(180),"Header must not collapse into one-letter columns.");
                        Assert.That(title.worldBound.height,Is.LessThan(100),"Menu title must not take over the viewport height.");
                    }
                }
            }
            settings.targetTexture=null;headerTarget.Release();UnityEngine.Object.Destroy(headerTarget);headerTarget=new RenderTexture(1280,720,24);headerTarget.Create();settings.targetTexture=headerTarget;viewportScale.Refresh();
            Assert.That(settings.scale,Is.EqualTo(1.05f).Within(.00001f),"Resizing restores the selected scale; fitting never rewrites it.");
            viewportScale.SetPreferred(.9f);Assert.That(settings.scale,Is.EqualTo(.9f).Within(.00001f));
        }

        [UnityTest] public IEnumerator PurchaseBeginsPlacementOnlyAfterDurableSuccessAndCancellationKeepsOwnership()
        {
            EquipmentViewport();var offers=new[]{new EquipmentOffer(StationKind.Prep,"Стол разделки",60,true)};
            source.Publish(Data(GamePage.Kitchen,shiftMoney:500,equipment:new EquipmentSnapshot(offers,Array.Empty<EquipmentItem>(),302,true)));flow.Hold=true;Create();yield return null;var selectedArtwork=Root.Q<Image>("station-preview").sprite;Assert.That(selectedArtwork,Is.Not.Null);
            Submit(Root.Q<Button>("equipment-open"));yield return null;Submit(Root.Q<Button>("equipment-buy-1"));yield return null;
            Assert.That(panel.EquipmentToPlaceId,Is.Null);Assert.That(panel.Loading.IsVisible,Is.True);
            source.Publish(Data(GamePage.Kitchen,shiftMoney:440,equipment:new EquipmentSnapshot(offers,new[]{new EquipmentItem("equipment-17",StationKind.Prep,"Стол разделки",false,true,false)},242,true)));
            flow.Pending.SetResult(new CommandResult(FailureCode.None));for(int frame=0;frame<4;frame++)yield return null;
            Assert.That(panel.EquipmentToPlaceId,Is.EqualTo("equipment-17"));Assert.That(panel.IsModalOpen,Is.False);Assert.That(flow.Actions.Count,Is.EqualTo(1));
            panel.EndEquipmentPlacement();Assert.That(Root.Q<Image>("station-preview").sprite,Is.SameAs(selectedArtwork),"Cancelling restores the selected station artwork.");Assert.That(source.Snapshot.Equipment.Owned.Single().Id,Is.EqualTo("equipment-17"));Assert.That(source.Snapshot.Shift.Money,Is.EqualTo(440));Assert.That(flow.Actions.Any(a=>a.Kind==GameActionKind.DeployEquipment||a.Kind==GameActionKind.StoreEquipment),Is.False);
        }
        [UnityTest] public IEnumerator LayoutShowsActualSelectedDishesAndDemandOutsideTheCameraAtNarrowAndDesktopSizes()
        {
            foreach(var size in new[]{new Vector2Int(713,718),new Vector2Int(1280,720),new Vector2Int(1920,1080)})
            {
                panel?.Dispose();panel=null;settings.targetTexture=null;if(headerTarget!=null){headerTarget.Release();UnityEngine.Object.Destroy(headerTarget);}headerTarget=new RenderTexture(size.x,size.y,24);headerTarget.Create();settings.targetTexture=headerTarget;
                var fit=new ViewportUiScale(settings);source.Publish(Data(GamePage.Kitchen,richFixture:true));panel=new GamePanel(Root,source,new Audio(),()=>{},()=>{},applyScale:fit.SetPreferred,campaignActions:flow);
                yield return null;yield return null;yield return null;
                var summary=Root.Q("layout-demand-summary");RequireVisibleGeometry(summary,"selected menu and demand");Contained(summary.worldBound,Root.worldBound,"demand ribbon");
                Assert.That(Root.Q("world-area").worldBound.yMax,Is.LessThanOrEqualTo(summary.worldBound.yMin+.5f),"Read-only summary cannot cover kitchen interaction or camera.");
                foreach(var pair in new[]{("salad",4),("burger",3),("soup",3)}){var count=Root.Q<Label>("layout-demand-count-"+pair.Item1);RequireVisibleGeometry(count,"demand "+pair.Item1);Assert.That(count.text,Is.EqualTo("Спрос: "+pair.Item2));Contained(count.worldBound,summary.worldBound,"count inside ribbon");}
                Assert.That(Root.Q<Label>("layout-demand-total").text,Is.EqualTo("10 · цель 6"));
            }
        }

        [UnityTest] public IEnumerator MissingShiftResourcesDoNotMislabelAValidStationPositionAndWarningsStayVisible()
        {
            var fit=new ViewportUiScale(settings);var equipment=new EquipmentSnapshot(Array.Empty<EquipmentOffer>(),Array.Empty<EquipmentItem>(),0,true);
            foreach(var size in new[]{new Vector2Int(713,718),new Vector2Int(800,600),new Vector2Int(844,390),new Vector2Int(1280,720),new Vector2Int(1920,940)})
            {
            panel?.Dispose();settings.targetTexture=null;if(headerTarget!=null){headerTarget.Release();UnityEngine.Object.Destroy(headerTarget);}headerTarget=new RenderTexture(size.x,size.y,24);headerTarget.Create();settings.targetTexture=headerTarget;fit.SetPreferred(1.05f);
            source.Publish(Data(GamePage.Kitchen,equipment:equipment,preparationIssues:new[]{new PreparationIssue(FailureCode.InsufficientStock,"stock",true),new PreparationIssue(FailureCode.Unreachable,"salad",true)}));panel=new GamePanel(Root,source,new Audio(),()=>{},()=>{},applyScale:fit.SetPreferred,campaignActions:flow);fit.SetPreferred(1.05f);for(int frame=0;frame<4;frame++)yield return null;
            var status=Root.Q<Label>(className:"placement-status");Assert.That(status.ClassListContains("invalid"),Is.False);Assert.That(status.text,Does.Contain("Место свободно"));
            var issues=Root.Q<Label>(className:"placement-issues");RequireVisibleGeometry(issues,"shift readiness warnings");Assert.That(issues.text,Does.Contain("До смены:"));Assert.That(issues.text,Does.Contain("продукты"));
            CaptureTo("../outputs/PLAYER-FEEDBACK-PACKAGE-QA/readiness-"+size.x+"x"+size.y+".png",size);
            Contained(issues.worldBound,Root.Q(className:"game-inspector").worldBound,size+" readiness warnings inside inspector");
            System.IO.Directory.CreateDirectory("../outputs/UI-REGRESSION-QA");CaptureTo("../outputs/UI-REGRESSION-QA/readiness-"+size.x+"x"+size.y+".png",size);
            var original=source.Snapshot.Shift.Stations.First(s=>s.Id=="fridge");panel.SetDragState(true);panel.ShowPlacementPreview(new PlacementPreview(original,false,"Рабочий подход перекрыт"));
            Assert.That(status.ClassListContains("invalid"),Is.True);Assert.That(status.text,Does.Contain("Рабочий подход перекрыт"));Assert.That(flow.Actions,Is.Empty);
            panel.ShowPlacementPreview(new PlacementPreview(original,true));Assert.That(status.ClassListContains("invalid"),Is.False);Assert.That(issues.text,Does.Contain("продукты"));
            }
        }

        private void AssertPlanningInformation(VisualElement screen,GamePage page,string context)
        {
            if(page!=GamePage.Menu&&page!=GamePage.Shopping)return;
            var condition=source.Snapshot.Campaign.Condition;
            var notices=screen.Query<Label>().ToList().Where(label=>Displayed(label)&&label.text==condition).ToArray();
            Assert.That(notices.Length,Is.GreaterThan(0),context+" preparation must visibly explain the actual scenario condition");
            foreach(var notice in notices){Contained(notice.worldBound,screen.worldBound,context+" condition");for(var owner=notice.parent;owner!=null&&owner!=screen;owner=owner.parent)Contained(notice.worldBound,owner.worldBound,context+" condition owner "+owner.name);}
            if(page!=GamePage.Menu)return;
            foreach(var recipe in source.Snapshot.Recipes)
            {
                var economics=screen.Q<Label>("recipe-price-"+recipe.Id);Assert.That(economics,Is.Not.Null,context+" price and raw cost "+recipe.Id);
                Assert.That(Displayed(economics),Is.True,context+" cannot hide price/cost to fit the reference");
                var actualFont=economics.resolvedStyle.unityFontDefinition.fontAsset;
                Assert.That(actualFont,Is.SameAs(Resources.Load<UnityEngine.TextCore.Text.FontAsset>("Fonts/SourceSans3-Bold-SDF")),context+" price/currency text must actually bind the portable SDF, not a transient Font/OS fallback");
                var rawCost=screen.Q<Label>("recipe-cost-"+recipe.Id);Assert.That(rawCost,Is.Not.Null);Assert.That(Displayed(rawCost),Is.True);
                Assert.That(economics.text,Is.EqualTo(recipe.Price.ToString()),context+" actual sale price "+recipe.Id);
                CollectionAssert.AreEqual(new[]{recipe.Cost},Regex.Matches(rawCost.text,@"\d+").Cast<Match>().Select(match=>int.Parse(match.Value)).ToArray(),context+" actual raw cost "+recipe.Id);
                Contained(rawCost.worldBound,screen.worldBound,context+" raw cost "+recipe.Id);
                Contained(economics.worldBound,screen.worldBound,context+" recipe economics "+recipe.Id);
            }
            var forecast=screen.Q<Label>("forecast-total");Assert.That(forecast,Is.Not.Null);Assert.That(Displayed(forecast),Is.True,context+" demand/goal forecast");
            CollectionAssert.AreEqual(new[]{source.Snapshot.Shift.PotentialDemand,source.Snapshot.Campaign.Goal},Regex.Matches(forecast.text,@"\d+").Cast<Match>().Select(match=>int.Parse(match.Value)).ToArray(),context+" forecast counts use the actual readmodel");
        }
        private void AssertVisibleNoSaveWarning(string context)
        {
            var warnings=Root.Query<Label>().ToList().Where(label=>Displayed(label)&&label.text!=null&&label.text.IndexOf("без сохранения",StringComparison.OrdinalIgnoreCase)>=0).ToArray();
            Assert.That(warnings.Length,Is.GreaterThan(0),context+" warning must be actually visible; text on the hidden Home header is insufficient");
            foreach(var warning in warnings){Assert.That(warning.worldBound.height,Is.GreaterThan(0),context);Contained(warning.worldBound,Root.worldBound,context+" no-save warning "+warning.name);}
            if(panel.Loading.IsVisible){var title=Root.Q<Label>("loading-title");Assert.That(Displayed(title),Is.True);Assert.That(title.text.IndexOf("без сохранения",StringComparison.OrdinalIgnoreCase),Is.GreaterThanOrEqualTo(0),context+" foreground loader must preserve no-save status");}
        }

        private void AssertAcceptedWallet(int money,string context)
        {
            var wallet=Root.Q<Label>("hud");Assert.That(wallet.text,Is.EqualTo(money.ToString()),context);
            var coin=wallet.style.backgroundImage.value.sprite;Assert.That(coin,Is.Not.Null,context+" semantic currency artwork");
            Assert.That(coin.texture,Is.SameAs(Resources.Load<Texture2D>("UIReference/LineIcons/coin")),context+" source coin icon instead of a duplicate text glyph");
        }

        [UnityTest] public IEnumerator DeployedOnlyWarehouseIsEmptyAndCannotOfferAStoreAction()
        {
            EquipmentViewport();source.Publish(Data(GamePage.Kitchen,equipment:new EquipmentSnapshot(Array.Empty<EquipmentOffer>(),new[]{new EquipmentItem("installed",StationKind.Prep,"Разделка",true,false,true)},0,true)));Create();yield return null;
            Assert.That(Root.Q<Button>("equipment-open").text,Is.EqualTo("Установить оборудование"));
            Submit(Root.Q<Button>("equipment-open"));yield return null;
            Assert.That(Root.Q("equipment-deploy-installed"),Is.Null);Assert.That(Root.Q("equipment-store-installed"),Is.Null);Assert.That(Text(),Does.Contain("На складе: 0 · На кухне: 1"));
        }
        [UnityTest] public IEnumerator ServiceExplainsObservationAndNewOrderStopListWithoutIdlePopup()
        {
            EquipmentViewport();source.Publish(Data(GamePage.Service,richFixture:true));Create();yield return null;yield return null;
            Assert.That(Root.Q("stop-list"),Is.Not.Null);Assert.That(Root.Q<Label>(className:"stop-list-hint").tooltip,Does.Contain("Принятые"));
            var close=Root.Q<Button>("close-recipe-salad");Assert.That(close.text,Is.EqualTo("Салат\nОстаток уточняется"));Assert.That(close.ClassListContains("selected"),Is.False);
            Submit(close);Assert.That(source.Actions.Last().Kind,Is.EqualTo(GameActionKind.SetRecipeClosed));Assert.That(source.Actions.Last().Flag,Is.True);
            source.Publish(Data(GamePage.Service,richFixture:true,closedRecipes:new[]{"salad"}));yield return null;
            close=Root.Q<Button>("close-recipe-salad");Assert.That(close.text,Is.EqualTo("Салат · Приём закрыт\nОстаток уточняется"));Assert.That(close.ClassListContains("selected"),Is.True);
            Submit(close);Assert.That(source.Actions.Last().Kind,Is.EqualTo(GameActionKind.SetRecipeClosed));Assert.That(source.Actions.Last().Flag,Is.False);
            var chef=Root.Q<Button>("select-timur");Assert.That(chef.tooltip,Does.Contain("Выберите заказ"));Assert.That(chef.Q<Label>("chef-activity-timur").text,Does.StartWith("Сейчас:"));
            int before=source.Actions.Count;Assert.That(chef.resolvedStyle.opacity,Is.EqualTo(1));Submit(chef);Assert.That(source.Actions.Count,Is.EqualTo(before),"Inspecting a chef must not assign an order or change the crew.");
            source.Publish(Data(GamePage.Service,richFixture:false));yield return null;Assert.That(Root.Query<ProgressBar>(className:"station-callout-progress").ToList(),Is.Empty,"Idle stations must not obscure the kitchen with operation bars.");
        }
        [UnityTest] public IEnumerator NarrowActionIconsReserveSpaceForText()
        {
            headerTarget=new RenderTexture(713,718,24);headerTarget.Create();settings.targetTexture=headerTarget;var fit=new ViewportUiScale(settings);fit.Refresh();
            foreach(var page in new[]{GamePage.Shopping,GamePage.Kitchen})
            {
                panel?.Dispose();panel=null;source.Publish(Data(page,richFixture:true));Create();yield return null;yield return null;
                var button=Root.Q<Button>(page==GamePage.Shopping?"buy-cart":"start-shift");Assert.That(button,Is.Not.Null,page.ToString());Assert.That(button.resolvedStyle.paddingLeft,Is.GreaterThanOrEqualTo(40));
            }
        }

        [UnityTest] public IEnumerator WorkProgressIsVisibleEvenWhenAnotherIdleStationIsSelected()
        {
            EquipmentViewport();source.Publish(Data(GamePage.Service,richFixture:true,selectedStation:"assembly-counter"));Create();yield return null;yield return null;
            var bar=Root.Q<ProgressBar>("station-progress");Assert.That(bar,Is.Not.Null);Assert.That(Displayed(bar),Is.True);Assert.That(bar.value,Is.EqualTo(50));
            source.Publish(Data(GamePage.Service,richFixture:false));yield return null;Assert.That(Root.Query<ProgressBar>(className:"station-callout-progress").ToList(),Is.Empty,"Finished operations remove their bars.");
        }

        [UnityTest] public IEnumerator EveryWorkingStationGetsItsOwnProgressAndFinishedBarsAreRemoved()
        {
            EquipmentViewport();source.Publish(Data(GamePage.Service,richFixture:true,selectedStation:"assembly-counter",simultaneousWork:true));Create();yield return null;yield return null;
            var bars=Root.Query<ProgressBar>(className:"station-callout-progress").ToList();Assert.That(bars.Count,Is.EqualTo(2));CollectionAssert.AreEquivalent(new[]{25f,50f},bars.Select(b=>b.value));foreach(var bar in bars)Assert.That(Displayed(bar),Is.True);
            source.Publish(Data(GamePage.Service,richFixture:true,selectedStation:"assembly-counter"));yield return null;Assert.That(Root.Query<ProgressBar>(className:"station-callout-progress").ToList().Count,Is.EqualTo(1));
        }

        [UnityTest] public IEnumerator InjectedLocaleChangesTextWithoutChangingTheScreenOrActions()
        {
            source.Publish(Data(GamePage.MainMenu));var baseline=RHK.Localization.DefaultText.Entries;
            string key=baseline.Single(p=>p.Value=="Новая игра").Key;
            var locale=new RHK.Localization.LocalizationCatalog("en",baseline,new Dictionary<string,string>{{key,"New game"}});
            panel=new GamePanel(Root,source,new Audio(),()=>{},()=>{},campaignActions:flow,localization:locale);yield return null;yield return null;
            Assert.That(Root.Q<Button>("new-game").text,Is.EqualTo("New game"));Assert.That(source.Snapshot.Page,Is.EqualTo(GamePage.MainMenu));Assert.That(source.Actions,Is.Empty);Assert.That(flow.Actions,Is.Empty);
        }
        [UnityTest] public IEnumerator LocalizedArtworkUsesMappedTextureAndReleasesOnlyOwnedSprites()
        {
            var expected=Resources.Load<Texture2D>("UIReference/LineIcons/gear");Assert.That(expected,Is.Not.Null);
            var locale=new RHK.Localization.LocalizationCatalog("en",RHK.Localization.DefaultText.Entries,images:new[]{new RHK.Localization.LocalizedImage("en","default","logo","UIReference/LineIcons/gear")});
            var art=new ReferenceArtwork(locale);var first=art.GetSprite("logo");Assert.That(first.texture,Is.SameAs(expected));Assert.That(art.GetSprite("logo"),Is.SameAs(first));art.Dispose();yield return null;
            Assert.That(first==null,Is.True);Assert.That(expected!=null,Is.True,"Borrowed Resources texture must remain alive.");Assert.Throws<ObjectDisposedException>(()=>art.GetSprite("logo"));
            using(var ru=new ReferenceArtwork())Assert.That(ru.GetSprite("logo").texture,Is.SameAs(Resources.Load<Texture2D>("UIReference/TitleWordmark")));
        }

        private string Text()=>string.Join("\n",Root.Query<Label>().ToList().Select(label=>label.text));
        [UnityTest] public IEnumerator FeedbackPackage_StopListAndFreeStockAreDistinctAndAllClosedIsExplicit()
        {
            EquipmentViewport();source.Publish(Data(GamePage.Service,richFixture:true,closedRecipes:new[]{"salad","burger","soup"}));Create();yield return null;yield return null;
            foreach(var id in new[]{"salad","burger","soup"})Assert.That(Root.Q<Button>("close-recipe-"+id).text,Does.Contain("Приём закрыт"));
            Assert.That(Root.Q<Label>("admission-assumption").tooltip,Does.Contain("Новые заказы не принимаются"));
            source.Publish(Data(GamePage.Service,richFixture:true,closedRecipes:new[]{"salad"}));yield return null;
            Assert.That(Root.Q<Label>("admission-assumption").text,Does.Contain("без резервов"));Assert.That(Root.Q<Button>("close-recipe-burger").text,Does.Not.Contain("Приём закрыт"));
        }
        [UnityTest] public IEnumerator FeedbackPackage_ResultExplainsWhySeventeenDeliveriesDoNotReachFourteenOnTime()
        {
            EquipmentViewport();source.Publish(Data(GamePage.Results,richFixture:true,goalOverride:14,resultOverride:new ResultSave{ShiftNumber=6,Delivered=17,OnTimeDelivered=9,GoalDelivered=9,LateDelivered=8,GoalReached=false,Stars=0,Money=200}));Create();yield return null;yield return null;
            Assert.That(Root.Q<Label>("result-goal-summary").text,Is.EqualTo("В срок: 9 / 14 · Цель не выполнена"));
            Assert.That(Root.Q("result-delivered").Q<Label>("finance-value").text,Is.EqualTo("17"));Assert.That(Root.Q("result-on-time").Q<Label>("finance-value").text,Is.EqualTo("9 / 14"));
            Assert.That(Root.Q<Button>("open-upgrades"),Is.Null);RequireVisibleGeometry(Root.Q<Button>("retry-shift"),"retry after unmet on-time goal");
        }
        [UnityTest] public IEnumerator FeedbackPackage_RouteDiagnosticNamesTargetEvenWhenOnlyRecipeTokenResolves()
        {
            EquipmentViewport();source.Publish(Data(GamePage.Kitchen,richFixture:true,preparationIssues:new[]{new PreparationIssue(FailureCode.Unreachable,"unknown-target:soup",true)}));Create();yield return null;yield return null;
            Assert.That(Text(),Does.Contain("Суп"));Assert.That(Text(),Does.Contain("Холодильник →"));Assert.That(Text(),Does.Not.Contain("Нет доступного пути: Станция"));
            var state=Data(GamePage.Kitchen,richFixture:true);var fridge=state.Shift.Stations.First(st=>st.Kind==StationKind.Fridge);var prep=state.Shift.Stations.First(st=>st.Kind==StationKind.Prep);
            source.Publish(Data(GamePage.Kitchen,richFixture:true,preparationIssues:new[]{new PreparationIssue(FailureCode.Unreachable,"zone:"+fridge.Id,true),new PreparationIssue(FailureCode.Unreachable,"zone:"+prep.Id,true)}));yield return null;yield return null;
            var message=Root.Q<Label>(className:"placement-issues").text;Assert.That(message,Does.Contain("Холодильник"));Assert.That(message,Does.Contain("Разделка"));Assert.That(message,Does.Contain("подход "+(fridge.Access.X+1)+", "+(fridge.Access.Y+1)));

        }
        static OrderSnapshot[] CompactQueueOrders(int waiting=8)
        {
            var result=new List<OrderSnapshot>{new OrderSnapshot(1,"soup","kitchen",0,650,0,1,OrderStatus.Active,assignedChefId:"timur",queueIndex:0,startedTick:1)};
            for(int index=0;index<waiting;index++)result.Add(new OrderSnapshot(index+2,"cheese-salad","kitchen",0,650,0,0,OrderStatus.Active,assignedChefId:"timur",queueIndex:index+1));
            result.Add(new OrderSnapshot(20,"sandwich","kitchen",0,650,0,0,OrderStatus.Active,assignedChefId:"anya",queueIndex:0));return result.ToArray();
        }
        [UnityTest] public IEnumerator CompactService_InlineQueuesToolbarAndPopupFitWithoutShrinkingKitchen()
        {
            System.IO.Directory.CreateDirectory("../outputs/COMPACT-SERVICE-QUEUES-QA/ui");var fit=new ViewportUiScale(settings);
            foreach(var size in new[]{new Vector2Int(1920,1080),new Vector2Int(1280,720),new Vector2Int(800,600),new Vector2Int(844,390)})
            {
                panel?.Dispose();settings.targetTexture=null;if(headerTarget!=null){headerTarget.Release();UnityEngine.Object.Destroy(headerTarget);}headerTarget=new RenderTexture(size.x,size.y,24);headerTarget.Create();settings.targetTexture=headerTarget;fit.SetPreferred(1);
                source.Publish(Data(GamePage.Service,richFixture:true,activeCount:9,customOrders:CompactQueueOrders()));panel=new GamePanel(Root,source,new Audio(),()=>{},()=>{},applyScale:fit.SetPreferred,campaignActions:flow,gameDisplay:new DisplayStub());for(int frame=0;frame<6;frame++)yield return null;
                string context=size.ToString();var kitchen=Root.Q("world-area");var header=Root.Q(className:"game-header");var timer=Root.Q("service-timer");
                Assert.That(header.parent.name,Is.EqualTo("inspector-backdrop"));Assert.That(header.worldBound.width,Is.EqualTo(header.parent.worldBound.width).Within(1));Assert.That(header.worldBound.xMin,Is.GreaterThanOrEqualTo(kitchen.worldBound.xMax));
                Assert.That(Root.Q<Label>("service-money"),Is.Null);Assert.That(Displayed(Root.Q("page-title")),Is.False);Contained(timer.worldBound,kitchen.worldBound,context+" timer on kitchen");
                Assert.That(Root.Q<Label>("service-delivered").text,Is.EqualTo(source.Snapshot.Shift.OnTimeDelivered+"/"+source.Snapshot.Shift.Goal));Assert.That(Root.Q<Button>("pause-shift").text,Is.Empty);Assert.That(Root.Q<Button>("fullscreen").text,Is.Empty);
                var lane=Root.Q("chef-lane-timur");Assert.That(lane.Query<ScrollView>().ToList(),Is.Empty,"Queue has no native scrollbars");var row=Root.Q("chef-queue-timur");var first=Root.Q<Button>("queue-chip-2");var second=Root.Q<Button>("queue-chip-3");var more=Root.Q<Button>("queue-more-timur");
                Assert.That(row.Children().Count(e=>e is Button&&Displayed(e)),Is.EqualTo(3));Assert.That(first.worldBound.yMin,Is.EqualTo(second.worldBound.yMin).Within(.5f));Assert.That(second.worldBound.yMin,Is.EqualTo(more.worldBound.yMin).Within(.5f));Assert.That(first.worldBound.xMax,Is.LessThanOrEqualTo(second.worldBound.xMin));Assert.That(second.worldBound.xMax,Is.LessThanOrEqualTo(more.worldBound.xMin));Contained(more.worldBound,lane.worldBound,context+" inline more");
                float height=kitchen.worldBound.height;Assert.That(height,Is.GreaterThan(Root.worldBound.height*.56f),context+" kitchen remains the main field");var before=kitchen.worldBound;
                CaptureTo("../outputs/COMPACT-SERVICE-QUEUES-QA/ui/closed-"+size.x+"x"+size.y+".png",size);
                Submit(more);for(int frame=0;frame<5;frame++)yield return null;var popup=Root.Q("queue-popover");Assert.That(popup,Is.Not.Null);Assert.That(popup.Query<ScrollView>().ToList(),Is.Empty);Contained(popup.worldBound,Root.worldBound,context+" full popup");Assert.That(popup.worldBound.yMax,Is.LessThanOrEqualTo(row.worldBound.yMin));Assert.That(kitchen.worldBound,Is.EqualTo(before),"Opening the queue does not change the kitchen viewport");Assert.That(panel.Navigation.IsWorldInputBlocked,Is.False,"Queue is nonmodal");
                var hit=Root.panel.Pick(popup.worldBound.center);Assert.That(hit==popup||popup.Contains(hit),Is.True,"Popup owns pointer input over kitchen");
                CaptureTo("../outputs/COMPACT-SERVICE-QUEUES-QA/ui/open-"+size.x+"x"+size.y+".png",size);
                if(Root.Q<Button>("queue-popup-next")!=null){Submit(Root.Q<Button>("queue-popup-next"));for(int frame=0;frame<3;frame++)yield return null;}
                Submit(Root.Q<Button>("queue-popup-order-9"));yield return null;Assert.That(Root.Q("queue-popover"),Is.Null);Assert.That(Root.Q("selected-order-detail").Contains(Root.Q("order-9")),Is.True);Assert.That(source.Actions,Is.Empty,"Inspecting a queue never changes order assignment or priority");
            }
        }
        [UnityTest] public IEnumerator CompactService_PopupUpdatesDismissesAndReleasesScreenOwnership()
        {
            EquipmentViewport();source.Publish(Data(GamePage.Service,richFixture:true,customOrders:CompactQueueOrders(),pause:PauseReason.Manual));Create();for(int frame=0;frame<5;frame++)yield return null;
            var more=Root.Q<Button>("queue-more-timur");Submit(more);for(int frame=0;frame<3;frame++)yield return null;
            source.Publish(Data(GamePage.Service,richFixture:true,customOrders:CompactQueueOrders(3),pause:PauseReason.Manual));for(int frame=0;frame<3;frame++)yield return null;Assert.That(Root.Q<Label>(className:"queue-popup-title").text,Does.Contain("3 заказа"));Assert.That(Root.Q<Button>("queue-popup-order-9"),Is.Null);
            using(var escape=KeyDownEvent.GetPooled(new Event{type=EventType.KeyDown,keyCode=KeyCode.Escape})){escape.target=Root;Root.SendEvent(escape);}yield return null;Assert.That(Root.Q("queue-popover"),Is.Null);Assert.That(Root.focusController.focusedElement,Is.SameAs(more));Assert.That(source.Actions,Is.Empty);Assert.That(source.Snapshot.Shift.PauseReasons,Is.EqualTo(PauseReason.Manual));
            Submit(more);yield return null;using(var click=PointerDownEvent.GetPooled(new Event{type=EventType.MouseDown,button=0})){var world=Root.Q("world-area");click.target=world;world.SendEvent(click);}yield return null;Assert.That(Root.Q("queue-popover"),Is.Null);
            Submit(more);yield return null;source.Publish(Data(GamePage.Service,richFixture:true,customOrders:CompactQueueOrders(2)));yield return null;Assert.That(Root.Q("queue-popover"),Is.Null);Assert.That(Displayed(more),Is.False);
            source.Publish(Data(GamePage.Service,richFixture:true,customOrders:CompactQueueOrders()));yield return null;Submit(more);yield return null;source.Publish(Data(GamePage.Results));yield return null;Assert.That(Root.Q("queue-popover"),Is.Null);Assert.That(Root.Query<VisualElement>(className:"anchored-popup").ToList(),Is.Empty);
        }
        private static void Submit(VisualElement element)
        {Assert.That(element,Is.Not.Null);using(var submit=NavigationSubmitEvent.GetPooled()){submit.target=element;element.SendEvent(submit);}}
        [UnityTest] public IEnumerator CampaignReplay_CompletedCardsHaveReachableButtonsAndNeverUnlockFutureShifts()
        {
            var best=Enumerable.Range(1,3).Select(n=>new CampaignResultView(new ResultSave{ShiftNumber=n,Stars=2,GoalReached=true})).ToArray();
            foreach(var size in new[]{new Vector2Int(1280,720),new Vector2Int(800,600),new Vector2Int(844,390)})
            {
                panel?.Dispose();settings.targetTexture=null;if(headerTarget!=null){headerTarget.Release();UnityEngine.Object.Destroy(headerTarget);}headerTarget=new RenderTexture(size.x,size.y,24);headerTarget.Create();settings.targetTexture=headerTarget;var fit=new ViewportUiScale(settings);fit.Refresh();
                source.Publish(Data(GamePage.Campaign,campaignShift:4,includeResult:false,bestResults:best));panel=new GamePanel(Root,source,new Audio(),()=>{},()=>{},applyScale:fit.SetPreferred,campaignActions:flow);for(int frame=0;frame<5;frame++)yield return null;
                Assert.That(Root.Q<Button>("campaign-replay-4"),Is.Null);Assert.That(Root.Q<Button>("campaign-replay-5"),Is.Null);
                var scroll=Root.Q<ScrollView>("campaign-scroll");var button=Root.Q<Button>("campaign-replay-3");Assert.That(button,Is.Not.Null);scroll.ScrollTo(button);for(int frame=0;frame<4;frame++)yield return null;
                RequireVisibleGeometry(button,"Replay completed shift at "+size);Assert.That(scroll.contentViewport.worldBound.Contains(button.worldBound.center),Is.True);var picked=Root.panel.Pick(button.worldBound.center);Assert.That(picked==button||button.Contains(picked),Is.True,"Replay button receives real input, not a card overlay");
                int count=flow.Actions.Count;Submit(button);yield return null;Assert.That(flow.Actions.Count,Is.EqualTo(count+1));Assert.That(flow.Actions.Last().Kind,Is.EqualTo(GameActionKind.ReplayCampaignShift));Assert.That(flow.Actions.Last().Value,Is.EqualTo(3));
                source.Publish(Data(GamePage.Campaign,campaignShift:4,includeResult:false,bestResults:best,canSelectReplay:false));yield return null;Assert.That(button.enabledInHierarchy,Is.False,"Busy/running context updates on the same board");
                System.IO.Directory.CreateDirectory("../outputs/REPLAY-SHIFTS-QA/ui");CaptureTo("../outputs/REPLAY-SHIFTS-QA/ui/board-"+size.x+"x"+size.y+".png",size);
            }
        }
        [UnityTest] public IEnumerator CampaignReplay_ReturnIsVisibleOnResultsAndMainMenuWithoutAnUpgradeTransition()
        {
            EquipmentViewport();source.Publish(Data(GamePage.Results,isReplay:true));Create();for(int n=0;n<4;n++)yield return null;
            Assert.That(Root.Q<Button>("open-upgrades"),Is.Null);var back=Root.Q<Button>("return-campaign");RequireVisibleGeometry(back,"Replay result return");Contained(back.worldBound,Root.worldBound,"Replay result return stays on screen");Submit(back);yield return null;Assert.That(flow.Actions.Last().Kind,Is.EqualTo(GameActionKind.ReturnToCampaign));
            source.Publish(Data(GamePage.MainMenu,isReplay:true));yield return null;Assert.That(Root.Q<Button>("campaign-progress").text,Is.EqualTo("Вернуться в кампанию"));Submit(Root.Q<Button>("campaign-progress"));yield return null;Assert.That(flow.Actions.Last().Kind,Is.EqualTo(GameActionKind.ReturnToCampaign));
            source.Publish(Data(GamePage.Menu,isReplay:true));yield return null;Assert.That(Root.Q<Button>("home").text,Is.EqualTo("В кампанию"));Submit(Root.Q<Button>("home"));yield return null;Assert.That(flow.Actions.Last().Kind,Is.EqualTo(GameActionKind.ReturnToCampaign));
        }
        [UnityTest] public IEnumerator CampaignReplay_CurrentWalletIsSeparateFromTheHistoricalReport()
        {
            source.Publish(Data(GamePage.Results,wallet:777));Create();for(int n=0;n<3;n++)yield return null;
            Assert.That(Root.Q<Label>("hud").text,Does.Contain("777"));Assert.That(source.Snapshot.Campaign.CurrentResult.Money,Is.EqualTo(74));
            source.Publish(Data(GamePage.Results,wallet:-15));yield return null;Assert.That(Root.Q<Label>("hud").text,Does.Contain("-15"));Assert.That(Root.Q<Button>("open-upgrades").enabledInHierarchy,Is.False);
        }
        [UnityTest] public IEnumerator CampaignReplay_OriginalScenarioConditionsRemainVisibleDuringCompactPreparation()
        {
            foreach(var size in new[]{new Vector2Int(800,600),new Vector2Int(844,390)})
            {
                panel?.Dispose();settings.targetTexture=null;if(headerTarget!=null){headerTarget.Release();UnityEngine.Object.Destroy(headerTarget);}headerTarget=new RenderTexture(size.x,size.y,24);headerTarget.Create();settings.targetTexture=headerTarget;var fit=new ViewportUiScale(settings);fit.Refresh();
                source.Publish(Data(GamePage.Menu,richFixture:true,isReplay:true));panel=new GamePanel(Root,source,new Audio(),()=>{},()=>{},applyScale:fit.SetPreferred,campaignActions:flow);
                foreach(var page in new[]{GamePage.Menu,GamePage.Shopping,GamePage.Kitchen})foreach(int shift in new[]{5,7})
                {
                    string condition=CampaignScenarios.Condition(shift);source.Publish(Data(page,richFixture:true,isReplay:true,campaignShift:shift,campaignCondition:condition));for(int frame=0;frame<4;frame++)yield return null;
                    Assert.That(Root.Q<Label>("shift-condition").text,Does.Contain(CampaignScenarios.Condition(shift)));Assert.That(Root.Q<Label>("eyebrow").text,Does.Contain("Повтор"));ValidateReferenceScreen(size,settings.scale,page);
                }
            }
        }
        private static GameSnapshot Data(GamePage page,CampaignSaveStatus status=CampaignSaveStatus.Ready,UpgradeFlags selected=UpgradeFlags.None,UpgradeFlags owned=UpgradeFlags.None,bool allowed=true,bool hasBackup=false,bool complete=false,TutorialStep tutorial=TutorialStep.Complete,bool tutorialVisible=false,PauseReason pause=PauseReason.None,bool includeResult=true,bool volatileMode=false,string campaignTitle=null,string campaignCondition=null,bool richFixture=false,string selectedStation="fridge",int shiftMoney=74,int activeCount=3,bool cartPaid=false,string[] draftMenu=null,EquipmentSnapshot equipment=null,IEnumerable<PreparationIssue> preparationIssues=null,bool simultaneousWork=false,IEnumerable<string> closedRecipes=null,DemandOutlook outlook=null,bool decisionFixture=false,DecisionForecast decisions=null,DecisionLessonView lesson=null,int campaignShift=0,bool manualQueue=false,bool afterHours=false,OrderSnapshot[] customOrders=null,int? customTick=null,bool failedResult=false,ResultSave resultOverride=null,int? goalOverride=null,bool isReplay=false,bool canSelectReplay=true,int progressShiftNumber=0,CampaignResultView[] bestResults=null,int? wallet=null)
        {
            var plan=CampaignPlans.Default();var stations=plan.Stations.Select(s=>new StationPlacement(s.Id,s.ZoneId,(StationKind)s.Kind,new Cell(s.X,s.Y),s.Rotation)).ToArray();
            var cells=Enumerable.Range(0,8).SelectMany(y=>Enumerable.Range(0,10).Select(x=>new Cell(x,y)));var layout=new KitchenLayout(10,8,new[]{new ZoneDefinition("kitchen",cells,new Cell(2,0))},stations);
            var crew=plan.Crew.Select(c=>new ChefAssignment(c.ChefId,c.ZoneId,new Cell(c.X,c.Y))).ToArray();
            var phase=page==GamePage.Service?ShiftPhase.Running:page==GamePage.Results?ShiftPhase.Closed:ShiftPhase.Preparation;
            var orderRecipes=draftMenu??(activeCount>3?new[]{"cheese-salad","sandwich","stew"}:new[]{"salad","burger","soup"});
            var orderViews=richFixture&&page==GamePage.Service?Enumerable.Range(0,activeCount).Select(index=>new OrderSnapshot(index+1,orderRecipes[index%3],"kitchen",decisionFixture?index*10:index*50,(afterHours?2614+index*50:650+index*50),0,0,OrderStatus.Active,waitReason:decisionFixture?OrderWaitReason.Station:OrderWaitReason.None,assignedChefId:manualQueue&&index<3?"anya":null,queueIndex:manualQueue&&index<3?index:-1,startedTick:manualQueue&&index==0?0:-1)).ToArray():Array.Empty<OrderSnapshot>();
            if(customOrders!=null)orderViews=customOrders;
            int sampleTick=customTick??(afterHours?2401:(outlook?.Tick??(activeCount>3?600:100)));int goal=goalOverride??(complete||activeCount>3?14:6);int potential=complete||activeCount>3?20:10;
            var taskViews=richFixture&&page==GamePage.Service?new[]{new TaskSnapshot(1,1,"anya","fridge",TaskKind.Pickup,TaskPhase.Working,sampleTick-5,sampleTick+5,50,0,new[]{stations.Single(station=>station.Id=="fridge").Access})}:Array.Empty<TaskSnapshot>();
            if(simultaneousWork)taskViews=taskViews.Concat(new[]{new TaskSnapshot(2,2,"timur","prep-counter",TaskKind.Work,TaskPhase.Working,sampleTick-10,sampleTick+30,0,0,new[]{stations.Single(station=>station.Id=="prep-counter").Access})}).ToArray();
            var chefViews=taskViews.Length>0?new[]{new ChefSnapshot("anya","kitchen",stations.Single(station=>station.Id=="fridge").Access,1,IdleReason.None),new ChefSnapshot("timur","kitchen",new Cell(4,5),0,IdleReason.NoCompatibleSkill)}:Array.Empty<ChefSnapshot>();
            var shift=new ShiftSnapshot(1,"qa-independent-campaign-presenter",sampleTick,phase,pause,shiftMoney,0,0,0,0,0,richFixture?potential:0,0,orderViews,Array.Empty<ProductSnapshot>(),chefViews,taskViews,Array.Empty<StockBalance>(),stations,Array.Empty<SimulationEvent>(),goal,closedRecipes:closedRecipes,crew:crew);
            var recipes=new[]{new RecipeOption("salad","Салат",14,5,true,"Разделка и сборка"),new RecipeOption("burger","Бургер",24,10,true,"Плита и сборка"),new RecipeOption("soup","Суп",20,7,true,"Плита и сборка"),new RecipeOption("sandwich","Холодный сэндвич",16,6,true,"Разделка и сборка"),new RecipeOption("stew","Овощное рагу",22,7,true,"Плита"),new RecipeOption("cheese-salad","Сырный салат",19,9,true,"Сборка")};
            recipes=recipes.Select(r=>new RecipeOption(r.Id,r.Name,r.Price,r.Cost,r.Unlocked,r.Steps,stations:PlanningRecipes.All.Single(actual=>actual.Id==r.Id).Steps.Select(step=>step.Station))).ToArray();
            if(richFixture)
            {
                // Independent GDD table literals, not values read from the production catalog.
                var operations=new Dictionary<string,RecipeOperationView[]>
                {
                    ["salad"]=new[]{new RecipeOperationView(StationKind.Prep,70),new RecipeOperationView(StationKind.Assembly,30)},
                    ["burger"]=new[]{new RecipeOperationView(StationKind.Prep,30),new RecipeOperationView(StationKind.Stove,100),new RecipeOperationView(StationKind.Assembly,40)},
                    ["soup"]=new[]{new RecipeOperationView(StationKind.Prep,50),new RecipeOperationView(StationKind.Stove,120),new RecipeOperationView(StationKind.Assembly,20)},
                    ["sandwich"]=new[]{new RecipeOperationView(StationKind.Prep,70),new RecipeOperationView(StationKind.Assembly,30)},
                    ["stew"]=new[]{new RecipeOperationView(StationKind.Prep,80),new RecipeOperationView(StationKind.Stove,90),new RecipeOperationView(StationKind.Assembly,20)},
                    ["cheese-salad"]=new[]{new RecipeOperationView(StationKind.Prep,50),new RecipeOperationView(StationKind.Assembly,50)}
                };
                recipes=recipes.Select(r=>new RecipeOption(r.Id,r.Name,r.Price,r.Cost,r.Unlocked,r.Steps,stations:r.Stations,forecastCount:r.Id=="salad"?4:r.Id=="burger"?3:r.Id=="soup"?3:0,operations:operations[r.Id])).ToArray();
            }
            var people=new[]{new CrewOption("anya","Аня","Холодный · разделка, сборка","chef-prep",RHK.Staff.Contracts.ChefSkill.Cold),new CrewOption("misha","Миша","Холодный · разделка, сборка","chef-cook",RHK.Staff.Contracts.ChefSkill.Cold),new CrewOption("timur","Тимур","Горячий · плита","chef-cook",RHK.Staff.Contracts.ChefSkill.Stove),new CrewOption("vera","Вера","Горячий · плита","chef-prep",RHK.Staff.Contracts.ChefSkill.Stove),new CrewOption("sonya","Соня","Универсал · работа ×1,2","chef-prep",RHK.Staff.Contracts.ChefSkill.Universal),new CrewOption("lev","Лев","Универсал · работа ×1,2","chef-cook",RHK.Staff.Contracts.ChefSkill.Universal)};
            var result=resultOverride!=null?new CampaignResultView(resultOverride):includeResult&&activeCount<=3?new CampaignResultView(new ResultSave{ShiftNumber=complete?ShiftDefinition.Baseline.Last().Number:1,Delivered=complete?14:6,AfterHoursDelivered=afterHours?2:0,OnTimeDelivered=afterHours?6:0,GoalDelivered=afterHours?6:0,Missed=afterHours&&!decisionFixture?2:4,HasDemandBreakdown=decisionFixture,StopListDeclined=decisionFixture?3:0,DemandVersion=decisionFixture?CampaignScenarios.Version:null,PotentialDemand=complete?20:10,Money=failedResult?-5:74,Stars=failedResult?0:1,GoalReached=!failedResult,Revenue=84,FixedCosts=50}):null;
            var previous=richFixture&&page==GamePage.Results?new CampaignResultView(new ResultSave{ShiftNumber=1,AttemptId=1,Seed=1,Delivered=6,Missed=4,PotentialDemand=10,Revenue=84,PurchaseCost=30,FixedCosts=50,Money=224,Stars=1,GoalReached=true,DeliveredElapsedTicks=3000,ConsumedIngredientCost=30}):null;
            if(campaignShift==1)people=people.Where(p=>p.Id=="anya"||p.Id=="timur").ToArray();
            var campaign=new CampaignSnapshot(campaignShift>0?campaignShift:complete?ShiftDefinition.Baseline.Last().Number:activeCount>3?6:1,campaignTitle??(richFixture?"Ограниченная поставка":"QA вечер"),campaignCondition??(richFixture?"Можно купить не более 5 единиц мяса за подготовку. Остатки прошлой смены доступны.":"QA условие"),potential,goal,isComplete:complete,canReplayCompleted:true,canAdvance:allowed,selectedUpgrade:selected,ownedUpgrades:owned,upgradeQuote:new ResourceQuote(14,60,allowed?14:13,Array.Empty<StockItem>()),saveStatus:status,saveMessage:"Тестовый режим сохранения",tutorial:tutorial,tutorialVisible:tutorialVisible,currentResult:result,hasValidBackup:hasBackup,previousAttempt:previous,isVolatile:volatileMode,shifts:ShiftDefinition.Baseline.Select(d=>new CampaignShiftView(d.Number,d.DemandCount,d.Goal)),decisionLesson:lesson,bestResults:bestResults,isReplay:isReplay,canSelectReplay:canSelectReplay,progressShiftNumber:progressShiftNumber,wallet:wallet);
            return new GameSnapshot(page,shift,layout,recipes,people,richFixture?new[]{new CartLine("vegetables","Овощи",3,4,0),new CartLine("greens","Зелень",2,3,0),new CartLine("bun","Булочка",2,3,0),new CartLine("meat","Мясо",5,3,0),new CartLine("broth","Бульон",4,4,0),new CartLine("cheese","Сыр",4,3,0)}:new[]{new CartLine("vegetables","Овощи",3,0,0)},orderRecipes,new[]{"anya","timur"},issues:preparationIssues,selectedStationId:selectedStation,selectedChefId:"anya",hasCampaign:true,canStart:true,cartPaid:cartPaid,campaign:campaign,equipment:equipment,demandOutlook:outlook,decisions:decisions);
        }
        private sealed class ArtworkSpy : IUiArtwork
        {
            private readonly ReferenceArtwork inner=new ReferenceArtwork();public int Disposals;
            public Sprite GetSprite(string key)=>inner.GetSprite(key);
            public void Dispose(){Disposals++;inner.Dispose();}
        }
        private sealed class Source : IPlayableSession
        {
            private Action<GameSnapshot> changed;public readonly List<GameAction>Actions=new List<GameAction>();public GameSnapshot Snapshot{get;private set;}=Data(GamePage.Upgrades);
            public int Subscriptions=>changed?.GetInvocationList().Length??0;public event Action<GameSnapshot>Changed{add=>changed+=value;remove=>changed-=value;}
            public void Publish(GameSnapshot snapshot){Snapshot=snapshot;changed?.Invoke(snapshot);}public CommandResult Execute(GameAction action){Actions.Add(action);return new CommandResult(FailureCode.None);}
            public int AdvanceElapsedMilliseconds(long elapsed)=>throw new InvalidOperationException("Presenter cannot drive simulation.");public PlacementPreview PreviewPlacement(string id,Cell anchor,int rotation)=>throw new InvalidOperationException();public IPlayableSession CreateRetry()=>throw new InvalidOperationException();public void Dispose(){changed=null;}
        }
        private sealed class Flow : ICampaignActions
        {
            public readonly List<GameAction>Actions=new List<GameAction>();public TaskCompletionSource<CommandResult>Pending=new TaskCompletionSource<CommandResult>();public bool Hold;public CancellationToken Token;
            public Task<CommandResult>ExecuteAsync(GameAction action,CancellationToken token){Actions.Add(action);Token=token;return Hold?Pending.Task:Task.FromResult(new CommandResult(FailureCode.None));}
            public Task<CommandResult>WaitForPendingAsync(CancellationToken token){Token=token;return Pending.Task;}
        }
        private sealed class Audio : IGameAudio
        {
            public bool IsReady=>true;public float MusicLevel=>1;public float SfxLevel=>1;public Task PrepareAsync(CancellationToken token,IProgress<float?> progress=null)=>Task.CompletedTask;
            public void SetServiceMusic(int activeOrders, float closingProgress) { }
            public void SetStage(GameAudioStage stage){}public void Play(string cue){}public void SetLevels(float music,float sfx){}public void SetSuspended(bool suspended){}public void StopShiftEffects(){}public void Dispose(){}
        }
    }
}
