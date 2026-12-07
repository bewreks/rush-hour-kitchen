using System;
using System.Collections.Generic;
using RHK.Application.Contracts;
using RHK.Core;
using RHK.Kitchen.Contracts;

namespace RHK.Presentation
{
    public static class PlacementHighlight
    {
        public static IReadOnlyList<StationPlacement> ValidPlacements(int width,int height,Func<Cell,PlacementPreview> preview)
        {
            var placements=new List<StationPlacement>();
            for(int y=0;y<height;y++)for(int x=0;x<width;x++)
            {
                var candidate=preview(new Cell(x,y));if(candidate.Allowed&&candidate.Station!=null)placements.Add(candidate.Station);
            }
            return placements;
        }
        public static HashSet<Cell> Footprint(StationPlacement station)
        {
            var cells=new HashSet<Cell>();if(station!=null)
                for(int dy=0;dy<station.Height;dy++)for(int dx=0;dx<station.Width;dx++)cells.Add(new Cell(station.Anchor.X+dx,station.Anchor.Y+dy));
            return cells;
        }
        // Coverage remains useful for excluding valid alternatives from the red forbidden area.
        public static HashSet<Cell> ValidFootprints(int width,int height,Func<Cell,PlacementPreview> preview)
        {
            var cells=new HashSet<Cell>();
            foreach(var station in ValidPlacements(width,height,preview))cells.UnionWith(Footprint(station));
            return cells;
        }
    }
}
