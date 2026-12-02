using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using RHK.Application.Contracts;
using RHK.Core;
using RHK.Kitchen.Contracts;
using RHK.Orders.Contracts;
using RHK.Presentation;
using UnityEngine;
using UnityEngine.TestTools;

namespace RHK.Tests.G3
{
    public sealed class PlayableWorldTests
    {
        private GameObject owner, cameraObject;
        private Camera camera;
        private PlayableKitchenView view;
        private ReadOnlySource source;
        [UnitySetUp] public IEnumerator Setup()
        {
            owner = new GameObject("QA world owner"); cameraObject = new GameObject("QA world camera");
            camera = cameraObject.AddComponent<Camera>(); camera.orthographic = true; camera.orthographicSize = 4;
            camera.transform.SetPositionAndRotation(new Vector3(0, 10, 0), Quaternion.Euler(90, 0, 0));
            var assets = Resources.Load<PlayableSceneAssets>("PlayableSceneAssets");
            Assert.That(assets, Is.Not.Null, "G3Setup must import the actual project models.");
            Assert.That(assets.chefPrep, Is.Not.SameAs(assets.chefCook));
            source = new ReadOnlySource(); view = new PlayableKitchenView(owner.transform, camera, source, assets);
            yield return null;
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            view?.Dispose(); UnityEngine.Object.Destroy(owner); UnityEngine.Object.Destroy(cameraObject); yield return null;
        }
        [UnityTest] public IEnumerator G3_WORLD_001_ActualMeshesFitWholeTilesAtAllFourRotationsAndHatchStaysInWall()
        {
            for (int rotation = 0; rotation < 4; rotation++)
            {
                var snapshot = State(rotation); view.Render(snapshot); yield return null;
                foreach (var station in snapshot.Shift.Stations)
                {
                    var instance = view.Root.Find(station.Id); Assert.That(instance, Is.Not.Null);
                    Assert.That(Vector3.Distance(instance.position, KitchenCoordinateMapper.StationPosition(station)), Is.LessThan(.0001f));
                    var renderers = instance.GetComponentsInChildren<Renderer>(); Assert.That(renderers.Length, Is.GreaterThan(0));
                    var bounds = renderers[0].bounds; foreach (var renderer in renderers.Skip(1)) bounds.Encapsulate(renderer.bounds);
                    if (station.IsFixed)
                    {
                        Assert.That(bounds.min.z, Is.GreaterThanOrEqualTo(-2.151f));
                        Assert.That(bounds.max.z, Is.LessThanOrEqualTo(-1.999f), "Hatch must not reserve a row inside the floor.");
                    }
                    else
                    {
                        Assert.That(bounds.size.x, Is.EqualTo(station.Width * .5f).Within(.012f), station.Id + " X mesh footprint");
                        Assert.That(bounds.size.z, Is.EqualTo(station.Height * .5f).Within(.012f), station.Id + " Z mesh footprint");
                    }
                }
            }
        }
        [UnityTest] public IEnumerator G3_WORLD_002_ApproachArrowIsCardinalAndEntirelyInsideItsOwnCell()
        {
            for (int rotation = 0; rotation < 4; rotation++)
            {
                var snapshot = State(rotation); view.Render(snapshot);
                foreach (var station in snapshot.Shift.Stations)
                {
                    var arrow = view.Root.Find("Access " + station.Id).GetComponent<LineRenderer>();
                    var tail = arrow.GetPosition(0); var tip = arrow.GetPosition(1); var delta = tip - tail;
                    Assert.That(Math.Min(Math.Abs(delta.x), Math.Abs(delta.z)), Is.LessThan(.00001f), station.Id + " diagonal arrow");
                    var center = KitchenCoordinateMapper.CellCenter(station.Access);
                    for (int i = 0; i < arrow.positionCount; i++)
                    {
                        Assert.That(Math.Abs(arrow.GetPosition(i).x - center.x), Is.LessThan(.25f));
                        Assert.That(Math.Abs(arrow.GetPosition(i).z - center.z), Is.LessThan(.25f));
                    }
                    // Project the access centre onto the body rectangle. Imported horizontal axes are negated.
                    float ax = station.Access.X + .5f, ay = station.Access.Y + .5f;
                    var expected = new Vector3(ax - Mathf.Clamp(ax, station.Anchor.X, station.Anchor.X + station.Width), 0,
                        ay - Mathf.Clamp(ay, station.Anchor.Y, station.Anchor.Y + station.Height)).normalized;
                    Assert.That(Vector3.Dot(delta.normalized, expected), Is.GreaterThan(.999f));
                }
            }
            yield return null;
        }
        [UnityTest] public IEnumerator G3_WORLD_003_RayHitsAgreeWithFloorCellsAndActualStationMeshes()
        {
            var state = State(); view.Render(state); yield return null;
            foreach (var cell in new[] { new Cell(0, 0), new Cell(9, 7), new Cell(3, 4) })
            {
                var screen = camera.WorldToScreenPoint(KitchenCoordinateMapper.CellCenter(cell));
                Assert.That(view.TryGetCell(screen.x, screen.y, out var hit), Is.True); Assert.That(hit, Is.EqualTo(cell));
            }
            var outside = camera.WorldToScreenPoint(new Vector3(3, 0, 0));
            Assert.That(view.TryGetCell(outside.x, outside.y, out _), Is.False);
            Assert.That(view.TryGetCell(-100, -100, out _), Is.False);
            var stove = view.Root.Find("single-stove").GetComponentsInChildren<Renderer>();
            var point = camera.WorldToScreenPoint(stove[0].bounds.center);
            Assert.That(view.PickStation(point.x, point.y), Is.EqualTo("single-stove"));
            // Actual G3 viewing direction, with UI leaving only a cropped viewport.
            camera.transform.position = new Vector3(-7, 9, 10);
            camera.transform.rotation = Quaternion.LookRotation(new Vector3(0, .65f, 0) - camera.transform.position, Vector3.up);
            camera.orthographicSize = 3.5f; camera.rect = new Rect(.12f, .18f, .6f, .65f);
            var fridgeRenderers = view.Root.Find("fridge").GetComponentsInChildren<Renderer>();
            var fridgeBounds = fridgeRenderers[0].bounds;
            foreach (var renderer in fridgeRenderers.Skip(1)) fridgeBounds.Encapsulate(renderer.bounds);
            var roof = new Vector3(fridgeBounds.center.x, fridgeBounds.max.y - .01f, fridgeBounds.center.z);
            var roofPoint = camera.WorldToScreenPoint(roof);
            Assert.That(camera.pixelRect.Contains(new Vector2(roofPoint.x, roofPoint.y)), Is.True);
            Assert.That(view.TryGetCell(roofPoint.x, roofPoint.y, out _), Is.False,
                "A tall back-wall object's visible roof can project beyond the floor; object picking still owns that ray.");
            Assert.That(view.PickStation(roofPoint.x, roofPoint.y), Is.EqualTo("fridge"));
        }
        [UnityTest] public IEnumerator G3_WORLD_004_FractionalPathUsesReadModelOnlyAndDisposeDestroysOwnedViews()
        {
            var task = new TaskSnapshot(1, 7, "anya", "fridge", TaskKind.Pickup, TaskPhase.ToSource, 0, 0, 50, 0, new[] { new Cell(2, 0), new Cell(3, 0) });
            var state = State(tasks: new[] { task }); view.Render(state);
            var chef = view.Root.Find("anya");
            Assert.That(chef.position.x, Is.EqualTo(1f).Within(.001f));
            Assert.That(chef.position.z, Is.EqualTo(1.75f).Within(.001f));
            Assert.That(chef.GetComponentInChildren<Animator>().applyRootMotion, Is.False);
            var position = chef.position; view.Render(state, .5f);
            Assert.That(chef.position, Is.EqualTo(position));
            Assert.That(state.Shift.Tick, Is.EqualTo(100));
            var root = view.Root.gameObject; view.Dispose(); view.Dispose(); Assert.That(root.activeSelf, Is.False);
            yield return null; Assert.That(root == null, Is.True);
        }
        [UnityTest] public IEnumerator G3_WORLD_005_PlacementOverlayIsAboveTheActualImportedFloorSurface()
        {
            view.Render(State()); yield return null;
            var room = view.Root.GetChild(0);
            var colliders = room.GetComponentsInChildren<MeshFilter>(true).Where(filter => filter.sharedMesh != null)
                .Select(filter => { var collider = filter.gameObject.AddComponent<MeshCollider>(); collider.sharedMesh = filter.sharedMesh; return collider; }).ToArray();
            Assert.That(colliders.Length, Is.GreaterThan(0)); Physics.SyncTransforms();
            var cell = new Cell(3, 0); var center = KitchenCoordinateMapper.CellCenter(cell);
            var ray = new Ray(center + Vector3.up * 3, Vector3.down);
            bool hitFloor = false; float highestSurface = float.NegativeInfinity;
            foreach (var collider in colliders)
                if (collider.Raycast(ray, out var hit, 4) && hit.normal.y > .9f)
                { hitFloor = true; highestSurface = Math.Max(highestSurface, hit.point.y); }
            Assert.That(hitFloor, Is.True, "The imported room itself must supply the floor, not a QA-generated flat plane.");
            var overlay = view.Root.Find("Placement 3,0"); Assert.That(overlay.gameObject.activeInHierarchy, Is.True);
            Assert.That(overlay.GetComponent<Renderer>().bounds.min.y, Is.GreaterThan(highestSurface + .001f),
                "A valid logical grid can still be invisible when its quad is under the actual rendered floor.");
        }

