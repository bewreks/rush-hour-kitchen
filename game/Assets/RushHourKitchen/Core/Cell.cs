using System;

namespace RHK.Core
{
    public readonly struct Cell : IEquatable<Cell>, IComparable<Cell>
    {
        public int X { get; }
        public int Y { get; }
        public Cell(int x, int y) { X = x; Y = y; }
        public bool Equals(Cell other) => X == other.X && Y == other.Y;
        public override bool Equals(object obj) => obj is Cell other && Equals(other);
        public override int GetHashCode() => unchecked(X * 397 ^ Y);
        public int CompareTo(Cell other) { int y = Y.CompareTo(other.Y); return y != 0 ? y : X.CompareTo(other.X); }
        public static bool operator ==(Cell a, Cell b) => a.Equals(b);
        public static bool operator !=(Cell a, Cell b) => !a.Equals(b);
        public override string ToString() => X + "," + Y;
        public int Manhattan(Cell other) => checked(Math.Abs(X - other.X) + Math.Abs(Y - other.Y));
    }
}
