using System;
using System.Collections.Generic;
using System.Linq;
using RHK.Core;
using RHK.Kitchen.Contracts;
namespace RHK.Application
{
 public static class TutorialKitchen
 {
  public const int Width=8,Height=6;public const string Id="T";
  public static bool Is(KitchenLayout room)=>room.Width==Width&&room.Height==Height;
  public static IReadOnlyList<StationPlacement> Slots(string id,StationKind kind)
  {
   switch(kind)
   {
    case StationKind.Fridge:return new[]{new StationPlacement(id,"kitchen",kind,new Cell(0,4)),new StationPlacement(id,"kitchen",kind,new Cell(0,4),3)};
    case StationKind.Prep:return new[]{new StationPlacement(id,"kitchen",kind,new Cell(0,1)),new StationPlacement(id,"kitchen",kind,new Cell(0,2))};
    case StationKind.Stove:return new[]{new StationPlacement(id,"kitchen",kind,new Cell(3,4))};
    case StationKind.Assembly:return new[]{new StationPlacement(id,"kitchen",kind,new Cell(5,1)),new StationPlacement(id,"kitchen",kind,new Cell(5,0),2)};
    default:return Array.Empty<StationPlacement>();
   }
  }
  public static bool Allows(KitchenLayout room,StationPlacement s)=>!Is(room)||s.IsFixed||Slots(s.Id,s.Kind).Any(x=>x.Anchor.Equals(s.Anchor)&&x.Rotation==s.Rotation);
  public static KitchenLayout Create(IEnumerable<StationPlacement> deployed=null)
  {
   var cells=Enumerable.Range(0,Height).SelectMany(y=>Enumerable.Range(0,Width).Select(x=>new Cell(x,y)));
   return new KitchenLayout(Width,Height,new[]{new ZoneDefinition("kitchen",cells,new Cell(2,0))},new[]{new StationPlacement("serving-hatch","kitchen",StationKind.Hatch,new Cell(4,Height))}.Concat((deployed??Array.Empty<StationPlacement>()).Where(s=>!s.IsFixed)));
  }
 }
}
