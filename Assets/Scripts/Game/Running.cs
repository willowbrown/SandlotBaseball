// Base running: the batter and runners travel the base paths after a ball is put in play or a walk.
using System.Collections.Generic;
using UnityEngine;

namespace Baseball
{
    public partial class Field
    {
        static readonly Vector3 StandOff = new Vector3(0.6f, 0, -0.6f);
        List<Move> moves;

        /// <summary>Home is 0 (and 4), then first, second and third.</summary>
        static Vector3 BasePoint(int index)
        {
            return index % 4 == 0 ? Vector3.zero : BasePositions()[index - 1];
        }

        /// <summary>Seconds after contact at which a runner reaches the end of the trip.</summary>
        float ArrivalTime(Move move)
        {
            float distance = (move.To - move.From) * Vector3.Distance(BasePoint(0), BasePoint(1));
            return Delay(move) + distance / RunSpeed(move.Runner);
        }

        float tagUp;   // when a runner on third may leave after a caught fly, or 0

        float Delay(Move move)
        {
            // The batter finishes the swing before leaving the box.
            if (move.From == 0) return 0.35f;
            if (move.From == stealFrom) return -headStart;
            return move.From == 3 && move.To == 4 && tagUp > 0f ? tagUp : 0.1f;
        }

        static float RunSpeed(Player runner) { return 9f + runner.Speed * 0.45f; }

        /// <summary>Puts a runner on the path for every player who was on base or batting.</summary>
        public void StartRunning(List<Move> list, Team team, float tagUpAt = 0f)
        {
            moves = list;
            tagUp = tagUpAt;
            for (int i = 0; i < runners.Length; i++)
            {
                runners[i].gameObject.SetActive(i < moves.Count);
                if (i < moves.Count) runners[i].Dress(moves[i].Runner, team);
            }
            AnimateRunners(0f);
        }

        /// <summary>Poses the runners at a time since the play began. Returns true once all have arrived.</summary>
        public bool AnimateRunners(float seconds)
        {
            bool done = true;
            for (int i = 0; moves != null && i < moves.Count; i++)
            {
                var move = moves[i];
                var runner = runners[i];
                float time = seconds - Delay(move);
                if (move.From == 0) batter.gameObject.SetActive(time < 0f);

                float speed = RunSpeed(move.Runner);
                float total = (move.To - move.From) * Vector3.Distance(BasePoint(0), BasePoint(1));
                float travelled = Mathf.Clamp(time * speed, 0f, total);
                bool arrived = travelled >= total;
                if (!arrived) done = false;

                // Runners who score or are put out leave the field when they get there.
                bool leaves = arrived && total > 0f && (move.Out || move.To >= 4);
                runner.gameObject.SetActive(!leaves && (move.From > 0 || time >= 0f));

                float along = total > 0f ? travelled / total * (move.To - move.From) : 0f;
                int leg = Mathf.Min((int)along, Mathf.Max(0, move.To - move.From - 1));
                var from = BasePoint(move.From + leg);
                var to = BasePoint(move.From + leg + (move.To > move.From ? 1 : 0));
                var position = Vector3.Lerp(from, to, along - leg);
                if (total <= 0f || arrived) position += StandOff;

                runner.transform.localPosition = position;
                bool moving = !arrived && time > 0f;
                runner.transform.localRotation = moving ? Quaternion.LookRotation(from - to) : Quaternion.identity;
                runner.Run(moving ? travelled : 0f);
            }
            return done;
        }
    }
}
