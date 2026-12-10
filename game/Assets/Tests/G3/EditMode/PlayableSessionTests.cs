using System;
using System.Linq;
using NUnit.Framework;
using RHK.Application;
using RHK.Application.Contracts;
using RHK.Core;

namespace RHK.Tests.G3
{
    public sealed class PlayableSessionTests
    {
        [TestCase("anya","chef-prep")][TestCase("vera","chef-prep")][TestCase("sonya","chef-prep")]
        [TestCase("misha","chef-cook")][TestCase("timur","chef-cook")][TestCase("lev","chef-cook")]
        public void CrewModelsBelongToNamesRatherThanSpecialization(string id,string model)
        {
            using(var session=new PlayableSession(GamePage.Menu))
                Assert.That(session.Snapshot.Crew.Single(c=>c.Id==id).ModelId,Is.EqualTo(model));
        }
        [Test]
        public void G3_SESSION_001_IncompleteDraftMenuSurvivesRepaintsAndCannotCommitOrSkipPreparation()
        {
            using (var session = new PlayableSession(GamePage.Menu))
            {
                Assert.That(session.Execute(new GameAction(GameActionKind.ToggleRecipe, "salad")).Succeeded, Is.True);
                Assert.That(session.Snapshot.DraftMenu.Count, Is.EqualTo(2));
                Assert.That(session.Snapshot.Shift.Menu.Count, Is.EqualTo(3), "An incomplete UI draft must not replace the valid kernel menu.");
                session.Execute(new GameAction(GameActionKind.Navigate, page: GamePage.Menu));
                Assert.That(session.Snapshot.DraftMenu.Count, Is.EqualTo(2));
                Assert.That(session.Execute(new GameAction(GameActionKind.Navigate, page: GamePage.Shopping)).Succeeded, Is.False);
                Assert.That(session.Snapshot.Page, Is.EqualTo(GamePage.Menu));
                Assert.That(session.Execute(new GameAction(GameActionKind.Navigate, page: GamePage.Results)).Succeeded, Is.False);
                Assert.That(session.Snapshot.Page, Is.Not.EqualTo(GamePage.Results));
                session.Execute(new GameAction(GameActionKind.ToggleRecipe, "salad"));
                Assert.That(session.Execute(new GameAction(GameActionKind.Navigate, page: GamePage.Shopping)).Succeeded, Is.True);
                Assert.That(session.Snapshot.Page, Is.EqualTo(GamePage.Shopping));
            }
        }

        [Test]
        public void G3_SESSION_002_PurchaseIsOnceAndEditingTheDraftRefundsOnlyItsReceipt()
        {
            using (var session = new PlayableSession(GamePage.Menu))
            {
                session.Execute(new GameAction(GameActionKind.Navigate, page: GamePage.Shopping));
                session.Execute(new GameAction(GameActionKind.SetCartQuantity, "vegetables", 4));
                Assert.That(session.Execute(new GameAction(GameActionKind.BuyCart)).Succeeded, Is.True);
                Assert.That(session.Snapshot.Shift.Money, Is.EqualTo(208));
                Assert.That(session.Snapshot.CartPaid, Is.True);
                session.Execute(new GameAction(GameActionKind.BuyCart));
                Assert.That(session.Snapshot.Shift.Money, Is.EqualTo(208));
                session.Execute(new GameAction(GameActionKind.SetCartQuantity, "vegetables", 2));
                Assert.That(session.Snapshot.Shift.Money, Is.EqualTo(220));
                Assert.That(session.Snapshot.CartPaid, Is.False);
                Assert.That(session.Snapshot.Cart.Single(line => line.IngredientId == "vegetables").Quantity, Is.EqualTo(2));
                Assert.That(session.Snapshot.Shift.Stock.Where(line => line.IngredientId == "vegetables").Sum(line => line.Available), Is.Zero);
                session.Execute(new GameAction(GameActionKind.SetCartQuantity, "vegetables", 3));
                Assert.That(session.Snapshot.Shift.Money, Is.EqualTo(220));
            }
        }

        [Test]
        public void G3_SESSION_003_PartialCrewIsEditableButCannotStartOrSilentlyChangeFixedKernelSkills()
        {
            using (var session = SuppliedKitchen())
            {
                session.Execute(new GameAction(GameActionKind.ToggleChef, "timur"));
                Assert.That(session.Snapshot.DraftCrew.Count, Is.EqualTo(1));
                Assert.That(session.Snapshot.Shift.CrewAssignments.Count, Is.EqualTo(2));
                Assert.That(session.Execute(new GameAction(GameActionKind.Start)).Succeeded, Is.False);
                Assert.That(session.Snapshot.Shift.Phase, Is.EqualTo(ShiftPhase.Preparation));
                session.Execute(new GameAction(GameActionKind.ToggleChef, "lev"));
                Assert.That(session.Snapshot.DraftCrew.Count, Is.EqualTo(2));
                Assert.That(session.Execute(new GameAction(GameActionKind.Start)).Succeeded, Is.True);
                Assert.That(session.Snapshot.Page, Is.EqualTo(GamePage.Service));
                Assert.That(session.Execute(new GameAction(GameActionKind.ToggleChef, "anya")).Succeeded, Is.False);
            }
        }

