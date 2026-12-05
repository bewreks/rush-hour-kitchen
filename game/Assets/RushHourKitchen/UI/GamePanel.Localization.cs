using UnityEngine.UIElements;
namespace RHK.UI
{
 public sealed partial class GamePanel
 {
  private VisualElement CloneUi(string resource,string name)=>UiTemplates.Clone(resource,name,localization);
 }
}
