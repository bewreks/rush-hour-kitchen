using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using RHK.Application;
using RHK.Application.Contracts;
using UnityEngine;

namespace RHK.G3.Editor
{
    public static class G3HeadlessProbe
    {
        [Serializable] private sealed class Result
        {
            public string kind = "actual PlayableSession first shift and retry; not rendered Web/user/audio/performance acceptance";
            public int ticks, potential, delivered, lost, missed, money, revenue, procurement, fixedCosts, fines;
            public bool retryMatches;
            public string firstStateSha256, retryStateSha256;
        }
        public static void Run()
        {
            using (var first = new PlayableSession())
            {
                Supply(first);
                Finish(first, false);
                var state = first.Snapshot.Shift;
                Require(state.Phase == ShiftPhase.Closed && state.Tick == 2400 && state.PotentialDemand == 10, "Full first shift required.");
                Require(state.Money == 220 - state.PurchaseCost + state.Revenue - state.FixedCosts - state.Fines, "Cash ledger mismatch.");
                var result = new Result { ticks = state.Tick, potential = state.PotentialDemand, delivered = state.Delivered, lost = state.Lost,
                    missed = state.Missed, money = state.Money, revenue = state.Revenue, procurement = state.PurchaseCost,
                    fixedCosts = state.FixedCosts, fines = state.Fines, firstStateSha256 = Hash(state) };
                using (var retry = first.CreateRetry())
                {
                    Require(retry.Snapshot.Shift.Money == 220 && !retry.Snapshot.CartPaid, "Retry must restore unpaid preparation checkpoint.");
                    Supply(retry); Finish(retry, true);
                    result.retryStateSha256 = Hash(retry.Snapshot.Shift);
                    result.retryMatches = result.firstStateSha256 == result.retryStateSha256;
                    Require(result.retryMatches, "Identical plan/seed must reproduce the shift through the real application adapter.");
                }
                string path = Path.GetFullPath("../outputs/G3-QA/headless-integration.json");
                Directory.CreateDirectory(Path.GetDirectoryName(path)); File.WriteAllText(path, JsonUtility.ToJson(result, true));
                Debug.Log("G3_HEADLESS_INTEGRATION_PASS " + JsonUtility.ToJson(result));
            }
        }
        private static void Supply(IPlayableSession session)
        {
            if (session.Snapshot.Page == GamePage.MainMenu) Check(session, new GameAction(GameActionKind.Navigate, page: GamePage.Menu));
            Check(session, new GameAction(GameActionKind.Navigate, page: GamePage.Shopping));
            Check(session, new GameAction(GameActionKind.ForecastCart));
            Check(session, new GameAction(GameActionKind.BuyCart));
            Check(session, new GameAction(GameActionKind.Navigate, page: GamePage.Kitchen));
            Check(session, new GameAction(GameActionKind.Start));
            session.AdvanceElapsedMilliseconds(0); // Explicitly discard the pre-Start interval.
        }
        private static void Finish(IPlayableSession session, bool mixed)
        {
            int[] portions = mixed ? new[] { 16, 17, 33, 250, 1, 83, 40, 100 } : new[] { 100 };
            long total = 0; int index = 0;
            while (total < 240000)
            { int amount = (int)Math.Min(portions[index++ % portions.Length], 240000 - total); session.AdvanceElapsedMilliseconds(amount); total += amount; }
            Require(session.Snapshot.Page == GamePage.Results, "Closure must navigate to real results.");
        }
        private static void Check(IPlayableSession session, GameAction action)
        { var result = session.Execute(action); Require(result.Succeeded, action.Kind + ": " + result.Failure); }
        private static string Hash(ShiftSnapshot state)
        {
            string canonical = state.ToCanonicalString(); canonical = canonical.Substring(canonical.IndexOf('|')); // Attempt IDs differ intentionally.
            using (var hash = SHA256.Create()) return string.Concat(hash.ComputeHash(Encoding.UTF8.GetBytes(canonical)).Select(b => b.ToString("x2")));
        }
        private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    }
}
