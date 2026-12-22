// Outfielders go up the wall after home runs that only just clear it.
using UnityEngine;

namespace Baseball
{
    public partial class Field
    {
        const float LeapHalf = 0.45f, LeapHeight = 1.3f;

        int leaper = -1;
        Vector3 wallSpot;   // where the leaping fielder's feet are
        float leapPeak;     // when the ball reaches the wall

        /// <summary>Plans the run, the jump and the ball's path for a ball at the wall.</summary>
        void PlanWallLeap(Play play, Vector3 land, float hang)
        {
            var direction = Flat(land).normalized;
            float spray = Mathf.Atan2(play.LandX, play.LandZ) * Mathf.Rad2Deg;
            float fence = Match.FenceDistance(spray);
            wallSpot = direction * (fence - 0.7f);
            leaper = Nearest(wallSpot, -1, FirstOutfielder);
            leapPeak = Mathf.Max(1f, hang * fence / Flat(land).magnitude);

            // A robbed ball meets the glove; otherwise it sails just over it.
            var atWall = wallSpot + Vector3.up * (play.Robbed ? 3.45f : 4.3f);
            flights.Add(new Flight { From = new Vector3(0f, 0.9f, 0f), To = atWall, Start = 0f, End = leapPeak, Apex = play.ApexHeight });
            Send(leaper, wallSpot, 0.15f, leapPeak - LeapHalf);

            if (!play.Robbed)
            {
                flights.Add(new Flight { From = atWall, To = land + Vector3.up, Start = leapPeak, End = leapPeak + 0.5f });
                return;
            }

            // The catch comes down with the fielder, then goes back to the infield.
            var hand = wallSpot + Vector3.up * 1.4f;
            flights.Add(new Flight { From = atWall, To = hand, Start = leapPeak, End = leapPeak + LeapHalf });
            float release = leapPeak + 1f;
            var runner = TargetRunner(play, release);
            if (!runner.Out)
            {
                var goal = runner.To % 4 == 0 ? catcher.transform.localPosition : BasePoint(runner.To);
                release = Mathf.Max(release, ArrivalTime(runner) + 0.1f - Vector3.Distance(hand, goal) / 32f);
            }
            ThrowToBase(hand, runner.To, leaper, release, float.MaxValue);
        }

        void AnimateLeap(float seconds)
        {
            if (leaper < 0) return;
            float k = (seconds - (leapPeak - LeapHalf)) / (LeapHalf * 2f);
            if (k < 0f || k > 1f) return;
            float up = Mathf.Sin(k * Mathf.PI);
            var fielder = fielders[leaper];
            fielder.transform.localPosition = wallSpot + Vector3.up * LeapHeight * up;
            // Back to the wall, facing the ball.
            fielder.transform.localRotation = Quaternion.LookRotation(Flat(wallSpot));
            fielder.Reach(Mathf.SmoothStep(0f, 1f, up * 1.4f));
        }
    }
}
