using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace RHK.Localization.Editor
{
 [Serializable] public sealed class TextRow {public string key,value;public string[] sources;}
 [Serializable] public sealed class ImageRow {public string locale,profile,slot,resourcePath;}
 [Serializable] public sealed class CatalogDocument {public string locale="ru";public TextRow[] strings;public ImageRow[] assets;}
 public static class LocalizationCatalogAuthoring
 {
  public const string CatalogPath="Assets/RushHourKitchen/Localization.Unity/Resources/LocalizationCatalogs/ru.json";
  public const string GeneratedPath="Assets/RushHourKitchen/Localization/DefaultText.g.cs";
  public static CatalogDocument Read()=>JsonUtility.FromJson<CatalogDocument>(File.ReadAllText(CatalogPath,Encoding.UTF8));
  public static void Validate(CatalogDocument doc)
  {
   if(doc==null||doc.locale!="ru"||doc.strings==null||doc.strings.Length==0)throw new InvalidOperationException("Russian catalog is required.");
   var keys=new HashSet<string>(StringComparer.Ordinal);
   foreach(var row in doc.strings)
   {
    if(row==null||!Regex.IsMatch(row.key??"","^text\\.[a-f0-9]{12}$")||!keys.Add(row.key)||string.IsNullOrWhiteSpace(row.value))throw new InvalidOperationException("Invalid/duplicate/empty localization row: "+row?.key);
    LocalizationCatalog.FormatArguments(row.value);
    var compiled=DefaultText.Entries;if(compiled.TryGetValue(row.key,out var old)&&!LocalizationCatalog.FormatArguments(old).SetEquals(LocalizationCatalog.FormatArguments(row.value)))throw new InvalidOperationException("Do not remove or add format arguments: "+row.key);
   }
   foreach(var file in Directory.GetFiles("Assets/RushHourKitchen","*.cs",SearchOption.AllDirectories).Where(x=>!x.Contains("Localization")))
   {
    var source=File.ReadAllText(file);foreach(Match m in Regex.Matches(source,"text\\.[a-f0-9]{12}"))if(!keys.Contains(m.Value))throw new InvalidOperationException("Referenced localization key removed: "+m.Value+" in "+file);
    foreach(Match m in Regex.Matches(source,"DefaultText\\.K_([a-f0-9]{12})"))if(!keys.Contains("text."+m.Groups[1].Value))throw new InvalidOperationException("Referenced default text removed: "+file);
   }
   foreach(var file in Directory.GetFiles("Assets/RushHourKitchen/UI/Resources","*.uxml"))foreach(Match m in Regex.Matches(File.ReadAllText(file),"loc:(text\\.[a-f0-9]{12})"))if(!keys.Contains(m.Groups[1].Value))throw new InvalidOperationException("Referenced template text removed: "+file);
   var imageKeys=new HashSet<string>(StringComparer.Ordinal);
   foreach(var row in doc.assets??Array.Empty<ImageRow>())
   {
    if(row==null||!imageKeys.Add(row.locale+":"+row.profile+":"+row.slot)||Resources.Load<Texture2D>(row.resourcePath)==null)throw new InvalidOperationException("Missing/duplicate localized image: "+row?.slot);
   }
  }
  public static string Quote(string text)
  {
   var b=new StringBuilder("\"");foreach(char c in text){switch(c){case '\\':b.Append("\\\\");break;case '"':b.Append("\\\"");break;case '\n':b.Append("\\n");break;case '\r':b.Append("\\r");break;case '\t':b.Append("\\t");break;default:if(char.IsControl(c)||c=='\u2028'||c=='\u2029')b.Append("\\u").Append(((int)c).ToString("x4"));else b.Append(c);break;}}return b.Append('"').ToString();
  }
  public static string GeneratedSource(CatalogDocument doc)
  {
   var b=new StringBuilder("// Generated from Localization.Unity/Resources/LocalizationCatalogs/ru.json. Edit the catalog, not this file.\nusing System;\nusing System.Collections.Generic;\nusing System.Collections.ObjectModel;\nusing System.Globalization;\nnamespace RHK.Localization\n{\n public static class DefaultText\n {\n");
   foreach(var row in doc.strings.OrderBy(x=>x.key,StringComparer.Ordinal))b.Append("  public const string K_").Append(row.key.Substring(5)).Append(" = ").Append(Quote(row.value)).Append(";\n");
   b.Append("  private static readonly IReadOnlyDictionary<string,string> values=new ReadOnlyDictionary<string,string>(new Dictionary<string,string>(StringComparer.Ordinal){\n");
   foreach(var row in doc.strings.OrderBy(x=>x.key,StringComparer.Ordinal))b.Append("   {").Append(Quote(row.key)).Append(",K_").Append(row.key.Substring(5)).Append("},\n");
   b.Append("  });\n  public static IDictionary<string,string> Entries=>new Dictionary<string,string>(values);\n  public static LocalizedImage[] Images=>new LocalizedImage[]{");
   b.Append(string.Join(",",(doc.assets??Array.Empty<ImageRow>()).Select(x=>"new LocalizedImage("+string.Join(",",new[]{x.locale,x.profile,x.slot,x.resourcePath}.Select(Quote))+")")));
   b.Append("};\n  public static string Text(string key,params object[] args){if(!values.TryGetValue(key,out var text))throw new KeyNotFoundException(\"Missing localization key: \"+key);return args!=null&&args.Length>0?string.Format(CultureInfo.CurrentCulture,text,args):text;}\n }\n}\n");return b.ToString();
  }
  public static void Save(CatalogDocument doc)
  {Validate(doc);File.WriteAllText(CatalogPath,JsonUtility.ToJson(doc,true),new UTF8Encoding(false));Generate();AssetDatabase.Refresh();}
  public static void Generate()
  {
   var doc=Read();Validate(doc);var source=GeneratedSource(doc);
   if(!File.Exists(GeneratedPath)||File.ReadAllText(GeneratedPath,Encoding.UTF8)!=source)File.WriteAllText(GeneratedPath,source,new UTF8Encoding(false));
  }
  [MenuItem("Tools/RHK/Localization/Regenerate Russian catalog")]
  public static void Regenerate(){Generate();AssetDatabase.Refresh();Debug.Log("RHK_LOCALIZATION_GENERATED "+Read().strings.Length);}
 }
 public sealed class LocalizationCatalogImporter:AssetPostprocessor
 {
  private static void OnPostprocessAllAssets(string[] imported,string[] deleted,string[] moved,string[] from)
  {if(imported.Contains(LocalizationCatalogAuthoring.CatalogPath)){try{LocalizationCatalogAuthoring.Generate();}catch(Exception e){Debug.LogError("Localization catalog rejected: "+e.Message);}}}
 }
 public sealed class LocalizationBuildGuard:IPreprocessBuildWithReport
 {
  public int callbackOrder=>-100;
  public void OnPreprocessBuild(BuildReport report)
  {
   var doc=LocalizationCatalogAuthoring.Read();LocalizationCatalogAuthoring.Validate(doc);
   if(File.ReadAllText(LocalizationCatalogAuthoring.GeneratedPath,Encoding.UTF8)!=LocalizationCatalogAuthoring.GeneratedSource(doc))throw new BuildFailedException("Regenerate localization catalog before building.");
  }
 }
}
