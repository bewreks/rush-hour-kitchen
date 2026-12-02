using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RHK.Core;
using RHK.Kitchen;
using RHK.Kitchen.Contracts;
using RHK.Staff;

namespace RHK.Tests.G2
{
    public sealed class GeometryAndTimingTests
    {
        [TestCase(0, 3, 2, 5, 3)]
        [TestCase(1, 2, 3, 6, 5)]
        [TestCase(2, 3, 2, 5, 6)]
        [TestCase(3, 2, 3, 3, 5)]
        public void G2_PLACE_001_AssemblyOccupiesWholeTilesAndChoosesTheCorrectAdjacentAccessCell(int rotation, int width, int height, int accessX, int accessY)
        {
            var station = new StationPlacement("assembly", "zone", StationKind.Assembly, new Cell(4, 4), rotation);
            Assert.That(station.Width, Is.EqualTo(width));
            Assert.That(station.Height, Is.EqualTo(height));
            Assert.That(station.Access, Is.EqualTo(new Cell(accessX, accessY)));
            Assert.That(station.Anchor, Is.EqualTo(new Cell(4, 4)));
        }

        [TestCase(0, 6, 4)]
        [TestCase(1, 4, 6)]
        [TestCase(2, 3, 4)]
        [TestCase(3, 4, 3)]
        public void G2_PLACE_002_EvenWidthAccessTieUsesTheLowerCell(int rotation, int accessX, int accessY)
        {
            var station = new StationPlacement("prep", "zone", StationKind.Prep, new Cell(4, 4), rotation);
            Assert.That(station.Access, Is.EqualTo(new Cell(accessX, accessY)));
        }

        [Test]
        public void G2_PLACE_003_TwentyThousandReversibleStepsAndFourRotationsDoNotDrift()
        {
            var initial = new StationPlacement("assembly", "zone", StationKind.Assembly, new Cell(3, 3));
            var layout = Layout(10, 8, new[] { initial });
            var current = initial;
            for (int step = 0; step < 20000; step++)
            {
                current = current.WithAnchor(new Cell(current.Anchor.X + (step % 2 == 0 ? 1 : -1), current.Anchor.Y));
                Assert.That(PlacementRules.Validate(layout, current).Allowed, Is.True);
            }
            for (int rotation = 0; rotation < 4; rotation++) current = current.Rotate(1);
            Assert.That(current.Anchor, Is.EqualTo(initial.Anchor));
            Assert.That(current.Rotation, Is.EqualTo(initial.Rotation));
            Assert.That(current.Width, Is.EqualTo(initial.Width));
            Assert.That(current.Height, Is.EqualTo(initial.Height));
            Assert.That(current.Access, Is.EqualTo(initial.Access));
            Assert.That(layout.Stations.Single().Anchor, Is.EqualTo(initial.Anchor), "Candidate operations must not mutate the confirmed layout.");
        }

        [Test]
        public void G2_PLACE_004_BodiesMayTouchWallsAndEachOtherAndShareAFreeApproach()
        {
            var prep = new StationPlacement("prep", "zone", StationKind.Prep, new Cell(3, 3));
            var stove = new StationPlacement("stove", "zone", StationKind.Stove, new Cell(5, 4));
            var layout = Layout(10, 8, new[] { prep });
            Assert.That(stove.Access, Is.EqualTo(prep.Access));
            Assert.That(PlacementRules.Validate(layout, stove).Allowed, Is.True);
            var wall = new StationPlacement("wall", "zone", StationKind.Prep, new Cell(0, 0));
            Assert.That(PlacementRules.Validate(layout, wall).Allowed, Is.True);
        }

