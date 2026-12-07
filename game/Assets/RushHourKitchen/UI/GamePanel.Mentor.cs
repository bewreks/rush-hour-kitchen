using System;
using UnityEngine;
using UnityEngine.UIElements;
namespace RHK.UI
{
 public sealed partial class GamePanel
 {
  VisualElement CreateMentorCard(string name,out VisualElement speech)
  {
   var card=new VisualElement{name=name};card.AddToClassList("decision-coach");card.style.flexDirection=FlexDirection.Row;card.style.alignItems=Align.Center;card.style.paddingLeft=card.style.paddingRight=card.style.paddingTop=card.style.paddingBottom=0;card.style.borderLeftWidth=card.style.borderRightWidth=card.style.borderTopWidth=card.style.borderBottomWidth=0;card.style.backgroundColor=Color.clear;
   var frame=new VisualElement{name=name+"-portrait-frame"};frame.style.width=112;frame.style.height=132;frame.style.flexShrink=0;frame.style.marginRight=10;frame.style.overflow=Overflow.Hidden;frame.style.backgroundColor=new Color(.91f,.83f,.67f);frame.style.borderLeftWidth=frame.style.borderRightWidth=frame.style.borderTopWidth=frame.style.borderBottomWidth=2;frame.style.borderLeftColor=frame.style.borderRightColor=frame.style.borderTopColor=frame.style.borderBottomColor=new Color(.64f,.46f,.25f);frame.style.borderTopLeftRadius=frame.style.borderTopRightRadius=frame.style.borderBottomLeftRadius=frame.style.borderBottomRightRadius=16;
   var portrait=new Image{name="tutorial-chef",sprite=artwork.GetSprite("tutorial.chef"),scaleMode=ScaleMode.ScaleAndCrop,pickingMode=PickingMode.Ignore};portrait.style.width=Length.Percent(100);portrait.style.height=Length.Percent(100);frame.Add(portrait);card.Add(frame);
   speech=new Controls.MentorBubble{name="mentor-speech"};card.Add(speech);var speaker=new Label("Шеф");speaker.style.fontSize=12;speaker.style.color=new Color(.39f,.28f,.14f);speaker.style.marginBottom=4;speech.Add(speaker);
   foreach(var sheet in new[]{"GameScreen","GameFidelity","ReferenceScreens"})card.styleSheets.Add(Resources.Load<StyleSheet>(sheet));return card;
  }
  Button CreateMentorSkip(VisualElement parent,string name,Action action,Bindings owner)
  {
   var skip=new Button{name=name,text="Пропустить обучение"};skip.AddToClassList("input-blocker");skip.style.position=Position.Absolute;skip.style.bottom=12;skip.style.left=12;skip.style.height=30;skip.style.paddingLeft=10;skip.style.paddingRight=10;skip.style.fontSize=12;skip.style.color=(Color)new Color32(255,244,218,255);skip.style.backgroundColor=new Color(.20f,.15f,.10f,.85f);skip.style.borderLeftWidth=skip.style.borderRightWidth=skip.style.borderTopWidth=skip.style.borderBottomWidth=0;skip.style.borderTopLeftRadius=skip.style.borderTopRightRadius=skip.style.borderBottomLeftRadius=skip.style.borderBottomRightRadius=6;parent.Add(skip);owner.Click(skip,action);ApplyReferenceTypography(skip);return skip;
  }
 }
}
