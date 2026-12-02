using System;
using System.Linq;
using NUnit.Framework;
using RHK.Campaign.Contracts;
using RHK.Economy;
using RHK.Economy.Contracts;
using RHK.Kitchen;
using RHK.Kitchen.Contracts;
using RHK.Orders;
using RHK.Staff;
using RHK.Staff.Contracts;

namespace RHK.Tests.G2
{
    public sealed class StockAndEconomyTests
    {
        [Test]
        public void G2_STOCK_001_OnlyOneOrderCanReserveTheLastCompleteBundleAndARefusalIsAtomic()
        {
            var stock = new StockLedger(new[] { Item("vegetables", 2), Item("greens", 1) });
            var bundle = new[] { Item("vegetables", 1), Item("greens", 1) };
            Assert.That(stock.TryReserve(1, bundle), Is.True);
            Assert.That(stock.TryReserve(2, bundle), Is.False);
            Assert.That(stock.Available("zone", "vegetables"), Is.EqualTo(1));
            Assert.That(stock.Available("zone", "greens"), Is.Zero);
            Assert.That(stock.Reserved(1, "vegetables"), Is.EqualTo(1));
            Assert.That(stock.Reserved(2, "vegetables"), Is.Zero);
            Assert.That(stock.TryReserve(1, bundle), Is.False);
            Assert.That(stock.Release(1), Is.True);
            Assert.That(stock.Release(1), Is.False);
            Assert.That(stock.Available("zone", "vegetables"), Is.EqualTo(2));
            Assert.That(stock.Available("zone", "greens"), Is.EqualTo(1));
        }

        [Test]
        public void G2_STOCK_002_ConsumedRawNeverReturnsOnCancellationAndCannotBeConsumedTwice()
        {
            var stock = new StockLedger(new[] { Item("vegetables", 2), Item("greens", 1) });
            Assert.That(stock.TryReserve(1, new[] { Item("vegetables", 1), Item("greens", 1) }), Is.True);
            Assert.That(stock.Consume(1), Is.True);
            Assert.That(stock.Consume(1), Is.False);
            Assert.That(stock.Release(1), Is.False);
            Assert.That(stock.Available("zone", "vegetables"), Is.EqualTo(1));
            Assert.That(stock.Available("zone", "greens"), Is.Zero);
            Assert.That(stock.Consumed("zone", "vegetables"), Is.EqualTo(1));
            Assert.That(stock.Consumed("zone", "greens"), Is.EqualTo(1));
        }

        [Test]
        public void G2_STOCK_003_StockIsLocalAndDuplicateIngredientEntriesCannotEvadeTheFullBundleCheck()
        {
            var stock = new StockLedger(new[] { Item("vegetables", 2), new StockItem("other", "greens", 5) });
            Assert.That(stock.TryReserve(1, new[] { Item("vegetables", 1), Item("greens", 1) }), Is.False);
            Assert.That(stock.TryReserve(2, new[] { Item("vegetables", 2), Item("vegetables", 1) }), Is.False);
            Assert.That(stock.Available("zone", "vegetables"), Is.EqualTo(2));
            Assert.That(stock.Available("other", "greens"), Is.EqualTo(5));
        }

        [Test]
        public void G2_STOCK_004_OverflowDuringAddCannotLeaveAnEarlierIngredientPartiallyAdded()
        {
            var stock = new StockLedger(new[] { Item("vegetables", int.MaxValue) });
            Assert.Throws<OverflowException>(() => stock.Add(new[] { Item("greens", 1), Item("vegetables", 1) }));
            Assert.That(stock.Available("zone", "greens"), Is.Zero);
            Assert.That(stock.Available("zone", "vegetables"), Is.EqualTo(int.MaxValue));
        }

        [Test]
        public void G2_TASK_001_StaleTaskCannotReleaseAStationThatANewerTaskOwns()
        {
            var reservations = new StationReservations();
            Assert.That(reservations.TryClaim("stove", 1), Is.True);
            Assert.That(reservations.TryClaim("stove", 2), Is.False);
            Assert.That(reservations.Release("stove", 1), Is.True);
            Assert.That(reservations.TryClaim("stove", 2), Is.True);
            Assert.That(reservations.Release("stove", 1), Is.False);
            Assert.That(reservations.Owner("stove"), Is.EqualTo(2));
        }

        [TestCase(74, true)]
        [TestCase(73, false)]
        public void G2_ECON_001_MinimumQuoteAggregatesSharedRawBeforeSubtractingEligibleStock(int money, bool allowed)
        {
            var menu = BaselineRecipes.All.Where(recipe => new[] { "salad", "burger", "soup" }.Contains(recipe.Id));
            var quote = EconomyRules.Quote(money, UpgradeFlags.SharpKnife, menu,
                new[] { Item("vegetables", 1), Item("meat", 1), new StockItem("other", "greens", 100) }, "zone");
            Assert.That(quote.MinimumCost, Is.EqualTo(14));
            Assert.That(quote.RemainingMoney, Is.EqualTo(money - 60));
            Assert.That(quote.Allowed, Is.EqualTo(allowed));
            Assert.That(quote.WarnForecast, Is.True);
        }

