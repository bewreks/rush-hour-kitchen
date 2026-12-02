using System.Linq;
using RHK.Core;
using RHK.Kitchen.Contracts;

namespace RHK.Kitchen
{
    public static class PlacementRules
    {
        public static PlacementResult Validate(KitchenLayout layout, StationPlacement candidate)
        {
            var previous = layout.Stations.FirstOrDefault(s => s.Id == candidate.Id);
            if (previous != null && previous.IsFixed && (previous.Anchor != candidate.Anchor || previous.Rotation != candidate.Rotation || previous.Kind != candidate.Kind || previous.ZoneId != candidate.ZoneId))
                return new PlacementResult(PlacementFailure.FixedStation, candidate.Id);
            var zone = layout.Zones.FirstOrDefault(z => z.Id == candidate.ZoneId);
            if (zone == null) return new PlacementResult(PlacementFailure.WrongZone, candidate.Id);
            if (candidate.IsFixed)
            {
                if (candidate.Anchor.X < layout.Width && candidate.Anchor.X + candidate.Width > 0 && candidate.Anchor.Y < layout.Height && candidate.Anchor.Y + candidate.Height > 0)
                    return new PlacementResult(PlacementFailure.OutsideFloor, candidate.Id);
                foreach (var other in layout.Stations.Where(s => s.Id != candidate.Id && s.IsFixed))
                    if (candidate.Anchor.X < other.Anchor.X + other.Width && candidate.Anchor.X + candidate.Width > other.Anchor.X && candidate.Anchor.Y < other.Anchor.Y + other.Height && candidate.Anchor.Y + candidate.Height > other.Anchor.Y)
                        return new PlacementResult(PlacementFailure.BodyOverlap, other.Id);
            }
            for (int y = candidate.Anchor.Y; y < candidate.Anchor.Y + candidate.Height; y++)
                for (int x = candidate.Anchor.X; x < candidate.Anchor.X + candidate.Width; x++)
                {
                    var cell = new Cell(x, y);
                    if (candidate.IsFixed && !layout.Inside(cell)) continue;
                    if (!layout.Inside(cell)) return new PlacementResult(PlacementFailure.OutsideFloor, candidate.Id);
                    if (!zone.Contains(cell)) return new PlacementResult(PlacementFailure.WrongZone, candidate.Id);
                    if (layout.Blocked.Contains(cell)) return new PlacementResult(PlacementFailure.BodyOverlap, candidate.Id);
                    foreach (var other in layout.Stations.Where(s => s.Id != candidate.Id))
                    {
                        if (other.Contains(cell)) return new PlacementResult(PlacementFailure.BodyOverlap, other.Id);
                        if (other.Access == cell) return new PlacementResult(PlacementFailure.AccessBlocked, other.Id);
                    }
                }
            var access = candidate.Access;
            if (!layout.Inside(access) || !zone.Contains(access) || layout.Blocked.Contains(access) || layout.Stations.Any(s => s.Id != candidate.Id && s.Contains(access)))
                return new PlacementResult(PlacementFailure.AccessBlocked, candidate.Id);
            return new PlacementResult(PlacementFailure.None);
        }
    }
}
