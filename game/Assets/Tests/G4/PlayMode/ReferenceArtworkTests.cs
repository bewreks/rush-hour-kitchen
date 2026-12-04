using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RHK.UI;
using UnityEngine;
using UnityEngine.TestTools;

namespace RHK.Tests.G4
{
    public sealed class ReferenceArtworkTests
    {
        [UnityTest] public IEnumerator G4_ART_002_SemanticArtPreservesSourceContoursAndDisposesOnlyOwnedSprites()
        {
            var first=new ReferenceArtwork();var second=new ReferenceArtwork();var owned=new List<Sprite>();
            try
            {
                CheckAtlas(first,"Dishes",3,2,new[]{"dish.salad","dish.burger","dish.soup","dish.sandwich","dish.stew","dish.cheese-salad"},owned);
                CheckAtlas(first,"Ingredients",3,2,new[]{"ingredient.vegetables","ingredient.greens","ingredient.bun","ingredient.meat","ingredient.broth","ingredient.cheese"},owned);
                CheckIsolatedSubjects(first,owned,"Upgrades","upgrade.",new[]{"knife","burner","assembly","training"},new[]{new Vector2(300,350),new Vector2(800,350),new Vector2(1350,350),new Vector2(1900,350)});
                CheckLineIcons(first,owned);
                foreach(var kind in new[]{"fridge","prep","stove","assembly","hatch"})
                {
                    Assert.That(first.GetSprite("station."+kind),Is.SameAs(first.GetSprite("station."+kind+".0")));
                    for(int rotation=0;rotation<(kind=="hatch"?1:4);rotation++)
                    {
                        var preview=first.GetSprite("station."+kind+"."+rotation);Assert.That(preview,Is.Not.Null);
                        Assert.That(preview.texture,Is.SameAs(Resources.Load<Texture2D>("UIReference/StationPreviews/"+kind+"-"+rotation)));
                        owned.Add(preview);
                    }
                }
                var other=second.GetSprite("dish.salad");Assert.That(other,Is.Not.SameAs(first.GetSprite("dish.salad")),"Separate owners must not share a disposable sprite cache.");
                Assert.That(other.texture,Is.SameAs(Resources.Load<Texture2D>("UIReference/Dishes")));
                Assert.That(first.GetSprite("dish.unknown"),Is.Null);Assert.That(first.GetSprite("unknown"),Is.Null);
                first.Dispose();first.Dispose();yield return null;
                foreach(var sprite in owned)Assert.That(sprite==null,Is.True,"Every generated sprite must be released by its owner.");
                Assert.That(other!=null,Is.True,"Disposing one adapter must leave another adapter's sprites valid.");
                Assert.That(other.texture!=null,Is.True,"Shared Resources textures are borrowed, not destroyed.");
                Assert.Throws<ObjectDisposedException>(()=>first.GetSprite("dish.salad"));
            }
            finally { first.Dispose();second.Dispose(); }
            yield return null;
        }

