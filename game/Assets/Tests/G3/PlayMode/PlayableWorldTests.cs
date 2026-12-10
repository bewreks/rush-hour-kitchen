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
        [UnityTest] public IEnumerator ContactShadingDarkensContactsWithoutDarkeningEmptyViewportOrChangingCameraOwnership()=>ContactShadingCase(true);
        [UnityTest] public IEnumerator ContactShadingHandlesLdrMsaaAndAnAsymmetricViewport()=>ContactShadingCase(false);
        private IEnumerator ContactShadingCase(bool hdr)
        {
            view.Render(State());camera.enabled=false;camera.allowHDR=hdr;camera.transform.position=new Vector3(-7,9,10);camera.transform.LookAt(new Vector3(0,.5f,0));
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.magenta;camera.rect=new Rect(.1f,.2f,.6f,.5f);
            foreach(var t in view.Root.GetComponentsInChildren<Transform>(true))t.gameObject.layer=31;camera.cullingMask=1<<31;
            var target=new RenderTexture(256,256,24,RenderTextureFormat.ARGB32);target.antiAliasing=2;target.Create();camera.targetTexture=target;
            var pixels=new Texture2D(256,256,TextureFormat.RGBA32,false);KitchenAmbientOcclusion effect=null;
            Color32[] Read(){camera.Render();var previous=RenderTexture.active;RenderTexture.active=target;try{pixels.ReadPixels(new Rect(0,0,256,256),0,0);pixels.Apply();return pixels.GetPixels32();}finally{RenderTexture.active=previous;}}
            try
            {
                bool Clear(Color32 c)=>c.r>250&&c.g<5&&c.b>250; // Exclude one-pixel MSAA resolve edges, not empty background.
                var baseline=Read();effect=cameraObject.AddComponent<KitchenAmbientOcclusion>();var changed=Read();int darkened=0,background=0;
                for(int y=32;y<224;y++)for(int x=32;x<224;x++){int index=y*256+x;var a=baseline[index];var b=changed[index];if(a.r>250&&a.g<5&&a.b>250&&Clear(baseline[index-1])&&Clear(baseline[index+1])&&Clear(baseline[index-256])&&Clear(baseline[index+256])){background++;Assert.That(Mathf.Abs(a.r-b.r)+Mathf.Abs(a.g-b.g)+Mathf.Abs(a.b-b.b),Is.LessThan(12),"Contact shading must not create ghost silhouettes on the background.");}else if(a.r+a.g+a.b-b.r-b.g-b.b>12)darkened++;}
                Assert.That(background,Is.GreaterThan(100));Assert.That(darkened,Is.GreaterThan(20));
                Assert.That(camera.rect,Is.EqualTo(new Rect(.1f,.2f,.6f,.5f)));Assert.That(camera.targetTexture,Is.SameAs(target));
                effect.enabled=false;var restored=Read();Assert.That(restored[128*256+128],Is.EqualTo(baseline[128*256+128]));
            }
            finally{if(effect!=null)effect.enabled=false;camera.targetTexture=null;target.Release();UnityEngine.Object.Destroy(target);UnityEngine.Object.Destroy(pixels);}
            yield return null;
        }
        [UnityTest] public IEnumerator DragPreviewMovesActualModelAndApproachAcrossRenderAndCancellationRestoresCommittedPose()
        {
            var state=State();view.Render(state);var original=state.Shift.Stations.First(s=>s.Id=="fridge");
            var target=original.WithAnchor(new Cell(3,3)).Rotate(1);var mesh=view.Root.Find("fridge");
            view.ShowPreview(new PlacementPreview(target,true));
            Assert.That(Vector3.Distance(mesh.position,KitchenCoordinateMapper.StationPosition(target)),Is.LessThan(.0001f));
            view.Render(state,.016f);yield return null;
            Assert.That(Vector3.Distance(mesh.position,KitchenCoordinateMapper.StationPosition(target)),Is.LessThan(.0001f),"Frame render must not snap the model back while dragging.");
            Assert.That(Quaternion.Angle(mesh.rotation,KitchenCoordinateMapper.StationRotation(target.Rotation)),Is.LessThan(.001f));
            Assert.That(Vector3.Distance(view.Root.Find("Access fridge").position,KitchenCoordinateMapper.CellCenter(target.Access)+Vector3.up*.035f),Is.LessThan(.0001f));
            Assert.That(state.Shift.Stations.First(s=>s.Id=="fridge").Anchor,Is.EqualTo(original.Anchor),"Preview cannot mutate committed placement.");
            var denied=target.WithAnchor(new Cell(6,1));view.ShowPreview(new PlacementPreview(denied,false));view.Render(state);
            Assert.That(Vector3.Distance(mesh.position,KitchenCoordinateMapper.StationPosition(denied)),Is.LessThan(.0001f));
            Assert.That(view.Root.Find("Placement outline").GetComponent<LineRenderer>().sharedMaterial.color.r,Is.GreaterThan(.8f));
            view.ClearPreview();
            Assert.That(Vector3.Distance(mesh.position,KitchenCoordinateMapper.StationPosition(original)),Is.LessThan(.0001f));
            Assert.That(view.Root.Find("Placement outline").gameObject.activeSelf,Is.False);
            view.ShowPreview(new PlacementPreview(target,true));view.Render(GamePanelTests.Data(GamePage.Service));
            Assert.That(Vector3.Distance(mesh.position,KitchenCoordinateMapper.StationPosition(original)),Is.LessThan(.0001f),"Changing page cancels visual preview.");
        }
        [UnityTest] public IEnumerator PlacementOutlineStaysOnTheCommittedStationAfterReleaseAtEveryRotation()
        {
            for(int rotation=0;rotation<4;rotation++)
            {
                var state=State(rotation);source.Current=state;view.Render(state);
                var station=state.Shift.Stations.Single(s=>s.Id=="fridge");
                view.SetPlacementTarget(station.Id,station.Rotation);view.ShowPreview(new PlacementPreview(station,true));view.Render(state);
                var line=view.Root.Find("Allowed placement 0").GetComponent<LineRenderer>();var before=new Vector3[4];line.GetPositions(before);
                view.SetPlacementTarget(null,0);view.ClearPreview();view.Render(state);yield return null;
                var after=new Vector3[4];line.GetPositions(after);CollectionAssert.AreEqual(before,after,"Releasing the mouse must not suggest a different placement.");
                Assert.That(view.Root.Find(station.Id).position,Is.EqualTo(KitchenCoordinateMapper.StationPosition(station)));
            }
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
        [UnityTest] public IEnumerator V2_WORLD_001_ApproachPatternMatchesReferenceTransparencyAndHasAFilledArrowhead()
        {
            view.Render(State());
            Color32[] ReadPattern(Transform marker)
            {
                var material=marker.GetComponent<Renderer>().sharedMaterial;
                Assert.That(material.shader.name,Is.EqualTo("RushHourKitchen/WorldOverlay"));
                Assert.That(material.color,Is.EqualTo(Color.white));
                var pattern=material.mainTexture;Assert.That(pattern,Is.Not.Null);
                var target=RenderTexture.GetTemporary(pattern.width,pattern.height,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);
                var image=new Texture2D(pattern.width,pattern.height,TextureFormat.RGBA32,false,true);var previous=RenderTexture.active;
                try{Graphics.Blit(pattern,target);RenderTexture.active=target;image.ReadPixels(new Rect(0,0,pattern.width,pattern.height),0,0);image.Apply();return image.GetPixels32();}
                finally{RenderTexture.active=previous;RenderTexture.ReleaseTemporary(target);UnityEngine.Object.Destroy(image);}
            }
            void Pixel(Color32 actual,Color32 source,string message)
            {
                Color expected=source;if(QualitySettings.activeColorSpace==ColorSpace.Linear)expected=expected.linear;
                var quantized=(Color32)expected;
                Assert.That(actual.r,Is.EqualTo(quantized.r).Within(3),message+" red");Assert.That(actual.g,Is.EqualTo(quantized.g).Within(3),message+" green");
                Assert.That(actual.b,Is.EqualTo(quantized.b).Within(3),message+" blue");Assert.That(actual.a,Is.EqualTo(source.a).Within(1),message+" alpha");
            }
            // Source CSS .access-marker polygon: #63b9e880 with #1d6b98 dashed outline.
            var normal=ReadPattern(view.Root.Find("Access prep-counter"));Pixel(normal[32*64+32],new Color32(99,185,232,128),"normal source fill");
            Pixel(normal[0],new Color32(29,107,152,255),"normal source stroke");
            int opaque=Enumerable.Range(0,64).Count(x=>normal[x].a>250);
            Assert.That(opaque,Is.InRange(30,50),"A source-style dashed edge contains both opaque strokes and translucent gaps.");
            var selected=ReadPattern(view.Root.Find("Access fridge"));Pixel(selected[32*64+32],new Color32(112,213,247,196),"selected source fill");
            var fridge=State().Shift.Stations.Single(s=>s.Id=="fridge");view.ShowPreview(new PlacementPreview(fridge.WithAnchor(new Cell(3,3)),false));
            var blocked=ReadPattern(view.Root.Find("Access fridge"));Pixel(blocked[32*64+32],new Color32(236,144,144,189),"blocked source fill");view.ClearPreview();
            for(int rotation=0;rotation<4;rotation++)
            {
                var snapshot=State(rotation);view.Render(snapshot);
                foreach(var station in snapshot.Shift.Stations)
                {
                    var marker=view.Root.Find("Access "+station.Id);var head=marker.Find("Arrow head");Assert.That(head,Is.Not.Null);
                    var mesh=head.GetComponent<MeshFilter>().sharedMesh;Assert.That(mesh.vertexCount,Is.EqualTo(3));Assert.That(mesh.triangles.Length,Is.EqualTo(3));
                    var vertices=mesh.vertices.Select(head.TransformPoint).ToArray();
                    Assert.That(Vector3.Cross(vertices[1]-vertices[0],vertices[2]-vertices[0]).magnitude,Is.GreaterThan(.0001f),"The arrowhead must be a filled nondegenerate triangle.");
                    var center=KitchenCoordinateMapper.CellCenter(station.Access);
                    foreach(var vertex in vertices){Assert.That(Mathf.Abs(vertex.x-center.x),Is.LessThan(.25f));Assert.That(Mathf.Abs(vertex.z-center.z),Is.LessThan(.25f));}
                    Assert.That(head.GetComponent<Renderer>().sharedMaterial.color,Is.EqualTo((Color)new Color32(22,76,112,255)),"Source arrow #164c70.");
                }
            }
            yield return null;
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
            Assert.That(view.TryProjectFloorCell(roofPoint.x,roofPoint.y,out var roofFloor),Is.True,"Dragging needs the unbounded floor projection of a visible roof.");
            Assert.That(state.Layout.Inside(roofFloor),Is.False);
            Assert.That(view.PickStation(roofPoint.x, roofPoint.y), Is.EqualTo("fridge"));
        }
        [UnityTest] public IEnumerator G3_WORLD_004_FractionalPathUsesReadModelOnlyAndDisposeDestroysOwnedViews()
        {
            var task = new TaskSnapshot(1, 7, "anya", "fridge", TaskKind.Pickup, TaskPhase.ToSource, 0, 0, 50, 0, new[] { new Cell(2, 0), new Cell(3, 0) });
            var state = State(tasks: new[] { task }); view.Render(state);
            var chef = view.Root.Find("anya");
            Assert.That(chef.position.x, Is.EqualTo(1f).Within(.001f));
            Assert.That(chef.position.z, Is.EqualTo(1.75f).Within(.001f));
            Assert.That(chef.GetComponentInChildren<Animator>(true).applyRootMotion, Is.False);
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

        [UnityTest] public IEnumerator V2_WORLD_002_RetiredProductsCannotRemainVisibleInANewPlanOrAttempt()
        {
            var buffered=new[]{new ProductSnapshot(7,ProductLocation.Buffer,"prep-counter",null,0)};
            view.Render(State(products:buffered));yield return null;
            var previous=view.Root.Find("Order product 7");Assert.That(previous,Is.Not.Null);Assert.That(previous.gameObject.activeInHierarchy,Is.True);
            view.Render(State(products:Array.Empty<ProductSnapshot>()));
            Assert.That(previous==null||!previous.gameObject.activeInHierarchy,Is.True,"A product removed from the current read model must stop rendering immediately.");
            yield return null;
            view.Render(State(products:buffered));yield return null;
            previous=view.Root.Find("Order product 7");Assert.That(previous,Is.Not.Null);Assert.That(previous.gameObject.activeInHierarchy,Is.True);
            view.Render(State(products:Array.Empty<ProductSnapshot>(),attempt:2,room:"C"));
            Assert.That(previous==null||!previous.gameObject.activeInHierarchy,Is.True,"Results→next preparation must not carry a previous attempt's buffered sphere into another room.");
            yield return null;
            Assert.That(view.Root.GetComponentsInChildren<Transform>().Any(t=>t.name=="Order product 7"&&t.gameObject.activeInHierarchy),Is.False);
        }
        [UnityTest] public IEnumerator WarehouseGhostIsVisualOnlyAndDeniedTintRestoresWithoutLeakingAModel()
        {
            var original=State();var equipment=new EquipmentSnapshot(Array.Empty<EquipmentOffer>(),new[]{new EquipmentItem("stored-prep",StationKind.Prep,"Разделка",false,true,false)},0,true);
            var state=new GameSnapshot(GamePage.Kitchen,original.Shift,original.Layout,original.Recipes,original.Crew,selectedStationId:"fridge",equipment:equipment);
            source.Current=state;view.Render(state);var candidate=new StationPlacement("stored-prep","kitchen",StationKind.Prep,new Cell(6,3));
            view.ShowPreview(new PlacementPreview(candidate,false,"Fixture denial"));var ghost=view.Root.Find("stored-prep");Assert.That(ghost,Is.Not.Null);view.Render(state);Assert.That(ghost.gameObject.activeSelf,Is.True);
            var renderer=ghost.GetComponentInChildren<Renderer>();var block=new MaterialPropertyBlock();renderer.GetPropertyBlock(block);var tint=block.GetColor("_Color");Assert.That(tint.r,Is.GreaterThan(tint.g*2),"The model itself must visibly signal an invalid position.");
            Assert.That(state.Shift.Stations.Any(st=>st.Id=="stored-prep"),Is.False);Assert.That(state.Equipment.Owned.Single().IsDeployed,Is.False);
            view.ShowPreview(new PlacementPreview(candidate,true));renderer.GetPropertyBlock(block);Assert.That(block.isEmpty,Is.True,"A valid preview restores the original material properties.");
            view.ClearPreview();Assert.That(ghost.gameObject.activeSelf,Is.False);yield return null;Assert.That(view.Root.Find("stored-prep"),Is.Null);
            Assert.That(state.Shift.Money,Is.EqualTo(220));Assert.That(state.Equipment.Owned.Count,Is.EqualTo(1));
        }

        private static GameSnapshot State(int rotation = 0, TaskSnapshot[] tasks = null,ProductSnapshot[] products=null,long attempt=1,string room="A")
        {
            var b = GamePanelTests.Data(GamePage.Kitchen); var s = b.Shift;
            var layout=room=="C"?RHK.Application.CampaignKitchenConfigurations.CreateLayout(5):b.Layout;
            var stations = (room=="C"?layout.Stations:s.Stations).Select(station => station.IsFixed ? station : station.Rotate(rotation)).ToArray();
            var shift = new ShiftSnapshot(attempt, "qa-model-oracle", 100, ShiftPhase.Preparation, PauseReason.None, 220, 0, 0, 0, 0, 0, 0, 0,
                s.Orders, products??s.Products, s.Chefs, tasks ?? Array.Empty<TaskSnapshot>(), s.Stock, stations, s.Events, 6, crew: s.CrewAssignments);
            return new GameSnapshot(GamePage.Kitchen, shift, layout, b.Recipes, b.Crew, selectedStationId: "fridge",kitchenConfigurationId:room);
        }
        private sealed class ReadOnlySource : IPlayableSession
        {
            public GameSnapshot Current;
            public GameSnapshot Snapshot => Current??GamePanelTests.Data(GamePage.Kitchen);
            public event Action<GameSnapshot> Changed { add { } remove { } }
            public PlacementPreview PreviewPlacement(string id, Cell anchor, int rotation) => new PlacementPreview(new StationPlacement(id,"kitchen",Snapshot.Shift.Stations.FirstOrDefault(s=>s.Id==id)?.Kind??Snapshot.Equipment.Owned.Single(e=>e.Id==id).Kind,anchor,rotation), true);
            public CommandResult Execute(GameAction command) => throw new InvalidOperationException("Rendering must not issue commands.");
            public int AdvanceElapsedMilliseconds(long elapsed) => throw new InvalidOperationException("Rendering must not advance simulation.");
            public IPlayableSession CreateRetry() => throw new InvalidOperationException();
            public void Dispose() { }
        }
    }
}
