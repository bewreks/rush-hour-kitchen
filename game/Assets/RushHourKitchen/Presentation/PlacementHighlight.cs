using System;
using System.Collections.Generic;
using RHK.Application.Contracts;
using RHK.Core;

namespace RHK.Presentation
{
    public static class PlacementHighlight
    {
        // A valid anchor contributes the entire station body, never its working approach.
        public static HashSet<Cell> ValidFootprints(int width,int height,Func<Cell,PlacementPreview> preview)
        {
            var cells=new HashSet<Cell>();
            for(int y=0;y<height;y++)for(int x=0;x<width;x++)
            {
                var candidate=preview(new Cell(x,y));if(!candidate.Allowed||candidate.Station==null)continue;
                var station=candidate.Station;
                for(int dy=0;dy<station.Height;dy++)for(int dx=0;dx<station.Width;dx++)
                    cells.Add(new Cell(station.Anchor.X+dx,station.Anchor.Y+dy));
            }
            return cells;
        }
    }
}
