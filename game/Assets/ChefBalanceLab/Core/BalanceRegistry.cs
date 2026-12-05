using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json.Linq;
using RHK.Application.Contracts;
using RHK.Staff;
using RHK.Staff.Contracts;

namespace RHK.BalanceLab
{
    public sealed class BalanceProfile : IChefWorkPolicy
    {
        private readonly IReadOnlyDictionary<(ChefSkill role, ChefSkill operation, bool hot), int?> rules;
        public string Id { get; }
        public string Name { get; }
        public string Version { get; }
        public string ConfigurationHash { get; }
        internal BalanceProfile(string id, string name, string version, string hash,
            IDictionary<(ChefSkill, ChefSkill, bool), int?> rules)
        {
            Id=id;Name=name;Version=version;ConfigurationHash=hash;
            this.rules=new ReadOnlyDictionary<(ChefSkill,ChefSkill,bool),int?>(new Dictionary<(ChefSkill,ChefSkill,bool),int?>(rules));
        }
        public bool CanWork(ChefDefinition chef, ChefSkill operation, bool recipeUsesStove)
            => operation==ChefSkill.None || Resolve(chef,operation,recipeUsesStove).HasValue;
        public int DurationTenths(ChefDefinition chef, ChefSkill operation, bool recipeUsesStove)
            => Resolve(chef,operation,recipeUsesStove)??throw new InvalidOperationException("Операция недоступна в профиле "+Id+": "+operation);
        private int? Resolve(ChefDefinition chef, ChefSkill operation, bool hot)
        {
            if(chef==null)throw new ArgumentNullException(nameof(chef));
            if(!rules.TryGetValue((chef.Skills,operation,hot),out var duration))
                throw new ArgumentException("Неизвестная роль или операция: "+chef.Skills+" / "+operation);
            return duration;
        }
    }
    public sealed class BalanceRegistry
    {
        public static IReadOnlyList<string> ProfileIds {get;}=System.Array.AsReadOnly(new[]{"baseline","variant-1","variant-2","variant-3"});
        private static readonly ChefSkill[] Roles={ChefSkill.Cold,ChefSkill.Stove,ChefSkill.Universal};
        private static readonly ChefSkill[] Operations={ChefSkill.Prep,ChefSkill.Stove,ChefSkill.Assembly};
        public string Version {get;}
        public string BaselineCommit {get;}
        public string Hash {get;}
        public IReadOnlyList<BalanceProfile> Profiles {get;}
        private BalanceRegistry(string version,string commit,string hash,IEnumerable<BalanceProfile> profiles)
        {Version=version;BaselineCommit=commit;Hash=hash;Profiles=System.Array.AsReadOnly(profiles.ToArray());}
        public BalanceProfile Get(string id)=>Profiles.SingleOrDefault(x=>x.Id==id)
            ??throw new ArgumentException("Неизвестный профиль баланса: "+id);
        public static BalanceRegistry Parse(string json)
        {
            try
            {
                var root=JObject.Parse(json,new JsonLoadSettings{DuplicatePropertyNameHandling=DuplicatePropertyNameHandling.Error});
                Fields(root,"schemaVersion","version","baselineCommit","shared","profiles");
                if(Integer(root,"schemaVersion")!=1)throw new ArgumentException("Неизвестная версия схемы баланса.");
                var version=Text(root,"version");var commit=Text(root,"baselineCommit");
                if(commit.Length!=40||!commit.All(Uri.IsHexDigit))throw new ArgumentException("Неверный контрольный commit.");
                var shared=Object(root,"shared");Fields(shared,"tickMs","pickupTicks","deliveryTicks","bufferPickupTicks");
                var normal=new SimulationRules();
                if(Integer(shared,"tickMs")!=100||Integer(shared,"pickupTicks")!=normal.PickupTicks||Integer(shared,"deliveryTicks")!=normal.DeliveryTicks||Integer(shared,"bufferPickupTicks")!=normal.BufferPickupTicks)
                    throw new ArgumentException("Общие таймеры отличаются от контрольной игры.");
                string hash;using(var sha=SHA256.Create())hash=BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(json))).Replace("-","").ToLowerInvariant();
                var profiles=new List<BalanceProfile>();
                foreach(var token in Array(root,"profiles"))
                {
                    var p=token as JObject??throw new ArgumentException("Профиль должен быть объектом.");Fields(p,"id","name","version","rules");
                    var id=Text(p,"id");if(!ProfileIds.Contains(id))throw new ArgumentException("Неизвестный профиль: "+id);
                    if(profiles.Any(x=>x.Id==id))throw new ArgumentException("Повтор профиля: "+id);
                    var map=new Dictionary<(ChefSkill,ChefSkill,bool),int?>();
                    foreach(var raw in Array(p,"rules"))
                    {
                        var rule=raw as JObject??throw new ArgumentException("Правило должно быть объектом.");Fields(rule,"role","operations","recipe","allowed","timeTenths");
                        var role=Role(Text(rule,"role"));var heat=Text(rule,"recipe");
                        if(heat!="any"&&heat!="hot"&&heat!="cold")throw new ArgumentException("Неизвестное условие рецепта: "+heat);
                        if(rule["allowed"].Type!=JTokenType.Boolean)throw new ArgumentException("allowed должен быть boolean.");
                        bool allowed=(bool)rule["allowed"];int? multiplier=null;
                        if(allowed){int value=Integer(rule,"timeTenths");if(value<1||value>100)throw new ArgumentException("timeTenths: допустимы целые 1..100 (время ×0,1..×10).");multiplier=value;}
                        else if(rule["timeTenths"].Type!=JTokenType.Null)throw new ArgumentException("Недоступная операция должна иметь null timeTenths.");
                        var ops=Array(rule,"operations");if(ops.Count==0)throw new ArgumentException("Пустой список операций.");
                        foreach(var operationToken in ops)
                        {
                            if(operationToken.Type!=JTokenType.String)throw new ArgumentException("Операция должна быть строкой.");
                            var operation=Operation((string)operationToken);
                            foreach(bool hot in new[]{false,true}.Where(x=>heat=="any"||(heat=="hot")==x))
                                if(!map.TryAdd((role,operation,hot),multiplier))throw new ArgumentException("Дублирующееся/неоднозначное правило: "+id+" "+role+" "+operation+" hot="+hot);
                        }
                    }
                    foreach(var role in Roles)foreach(var op in Operations)foreach(bool heat in new[]{false,true})
                        if(!map.ContainsKey((role,op,heat)))throw new ArgumentException("Не задано правило: "+id+" "+role+" "+op+" hot="+heat);
                    profiles.Add(new BalanceProfile(id,Text(p,"name"),Text(p,"version"),hash,map));
                }
                if(profiles.Count!=4||profiles.Select(x=>x.Name).Distinct().Count()!=4)throw new ArgumentException("Нужны четыре разных профиля и названия.");
                var registry=new BalanceRegistry(version,commit,hash,ProfileIds.Select(id=>profiles.Single(p=>p.Id==id)));
                var baseline=registry.Get("baseline");var production=new DefaultChefWorkPolicy();
                foreach(var chef in StaffRoster.All)foreach(var op in Operations)foreach(bool heat in new[]{false,true})
                {
                    if(baseline.CanWork(chef,op,heat)!=production.CanWork(chef,op,heat)||baseline.CanWork(chef,op,heat)&&baseline.DurationTenths(chef,op,heat)!=production.DurationTenths(chef,op,heat))
                        throw new ArgumentException("JSON baseline не совпадает с текущей игрой: "+chef.Id+" "+op);
                }
                if(baseline.Version!=production.Version)throw new ArgumentException("Версия baseline не совпадает с текущей игрой.");
                return registry;
            }
            catch(Exception e) when(e is Newtonsoft.Json.JsonException||e is InvalidCastException||e is OverflowException)
            {throw new ArgumentException("Некорректный JSON баланса: "+e.Message,e);}
        }
        private static ChefSkill Role(string value)
        {switch(value){case "cold":return ChefSkill.Cold;case "hot":return ChefSkill.Stove;case "universal":return ChefSkill.Universal;default:throw new ArgumentException("Неизвестная роль: "+value);}}
        private static ChefSkill Operation(string value)
        {switch(value){case "prep":return ChefSkill.Prep;case "stove":return ChefSkill.Stove;case "assembly":return ChefSkill.Assembly;default:throw new ArgumentException("Неизвестная операция: "+value);}}
        private static void Fields(JObject value,params string[] names)
        {if(value.Properties().Count()!=names.Length||value.Properties().Any(p=>!names.Contains(p.Name))||names.Any(n=>value[n]==null))throw new ArgumentException("Неверные/отсутствующие поля в "+value.Path+". Ожидаются "+string.Join(", ",names));}
        private static int Integer(JObject obj,string name)
        {if(obj[name]?.Type!=JTokenType.Integer)throw new ArgumentException(name+" должен быть целым числом.");return (int)obj[name];}
        private static string Text(JObject obj,string name)
        {if(obj[name]?.Type!=JTokenType.String||string.IsNullOrWhiteSpace((string)obj[name]))throw new ArgumentException(name+" должен быть непустой строкой.");return (string)obj[name];}
        private static JObject Object(JObject obj,string name)=>obj[name] as JObject??throw new ArgumentException(name+" должен быть объектом.");
        private static JArray Array(JObject obj,string name)=>obj[name] as JArray??throw new ArgumentException(name+" должен быть массивом.");
    }
}
