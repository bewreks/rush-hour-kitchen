using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace RHK.Tests.G4
{
    public sealed class PortableUiFontTests
    {
        [Test] public void G4_FONT_001_RequiredRussianAndUiSymbolsHavePersistedAtlasGlyphsWithoutOsFallback()
        {
            var regular=Resources.Load<FontAsset>("Fonts/SourceSans3-Regular-SDF");var bold=Resources.Load<FontAsset>("Fonts/SourceSans3-Bold-SDF");var symbols=Resources.Load<FontAsset>("Fonts/NotoSansSymbols2-SDF");
            Assert.That(regular,Is.Not.Null);Assert.That(bold,Is.Not.Null);Assert.That(symbols,Is.Not.Null);
            foreach(var font in new[]{regular,bold,symbols})
            {
                Assert.That(EditorUtility.IsPersistent(font),Is.True,font.name+" must be a build asset, not a transient Editor font");
                Assert.That(font.atlasPopulationMode,Is.Not.EqualTo(AtlasPopulationMode.DynamicOS),font.name+" cannot depend on installed desktop fonts");
                Assert.That(font.sourceFontFile,Is.Not.Null,font.name+" has an embedded TTF for dynamic continuation");Assert.That(EditorUtility.IsPersistent(font.sourceFontFile),Is.True);
                Assert.That(AssetDatabase.GetAssetPath(font.sourceFontFile).StartsWith("Assets/",StringComparison.Ordinal),Is.True);
                Assert.That(font.material,Is.Not.Null);Assert.That(EditorUtility.IsPersistent(font.material),Is.True);
                Assert.That(font.atlasTextures,Is.Not.Empty);foreach(var atlas in font.atlasTextures){Assert.That(atlas,Is.Not.Null);Assert.That(EditorUtility.IsPersistent(atlas),Is.True);}
                var serialized=new SerializedObject(font);var clear=serialized.FindProperty("m_ClearDynamicDataOnBuild");Assert.That(clear,Is.Not.Null);Assert.That(clear.boolValue,Is.False,"Build must retain prewarmed glyphs.");
                font.ReadFontAssetDefinition();
            }
            CollectionAssert.Contains(regular.fallbackFontAssetTable,symbols);CollectionAssert.Contains(bold.fallbackFontAssetTable,symbols);
            // Actual product alphabet and the exact missing Web glyphs; no Font.GetCharacterInfo or OS-font APIs.
            const string text="АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯабвгдеёжзийклмнопрстуфхцчшщъыьэюя0123456789✓◉×→—…·°★△";
            foreach(var primary in new[]{regular,bold})foreach(uint code in text.Select(character=>(uint)character).Distinct())
            {
                var provider=FindPersistedGlyph(primary,code,new HashSet<FontAsset>());Assert.That(provider,Is.Not.Null,primary.name+" missing U+"+code.ToString("X4"));
                var character=provider.characterLookupTable[code];Assert.That(character.glyph.index,Is.GreaterThan(0),"A .notdef square is not a glyph for U+"+code.ToString("X4"));
                Assert.That(character.glyph.glyphRect.width,Is.GreaterThan(0));Assert.That(character.glyph.glyphRect.height,Is.GreaterThan(0));
                Assert.That(character.glyph.atlasIndex,Is.InRange(0,provider.atlasTextures.Length-1));
                if(code==0x2713||code==0x25C9)Assert.That(provider==primary||provider==symbols,Is.True,"Symbols must resolve through the embedded source or its bundled fallback; never an OS font.");
            }
            var panel=Resources.Load<PanelSettings>("GamePanelSettings");Assert.That(panel,Is.Not.Null);Assert.That(panel.textSettings,Is.Not.Null,"Native popup/control fallback must also be portable.");
            Assert.That(EditorUtility.IsPersistent(panel.textSettings),Is.True);
            Assert.That(panel.textSettings.defaultFontAsset,Is.SameAs(regular),"Unstyled native controls must use the bundled primary, not an Editor system font.");
            CollectionAssert.Contains(panel.textSettings.fallbackFontAssets,symbols,"Native popup/control fallback must include the same bundled symbols.");
        }
        private static FontAsset FindPersistedGlyph(FontAsset font,uint code,HashSet<FontAsset> visited)
        {
            if(font==null||!visited.Add(font))return null;
            if(font.characterLookupTable.ContainsKey(code))return font;
            foreach(var fallback in font.fallbackFontAssetTable??new List<FontAsset>()){var found=FindPersistedGlyph(fallback,code,visited);if(found!=null)return found;}
            return null;
        }
    }
}
