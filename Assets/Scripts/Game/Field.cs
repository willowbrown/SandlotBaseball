// Builds the ballpark from primitives at runtime, so no art assets or prefabs are needed.
using UnityEngine;

namespace Baseball
{
    public partial class Field : MonoBehaviour
    {
        const float ZoneHalfWidth = 0.32f, ZoneHalfHeight = 0.4f, ZoneCenter = 1.0f, Base = 19.4f;
        Vector3 release;
        static readonly Vector3 MittRest = new Vector3(0, 0.75f, -1.0f);

        Camera cam;
        Transform ball, cursor;
        readonly Avatar[] runners = new Avatar[4];
        readonly Avatar[] fielders = new Avatar[8];   // the first one is the pitcher
        Avatar batter, catcher;
        static Material template;

        internal static Material Surface
        {
            get { return template != null ? template : template = Resources.Load<Material>("Surface"); }
        }

        public static Field Build()
        {
            var field = new GameObject("Field").AddComponent<Field>();
            field.Construct();
            return field;
        }

        internal static GameObject Shape(PrimitiveType type, string name, Transform parent, Vector3 position, Vector3 scale,
                                Color color, Vector3 rotation = default(Vector3))
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            go.transform.localEulerAngles = rotation;
            Destroy(go.GetComponent<Collider>());
            var renderer = go.GetComponent<Renderer>();
            // A material asset in Resources keeps its shader in the built game.
            
            var material = new Material(Surface) { color = color };
            material.SetFloat("_Glossiness", 0f);
            renderer.material = material;
            return go;
        }

        void Construct()
        {
            cam = Camera.main;
            if (cam == null)
            {
                var go = new GameObject("Camera") { tag = "MainCamera" };
                cam = go.AddComponent<Camera>();
            }
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.45f, 0.68f, 0.92f);
            cam.farClipPlane = 600f;

            if (FindAnyObjectByType<Light>() == null)
            {
                var sun = new GameObject("Sun").AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            }
            RenderSettings.ambientLight = new Color(0.55f, 0.55f, 0.6f);

            var t = transform;
            var grass = new Color(0.2f, 0.5f, 0.2f);
            var dirt = new Color(0.62f, 0.45f, 0.28f);
            var chalk = new Color(0.95f, 0.95f, 0.95f);

            Shape(PrimitiveType.Plane, "Grass", t, new Vector3(0, 0, 50), new Vector3(30, 1, 30), grass);
            // Flat layers are stacked a few centimetres apart to avoid flicker.
            Shape(PrimitiveType.Cube, "Infield", t, new Vector3(0, 0.01f, Base), new Vector3(Base + 5, 0.02f, Base + 5), dirt, new Vector3(0, 45, 0));
            Shape(PrimitiveType.Cube, "InfieldGrass", t, new Vector3(0, 0.02f, Base), new Vector3(Base - 4, 0.02f, Base - 4), grass, new Vector3(0, 45, 0));
            Shape(PrimitiveType.Cylinder, "Mound", t, new Vector3(0, 0.08f, 18f), new Vector3(5, 0.08f, 5), dirt);
            Shape(PrimitiveType.Cylinder, "HomeDirt", t, new Vector3(0, 0.02f, 0), new Vector3(8, 0.02f, 8), dirt);
            Shape(PrimitiveType.Cube, "Plate", t, new Vector3(0, 0.06f, 0), new Vector3(0.45f, 0.02f, 0.45f), chalk, new Vector3(0, 45, 0));

            foreach (var p in BasePositions())
                Shape(PrimitiveType.Cube, "Base", t, p + Vector3.up * 0.1f, new Vector3(0.7f, 0.15f, 0.7f), chalk, new Vector3(0, 45, 0));

            for (int side = -1; side <= 1; side += 2)
            {
                var dir = Quaternion.Euler(0, 45f * side, 0) * Vector3.forward;
                Shape(PrimitiveType.Cube, "FoulLine", t, dir * 49f + Vector3.up * 0.05f, new Vector3(0.15f, 0.02f, 98f), chalk, new Vector3(0, 45f * side, 0));
                Shape(PrimitiveType.Cylinder, "FoulPole", t, dir * Match.FenceDistance(45) + Vector3.up * 6f, new Vector3(0.4f, 6f, 0.4f), Color.yellow);
            }

