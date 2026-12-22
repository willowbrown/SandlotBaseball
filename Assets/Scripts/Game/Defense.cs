// Fielding: who runs after a batted ball, where it is picked up and where it is thrown.
using System.Collections.Generic;
using UnityEngine;

namespace Baseball
{
    public partial class Field
    {
        struct Dash { public int Who; public Vector3 From, To; public float Start, End; public bool Later; }
        struct Flight { public Vector3 From, To; public float Start, End, Apex; }

        readonly List<Dash> dashes = new List<Dash>();
        readonly List<Flight> flights = new List<Flight>();
        readonly Vector3[] posts = new Vector3[8];   // where each fielder normally stands
        float playLength;

        static Vector3 Flat(Vector3 v) { return new Vector3(v.x, 0, v.z); }

        void ResetDefense()
        {
            dashes.Clear();
            flights.Clear();
            diver = -1;
            leaper = -1;
            for (int i = 0; i < fielders.Length; i++)
            {
                fielders[i].transform.localPosition = posts[i];
                fielders[i].transform.localRotation = Quaternion.identity;
                fielders[i].Run(0f);
            }
        }

        int Nearest(Vector3 point, int skip, int first = 0)
        {
            int best = -1;
            float bestDistance = float.MaxValue;
            for (int i = first; i < fielders.Length; i++)
            {
                float d = Vector3.Distance(posts[i], point);
                if (i != skip && d < bestDistance) { best = i; bestDistance = d; }
            }
            return best;
        }

        void Send(int who, Vector3 to, float start, float end)
        {
            var from = posts[who];
            to.y = from.y;
            dashes.Add(new Dash { Who = who, From = from, To = to, Start = start, End = Mathf.Max(end, start + 0.1f) });
        }

        /// <summary>Adds a throw that leaves at the given time and returns when it arrives.</summary>
        float Throw(Vector3 from, Vector3 to, float start, float latest)
        {
            float distance = Vector3.Distance(from, to);
            // A throw for an out is hurried so that it beats the runner.
            float time = Mathf.Min(distance / 32f, Mathf.Max(0.2f, latest - start));
            flights.Add(new Flight { From = from, To = to, Start = start, End = start + time, Apex = distance * 0.025f });
            return start + time;
        }

        /// <summary>Throws to a base, sending someone to cover it. Home belongs to the catcher.</summary>
        float ThrowToBase(Vector3 from, int index, int chaser, float start, float latest)
        {
            var bag = BasePoint(index);
            var glove = bag + Vector3.up * 1.3f;
            if (index % 4 == 0) return Throw(from, catcher.transform.localPosition + Vector3.up, start, latest);
            int cover = Nearest(bag, chaser, 1);
            float end = Throw(from, glove, start, latest);
            Send(cover, bag + new Vector3(-0.4f, 0, -0.4f), 0.2f, end - 0.05f);
            return end;
        }

        /// <summary>
        /// The runner to throw at: the one furthest along who is still on the way,
        /// or the batter if everyone has already arrived.
        /// </summary>
        Move TargetRunner(Play play, float release)
        {
            var target = play.Moves.Find(m => m.From == 0);
            int furthest = 0;
            foreach (var move in play.Moves)
                if (move.To > move.From && move.To > furthest && ArrivalTime(move) > release)
                {
                    target = move;
                    furthest = move.To;
                }
            return target;
        }

