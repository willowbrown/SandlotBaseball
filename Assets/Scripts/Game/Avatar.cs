// A simple human figure built from primitives, wearing a player's portrait as its face.
using System.Collections.Generic;
using UnityEngine;

namespace Baseball
{
    public partial class Avatar : MonoBehaviour
    {
        public enum Pose { Ready, Batting }

        readonly List<Material> shirt = new List<Material>();
        readonly List<Material> cap = new List<Material>();
        readonly List<Material> skin = new List<Material>();
        Material face, hair;
        static Mesh faceMesh;
        Transform throwingArm, offArm, frontLeg, throwingHand;

        /// <summary>Where the ball sits in the throwing hand, in world space.</summary>
        public Vector3 HandPosition { get { return throwingHand.position; } }

        /// <summary>Groups the parts added since <paramref name="first"/> so they swing about one point.</summary>
        Transform Joint(string name, Vector3 pivot, int first)
        {
            var parts = new List<Transform>();
            for (int i = first; i < transform.childCount; i++) parts.Add(transform.GetChild(i));
            var joint = new GameObject(name).transform;
            joint.SetParent(transform, false);
            joint.localPosition = pivot;
            foreach (var part in parts) part.SetParent(joint, true);
            return joint;
        }

        /// <summary>
        /// Poses a pitcher. 0 is standing, rising to 1 at the moment of release, and 2 is the end of the follow-through.
        /// </summary>
        public void Pitching(float k)
        {
            k = Mathf.Clamp(k, 0f, 2f);
            float leg, arm, turn;
            if (k < 0.55f)
            {
                // Wind-up: turn side on, lift the front knee and take the arm back.
                float u = Mathf.SmoothStep(0f, 1f, k / 0.55f);
                leg = 85f * u; arm = -70f * u; turn = -65f * u;
            }
            else if (k < 1f)
            {
                // Stride and throw: the arm comes over the top.
                float u = (k - 0.55f) / 0.45f;
                leg = Mathf.Lerp(85f, 35f, u); arm = Mathf.Lerp(-70f, -225f, u * u); turn = Mathf.Lerp(-65f, 0f, u);
            }
            else
            {
                float u = Mathf.SmoothStep(0f, 1f, k - 1f);
                leg = Mathf.Lerp(35f, 15f, u); arm = Mathf.Lerp(-225f, -330f, u); turn = 25f * u;
            }
            transform.localEulerAngles = new Vector3(0, turn, 0);
            frontLeg.localRotation = Quaternion.AngleAxis(leg, Vector3.right);
            throwingArm.localRotation = Quaternion.AngleAxis(arm, Vector3.right);
        }

        /// <summary>Legs and arms of a runner who has covered this many metres. 0 is standing still.</summary>
        public void Run(float distance)
        {
            float swing = Mathf.Sin(distance * 2.4f) * 48f;
            frontLeg.localRotation = Quaternion.AngleAxis(swing, Vector3.right);
            backLeg.localRotation = Quaternion.AngleAxis(-swing, Vector3.right);
            throwingArm.localRotation = Quaternion.AngleAxis(swing, Vector3.right);
            offArm.localRotation = Quaternion.AngleAxis(-swing, Vector3.right);
        }

        /// <summary>The figure faces its local -Z axis.</summary>
        public static Avatar Create(string name, Transform parent, Vector3 position, Pose pose)
        {
            var avatar = new GameObject(name).AddComponent<Avatar>();
            avatar.transform.SetParent(parent, false);
            avatar.transform.localPosition = position;
            avatar.Construct(pose);
            return avatar;
        }

        Material Part(PrimitiveType type, Transform parent, Vector3 position, Vector3 scale, Color color,
                      Vector3 rotation = default(Vector3))
        {
            var go = Field.Shape(type, type.ToString(), parent, position, scale, color, rotation);
            return go.GetComponent<Renderer>().material;
        }

