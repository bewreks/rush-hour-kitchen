using System;
using System.Collections.Generic;
using System.Linq;
using RHK.Application.Contracts;
using RHK.Core;
using RHK.Kitchen.Contracts;
using RHK.Orders.Contracts;
using UnityEngine;

namespace RHK.Presentation
{
    /// <summary>Owned visual adapter. Reads snapshots; input commands go through the application port.</summary>
    public sealed class PlayableKitchenView : IPlayfieldInteraction,IDisposable
    {
        private readonly GameObject root;
        private readonly Camera camera;
        private readonly IPlayableSession session;
        private readonly PlayableSceneAssets assets;
        private readonly Dictionary<string,GameObject> stations=new Dictionary<string,GameObject>(StringComparer.Ordinal);
        private readonly Dictionary<string,GameObject> chefs=new Dictionary<string,GameObject>(StringComparer.Ordinal);
        private readonly Dictionary<string,string> chefModels=new Dictionary<string,string>(StringComparer.Ordinal);
        private readonly Dictionary<string,string> animations=new Dictionary<string,string>(StringComparer.Ordinal);
        private readonly Dictionary<string,Vector3> previousPositions=new Dictionary<string,Vector3>(StringComparer.Ordinal);
        private readonly Dictionary<string,GameObject> accessMarkers=new Dictionary<string,GameObject>(StringComparer.Ordinal);
        private readonly Dictionary<long,GameObject> products=new Dictionary<long,GameObject>();
        private GameObject[,] cells;
        private int width,height;
        private readonly List<Material> materials=new List<Material>();
        private readonly List<Texture2D> textures=new List<Texture2D>();
        private readonly List<Mesh> ownedMeshes=new List<Mesh>();
        private readonly Dictionary<string,Mesh> arrowHeads=new Dictionary<string,Mesh>(StringComparer.Ordinal);
        private readonly Dictionary<string,StationKind> stationKinds=new Dictionary<string,StationKind>(StringComparer.Ordinal);
        private readonly List<GameObject> rooms=new List<GameObject>();
        private string roomConfiguration;
        private readonly Material accessNormal,accessSelected,accessBlocked,accessArrow;
        private readonly Material green,red,blue,selected;
        private readonly LineRenderer pathLine;
        private readonly GameObject previewObject;
        private readonly LineRenderer selectionOutline;
        private readonly List<LineRenderer> placementOptions=new List<LineRenderer>();
        private readonly Material placementBorder;
        private int renderedTick=-1;
        private long renderedAttempt;
        private float interpolationClock;
        private GameSnapshot current;
        private string gridKey;
        private StationPlacement previewStation;
        private string placementTargetId;
        private int placementTargetRotation;
        private StationPlacement placementTargetShape;
        private readonly ChefArrivalEffect arrivals;
        private bool previewAllowed,previewTransient;
        private readonly Dictionary<Renderer,MaterialPropertyBlock> previewOriginalBlocks=new Dictionary<Renderer,MaterialPropertyBlock>();
        private readonly MaterialPropertyBlock deniedTint=new MaterialPropertyBlock();
        private bool disposed;
        public Transform Root=>root.transform;
        public bool ArrivalPresentationReady {get;set;}=true;
        public PlayableKitchenView(Transform owner,Camera camera,IPlayableSession session,PlayableSceneAssets assets,Func<bool> reduceMotion=null)
        {
            this.camera=camera;this.session=session;this.assets=assets;
            var layout=session.Snapshot.Layout??throw new ArgumentException("A rendered layout is required.",nameof(session));
            width=layout.Width;height=layout.Height;
            if(!(width==8&&height==6)&&(width%10!=0||height%8!=0))throw new ArgumentException("The authored room modules cover complete 10 by 8 tile rectangles.",nameof(session));
            cells=new GameObject[width,height];
            root=new GameObject("Playable kitchen");root.transform.SetParent(owner,false);
            arrivals=new ChefArrivalEffect(root.transform,reduceMotion);
            EnsureRoom(session.Snapshot);
            green=ColorMaterial(new Color(.12f,.62f,.32f,.28f));red=ColorMaterial(new Color(.9f,.19f,.15f,.25f));blue=ColorMaterial(new Color(.1f,.5f,.85f,.7f));selected=ColorMaterial(new Color(1f,.76f,.2f,.7f));
            placementBorder=ColorMaterial(new Color(.08f,.42f,.22f,.9f));
            accessNormal=AccessMaterial(new Color32(99,185,232,128),new Color32(29,107,152,255),2);
            accessSelected=AccessMaterial(new Color32(112,213,247,196),new Color32(18,68,103,255),3);
            accessBlocked=AccessMaterial(new Color32(236,144,144,189),new Color32(169,45,50,255),3);
            accessArrow=ColorMaterial(new Color32(22,76,112,255));
            foreach(var station in session.Snapshot.Shift.Stations)AddStation(station);
            // The authored floor tiles top out at .0175m (.005 centre + .025/2).
            // Keep the visual grid above that surface; this is not a logical offset.
            for(int y=0;y<height;y++)for(int x=0;x<width;x++){cells[x,y]=Tile("Placement "+x+","+y,green);cells[x,y].transform.position=KitchenCoordinateMapper.CellCenter(new Cell(x,y))+Vector3.up*.0275f;}
            var pathObject=new GameObject("Selected chef path");pathObject.transform.SetParent(root.transform,false);pathLine=pathObject.AddComponent<LineRenderer>();pathLine.sharedMaterial=blue;pathLine.widthMultiplier=.035f;pathLine.useWorldSpace=true;
            previewObject=new GameObject("Placement outline");previewObject.transform.SetParent(root.transform,false);var outline=previewObject.AddComponent<LineRenderer>();outline.sharedMaterial=selected;outline.widthMultiplier=.035f;outline.loop=true;outline.positionCount=4;previewObject.SetActive(false);
            var selection=new GameObject("Selected station outline");selection.transform.SetParent(root.transform,false);selectionOutline=selection.AddComponent<LineRenderer>();selectionOutline.sharedMaterial=selected;selectionOutline.widthMultiplier=.035f;selectionOutline.loop=true;selectionOutline.positionCount=4;
        }
        private void EnsureRoom(GameSnapshot snapshot)
        {
            string id=string.IsNullOrEmpty(snapshot.KitchenConfigurationId)?"A":snapshot.KitchenConfigurationId;if(id==roomConfiguration)return;
            var catalog=Resources.Load<PlayableKitchenRoomCatalog>("PlayableKitchenRoomCatalog");
            var prefab=catalog!=null?catalog.Resolve(id):id=="A"?assets.room:throw new InvalidOperationException("Kitchen room catalog is missing: "+id);
            foreach(var room in rooms){room.SetActive(false);UnityEngine.Object.Destroy(room);}rooms.Clear();
            for(int y=0;y<height;y+=id=="T"?6:8)for(int x=0;x<width;x+=id=="T"?8:10){var room=UnityEngine.Object.Instantiate(prefab,root.transform);room.transform.localPosition+=id=="T"?new Vector3(.5f,0,.5f):new Vector3(-x*.5f,0,-y*.5f);rooms.Add(room);}
            roomConfiguration=id;gridKey=null;
        }
        private Material AccessMaterial(Color32 fill,Color32 stroke,int border)
        {
            const int size=64;var pixels=new Color32[size*size];
            for(int y=0;y<size;y++)for(int x=0;x<size;x++)
            {
                bool edge=x<border||x>=size-border||y<border||y>=size-border;
                int along=y<border?x:x>=size-border?size+y:y>=size-border?size*3-x:size*4-y;
                pixels[y*size+x]=edge&&along%16<10?stroke:fill;
            }
            var texture=new Texture2D(size,size,TextureFormat.RGBA32,false){name="Approach tile source style",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};texture.SetPixels32(pixels);texture.Apply(false,true);textures.Add(texture);
            var material=ColorMaterial(Color.white);material.SetTexture("_MainTex",texture);return material;
        }
        private void AddStation(StationPlacement station)
        {
            stations.Add(station.Id,WrapModel(Model(station.Kind),station.Id));stationKinds.Add(station.Id,station.Kind);
            var marker=Tile("Access "+station.Id,accessNormal);marker.transform.localScale=new Vector3(.48f,.48f,1);accessMarkers.Add(station.Id,marker);
            var arrow=marker.AddComponent<LineRenderer>();arrow.sharedMaterial=accessArrow;arrow.widthMultiplier=.022f;arrow.positionCount=5;arrow.useWorldSpace=true;
            var head=new GameObject("Arrow head");head.transform.SetParent(marker.transform,false);var mesh=new Mesh{name="Approach arrow "+station.Id};mesh.MarkDynamic();ownedMeshes.Add(mesh);arrowHeads.Add(station.Id,mesh);head.AddComponent<MeshFilter>().sharedMesh=mesh;head.AddComponent<MeshRenderer>().sharedMaterial=accessArrow;
        }
        private void ReconcileStations(GameSnapshot snapshot)
        {
            foreach(var id in stations.Keys.Where(id=>!snapshot.Shift.Stations.Any(s=>s.Id==id&&s.Kind==stationKinds[id])&&!(previewTransient&&previewStation?.Id==id&&snapshot.Equipment?.Owned.Any(i=>i.Id==id)==true)).ToArray())
            {
                if(previewStation?.Id==id)ClearPreview();stations[id].SetActive(false);UnityEngine.Object.Destroy(stations[id]);stations.Remove(id);stationKinds.Remove(id);
                accessMarkers[id].SetActive(false);UnityEngine.Object.Destroy(accessMarkers[id]);accessMarkers.Remove(id);var mesh=arrowHeads[id];ownedMeshes.Remove(mesh);UnityEngine.Object.Destroy(mesh);arrowHeads.Remove(id);gridKey=null;
            }
            foreach(var station in snapshot.Shift.Stations)if(!stations.ContainsKey(station.Id)){AddStation(station);gridKey=null;}
        }
        private Material ColorMaterial(Color color)
        {
            var shader=Resources.Load<Shader>("KitchenOverlay")??throw new InvalidOperationException("Kitchen overlay shader missing.");var material=new Material(shader);material.color=color;materials.Add(material);return material;
        }
        private GameObject Tile(string name,Material material)
        {
            var tile=GameObject.CreatePrimitive(PrimitiveType.Quad);tile.name=name;tile.transform.SetParent(root.transform,false);tile.transform.rotation=Quaternion.Euler(90,0,0);tile.transform.localScale=new Vector3(.475f,.475f,1);tile.GetComponent<Renderer>().sharedMaterial=material;UnityEngine.Object.Destroy(tile.GetComponent<Collider>());return tile;
        }
        private GameObject Model(StationKind kind)=>kind==StationKind.Fridge?assets.fridge:kind==StationKind.Prep?assets.prep:kind==StationKind.Stove?assets.stove:kind==StationKind.Assembly?assets.assembly:assets.hatch;
        private GameObject WrapModel(GameObject prefab,string name)
        {
            // FBX root transforms contain the calibrated import basis. Logical
            // placement/yaw belongs to a neutral parent, never to that root.
            var wrapper=new GameObject(name);wrapper.transform.SetParent(root.transform,false);
            UnityEngine.Object.Instantiate(prefab,wrapper.transform,false);return wrapper;
        }
        public void Render(GameSnapshot snapshot,float deltaSeconds=0)
        {
            if(disposed)return;current=snapshot;
            if(width!=snapshot.Layout.Width||height!=snapshot.Layout.Height){foreach(var old in cells)if(old!=null)UnityEngine.Object.Destroy(old);width=snapshot.Layout.Width;height=snapshot.Layout.Height;cells=new GameObject[width,height];for(int y=0;y<height;y++)for(int x=0;x<width;x++){cells[x,y]=Tile("Placement "+x+","+y,green);cells[x,y].transform.position=KitchenCoordinateMapper.CellCenter(new Cell(x,y))+Vector3.up*.0275f;}roomConfiguration=null;gridKey=null;}
            EnsureRoom(snapshot);ReconcileStations(snapshot);
            foreach(var id in products.Keys.Where(id=>renderedAttempt!=snapshot.Shift.AttemptId||!snapshot.Shift.Products.Any(p=>p.OrderId==id)).ToArray())
            {products[id].SetActive(false);UnityEngine.Object.Destroy(products[id]);products.Remove(id);}
            if(previewStation!=null&&(snapshot.Page!=GamePage.Kitchen||!previewTransient&&snapshot.SelectedStationId!=previewStation.Id||renderedAttempt!=snapshot.Shift.AttemptId))ClearPreview();
            bool visible=snapshot.Page==GamePage.Kitchen||snapshot.Page==GamePage.Service;root.SetActive(visible);if(!visible)return;
            bool newTick=renderedTick!=snapshot.Shift.Tick||renderedAttempt!=snapshot.Shift.AttemptId;
            if(newTick){foreach(var pair in chefs)previousPositions[pair.Key]=pair.Value.transform.position;renderedTick=snapshot.Shift.Tick;renderedAttempt=snapshot.Shift.AttemptId;interpolationClock=0;}
            if(snapshot.Shift.PauseReasons==PauseReason.None)interpolationClock+=Math.Max(0,deltaSeconds);
            float alpha=deltaSeconds<=0?1:Mathf.Clamp01(interpolationClock/.1f);
            foreach(var station in snapshot.Shift.Stations)
            {
                var rendered=previewStation?.Id==station.Id?previewStation:station;
                RenderStation(rendered,snapshot.Page==GamePage.Kitchen);
            }
            if(previewTransient&&previewStation!=null)RenderStation(previewStation,true);
            var selectedStation=snapshot.Shift.Stations.FirstOrDefault(s=>s.Id==snapshot.SelectedStationId);selectionOutline.gameObject.SetActive(selectedStation!=null&&previewStation==null&&placementTargetId==null);if(selectedStation!=null)selectionOutline.SetPositions(Outline(selectedStation));
            string key=placementTargetId+"/"+placementTargetRotation+"/"+previewStation?.Id+"/"+previewStation?.Anchor.ToString()+"/"+previewStation?.Rotation+"/"+snapshot.Page+"/"+snapshot.SelectedStationId+"/"+string.Join(";",snapshot.Shift.Stations.Select(s=>s.Id+s.Anchor+s.Rotation))+"/"+string.Join(";",snapshot.Layout.Blocked);
            if(key!=gridKey)
            {
                gridKey=key;var chosen=previewStation??placementTargetShape??snapshot.Shift.Stations.FirstOrDefault(s=>s.Id==snapshot.SelectedStationId);
                var options=chosen!=null&&!chosen.IsFixed?PlacementHighlight.ValidPlacements(width,height,anchor=>session.PreviewPlacement(chosen.Id,anchor,chosen.Rotation)):Array.Empty<StationPlacement>();
                var primary=(previewStation==null?options:options.OrderBy(s=>Math.Abs(s.Anchor.X-previewStation.Anchor.X)+Math.Abs(s.Anchor.Y-previewStation.Anchor.Y)).ToArray()).FirstOrDefault();
                var allowed=new HashSet<Cell>();foreach(var option in options)allowed.UnionWith(PlacementHighlight.Footprint(option));
                // Authored tutorial slots are discrete alternatives, not one larger station.
                // Free-layout rooms retain their continuous coverage without a tangle of overlapping outlines.
                bool discrete=snapshot.KitchenConfigurationId=="T";
                var filled=discrete?PlacementHighlight.Footprint(primary):allowed;
                RenderPlacementOptions(discrete?options:primary==null?Array.Empty<StationPlacement>():new[]{primary},primary,snapshot.Page==GamePage.Kitchen);
                for(int y=0;y<height;y++)for(int x=0;x<width;x++)
                {
                    var cell=new Cell(x,y);var tile=cells[x,y];bool enabled=snapshot.Page==GamePage.Kitchen&&chosen!=null&&!chosen.IsFixed&&!chosen.Contains(cell);
                    enabled&=!allowed.Contains(cell)||filled.Contains(cell);
                    tile.SetActive(enabled);if(enabled)tile.GetComponent<Renderer>().sharedMaterial=filled.Contains(cell)?green:red;
                }
            }
            foreach(var assignment in snapshot.Shift.CrewAssignments)
            {
                var option=snapshot.Crew.First(c=>c.Id==assignment.ChefId);string modelId=option.ModelId;
                if(option.Specialization==RHK.Staff.Contracts.ChefSkill.Universal&&assignment.ChefId==snapshot.Shift.CrewAssignments.Last().ChefId)modelId="chef-cook";
                if(!chefs.TryGetValue(assignment.ChefId,out var instance)||chefModels[assignment.ChefId]!=modelId)
                {
                    if(instance!=null)UnityEngine.Object.Destroy(instance);
                    instance=WrapModel(modelId=="chef-cook"?assets.chefCook:assets.chefPrep,assignment.ChefId);chefs[assignment.ChefId]=instance;chefModels[assignment.ChefId]=modelId;
                    var animator=instance.GetComponentInChildren<Animator>(true);if(animator==null)animator=instance.transform.GetChild(0).gameObject.AddComponent<Animator>();animator.runtimeAnimatorController=modelId=="chef-cook"?assets.cookAnimator:assets.prepAnimator;animator.applyRootMotion=false;
                }
                var chef=snapshot.Shift.Chefs.FirstOrDefault(c=>c.Id==assignment.ChefId);var position=chef==null?assignment.Spawn:chef.Position;
                var task=snapshot.Shift.Tasks.FirstOrDefault(t=>t.ChefId==assignment.ChefId);
                Vector3 world=KitchenCoordinateMapper.CellCenter(position);string animation="idle";
                if(task!=null)
                {
                    if(task.Phase!=TaskPhase.Working)
                    {
                        int index=Math.Min(task.Path.Count-1,task.ProgressUnits/100);world=KitchenCoordinateMapper.CellCenter(task.Path[index]);
                        if(index+1<task.Path.Count){var next=KitchenCoordinateMapper.CellCenter(task.Path[index+1]);world=Vector3.Lerp(world,next,(task.ProgressUnits%100)/100f);var direction=next-KitchenCoordinateMapper.CellCenter(task.Path[index]);if(direction.sqrMagnitude>0)instance.transform.rotation=Quaternion.LookRotation(direction);}
                        animation=task.Phase==TaskPhase.ToSource||task.Kind==TaskKind.Pickup?"walk":"carry";
                    }
                    else
                    {
                        var station=snapshot.Shift.Stations.First(s=>s.Id==task.StationId);var direction=KitchenCoordinateMapper.StationPosition(station)-world;direction.y=0;if(direction.sqrMagnitude>0)instance.transform.rotation=Quaternion.LookRotation(direction);
                        animation=task.Kind!=TaskKind.Work?"assembly":station.Kind==StationKind.Prep?"prep":station.Kind==StationKind.Stove?"cook":"assembly";
                    }
                }
                instance.transform.position=previousPositions.TryGetValue(assignment.ChefId,out var previous)?Vector3.Lerp(previous,world,alpha):world;
                var controller=instance.GetComponentInChildren<Animator>(true);controller.speed=snapshot.Shift.PauseReasons==PauseReason.None?1:0;
                if(!animations.TryGetValue(assignment.ChefId,out var old)||old!=animation){controller.Play(animation,0,0);animations[assignment.ChefId]=animation;}
            }
            foreach(var id in chefs.Keys.Where(id=>!snapshot.Shift.CrewAssignments.Any(c=>c.ChefId==id)).ToArray()) {UnityEngine.Object.Destroy(chefs[id]);chefs.Remove(id);chefModels.Remove(id);animations.Remove(id);}
            arrivals.Render(snapshot,chefs,deltaSeconds,ArrivalPresentationReady);
            foreach(var product in snapshot.Shift.Products)
            {
                bool show=product.Location==ProductLocation.Buffer||product.Location==ProductLocation.Carried;
                if(!products.TryGetValue(product.OrderId,out var visual)&&show){visual=GameObject.CreatePrimitive(PrimitiveType.Sphere);visual.name="Order product "+product.OrderId;visual.transform.SetParent(root.transform,false);visual.transform.localScale=new Vector3(.16f,.08f,.16f);visual.GetComponent<Renderer>().sharedMaterial=selected;UnityEngine.Object.Destroy(visual.GetComponent<Collider>());products.Add(product.OrderId,visual);}
                if(visual==null)continue;visual.SetActive(show);
                if(product.Location==ProductLocation.Buffer){var station=snapshot.Shift.Stations.First(s=>s.Id==product.StationId);visual.transform.position=KitchenCoordinateMapper.CellCenter(station.Access)+Vector3.up*.15f;}
                else if(show&&product.ChefId!=null&&chefs.TryGetValue(product.ChefId,out var carrier))visual.transform.position=carrier.transform.position+Vector3.up*.75f;
            }
            var selectedTask=snapshot.Shift.Tasks.FirstOrDefault(t=>t.ChefId==snapshot.SelectedChefId&&t.Phase!=TaskPhase.Working);pathLine.positionCount=selectedTask?.Path.Count??0;
            if(selectedTask!=null)pathLine.SetPositions(selectedTask.Path.Select(c=>KitchenCoordinateMapper.CellCenter(c)+Vector3.up*.045f).ToArray());
        }
        public bool TryGetCell(float screenX,float screenY,out Cell cell)
        {
            cell=default;if(disposed||current==null||current.Page!=GamePage.Kitchen&&current.Page!=GamePage.Service||!camera.pixelRect.Contains(new Vector2(screenX,screenY)))return false;
            var plane=new Plane(Vector3.up,Vector3.zero);var ray=camera.ScreenPointToRay(new Vector3(screenX,screenY));if(!plane.Raycast(ray,out var distance))return false;
            cell=KitchenCoordinateMapper.WorldToCell(ray.GetPoint(distance));return current.Layout.Inside(cell);
        }
        public string PickStation(float screenX,float screenY)
        {
            if(disposed||current==null||current.Page!=GamePage.Kitchen&&current.Page!=GamePage.Service||!camera.pixelRect.Contains(new Vector2(screenX,screenY)))return null;
            var ray=camera.ScreenPointToRay(new Vector3(screenX,screenY));string found=null;float nearest=float.MaxValue;
            foreach(var pair in stations)
                foreach(var renderer in pair.Value.GetComponentsInChildren<Renderer>())
                    if(renderer.bounds.IntersectRay(ray,out var distance)&&distance<nearest){nearest=distance;found=pair.Key;}
            return found;
        }
        public IReadOnlyDictionary<string,Vector2> StationScreenPositions()
        {var result=new Dictionary<string,Vector2>();if(current!=null)foreach(var station in current.Shift.Stations){var p=camera.WorldToScreenPoint(KitchenCoordinateMapper.StationPosition(station)+Vector3.up*1.1f);if(p.z>0)result[station.Id]=new Vector2(p.x,p.y);}return result;}
        public void SetPlacementTarget(string stationId,int rotation)
        {
            if(disposed||placementTargetId==stationId&&placementTargetRotation==rotation)return;
            placementTargetId=stationId;placementTargetRotation=rotation;
            placementTargetShape=stationId==null?null:session.PreviewPlacement(stationId,new Cell(-100,-100),rotation).Station;
            gridKey=null;
        }
        private void RenderPlacementOptions(IReadOnlyList<StationPlacement> options,StationPlacement primary,bool show)
        {
            while(placementOptions.Count<options.Count)
            {
                var item=new GameObject("Allowed placement "+placementOptions.Count);item.transform.SetParent(root.transform,false);
                var line=item.AddComponent<LineRenderer>();line.sharedMaterial=placementBorder;line.loop=true;line.useWorldSpace=true;line.positionCount=4;placementOptions.Add(line);
            }
            for(int i=0;i<placementOptions.Count;i++)
            {
                var line=placementOptions[i];line.gameObject.SetActive(show&&i<options.Count);if(i>=options.Count)continue;
                line.widthMultiplier=options[i]==primary ? .04f : .025f;line.SetPositions(Outline(options[i]));
            }
        }
        public void ShowPreview(PlacementPreview preview)
        {
            if(disposed||current?.Page!=GamePage.Kitchen||preview?.Station==null||preview.Station.IsFixed)return;
            var s=preview.Station;if(previewStation!=null&&previewStation.Id!=s.Id)ClearPreview();
            if(!stations.ContainsKey(s.Id))
            {
                if(current.Equipment?.Owned.Any(i=>i.Id==s.Id&&!i.IsDeployed)!=true)return;
                AddStation(s);previewTransient=true;
            }
            RestorePreviewTint();if(!preview.Allowed)
            {
                deniedTint.Clear();deniedTint.SetColor("_Color",new Color(1,.2f,.17f,1));
                foreach(var renderer in stations[s.Id].GetComponentsInChildren<Renderer>(true)){var original=new MaterialPropertyBlock();renderer.GetPropertyBlock(original);previewOriginalBlocks.Add(renderer,original);renderer.SetPropertyBlock(deniedTint);}
            }
            previewStation=s;previewAllowed=preview.Allowed;RenderStation(s,true);selectionOutline.gameObject.SetActive(false);var line=previewObject.GetComponent<LineRenderer>();line.sharedMaterial=preview.Allowed?green:red;
            line.widthMultiplier=.065f;line.SetPositions(Outline(s));previewObject.SetActive(true);
        }
        private void RenderStation(StationPlacement station,bool showAccess)
        {
                var instance=stations[station.Id];instance.transform.SetPositionAndRotation(KitchenCoordinateMapper.StationPosition(station),KitchenCoordinateMapper.StationRotation(station.Rotation));
                var marker=accessMarkers[station.Id];marker.GetComponent<Renderer>().sharedMaterial=previewStation?.Id==station.Id&&!previewAllowed?accessBlocked:current?.SelectedStationId==station.Id?accessSelected:accessNormal;marker.transform.position=KitchenCoordinateMapper.CellCenter(station.Access)+Vector3.up*.035f;marker.SetActive(showAccess);
                var center=KitchenCoordinateMapper.CellCenter(station.Access)+Vector3.up*.045f;
                // Point into the working face, not diagonally towards the mesh centre.
                // Wide faces deliberately choose the lower-index adjacent cell.
                var direction=station.Access.X<station.Anchor.X?Vector3.left:station.Access.X>=station.Anchor.X+station.Width?Vector3.right:
                    station.Access.Y<station.Anchor.Y?Vector3.back:Vector3.forward;
                var side=Vector3.Cross(direction,Vector3.up);var tip=center+direction*.2f;
                marker.GetComponent<LineRenderer>().SetPositions(new[]{center,tip,tip-direction*.08f+side*.065f,tip,tip-direction*.08f-side*.065f});
                var head=arrowHeads[station.Id];head.vertices=new[]{marker.transform.InverseTransformPoint(tip),marker.transform.InverseTransformPoint(tip-direction*.08f+side*.065f),marker.transform.InverseTransformPoint(tip-direction*.08f-side*.065f)};head.triangles=new[]{0,1,2};head.RecalculateBounds();
        }
        private static Vector3[] Outline(StationPlacement s)
        {Vector3 Corner(float x,float y)=>new Vector3(2.5f-x*.5f,.06f,2-y*.5f);return new[]{Corner(s.Anchor.X,s.Anchor.Y),Corner(s.Anchor.X+s.Width,s.Anchor.Y),Corner(s.Anchor.X+s.Width,s.Anchor.Y+s.Height),Corner(s.Anchor.X,s.Anchor.Y+s.Height)};}
        public void ClearPreview()
        {
            if(previewStation==null&&!previewObject.activeSelf)return;
            if(disposed)return;var id=previewStation?.Id;RestorePreviewTint();bool transient=previewTransient;previewStation=null;previewTransient=false;gridKey=null;previewObject.SetActive(false);
            if(transient&&id!=null&&!session.Snapshot.Shift.Stations.Any(s=>s.Id==id)&&stations.ContainsKey(id))
            {
                stations[id].SetActive(false);UnityEngine.Object.Destroy(stations[id]);stations.Remove(id);stationKinds.Remove(id);
                accessMarkers[id].SetActive(false);UnityEngine.Object.Destroy(accessMarkers[id]);accessMarkers.Remove(id);var mesh=arrowHeads[id];ownedMeshes.Remove(mesh);UnityEngine.Object.Destroy(mesh);arrowHeads.Remove(id);
            }
            var committed=current?.Shift.Stations.FirstOrDefault(s=>s.Id==id);if(committed!=null)RenderStation(committed,current.Page==GamePage.Kitchen);
            var selected=current?.Shift.Stations.FirstOrDefault(s=>s.Id==current.SelectedStationId);selectionOutline.gameObject.SetActive(selected!=null);if(selected!=null)selectionOutline.SetPositions(Outline(selected));
        }
        private void RestorePreviewTint(){foreach(var pair in previewOriginalBlocks)if(pair.Key!=null)pair.Key.SetPropertyBlock(pair.Value);previewOriginalBlocks.Clear();}
        public void Dispose(){if(disposed)return;RestorePreviewTint();arrivals.Dispose();disposed=true;root.SetActive(false);UnityEngine.Object.Destroy(root);foreach(var material in materials)UnityEngine.Object.Destroy(material);foreach(var texture in textures)UnityEngine.Object.Destroy(texture);foreach(var mesh in ownedMeshes)UnityEngine.Object.Destroy(mesh);}
    }
}
