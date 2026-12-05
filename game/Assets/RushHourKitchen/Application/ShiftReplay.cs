using System;
using System.Collections.Generic;
using RHK.Application.Contracts;

namespace RHK.Application
{
    public static class ShiftReplay
    {
        public static ShiftSimulation Run(ShiftSetup setup,IEnumerable<RecordedShiftCommand> trace,int untilTick,RHK.Staff.Contracts.IChefWorkPolicy workPolicy=null)
        {
            var simulation=new ShiftSimulation(setup,workPolicy);
            try
            {
                foreach(var record in trace)
                {
                    if(record.Tick<simulation.Snapshot.Tick||record.Tick>untilTick)throw new ArgumentException("Replay commands must be ordered within the target interval.");
                    while(simulation.Snapshot.Tick<record.Tick)if(!simulation.Step())throw new InvalidOperationException("Replay cannot reach a future simulation tick while stopped.");
                    var result=simulation.Execute(record.Command);
                    if(result.Failure!=record.Result.Failure)throw new InvalidOperationException("Replay command result diverged.");
                }
                while(simulation.Snapshot.Tick<untilTick&&simulation.Step()) { }
                return simulation;
            }
            catch { simulation.Dispose();throw; }
        }
    }
}
