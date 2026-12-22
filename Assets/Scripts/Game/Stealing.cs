// Stolen bases: the runner breaks with the pitch and the catcher throws to the next base.
using UnityEngine;

namespace Baseball
{
    public partial class Field
    {
        int stealFrom;      // base the stealing runner left, or 0
        float headStart;    // seconds that runner had been going when the play began

        public void CancelSteal()
        {
            stealFrom = 0;
            headStart = 0f;
        }

        /// <summary>Moves the runner who took off with the pitch.</summary>
        public void RunSteal(int from, Player player, float seconds)
        {
            stealFrom = from;
            headStart = seconds;
            var runner = runners[from - 1];
            var start = BasePoint(from);
            var end = BasePoint(from + 1);
            float total = Vector3.Distance(start, end);
            float travelled = Mathf.Min(total, seconds * RunSpeed(player));
            bool moving = travelled < total;
            runner.transform.localPosition = Vector3.Lerp(start, end, travelled / total) + (moving ? Vector3.zero : StandOff);
            runner.transform.localRotation = moving ? Quaternion.LookRotation(start - end) : Quaternion.identity;
            runner.Run(moving ? travelled : 0f);
        }

        /// <summary>The catcher's throw, timed to beat the runner or just miss, as the rules decided.</summary>
        public void StartStealThrow(Move steal)
        {
            dashes.Clear();
            flights.Clear();
            var hand = catcher.transform.localPosition + new Vector3(0, 1.1f, 0.3f);
            // The ball waits in the catcher's hand until the throw.
            flights.Add(new Flight { From = hand, To = hand, Start = -1f, End = -0.5f });

            float runnerArrives = ArrivalTime(steal);
            float ballArrives = runnerArrives + (steal.Out ? -0.15f : 0.15f);
            float travel = Vector3.Distance(hand, BasePoint(steal.To)) / 32f;
            float release = Mathf.Max(0.2f, ballArrives - travel);
            ThrowToBase(hand, steal.To, -1, release, ballArrives);

            playLength = 0f;
            foreach (var f in flights) playLength = Mathf.Max(playLength, f.End);
            foreach (var d in dashes) playLength = Mathf.Max(playLength, d.End);
        }
    }
}
