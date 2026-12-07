using System;
using System.Collections.Generic;
using UnityEngine;

namespace RHK.UI
{
    /// <summary>Replaceable UI-only art boundary; owns generated sprite views, never domain state.</summary>
    public interface IUiArtwork:IDisposable
    {
        Sprite GetSprite(string semanticKey);
    }
    public sealed class ReferenceArtwork:IUiArtwork
    {
        private readonly RHK.Localization.ILocalization localization;
        private readonly string profile;
        public ReferenceArtwork(RHK.Localization.ILocalization localization=null,string profile="default")
        {this.localization=localization??RHK.Localization.LocalizationCatalog.Russian();this.profile=profile;}

        private readonly Dictionary<string,Sprite> sprites=new Dictionary<string,Sprite>(StringComparer.Ordinal);
        private readonly Dictionary<string,Texture2D> textures=new Dictionary<string,Texture2D>(StringComparer.Ordinal);
        private bool disposed;
        private static readonly string[] Dishes={"salad","burger","soup","sandwich","stew","cheese-salad"};
        private static readonly string[] Ingredients={"vegetables","greens","bun","meat","broth","cheese"};
        private static readonly string[] Upgrades={"knife","burner","assembly","training"};
        private static readonly string[] Icons={"coin","clock","pause","play","knife","pot","plate","bell","warning","pin","lock","star","reset","check","close","gear"};
        // Top-left source coordinates in the original 1263x1246 Status sheet.
        // Its painted rows are not uniform cells: each rect contains one contour
        // with transparent margin and excludes adjacent icons (no PNG changes).
        private static readonly Rect[] StatusSourceRects={
            new Rect(54,61,269,279),new Rect(333,51,287,292),new Rect(633,60,273,272),new Rect(926,60,275,272),
            new Rect(54,354,271,286),new Rect(322,366,312,263),new Rect(629,395,287,226),new Rect(924,372,288,257),
            new Rect(45,652,287,263),new Rect(372,638,211,288),new Rect(645,635,245,282),new Rect(924,647,286,265),
            new Rect(51,942,255,271),new Rect(336,938,281,275),new Rect(631,938,277,274),new Rect(916,927,295,293)
        };
        // Top-left painted contours in the original 2172x724 upgrade sheet.
        // Equal quarters overlap the assembly illustration at the burner's right edge.
        private static readonly Rect[] UpgradeSourceRects={
            new Rect(48,139,488,459),new Rect(560,152,487,460),
            new Rect(1069,93,552,551),new Rect(1644,92,488,514)
        };
        public Sprite GetSprite(string key)
        {
            if(disposed)throw new ObjectDisposedException(nameof(ReferenceArtwork));
            if(string.IsNullOrEmpty(key))return null;
            if(key.StartsWith("station.",StringComparison.Ordinal)&&key.IndexOf('.',8)<0)key+=".0";
            if(sprites.TryGetValue(key,out var existing))return existing;
            var localizedPath=localization.Image(key,profile);
            if(localizedPath!=null)
            {
                if(!textures.TryGetValue(localizedPath,out var localized)){localized=Resources.Load<Texture2D>(localizedPath);if(localized==null)throw new InvalidOperationException("Missing localized artwork: "+localizedPath);textures.Add(localizedPath,localized);}
                var image=Sprite.Create(localized,new Rect(0,0,localized.width,localized.height),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect);image.name="RHK.UI.Reference."+key;sprites.Add(key,image);return image;
            }
            if(key.StartsWith("icon.",StringComparison.Ordinal))
            {
                string path="UIReference/LineIcons/"+key.Substring(5);
                if(!textures.TryGetValue(path,out var line)){line=Resources.Load<Texture2D>(path);textures.Add(path,line);}
                if(line!=null){var glyph=Sprite.Create(line,new Rect(0,0,line.width,line.height),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect);glyph.name="RHK.UI.Reference."+key;sprites.Add(key,glyph);return glyph;}
            }
            string texture;int columns=1,rows=1,index=0;
            if(key.StartsWith("dish.",StringComparison.Ordinal)){texture="Dishes";columns=3;rows=2;index=Array.IndexOf(Dishes,key.Substring(5));}
            else if(key.StartsWith("ingredient.",StringComparison.Ordinal)){texture="Ingredients";columns=3;rows=2;index=Array.IndexOf(Ingredients,key.Substring(11));}
            else if(key.StartsWith("upgrade.",StringComparison.Ordinal)){texture="Upgrades";columns=4;index=Array.IndexOf(Upgrades,key.Substring(8));}
            else if(key.StartsWith("icon.",StringComparison.Ordinal)){texture="Status";columns=4;rows=4;index=Array.IndexOf(Icons,key.Substring(5));}
            else if(key.StartsWith("room.",StringComparison.Ordinal))texture="RoomPreviews/kitchen-"+key.Substring(5).ToLowerInvariant();
            else if(key=="home")texture="HomePreview";
            else if(key=="campaign.first")texture="CampaignFirst";
            else if(key=="campaign.layout")texture="CampaignLayout";
            else if(key=="logo")texture="TitleWordmark";
            else if(key=="tutorial.chef")texture="TutorialChef";
            else if(key.StartsWith("station.",StringComparison.Ordinal))
            {var station=key.Substring(8);texture="StationPreviews/"+station.Replace('.','-')+(station.IndexOf('.')<0?"-0":"");}
            else return null;
            if(index<0)return null;
            if(!textures.TryGetValue(texture,out var source)){source=Resources.Load<Texture2D>("UIReference/"+texture);textures.Add(texture,source);}
            if(source==null)return null;
            float width=(float)source.width/columns,height=(float)source.height/rows;
            var rect=new Rect(index%columns*width,(rows-1-index/columns)*height,width,height);
            if(texture=="Status")
            {
                var painted=StatusSourceRects[index];float scaleX=source.width/1263f,scaleY=source.height/1246f;
                rect=new Rect(painted.x*scaleX,(1246-painted.yMax)*scaleY,painted.width*scaleX,painted.height*scaleY);
            }
            if(texture=="Upgrades")
            {
                var painted=UpgradeSourceRects[index];float scaleX=source.width/2172f,scaleY=source.height/724f;
                rect=new Rect(painted.x*scaleX,(724-painted.yMax)*scaleY,painted.width*scaleX,painted.height*scaleY);
            }
            var sprite=Sprite.Create(source,rect,new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect);
            sprite.name="RHK.UI.Reference."+key;sprites.Add(key,sprite);return sprite;
        }
        public void Dispose()
        {if(disposed)return;disposed=true;foreach(var sprite in sprites.Values)if(sprite!=null)UnityEngine.Object.Destroy(sprite);sprites.Clear();textures.Clear();}
    }
}
