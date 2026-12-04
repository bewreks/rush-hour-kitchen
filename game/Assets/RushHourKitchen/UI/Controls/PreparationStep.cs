using UnityEngine.UIElements;

namespace RHK.UI.Controls
{
    /// <summary>A native button with the source step-number badge; all input stays on Button.</summary>
    public static class PreparationStep
    {
        public static Button Create(string id,int number,string label)
        {
            var button=new Button{name=id,tooltip=label};button.AddToClassList("step-tab");
            var badge=new Label(number.ToString()){name=id+"-number",pickingMode=PickingMode.Ignore};
            badge.AddToClassList("step-number");button.Add(badge);
            var title=new Label(label){name=id+"-label",pickingMode=PickingMode.Ignore};
            title.AddToClassList("step-label");button.Add(title);return button;
        }
    }
}
