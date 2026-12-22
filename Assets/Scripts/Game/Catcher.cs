// The catcher: an ordinary figure folded into a crouch, wearing a mask, chest protector and mitt.
using UnityEngine;

namespace Baseball
{
    public partial class Avatar
    {
        const float Squat = 0.58f;
        Transform mitt;

        /// <summary>Folds a standing figure into the catcher's crouch and adds the gear.</summary>
        public void BecomeCatcher()
        {
            var gear = new Color(0.07f, 0.07f, 0.09f);
            torso.localPosition = new Vector3(0, -Squat, 0);
            headJoint.localPosition = new Vector3(0, 1.72f - Squat, 0);
            Fold(frontLeg, 1f);
            Fold(backLeg, -1f);

            Part(PrimitiveType.Cube, transform, new Vector3(0, 1.22f - Squat, -0.14f), new Vector3(0.34f, 0.42f, 0.06f), gear);
            // Face mask bars.
            for (int i = -1; i <= 1; i++)
            {
                Part(PrimitiveType.Cube, headJoint, new Vector3(0, i * 0.065f - 0.04f, -0.17f), new Vector3(0.22f, 0.016f, 0.016f), gear);
                Part(PrimitiveType.Cube, headJoint, new Vector3(i * 0.085f, -0.04f, -0.165f), new Vector3(0.016f, 0.17f, 0.016f), gear);
            }

            // The throwing hand is tucked out of harm's way.
            ReachArm(0, new Vector3(-0.2f, 0.45f, 0.05f));
            mitt = new GameObject("Mitt").transform;
            mitt.SetParent(transform, false);
            Part(PrimitiveType.Sphere, mitt, Vector3.zero, new Vector3(0.24f, 0.24f, 0.1f), new Color(0.4f, 0.22f, 0.1f));
            ReachArm(1, new Vector3(0.05f, 0.75f, -0.5f));
        }

        void Fold(Transform leg, float side)
        {
            var hip = new Vector3(side * 0.11f, 0.95f - Squat, 0.05f);
            var knee = new Vector3(side * 0.3f, 0.45f, -0.25f);
            var ankle = new Vector3(side * 0.27f, 0.09f, -0.02f);
            // The limbs hang from the hip joint, so positions are relative to it.
            var joint = leg.localPosition;
            Stretch(leg.GetChild(0), hip - joint, knee - joint);
            Stretch(leg.GetChild(1), knee - joint, ankle - joint);
            leg.GetChild(2).localPosition = new Vector3(side * 0.27f, 0.05f, -0.07f) - joint;
        }

        /// <summary>Arm 0 is the throwing arm and 1 the mitt arm; the target is in the figure's own space.</summary>
        void ReachArm(int arm, Vector3 target)
        {
            float side = arm == 0 ? -1f : 1f;
            var shoulder = new Vector3(side * 0.21f, 1.43f - Squat, 0);
            var elbow = (shoulder + target) / 2f + new Vector3(side * 0.1f, -0.08f, 0);
            // Some arms hang from a shoulder joint, so positions are relative to that.
            var joint = upperArms[arm].parent == transform ? Vector3.zero : upperArms[arm].parent.localPosition;
            Stretch(upperArms[arm], shoulder - joint, elbow - joint);
            Stretch(forearms[arm], elbow - joint, target - joint);
            hands[arm].localPosition = target - joint;
            if (arm == 1 && mitt != null) mitt.localPosition = target + new Vector3(0, 0, -0.06f);
        }

        public void MoveMitt(Vector3 worldPoint)
        {
            ReachArm(1, transform.InverseTransformPoint(worldPoint));
        }
    }
}