        private static void CheckLineIcons(ReferenceArtwork artwork,List<Sprite> owned)
        {
            // Actual runtime icons now reproduce the approved HTML SVG paths, not
            // painted Status atlas cells. Keep full coverage and ownership checks.
            var keys=new[]{"back","play","pause","coin","clock","check","close","knife","pot","plate","bell","warning","pin","lock","star","reset","gear","chart","box","chef","arrow","leaf","bag"};
            foreach(var key in keys)
            {
                var texture=Resources.Load<Texture2D>("UIReference/LineIcons/"+key);Assert.That(texture,Is.Not.Null,key+" actual line icon");
                var sprite=artwork.GetSprite("icon."+key);Assert.That(sprite,Is.Not.Null);owned.Add(sprite);
                Assert.That(sprite.texture,Is.SameAs(texture),"Runtime must use the exact HTML line icon, not its painted fallback.");
                Assert.That(sprite.rect,Is.EqualTo(new Rect(0,0,texture.width,texture.height)),key+" must retain the whole standalone glyph, without adjacent subjects.");
                Assert.That(artwork.GetSprite("icon."+key),Is.SameAs(sprite),"Owner cache must retain identity.");
            }
            var source=new Texture2D(2,2);
            try
            {
                string folder=Path.Combine(UnityEngine.Application.dataPath,"RushHourKitchen/UI/Resources/UIReference/LineIcons");
                Assert.That(ImageConversion.LoadImage(source,File.ReadAllBytes(Path.Combine(folder,"pause.png"))),Is.True);
                var pixels=source.GetPixels32();int y=source.height/2;
                Assert.That(pixels[y*source.width+source.width/3].a,Is.GreaterThan(200),"Pause must include its left vertical stroke.");
                Assert.That(pixels[y*source.width+source.width*2/3].a,Is.GreaterThan(200),"Pause must include its right vertical stroke.");
                Assert.That(pixels[y*source.width+source.width/2].a,Is.LessThan(10),"Pause strokes must have a transparent gap, not a solid block or another icon.");
                Assert.That(ImageConversion.LoadImage(source,File.ReadAllBytes(Path.Combine(folder,"play.png"))),Is.True);
                pixels=source.GetPixels32();y=source.height/2;
                Assert.That(pixels[y*source.width+(int)(source.width*9f/24)].a,Is.GreaterThan(200),"Play retains its left outline.");
                Assert.That(pixels[y*source.width+source.width/2].a,Is.LessThan(10),"HTML play is an outlined triangle with a transparent interior.");
            }
            finally { UnityEngine.Object.DestroyImmediate(source); }
        }

        private static void CheckAtlas(ReferenceArtwork artwork,string resource,int columns,int rows,string[] keys,List<Sprite> owned)
        {
            var texture=Resources.Load<Texture2D>("UIReference/"+resource);Assert.That(texture,Is.Not.Null);
            var rectangles=new List<Rect>();double coveredArea=0;
            for(int index=0;index<keys.Length;index++)
            {
                var sprite=artwork.GetSprite(keys[index]);Assert.That(sprite,Is.Not.Null,keys[index]);owned.Add(sprite);
                Assert.That(artwork.GetSprite(keys[index]),Is.SameAs(sprite),"Repeated lookup must retain the same owner lease.");
                Assert.That(sprite.texture,Is.SameAs(texture));var rect=sprite.rect;
                Assert.That(rect.width,Is.EqualTo((float)texture.width/columns).Within(.02f),keys[index]);
                Assert.That(rect.height,Is.EqualTo((float)texture.height/rows).Within(.02f),keys[index]+" preserves non-square atlas height");
                Assert.That(rect.xMin,Is.EqualTo(index%columns*(float)texture.width/columns).Within(.02f));
                Assert.That(rect.yMax,Is.EqualTo(texture.height-index/columns*(float)texture.height/rows).Within(.02f),"Semantic rows run top to bottom.");
                foreach(var prior in rectangles)Assert.That(OverlapArea(prior,rect),Is.LessThan(.05f),"Semantic entries must not accidentally reuse the same tile.");
                rectangles.Add(rect);coveredArea+=(double)rect.width*rect.height;
            }
            Assert.That(coveredArea,Is.EqualTo((double)texture.width*texture.height).Within(texture.width*.1),resource+" full atlas coverage");
        }
        private static float OverlapArea(Rect a,Rect b)=>Mathf.Max(0,Mathf.Min(a.xMax,b.xMax)-Mathf.Max(a.xMin,b.xMin))*Mathf.Max(0,Mathf.Min(a.yMax,b.yMax)-Mathf.Max(a.yMin,b.yMin));

