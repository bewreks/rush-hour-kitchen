using System.Linq;
using RHK.Core;
using RHK.Kitchen.Contracts;

namespace RHK.Kitchen
{
    public static class BaselineKitchen
    {
        public static KitchenLayout CreateLayout()
        {
            // Exact grid-config v6 anchors; entry is a technical fixture on an open floor cell.
            var cells=Enumerable.Range(0,8).SelectMany(y=>Enumerable.Range(0,10).Select(x=>new Cell(x,y)));
            return new KitchenLayout(10,8,new[]{new ZoneDefinition("kitchen",cells,new Cell(2,0))},new[]{
                new StationPlacement("fridge","kitchen",StationKind.Fridge,new Cell(0,6)),
                new StationPlacement("prep-counter","kitchen",StationKind.Prep,new Cell(0,2)),
                new StationPlacement("single-stove","kitchen",StationKind.Stove,new Cell(4,6)),
                new StationPlacement("assembly-counter","kitchen",StationKind.Assembly,new Cell(4,1)),
                new StationPlacement("serving-hatch","kitchen",StationKind.Hatch,new Cell(6,8))});
        }
    }
}
