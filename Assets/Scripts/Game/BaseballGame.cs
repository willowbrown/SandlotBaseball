// Game flow: menu, pitching, batting and the ball in flight.
using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Baseball
{
    public partial class BaseballGame : MonoBehaviour
    {
        enum Phase { Menu, WalkUp, Ready, Pitching, Flight, Result, GameOver }
        enum Mode { PlayAway, PlayHome, Watch }

        Phase phase = Phase.Menu;
        Mode mode = Mode.PlayHome;
        int innings = 3;
        Match match;
        Field field;
        Sound sound;

        Vector2 aim;                 // batting cursor or pitching target, in strike zone units
        PitchType pitchType;
        Pitch pitch;
        Swing? swing;
        float pitchClock, stateClock, swingClock = -1f;
        float load;                  // how far the batter has wound back, 0 to 1
        string message = "", detail = "";
        const float Windup = 1.1f, FollowThrough = 0.35f;
        Vector3 lastMouse;
        Player atBat;
        bool bunting;                // the batter has squared around
        bool stealSent;              // the runner will go with the pitch
        int stealing;                // base being stolen from during a pitch, or 0

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            new GameObject("BaseballGame").AddComponent<BaseballGame>();
        }

        void Start()
        {
            Application.targetFrameRate = 60;
            field = Field.Build();
            var timer = System.Diagnostics.Stopwatch.StartNew();
            sound = Sound.Build();
            Debug.Log("SOUNDS built in " + timer.ElapsedMilliseconds + " ms");
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-shots");
            if (i >= 0 && i + 1 < args.Length) StartCoroutine(SelfTest(args[i + 1]));
        }

        bool HumanBats { get { return mode != Mode.Watch && match.Top == (mode == Mode.PlayAway); } }
        bool HumanPitches { get { return mode != Mode.Watch && !HumanBats; } }

        void StartMatch()
        {
            match = new Match(Team.Comets(), Team.Otters(), innings, new System.Random());
            message = "Play ball!";
            detail = "";
            atBat = null;
            EnterReady();
        }

        void EnterReady()
        {
            phase = Phase.Ready;
            stateClock = 0f;
            swing = null;
            stealSent = false;
            bunting = false;
            stealing = 0;
            swingClock = -1f;
            load = 0f;
            field.SwingBat(0f, -1f);
            aim = Vector2.zero;
            lastMouse = Input.mousePosition;
            field.ShowTeams(match);
            field.ShowRunners(match.Bases, match.Batting);
            field.ResetBall();
            field.ShowPlayView(false);
            if (atBat != match.Batter)
            {
                atBat = match.Batter;
                phase = Phase.WalkUp;
                message = "Now batting: " + atBat.Name;
                detail = "";
                field.ShowWalkUp();
            }
        }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.M)) sound.ToggleMute();
            if (phase == Phase.Menu) return;
            if (Input.GetKeyDown(KeyCode.Escape)) { phase = Phase.Menu; field.ResetBall(); field.ShowPlayView(false); return; }

            stateClock += Time.deltaTime;
            if (swingClock >= 0f) swingClock += Time.deltaTime;
            // The batter loads and strides while the pitcher comes forward.
            bool loading = phase == Phase.Pitching && pitchClock > -0.55f;
            load = Mathf.MoveTowards(load, loading || swingClock >= 0f ? 1f : 0f, Time.deltaTime * 2.2f);
            field.SwingBat(load, swingClock);

            bool beforeRelease = phase == Phase.WalkUp || phase == Phase.Ready || (phase == Phase.Pitching && pitchClock < 0f);
            if (HumanBats && beforeRelease && match.StealBase > 0 && Input.GetKeyDown(KeyCode.R)) stealSent = !stealSent;

            bool atPlate = phase == Phase.Pitching && pitchClock >= pitch.Flight;
            if (HumanBats && swing == null && !atPlate && (phase == Phase.Ready || phase == Phase.Pitching)
                && Input.GetKeyDown(KeyCode.B)) bunting = !bunting;
            if (bunting && (phase == Phase.Ready || phase == Phase.Pitching)) field.ShowBunt(HumanBats ? aim.y : pitch.Y);

            bool action = Input.GetKeyDown(KeyCode.Space) || Input.GetMouseButtonDown(0);

            switch (phase)
            {
                case Phase.WalkUp:
                    if (stateClock > 1.4f || (action && stateClock > 0.25f))
                    {
                        phase = Phase.Ready;
                        stateClock = 0f;
                        message = "";
                        field.ShowPlayView(false);
                    }
                    break;
                case Phase.Ready:
                    UpdateReady(action);
                    break;
                case Phase.Pitching:
                    UpdatePitching(action);
                    break;
                case Phase.Result:
                    if (stateClock > 1.6f || (action && stateClock > 0.3f))
                    {
                        if (match.Over)
                        {
                            phase = Phase.GameOver;
                            sound.Play(match.Home.Runs > match.Away.Runs ? Sfx.Roar : Sfx.Groan);
                        }
                        else EnterReady();
                    }
                    break;
            }

            bool showCursor = (phase == Phase.Ready || phase == Phase.Pitching) && mode != Mode.Watch
                              && (HumanBats || phase == Phase.Ready);
            field.ShowCursor(showCursor, aim, HumanBats);
        }

        void MoveAim(float limit)
        {
            float step = 2.2f * Time.deltaTime;
            if (Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.A)) aim.x -= step;
            if (Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.D)) aim.x += step;
            if (Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.W)) aim.y += step;
            if (Input.GetKey(KeyCode.DownArrow) || Input.GetKey(KeyCode.S)) aim.y -= step;
            if (Input.mousePosition != lastMouse)
            {
                lastMouse = Input.mousePosition;
                Vector2 m;
                if (field.MouseToZone(lastMouse, out m)) aim = m;
            }
            aim.x = Mathf.Clamp(aim.x, -limit, limit);
            aim.y = Mathf.Clamp(aim.y, -limit, limit);
        }

        void UpdateReady(bool action)
        {
            if (HumanPitches)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1)) pitchType = PitchType.Fastball;
                if (Input.GetKeyDown(KeyCode.Alpha2)) pitchType = PitchType.Curveball;
                if (Input.GetKeyDown(KeyCode.Alpha3)) pitchType = PitchType.Changeup;
                MoveAim(1.4f);
                if (action && stateClock > 0.2f) Deliver(match.Throw(pitchType, aim.x, aim.y));
                return;
            }

            if (HumanBats) MoveAim(1.4f);
            // The CPU pitches after a short pause.
            if (stateClock > (mode == Mode.Watch ? 0.2f : 0.7f))
            {
                PitchType type; float x, y;
                match.CpuAim(out type, out x, out y);
                Deliver(match.Throw(type, x, y));
            }
        }

        void Deliver(Pitch next)
        {
            pitch = next;
            pitchClock = -Windup;      // negative until the ball leaves the hand
            phase = Phase.Pitching;
            message = "";
            detail = "";
            if (!HumanBats)
            {
                swing = match.CpuSwing(pitch);
                bunting = swing != null && swing.Value.Type == SwingType.Bunt;
                stealSent = match.CpuSteals();
            }
        }

        void UpdatePitching(bool action)
        {
            pitchClock += Time.deltaTime;
            if (pitchClock < 0f)
            {
                field.PosePitcher(1f + pitchClock / Windup);
                if (HumanBats) MoveAim(1.4f);
                return;      // no swinging until the ball is thrown
            }
            // Pose at exactly 1 once, so the flight starts from the hand at full extension.
            if (pitchClock - Time.deltaTime < 0f)
            {
                field.PosePitcher(1f);
                sound.Play(Sfx.Throw);
                stealing = stealSent ? match.StealBase : 0;
            }
            field.PosePitcher(1f + Mathf.Max(0.001f, pitchClock / FollowThrough));
            field.PlacePitch(pitch, pitchClock / pitch.Flight);
            if (stealing > 0) field.RunSteal(stealing, match.Bases[stealing - 1], pitchClock);

            if (HumanBats)
            {
                MoveAim(1.4f);
                bool power = Input.GetKeyDown(KeyCode.E) || Input.GetMouseButtonDown(1);
                if (bunting)
                {
                    // A bunt is judged by where the bat is as the ball arrives.
                    if (swing == null && pitchClock >= pitch.Flight)
                        swing = new Swing { Type = SwingType.Bunt, AimX = aim.x, AimY = aim.y };
                }
                else if ((action || power) && swing == null)
                {
                    swing = new Swing
                    {
                        Type = power ? SwingType.Power : SwingType.Normal,
                        TimingError = pitchClock - pitch.Flight, AimX = aim.x, AimY = aim.y
                    };
                    swingClock = 0f;
                    sound.Play(Sfx.Swing);
                }
            }
            else if (swing != null && !bunting && swingClock < 0f && pitchClock >= pitch.Flight + swing.Value.TimingError - 0.11f)
            {
                swingClock = 0f;
                sound.Play(Sfx.Swing);
            }

            // Wait a little past the plate so a late swing still counts.
            if (pitchClock >= pitch.Flight + 0.18f) FinishPitch();
        }

        void FinishPitch()
        {
            var bases = (Player[])match.Bases.Clone();
            var batting = match.Batting;
            var play = match.Resolve(pitch, swing, stealing);
            message = play.Text;
            detail = pitch.Type + (pitch.IsStrike ? " in the zone" : " outside");
            if (swing != null && swing.Value.Type == SwingType.Power) detail += "  |  power swing";
            if (swing != null && HumanBats && swing.Value.Type != SwingType.Bunt)
            {
                float ms = swing.Value.TimingError * 1000f;
                detail += Mathf.Abs(ms) < 35f ? "  |  great timing" : ms < 0 ? "  |  early" : "  |  late";
            }
            if (play.Runs > 0) detail += "  |  " + play.Runs + (play.Runs == 1 ? " run scores" : " runs score");

            sound.Play(play.InPlay && !play.Bunt ? Sfx.Crack : Sfx.Mitt);
            // Hits, home runs and runs are cheered or groaned at once; outs once they are made.
            bool hit = play.Kind == PlayKind.Single || play.Kind == PlayKind.Double || play.Kind == PlayKind.Triple;
            if (play.Kind == PlayKind.HomeRun) sound.Play(batting == match.Home ? Sfx.Roar : Sfx.Groan);
            else if (hit || play.Runs > 0) sound.Play(batting == match.Home ? Sfx.Cheer : Sfx.Groan);
            else if (play.Kind == PlayKind.Foul) sound.Play(Sfx.Ooh);
            else if (play.Kind == PlayKind.Strikeout) sound.Play(batting == match.Home ? Sfx.Groan : Sfx.Cheer);

            if (play.InPlay || play.Moves.Count > 0)
            {
                field.ShowRunners(bases, batting);
                if (stealing > 0) field.RunSteal(stealing, bases[stealing - 1], pitchClock);
                field.ShowPlayView(true);
                if (play.Moves.Count > 0) field.StartRunning(play.Moves, batting,
                    play.Kind == PlayKind.FlyOut ? Mathf.Clamp(play.HangTime, 0.7f, 3.5f) : 0f);
                if (play.InPlay) field.StartDefense(play);
                if (play.StealFrom > 0) field.StartStealThrow(play.Moves.Find(m => m.From == play.StealFrom));
                StartCoroutine(PlayOut(play, batting));
            }
            else
            {
                field.ShowRunners(match.Bases, match.Batting);
                phase = Phase.Result;
                stateClock = 0f;
            }
        }

        IEnumerator PlayOut(Play play, Team batting)
        {
            phase = Phase.Flight;
            string text = message;
            message = play.Kind == PlayKind.Foul ? "" : play.StealFrom > 0 ? "Runner going!" : play.WallLeap ? "Way back... to the wall!" : text;
            bool fields = play.InPlay || play.StealFrom > 0;
            var current = match;
            bool done = false;
            for (float t = 0f; !done; t += Time.deltaTime)
            {
                if (current != match || phase != Phase.Flight) yield break;
                bool fielding = !fields || field.AnimateDefense(t);
                // A glove pops each time the ball is caught, picked up or received.
                if (fields && play.Kind != PlayKind.Foul && play.Kind != PlayKind.HomeRun
                    && field.BallArrived(t - Time.deltaTime, t)) sound.Play(Sfx.Mitt);
                done = field.AnimateRunners(t) && fielding;
                // Space or a click skips the rest of a long play.
                if (t > 1.2f && (Input.GetKeyDown(KeyCode.Space) || Input.GetMouseButtonDown(0))) break;
                yield return null;
            }
            if (current != match || phase != Phase.Flight) yield break;
            if (fields) field.AnimateDefense(field.PlayLength);
            // The home crowd likes its own steals and the visitors being thrown out.
            if (play.StealFrom > 0) sound.Play(play.Stole == (batting == match.Home) ? Sfx.Cheer : Sfx.Groan);
            bool isOut = play.Kind == PlayKind.FlyOut || play.Kind == PlayKind.GroundOut || play.Kind == PlayKind.DoublePlay;
            if (isOut && play.Runs == 0) sound.Play(batting == match.Home ? Sfx.Groan : play.Robbed ? Sfx.Roar : Sfx.Cheer);
            field.ShowRunners(match.Bases, match.Batting);
            message = text;
            phase = Phase.Result;
            stateClock = 0f;
        }

        // Run the built player with "-shots <folder>": it plays a CPU game, saves screenshots and quits.
        IEnumerator SelfTest(string folder)
        {
            Directory.CreateDirectory(folder);
            sound.Export(folder);
            yield return new WaitForSeconds(1f);
            yield return Shot(folder, "menu.png");
            mode = Mode.Watch;
            StartMatch();
            yield return new WaitForSeconds(0.7f);
            yield return Shot(folder, "walkup.png");
            yield return new WaitForSeconds(1.3f);
            yield return Shot(folder, "pitch.png");
            float limit = 0f;
            while (!(phase == Phase.Pitching && pitchClock > -0.55f && pitchClock < 0f) && limit < 30f) { limit += Time.deltaTime; yield return null; }
            yield return Shot(folder, "windup.png");
            float waited = 0f;
            while (phase != Phase.Flight && waited < 60f) { waited += Time.deltaTime; yield return null; }
            yield return new WaitForSeconds(0.5f);
            yield return Shot(folder, "inplay.png");
            Time.timeScale = 20f;
            waited = 0f;
            while (phase != Phase.GameOver && waited < 6000f) { waited += Time.deltaTime; yield return null; }
            Time.timeScale = 1f;
            yield return Shot(folder, "gameover.png");
            // Stills of the swing, posed directly with the game loop switched off.
            enabled = false;
            field.ShowTeams(match);
            field.ResetBall();
            field.ShowPlayView(false);
            float[] moments = { -1f, 0.06f, 0.11f, 0.17f, 0.42f };
            for (int i = 0; i < moments.Length; i++)
            {
                field.SwingBat(1f, moments[i]);
                yield return null;
                yield return Shot(folder, "swing" + i + ".png");
            }
            // A staged double with a runner on first, caught mid-stride.
            var staged = new System.Collections.Generic.List<Move>
            {
                new Move { Runner = match.Away.Lineup[0], From = 0, To = 2 },
                new Move { Runner = match.Away.Lineup[1], From = 1, To = 3 }
            };
            field.ShowPlayView(true);
            field.StartRunning(staged, match.Away);
            field.AnimateRunners(1.3f);
            yield return null;
            yield return Shot(folder, "running.png");
            // A staged single to left, with the fielder on the way.
            var chase = new Play { Kind = PlayKind.Single, InPlay = true, LandX = -27f, LandZ = 55f, HangTime = 2f, ApexHeight = 8f };
            field.ShowTeams(match);
            field.ShowRunners(new Player[3], match.Away);
            field.ShowPlayView(true);
            chase.Moves.Add(new Move { Runner = match.Away.Lineup[0], From = 0, To = 1 });
            field.StartDefense(chase);
            field.AnimateDefense(1.5f);
            yield return null;
            yield return Shot(folder, "chase.png");
            Debug.Log("SOUNDS played " + sound.Played);
            // A runner stealing second while another holds third.
            var steal = new Move { Runner = match.Away.Lineup[1], From = 1, To = 2 };
            var held = new Move { Runner = match.Away.Lineup[2], From = 3, To = 3 };
            field.ShowTeams(match);
            field.ShowRunners(new[] { steal.Runner, null, held.Runner }, match.Away);
            field.RunSteal(1, steal.Runner, 1.2f);
            field.StartRunning(new System.Collections.Generic.List<Move> { steal, held }, match.Away);
            field.StartStealThrow(steal);
            field.AnimateRunners(0.5f);
            field.AnimateDefense(0.7f);
            yield return null;
            yield return Shot(folder, "steal.png");
            // A diving catch in center field, played through to the moment the ball arrives.
            var dive = new Play { Kind = PlayKind.FlyOut, InPlay = true, LandX = 9f, LandZ = 80f, HangTime = 3f, ApexHeight = 15f };
            dive.Moves.Add(new Move { Runner = match.Away.Lineup[0], From = 0, To = 1, Out = true });
            field.ShowTeams(match);
            field.ShowRunners(new Player[3], match.Away);
            field.ShowPlayView(true);
            field.StartDefense(dive);
            for (float t = 0f; t < 3.05f; t += Time.deltaTime) { field.AnimateDefense(t); yield return null; }
            field.AnimateDefense(3.05f);
            yield return Shot(folder, "dive.png");
            // A home run taken back at the wall in center, caught at the top of the jump.
            var rob = new Play { Kind = PlayKind.FlyOut, InPlay = true, WallLeap = true, Robbed = true, LandX = 2f, LandZ = 115f, HangTime = 3.5f, ApexHeight = 24f };
            rob.Moves.Add(new Move { Runner = match.Away.Lineup[0], From = 0, To = 1, Out = true });
            field.ShowTeams(match);
            field.ShowRunners(new Player[3], match.Away);
            field.ShowPlayView(true);
            field.StartDefense(rob);
            for (float t = 0f; t < 3.38f; t += Time.deltaTime) { field.AnimateDefense(t); yield return null; }
            field.AnimateDefense(3.39f);
            yield return Shot(folder, "rob.png");
            // Squared around to bunt.
            field.ShowTeams(match);
            field.ResetBall();
            field.ShowPlayView(false);
            field.ShowBunt(-0.3f);
            yield return null;
            yield return Shot(folder, "bunt.png");
            Debug.Log("SELFTEST " + (phase == Phase.GameOver ? "PASS" : "FAIL") + " "
                      + match.Away.Runs + "-" + match.Home.Runs);
            Application.Quit(phase == Phase.GameOver ? 0 : 1);
        }

        static IEnumerator Shot(string folder, string name)
        {
            yield return new WaitForEndOfFrame();
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(folder, name), tex.EncodeToPNG());
            Destroy(tex);
        }
    }
}