        [Test]
        public void G2_PLACE_005_BodyAndAccessConflictsAreCheckedInBothDirectionsWithoutClamping()
        {
            var prep = new StationPlacement("prep", "zone", StationKind.Prep, new Cell(3, 3));
            var layout = Layout(10, 8, new[] { prep });
            Assert.That(PlacementRules.Validate(layout, new StationPlacement("new", "zone", StationKind.Stove, new Cell(5, 3))).Failure,
                Is.EqualTo(PlacementFailure.AccessBlocked));
            Assert.That(PlacementRules.Validate(layout, new StationPlacement("new", "zone", StationKind.Prep, new Cell(1, 3))).Failure,
                Is.EqualTo(PlacementFailure.AccessBlocked));
            Assert.That(PlacementRules.Validate(layout, new StationPlacement("new", "zone", StationKind.Prep, new Cell(4, 4))).Failure,
                Is.EqualTo(PlacementFailure.BodyOverlap));
            var outside = new StationPlacement("new", "zone", StationKind.Prep, new Cell(9, 0));
            Assert.That(PlacementRules.Validate(layout, outside).Failure, Is.EqualTo(PlacementFailure.OutsideFloor));
            Assert.That(outside.Anchor, Is.EqualTo(new Cell(9, 0)));
        }

        [Test]
        public void G2_PLACE_006_HatchOccupiesNoFloorRowAndApproachTouchesTheLastRow()
        {
            var hatch = new StationPlacement("hatch", "zone", StationKind.Hatch, new Cell(6, 8));
            var layout = Layout(10, 8, new[] { hatch });
            Assert.That(hatch.Access, Is.EqualTo(new Cell(7, 7)));
            Assert.That(PlacementRules.Validate(layout, hatch).Allowed, Is.True);
            var path = KitchenNavigation.FindPath(layout, "zone", new Cell(0, 7), new Cell(9, 7));
            Assert.That(path.Count, Is.EqualTo(10), "The last complete floor row remains navigable under the in-wall hatch.");
            Assert.That(PlacementRules.Validate(layout, hatch.WithAnchor(new Cell(5, 8))).Failure,
                Is.EqualTo(PlacementFailure.FixedStation));
        }

        [TestCase(70, true, true, 68)]
        [TestCase(25, true, true, 24)]
        [TestCase(26, true, true, 25)]
        [TestCase(24, true, true, 24)]
        [TestCase(70, false, false, 70)]
        [TestCase(70, true, false, 84)]
        [TestCase(70, false, true, 56)]
        [TestCase(1, true, true, 1)]
        public void G2_TIME_001_AllWorkModifiersAreAppliedBeforeOneCeiling(int basis, bool universal, bool upgraded, int expected)
        {
            Assert.That(OperationTiming.WorkTicks(basis, universal, upgraded), Is.EqualTo(expected));
        }

