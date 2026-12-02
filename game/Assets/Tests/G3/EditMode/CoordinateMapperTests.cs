using NUnit.Framework;
using RHK.Core;
using RHK.Kitchen.Contracts;
using RHK.Presentation;
using UnityEngine;

namespace RHK.Tests.G3
{
    public sealed class CoordinateMapperTests
    {
        [TestCase(0, 0, 2.25f, 1.75f)]
        [TestCase(9, 0, -2.25f, 1.75f)]
        [TestCase(0, 7, 2.25f, -1.75f)]
        [TestCase(9, 7, -2.25f, -1.75f)]
        public void G3_COORD_001_CellCentersMatchTheIndependentBlenderToUnityCalibration(int x, int y, float worldX, float worldZ)
        {
            var actual = KitchenCoordinateMapper.CellCenter(new Cell(x, y));
            Assert.That(Vector3.Distance(actual, new Vector3(worldX, 0, worldZ)), Is.LessThan(.00001f));
        }

        [Test]
        public void G3_COORD_002_EveryFloorCellRoundTripsAndItsInteriorCannotSnapToANeighbour()
        {
            for (int y = 0; y < 8; y++)
            for (int x = 0; x < 10; x++)
            {
                var cell = new Cell(x, y);
                Vector3 center = KitchenCoordinateMapper.CellCenter(cell);
                Assert.That(KitchenCoordinateMapper.WorldToCell(center), Is.EqualTo(cell));
                Assert.That(KitchenCoordinateMapper.WorldToCell(center + new Vector3(.249f, 0, .249f)), Is.EqualTo(cell));
                Assert.That(KitchenCoordinateMapper.WorldToCell(center - new Vector3(.249f, 0, .249f)), Is.EqualTo(cell));
            }
        }

        [TestCase(2.501f, 0, -1, 4)]
        [TestCase(-2.501f, 0, 10, 4)]
        [TestCase(0, 2.001f, 5, -1)]
        [TestCase(0, -2.001f, 5, 8)]
        public void G3_COORD_003_OutsideFloorHitsRemainOutsideAndAreNotSilentlyClamped(float x, float z, int cellX, int cellY)
        {
            Assert.That(KitchenCoordinateMapper.WorldToCell(new Vector3(x, 0, z)), Is.EqualTo(new Cell(cellX, cellY)));
        }

        [TestCase(0, -.25f, 1f)]
        [TestCase(1, 0f, .75f)]
        [TestCase(2, -.25f, 1f)]
        [TestCase(3, 0f, .75f)]
        public void G3_COORD_004_StationPivotUsesRotatedWholeFootprintAndPreservesOddWidthQuarterCenters(int rotation, float expectedX, float expectedZ)
        {
            var station = new StationPlacement("assembly", "zone", StationKind.Assembly, new Cell(4, 1), rotation);
            Assert.That(Vector3.Distance(KitchenCoordinateMapper.StationPosition(station), new Vector3(expectedX, 0, expectedZ)), Is.LessThan(.00001f));
        }

        [Test]
        public void G3_COORD_005_HatchUsesThePhysicalWallSocketInsteadOfTheOutsideLogicalReservationCenter()
        {
            var hatch = new StationPlacement("hatch", "zone", StationKind.Hatch, new Cell(6, 8));
            var socket = new Vector3(-1.5f, 0, -2.075f);
            Assert.That(Vector3.Distance(KitchenCoordinateMapper.HatchSocket, socket), Is.LessThan(.00001f));
            Assert.That(Vector3.Distance(KitchenCoordinateMapper.StationPosition(hatch), socket), Is.LessThan(.00001f));
            Assert.That(KitchenCoordinateMapper.CellCenter(hatch.Access), Is.EqualTo(new Vector3(-1.25f, 0, -1.75f)));
            Assert.That(KitchenCoordinateMapper.CellCenter(hatch.Access).z - .25f, Is.EqualTo(-2), "Access edge touches the wall, not a row forward.");
        }

        [Test]
        public void G3_COORD_006_LogicalCounterclockwiseRotationMatchesImportedModelAxesAndFourTurnsPreserveFacing()
        {
            Vector3 importedFront = Vector3.left; // Blender+X imported as Unity−X.
            var oneTurn = KitchenCoordinateMapper.StationRotation(1) * importedFront;
            Assert.That(Vector3.Distance(oneTurn, Vector3.back), Is.LessThan(.00001f));
            var quarter = KitchenCoordinateMapper.StationRotation(1);
            Assert.That(Quaternion.Angle(KitchenCoordinateMapper.StationRotation(0), quarter * quarter * quarter * quarter), Is.LessThan(.001f));
        }
    }
}
