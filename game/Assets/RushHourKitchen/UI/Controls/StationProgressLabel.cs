using UnityEngine;
using UnityEngine.UIElements;

namespace RHK.UI.Controls
{
    /// <summary>The source station callout displays a percentage, not a progress track.</summary>
    public sealed class StationProgressLabel:Label
    {
        private float amount;
        public float value
        {
            get=>amount;
            set{amount=Mathf.Clamp(value,0,100);text=Mathf.RoundToInt(amount)+"%";}
        }
        public StationProgressLabel(){name="station-progress";pickingMode=PickingMode.Ignore;value=0;}
    }
}
