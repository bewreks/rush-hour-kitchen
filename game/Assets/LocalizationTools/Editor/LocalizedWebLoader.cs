using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
namespace RHK.Localization.Editor
{
 public sealed class LocalizedWebLoader:IPostprocessBuildWithReport
 {
  public int callbackOrder=>0;
  public static string Render(string template,CatalogDocument catalog)
  {
   var values=catalog.strings.ToDictionary(x=>x.key,x=>x.value,StringComparer.Ordinal);
   return Regex.Replace(template,"@@RHK_(HTML|JS):(text\\.[a-f0-9]{12})@@",m=>
   {if(!values.TryGetValue(m.Groups[2].Value,out var text))throw new BuildFailedException("Missing web loader text: "+m.Groups[2].Value);return m.Groups[1].Value=="HTML"?WebUtility.HtmlEncode(text):LocalizationCatalogAuthoring.Quote(text).Replace("<","\\u003c").Replace(">","\\u003e").Replace("&","\\u0026");});
  }
  public void OnPostprocessBuild(BuildReport report)
  {
   if(report.summary.platform!=BuildTarget.WebGL)return;
   string path=Path.Combine(report.summary.outputPath,"index.html");
   string rendered=Render(File.ReadAllText(path),LocalizationCatalogAuthoring.Read());
   if(rendered.Contains("@@RHK_"))throw new BuildFailedException("Unresolved localized loader token.");
   File.WriteAllText(path,rendered,new System.Text.UTF8Encoding(false));
  }
 }
}