            const int segments = 24;
            for (int i = 0; i < segments; i++)
            {
                float a = -45f + 90f * i / segments, b = -45f + 90f * (i + 1) / segments;
                var pa = Quaternion.Euler(0, a, 0) * Vector3.forward * Match.FenceDistance(a);
                var pb = Quaternion.Euler(0, b, 0) * Vector3.forward * Match.FenceDistance(b);
                var wall = Shape(PrimitiveType.Cube, "Fence", t, (pa + pb) / 2 + Vector3.up * 1.5f,
                                 new Vector3(0.5f, 3f, Vector3.Distance(pa, pb) + 0.2f), new Color(0.08f, 0.22f, 0.35f));
                wall.transform.rotation = Quaternion.LookRotation(pb - pa);
                var stand = Shape(PrimitiveType.Cube, "Stands", t, (pa + pb) / 2 * 1.12f + Vector3.up * 4f,
                                  new Vector3(9f, 8f, Vector3.Distance(pa, pb) * 1.13f), i % 2 == 0 ? new Color(0.35f, 0.37f, 0.45f) : new Color(0.3f, 0.32f, 0.4f));
                stand.transform.rotation = wall.transform.rotation;
            }

            fielders[0] = Avatar.Create("Pitcher", t, new Vector3(0, 0.15f, 18f), Avatar.Pose.Ready);
            Vector3[] spots =
            {
                new Vector3(19, 0, 25), new Vector3(9, 0, 38), new Vector3(-9, 0, 38), new Vector3(-19, 0, 25),
                new Vector3(-45, 0, 70), new Vector3(0, 0, 85), new Vector3(45, 0, 70)
            };
            for (int i = 0; i < spots.Length; i++)
                fielders[i + 1] = Avatar.Create("Fielder", t, spots[i], Avatar.Pose.Ready);

            for (int i = 0; i < fielders.Length; i++) posts[i] = fielders[i].transform.localPosition;

            catcher = Avatar.Create("Catcher", t, new Vector3(0, 0, -1.5f), Avatar.Pose.Ready);
            catcher.BecomeCatcher();
            catcher.transform.localEulerAngles = new Vector3(0, 180f, 0);

            // Turned to face the plate.
            batter = Avatar.Create("Batter", t, new Vector3(-1.3f, 0, 0), Avatar.Pose.Batting);
            batter.transform.localEulerAngles = new Vector3(0, -90f, 0);

for (int i = 0; i < runners.Length; i++)
                runners[i] = Avatar.Create("Runner", t, Vector3.zero, Avatar.Pose.Ready);

for (int side = -1; side <= 1; side += 2)
            {
                Shape(PrimitiveType.Cube, "ZoneSide", t, new Vector3(side * ZoneHalfWidth, ZoneCenter, 0),
                      new Vector3(0.012f, ZoneHalfHeight * 2, 0.012f), chalk);
                Shape(PrimitiveType.Cube, "ZoneEdge", t, new Vector3(0, ZoneCenter + side * ZoneHalfHeight, 0),
                      new Vector3(ZoneHalfWidth * 2, 0.012f, 0.012f), chalk);
            }

            ball = Shape(PrimitiveType.Sphere, "Ball", t, Vector3.zero, Vector3.one * 0.12f, Color.white).transform;

            cursor = new GameObject("Cursor").transform;
            cursor.SetParent(t, false);
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI / 6f;
                Shape(PrimitiveType.Sphere, "Dot", cursor, new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * 0.11f,
                      Vector3.one * 0.028f, new Color(1f, 0.85f, 0.1f));
            }

            ResetBall();
            ShowPlayView(false);
        }

        static Vector3[] BasePositions()
        {
            return new[] { new Vector3(Base, 0, Base), new Vector3(0, 0, Base * 2), new Vector3(-Base, 0, Base) };
        }

        /// <summary>Puts the right faces and uniforms on the batter and the defense.</summary>
        public void ShowTeams(Match match)
        {
            batter.gameObject.SetActive(true);
            batter.Dress(match.Batter, match.Batting);
            var team = match.Fielding;
            ResetDefense();
            catcher.Dress(null, team);
            fielders[0].Dress(team.Pitcher, team);
            int next = 1;
            foreach (var player in team.Lineup)
                if (player != team.Pitcher && next < fielders.Length)
                    fielders[next++].Dress(player, team);
            // A short roster is made up with a stand-in rather than showing the same face twice.
            while (next < fielders.Length) fielders[next++].Dress(null, team);
        }

        /// <summary>A close-up of the batter's face as they step up.</summary>
        public void ShowWalkUp()
        {
            cam.transform.position = new Vector3(-1.2f, 1.72f, 1.35f);
            cam.transform.LookAt(new Vector3(-1.3f, 1.62f, 0));
            cam.fieldOfView = 40f;
        }

