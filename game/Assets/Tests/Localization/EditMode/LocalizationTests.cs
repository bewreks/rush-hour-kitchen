using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using RHK.Localization;
using RHK.Localization.Editor;
namespace RHK.Tests.Localization
{
 public sealed class LocalizationTests
 {
  [Test] public void OnlyRussianShipsAndUnknownLocalesUseRussianFallback()
  {
   CollectionAssert.AreEqual(new[]{"ru"},RHK.Localization.Unity.LocalizationRuntime.AvailableLocales());
   var ru=RHK.Localization.Unity.LocalizationRuntime.Create();var future=RHK.Localization.Unity.LocalizationRuntime.Create("en");
   foreach(var row in DefaultText.Entries)Assert.That(ru.Text(row.Key),Is.EqualTo(row.Value));Assert.That(future.Text(DefaultText.Entries.Keys.First()),Is.EqualTo(ru.Text(DefaultText.Entries.Keys.First())));
   Assert.Throws<ArgumentException>(()=>RHK.Localization.Unity.LocalizationRuntime.Create("../en"));
  }
  [Test] public void RussianSourceAndCompiledCatalogAreIdenticalAndValid()
  {var d=LocalizationCatalogAuthoring.Read();LocalizationCatalogAuthoring.Validate(d);Assert.That(d.strings.Length,Is.GreaterThan(400));CollectionAssert.AreEquivalent(d.strings.Select(x=>x.key),DefaultText.Entries.Keys);foreach(var e in d.strings)Assert.That(DefaultText.Text(e.key),Is.EqualTo(e.value),e.key);Assert.That(File.ReadAllText(LocalizationCatalogAuthoring.GeneratedPath),Is.EqualTo(LocalizationCatalogAuthoring.GeneratedSource(d)));}
  [Test] public void ReferencedTextCannotBeDeletedFromTheAuthoringCatalog()
  {var d=LocalizationCatalogAuthoring.Read();d.strings=d.strings.Where(x=>x.value!="Новая игра").ToArray();Assert.Throws<InvalidOperationException>(()=>LocalizationCatalogAuthoring.Validate(d));}
  [Test] public void WebLoaderEscapesHtmlAndScriptContextsSeparately()
  {
   var d=new CatalogDocument{strings=new[]{new TextRow{key="text.000000000000",value="\"</script>&\n"}}};
   var html=LocalizedWebLoader.Render("@@RHK_HTML:text.000000000000@@",d);Assert.That(html,Does.Not.Contain("</script>"));Assert.That(html,Does.Contain("&lt;"));
   var js=LocalizedWebLoader.Render("@@RHK_JS:text.000000000000@@",d);Assert.That(js,Does.Not.Contain("</script>"));Assert.That(js,Does.Contain("\\u003c").And.Contain("\\n"));
   var actual=LocalizedWebLoader.Render(File.ReadAllText("Assets/WebGLTemplates/G4/index.html"),LocalizationCatalogAuthoring.Read());Assert.That(actual,Does.Not.Contain("@@RHK_"));Assert.That(actual,Does.Contain("Загрузка кухни"));
  }
  [Test] public void MissingTranslationFallsBackAndUnknownKeysFailExplicitly()
  {var c=new LocalizationCatalog("en",new Dictionary<string,string>{{"a","А"},{"b","Б"}},new Dictionary<string,string>{{"a","A"}});Assert.That(c.Text("a"),Is.EqualTo("A"));Assert.That(c.Text("b"),Is.EqualTo("Б"));Assert.Throws<KeyNotFoundException>(()=>c.Text("missing"));}
  [Test] public void FormatCanReorderArgumentsWithoutChangingIdentity()
  {var c=new LocalizationCatalog("en",new Dictionary<string,string>{{"x","Первый {0}, второй {1:0.0}"}},new Dictionary<string,string>{{"x","{1:0.0} then {0}"}});Assert.That(c.Text("x","name",2f),Does.EndWith(" then name"));Assert.That(c.Known("User nickname"),Is.EqualTo("User nickname"));}
  [TestCase("Hello {0}")][TestCase("Hello {0} {1} {2}")][TestCase("Hello {0")]
  public void InvalidOrChangedFormatArgumentsAreRejected(string translation)
  {Assert.Catch(()=>new LocalizationCatalog("en",new Dictionary<string,string>{{"x","{0} {1}"}},new Dictionary<string,string>{{"x",translation}}));}
  [Test] public void KnownContentNamesTranslateExactlyWhileUnknownUserDataDoesNot()
  {var c=new LocalizationCatalog("en",new Dictionary<string,string>{{"name","Плита"}},new Dictionary<string,string>{{"name","Stove"}});Assert.That(c.Known("Плита"),Is.EqualTo("Stove"));Assert.That(c.Known("Плита пользователя"),Is.EqualTo("Плита пользователя"));}
  [Test] public void LocaleContextsCannotChangeEachOther()
  {var b=new Dictionary<string,string>{{"x","Русский"}};var ru=new LocalizationCatalog("ru",b);var en=new LocalizationCatalog("en",b,new Dictionary<string,string>{{"x","English"}});Assert.That(ru.Text("x"),Is.EqualTo("Русский"));Assert.That(en.Text("x"),Is.EqualTo("English"));b["x"]="mutated";Assert.That(ru.Text("x"),Is.EqualTo("Русский"));}
  [TestCase("en","new-year","en-event")][TestCase("fr","new-year","ru-event")][TestCase("en","halloween","en-default")][TestCase("fr","halloween","ru-default")]
  public void ImageFallbackRespectsLocaleAndEventProfile(string locale,string profile,string expected)
  {var images=new[]{new LocalizedImage("ru","default","logo","ru-default"),new LocalizedImage("en","default","logo","en-default"),new LocalizedImage("ru","new-year","logo","ru-event"),new LocalizedImage("en","new-year","logo","en-event")};var c=new LocalizationCatalog(locale,new Dictionary<string,string>(),images:images);Assert.That(c.Image("logo",profile),Is.EqualTo(expected));Assert.That(c.Image("absent",profile),Is.Null);}
  [Test] public void DuplicateImageMappingsAreRejected()
  {var a=new LocalizedImage("ru","default","logo","path");Assert.Throws<ArgumentException>(()=>new LocalizationCatalog("ru",new Dictionary<string,string>(),images:new[]{a,a}));}
  [Test] public void EveryRuntimeAndTemplateKeyExistsInTheCatalog()
  {
   var keys=DefaultText.Entries.Keys.ToHashSet();
   foreach(var file in Directory.GetFiles("Assets/RushHourKitchen","*.cs",SearchOption.AllDirectories).Where(x=>!x.Contains("Localization")))
   {var source=File.ReadAllText(file);foreach(Match m in Regex.Matches(source,"text\\.[a-f0-9]{12}"))Assert.That(keys.Contains(m.Value),Is.True,file+" missing "+m.Value);foreach(Match m in Regex.Matches(source,"DefaultText\\.K_([a-f0-9]{12})"))Assert.That(keys.Contains("text."+m.Groups[1].Value),Is.True,file);}
   foreach(var file in Directory.GetFiles("Assets/RushHourKitchen/UI/Resources","*.uxml"))foreach(Match m in Regex.Matches(File.ReadAllText(file),"loc:(text\\.[a-f0-9]{12})"))Assert.That(keys.Contains(m.Groups[1].Value),Is.True,file);
  }
 }
}
