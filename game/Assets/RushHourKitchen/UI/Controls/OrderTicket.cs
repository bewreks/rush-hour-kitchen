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
            var head=new VisualElement();head.AddToClassList("order-head");ticket.Add(head);
            var art=new Image{name="order-art-"+id,sprite=dish,scaleMode=ScaleMode.ScaleToFit,pickingMode=PickingMode.Ignore};art.AddToClassList("order-food");head.Add(art);
            var copy=new VisualElement();copy.AddToClassList("order-copy");head.Add(copy);
            var title=new Label{name="order-title"};title.AddToClassList("order-title");copy.Add(title);
            var stage=new Label{name="order-stage"};stage.AddToClassList("order-stage");copy.Add(stage);
            var clock=new VisualElement();clock.AddToClassList("order-clock");head.Add(clock);
            var time=new Label{name="order-time"};time.AddToClassList("order-time");clock.Add(time);
            var slack=new Label{name="order-slack"};slack.AddToClassList("order-slack");slack.style.display=DisplayStyle.None;clock.Add(slack);
            var patience=new ProgressBar{name="patience-"+id,lowValue=0,highValue=100};patience.AddToClassList("patience-bar");ticket.Add(patience);
            var priority=new Button{name="priority-"+id};priority.AddToClassList("priority-button");head.Add(priority);
            var queue=new Label{name="order-queue"};queue.AddToClassList("order-stage");ticket.Add(queue);
            var payment=new Label{name="order-payment"};payment.AddToClassList("order-stage");ticket.Add(payment);
            var late=new VisualElement{name="late-window",pickingMode=PickingMode.Ignore};late.AddToClassList("late-window");late.style.display=DisplayStyle.None;ticket.Add(late);
            var status=new Label{name="late-status",pickingMode=PickingMode.Ignore};status.AddToClassList("late-status");late.Add(status);
            var track=new VisualElement{name="late-track",pickingMode=PickingMode.Ignore};track.AddToClassList("late-track");late.Add(track);
            var fill=new VisualElement{name="late-fill",pickingMode=PickingMode.Ignore};fill.AddToClassList("late-fill");track.Add(fill);
            var midpoint=new VisualElement{name="late-midpoint",pickingMode=PickingMode.Ignore};midpoint.AddToClassList("late-midpoint");track.Add(midpoint);
            var cursor=new VisualElement{name="late-cursor",pickingMode=PickingMode.Ignore};cursor.AddToClassList("late-cursor");track.Add(cursor);
            var marks=new VisualElement();marks.AddToClassList("late-marks");late.Add(marks);
            foreach(var name in new[]{"late-start","late-zero","late-end"}){var mark=new Label{name=name,pickingMode=PickingMode.Ignore};marks.Add(mark);}
            var actions=new VisualElement{name="queue-actions"};actions.style.flexDirection=FlexDirection.Row;ticket.Add(actions);
            foreach(var pair in new[]{("up","↑"),("down","↓"),("return","Вернуть")})
            {var b=new Button{name=pair.Item1+"-"+id,text=pair.Item2};b.style.minHeight=28;b.style.flexGrow=1;actions.Add(b);}
            return ticket;
        }

        // Use elapsed simulation ticks, never the estimated completion time.
        public static void UpdateLateWindow(VisualElement ticket,int elapsedTicks,int windowTicks,int price)
        {
            var late=ticket.Q("late-window");bool visible=elapsedTicks>0&&windowTicks>0;
            late.style.display=visible?DisplayStyle.Flex:DisplayStyle.None;if(!visible)return;
            int elapsed=System.Math.Min(elapsedTicks,windowTicks);float percent=100f*elapsed/windowTicks;
            string Seconds(decimal ticks)=>(ticks/10m).ToString("0.#",System.Globalization.CultureInfo.InvariantCulture).Replace('.',',')+" с";
            decimal half=windowTicks/2m;
            ticket.Q<Label>("late-status").text=elapsed<half?"До нулевой оплаты: "+Seconds(half-elapsed):elapsed==half?"Оплата 0 · дальше начнётся штраф":"Штраф · до предела: "+Seconds(windowTicks-elapsed);
            ticket.Q<Label>("late-start").text="0 с";
            ticket.Q<Label>("late-zero").text=Seconds(half)+" · оплата 0";
            ticket.Q<Label>("late-end").text=Seconds(windowTicks);
            ticket.Q("late-fill").style.width=Length.Percent(percent);ticket.Q("late-cursor").style.left=Length.Percent(percent);
            late.EnableInClassList("late-penalty",elapsed>half);
            late.tooltip="Просрочка: от полной оплаты до нуля в середине шкалы, затем до штрафа "+price+" в конце.";
        }
    }
}