        private static GameSnapshot State(int rotation = 0, TaskSnapshot[] tasks = null)
        {
            var b = GamePanelTests.Data(GamePage.Kitchen); var s = b.Shift;
            var stations = s.Stations.Select(station => station.IsFixed ? station : station.Rotate(rotation)).ToArray();
            var shift = new ShiftSnapshot(1, "qa-model-oracle", 100, ShiftPhase.Preparation, PauseReason.None, 220, 0, 0, 0, 0, 0, 0, 0,
                s.Orders, s.Products, s.Chefs, tasks ?? Array.Empty<TaskSnapshot>(), s.Stock, stations, s.Events, 6, crew: s.CrewAssignments);
            return new GameSnapshot(GamePage.Kitchen, shift, b.Layout, b.Recipes, b.Crew, selectedStationId: "fridge");
        }
        private sealed class ReadOnlySource : IPlayableSession
        {
            public GameSnapshot Snapshot => GamePanelTests.Data(GamePage.Kitchen);
            public event Action<GameSnapshot> Changed { add { } remove { } }
            public PlacementPreview PreviewPlacement(string id, Cell anchor, int rotation) => new PlacementPreview(Snapshot.Shift.Stations.First(s => s.Id == id).WithAnchor(anchor).Rotate(rotation), true);
            public CommandResult Execute(GameAction command) => throw new InvalidOperationException("Rendering must not issue commands.");
            public int AdvanceElapsedMilliseconds(long elapsed) => throw new InvalidOperationException("Rendering must not advance simulation.");
            public IPlayableSession CreateRetry() => throw new InvalidOperationException();
            public void Dispose() { }
        }
    }
}
