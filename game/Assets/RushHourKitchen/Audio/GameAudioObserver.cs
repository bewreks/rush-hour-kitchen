using System;
using System.Collections.Generic;
using System.Linq;
using RHK.Application.Contracts;
using RHK.Core;
using RHK.Kitchen.Contracts;
using RHK.Orders.Contracts;

namespace RHK.Audio
{
    /// <summary>Consumes confirmed events once; never writes to the simulation.</summary>
    public sealed class GameAudioObserver : IDisposable
    {
        private readonly IGameAudio audio;
        private long attempt = -1, sequence;
        private bool disposed;
        private bool focused = true, businessPaused;
        private readonly HashSet<long> urgent = new HashSet<long>();
        private readonly Dictionary<string, Cell> positions = new Dictionary<string, Cell>(StringComparer.Ordinal);
        public GameAudioObserver(IGameAudio audio) { this.audio = audio ?? throw new ArgumentNullException(nameof(audio)); }
        public void Render(ShiftSnapshot snapshot)
        {
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
            if (disposed) return;
            if (snapshot.AttemptId < attempt) return;
            if (attempt != snapshot.AttemptId)
            { attempt = snapshot.AttemptId; sequence = 0; urgent.Clear(); positions.Clear(); }
            businessPaused = snapshot.PauseReasons != PauseReason.None;
            bool paused = !focused || businessPaused;
            audio.SetSuspended(paused);
            audio.SetStage(snapshot.Phase == ShiftPhase.Closed ? GameAudioStage.Results : snapshot.Phase == ShiftPhase.Running ? GameAudioStage.Service : GameAudioStage.Preparation);
            audio.SetServiceMusic(snapshot.Phase == ShiftPhase.Running ? snapshot.Orders.Count(o => o.Status == OrderStatus.Active) : 0,
                snapshot.Phase == ShiftPhase.Running ? Math.Max(0, Math.Min(1, (snapshot.Tick / (float)snapshot.CloseTick - .8f) / .2f)) : 0);
            foreach (var e in snapshot.Events.Where(e => e.Sequence > sequence).OrderBy(e => e.Sequence))
            {
                sequence = e.Sequence;
                switch (e.Kind)
                {
                    case SimulationEventKind.Started: audio.Play("shift-start"); break;
                    case SimulationEventKind.Accepted: audio.Play("order-new"); break;
                    case SimulationEventKind.Delivered: audio.Play("order-served"); break;
                    case SimulationEventKind.Lost: audio.Play("order-lost"); break;
                    case SimulationEventKind.Closed: audio.Play("shift-complete"); break;
                    case SimulationEventKind.Purchase: audio.Play("cash"); break;
                    case SimulationEventKind.OperationStarted:
                        var station = snapshot.Stations.FirstOrDefault(s => s.Id == e.EntityId);
                        if (station == null) break;
                        if (station.Kind == StationKind.Fridge) audio.Play("fridge-open");
                        else if (station.Kind == StationKind.Prep) audio.Play("prep-chop");
                        else if (station.Kind == StationKind.Assembly) audio.Play("plate-set");
                        break;
                    case SimulationEventKind.OperationFinished:
                        var finished = snapshot.Stations.FirstOrDefault(s => s.Id == e.EntityId);
                        if (finished != null && finished.Kind == StationKind.Fridge) audio.Play("fridge-close");
                        else if (finished != null && finished.Kind == StationKind.Assembly) audio.Play("dish-ready");
                        break;
                }
            }
            bool cooking = snapshot.Tasks.Any(t => t.Phase == TaskPhase.Working && snapshot.Stations.Any(s => s.Id == t.StationId && s.Kind == StationKind.Stove));
            audio.Play(cooking && !paused ? "stove-sizzle-loop" : "stove-stop");
            foreach (var order in snapshot.Orders)
                if (order.Status == OrderStatus.Active && order.DeadlineTick - snapshot.Tick < 100 && urgent.Add(order.Id)) audio.Play("order-urgent");
            foreach (var chef in snapshot.Chefs)
            {
                if (positions.TryGetValue(chef.Id, out var previous) && previous != chef.Position) audio.Play("footstep");
                positions[chef.Id] = chef.Position;
            }
        }
        public void SetFocus(bool value)
        {
            if (disposed) return;
            focused = value;
            audio.SetSuspended(!focused || businessPaused);
        }
        public void Dispose() { if (disposed) return; disposed = true; audio.StopShiftEffects(); }
    }
}
