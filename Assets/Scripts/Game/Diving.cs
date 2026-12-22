// Outfielders lay out for fly balls at the edge of their reach, catching some and just missing others.
using UnityEngine;

namespace Baseball
{
    public partial class Avatar
    {
        /// <summary>Arms stretched overhead and legs trailing; 0 is standing and 1 is fully laid out.</summary>
        public void Reach(float k)
        {
            throwingArm.localRotation = Quaternion.AngleAxis(170f * k, Vector3.right);
            offArm.localRotation = Quaternion.AngleAxis(170f * k, Vector3.right);
            frontLeg.localRotation = Quaternion.AngleAxis(-18f * k, Vector3.right);
            backLeg.localRotation = Quaternion.AngleAxis(-4f * k, Vector3.right);
        }
    }

    public partial class Field
    {
        const int FirstOutfielder = 5;
        const float LeapTime = 0.4f, GetUpTime = 1.1f;

        int diver = -1;
        Vector3 leapFrom, leapTo;
        float diveLands;   // when the diver hits the grass, which is when the ball comes down

        /// <summary>How far a fielder can get to a fly ball; matches the rules' own measure.</summary>
        static float Reachable(float hang) { return 2f + Mathf.Max(0f, hang - 0.6f) * 5.5f; }

        /// <summary>
        /// Plans a dive if this ball is a close one for an outfielder. A catch is close when it is near the
        /// limit of their reach; a hit is close when it drops just beyond it.
        /// </summary>
        bool PlanDive(int chaser, Vector3 land, float hang, bool caught, float apex)
        {
            if (chaser < FirstOutfielder || apex < 1.5f) return false;
            var from = posts[chaser];
            var line = Flat(land) - from;
            float distance = line.magnitude, reach = Reachable(hang);
            bool close = caught ? distance > reach * 0.55f && distance > 4f : distance < reach + 7f;
            if (!close) return false;

            var direction = line.normalized;
            diver = chaser;
            diveLands = hang;
            // Outstretched, the glove is about two metres ahead of the feet. A miss comes up a little short.
            leapTo = Flat(land) - direction * Mathf.Min(distance, caught ? 1.9f : 2.9f);
            leapFrom = leapTo - direction * Mathf.Min(2.2f, Vector3.Distance(from, leapTo));
            return true;
        }

        void AnimateDive(float seconds)
        {
            if (diver < 0 || seconds < diveLands - LeapTime) return;
            var fielder = fielders[diver];
            float leap = Mathf.Clamp01((seconds - (diveLands - LeapTime)) / LeapTime);
            float rise = Mathf.Clamp01((seconds - (diveLands + GetUpTime - 0.45f)) / 0.45f);
            float flat = Mathf.SmoothStep(0f, 1f, leap) * (1f - Mathf.SmoothStep(0f, 1f, rise));

            var position = Vector3.Lerp(leapFrom, leapTo, leap);
            position.y = Mathf.Sin(leap * Mathf.PI) * 0.6f + flat * 0.18f;
            var heading = leapTo - posts[diver];
            fielder.transform.localPosition = position;
            fielder.transform.localRotation = Quaternion.LookRotation(-Flat(heading)) * Quaternion.Euler(-84f * flat, 0f, 0f);
            fielder.Reach(flat);
        }

        /// <summary>Moves in on a dive or a leap so it can be seen, then pulls back to the whole field.</summary>
        void FollowDive(float seconds)
        {
            if (diver < 0 && leaper < 0) return;
            float moment = diver >= 0 ? diveLands : leapPeak;
            var focus = diver >= 0 ? leapTo + Vector3.up : wallSpot + Vector3.up * 2.2f;
            bool watching = seconds > moment - 1f && seconds < moment + 0.9f;
            float blend = Time.deltaTime * 6f;
            if (watching) ball.localScale = Vector3.one * 0.25f;   // true to scale enough for a close-up
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, watching ? (diver >= 0 ? 9f : 8f) : 55f, blend);
            if (watching)
                cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation,
                    Quaternion.LookRotation(focus - cam.transform.position), blend * 2f);
        }
    }
}
