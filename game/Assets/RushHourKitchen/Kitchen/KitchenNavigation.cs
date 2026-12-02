using System;
using System.Collections.Generic;
using System.Linq;
using RHK.Core;
using RHK.Kitchen.Contracts;

namespace RHK.Kitchen
{
    public static class KitchenNavigation
    {
        public static IReadOnlyList<Cell> FindPath(KitchenLayout layout, string zoneId, Cell from, Cell to)
        {
            var zone = layout.Zones.FirstOrDefault(z => z.Id == zoneId);
            var blocked = new HashSet<Cell>(layout.Blocked);
            bool Passable(Cell cell) => layout.Inside(cell) && zone != null && zone.Contains(cell) && !blocked.Contains(cell) && !layout.Stations.Any(s => s.Contains(cell));
            if (!Passable(from) || !Passable(to)) return Array.Empty<Cell>();
            var open = new HashSet<Cell> { from }; var costs = new Dictionary<Cell, int> { [from] = 0 }; var parents = new Dictionary<Cell, Cell>();
            while (open.Count != 0)
            {
                var cell = open.OrderBy(c => costs[c] + c.Manhattan(to)).ThenBy(c => c.Manhattan(to)).ThenBy(c => c).First();
                if (cell == to)
                {
                    var path = new List<Cell> { to }; while (parents.TryGetValue(cell, out var parent)) { path.Add(parent); cell = parent; }
                    path.Reverse(); return path.AsReadOnly();
                }
                open.Remove(cell);
                foreach (var next in new[] { new Cell(cell.X - 1, cell.Y), new Cell(cell.X, cell.Y - 1), new Cell(cell.X + 1, cell.Y), new Cell(cell.X, cell.Y + 1) })
                {
                    int cost = costs[cell] + 1;
                    if (!Passable(next) || costs.TryGetValue(next, out var old) && old <= cost) continue;
                    parents[next] = cell; costs[next] = cost; open.Add(next);
                }
            }
            return Array.Empty<Cell>();
        }
    }
}