        /// <summary>A capsule running from one point to another.</summary>
        Material Limb(Vector3 from, Vector3 to, float thickness, Color color)
        {
            var d = to - from;
            var m = Part(PrimitiveType.Capsule, transform, (from + to) / 2,
                         new Vector3(thickness, d.magnitude / 2 + thickness / 4, thickness), color);
            var last = transform.GetChild(transform.childCount - 1);
            last.localRotation = Quaternion.FromToRotation(Vector3.up, d);
            return m;
        }

        void Construct(Pose pose)
        {
            var pants = new Color(0.9f, 0.9f, 0.88f);
            var dark = new Color(0.08f, 0.08f, 0.1f);
            var tone = new Color(0.78f, 0.58f, 0.45f);
            var t = transform;

            for (int side = -1; side <= 1; side += 2)
            {
                int first = t.childCount;
                Limb(new Vector3(side * 0.11f, 0.95f, 0), new Vector3(side * 0.15f, 0.52f, -0.02f), 0.18f, pants);
                Limb(new Vector3(side * 0.15f, 0.52f, -0.02f), new Vector3(side * 0.18f, 0.08f, 0), 0.14f, pants);
                Part(PrimitiveType.Cube, t, new Vector3(side * 0.18f, 0.05f, -0.05f), new Vector3(0.14f, 0.1f, 0.27f), dark);
                if (side > 0) frontLeg = Joint("FrontLeg", new Vector3(0.11f, 0.95f, 0), first);
                else backLeg = Joint("BackLeg", new Vector3(-0.11f, 0.95f, 0), first);
            }

            int chest = t.childCount;
            shirt.Add(Part(PrimitiveType.Capsule, t, new Vector3(0, 1.23f, 0), new Vector3(0.4f, 0.33f, 0.25f), Color.white));
            Part(PrimitiveType.Cylinder, t, new Vector3(0, 0.97f, 0), new Vector3(0.35f, 0.035f, 0.23f), dark);
            Part(PrimitiveType.Sphere, t, new Vector3(0, 0.93f, 0), new Vector3(0.34f, 0.2f, 0.23f), pants);
            skin.Add(Part(PrimitiveType.Cylinder, t, new Vector3(0, 1.55f, 0), new Vector3(0.11f, 0.06f, 0.11f), tone));
            torso = Joint("Torso", Vector3.zero, chest);

            for (int side = -1; side <= 1; side += 2)
            {
                var shoulder = new Vector3(side * 0.22f, 1.43f, 0);
                int first = t.childCount;
                // A batter holds both hands together by the bat; everyone else lets their arms hang.
                var elbow = pose == Pose.Batting ? new Vector3(side * 0.25f, 1.18f, -0.14f) : new Vector3(side * 0.31f, 1.13f, 0);
                var hand = pose == Pose.Batting ? new Vector3(side * 0.04f, 1.06f, -0.31f) : new Vector3(side * 0.33f, 0.85f, -0.07f);
                shirt.Add(Limb(shoulder, elbow, 0.13f, Color.white));
                skin.Add(Limb(elbow, hand, 0.09f, tone));
                skin.Add(Part(PrimitiveType.Sphere, t, hand, Vector3.one * 0.1f, tone));
                int arm = side < 0 ? 0 : 1;
                upperArms[arm] = t.GetChild(first);
                forearms[arm] = t.GetChild(first + 1);
                hands[arm] = t.GetChild(first + 2);
                if (side > 0 && pose == Pose.Ready) offArm = Joint("OffArm", shoulder, first);
                if (side < 0 && pose == Pose.Ready)
                {
                    throwingHand = t.GetChild(t.childCount - 1);
                    throwingArm = Joint("ThrowingArm", shoulder, first);
                }
            }

            var head = new GameObject("Head").transform;
            head.SetParent(t, false);
            head.localPosition = new Vector3(0, 1.72f, 0);
            headJoint = head;
            // A batter watches the pitcher over their shoulder.
            if (pose == Pose.Batting) head.localEulerAngles = new Vector3(0, -90f, 0);

            skin.Add(Part(PrimitiveType.Sphere, head, Vector3.zero, new Vector3(0.27f, 0.32f, 0.27f), tone));
            hair = Part(PrimitiveType.Sphere, head, new Vector3(0, 0.025f, 0.025f), new Vector3(0.28f, 0.3f, 0.26f), dark);
            cap.Add(Part(PrimitiveType.Sphere, head, new Vector3(0, 0.135f, 0.005f), new Vector3(0.29f, 0.15f, 0.29f), Color.white));
            cap.Add(Part(PrimitiveType.Cube, head, new Vector3(0, 0.105f, -0.16f), new Vector3(0.2f, 0.018f, 0.12f), Color.white));

            var mask = new GameObject("Face", typeof(MeshFilter), typeof(MeshRenderer));
            mask.transform.SetParent(head, false);
            mask.GetComponent<MeshFilter>().sharedMesh = FaceMesh();
            face = new Material(Field.Surface) { color = Color.white };
            face.SetFloat("_Glossiness", 0f);
            mask.GetComponent<Renderer>().material = face;

            if (pose == Pose.Batting)
            {
                BuildBat();
                Batting(0f, -1f);
            }
        }

