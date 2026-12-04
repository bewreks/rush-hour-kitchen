using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace RHK.UI.Controls
{
    /// <summary>Source range accent on the ordinary keyboard/pointer accessible Slider.</summary>
    public sealed class HtmlSliderTrack:IDisposable
    {
        private readonly Slider slider;
        private readonly VisualElement fill=new VisualElement {name="html-slider-fill",pickingMode=PickingMode.Ignore};
        private bool disposed;
        public HtmlSliderTrack(Slider slider)
        {
            this.slider=slider??throw new ArgumentNullException(nameof(slider));
            var track=slider.Q(className:"unity-base-slider__tracker")??throw new InvalidOperationException("Slider tracker missing.");
            fill.AddToClassList("html-slider-fill");track.Add(fill);
            slider.RegisterValueChangedCallback(Change);Update();
        }
        private void Change(ChangeEvent<float> _) { Update(); }
        private void Update() { fill.style.width=Length.Percent(Mathf.InverseLerp(slider.lowValue,slider.highValue,slider.value)*100); }
        public void Dispose(){if(disposed)return;disposed=true;slider.UnregisterValueChangedCallback(Change);fill.RemoveFromHierarchy();}
    }
}
