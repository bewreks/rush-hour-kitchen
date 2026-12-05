using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace RHK.Localization.Unity
{
 public static class LocalizationRuntime
 {
  [Serializable] private sealed class Row {public string key,value;}
  [Serializable] private sealed class ImageRow {public string locale,profile,slot,resourcePath;}
  [Serializable] private sealed class Document {public string locale;public Row[] strings;public ImageRow[] assets;}
  public static string[] AvailableLocales()=>Resources.LoadAll<TextAsset>("LocalizationCatalogs").Select(x=>Read(x).locale).OrderBy(x=>x,StringComparer.Ordinal).ToArray();
  private static Document Read(TextAsset asset)
  {var doc=JsonUtility.FromJson<Document>(asset.text);if(doc==null||string.IsNullOrWhiteSpace(doc.locale)||doc.strings==null)throw new InvalidOperationException("Invalid localization catalog: "+asset.name);return doc;}
  private static Dictionary<string,string> Texts(Document doc)=>doc.strings.ToDictionary(x=>x.key,x=>x.value,StringComparer.Ordinal);
  private static IEnumerable<LocalizedImage> Images(Document doc)=>(doc.assets??Array.Empty<ImageRow>()).Select(x=>new LocalizedImage(string.IsNullOrEmpty(x.locale)?doc.locale:x.locale,x.profile,x.slot,x.resourcePath));
  public static ILocalization Create(string locale="ru")
  {
   if(string.IsNullOrWhiteSpace(locale)||locale.Contains("/")||locale.Contains("\\")||locale.Contains(".."))throw new ArgumentException("Invalid locale code.");
   var asset=Resources.Load<TextAsset>("LocalizationCatalogs/ru");if(asset==null)throw new InvalidOperationException("Russian fallback catalog is missing.");var baseline=Read(asset);if(baseline.locale!="ru")throw new InvalidOperationException("Invalid fallback locale.");
   if(locale=="ru")return new LocalizationCatalog("ru",Texts(baseline),images:Images(baseline));
   var translated=Resources.Load<TextAsset>("LocalizationCatalogs/"+locale);
   if(translated==null)return new LocalizationCatalog(locale,Texts(baseline),images:Images(baseline));
   var doc=Read(translated);if(doc.locale!=locale)throw new InvalidOperationException("Locale/file mismatch.");
   return new LocalizationCatalog(locale,Texts(baseline),Texts(doc),Images(baseline).Concat(Images(doc)));
  }
 }
}
