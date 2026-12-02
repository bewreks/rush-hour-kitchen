using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RHK.Core;
using RHK.Kitchen;
using RHK.Kitchen.Contracts;

namespace RHK.Tests.G2
{
    public sealed class NavigationTests
    {
        [Test]
        public void G2_NAV_001_AStarMatchesIndependentBfsOnFixedObstaclesForEveryFreePair()
        {
            var blocked = new HashSet<Cell>
            {
                new Cell(2, 0), new Cell(2, 1), new Cell(2, 3), new Cell(2, 4),
                new Cell(4, 2), new Cell(4, 3), new Cell(1, 4)
            };
            var layout = GeometryAndTimingTests.Layout(6, 6, blocked: blocked);
            var free = Enumerable.Range(0, 6).SelectMany(y => Enumerable.Range(0, 6).Select(x => new Cell(x, y)))
                .Where(cell => !blocked.Contains(cell)).ToArray();
            foreach (var from in free)
            foreach (var to in free)
            {
                int expected = BfsDistance(6, 6, blocked, from, to);
                var path = KitchenNavigation.FindPath(layout, "zone", from, to);
                Assert.That(path.Count == 0 ? -1 : path.Count - 1, Is.EqualTo(expected), from + " -> " + to);
                if (path.Count == 0) continue;
                Assert.That(path[0], Is.EqualTo(from));
                Assert.That(path[path.Count - 1], Is.EqualTo(to));
                for (int i = 1; i < path.Count; i++)
                {
                    Assert.That(Math.Abs(path[i].X - path[i - 1].X) + Math.Abs(path[i].Y - path[i - 1].Y), Is.EqualTo(1));
                    Assert.That(blocked.Contains(path[i]), Is.False);
                }
            }
        }

        [Test]
        public void G2_NAV_002_CardinalRoutingCannotCrossADiagonalGapOrStartInsideABody()
        {
            var blocked = new[] { new Cell(1, 0), new Cell(0, 1) };
            var layout = GeometryAndTimingTests.Layout(3, 3, blocked: blocked);
            Assert.That(KitchenNavigation.FindPath(layout, "zone", new Cell(0, 0), new Cell(1, 1)), Is.Empty);
            Assert.That(KitchenNavigation.FindPath(layout, "zone", new Cell(1, 0), new Cell(1, 0)), Is.Empty);
            Assert.That(KitchenNavigation.FindPath(layout, "zone", new Cell(1, 1), new Cell(2, 2)).Count, Is.EqualTo(3));
        }

        [Test]
        public void G2_NAV_003_AFreeApproachInsideAClosedPocketIsUnreachable()
        {
            var blocked = new[] { new Cell(1, 2), new Cell(3, 2), new Cell(2, 1), new Cell(2, 3) };
            var layout = GeometryAndTimingTests.Layout(5, 5, blocked: blocked);
            Assert.That(KitchenNavigation.FindPath(layout, "zone", new Cell(0, 0), new Cell(2, 2)), Is.Empty);
            Assert.That(KitchenNavigation.FindPath(layout, "zone", new Cell(2, 2), new Cell(2, 2)).Count, Is.EqualTo(1));
        }

        [Test]
        public void G2_NAV_004_ZoneOwnershipPreventsCrossingEvenAcrossAdjacentUnblockedCells()
        {
            var left = Enumerable.Range(0, 4).SelectMany(y => Enumerable.Range(0, 3).Select(x => new Cell(x, y))).ToArray();
            var right = Enumerable.Range(0, 4).SelectMany(y => Enumerable.Range(3, 3).Select(x => new Cell(x, y))).ToArray();
            var layout = new KitchenLayout(6, 4,
                new[] { new ZoneDefinition("left", left, new Cell(0, 0)), new ZoneDefinition("right", right, new Cell(5, 0)) },
                Array.Empty<StationPlacement>());
            Assert.That(KitchenNavigation.FindPath(layout, "left", new Cell(1, 1), new Cell(4, 1)), Is.Empty);
            Assert.That(KitchenNavigation.FindPath(layout, "right", new Cell(4, 1), new Cell(1, 1)), Is.Empty);
            Assert.That(KitchenNavigation.FindPath(layout, "left", new Cell(0, 0), new Cell(2, 3)).Count, Is.EqualTo(6));
        }

