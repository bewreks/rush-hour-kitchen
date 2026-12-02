using System;
using System.Collections.Generic;
using System.Linq;
using RHK.Core;

namespace RHK.Kitchen.Contracts
{
    public enum StationKind { Fridge, Prep, Stove, Assembly, Hatch }
    public enum PlacementFailure { None, FixedStation, OutsideFloor, WrongZone, BodyOverlap, AccessBlocked }
    public readonly struct PlacementResult
    {
        public bool Allowed => Failure == PlacementFailure.None;
        public PlacementFailure Failure { get; }
        public string StationId { get; }
        public PlacementResult(PlacementFailure failure, string stationId = null) { Failure = failure; StationId = stationId; }
    }
    public sealed class StationPlacement
    {
        public string Id { get; }
        public string ZoneId { get; }
        public StationKind Kind { get; }
        public Cell Anchor { get; }
        public int Rotation { get; }
        public int Width => Rotation % 2 == 0 ? BaseWidth : BaseHeight;
        public int Height => Rotation % 2 == 0 ? BaseHeight : BaseWidth;
        private int BaseWidth => Kind == StationKind.Hatch ? 4 : Kind == StationKind.Assembly ? 3 : 2;
        private int BaseHeight => Kind == StationKind.Hatch ? 1 : 2;
        public bool IsFixed => Kind == StationKind.Hatch;
        public Cell Access
        {
            get
            {
                int dx = Kind == StationKind.Fridge || Kind == StationKind.Prep ? 1 : 0;
                int dy = dx == 0 ? -1 : 0;
                for (int i = 0; i < Rotation; i++) { int previous = dx; dx = -dy; dy = previous; }
                return dx == 1 ? new Cell(Anchor.X + Width, Anchor.Y + (Height - 1) / 2) : dx == -1 ? new Cell(Anchor.X - 1, Anchor.Y + (Height - 1) / 2)
                    : dy == 1 ? new Cell(Anchor.X + (Width - 1) / 2, Anchor.Y + Height) : new Cell(Anchor.X + (Width - 1) / 2, Anchor.Y - 1);
            }
        }
        public StationPlacement(string id, string zoneId, StationKind kind, Cell anchor, int rotation = 0)
        {
            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(zoneId)) throw new ArgumentException("Stable ids required.");
            if (!Enum.IsDefined(typeof(StationKind), kind) || rotation < 0 || rotation > 3) throw new ArgumentOutOfRangeException(nameof(rotation));
            Id = id; ZoneId = zoneId; Kind = kind; Anchor = anchor; Rotation = rotation;
        }
        public bool Contains(Cell cell) => cell.X >= Anchor.X && cell.X < Anchor.X + Width && cell.Y >= Anchor.Y && cell.Y < Anchor.Y + Height;
        public StationPlacement WithAnchor(Cell anchor) => new StationPlacement(Id, ZoneId, Kind, anchor, Rotation);
        public StationPlacement Rotate(int delta) => new StationPlacement(Id, ZoneId, Kind, Anchor, ((Rotation + delta) % 4 + 4) % 4);
    }
    public sealed class ZoneDefinition
    {
        public string Id { get; }
        public IReadOnlyList<Cell> Cells { get; }
        public Cell Entry { get; }
        private readonly HashSet<Cell> cells;
        public ZoneDefinition(string id, IEnumerable<Cell> cells, Cell entry)
        {
            if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException(nameof(id));
            this.cells = new HashSet<Cell>(cells ?? throw new ArgumentNullException(nameof(cells)));
            if (this.cells.Count == 0 || !this.cells.Contains(entry)) throw new ArgumentException("Zone entry must lie in its cells.");
            Id = id; Cells = Array.AsReadOnly(this.cells.OrderBy(c => c).ToArray()); Entry = entry;
        }
        public bool Contains(Cell cell) => cells.Contains(cell);
    }
    public sealed class KitchenLayout
    {
        public int Width { get; }
        public int Height { get; }
        public IReadOnlyList<ZoneDefinition> Zones { get; }
        public IReadOnlyList<StationPlacement> Stations { get; }
        public IReadOnlyList<Cell> Blocked { get; }
        public KitchenLayout(int width, int height, IEnumerable<ZoneDefinition> zones, IEnumerable<StationPlacement> stations, IEnumerable<Cell> blocked = null)
        {
            if (width <= 0 || height <= 0) throw new ArgumentOutOfRangeException(nameof(width));
            Width = width; Height = height;
            Zones = Array.AsReadOnly((zones ?? throw new ArgumentNullException(nameof(zones))).OrderBy(z => z.Id, StringComparer.Ordinal).ToArray());
            Stations = Array.AsReadOnly((stations ?? throw new ArgumentNullException(nameof(stations))).OrderBy(s => s.Id, StringComparer.Ordinal).ToArray());
            Blocked = Array.AsReadOnly((blocked ?? Array.Empty<Cell>()).Distinct().OrderBy(c => c).ToArray());
            if (Zones.Select(z => z.Id).Distinct().Count() != Zones.Count || Stations.Select(s => s.Id).Distinct().Count() != Stations.Count) throw new ArgumentException("Duplicate ids.");
            var membership = new HashSet<Cell>();
            foreach (var zone in Zones) foreach (var cell in zone.Cells)
                if (!Inside(cell) || !membership.Add(cell)) throw new ArgumentException("Zone overlap/out-of-bounds.");
            if (Blocked.Any(c => !Inside(c))) throw new ArgumentException("Blocked cell outside floor.");
        }
        public bool Inside(Cell cell) => cell.X >= 0 && cell.Y >= 0 && cell.X < Width && cell.Y < Height;
        public KitchenLayout Replace(StationPlacement station) => new KitchenLayout(Width, Height, Zones, Stations.Where(s => s.Id != station.Id).Concat(new[] { station }), Blocked);
    }
    public readonly struct StockItem
    {
        public string ZoneId { get; }
        public string IngredientId { get; }
        public int Quantity { get; }
        public StockItem(string zoneId, string ingredientId, int quantity)
        { if (string.IsNullOrWhiteSpace(zoneId) || string.IsNullOrWhiteSpace(ingredientId) || quantity < 0) throw new ArgumentException("Invalid stock item."); ZoneId = zoneId; IngredientId = ingredientId; Quantity = quantity; }
    }
    public readonly struct StockBalance
    {
        public string ZoneId { get; }
        public string IngredientId { get; }
        public int Available { get; }
        public int Reserved { get; }
        public int Consumed { get; }
        public StockBalance(string zoneId,string ingredientId,int available,int reserved,int consumed)
        { ZoneId=zoneId; IngredientId=ingredientId; Available=available; Reserved=reserved; Consumed=consumed; }
    }
}
