using RHK.Core;
using RHK.Kitchen.Contracts;
using UnityEngine;

namespace RHK.Presentation
{
    public static class KitchenCoordinateMapper
    {
        public static Vector3 CellCenter(Cell cell)=>new Vector3(2.5f-(cell.X+.5f)*.5f,0,2-(cell.Y+.5f)*.5f);
        public static Cell WorldToCell(Vector3 world)=>new Cell(Mathf.FloorToInt((2.5f-world.x)/.5f),Mathf.FloorToInt((2-world.z)/.5f));
        public static Vector3 StationPosition(StationPlacement station)=>station.IsFixed
            ? HatchSocket+new Vector3((6-station.Anchor.X)*.5f,0,(8-station.Anchor.Y)*.5f)
            :new Vector3(2.5f-(station.Anchor.X+station.Width*.5f)*.5f,0,2-(station.Anchor.Y+station.Height*.5f)*.5f);
        public static Quaternion StationRotation(int rotation)=>Quaternion.Euler(0,-90*rotation,0);
        public static Vector3 HatchSocket=>new Vector3(-1.5f,0,-2.075f);
    }
}
