using System;
using NUnit.Framework;
using RHK.Audio;
using UnityEditor;
using UnityEngine;

namespace RHK.Tests.G3
{
    public sealed class AdaptiveMusicTests
    {
        [Test]
        public void OrdersIncreaseRhythmAndDriveWithoutAnImmediateJump()
        {
            var mix = new AdaptiveMusicMix();
            mix.SetContext(1, 0); mix.Advance(0); mix.Advance(5.8);
            Assert.That(mix.Gain(0), Is.Zero);
            mix.SetContext(2, 0); mix.Advance(6.014);
            Assert.That(mix.Gain(0), Is.LessThan(.001));
            mix.Advance(11.8);
            Assert.That(mix.Gain(0), Is.EqualTo(.5f).Within(.001));
            Assert.That(mix.Gain(1), Is.Zero);
            mix.SetContext(4, 0); mix.Advance(11.878); mix.Advance(17.65);
            Assert.That(mix.Gain(0), Is.EqualTo(1).Within(.001));
            Assert.That(mix.Gain(1), Is.EqualTo(1).Within(.001));
            mix.SetContext(0, 0); mix.Advance(17.73);
            Assert.That(mix.Gain(1), Is.EqualTo(1).Within(.001));
            mix.Advance(23.5);
            Assert.That(mix.Gain(0), Is.Zero.Within(.001));
            Assert.That(mix.Gain(1), Is.Zero.Within(.001));
        }

        [Test]
        public void ClosingHasDifferentArrangementsForBusyAndClearKitchen()
        {
            var busy = new AdaptiveMusicMix(); busy.SetContext(4, 1); busy.Advance(0); busy.Advance(5.76);
            Assert.That(busy.Gain(2), Is.EqualTo(1)); Assert.That(busy.Gain(3), Is.Zero);
            Assert.That(busy.Gain(1), Is.EqualTo(.75));
            var clear = new AdaptiveMusicMix(); clear.SetContext(0, 1); clear.Advance(0); clear.Advance(5.76);
            Assert.That(clear.Gain(2), Is.Zero); Assert.That(clear.Gain(3), Is.EqualTo(1));
            Assert.That(clear.Gain(0), Is.EqualTo(.35f));
        }

        [Test]
        public void FluctuationsWithinAPhraseDoNotPumpTheMixAndLoopBoundaryPreservesContinuity()
        {
            var mix = new AdaptiveMusicMix(); mix.SetContext(4, 0); mix.Advance(0); mix.Advance(5.76);
            for (int i = 0; i < 10; i++) { mix.SetContext(i % 2, 0); mix.Advance(5.8 + i*.01); }
            Assert.That(mix.Gain(0), Is.EqualTo(1));
            mix.Advance(AdaptiveMusicMix.LoopSeconds-.001);
            float before = mix.Gain(0);
            mix.SetContext(4, 1); mix.Advance(AdaptiveMusicMix.LoopSeconds+.001);
            Assert.That(mix.Gain(0), Is.EqualTo(before).Within(.001));
            mix.Advance(AdaptiveMusicMix.LoopSeconds+5.8);
            Assert.That(mix.Gain(2), Is.EqualTo(1).Within(.001));
            mix.Reset();
            for (int i = 0; i < 4; i++) Assert.That(mix.Gain(i), Is.Zero);
            Assert.Throws<ArgumentOutOfRangeException>(() => mix.SetContext(-1, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => mix.SetContext(1, float.NaN));
        }

        [Test]
        public void ImportedLayersMatchOriginalSampleLengthFrequencyAndChannels()
        {
            var original = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/RushHourKitchen/Audio/Data/02-easy-evening.ogg");
            Assert.That(original, Is.Not.Null);
            foreach (string id in GameAudioCatalog.AdaptiveLayers)
            {
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/RushHourKitchen/Audio/Data/" + id + ".ogg");
                Assert.That(clip, Is.Not.Null, id);
                Assert.That(clip.samples, Is.EqualTo(original.samples), id);
                Assert.That(clip.frequency, Is.EqualTo(original.frequency), id);
                Assert.That(clip.channels, Is.EqualTo(original.channels), id);
            }
        }
    }
}
