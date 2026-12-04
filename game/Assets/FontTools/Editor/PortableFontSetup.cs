using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace RHK.FontTools.Editor
{
    /// <summary>Embedded, persisted TextCore fonts. No system font or OS fallback lookup is configured.</summary>
    public static class PortableFontSetup
    {
        const string Root="Assets/RushHourKitchen/UI/Resources/Fonts/";
        static readonly uint[] RequiredSymbols={0x2713,0x25C9,0x2605,0x25B3};
        const string UiSymbols="✓◉★△⚠↑↓←→✔✕✖×−–—…·°▸▾▶▮№";
        [Serializable] sealed class Report { public string unity;public List<FontReport> fonts=new List<FontReport>();public string[] requiredSymbols;public bool regularCoverage,boldCoverage; }
        [Serializable] sealed class FontReport {public string path,source,sourceSha256,population,shader;public int glyphs,characters,atlasCount;public string[] persistedAtlases;public string[] fallbacks;}

        [MenuItem("Rush Hour Kitchen/UI/Configure portable SDF fonts")]
        public static void ConfigureFonts()
        {
            AssetDatabase.Refresh();
            var symbols=Create("NotoSansSymbols2-Regular.ttf","NotoSansSymbols2-SDF");
            var regular=Create("SourceSans3-Regular.ttf","SourceSans3-Regular-SDF");
            var bold=Create("SourceSans3-Bold.ttf","SourceSans3-Bold-SDF");
            symbols.fallbackFontAssetTable=new List<FontAsset>();
            regular.fallbackFontAssetTable=new List<FontAsset>{symbols};bold.fallbackFontAssetTable=new List<FontAsset>{symbols};
            regular.fontWeightTable[7]=new FontWeightPair {regularTypeface=bold};
            regular.fontWeightTable[9]=new FontWeightPair {regularTypeface=bold};
            var basic=Enumerable.Range(32,95).Concat(Enumerable.Range(0x400,0x60)).Concat(UiSymbols.Select(c=>(int)c)).Select(c=>(uint)c).Distinct().ToArray();
            Warm(regular,basic);Warm(bold,basic);Warm(symbols,UiSymbols.Select(c=>(uint)c).Distinct());
            foreach(var font in new[]{symbols,regular,bold})PersistChildren(font);
            foreach(var cp in RequiredSymbols)
            {
                if(!symbols.HasCharacter(cp,false,false))throw new InvalidOperationException("Symbols2 persisted glyph absent U+"+cp.ToString("X4"));
                if(!regular.HasCharacter(cp,true,false)||!bold.HasCharacter(cp,true,false))throw new InvalidOperationException("Embedded fallback coverage failed U+"+cp.ToString("X4"));
            }
            foreach(var cp in "АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯабвгдеёжзийклмнопрстуфхцчшщъыьэюя".Select(c=>(uint)c))
                if(!regular.HasCharacter(cp,false,false)||!bold.HasCharacter(cp,false,false))throw new InvalidOperationException("Source Sans 3 Cyrillic glyph absent U+"+cp.ToString("X4"));
            AssetDatabase.SaveAssets();
            // Force disk reload before reporting: native in-memory lookup alone is insufficient for a Web build.
            foreach(var font in new[]{symbols,regular,bold})AssetDatabase.ImportAsset(AssetDatabase.GetAssetPath(font),ImportAssetOptions.ForceUpdate);
            var report=new Report {unity=UnityEngine.Application.unityVersion,requiredSymbols=RequiredSymbols.Select(c=>"U+"+c.ToString("X4")).ToArray()};
            foreach(var key in new[]{"SourceSans3-Regular-SDF","SourceSans3-Bold-SDF","NotoSansSymbols2-SDF"})
            {
                var font=AssetDatabase.LoadAssetAtPath<FontAsset>(Root+key+".asset");ValidatePersistence(font);
                report.fonts.Add(new FontReport {path=AssetDatabase.GetAssetPath(font),source=AssetDatabase.GetAssetPath(font.sourceFontFile),sourceSha256=Hash(AssetDatabase.GetAssetPath(font.sourceFontFile)),population=font.atlasPopulationMode.ToString(),shader=font.material.shader.name,glyphs=font.glyphTable.Count,characters=font.characterTable.Count,atlasCount=font.atlasTextures.Length,persistedAtlases=font.atlasTextures.Select(t=>AssetDatabase.GetAssetPath(t)+"#"+t.name+" "+t.width+"x"+t.height).ToArray(),fallbacks=font.fallbackFontAssetTable.Select(AssetDatabase.GetAssetPath).ToArray()});
            }
            var persistedRegular=AssetDatabase.LoadAssetAtPath<FontAsset>(Root+"SourceSans3-Regular-SDF.asset");var persistedBold=AssetDatabase.LoadAssetAtPath<FontAsset>(Root+"SourceSans3-Bold-SDF.asset");
            report.regularCoverage=RequiredSymbols.All(c=>persistedRegular.HasCharacter(c,true,false));report.boldCoverage=RequiredSymbols.All(c=>persistedBold.HasCharacter(c,true,false));
            if(!report.regularCoverage||!report.boldCoverage)throw new InvalidOperationException("Coverage did not survive asset import.");
            ConfigurePanelTextSettings(persistedRegular,AssetDatabase.LoadAssetAtPath<FontAsset>(Root+"NotoSansSymbols2-SDF.asset"));
            var output=Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath,"../../outputs/UI-FIDELITY-QA/fonts"));Directory.CreateDirectory(output);File.WriteAllText(Path.Combine(output,"font-assets.json"),JsonUtility.ToJson(report,true));
            Debug.Log("PORTABLE_SDF_FONTS_CONFIGURED embedded Source Sans 3 Regular/Bold + Noto Symbols2, Cyrillic and symbols verified");
        }
        static void ConfigurePanelTextSettings(FontAsset regular,FontAsset symbols)
        {
            string path=Root+"RhkPanelTextSettings.asset";
            var text=AssetDatabase.LoadAssetAtPath<PanelTextSettings>(path);
            if(text==null){text=ScriptableObject.CreateInstance<PanelTextSettings>();text.name="RhkPanelTextSettings";AssetDatabase.CreateAsset(text,path);}
            text.defaultFontAsset=regular;text.defaultFontAssetPath="Fonts/";
            text.fallbackFontAssets=new List<FontAsset>{symbols};text.clearDynamicDataOnBuild=false;text.displayWarnings=true;
            // A persisted empty OS table keeps native controls portable as well.
            var serialized=new SerializedObject(text);var os=serialized.FindProperty("m_FallbackOSFontAssets");if(os!=null){os.arraySize=0;serialized.ApplyModifiedPropertiesWithoutUndo();}
            var panel=AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/RushHourKitchen/UI/Resources/GamePanelSettings.asset");
            if(panel==null)throw new InvalidOperationException("GamePanelSettings missing.");
            panel.textSettings=text;EditorUtility.SetDirty(text);EditorUtility.SetDirty(panel);AssetDatabase.SaveAssets();
        }
        static FontAsset Create(string sourceName,string key)
        {
            string sourcePath=Root+sourceName;var importer=AssetImporter.GetAtPath(sourcePath) as TrueTypeFontImporter;
            if(importer==null)throw new InvalidOperationException("Missing embedded font "+sourcePath);
            if(!importer.includeFontData){importer.includeFontData=true;importer.SaveAndReimport();}
            var source=AssetDatabase.LoadAssetAtPath<Font>(sourcePath);string path=Root+key+".asset";
            var asset=AssetDatabase.LoadAssetAtPath<FontAsset>(path);
            if(asset==null)
            {
                asset=FontAsset.CreateFontAsset(source,48,6,GlyphRenderMode.SDFAA,1024,1024,AtlasPopulationMode.Dynamic,true);
                if(asset==null)throw new InvalidOperationException("Could not load embedded font face "+sourcePath);
                asset.name=key;AssetDatabase.CreateAsset(asset,path);
            }
            LogSourceReference("cold-before",asset,source);
            // Do not reassign the same population mode after a domain reload. In
            // Unity6000.3 that setter copies an unserialized Editor reference into
            // m_SourceFontFile, clearing an otherwise valid embedded font reference.
            if(asset.atlasPopulationMode!=AtlasPopulationMode.Dynamic)throw new InvalidOperationException("Font asset is not embedded-source Dynamic: "+path);
            asset.isMultiAtlasTexturesEnabled=true;
            LogSourceReference("validated-after",asset,source);
            if(asset.sourceFontFile!=source)throw new InvalidOperationException("Font asset uses an unexpected source or OS font: "+path);
            var serialized=new SerializedObject(asset);var clear=serialized.FindProperty("m_ClearDynamicDataOnBuild");
            if(clear==null)throw new InvalidOperationException("Font asset build-persistence setting unavailable.");
            clear.boolValue=false;serialized.ApplyModifiedPropertiesWithoutUndo();return asset;
        }
        static void LogSourceReference(string stage,FontAsset asset,Font requested)
        {
            var actual=asset.sourceFontFile;var stored=new SerializedObject(asset).FindProperty("m_SourceFontFile").objectReferenceValue;
            string Describe(UnityEngine.Object value)
            {
                if(value==null)return "null";
                string path=AssetDatabase.GetAssetPath(value);
                return value.GetType().FullName+" instance="+value.GetInstanceID()+" path="+path+" guid="+AssetDatabase.AssetPathToGUID(path);
            }
            Debug.Log("PORTABLE_FONT_SOURCE "+stage+" asset="+AssetDatabase.GetAssetPath(asset)+" mode="+asset.atlasPopulationMode+" requested=["+Describe(requested)+"] actual=["+Describe(actual)+"] serialized=["+Describe(stored)+"]");
        }
        static void Warm(FontAsset asset,IEnumerable<uint> codePoints)
        {
            foreach(var cp in codePoints)asset.HasCharacter(cp,false,true);
            EditorUtility.SetDirty(asset);
        }
        static void PersistChildren(FontAsset asset)
        {
            if(asset.material==null||asset.material.shader==null)throw new InvalidOperationException("SDF material missing: "+asset.name);
            if(!AssetDatabase.Contains(asset.material))AssetDatabase.AddObjectToAsset(asset.material,asset);
            foreach(var atlas in asset.atlasTextures)
            {
                if(atlas==null||atlas.width==0||atlas.height==0)throw new InvalidOperationException("Prewarmed atlas missing: "+asset.name);
                if(!AssetDatabase.Contains(atlas))AssetDatabase.AddObjectToAsset(atlas,asset);EditorUtility.SetDirty(atlas);
            }
            EditorUtility.SetDirty(asset.material);EditorUtility.SetDirty(asset);
        }
        static void ValidatePersistence(FontAsset asset)
        {
            if(asset==null||asset.atlasPopulationMode!=AtlasPopulationMode.Dynamic||asset.sourceFontFile==null||!AssetDatabase.Contains(asset.material)||asset.atlasTextures.Any(t=>t==null||!AssetDatabase.Contains(t)))throw new InvalidOperationException("Font/material/atlas was not persisted.");
            if(asset.material.mainTexture!=asset.atlasTextures[0])throw new InvalidOperationException("Font material does not reference its persisted atlas.");
        }
        static string Hash(string path){using(var sha=SHA256.Create())return string.Concat(sha.ComputeHash(File.ReadAllBytes(path)).Select(x=>x.ToString("x2")));}
    }
}