        [Test]
        public void G2_NAV_005_StationBodiesBlockPathsButChefPathsMayCoincide()
        {
            var station = new StationPlacement("prep", "zone", StationKind.Prep, new Cell(2, 1));
            var layout = GeometryAndTimingTests.Layout(6, 4, new[] { station });
            var first = KitchenNavigation.FindPath(layout, "zone", new Cell(0, 1), station.Access);
            var second = KitchenNavigation.FindPath(layout, "zone", new Cell(0, 1), station.Access);
            CollectionAssert.AreEqual(first, second);
            Assert.That(first.Count, Is.GreaterThan(5), "A straight path through the equipment body is invalid.");
            foreach (var cell in first)
                Assert.That(cell.X < 2 || cell.X > 3 || cell.Y < 1 || cell.Y > 2, Is.True);
        }

        [Test]
        public void G2_NAV_006_EqualCostPathTieHasAnExplicitGoldenOrder()
        {
            var path = KitchenNavigation.FindPath(GeometryAndTimingTests.Layout(3, 3), "zone", new Cell(0, 0), new Cell(2, 2));
            CollectionAssert.AreEqual(new[] { new Cell(0, 0), new Cell(1, 0), new Cell(2, 0), new Cell(2, 1), new Cell(2, 2) }, path);
        }

        [Test]
        public void G2_PLACE_007_AFootprintCannotStraddleZoneOwnership()
        {
            var left = Enumerable.Range(0, 6).SelectMany(y => Enumerable.Range(0, 5).Select(x => new Cell(x, y))).ToArray();
            var right = Enumerable.Range(0, 6).SelectMany(y => Enumerable.Range(5, 5).Select(x => new Cell(x, y))).ToArray();
            var layout = new KitchenLayout(10, 6,
                new[] { new ZoneDefinition("left", left, new Cell(0, 0)), new ZoneDefinition("right", right, new Cell(9, 0)) },
                Array.Empty<StationPlacement>());
            var candidate = new StationPlacement("prep", "left", StationKind.Prep, new Cell(4, 2));
            Assert.That(PlacementRules.Validate(layout, candidate).Failure, Is.EqualTo(PlacementFailure.WrongZone));
        }

        [Test]
        public void G2_NAV_007_LayoutOwnsItsObstacleSnapshotInsteadOfRetainingACallerList()
        {
            var obstacles = new List<Cell> { new Cell(2, 2) };
            var layout = GeometryAndTimingTests.Layout(4, 4, blocked: obstacles);
            obstacles.Clear(); obstacles.Add(new Cell(3, 3));
            Assert.That(KitchenNavigation.FindPath(layout, "zone", new Cell(2, 1), new Cell(2, 2)), Is.Empty);
            Assert.That(KitchenNavigation.FindPath(layout, "zone", new Cell(3, 2), new Cell(3, 3)).Count, Is.EqualTo(2));
        }

        private static int BfsDistance(int width, int height, HashSet<Cell> blocked, Cell from, Cell to)
        {
            var distance = new Dictionary<Cell, int> { [from] = 0 };
            var queue = new Queue<Cell>(); queue.Enqueue(from);
            while (queue.Count > 0)
            {
                Cell cell = queue.Dequeue();
                if (cell.Equals(to)) return distance[cell];
                foreach (var next in new[] { new Cell(cell.X - 1, cell.Y), new Cell(cell.X + 1, cell.Y), new Cell(cell.X, cell.Y - 1), new Cell(cell.X, cell.Y + 1) })
                {
                    if (next.X < 0 || next.Y < 0 || next.X >= width || next.Y >= height || blocked.Contains(next) || distance.ContainsKey(next)) continue;
                    distance.Add(next, distance[cell] + 1); queue.Enqueue(next);
                }
            }
            return -1;
        }
    }
}