        [Test]
        public void G3_SESSION_004_PlacementPreviewAndCommitUseTheSameVerdictAndInvalidCommitDoesNotSnapToAnAllowedCell()
        {
            using (var session = SuppliedKitchen())
            {
                var original = session.Snapshot.Shift.Stations.Single(station => station.Id == "prep-counter");
                var denied = new Cell(9, 7);
                Assert.That(session.PreviewPlacement("prep-counter", denied, 0).Allowed, Is.False);
                Assert.That(session.Execute(new GameAction(GameActionKind.PlaceStation, "prep-counter", value: 0, anchor: denied)).Succeeded, Is.False);
                Assert.That(session.Snapshot.Shift.Stations.Single(station => station.Id == "prep-counter").Anchor, Is.EqualTo(original.Anchor));
                var allowed = new Cell(1, 2);
                Assert.That(session.PreviewPlacement("prep-counter", allowed, 0).Allowed, Is.True);
                Assert.That(session.Execute(new GameAction(GameActionKind.PlaceStation, "prep-counter", value: 0, anchor: allowed)).Succeeded, Is.True);
                Assert.That(session.Snapshot.Shift.Stations.Single(station => station.Id == "prep-counter").Anchor, Is.EqualTo(allowed));
                Assert.That(session.PreviewPlacement("serving-hatch", new Cell(5, 8), 0).Allowed, Is.False);
                Assert.That(session.Execute(new GameAction(GameActionKind.RotateStation, "serving-hatch", 1)).Succeeded, Is.False);
            }
        }

        [Test]
        public void G3_SESSION_005_MainMenuFreezesTheSameAttemptAndContinueKeepsExplicitPauseUntilResume()
        {
            using (var session = SuppliedKitchen())
            {
                session.Execute(new GameAction(GameActionKind.Start));
                session.AdvanceElapsedMilliseconds(0); session.AdvanceElapsedMilliseconds(1000);
                var before = session.Snapshot.Shift;
                session.Execute(new GameAction(GameActionKind.Navigate, page: GamePage.MainMenu));
                Assert.That(session.Snapshot.Shift.PauseReasons & PauseReason.Manual, Is.EqualTo(PauseReason.Manual));
                session.AdvanceElapsedMilliseconds(100000);
                Assert.That(session.Snapshot.Shift.Tick, Is.EqualTo(before.Tick));
                Assert.That(session.Execute(new GameAction(GameActionKind.Resume)).Succeeded, Is.False, "A stale gameplay command cannot resume behind the main menu.");
                session.Execute(new GameAction(GameActionKind.Navigate, page: GamePage.Service));
                Assert.That(session.Snapshot.Page, Is.EqualTo(GamePage.Service));
                Assert.That(session.Snapshot.Shift.AttemptId, Is.EqualTo(before.AttemptId));
                Assert.That(session.Snapshot.Shift.Money, Is.EqualTo(before.Money));
                Assert.That(session.Snapshot.Shift.PauseReasons & PauseReason.Manual, Is.EqualTo(PauseReason.Manual));
                session.AdvanceElapsedMilliseconds(100000);
                Assert.That(session.Snapshot.Shift.Tick, Is.EqualTo(before.Tick));
                Assert.That(session.Execute(new GameAction(GameActionKind.Resume)).Succeeded, Is.True);
                session.AdvanceElapsedMilliseconds(100000);
                Assert.That(session.Snapshot.Shift.Tick, Is.EqualTo(before.Tick));
                session.AdvanceElapsedMilliseconds(100);
                Assert.That(session.Snapshot.Shift.Tick, Is.EqualTo(before.Tick + 1));
            }
        }

        [Test]
        public void G3_SESSION_006_SettingsFocusAndManualRemainIndependentAndResumeCannotBypassSettings()
        {
            using (var session = SuppliedKitchen())
            {
                session.Execute(new GameAction(GameActionKind.Start));
                session.Execute(new GameAction(GameActionKind.TogglePause));
                session.Execute(new GameAction(GameActionKind.OpenSettings));
                session.Execute(new GameAction(GameActionKind.LoseFocus));
                var reasons = PauseReason.Manual | PauseReason.Settings | PauseReason.Focus;
                Assert.That(session.Snapshot.Shift.PauseReasons, Is.EqualTo(reasons));
                Assert.That(session.Execute(new GameAction(GameActionKind.Resume)).Succeeded, Is.False);
                Assert.That(session.Snapshot.Shift.PauseReasons, Is.EqualTo(reasons));
                session.Execute(new GameAction(GameActionKind.CloseSettings));
                Assert.That(session.Snapshot.Shift.PauseReasons, Is.EqualTo(PauseReason.Manual | PauseReason.Focus));
                session.AdvanceElapsedMilliseconds(100000);
                Assert.That(session.Snapshot.Shift.Tick, Is.Zero);
                session.Execute(new GameAction(GameActionKind.Resume));
                Assert.That(session.Snapshot.Shift.PauseReasons, Is.EqualTo(PauseReason.None));
            }
        }

