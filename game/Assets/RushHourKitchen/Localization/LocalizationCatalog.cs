using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace RHK.Localization
{
    public interface ILocalization
    {
        string Locale {get;}
        string Text(string key,params object[] arguments);
        string Known(string sourceValue);
        string Image(string slot,string profile="default");
    }
    public sealed class LocalizedImage
    {
        public string Locale {get;} public string Profile {get;} public string Slot {get;} public string ResourcePath {get;}
        public LocalizedImage(string locale,string profile,string slot,string resourcePath)
        {if(string.IsNullOrWhiteSpace(locale)||string.IsNullOrWhiteSpace(profile)||string.IsNullOrWhiteSpace(slot)||string.IsNullOrWhiteSpace(resourcePath))throw new ArgumentException("Invalid localized image.");Locale=locale;Profile=profile;Slot=slot;ResourcePath=resourcePath;}
    }
    // Immutable locale context. No global mutable language, container lookup or Unity dependency.
    public sealed class LocalizationCatalog:ILocalization
    {
        private readonly Dictionary<string,string> baseline,values,known;
        private readonly LocalizedImage[] images;
        public string Locale {get;}
        public LocalizationCatalog(string locale,IDictionary<string,string> baseline,IDictionary<string,string> values=null,IEnumerable<LocalizedImage> images=null)
        {
            if(string.IsNullOrWhiteSpace(locale))throw new ArgumentException("Locale required.");
            Locale=locale;this.baseline=Copy(baseline);this.values=Copy(values??new Dictionary<string,string>());this.images=(images??Array.Empty<LocalizedImage>()).ToArray();
            known=new Dictionary<string,string>(StringComparer.Ordinal);foreach(var p in this.baseline)if(!known.ContainsKey(p.Value))known.Add(p.Value,p.Key);
            foreach(var p in this.baseline)FormatArguments(p.Value);
            foreach(var p in this.values){if(!this.baseline.ContainsKey(p.Key))throw new ArgumentException("Unknown translation key: "+p.Key);if(!FormatArguments(p.Value).SetEquals(FormatArguments(this.baseline[p.Key])))throw new ArgumentException("Translation changes format arguments: "+p.Key);}
            if(this.images.GroupBy(x=>Tuple.Create(x.Locale,x.Profile,x.Slot)).Any(g=>g.Count()>1))throw new ArgumentException("Duplicate localized image mapping.");
        }
        private static Dictionary<string,string> Copy(IDictionary<string,string> source)
        {if(source==null)throw new ArgumentNullException(nameof(source));var result=new Dictionary<string,string>(StringComparer.Ordinal);foreach(var p in source){if(string.IsNullOrWhiteSpace(p.Key)||p.Value==null)throw new ArgumentException("Invalid text entry.");result.Add(p.Key,p.Value);}return result;}
        public static HashSet<int> FormatArguments(string value)
        {
            if(value==null)throw new ArgumentNullException(nameof(value));
            // Let the framework reject malformed composite formats; dummy arguments accept every numeric format.
            var dummy=Enumerable.Repeat<object>(new FormatProbe(),64).ToArray();string.Format(CultureInfo.InvariantCulture,value,dummy);
            var result=new HashSet<int>();
            for(int i=0;i<value.Length;i++)
            {
                if(value[i]!='{')continue;if(i+1<value.Length&&value[i+1]=='{'){i++;continue;}
                int start=++i;while(i<value.Length&&char.IsDigit(value[i]))i++;int index;
                if(!int.TryParse(value.Substring(start,i-start),out index))throw new FormatException("Invalid format index.");result.Add(index);
                while(i<value.Length&&value[i]!='}')i++;
            }
            return result;
        }
        private sealed class FormatProbe:IFormattable
        {public string ToString(string format,IFormatProvider provider)=>"value";public override string ToString()=>"value";}
        public string Text(string key,params object[] arguments)
        {
            if(!values.TryGetValue(key,out var text)&&!baseline.TryGetValue(key,out text))throw new KeyNotFoundException("Missing localization key: "+key);
            if(arguments==null||arguments.Length==0)return text;
            var args=arguments.Select(a=>a is string s?(object)Known(s):a).ToArray();
            return string.Format(CultureInfo.CurrentCulture,text,args);
        }
        // Exact default-text identity for content metadata/user-facing model names. Unknown user data is preserved.
        public string Known(string value)=>value!=null&&known.TryGetValue(value,out var key)?Text(key):value;
        public string Image(string slot,string profile="default")
        {
            if(string.IsNullOrWhiteSpace(slot)||string.IsNullOrWhiteSpace(profile))throw new ArgumentException("Slot/profile required.");
            foreach(var pair in new[]{Tuple.Create(Locale,profile),Tuple.Create("ru",profile),Tuple.Create(Locale,"default"),Tuple.Create("ru","default")})
            {var found=images.FirstOrDefault(x=>x.Locale==pair.Item1&&x.Profile==pair.Item2&&x.Slot==slot);if(found!=null)return found.ResourcePath;}
            return null;
        }
        public static LocalizationCatalog Russian()=>new LocalizationCatalog("ru",DefaultText.Entries,images:DefaultText.Images);
    }
}
