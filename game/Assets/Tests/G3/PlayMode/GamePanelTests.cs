using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using RHK.Application.Contracts;
using RHK.Core;
using RHK.Kitchen.Contracts;
using RHK.Orders.Contracts;
using RHK.Staff.Contracts;
using RHK.UI;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace RHK.Tests.G3
{
    public sealed class GamePanelTests
    {
        private GameObject uiObject;
        private PanelSettings settings;
        private UIDocument document;
        private GamePanel panel;
        private IndependentSource source;
        private FakeAudio audio;
        [UnitySetUp]
        public IEnumerator SetUp()
        {
            settings = ScriptableObject.CreateInstance<PanelSettings>(); settings.scaleMode = PanelScaleMode.ConstantPixelSize; settings.scale = 1;settings.themeStyleSheet=Resources.Load<ThemeStyleSheet>("HarnessTheme");
            uiObject = new GameObject("QA playable UI"); uiObject.SetActive(false);
            document = uiObject.AddComponent<UIDocument>(); document.panelSettings = settings;
            document.visualTreeAsset = Resources.Load<VisualTreeAsset>("GameRoot");
            Assert.That(document.visualTreeAsset, Is.Not.Null);
            uiObject.SetActive(true); yield return null;
            source = new IndependentSource(); audio = new FakeAudio();
        }
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            panel?.Dispose(); audio?.Complete();
            if (uiObject != null) UnityEngine.Object.Destroy(uiObject);
            if (settings != null) UnityEngine.Object.Destroy(settings);
            yield return null;
        }
        [UnityTest]
        public IEnumerator ContinueIsAbsentFromLayoutUntilAResumableCampaignExistsAndUpdatesOnTheSamePage()
        {
            source.Publish(Data(GamePage.MainMenu,hasCampaign:false));panel=new GamePanel(Root,source,audio,()=>{},()=>{});yield return null;
            var continuation=Root.Q<Button>("continue-game");var newGame=Root.Q<Button>("new-game");
            Assert.That(continuation.resolvedStyle.display,Is.EqualTo(DisplayStyle.None));Assert.That(continuation.enabledInHierarchy,Is.False);
            float emptyTop=newGame.worldBound.yMin;Assert.That(newGame.resolvedStyle.display,Is.EqualTo(DisplayStyle.Flex));
            source.Publish(Data(GamePage.MainMenu,hasCampaign:true));yield return null;
            Assert.That(Root.Q<Button>("continue-game"),Is.SameAs(continuation));
            Assert.That(continuation.resolvedStyle.display,Is.EqualTo(DisplayStyle.Flex));Assert.That(continuation.enabledInHierarchy,Is.True);
            Assert.That(newGame.worldBound.yMin,Is.GreaterThan(continuation.worldBound.yMax));
            source.Publish(Data(GamePage.MainMenu,hasCampaign:false));yield return null;
            Assert.That(continuation.resolvedStyle.display,Is.EqualTo(DisplayStyle.None));Assert.That(newGame.worldBound.yMin,Is.EqualTo(emptyTop).Within(1));
            Assert.That(source.Commands,Is.Empty,"Rendering save availability must never create or resume a campaign.");
        }
        [UnityTest]
        public IEnumerator MainMenuPreloadsAudioWithoutStartingOrNavigatingCampaign()
        {
            source.Publish(Data(GamePage.MainMenu));audio.Hold=true;
            panel=new GamePanel(Root,source,audio,()=>Assert.Fail("Startup must not create campaign"),()=>{});
            panel.BeginCampaignInitialization();
            Assert.That(audio.Preparations,Is.EqualTo(1));Assert.That(panel.Loading.IsVisible,Is.True);
            panel.BeginCampaignInitialization();Assert.That(audio.Preparations,Is.EqualTo(1));
            audio.Complete();for(int n=0;n<5;n++)yield return null;
            Assert.That(panel.Loading.IsVisible,Is.False);Assert.That(source.Commands,Is.Empty);
            Assert.That(Root.Q<Button>("home-settings"),Is.Not.Null);
        }
        [UnityTest]
        public IEnumerator MainMenuAudioRetryStaysOnMainMenuAndCommonButtonsHaveClickSound()
        {
            source.Publish(Data(GamePage.MainMenu));audio.FailPreparation=true;
            panel=new GamePanel(Root,source,audio,()=>Assert.Fail("Retry must not create campaign"),()=>{});
            panel.BeginCampaignInitialization();for(int n=0;n<3;n++)yield return null;
            Assert.That(Root.Q<Button>("loading-retry").resolvedStyle.display,Is.Not.EqualTo(DisplayStyle.None));
            audio.FailPreparation=false;Submit(Root.Q<Button>("loading-retry"));for(int n=0;n<5;n++)yield return null;
            Assert.That(audio.Preparations,Is.EqualTo(2));Assert.That(source.Commands,Is.Empty);
            audio.Cues.Clear();Submit(Root.Q<Button>("home-settings"));yield return null;
            Assert.That(audio.Cues.Count(x=>x=="ui-click"),Is.EqualTo(1));Assert.That(panel.IsModalOpen,Is.True);
            audio.Cues.Clear();Submit(Root.Q<Button>("settings-close"));yield return null;
            Assert.That(audio.Cues.Count(x=>x=="ui-click"),Is.EqualTo(1));Assert.That(panel.IsModalOpen,Is.False);
            audio.Cues.Clear();var settingsButton=Root.Q<Button>("home-settings");
            using(var press=PointerDownEvent.GetPooled(new Event{type=EventType.MouseDown,button=0})){press.target=settingsButton;settingsButton.SendEvent(press);}
            Assert.That(audio.Cues.Count(x=>x=="ui-click"),Is.EqualTo(1));
        }
        [UnityTest]
        public IEnumerator SettingsOnlyExposeImplementedOptionsAndPreserveStoredFlagsAcrossScaleChanges()
        {
            var storage=new AccessibilityStorage();float actualScale=1;
            panel=new GamePanel(Root,source,audio,()=>{},()=>{},applyScale:v=>actualScale=v,accessibility:storage);
            Submit(Root.Q<Button>("settings"));yield return null;
            Assert.That(Root.Q<Toggle>("screen-shake"),Is.Null);Assert.That(Root.Q<Toggle>("flashes"),Is.Null);
            Assert.That(Root.Q<Button>("settings-preparation"),Is.Null);
            var choice=Root.Q<DropdownField>("ui-scale");choice.value="105%";
            Assert.That(storage.Value.ReduceMotion,Is.True);Assert.That(storage.Value.ReduceFlashes,Is.True);
            Assert.That(storage.Value.UiScale,Is.EqualTo(1.05f));Assert.That(actualScale,Is.EqualTo(1.05f));
            choice.value="90%";Assert.That(storage.Value.UiScale,Is.EqualTo(.9f));
            Submit(Root.Q<Button>("settings-home"));yield return null;
            Assert.That(panel.IsModalOpen,Is.False);
            Assert.That(source.Commands[source.Commands.Count-2].Kind,Is.EqualTo(GameActionKind.CloseSettings));
            Assert.That(source.Commands.Last().Kind,Is.EqualTo(GameActionKind.Navigate));Assert.That(source.Commands.Last().Page,Is.EqualTo(GamePage.MainMenu));
        }
        [UnityTest]
        public IEnumerator NativeScaleDropdownUsesSharedThemeAndKeyboardSelectionWithoutHorizontalOverflow()
        {
            var storage=new AccessibilityStorage();panel=new GamePanel(Root,source,audio,()=>{},()=>{},accessibility:storage);
            Submit(Root.Q<Button>("settings"));yield return null;
            var choice=Root.Q<DropdownField>("ui-scale");choice.Focus();
            using(var submit=NavigationSubmitEvent.GetPooled()){submit.target=choice;choice.SendEvent(submit);}
            yield return null;yield return null;
            var menu=Root.panel.visualTree.Q(className:GenericDropdownMenu.ussClassName);Assert.That(menu,Is.Not.Null);
            var outer=menu.Q(className:GenericDropdownMenu.containerOuterUssClassName);
            Assert.That(outer.resolvedStyle.backgroundColor,Is.EqualTo((Color)new Color32(255,243,216,255)));
            var rows=menu.Query<VisualElement>(className:GenericDropdownMenu.itemUssClassName).ToList();Assert.That(rows.Count,Is.EqualTo(3));
            var scroll=menu.Q<ScrollView>();Assert.That(scroll.contentContainer.worldBound.width,Is.LessThanOrEqualTo(scroll.contentViewport.worldBound.width+1));
            Assert.That(scroll.horizontalScroller.resolvedStyle.display,Is.EqualTo(DisplayStyle.None));
            var focused=Root.panel.focusController.focusedElement as VisualElement;Assert.That(focused,Is.Not.Null);
            using(var move=NavigationMoveEvent.GetPooled(Vector2.down)){move.target=focused;focused.SendEvent(move);}
            using(var submit=NavigationSubmitEvent.GetPooled()){submit.target=focused;focused.SendEvent(submit);}
            yield return null;
            Assert.That(storage.Saves,Is.EqualTo(1));Assert.That(panel.IsModalOpen,Is.True);
            Assert.That(Root.panel.visualTree.Q(className:GenericDropdownMenu.ussClassName),Is.Null);
            choice.Focus();using(var submit=NavigationSubmitEvent.GetPooled()){submit.target=choice;choice.SendEvent(submit);}yield return null;
            focused=Root.panel.focusController.focusedElement as VisualElement;
            using(var cancel=NavigationCancelEvent.GetPooled()){cancel.target=focused;focused.SendEvent(cancel);}yield return null;
            Assert.That(panel.IsModalOpen,Is.True);Assert.That(Root.panel.visualTree.Q(className:GenericDropdownMenu.ussClassName),Is.Null);
        }
        private sealed class AccessibilityStorage:IAccessibilitySettingsRepository
        {
            public AccessibilityPreferences Value=new AccessibilityPreferences(1,true,true);
            public AccessibilityPreferences LoadAccessibility()=>Value;
            public int Saves;
            public void SaveAccessibility(AccessibilityPreferences value){Value=value;Saves++;}
        }

        [UnityTest]
        public IEnumerator G3_UI_001_EveryPageCanRenderWithAnIndependentSourceAndClickItsOwnTypedAction()
        {
            panel = new GamePanel(Root, source, audio, () => { }, () => { });
            var pages = new[] { GamePage.Menu, GamePage.Shopping, GamePage.Kitchen, GamePage.Service, GamePage.Results };
            var controls = new[] { "recipe-salad", "plus-vegetables", "chef-anya", "priority-7", "results-home" };
            var kinds = new[] { GameActionKind.ToggleRecipe, GameActionKind.SetCartQuantity, GameActionKind.ToggleChef, GameActionKind.TogglePriority, GameActionKind.Navigate };
            for (int i = 0; i < pages.Length; i++)
            {
                source.Publish(Data(pages[i])); yield return null;
                var before = source.Snapshot;
                Submit(Root.Q<Button>(controls[i]));
                Assert.That(source.Commands.Last().Kind, Is.EqualTo(kinds[i]));
                Assert.That(source.Snapshot, Is.SameAs(before), "Presenter cannot mutate a read model to simulate backend acceptance.");
                Assert.That(Root.Q<Button>("home").text, Is.EqualTo("Главное меню"));
            }
        }
        [UnityTest]
        public IEnumerator G3_UI_002_TenPresenterLifetimesDoNotMultiplyCommandsOrRetainOldSubscriptions()
        {
            for (int cycle = 0; cycle < 10; cycle++)
            {
                CloneRoot(); source.Publish(Data(GamePage.Menu));
                panel = new GamePanel(Root, source, audio, () => { }, () => { });
                Assert.That(source.Subscriptions, Is.EqualTo(1));
                var button = Root.Q<Button>("recipe-salad");var step=Root.Q<Button>("step-Shopping");Submit(button);
                Assert.That(source.Commands.Count, Is.EqualTo(cycle + 1));
                panel.Dispose(); panel.Dispose(); panel = null;
                Assert.That(source.Subscriptions, Is.Zero);
                ReattachRetired(button); Submit(button);ReattachRetired(step);Submit(step);yield return null;
                Assert.That(source.Commands.Count, Is.EqualTo(cycle + 1));
            }
        }
        [UnityTest]
        public IEnumerator G3_UI_003_DisposedSourceCannotReplaceNewHudAndOldScreenButtonCannotSendIntoNewPage()
        {
            panel = new GamePanel(Root, source, audio, () => { }, () => { });
            var oldButton = Root.Q<Button>("recipe-salad");
            source.Publish(Data(GamePage.Shopping, money: 321)); yield return null;
            ReattachRetired(oldButton); int commands = source.Commands.Count; Submit(oldButton);
            Assert.That(source.Commands.Count, Is.EqualTo(commands));
            panel.Dispose(); CloneRoot();
            var next = new IndependentSource(); next.Publish(Data(GamePage.Shopping, money: 432));
            panel = new GamePanel(Root, next, audio, () => { }, () => { });
            source.Publish(Data(GamePage.Menu, money: 999)); yield return null;
            Assert.That(Root.Q<Label>("hud").text, Does.Contain("432"));
            Assert.That(Root.Q<IntegerField>("qty-vegetables"), Is.Not.Null);
            Assert.That(source.Subscriptions, Is.Zero);
        }
        [UnityTest]
        public IEnumerator G3_UI_004_SettingsBlockBackgroundKeyboardAndEscapeClosesOnlyTheOwnedWindow()
        {
            source.Publish(Data(GamePage.Service)); panel = new GamePanel(Root, source, audio, () => { }, () => { });
            Submit(Root.Q<Button>("settings")); yield return null;
            Assert.That(source.Commands.Last().Kind, Is.EqualTo(GameActionKind.OpenSettings));
            Assert.That(panel.IsModalOpen, Is.True);
            Assert.That(Root.Q("screens-layer").style.filter.value.Count,Is.EqualTo(1),"All windows blur the shared screen layer, not their own controls.");
            int count = source.Commands.Count; Submit(Root.Q<Button>("priority-7")); Submit(Root.Q<Button>("pause-shift"));
            Assert.That(source.Commands.Count, Is.EqualTo(count));
            using (var key = KeyDownEvent.GetPooled(new Event { type = EventType.KeyDown, keyCode = KeyCode.Escape })) { key.target = Root; Root.SendEvent(key); }
            yield return null;
            Assert.That(source.Commands.Last().Kind, Is.EqualTo(GameActionKind.CloseSettings));
            Assert.That(source.Commands.Count(action => action.Kind == GameActionKind.CloseSettings), Is.EqualTo(1));
            Assert.That(panel.IsModalOpen, Is.False);
            Assert.That(Root.Q("screens-layer").style.filter.value.Count,Is.Zero,"Closing the last modal restores a sharp screen.");
        }
        [UnityTest]
        public IEnumerator G3_UI_005_CancelledOrDisposedAudioLoadingCannotStartANewCampaignOnLateCompletion()
        {
            source.Publish(Data(GamePage.MainMenu, hasCampaign: false)); audio.Hold = true;
            int newGames = 0; panel = new GamePanel(Root, source, audio, () => newGames++, () => { });
            Submit(Root.Q<Button>("new-game"));
            Assert.That(panel.Loading.IsRunning, Is.True);
            Assert.That(newGames, Is.Zero);
            panel.Loading.Cancel(); Assert.That(audio.Token.IsCancellationRequested, Is.True);
            audio.Complete(); yield return null; yield return null;
            Assert.That(newGames, Is.Zero);
            Assert.That(panel.Loading.IsVisible, Is.False);
            Submit(Root.Q<Button>("new-game"));
            Assert.That(panel.Loading.IsRunning, Is.True);
            panel.Dispose();
            audio.Progress.Report(.9f); audio.Complete(); yield return null; yield return null;
            Assert.That(newGames, Is.Zero);
            Assert.That(source.Subscriptions, Is.Zero);
        }
        [UnityTest]
        public IEnumerator G3_UI_006_NewCampaignNeedsConfirmationAndCancelDoesNotInvokeComposition()
        {
            source.Publish(Data(GamePage.MainMenu, hasCampaign: true));
            int newGames = 0; panel = new GamePanel(Root, source, audio, () => newGames++, () => { });
            Submit(Root.Q<Button>("new-game")); yield return null;
            Assert.That(newGames, Is.Zero); Assert.That(panel.Navigation.WindowCount, Is.EqualTo(1));
            Submit(Root.Q<Button>("new-game-cancel")); yield return null;
            Assert.That(newGames, Is.Zero);
            Submit(Root.Q<Button>("new-game")); yield return null;
            Submit(Root.Q<Button>("new-game-confirm")); yield return null; yield return null;
            Assert.That(newGames, Is.EqualTo(1));
            Assert.That(source.Commands.Any(action => action.Kind == GameActionKind.Start), Is.False);
        }
        [UnityTest]
        public IEnumerator G3_UI_007_ADeletedOrderRowCannotSendItsOldPriorityCallbackWhileOtherRowsRemainActive()
        {
            source.Publish(Data(GamePage.Service)); panel = new GamePanel(Root, source, audio, () => { }, () => { });
            var old = Root.Q<Button>("priority-7");
            source.Publish(Data(GamePage.Service, orderId: 8)); yield return null;
            Assert.That(Root.Q<Button>("priority-7"), Is.Null);
            ReattachRetired(old); int count = source.Commands.Count; Submit(old);
            Assert.That(source.Commands.Count, Is.EqualTo(count));
            Submit(Root.Q<Button>("priority-8"));
            Assert.That(source.Commands.Last().TargetId, Is.EqualTo("8"));
        }
        [UnityTest]
        public IEnumerator G3_UI_008_FieldFocusOwnsKeyboardAndPartialOrLockedMenuCannotSubmitNext()
        {
            source.Publish(Data(GamePage.Menu, partialMenu: true)); panel = new GamePanel(Root, source, audio, () => { }, () => { });
            int count = source.Commands.Count;
            Submit(Root.Q<Button>("next-menu")); Submit(Root.Q<Button>("recipe-sandwich"));
            Assert.That(source.Commands.Count, Is.EqualTo(count));
            source.Publish(Data(GamePage.Shopping)); yield return null;
            Root.Q<IntegerField>("qty-vegetables").Focus(); yield return null;
            Assert.That(panel.IsKeyboardCaptured, Is.True);
            panel.FocusWorld(); yield return null;
            Assert.That(panel.IsKeyboardCaptured, Is.False);
        }
        private VisualElement Root => document.rootVisualElement;
        private void CloneRoot() { Root.Clear(); Resources.Load<VisualTreeAsset>("GameRoot").CloneTree(Root); }
        private void ReattachRetired(Button button)
        {
            button.RemoveFromHierarchy(); Root.Add(button); button.SetEnabled(true);
            Assert.That(button.panel, Is.Not.Null, "A detached element could hide a leaked callback.");
            Assert.That(button.enabledInHierarchy, Is.True);
        }
        private static void Submit(Button button)
        {
            Assert.That(button, Is.Not.Null);
            using (var submit = NavigationSubmitEvent.GetPooled()) { submit.target = button; button.SendEvent(submit); }
        }
        internal static GameSnapshot Data(GamePage page, int money = 220, bool hasCampaign = true, bool partialMenu = false, long orderId = 7)
        {
            var cells = Enumerable.Range(0, 8).SelectMany(y => Enumerable.Range(0, 10).Select(x => new Cell(x, y)));
            var stations = new[] { new StationPlacement("fridge", "kitchen", StationKind.Fridge, new Cell(0, 6)),
                new StationPlacement("prep-counter", "kitchen", StationKind.Prep, new Cell(0, 2)),
                new StationPlacement("single-stove", "kitchen", StationKind.Stove, new Cell(4, 6)),
                new StationPlacement("assembly-counter", "kitchen", StationKind.Assembly, new Cell(4, 1)),
                new StationPlacement("serving-hatch", "kitchen", StationKind.Hatch, new Cell(6, 8)) };
            var layout = new KitchenLayout(10, 8, new[] { new ZoneDefinition("kitchen", cells, new Cell(2, 0)) }, stations);
            var crew = new[] { new ChefAssignment("anya", "kitchen", new Cell(2, 0)), new ChefAssignment("timur", "kitchen", new Cell(3, 0)) };
            var phase = page == GamePage.Service ? ShiftPhase.Running : page == GamePage.Results ? ShiftPhase.Closed : ShiftPhase.Preparation;
            var orders = page == GamePage.Service ? new[] { new OrderSnapshot(orderId, "salad", "kitchen", 0, 650, 0, 0, OrderStatus.Active) } : Array.Empty<OrderSnapshot>();
            var shift = new ShiftSnapshot(1, "qa-g3-independent-ui", 100, phase, PauseReason.None, money, 0, 0, 0, 0, 0, 1, 0,
                orders, Array.Empty<ProductSnapshot>(), crew.Select(person => new ChefSnapshot(person.ChefId, person.ZoneId, person.Spawn, 0, IdleReason.NoAcceptedOrder)),
                Array.Empty<TaskSnapshot>(), Array.Empty<StockBalance>(), stations, Array.Empty<SimulationEvent>(), 6, crew: crew);
            var recipes = new[] { new RecipeOption("salad", "Салат", 14, 5, true, "Разделка7с · сборка3с", new[] { StationKind.Prep, StationKind.Assembly }),
                new RecipeOption("burger", "Бургер", 24, 10, true, "Разделка3с · плита10с · сборка4с"),
                new RecipeOption("soup", "Суп", 20, 7, true, "Разделка5с · плита12с · сборка2с"),
                new RecipeOption("sandwich", "Сэндвич", 16, 6, false, "Плита7с · сборка3с") };
            var people = new[] { new CrewOption("anya", "Аня", "Холодный", "chef-prep",RHK.Staff.Contracts.ChefSkill.Cold), new CrewOption("misha", "Миша", "Холодный", "chef-prep",RHK.Staff.Contracts.ChefSkill.Cold),
                new CrewOption("timur", "Тимур", "Горячий", "chef-cook",RHK.Staff.Contracts.ChefSkill.Stove), new CrewOption("vera", "Вера", "Горячий", "chef-cook",RHK.Staff.Contracts.ChefSkill.Stove),
                new CrewOption("sonya", "Соня", "Универсал", "chef-prep",RHK.Staff.Contracts.ChefSkill.Universal), new CrewOption("lev", "Лев", "Универсал", "chef-cook",RHK.Staff.Contracts.ChefSkill.Universal) };
            var cart = new[] { new CartLine("vegetables", "Овощи", 3, 0, 5), new CartLine("greens", "Зелень", 2, 0, 2) };
            return new GameSnapshot(page, shift, layout, recipes, people, cart,
                partialMenu ? new[] { "burger", "soup" } : new[] { "salad", "burger", "soup" }, new[] { "anya", "timur" },
                selectedStationId: "fridge", selectedChefId: "anya", hasCampaign: hasCampaign, canStart: true);
        }
        private sealed class IndependentSource : IPlayableSession
        {
            private Action<GameSnapshot> changed;
            public GameSnapshot Snapshot { get; private set; } = Data(GamePage.Menu);
            public readonly List<GameAction> Commands = new List<GameAction>();
            public int Subscriptions => changed?.GetInvocationList().Length ?? 0;
            public event Action<GameSnapshot> Changed { add => changed += value; remove => changed -= value; }
            public void Publish(GameSnapshot snapshot) { Snapshot = snapshot; changed?.Invoke(snapshot); }
            public CommandResult Execute(GameAction action) { Commands.Add(action); return new CommandResult(FailureCode.None); }
            public int AdvanceElapsedMilliseconds(long milliseconds) => throw new InvalidOperationException("Presenter cannot run simulation.");
            public PlacementPreview PreviewPlacement(string id, Cell anchor, int rotation) => throw new InvalidOperationException("UI cannot choose placement geometry on its own.");
            public IPlayableSession CreateRetry() => throw new InvalidOperationException("Composition owns retries.");
            public void Dispose() { changed = null; }
        }
        private sealed class FakeAudio : IGameAudio
        {
            private TaskCompletionSource<bool> pending;
            public bool Hold,FailPreparation;
            public int Preparations;
            public readonly List<string> Cues=new List<string>();
            public CancellationToken Token;
            public IProgress<float?> Progress;
            public bool IsReady => !Hold;
            public float MusicLevel => .5f;
            public float SfxLevel => .5f;
            public Task PrepareAsync(CancellationToken cancellation, IProgress<float?> progress = null)
            { Preparations++;Token = cancellation; Progress = progress; if(FailPreparation)return Task.FromException(new InvalidOperationException("Audio unavailable"));if (!Hold) return Task.CompletedTask; pending = new TaskCompletionSource<bool>(); return pending.Task; }
            public void Complete() { pending?.TrySetResult(true); }
            public void SetServiceMusic(int activeOrders, float closingProgress) { }
            public void SetStage(GameAudioStage stage) { }
            public void Play(string cue) { Cues.Add(cue); }
            public void SetLevels(float music, float sfx) { }
            public void SetSuspended(bool suspended) { }
            public void StopShiftEffects() { }
            public void Dispose() { }
        }
    }
}
