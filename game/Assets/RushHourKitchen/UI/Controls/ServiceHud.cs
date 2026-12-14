using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace RHK.UI.Controls
{
    /// <summary>Source shift header values, kept separate for layout and readable counters.</summary>
    public sealed class ServiceHud:VisualElement
    {
        private readonly Label time,delivered,lost;
        public VisualElement Timer { get; }
        public ServiceHud(Func<string,Sprite> icon,RHK.Localization.ILocalization localization=null)
        {
            name="service-hud";AddToClassList("service-hud");
            Timer=new VisualElement{name="service-timer"};Timer.AddToClassList("service-timer");Timer.AddToClassList("input-blocker");
            time=Value(Timer,"service-time","service-hud-value",icon("icon.clock"));
            var counters=new VisualElement();counters.AddToClassList("service-hud-counters");Add(counters);
            delivered=Value(counters,"service-delivered","service-hud-counter",icon("icon.bell"));
            lost=Value(counters,"service-lost","service-hud-counter",icon("icon.close"));lost.parent.AddToClassList("danger");lost.parent.Q<Image>().tintColor=new Color32(163,72,53,255);
        }
        private static Label Value(VisualElement parent,string id,string style,Sprite sprite)
        {
            var row=new VisualElement{pickingMode=PickingMode.Position};row.AddToClassList(style);parent.Add(row);
            var image=new Image{sprite=sprite,scaleMode=ScaleMode.ScaleToFit,pickingMode=PickingMode.Ignore,tintColor=style=="service-hud-counter"?new Color32(73,51,38,255):new Color32(228,189,112,255)};image.AddToClassList("service-hud-icon");row.Add(image);
            var value=new Label{name=id,pickingMode=PickingMode.Ignore};value.AddToClassList("service-hud-text");row.Add(value);return value;
        }
        public void SetValues(int budget,int seconds,int served,int goal,int failed,int totalServed=0)
        {
            time.text=(seconds/60).ToString("00")+":"+(seconds%60).ToString("00");
            delivered.text=served+"/"+goal;delivered.parent.tooltip="Цель смены: выдачи в срок до закрытия. Всего выдано: "+totalServed+".";lost.text=failed.ToString();lost.parent.tooltip="Потерянные принятые заказы: "+failed+". Отказы стоп-листа сюда не входят.";
        }
    }
}
