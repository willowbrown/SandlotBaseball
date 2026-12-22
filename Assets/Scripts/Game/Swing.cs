// The batter's swing. Positions are in the batter's own space:
// -Z is toward the plate, +X is toward the pitcher, and the front leg is on the +X side.
using UnityEngine;

namespace Baseball
{
    public partial class Avatar
    {
        Transform torso, backLeg, headJoint, bat;
        readonly Transform[] upperArms = new Transform[2];
        readonly Transform[] forearms = new Transform[2];
        readonly Transform[] hands = new Transform[2];

        struct Frame
        {
            public float Time, Hips, HeadTurn, HeadDown;
            public Vector3 Hands, Bat;

            public Frame(float time, Vector3 hands, Vector3 bat, float hips, float headTurn, float headDown)
            {
                Time = time; Hands = hands; Bat = bat.normalized;
                Hips = hips; HeadTurn = headTurn; HeadDown = headDown;
            }
        }

        static readonly Frame Stance = new Frame(0f, new Vector3(-0.22f, 1.36f, -0.22f), new Vector3(-0.35f, 0.92f, 0.15f), 0f, -90f, 0f);
        static readonly Frame Loaded = new Frame(0f, new Vector3(-0.33f, 1.37f, -0.16f), new Vector3(-0.5f, 0.83f, 0.25f), 18f, -90f, 4f);

        // Seconds after the swing starts. Contact is at 0.11.
        static readonly Frame[] Swing =
        {
            Loaded,
            // Hips open first while the hands stay back and drop into the slot.
            new Frame(0.06f, new Vector3(-0.2f, 1.15f, -0.3f), new Vector3(-0.95f, 0.25f, 0.15f), -30f, -60f, 14f),
            // Contact: arms out in front, bat level across the plate.
            new Frame(0.11f, new Vector3(0.08f, 1.04f, -0.43f), new Vector3(0.05f, -0.12f, -1f), -60f, -15f, 24f),
            // Extension toward the pitcher.
            new Frame(0.17f, new Vector3(0.34f, 1.18f, -0.34f), new Vector3(0.93f, 0.1f, -0.35f), -75f, -25f, 18f),
            // The wrists roll and the bat wraps around behind the back.
            new Frame(0.25f, new Vector3(0.34f, 1.42f, -0.14f), new Vector3(0.65f, 0.4f, 0.65f), -85f, -50f, 6f),
            new Frame(0.42f, new Vector3(0.18f, 1.47f, 0.06f), new Vector3(-0.65f, 0.15f, 0.74f), -90f, -75f, 0f)
        };

        void BuildBat()
        {
            var wood = new Color(0.72f, 0.5f, 0.27f);
            var dark = new Color(0.12f, 0.1f, 0.09f);
            bat = new GameObject("Bat").transform;
            bat.SetParent(transform, false);
            // The bat points along its local +Y, with the lower hand at the origin.
            Part(PrimitiveType.Sphere, bat, new Vector3(0, -0.07f, 0), new Vector3(0.065f, 0.035f, 0.065f), dark);
            Part(PrimitiveType.Cylinder, bat, new Vector3(0, 0.1f, 0), new Vector3(0.04f, 0.17f, 0.04f), dark);
            Part(PrimitiveType.Cylinder, bat, new Vector3(0, 0.37f, 0), new Vector3(0.055f, 0.11f, 0.055f), wood);
            Part(PrimitiveType.Capsule, bat, new Vector3(0, 0.66f, 0), new Vector3(0.09f, 0.22f, 0.09f), wood);
        }

        /// <summary>
        /// Poses the batter. load runs from 0 (stance) to 1 (weight back, front foot forward) as the pitch is delivered;
        /// seconds is the time since the swing started, or negative if the batter has not swung.
        /// </summary>
        public void Batting(float load, float seconds)
        {
            Frame pose;
            if (seconds < 0f)
                pose = Blend(Stance, Loaded, Mathf.SmoothStep(0f, 1f, load));
            else
            {
                int i = 1;
                while (i < Swing.Length - 1 && seconds > Swing[i].Time) i++;
                var from = Swing[i - 1];
                // A swing without a full load starts from wherever the batter was.
                if (i == 1) from = Blend(Stance, Loaded, Mathf.Max(load, Mathf.Clamp01(seconds / 0.04f)));
                pose = Blend(from, Swing[i], Mathf.InverseLerp(Swing[i - 1].Time, Swing[i].Time, seconds));
                load = 1f;
            }

            Apply(pose, load, 0.09f);
        }

        /// <summary>Squared around with the bat held level; height follows the aim.</summary>
        public void Bunting(float aimY)
        {
            var hands = new Vector3(0.02f, 1.08f + Mathf.Clamp(aimY, -1.3f, 1.3f) * 0.22f, -0.36f);
            // The top hand slides up the barrel to steady it.
            Apply(new Frame(0f, hands, new Vector3(0.3f, 0.06f, -1f), -50f, -35f, 20f), 0f, 0.34f);
        }

        void Apply(Frame pose, float load, float grip)
        {
            var turn = Quaternion.AngleAxis(pose.Hips, Vector3.up);
            torso.localRotation = turn;

            // Stride toward the pitcher; the back knee then turns in behind the hips.
            float lift = Mathf.Sin(Mathf.Clamp01(load) * Mathf.PI) * 18f;
            frontLeg.localRotation = Quaternion.AngleAxis(13f * load, Vector3.forward) * Quaternion.AngleAxis(lift, Vector3.right);
            float drive = Mathf.Clamp01(-pose.Hips / 75f);
            backLeg.localRotation = Quaternion.AngleAxis(16f * drive - 4f, Vector3.forward);

            headJoint.localEulerAngles = new Vector3(0, pose.HeadTurn, 0);
            headJoint.localRotation *= Quaternion.AngleAxis(-pose.HeadDown, Vector3.right);

            bat.localPosition = pose.Hands;
            bat.localRotation = Quaternion.FromToRotation(Vector3.up, pose.Bat);

            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                var shoulder = turn * new Vector3(side * 0.21f, 1.43f, 0);
                // The front hand (index 1) holds the knob end and the back hand sits above it.
                var hand = pose.Hands + pose.Bat * (i == 0 ? grip : 0f);
                var elbow = (shoulder + hand) / 2f + turn * new Vector3(side * 0.09f, -0.13f, 0.02f);
                Stretch(upperArms[i], shoulder, elbow);
                Stretch(forearms[i], elbow, hand);
                hands[i].localPosition = hand;
            }
        }

        static Frame Blend(Frame a, Frame b, float k)
        {
            return new Frame(b.Time, Vector3.Lerp(a.Hands, b.Hands, k), Vector3.Slerp(a.Bat, b.Bat, k),
                             Mathf.Lerp(a.Hips, b.Hips, k), Mathf.Lerp(a.HeadTurn, b.HeadTurn, k),
                             Mathf.Lerp(a.HeadDown, b.HeadDown, k));
        }

        /// <summary>Moves a limb so that it runs between two points.</summary>
        static void Stretch(Transform limb, Vector3 from, Vector3 to)
        {
            var d = to - from;
            float thickness = limb.localScale.x;
            limb.localPosition = (from + to) / 2f;
            limb.localScale = new Vector3(thickness, d.magnitude / 2f + thickness / 4f, thickness);
            limb.localRotation = Quaternion.FromToRotation(Vector3.up, d);
        }
    }
}