        [Test]
        public void G2_ECON_002_OneServingCosts22WhileFourServingForecastIsOnlyAWarning()
        {
            var menu = BaselineRecipes.All.Take(3);
            var quote = EconomyRules.Quote(82, UpgradeFlags.SharpKnife, menu, Array.Empty<StockItem>(), "zone");
            Assert.That(quote.MinimumCost, Is.EqualTo(22));
            Assert.That(quote.ForecastCost, Is.EqualTo(88));
            Assert.That(quote.Allowed, Is.True);
            Assert.That(quote.WarnForecast, Is.True);
        }

        [Test]
        public void G2_ECON_003_ReceiptRejectsWrongRefundAndDuplicatePaymentAndRefund()
        {
            var wallet = new WalletLedger(220);
            Assert.That(wallet.Buy("cart-1", 12), Is.True);
            Assert.That(wallet.Buy("cart-1", 12), Is.False);
            Assert.That(wallet.Refund("cart-1", 999), Is.False);
            Assert.That(wallet.Money, Is.EqualTo(208));
            Assert.That(wallet.PurchaseCost, Is.EqualTo(12));
            Assert.That(wallet.Refund("cart-1", 12), Is.True);
            Assert.That(wallet.Refund("cart-1", 12), Is.False);
            Assert.That(wallet.Buy("cart-1", 12), Is.False, "A refunded receipt cannot be replayed as a new purchase.");
            Assert.That(wallet.Money, Is.EqualTo(220));
            Assert.That(wallet.PurchaseCost, Is.Zero);
        }

        [Test]
        public void G2_ECON_004_OneOrderHasOneFinancialTerminalOutcomeAndFixedCostsAreChargedOnce()
        {
            var wallet = new WalletLedger(220);
            Assert.That(wallet.Deliver(1, 24), Is.True);
            Assert.That(wallet.Deliver(1, 24), Is.False);
            Assert.That(wallet.Lose(1), Is.False);
            Assert.That(wallet.Lose(2), Is.True);
            Assert.That(wallet.Deliver(2, 24), Is.False);
            Assert.That(wallet.Close(), Is.True);
            Assert.That(wallet.Close(), Is.False);
            Assert.That(wallet.Money, Is.EqualTo(192));
            Assert.That(wallet.Revenue, Is.EqualTo(24));
            Assert.That(wallet.Fines, Is.EqualTo(2));
            Assert.That(wallet.FixedCosts, Is.EqualTo(50));
        }

        [Test]
        public void G2_ECON_005_ArithmeticFailureDoesNotConsumeTheReceiptOrPartiallyCommitTheWallet()
        {
            var wallet = new WalletLedger(int.MaxValue);
            Assert.Throws<OverflowException>(() => wallet.Deliver(1, 1));
            Assert.That(wallet.Money, Is.EqualTo(int.MaxValue));
            Assert.That(wallet.Revenue, Is.Zero);
            Assert.That(wallet.Buy("make-room", 1), Is.True);
            Assert.That(wallet.Deliver(1, 1), Is.True, "A failed transaction must leave its terminal receipt unclaimed.");
            Assert.That(wallet.Money, Is.EqualTo(int.MaxValue));
            Assert.That(wallet.Revenue, Is.EqualTo(1));
        }

        [Test]
        public void G2_DATA_001_ApprovedSixRecipesAndSixShiftTargetsMatchTheIndependentBaselineTable()
        {
            Assert.That(BaselineRecipes.Version, Is.EqualTo("gdd-0.14-v1"));
            var expected = new[] { "salad|14|0|70,30", "burger|24|0|30,100,40", "soup|20|0|50,120,20", "sandwich|16|2|70,30", "stew|22|3|80,90,20", "cheese-salad|19|4|50,50" };
            CollectionAssert.AreEqual(expected, BaselineRecipes.All.Select(recipe => recipe.Id + "|" + recipe.Price + "|" + recipe.UnlockedAfterShift + "|" + string.Join(",", recipe.Steps.Select(step => step.BaseTicks))));
            CollectionAssert.AreEqual(new[] { 10, 14, 16, 17, 18, 20 }, ShiftDefinition.Baseline.Select(shift => shift.DemandCount));
            CollectionAssert.AreEqual(new[] { 6, 9, 10, 11, 12, 14 }, ShiftDefinition.Baseline.Select(shift => shift.Goal));
            CollectionAssert.AreEquivalent(new[] { "vegetables:3", "greens:2", "bun:2", "meat:5", "broth:4", "cheese:4" }, EconomyRules.Prices.Select(pair => pair.Key + ":" + pair.Value));
        }

        [Test]
        public void G2_STAFF_001_RosterHasSixFixedDistinctPeopleWithTwoOfEachProfile()
        {
            Assert.That(StaffRoster.All.Select(chef => chef.Id), Is.Unique);
            Assert.That(StaffRoster.All.Count, Is.EqualTo(6));
            Assert.That(StaffRoster.All.Count(chef => chef.Skills == ChefSkill.Cold), Is.EqualTo(2));
            Assert.That(StaffRoster.All.Count(chef => chef.Skills == ChefSkill.Stove), Is.EqualTo(2));
            Assert.That(StaffRoster.All.Count(chef => chef.IsUniversal), Is.EqualTo(2));
            Assert.That(StaffRoster.CanWork(StaffRoster.All.Single(chef => chef.Id == "timur"), ChefSkill.Prep), Is.False);
            Assert.That(StaffRoster.CanWork(StaffRoster.All.Single(chef => chef.Id == "timur"), ChefSkill.Stove), Is.True);
        }

        private static StockItem Item(string ingredient, int quantity) => new StockItem("zone", ingredient, quantity);
    }
}
