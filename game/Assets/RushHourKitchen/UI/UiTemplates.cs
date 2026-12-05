using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace RHK.UI
{
    internal static class UiTemplates
    {
        public static VisualElement Clone(string resource, string elementName,RHK.Localization.ILocalization localization=null)
        {
            var template = Resources.Load<VisualTreeAsset>(resource);
            if (template == null) throw new InvalidOperationException("Missing UI Toolkit template: " + resource);
            var container = template.CloneTree();
            var element = container.Q(elementName) ?? throw new InvalidOperationException("Missing template element: " + elementName);
            // Transfer template styles when extracting its shell from the TemplateContainer.
            for (int i = 0; i < container.styleSheets.count; i++) element.styleSheets.Add(container.styleSheets[i]);
            // Screens, windows and loading views share the same source UI library.
            // Each template retains its structural sheet; shared visuals are applied last.
            foreach(var key in new[]{"GameScreen","GameFidelity","ReferenceScreens"})
            {
                var sheet=Resources.Load<StyleSheet>(key);
                if(sheet!=null&&!element.styleSheets.Contains(sheet))element.styleSheets.Add(sheet);
            }
            localization=localization??RHK.Localization.LocalizationCatalog.Russian();
            foreach(var text in element.Query<TextElement>().ToList())if(text.text!=null&&text.text.StartsWith("loc:",StringComparison.Ordinal))text.text=localization.Text(text.text.Substring(4));
            foreach(var node in element.Query<VisualElement>().ToList())if(node.tooltip!=null&&node.tooltip.StartsWith("loc:",StringComparison.Ordinal))node.tooltip=localization.Text(node.tooltip.Substring(4));
            element.RemoveFromHierarchy(); return element;
        }
    }
}
