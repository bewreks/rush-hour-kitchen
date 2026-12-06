using UnityEngine;
using UnityEngine.UIElements;

namespace RHK.UI.Controls
{
    /// <summary>Shared source ticket composition. Values and commands belong to the presenter.</summary>
    public static class OrderTicket
    {
        public static VisualElement Create(long id,Sprite dish)
        {
            var ticket=new VisualElement{name="order-"+id};ticket.AddToClassList("order-row");ticket.AddToClassList("source-order-ticket");
            var pin=new HtmlPin(14);pin.AddToClassList("ticket-pin");ticket.Add(pin);
            var head=new VisualElement();head.AddToClassList("order-head");ticket.Add(head);
            var art=new Image{name="order-art-"+id,sprite=dish,scaleMode=ScaleMode.ScaleToFit,pickingMode=PickingMode.Ignore};art.AddToClassList("order-food");head.Add(art);
            var copy=new VisualElement();copy.AddToClassList("order-copy");head.Add(copy);
            var title=new Label{name="order-title"};title.AddToClassList("order-title");copy.Add(title);
            var stage=new Label{name="order-stage"};stage.AddToClassList("order-stage");copy.Add(stage);
            var clock=new VisualElement();clock.AddToClassList("order-clock");head.Add(clock);
            var time=new Label{name="order-time"};time.AddToClassList("order-time");clock.Add(time);
            var slack=new Label{name="order-slack"};slack.AddToClassList("order-slack");slack.style.display=DisplayStyle.None;clock.Add(slack);
            var patience=new ProgressBar{name="patience-"+id,lowValue=0,highValue=100};patience.AddToClassList("patience-bar");ticket.Add(patience);
            var footer=new VisualElement();footer.AddToClassList("order-footer");ticket.Add(footer);
            var note=new Label{name="order-note"};note.AddToClassList("order-note");footer.Add(note);
            var priority=new Button{name="priority-"+id};priority.AddToClassList("priority-button");footer.Add(priority);
            return ticket;
        }
        public static void SetCompact(VisualElement ticket,bool compact)
        {
            var button=ticket.Q<Button>();var owner=ticket.Q(className:compact?"order-head":"order-footer");
            if(button.parent!=owner)owner.Add(button);
        }
    }
}