static Vector3 ZonePoint(float x, float y)
        {
            return new Vector3(x * ZoneHalfWidth, ZoneCenter + y * ZoneHalfHeight, 0);
        }

        public bool MouseToZone(Vector3 mouse, out Vector2 zone)
        {
            zone = Vector2.zero;
            var ray = cam.ScreenPointToRay(mouse);
            float distance;
            if (!new Plane(Vector3.forward, Vector3.zero).Raycast(ray, out distance)) return false;
            var p = ray.GetPoint(distance);
            zone = new Vector2(p.x / ZoneHalfWidth, (p.y - ZoneCenter) / ZoneHalfHeight);
            return true;
        }

        /// <summary>t runs from 0 at release to 1 at the plate.</summary>
        public void PlacePitch(Pitch pitch, float t)
        {
            var end = ZonePoint(pitch.X, pitch.Y);
            var p = Vector3.LerpUnclamped(release, end, t);
            if (t < 1f)
            {
                // Break is zero at release and at the plate, so the ball always ends at its target.
                float bend = Mathf.Sin(Mathf.PI * t);
                if (pitch.Type == PitchType.Curveball) p += new Vector3(0.35f, 0.7f, 0) * bend;
                if (pitch.Type == PitchType.Changeup) p += Vector3.up * 0.3f * bend;
            }
            // The mitt tracks the pitch, and a ball that gets past the plate is caught.
            var mitt = Vector3.Lerp(MittRest, new Vector3(end.x, end.y, MittRest.z), t * 1.5f);
            catcher.MoveMitt(mitt);
            if (t > 1f) p = Vector3.Lerp(end, mitt, (t - 1f) / 0.07f);
            ball.position = p;
        }

        public void PlaceBall(Vector3 position)
        {
            ball.position = position;
            ball.localScale = Vector3.one * 0.7f;   // enlarged so it can be seen from far away
            cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation,
                Quaternion.LookRotation(position * 0.5f + new Vector3(0, 0, 25) - cam.transform.position), Time.deltaTime * 4f);
        }

        /// <summary>See Avatar.Pitching. While k is 1 or less the ball stays in the pitcher's hand.</summary>
        public void PosePitcher(float k)
        {
            fielders[0].Pitching(k);
            if (k > 1f) return;
            release = fielders[0].HandPosition;
            ball.position = release;
        }

        public void ResetBall()
        {
            PosePitcher(0f);
            catcher.MoveMitt(MittRest);
            ball.localScale = Vector3.one * 0.12f;
        }

        public void ShowPlayView(bool inPlay)
        {
            cam.transform.position = inPlay ? new Vector3(0, 30, -28) : new Vector3(0, 2.9f, -4.7f);
            cam.transform.LookAt(inPlay ? new Vector3(0, 0, 40) : new Vector3(0, 0.6f, 5f));
            cam.fieldOfView = inPlay ? 55f : 41f;
        }

        public void ShowCursor(bool visible, Vector2 aim, bool batting)
        {
            cursor.gameObject.SetActive(visible);
            cursor.position = ZonePoint(aim.x, aim.y);
            cursor.localScale = Vector3.one * (batting ? 1f : 0.7f);
        }

        public void ShowRunners(Player[] bases, Team team)
        {
            moves = null;
            CancelSteal();
            runners[3].gameObject.SetActive(false);
            for (int i = 0; i < 3; i++)
            {
                runners[i].gameObject.SetActive(bases[i] != null);
                if (bases[i] == null) continue;
                runners[i].Dress(bases[i], team);
                runners[i].transform.localPosition = BasePoint(i + 1) + StandOff;
                runners[i].transform.localRotation = Quaternion.identity;
                runners[i].Run(0f);
            }
        }

public void ShowBunt(float aimY) { batter.Bunting(aimY); }

        /// <summary>See Avatar.Batting.</summary>
        public void SwingBat(float load, float clock)
        {
            batter.Batting(load, clock);
        }
    }
}
