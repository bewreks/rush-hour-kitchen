using System.Linq;
using RHK.Application.Contracts;
using UnityEngine.UIElements;

namespace RHK.UI
{
    public sealed partial class GamePanel
    {
        private string MenuDemandText(GameSnapshot state)=>string.Join(" · ",state.DraftMenu.Select(id=>{var recipe=state.Recipes.FirstOrDefault(r=>r.Id==id);return (recipe?.Name??id)+": "+(recipe?.ForecastCount??0);}));
        private void BuildLayoutDemand(GameSnapshot state)
        {
            var parent=worldArea.parent;int index=parent.IndexOf(worldArea);var column=new VisualElement{name="kitchen-main-column"};column.AddToClassList("kitchen-main-column");parent.Insert(index,column);column.Add(worldArea);
            var summary=new VisualElement{name="layout-demand-summary"};summary.AddToClassList("layout-demand-summary");column.Add(summary);
            var paper=new Controls.HtmlPaperSurface(summary);bindings.Own(paper.Dispose);
            var heading=new VisualElement();heading.AddToClassList("layout-demand-heading");summary.Add(heading);Text(heading,localization.Text("text.238906c1e0a7"),"eyebrow");var total=Text(heading,"","layout-demand-total");total.name="layout-demand-total";
            foreach(var id in state.DraftMenu)
            {
                var chip=new VisualElement{name="layout-demand-"+id};chip.AddToClassList("layout-demand-chip");summary.Add(chip);var image=Art("dish."+id,"layout-demand-art-"+id,30,30);image.AddToClassList("layout-demand-art");chip.Add(image);
                var copy=new VisualElement();copy.AddToClassList("layout-demand-copy");chip.Add(copy);var name=Text(copy,"","layout-demand-name");name.name="layout-demand-name-"+id;var count=Text(copy,"","layout-demand-count");count.name="layout-demand-count-"+id;
            }
            RefreshLayoutDemand(state);
        }
        private void RefreshLayoutDemand(GameSnapshot state)
        {
            var total=screen.Q<Label>("layout-demand-total");if(total==null)return;
            total.text=localization.Text("text.997ab0d1c656", (state.Campaign?.DemandCount??state.Shift.PotentialDemand), (state.Campaign?.Goal??state.Shift.Goal));
            foreach(var id in state.DraftMenu)
            {
                var recipe=state.Recipes.FirstOrDefault(r=>r.Id==id);var name=screen.Q<Label>("layout-demand-name-"+id);var count=screen.Q<Label>("layout-demand-count-"+id);
                if(name!=null)name.text=recipe?.Name??id;if(count!=null)count.text=localization.Text("text.b3fbdbaa0a76", (recipe?.ForecastCount??0));
            }
        }
    }
}
