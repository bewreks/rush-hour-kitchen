using System;
using System.Collections.Generic;
using NUnit.Framework;
using RHK.Content.Contracts;

namespace RHK.Tests.EditMode
{
    public sealed class EventContentCatalogTests
    {
        [Test]
        public void CONTENT_CATALOG_001_OverridesResolveBySemanticSlotAndOnlyMissingEntriesFallBack()
        {
            var catalog = new EventContentCatalog("default", Profiles());
            Assert.That(catalog.Resolve("NewYear", "room"), Is.EqualTo("newyear/room"));
            Assert.That(catalog.Resolve("NewYear", "music"), Is.EqualTo("default/music"));
            Assert.That(catalog.Resolve("Halloween", "room"), Is.EqualTo("default/room"));
            Assert.That(catalog.Resolve("default", "room"), Is.EqualTo("default/room"));
            Assert.Throws<KeyNotFoundException>(() => catalog.Resolve("newyear", "room"), "Unknown profiles must not silently become default.");
            Assert.Throws<KeyNotFoundException>(() => catalog.Resolve("NewYear", "missing required slot"));
        }

        [Test]
        public void CONTENT_CATALOG_002_CatalogOwnsAnImmutableDeepCopyOfCallerMappings()
        {
            var source = Profiles();
            var catalog = new EventContentCatalog("default", source);
            source["default"]["music"] = "mutated/music";
            source["NewYear"].Clear();
            source.Clear();
            Assert.That(catalog.Resolve("NewYear", "room"), Is.EqualTo("newyear/room"));
            Assert.That(catalog.Resolve("Halloween", "music"), Is.EqualTo("default/music"));
        }

        [Test]
        public void CONTENT_CATALOG_003_InvalidBaselineOrEmptyMappingsProduceExplicitErrors()
        {
            Assert.Throws<ArgumentNullException>(() => new EventContentCatalog("default", null));
            Assert.Throws<ArgumentException>(() => new EventContentCatalog(" ", Profiles()));
            Assert.Throws<ArgumentException>(() => new EventContentCatalog("absent", Profiles()));
            var source = Profiles();
            source["NewYear"]["room"] = " ";
            Assert.Throws<ArgumentException>(() => new EventContentCatalog("default", source));
            source = Profiles(); source["NewYear"] = null;
            Assert.Throws<ArgumentException>(() => new EventContentCatalog("default", source));
        }

        private static Dictionary<string, IDictionary<string, string>> Profiles()
        {
            return new Dictionary<string, IDictionary<string, string>>
            {
                ["default"] = new Dictionary<string, string> { ["room"] = "default/room", ["music"] = "default/music" },
                ["NewYear"] = new Dictionary<string, string> { ["room"] = "newyear/room" },
                ["Halloween"] = new Dictionary<string, string>()
            };
        }
    }
}
