using System;
using System.Linq;
using NUnit.Framework;
using RHK.Application;
using RHK.Application.Contracts;
using RHK.Campaign.Contracts;
using RHK.Core;
using RHK.Economy;
using RHK.Kitchen;
using RHK.Kitchen.Contracts;
using RHK.Staff.Contracts;

namespace RHK.Tests.G4
{
    public sealed class TutorialPauseTests
    {
        [TestCase(PauseReason.Manual)] [TestCase(PauseReason.Manual|PauseReason.Focus)]
        public void G4_TUTORIAL_001_TutorialOwnsOnlyItsReasonAndCannotResumeThroughSettingsOrFocus(PauseReason prior)
        {
            var crew=new[]{new ChefAssignment("anya","kitchen",new Cell(2,0)),new ChefAssignment("timur","kitchen",new Cell(3,0))};
            var stock=EconomyRules.Prices.Keys.Select(id=>new StockItem("kitchen",id,20));
            using(var kernel=new ShiftSimulation(new ShiftSetup(1,BaselineKitchen.CreateLayout(),new[]{"salad","burger","soup"},crew,new AttemptCheckpoint(stock:stock),Array.Empty<RHK.Orders.Contracts.DemandRequest>())))
            {
                long sequence=0;
                Func<ShiftCommandKind,PauseReason,bool,CommandResult> send=(kind,reason,active)=>kernel.Execute(new ShiftCommand(1,++sequence,kind,flag:active,pause:reason));
                Assert.That(send(ShiftCommandKind.Start,PauseReason.None,false).Succeeded,Is.True);
                Assert.That(send(ShiftCommandKind.SetPause,prior,true).Succeeded,Is.True);
                Assert.That(send(ShiftCommandKind.SetPause,PauseReason.Tutorial,true).Succeeded,Is.True);
                Assert.That(send(ShiftCommandKind.SetPause,PauseReason.Settings,true).Succeeded,Is.True);
                Assert.That(send(ShiftCommandKind.Resume,PauseReason.None,false).Succeeded,Is.False);
                Assert.That(kernel.Snapshot.PauseReasons,Is.EqualTo(prior|PauseReason.Tutorial|PauseReason.Settings));
                Assert.That(send(ShiftCommandKind.SetPause,PauseReason.Tutorial,false).Succeeded,Is.True);
                Assert.That(kernel.Snapshot.PauseReasons,Is.EqualTo(prior|PauseReason.Settings));kernel.Step();Assert.That(kernel.Snapshot.Tick,Is.Zero);
                Assert.That(send(ShiftCommandKind.Resume,PauseReason.None,false).Succeeded,Is.False);
                Assert.That(send(ShiftCommandKind.SetPause,PauseReason.Settings,false).Succeeded,Is.True);
                Assert.That(kernel.Snapshot.PauseReasons,Is.EqualTo(prior));
                Assert.That(send(ShiftCommandKind.Resume,PauseReason.None,false).Succeeded,Is.True);kernel.Step();Assert.That(kernel.Snapshot.Tick,Is.EqualTo(1));
            }
        }
    }
}