        public void StartDefense(Play play)
        {
            dashes.Clear();
            flights.Clear();
            diver = -1;
            leaper = -1;
            var land = new Vector3(play.LandX, 0.15f, play.LandZ);
            var direction = Flat(land).normalized;
            float hang = Mathf.Clamp(play.HangTime, 0.7f, 3.5f);
            var contact = new Vector3(0f, 0.9f, 0f);
            bool fielded = play.Kind == PlayKind.GroundOut || play.Kind == PlayKind.DoublePlay;
            bool caught = play.Kind == PlayKind.FlyOut;

            if (play.WallLeap)
            {
                PlanWallLeap(play, land, hang);
                MeasurePlay();
                return;
            }

            var target = land;
            int chaser;
            float ballTime = hang;
            if (fielded && !play.Bunt)
            {
                // The infielder closest to the ball's path cuts it off.
                chaser = 0;
                float gap = float.MaxValue;
                for (int i = 0; i < 5; i++)
                {
                    float along = Mathf.Clamp(Vector3.Dot(Flat(posts[i]), direction), 8f, Flat(land).magnitude);
                    float miss = Vector3.Distance(Flat(posts[i]), direction * along);
                    if (miss < gap) { gap = miss; chaser = i; target = direction * along + Vector3.up * 0.3f; }
                }
                ballTime = Mathf.Clamp(hang * Flat(target).magnitude / Flat(land).magnitude, 0.5f, 1.5f);
            }
            else chaser = Nearest(Flat(land), -1);

            bool dives = !fielded && play.Kind != PlayKind.HomeRun && play.Kind != PlayKind.Foul
                         && PlanDive(chaser, land, hang, caught, play.ApexHeight);

            flights.Add(new Flight
            {
                From = contact, To = caught ? land + Vector3.up * (dives ? 0.4f : 1.4f) : target,
                Start = 0f, End = ballTime, Apex = play.ApexHeight
            });

            float run = Vector3.Distance(posts[chaser], Flat(target)) / 9.5f;
            float pickup = ballTime;
            if (play.Kind == PlayKind.HomeRun)
            {
                // Back to the wall and watch it go.
                float spray = Mathf.Atan2(play.LandX, play.LandZ) * Mathf.Rad2Deg;
                Send(chaser, direction * (Match.FenceDistance(spray) - 1.5f), 0.2f, hang);
            }
            else if (play.Kind == PlayKind.Foul)
                Send(chaser, Vector3.Lerp(posts[chaser], Flat(land), Mathf.Clamp01((hang - 0.2f) / Mathf.Max(0.1f, run))), 0.2f, hang);
            else
            {
                if (!caught && !fielded) pickup = Mathf.Min(Mathf.Max(ballTime, 0.2f + run), ballTime + 2.5f);
                if (dives)
                {
                    Send(chaser, leapFrom, 0.15f, diveLands - LeapTime);
                    if (!caught)
                    {
                        // Back on their feet, they go and fetch the ball that got past.
                        pickup = ballTime + GetUpTime + 0.4f;
                        dashes.Add(new Dash { Who = chaser, From = leapTo, To = Flat(target), Start = ballTime + GetUpTime, End = pickup, Later = true });
                    }
                }
                else Send(chaser, Flat(target), 0.15f, pickup);

                var hand = Flat(dives && caught ? leapTo : target) + Vector3.up * 1.4f;
                float release = pickup + (dives && caught ? GetUpTime : 0.25f);
                // A diving catch keeps the ball in the glove while the fielder gets up.
                if (dives && caught)
                    flights.Add(new Flight { From = land + Vector3.up * 0.4f, To = hand, Start = ballTime + GetUpTime - 0.45f, End = release });
                if (fielded)
                {
                    float batter = ArrivalTime(play.Moves.Find(m => m.From == 0)) - 0.12f;
                    if (play.Kind == PlayKind.DoublePlay)
                    {
                        float second = ThrowToBase(hand, 2, chaser, release, release + (batter - release) / 2f);
                        ThrowToBase(BasePoint(2) + Vector3.up * 1.4f, 1, chaser, second + 0.15f, batter);
                    }
                    else ThrowToBase(hand, 1, chaser, release, batter);
                }
                else
                {
                    // A catch or pickup goes to the base a runner is heading for.
                    var runner = TargetRunner(play, release);
                    int bag = runner.To;
                    // A safe runner must get there first, so the fielder holds the ball if the throw would beat them.
                    if (!runner.Out)
                    {
                        var goal = bag % 4 == 0 ? catcher.transform.localPosition : BasePoint(bag);
                        release = Mathf.Max(release, ArrivalTime(runner) + 0.1f - Vector3.Distance(hand, goal) / 32f);
                    }
                    ThrowToBase(hand, bag, chaser, release, float.MaxValue);
                }
            }

            MeasurePlay();
        }

        void MeasurePlay()
        {
            playLength = leaper >= 0 ? leapPeak + LeapHalf : 0f;
            foreach (var f in flights) playLength = Mathf.Max(playLength, f.End);
            foreach (var d in dashes) playLength = Mathf.Max(playLength, d.End);
        }

        void AnimateDash(Dash dash, float seconds, Vector3 ball)
        {
            var fielder = fielders[dash.Who];
            float u = Mathf.Clamp01((seconds - dash.Start) / (dash.End - dash.Start));
            var position = Vector3.Lerp(dash.From, dash.To, u);
            bool moving = u > 0f && u < 1f && Vector3.Distance(dash.From, dash.To) > 0.5f;
            fielder.transform.localPosition = position;
            // Run facing the way they are going; otherwise watch the ball.
            var facing = moving ? dash.From - dash.To : Flat(position - ball);
            if (facing.sqrMagnitude > 0.5f) fielder.transform.localRotation = Quaternion.LookRotation(Flat(facing));
            fielder.Run(moving ? Vector3.Distance(dash.From, position) : 0f);
        }

        /// <summary>Moves fielders and ball to where they are this long after contact. Returns true when done.</summary>
        public bool AnimateDefense(float seconds)
        {
            if (flights.Count == 0) return true;

            var current = flights[0];
            foreach (var f in flights)
                if (seconds >= f.Start) current = f;
            float k = Mathf.Clamp01((seconds - current.Start) / Mathf.Max(0.01f, current.End - current.Start));
            var p = Vector3.Lerp(current.From, current.To, k);
            p.y += 4f * current.Apex * k * (1f - k);
            PlaceBall(p);

            foreach (var dash in dashes)
                if (!dash.Later) AnimateDash(dash, seconds, p);
            AnimateDive(seconds);
            AnimateLeap(seconds);
            foreach (var dash in dashes)
                if (dash.Later && seconds >= dash.Start) AnimateDash(dash, seconds, p);
            FollowDive(seconds);
            return seconds >= playLength;
        }

        /// <summary>True if the ball reached a glove between these two times.</summary>
        public bool BallArrived(float from, float to)
        {
            foreach (var f in flights)
                if (f.End > from && f.End <= to) return true;
            return false;
        }

        public float PlayLength { get { return playLength; } }
    }
}
