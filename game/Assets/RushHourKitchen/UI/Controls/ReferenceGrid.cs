using System;
using System.Linq;
using UnityEngine.UIElements;

namespace RHK.UI.Controls
{
    /// <summary>Source grid composition without width-rounding or flex-wrap thresholds.</summary>
    public static class ReferenceGrid
    {
        public static void Arrange(VisualElement grid,int columns,float gap)
        {
            if(grid==null)throw new ArgumentNullException(nameof(grid));
            if(columns<1)throw new ArgumentOutOfRangeException(nameof(columns));
            if(gap<0)throw new ArgumentOutOfRangeException(nameof(gap));
            var cards=grid.Children().ToArray();
            grid.style.flexDirection=FlexDirection.Column;grid.style.flexWrap=Wrap.NoWrap;
            grid.style.flexGrow=0;grid.style.flexBasis=StyleKeyword.Auto;
            grid.style.alignSelf=Align.Stretch;grid.style.width=Length.Percent(100);
            for(int start=0;start<cards.Length;start+=columns)
            {
                var row=new VisualElement{pickingMode=PickingMode.Ignore};row.AddToClassList("reference-grid-row");
                row.style.flexDirection=FlexDirection.Row;row.style.flexWrap=Wrap.NoWrap;row.style.flexShrink=0;
                if(start+columns<cards.Length)row.style.marginBottom=gap;
                grid.Add(row);
                for(int i=start;i<Math.Min(start+columns,cards.Length);i++)
                {
                    var card=cards[i];row.Add(card);card.style.minWidth=0;
                    card.style.width=StyleKeyword.Auto;card.style.maxWidth=StyleKeyword.None;
                    card.style.flexBasis=0;card.style.flexGrow=1;card.style.flexShrink=1;
                    card.style.marginRight=i%columns==columns-1?0:gap;card.style.marginBottom=0;
                }
            }
        }
    }
}
