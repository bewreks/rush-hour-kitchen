using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using RHK.Application;
using RHK.Campaign.Contracts;
using RHK.Persistence;
using UnityEngine;

namespace RHK.Tests.G4
{
    public sealed class RootPersistenceTests
    {
        [Serializable] private sealed class Wire { public int FormatVersion; public string Payload; public string Sha256; }
        private readonly JsonCampaignSaveCodec codec = new JsonCampaignSaveCodec();
        [TestCase("preparation")] [TestCase("result")]
        public void DecisionCodecReadsGenuinePreChangeWireAndMarksOldDemandBreakdownUnknown(string name)
        {
            string wire=System.IO.File.ReadAllText("../outputs/SHIFT-DECISIONS-QA/legacy-wire/"+name+".json");
            Assert.That(codec.TryDecode(wire,out var old),Is.True);
            Assert.That(old.ScenarioVersion,Is.EqualTo("campaign-planning-v2"));
            if(old.CurrentResult!=null){Assert.That(old.CurrentResult.HasDemandBreakdown,Is.False);Assert.That(old.CurrentResult.StopListDeclined,Is.Zero);}
            Assert.That(CampaignSaveValidator.TryMigrate(old,out var migrated,out var reason),Is.True,reason);
            Assert.That(migrated.ScenarioVersion,Is.EqualTo(CampaignScenarios.Version));Assert.That(migrated.Checkpoint.Money,Is.EqualTo(old.Checkpoint.Money));
            Assert.That(codec.TryDecode(codec.Encode(migrated),out var roundTrip),Is.True);Assert.That(roundTrip.Checkpoint.Money,Is.EqualTo(old.Checkpoint.Money));
        }
        [Test] public void DecisionCodecPreservesExplicitNewBreakdownAndScenarioVersionInEveryResultCollection()
        {
            var data=Data();data.CurrentResult.HasDemandBreakdown=true;data.CurrentResult.StopListDeclined=2;data.CurrentResult.DemandVersion=CampaignScenarios.Version;
            data.CompletedResults=new[]{data.CurrentResult};data.BestResults=new[]{data.CurrentResult};data.PreviousAttempts=new[]{data.CurrentResult};
            Assert.That(codec.TryDecode(codec.Encode(data),out var decoded),Is.True);
            foreach(var r in new[]{decoded.CurrentResult,decoded.CompletedResults[0],decoded.BestResults[0],decoded.PreviousAttempts[0]})
            {Assert.That(r.HasDemandBreakdown,Is.True);Assert.That(r.StopListDeclined,Is.EqualTo(2));Assert.That(r.DemandVersion,Is.EqualTo(CampaignScenarios.Version));}
        }
        [Test] public void G4_CODEC_001_ActualUnityCodecRoundTripsUnicodeUintMaxAndIndependentArrays()
        {
            var dto = Data(); string wire = codec.Encode(dto);
            dto.Plan.Menu[0] = "mutated after encode";
            Assert.That(codec.TryDecode(wire, out var decoded), Is.True);
            Assert.That(decoded.CampaignId, Is.EqualTo("кампания «Новый год» 🥕"));
            Assert.That(decoded.CurrentResult.Seed, Is.EqualTo(uint.MaxValue));
            Assert.That(decoded.Plan.Menu[0], Is.EqualTo("salad"));
            Assert.That(decoded.CurrentResult.Money, Is.EqualTo(-1), "A failed result may have negative money; codec does not authorize business state.");
            Assert.That(codec.Encode(decoded), Is.EqualTo(wire));
        }
        [Test] public void G4_CODEC_002_NullTransportArraysCannotCauseAnUndecodableMachineAuthoredWire()
        {
            var dto = Data(); dto.CompletedResults = null; dto.Checkpoint.Stock = null; dto.Plan.Cart = null;
            string wire = codec.Encode(dto);
            Assert.That(codec.TryDecode(wire, out var decoded), Is.True);
            Assert.That(codec.Encode(decoded), Is.EqualTo(wire), "Transport canonicalization must be stable; Application separately validates decoded structure.");
        }
        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)] [TestCase(4)]
        public void G4_CODEC_003_CorruptionOrNoncanonicalPayloadNeverSilentlyInheritsDefaults(int fault)
        {
            var data=Data();string wire = codec.Encode(data); var envelope = JsonUtility.FromJson<Wire>(wire);
            string schemaField="\"SchemaVersion\":"+data.SchemaVersion+",";
            if (fault == 0) { envelope.Payload = envelope.Payload.Replace("salad", "broken"); }
            if (fault == 1) { envelope.Payload = envelope.Payload.Replace(schemaField, ""); envelope.Sha256 = Digest(envelope.Payload); }
            if (fault == 2) { envelope.Payload = envelope.Payload.Substring(0, envelope.Payload.Length - 1) + ",\"UnknownField\":42}"; envelope.Sha256 = Digest(envelope.Payload); }
            if (fault == 3) { envelope.FormatVersion = 999; }
            if (fault == 4) { envelope.Payload = envelope.Payload.Insert(1, schemaField); envelope.Sha256 = Digest(envelope.Payload); }
            Assert.That(codec.TryDecode(JsonUtility.ToJson(envelope), out var decoded), Is.False);
            Assert.That(decoded, Is.Null);
        }
        [TestCase(null)] [TestCase("")] [TestCase("{}")] [TestCase("not JSON")] [TestCase("{\"FormatVersion\":1}")]
        public void G4_CODEC_004_MissingMalformedOrUnsupportedEnvelopeIsAnExplicitDecodeFailure(string wire)
        {
            Assert.That(codec.TryDecode(wire, out var decoded), Is.False); Assert.That(decoded, Is.Null);
        }
        [Test] public void G4_CODEC_005_FutureBusinessVersionIsDecodedButNotMistakenForCodecAuthorization()
        {
            var dto = Data(); dto.SchemaVersion = 999; dto.GridVersion = 3;
            Assert.That(codec.TryDecode(codec.Encode(dto), out var decoded), Is.True);
            Assert.That(decoded.SchemaVersion, Is.EqualTo(999)); Assert.That(decoded.GridVersion, Is.EqualTo(3));
        }
        [Test] public async Task G4_STORE_001_RepositoryReturnsBothRawCopiesAndDoesNotInterpretOrRewriteCorruption()
        {
            var storage = new FaultStorage(); storage.Values["primary"] = "broken original bytes"; storage.Values["backup"] = "valid backup selected elsewhere";
            var repository = new CampaignSaveRepository(storage); var read = await repository.ReadAsync(CancellationToken.None);
            Assert.That(read.Succeeded, Is.True); Assert.That(read.Primary, Is.EqualTo("broken original bytes"));
            Assert.That(read.Backup, Is.EqualTo("valid backup selected elsewhere")); Assert.That(storage.Writes, Is.Empty);
        }
        [Test] public async Task G4_STORE_002_OnlyCallerValidatedBackupIsWrittenBeforePrimaryAndNullPreservesExistingBackup()
        {
            var storage = InitialStorage(); var repository = new CampaignSaveRepository(storage);
            Assert.That((await repository.WriteAsync("candidate", "validated old", CancellationToken.None)).Succeeded, Is.True);
            CollectionAssert.AreEqual(new[] { "backup:validated old", "primary:candidate" }, storage.Writes);
            Assert.That((await repository.WriteAsync("next", null, CancellationToken.None)).Succeeded, Is.True);
            Assert.That(storage.Values["backup"], Is.EqualTo("validated old")); Assert.That(storage.Values["primary"], Is.EqualTo("next"));
        }
        [TestCase(1)] [TestCase(2)]
        public async Task G4_STORE_003_InterruptedWriteRetainsAtLeastThePreviousValidPrimaryAndNeverPromotesCorruptBytes(int failAt)
        {
            var storage = InitialStorage(); storage.FailWriteAt = failAt; var repository = new CampaignSaveRepository(storage);
            var result = await repository.WriteAsync("candidate", "validated old", CancellationToken.None);
            Assert.That(result.Succeeded, Is.False); Assert.That(result.Error, Does.Contain("IOException"));
            Assert.That(storage.Values["primary"], Is.EqualTo("old primary"));
            Assert.That(storage.Values["backup"], Is.EqualTo(failAt == 1 ? "older backup" : "validated old"));
        }
        [Test] public async Task G4_STORE_004_PreCancelledReadOrWriteDoesNotTouchStorage()
        {
            var storage = InitialStorage(); var repository = new CampaignSaveRepository(storage); var cts = new CancellationTokenSource(); cts.Cancel();
            try { await repository.ReadAsync(cts.Token); Assert.Fail("Read must be cancelled."); } catch (OperationCanceledException) { }
            try { await repository.WriteAsync("candidate", "validated", cts.Token); Assert.Fail("Write must be cancelled."); } catch (OperationCanceledException) { }
            Assert.That(storage.Reads, Is.Zero); Assert.That(storage.Writes, Is.Empty);
        }
        [Test] public async Task G4_STORE_005_CancellationAfterBackupLeavesOldPrimaryAndReturnsCancellation()
        {
            var storage = InitialStorage(); var cts = new CancellationTokenSource(); storage.AfterWrite = key => { if (key == "backup") cts.Cancel(); };
            var repository = new CampaignSaveRepository(storage);
            try { await repository.WriteAsync("candidate", "validated old", cts.Token); Assert.Fail("Primary was not committed."); } catch (OperationCanceledException) { }
            Assert.That(storage.Values["primary"], Is.EqualTo("old primary")); Assert.That(storage.Values["backup"], Is.EqualTo("validated old"));
            CollectionAssert.AreEqual(new[] { "backup:validated old" }, storage.Writes);
        }
        [Test] public async Task G4_STORE_006_CancellationAfterDurablePrimaryCannotTurnCommittedSaveIntoFailure()
        {
            var storage = InitialStorage(); var cts = new CancellationTokenSource(); storage.AfterWrite = key => { if (key == "primary") cts.Cancel(); };
            var result = await new CampaignSaveRepository(storage).WriteAsync("candidate", "validated old", cts.Token);
            Assert.That(cts.IsCancellationRequested, Is.True); Assert.That(result.Succeeded, Is.True);
            Assert.That(storage.Values["primary"], Is.EqualTo("candidate"));
        }
        [Test] public async Task G4_STORE_007_ReadIoFailureIsReportedWithoutWritesOrInventedNewCampaign()
        {
            var storage = InitialStorage(); storage.FailReadKey = "primary";
            var read = await new CampaignSaveRepository(storage).ReadAsync(CancellationToken.None);
            Assert.That(read.Succeeded, Is.False); Assert.That(read.Error, Does.Contain("IOException"));
            Assert.That(storage.Writes, Is.Empty); Assert.That(storage.Values["primary"], Is.EqualTo("old primary"));
        }
        [Test] public void G4_STORE_008_RealFileStorageReplacesCompleteUtf8PayloadWithoutLeavingTemporaryFiles()
        {
            string directory = Path.Combine(Path.GetTempPath(), "rhk-g4-qa-" + Guid.NewGuid().ToString("N"));
            try
            {
                var storage = new FileCampaignTextStorage(directory); Assert.That(storage.Read("primary"), Is.Null);
                storage.Write("primary", "первый 🥕"); storage.Write("backup", "первый 🥕"); storage.Write("primary", new string('я', 25000));
                Assert.That(storage.Read("primary"), Is.EqualTo(new string('я', 25000))); Assert.That(storage.Read("backup"), Is.EqualTo("первый 🥕"));
                Assert.That(Directory.GetFiles(directory).Select(Path.GetFileName), Is.EquivalentTo(new[] { "primary.json", "backup.json" }));
                Assert.Throws<ArgumentException>(() => storage.Write("../outside", "invalid"));
            }
            finally { if (Directory.Exists(directory)) Directory.Delete(directory, true); }
        }
        [Test] public void G4_CODEC_006_AnInitialCampaignRemainsValidWithTrulyAbsentOptionalObjectsAfterActualUnitySerialization()
        {
            var initial=RHK.Application.CampaignRules.NewCampaign("qa-initial-nullable-roundtrip");
            Assert.That(initial.CurrentResult,Is.Null);Assert.That(initial.NextPlan,Is.Null);
            Assert.That(codec.TryDecode(codec.Encode(initial),out var decoded),Is.True);
            Assert.That(decoded.CurrentResult,Is.Null,"Unity inline serialization must not fabricate a zeroed result.");
            Assert.That(decoded.NextPlan,Is.Null,"Absence of a future draft is different from an invalid empty future plan.");
            Assert.That(RHK.Application.CampaignSaveValidator.TryValidate(decoded,out var reason),Is.True,reason);
        }
        private static FaultStorage InitialStorage()
        { var storage = new FaultStorage(); storage.Values["primary"] = "old primary"; storage.Values["backup"] = "older backup"; return storage; }
        private static CampaignSave Data() => new CampaignSave
        {
            CampaignId = "кампания «Новый год» 🥕", Revision = 42,
            Checkpoint = new CheckpointSave { Stock = new[] { new StockSave { ZoneId = "kitchen", IngredientId = "vegetables", Quantity = 5 } } },
            Plan = new PlanSave { Menu = new[] { "salad", "burger", "soup" } },
            CurrentResult = new ResultSave { Money = -1, Seed = uint.MaxValue }, CompletedResults = Array.Empty<ResultSave>()
        };
        private static string Digest(string payload)
        { using (var sha = SHA256.Create()) return string.Concat(sha.ComputeHash(Encoding.UTF8.GetBytes(payload)).Select(b => b.ToString("x2"))); }
        private sealed class FaultStorage : ICampaignTextStorage
        {
            public readonly Dictionary<string,string> Values = new Dictionary<string,string>(); public readonly List<string> Writes = new List<string>();
            public int FailWriteAt, Reads; public string FailReadKey; public Action<string> AfterWrite;
            public string Read(string key) { Reads++; if (key == FailReadKey) throw new IOException("QA denied read"); return Values.TryGetValue(key, out var value) ? value : null; }
            public void Write(string key, string value)
            {
                if (Writes.Count + 1 == FailWriteAt) throw new IOException("QA interrupted atomic key write");
                Writes.Add(key + ":" + value); Values[key] = value; AfterWrite?.Invoke(key);
            }
        }
    }
}
