using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RHK.Application;
using RHK.Application.Contracts;
using RHK.Campaign.Contracts;
using RHK.Core;
using RHK.Kitchen.Contracts;
using RHK.Orders.Contracts;
using RHK.Presentation;
using RHK.Staff.Contracts;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace RHK.Tests.G4
{
    public sealed class IsolatedSceneTests
    {
        private Scene scene,previousScene;private Color previousAmbient;private AmbientMode previousMode;
        private PlayableKitchenView view;private ShiftSimulation kernel;
        [UnityTearDown] public IEnumerator Cleanup()
        {
            view?.Dispose();kernel?.Dispose();
            if(previousScene.IsValid()&&previousScene.isLoaded)SceneManager.SetActiveScene(previousScene);
            RenderSettings.ambientLight=previousAmbient;RenderSettings.ambientMode=previousMode;
            if(scene.IsValid()&&scene.isLoaded)yield return SceneManager.UnloadSceneAsync(scene);
        }
        [UnityTest] public IEnumerator G4_ZONES_001_ActualTwoRoomSceneRendersIndependentHatchesAndTwoLocalPhysicalRecipeChains()
        {
            previousScene=SceneManager.GetActiveScene();previousAmbient=RenderSettings.ambientLight;previousMode=RenderSettings.ambientMode;
            scene=SceneManager.CreateScene("QA isolated kitchen "+Guid.NewGuid().ToString("N"));SceneManager.SetActiveScene(scene);
            RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.65f,.65f,.65f);
            var owner=new GameObject("Actual isolated scene owner");var cameraObject=new GameObject("Isolated scene camera");var camera=cameraObject.AddComponent<Camera>();
            camera.orthographic=true;camera.orthographicSize=5.1f;camera.aspect=16f/9;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.88f,.81f,.65f);
            camera.transform.position=new Vector3(-12.5f,12,14);camera.transform.rotation=Quaternion.LookRotation(new Vector3(-2.5f,.5f,0)-camera.transform.position,Vector3.up);
            var light=new GameObject("Isolated scene key").AddComponent<Light>();light.type=LightType.Directional;light.intensity=1.1f;light.transform.rotation=Quaternion.Euler(50,-30,0);
            var layout=Layout();var crew=new[]{new ChefAssignment("sonya","left",new Cell(2,6)),new ChefAssignment("lev","right",new Cell(12,6))};
            var stock=new[]{"left","right"}.SelectMany(zone=>new[]{new StockItem(zone,"vegetables",3),new StockItem(zone,"greens",1),new StockItem(zone,"bun",1),new StockItem(zone,"meat",1),new StockItem(zone,"broth",1)});
            kernel=new ShiftSimulation(new ShiftSetup(1,layout,new[]{"salad","burger","soup"},crew,new AttemptCheckpoint(stock:stock),new[]{new DemandRequest(1,0,"burger"),new DemandRequest(2,0,"burger")}));
            Assert.That(kernel.Execute(new ShiftCommand(1,1,ShiftCommandKind.Start)).Succeeded,Is.True);
            CollectionAssert.AreEquivalent(new[]{"left","right"},kernel.Snapshot.Orders.Select(order=>order.ZoneId));
            var source=new Source(kernel,layout);var assets=Resources.Load<PlayableSceneAssets>("PlayableSceneAssets");Assert.That(assets,Is.Not.Null);
            view=new PlayableKitchenView(owner.transform,camera,source,assets);view.Render(source.Snapshot);
            Assert.That(view.Root.GetChild(1).position.x-view.Root.GetChild(0).position.x,Is.EqualTo(-5f).Within(.0001f));
            var left=view.Root.Find("left-hatch");var right=view.Root.Find("right-hatch");
            Assert.That(left.position.x,Is.EqualTo(-1.5f).Within(.0001f));Assert.That(right.position.x,Is.EqualTo(-6.5f).Within(.0001f));
            Assert.That(left.position.z,Is.EqualTo(-2.075f).Within(.0001f));Assert.That(right.position.z,Is.EqualTo(-2.075f).Within(.0001f));
            Assert.That(BoundsOf(left).Intersects(BoundsOf(right)),Is.False,"Two independent hatch meshes cannot collapse onto the baseline socket.");
            var servedHatches=new HashSet<string>();
            for(int tick=0;tick<2400;tick++)
            {
                kernel.Step();var snapshot=kernel.Snapshot;view.Render(source.Snapshot);
                foreach(var chef in snapshot.Chefs)Assert.That(chef.Position.X>=10,Is.EqualTo(chef.ZoneId=="right"),"A universal cannot cross the zone wall.");
                foreach(var task in snapshot.Tasks)
                {
                    var chef=snapshot.Chefs.Single(c=>c.Id==task.ChefId);var station=layout.Stations.Single(s=>s.Id==task.StationId);
                    Assert.That(station.ZoneId,Is.EqualTo(chef.ZoneId));Assert.That(task.Path.All(cell=>(cell.X>=10)==(chef.ZoneId=="right")),Is.True);
                    if(task.Phase==TaskPhase.Working)Assert.That(chef.Position,Is.EqualTo(station.Access));
                    if(task.Kind==TaskKind.Serve&&task.Phase==TaskPhase.Working)servedHatches.Add(station.Id);
                }
                foreach(var product in snapshot.Products)
                {
                    var order=snapshot.Orders.Single(o=>o.Id==product.OrderId);
                    if(product.Location==ProductLocation.Buffer)Assert.That(layout.Stations.Single(s=>s.Id==product.StationId).ZoneId,Is.EqualTo(order.ZoneId));
                    if(product.Location==ProductLocation.Carried)Assert.That(snapshot.Chefs.Single(c=>c.Id==product.ChefId).ZoneId,Is.EqualTo(order.ZoneId));
                }
                if(tick==99){yield return null;Capture(camera);}
            }
            Assert.That(kernel.Snapshot.Delivered,Is.EqualTo(2));Assert.That(kernel.Snapshot.Lost,Is.Zero);
            CollectionAssert.AreEquivalent(new[]{"left-hatch","right-hatch"},servedHatches);
            foreach(var zone in new[]{"left","right"})
            {Assert.That(kernel.Snapshot.Stock.Single(s=>s.ZoneId==zone&&s.IngredientId=="meat").Consumed,Is.EqualTo(1));Assert.That(kernel.Snapshot.Stock.Single(s=>s.ZoneId==zone&&s.IngredientId=="vegetables").Available,Is.EqualTo(2));}
            Assert.That(kernel.Snapshot.Money,Is.EqualTo(218));
        }
        private static KitchenLayout Layout()
        {
            ZoneDefinition Zone(string id,int offset)=>new ZoneDefinition(id,Enumerable.Range(0,8).SelectMany(y=>Enumerable.Range(offset,10).Select(x=>new Cell(x,y))),new Cell(offset+2,6));
            StationPlacement[] Stations(string zone,int offset)=>new[]{new StationPlacement(zone+"-fridge",zone,StationKind.Fridge,new Cell(offset,6)),new StationPlacement(zone+"-prep",zone,StationKind.Prep,new Cell(offset,2)),new StationPlacement(zone+"-stove",zone,StationKind.Stove,new Cell(offset+4,6)),new StationPlacement(zone+"-assembly",zone,StationKind.Assembly,new Cell(offset+4,1)),new StationPlacement(zone+"-hatch",zone,StationKind.Hatch,new Cell(offset+6,8))};
            return new KitchenLayout(20,8,new[]{Zone("left",0),Zone("right",10)},Stations("left",0).Concat(Stations("right",10)));
        }
        private static Bounds BoundsOf(Transform transform)
        {var renderers=transform.GetComponentsInChildren<Renderer>();Assert.That(renderers.Length,Is.GreaterThan(0));var bounds=renderers[0].bounds;foreach(var renderer in renderers.Skip(1))bounds.Encapsulate(renderer.bounds);return bounds;}
        private static void Capture(Camera camera)
        {
            var oldTarget=camera.targetTexture;var oldActive=RenderTexture.active;var temporary=RenderTexture.GetTemporary(1280,720,24);Texture2D texture=null;
            try
            {
                camera.targetTexture=temporary;camera.Render();RenderTexture.active=temporary;texture=new Texture2D(1280,720,TextureFormat.RGB24,false);texture.ReadPixels(new Rect(0,0,1280,720),0,0);texture.Apply();
                string output=Path.Combine(Directory.GetParent(UnityEngine.Application.dataPath).Parent.FullName,"outputs","G4-QA","isolated-zones-scene.png");Directory.CreateDirectory(Path.GetDirectoryName(output));File.WriteAllBytes(output,texture.EncodeToPNG());
            }
            finally{camera.targetTexture=oldTarget;RenderTexture.active=oldActive;if(texture!=null)UnityEngine.Object.Destroy(texture);RenderTexture.ReleaseTemporary(temporary);}
        }
        private sealed class Source : IPlayableSession
        {
            private readonly ShiftSimulation kernel;private readonly KitchenLayout layout;public Source(ShiftSimulation kernel,KitchenLayout layout){this.kernel=kernel;this.layout=layout;}
            public GameSnapshot Snapshot=>new GameSnapshot(GamePage.Kitchen,kernel.Snapshot,layout,crew:new[]{new CrewOption("lev","Лев","Универсал","chef-prep",RHK.Staff.Contracts.ChefSkill.Universal),new CrewOption("sonya","Соня","Универсал","chef-cook",RHK.Staff.Contracts.ChefSkill.Universal)});
            public event Action<GameSnapshot>Changed{add{}remove{}}
            public PlacementPreview PreviewPlacement(string id,Cell anchor,int rotation)=>throw new InvalidOperationException("No placement selection is made in this scene.");
            public CommandResult Execute(GameAction action)=>throw new InvalidOperationException("Rendering must not issue simulation commands.");public int AdvanceElapsedMilliseconds(long elapsed)=>throw new InvalidOperationException("Rendering must not run the clock.");
            public IPlayableSession CreateRetry()=>throw new InvalidOperationException();public void Dispose(){}
        }
    }
}
