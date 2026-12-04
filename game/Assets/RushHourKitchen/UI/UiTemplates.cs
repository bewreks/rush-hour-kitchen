using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace RHK.UI
{
    internal static class UiTemplates
    {
        public static VisualElement Clone(string resource, string elementName)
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
            element.RemoveFromHierarchy(); return element;
        }
    }
}