        /// <summary>An oval that hugs the front of the head, mapped to the face area of a portrait.</summary>
        static Mesh FaceMesh()
        {
            if (faceMesh != null) return faceMesh;
            const int rings = 8, around = 32;
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            for (int r = 0; r <= rings; r++)
                for (int a = 0; a < around; a++)
                {
                    float k = (float)r / rings, angle = a * Mathf.PI * 2 / around;
                    float c = Mathf.Cos(angle) * k, s = Mathf.Sin(angle) * k;
                    float x = c * 0.115f, y = s * 0.112f - 0.048f;
                    float inside = 1f - x * x / (0.137f * 0.137f) - y * y / (0.162f * 0.162f);
                    vertices.Add(new Vector3(x, y, -0.137f * Mathf.Sqrt(Mathf.Max(0f, inside)) - 0.012f));
                    uvs.Add(new Vector2(0.5f + c * 0.27f, 0.46f + s * 0.26f));
                }
            for (int r = 0; r < rings; r++)
                for (int a = 0; a < around; a++)
                {
                    int i = r * around + a, j = r * around + (a + 1) % around;
                    triangles.AddRange(new[] { i, j + around, i + around, i, j, j + around });
                }
            faceMesh = new Mesh { name = "Face" };
            faceMesh.SetVertices(vertices);
            faceMesh.SetUVs(0, uvs);
            faceMesh.SetTriangles(triangles, 0);
            faceMesh.RecalculateNormals();
            return faceMesh;
        }

        public void Dress(Player player, Team team)
        {
            var color = team.Name == "Comets" ? new Color(0.15f, 0.27f, 0.72f) : new Color(0.75f, 0.16f, 0.14f);
            foreach (var m in shirt) m.color = color;
            foreach (var m in cap) m.color = color * 0.6f;

            // No player means the face is hidden, as behind the catcher's mask or for a stand-in.
            face.mainTexture = null;
            var portrait = player == null ? null : Resources.Load<Texture2D>("Portraits/" + player.Name);
            transform.Find("Head/Face").gameObject.SetActive(portrait != null);
            face.mainTexture = portrait;
            if (portrait == null)
            {
                foreach (var m in skin) m.color = new Color(0.72f, 0.52f, 0.4f);
                return;
            }
            // Match the neck, arms and ears to the cheeks in the portrait.
            var tone = (portrait.GetPixelBilinear(0.38f, 0.41f) + portrait.GetPixelBilinear(0.62f, 0.41f)) / 2f;
            foreach (var m in skin) m.color = tone;
            hair.color = tone * 0.3f;
        }
    }
}