        [Test]
        public void G2_TIME_002_NonpositiveOperationsAreRejected()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => OperationTiming.WorkTicks(0, false, false));
            Assert.Throws<ArgumentOutOfRangeException>(() => OperationTiming.WorkTicks(-1, true, true));
        }

        [Test]
        public void G2_MOVE_001_TrainingCarriesFractionalProgressAcrossAllTwentyCells()
        {
            var path = Enumerable.Range(0, 21).Select(x => new Cell(x, 0)).ToArray();
            var ordinary = new RouteMotion(path);
            var trained = new RouteMotion(path, true);
            int ordinaryTicks = 0, trainedTicks = 0;
            while (!ordinary.Arrived && ordinaryTicks < 200) { ordinary.Step(); ordinaryTicks++; }
            while (!trained.Arrived && trainedTicks < 200) { trained.Step(); trainedTicks++; }
            Assert.That(ordinaryTicks, Is.EqualTo(100));
            Assert.That(trainedTicks, Is.EqualTo(87));
            Assert.That(trainedTicks, Is.LessThan(ordinaryTicks), "Per-cell ceiling would erase this entire improvement.");
            Assert.That(ordinary.Position, Is.EqualTo(new Cell(20, 0)));
            Assert.That(trained.Position, Is.EqualTo(new Cell(20, 0)));
        }

        [Test]
        public void G2_MOVE_002_ProgressCrossesEdgesWithoutRoundingOrResettingTheRemainder()
        {
            var motion = new RouteMotion(new[] { new Cell(0, 0), new Cell(1, 0), new Cell(2, 0) }, true);
            for (int tick = 0; tick < 5; tick++) motion.Step();
            Assert.That(motion.Position, Is.EqualTo(new Cell(1, 0)));
            Assert.That(motion.ProgressUnits, Is.EqualTo(115));
            Assert.That(motion.TraversedCells, Is.EqualTo(1));
            for (int tick = 5; tick < 9; tick++) motion.Step();
            Assert.That(motion.Arrived, Is.True);
            Assert.That(motion.Position, Is.EqualTo(new Cell(2, 0)));
        }

        [Test]
        public void G2_MOVE_003_ZeroLengthRouteIsAlreadyArrivedAndMalformedRoutesAreRejected()
        {
            var motion = new RouteMotion(new[] { new Cell(2, 3) }, true);
            Assert.That(motion.Arrived, Is.True);
            for (int i = 0; i < 10; i++) Assert.That(motion.Step(), Is.True);
            Assert.That(motion.Position, Is.EqualTo(new Cell(2, 3)));
            Assert.That(motion.ProgressUnits, Is.Zero);
            Assert.Throws<ArgumentException>(() => new RouteMotion(Array.Empty<Cell>()));
            Assert.Throws<ArgumentException>(() => new RouteMotion(new[] { new Cell(0, 0), new Cell(1, 1) }));
            Assert.Throws<ArgumentException>(() => new RouteMotion(new[] { new Cell(0, 0), new Cell(0, 0) }));
        }

        [Test]
        public void G2_TIME_003_LargeValuesAreComputedWithoutWrappingToANegativeDuration()
        {
            Assert.That(OperationTiming.WorkTicks(int.MaxValue, false, false), Is.EqualTo(int.MaxValue));
            Assert.That(OperationTiming.WorkTicks(int.MaxValue, true, true), Is.EqualTo(2061584302));
            Assert.Throws<OverflowException>(() => OperationTiming.WorkTicks(int.MaxValue, true, false));
        }

        [TestCase(-1)]
        [TestCase(4)]
        public void G2_PLACE_008_StoredOrientationsOutsideTheFourQuarterTurnsAreRejected(int rotation)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new StationPlacement("station", "zone", StationKind.Prep, new Cell(0, 0), rotation));
        }

        [Test]
        public void G2_PLACE_009_AWallHatchCannotBeInitiallyAuthoredOnTheLastFloorRow()
        {
            var layout = Layout(10, 8);
            var valid = new StationPlacement("hatch", "zone", StationKind.Hatch, new Cell(6, 8));
            var onFloor = new StationPlacement("hatch", "zone", StationKind.Hatch, new Cell(6, 7));
            var beyondWall = new StationPlacement("hatch", "zone", StationKind.Hatch, new Cell(6, 9));
            Assert.That(valid.Access, Is.EqualTo(new Cell(7, 7)));
            Assert.That(PlacementRules.Validate(layout, valid).Allowed, Is.True);
            Assert.That(onFloor.Contains(new Cell(7, 7)), Is.True, "This fixture really intrudes into the last floor row.");
            Assert.That(PlacementRules.Validate(layout, onFloor).Allowed, Is.False);
            Assert.That(PlacementRules.Validate(layout, beyondWall).Allowed, Is.False);
        }

        internal static KitchenLayout Layout(int width, int height, IEnumerable<StationPlacement> stations = null, IEnumerable<Cell> blocked = null)
        {
            var cells = Enumerable.Range(0, height).SelectMany(y => Enumerable.Range(0, width).Select(x => new Cell(x, y))).ToArray();
            return new KitchenLayout(width, height, new[] { new ZoneDefinition("zone", cells, new Cell(0, 0)) },
                stations ?? Array.Empty<StationPlacement>(), blocked);
        }
    }
}