        private sealed class Contour
        {
            public int Id,Area;public Rect Bounds;
        }
        private static void CheckIsolatedSubjects(ReferenceArtwork artwork,List<Sprite> owned,string sourceName,string keyPrefix,string[] keys,Vector2[] topCenters)
        {
            // These points identify the visible semantic subjects in the approved
            // source image; they are not production UV rectangles or equal tiles.
            var source=new Texture2D(2,2);
            try
            {
                Assert.That(ImageConversion.LoadImage(source,File.ReadAllBytes(Path.Combine(UnityEngine.Application.dataPath,"RushHourKitchen/UI/Resources/UIReference/"+sourceName+".png"))),Is.True);
                var pixels=source.GetPixels32();var ids=new int[pixels.Length];var contours=new List<Contour>();var queue=new Queue<int>();
                // Every icon has one connected opaque body; alpha>=200 excludes
                // antialias fringe/noise without approximating its bounding box.
                for(int start=0;start<pixels.Length;start++)
                {
                    if(ids[start]!=0||pixels[start].a<200)continue;
                    int id=contours.Count+1,minX=source.width,minY=source.height,maxX=0,maxY=0,area=0;ids[start]=id;queue.Enqueue(start);
                    while(queue.Count>0)
                    {
                        int current=queue.Dequeue(),x=current%source.width,y=current/source.width;area++;minX=Math.Min(minX,x);minY=Math.Min(minY,y);maxX=Math.Max(maxX,x);maxY=Math.Max(maxY,y);
                        void Visit(int nx,int ny)
                        {
                            if(nx<0||nx>=source.width||ny<0||ny>=source.height)return;int n=ny*source.width+nx;
                            if(ids[n]==0&&pixels[n].a>=200){ids[n]=id;queue.Enqueue(n);}
                        }
                        Visit(x-1,y);Visit(x+1,y);Visit(x,y-1);Visit(x,y+1);
                    }
                    contours.Add(new Contour{Id=id,Area=area,Bounds=new Rect(minX,minY,maxX-minX+1,maxY-minY+1)});
                }
                Assert.That(contours.Count,Is.EqualTo(keys.Length),sourceName+" approved source must retain its independently isolated opaque subjects.");
                var selected=new HashSet<int>();
                for(int index=0;index<keys.Length;index++)
                {
                    var point=new Vector2(topCenters[index].x,source.height-topCenters[index].y);
                    var contour=contours.Single(c=>c.Bounds.Contains(point));Assert.That(selected.Add(contour.Id),Is.True,"Semantic subjects must be distinct.");
                    var sprite=artwork.GetSprite(keyPrefix+keys[index]);Assert.That(sprite,Is.Not.Null,keys[index]);owned.Add(sprite);
                    Assert.That(sprite.texture,Is.SameAs(Resources.Load<Texture2D>("UIReference/"+sourceName)),keyPrefix+keys[index]+" approved source texture");
                    Assert.That(artwork.GetSprite(keyPrefix+keys[index]),Is.SameAs(sprite));
                    float sx=(float)source.width/sprite.texture.width,sy=(float)source.height/sprite.texture.height;
                    var actual=new Rect(sprite.rect.x*sx,sprite.rect.y*sy,sprite.rect.width*sx,sprite.rect.height*sy);
                    Assert.That(actual.xMin,Is.GreaterThanOrEqualTo(0));Assert.That(actual.yMin,Is.GreaterThanOrEqualTo(0));Assert.That(actual.xMax,Is.LessThanOrEqualTo(source.width+.01f));Assert.That(actual.yMax,Is.LessThanOrEqualTo(source.height+.01f));
                    Assert.That(actual.Contains(point),Is.True,keys[index]+" semantic center");
                    Assert.That(actual.xMin,Is.LessThanOrEqualTo(contour.Bounds.xMin+.5f),keys[index]+" complete left edge");Assert.That(actual.yMin,Is.LessThanOrEqualTo(contour.Bounds.yMin+.5f),keys[index]+" complete bottom edge");
                    Assert.That(actual.xMax,Is.GreaterThanOrEqualTo(contour.Bounds.xMax-.5f),keys[index]+" complete right edge");Assert.That(actual.yMax,Is.GreaterThanOrEqualTo(contour.Bounds.yMax-.5f),keys[index]+" complete top edge");
                    int adjacentPixels=0;var firstAdjacent=Vector2Int.zero;
                    for(int y=Mathf.FloorToInt(actual.yMin);y<Mathf.CeilToInt(actual.yMax);y++)for(int x=Mathf.FloorToInt(actual.xMin);x<Mathf.CeilToInt(actual.xMax);x++)
                    {
                        if(x<0||x>=source.width||y<0||y>=source.height)continue;int other=ids[y*source.width+x];
                        if(other!=0&&other!=contour.Id){if(adjacentPixels==0)firstAdjacent=new Vector2Int(x,y);adjacentPixels++;}
                    }
                    Assert.That(adjacentPixels,Is.Zero,keys[index]+" contains an opaque fragment from another subject; first pixel "+firstAdjacent);
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(source); }
        }
    }
}
