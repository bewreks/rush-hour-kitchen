using UnityEngine;
using UnityEngine.UIElements;

namespace RHK.UI.Controls
{
    /// <summary>Actual sale/raw-cost readmodel values with the shared source coin artwork.</summary>
    public sealed class RecipeEconomics:VisualElement
    {
        private readonly RHK.Localization.ILocalization localization;
        private readonly Label price,cost;
        public RecipeEconomics(string id,Sprite coin,RHK.Localization.ILocalization localization=null)
        {
            this.localization=localization??RHK.Localization.LocalizationCatalog.Russian();
            name="recipe-economics-"+id;AddToClassList("recipe-economics");pickingMode=PickingMode.Ignore;
            price=Row("recipe-price-"+id,"recipe-price",coin,18);
            cost=Row("recipe-cost-"+id,"recipe-cost",coin,12);
        }
        private Label Row(string id,string role,Sprite coin,float size)
        {
            var row=new VisualElement{pickingMode=PickingMode.Ignore};row.AddToClassList("recipe-money-row");Add(row);
            var label=new Label{name=id,pickingMode=PickingMode.Ignore};label.AddToClassList(role);row.Add(label);
            var image=new Image{sprite=coin,scaleMode=ScaleMode.ScaleToFit,pickingMode=PickingMode.Ignore,tintColor=new Color32(196,141,43,255)};
            image.style.width=size;image.style.height=size;image.style.flexShrink=0;
            if(role=="recipe-price"){image.style.marginRight=5;row.Insert(0,image);}else{image.style.marginLeft=4;row.Add(image);}return label;
        }
        public void SetAmounts(int salePrice,int rawCost){price.text=salePrice.ToString();cost.text=localization.Text("text.e77433d1adbd", rawCost);}
    }
}