        [Test]
        public void G3_SESSION_007_RetryClearsThePaidAttemptAndOldControllerCannotPublishIntoTheReplacement()
        {
            var old = SuppliedKitchen();
            try
            {
                var initial = old.Snapshot;
                old.Execute(new GameAction(GameActionKind.Start));
                old.AdvanceElapsedMilliseconds(0); old.AdvanceElapsedMilliseconds(5000);
                using (var retry = old.CreateRetry())
                {
                    Assert.That(retry.Snapshot.Page, Is.EqualTo(GamePage.Menu));
                    Assert.That(retry.Snapshot.Shift.Money, Is.EqualTo(220));
                    Assert.That(retry.Snapshot.Shift.AttemptId, Is.GreaterThan(initial.Shift.AttemptId));
                    Assert.That(retry.Snapshot.CartPaid, Is.False);
                    Assert.That(retry.Snapshot.Shift.Orders, Is.Empty);
                    Assert.That(retry.Snapshot.Shift.Tasks, Is.Empty);
                    CollectionAssert.AreEquivalent(initial.DraftMenu, retry.Snapshot.DraftMenu);
                    CollectionAssert.AreEquivalent(initial.DraftCrew, retry.Snapshot.DraftCrew);
                    string before = retry.Snapshot.Shift.ToCanonicalString();
                    Assert.That(old.Execute(new GameAction(GameActionKind.Start)).Failure, Is.EqualTo(FailureCode.Disposed));
                    Assert.That(old.AdvanceElapsedMilliseconds(100000), Is.Zero);
                    Assert.That(retry.Snapshot.Shift.ToCanonicalString(), Is.EqualTo(before));
                }
            }
            finally { old.Dispose(); }
        }

        [Test]
        public void G3_SESSION_008_ForecastUsesFrozenTenOrderCompositionAndPaidCartIsNotCountedAsCarryover()
        {
            // technical-uniform-buckets-v1, seed1: B,S,S,Soup,S,B,S,S,S,B.
            // Six salads + three burgers + one soup need 10veg/6greens/3bun/3meat/1broth.
            using (var session = new PlayableSession(GamePage.Menu))
            {
                Assert.That(session.Snapshot.Recipes.Single(r => r.Id == "salad").ForecastCount, Is.EqualTo(6));
                Assert.That(session.Snapshot.Recipes.Single(r => r.Id == "burger").ForecastCount, Is.EqualTo(3));
                Assert.That(session.Snapshot.Recipes.Single(r => r.Id == "soup").ForecastCount, Is.EqualTo(1));
                session.Execute(new GameAction(GameActionKind.Navigate, page: GamePage.Shopping));
                var quantities = new System.Collections.Generic.Dictionary<string,int> { ["vegetables"] = 10, ["greens"] = 6, ["bun"] = 3, ["meat"] = 3, ["broth"] = 1, ["cheese"] = 0 };
                for (int repeat = 0; repeat < 2; repeat++)
                {
                    Assert.That(session.Execute(new GameAction(GameActionKind.ForecastCart)).Succeeded, Is.True);
                    foreach (var line in session.Snapshot.Cart) Assert.That(line.Quantity, Is.EqualTo(quantities[line.IngredientId]), line.IngredientId);
                    Assert.That(session.Snapshot.Shift.Money, Is.EqualTo(220), "Editing a paid forecast refunds it before recalculation.");
                    Assert.That(session.Execute(new GameAction(GameActionKind.BuyCart)).Succeeded, Is.True);
                    Assert.That(session.Snapshot.Shift.Money, Is.EqualTo(153));
                }
            }
        }

        internal static PlayableSession SuppliedKitchen()
        {
            var session = new PlayableSession(GamePage.Menu);
            Assert.That(session.Execute(new GameAction(GameActionKind.Navigate, page: GamePage.Shopping)).Succeeded, Is.True);
            session.Execute(new GameAction(GameActionKind.ForecastCart));
            Assert.That(session.Execute(new GameAction(GameActionKind.BuyCart)).Succeeded, Is.True);
            Assert.That(session.Execute(new GameAction(GameActionKind.Navigate, page: GamePage.Kitchen)).Succeeded, Is.True);
            return session;
        }
    }
}
