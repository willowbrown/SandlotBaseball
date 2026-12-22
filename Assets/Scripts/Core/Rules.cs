// Pure C# game rules. No UnityEngine references, so it can be tested outside the editor.
using System;
using System.Collections.Generic;

namespace Baseball
{
    public sealed class Player
    {
        public readonly string Name;
        /// <summary>Ratings run from 1 to 10.</summary>
        public readonly int Contact, Power, Speed, Pitching;

        public Player(string name, int contact, int power, int speed, int pitching)
        {
            Name = name; Contact = contact; Power = power; Speed = speed; Pitching = pitching;
        }
    }

    public sealed class Team
    {
        public readonly string Name;
        public readonly Player[] Lineup;
        public readonly Player Pitcher;
        public int Runs, Hits, NextBatter;
        public readonly List<int> RunsByInning = new List<int>();

        public Team(string name, params Player[] lineup)
        {
            Name = name;
            Lineup = lineup;
            Pitcher = lineup[0];
            foreach (var p in lineup)
                if (p.Pitching > Pitcher.Pitching) Pitcher = p;
        }

        public static Team Comets()
        {
            return new Team("Comets",
                new Player("Adam", 7, 6, 6, 5), new Player("Bob", 6, 8, 3, 4),
                new Player("Curtis", 8, 4, 8, 3), new Player("Hank", 6, 9, 3, 2),
                new Player("Jeff", 7, 5, 7, 9), new Player("John", 5, 7, 5, 6),
                new Player("Joseph", 6, 5, 6, 4), new Player("Labron", 8, 8, 7, 3),
                new Player("Marty", 7, 6, 7, 5), new Player("Ralph", 6, 6, 6, 6));
        }

        public static Team Otters()
        {
            return new Team("Otters",
                new Player("Mohamed", 8, 5, 8, 4), new Player("Moochy", 7, 7, 6, 5),
                new Player("Oscar", 6, 8, 4, 3), new Player("Quazi", 7, 6, 9, 9),
                new Player("Sammy", 6, 9, 4, 2), new Player("Tiger", 8, 7, 7, 6),
                new Player("Yousef", 7, 5, 8, 5), new Player("Zack", 6, 7, 5, 4),
                new Player("Ahmed", 6, 6, 6, 6), new Player("Brian", 7, 5, 7, 5));
        }
    }

    public enum PitchType { Fastball, Curveball, Changeup }

    public struct Pitch
    {
        public PitchType Type;
        /// <summary>Where it crosses the plate. The strike zone spans -1..1 on both axes.</summary>
        public float X, Y;
        /// <summary>Seconds from release to plate.</summary>
        public float Flight;
        public bool IsStrike { get { return Math.Abs(X) <= 1f && Math.Abs(Y) <= 1f; } }
    }

    public enum SwingType { Normal, Power, Bunt }

    public struct Swing
    {
        /// <summary>Seconds; negative is early, positive is late.</summary>
        public float TimingError;
        public float AimX, AimY;
        public SwingType Type;
    }

    public enum PlayKind
    {
        Ball, CalledStrike, SwingingStrike, Foul, Walk, Strikeout,
        Single, Double, Triple, HomeRun, FlyOut, GroundOut, DoublePlay
    }

    /// <summary>One runner's trip. Base 0 is the batter's box, 4 is home again.</summary>
    public struct Move
    {
        public Player Runner;
        public int From, To;
        public bool Out;
    }

    public sealed class Play
    {
        public PlayKind Kind;
        public int Runs;
        /// <summary>Landing spot for a batted ball, in metres. Home plate is (0,0), +Z is center field.</summary>
        public float LandX, LandZ, HangTime, ApexHeight;
        public bool InPlay;
        /// <summary>Base a runner tried to steal from, or 0 if nobody did.</summary>
        public int StealFrom;
        public bool Stole;
        /// <summary>A fielder leaps at the wall; Robbed means they caught what would have been a home run.</summary>
        public bool WallLeap, Robbed;
        public bool Bunt;
        public readonly List<Move> Moves = new List<Move>();
        public string Text;
    }

    public sealed partial class Match
    {
        public readonly Team Away, Home;
        public readonly int Innings;
        public int Inning = 1;
        public bool Top = true;
        public int Balls, Strikes, Outs;
        public bool Over { get; private set; }
        /// <summary>Runners on first, second and third.</summary>
        public readonly Player[] Bases = new Player[3];
        readonly Random rng;

        public Match(Team away, Team home, int innings, Random random)
        {
            Away = away; Home = home; Innings = innings; rng = random;
            Away.RunsByInning.Add(0);
        }

        public Team Batting { get { return Top ? Away : Home; } }
        public Team Fielding { get { return Top ? Home : Away; } }
        public Player Batter { get { return Batting.Lineup[Batting.NextBatter % Batting.Lineup.Length]; } }
        public Player Pitcher { get { return Fielding.Pitcher; } }

        float Range(float a, float b) { return a + (float)rng.NextDouble() * (b - a); }

        float Gauss(float sigma)
        {
            double u = 1.0 - rng.NextDouble(), v = rng.NextDouble();
            return (float)(Math.Sqrt(-2 * Math.Log(u)) * Math.Cos(2 * Math.PI * v)) * sigma;
        }

        public Pitch Throw(PitchType type, float aimX, float aimY)
        {
            float wild = 0.34f - Pitcher.Pitching * 0.022f;
            float flight = type == PitchType.Fastball ? 0.95f : type == PitchType.Curveball ? 1.2f : 1.35f;
            flight *= 1.08f - Pitcher.Pitching * 0.014f;
            if (type == PitchType.Curveball) wild *= 1.2f;
            return new Pitch { Type = type, X = aimX + Gauss(wild), Y = aimY + Gauss(wild), Flight = flight };
        }

        public void CpuAim(out PitchType type, out float x, out float y)
        {
            type = (PitchType)rng.Next(3);
            x = Range(-1.35f, 1.35f);
            y = Range(-1.35f, 1.35f);
        }

        /// <summary>Returns the CPU batter's swing, or null to take the pitch.</summary>
        public Swing? CpuSwing(Pitch pitch)
        {
            float edge = Math.Max(Math.Abs(pitch.X), Math.Abs(pitch.Y));
            if (CpuWantsToBunt())
            {
                if (edge > 1.15f) return null;
                return new Swing { Type = SwingType.Bunt, AimX = pitch.X + Gauss(0.4f), AimY = pitch.Y + Gauss(0.4f) };
            }
            double chance = edge <= 0.8f ? 0.72 : edge <= 1f ? 0.55 : edge <= 1.3f ? 0.25 : 0.06;
            if (Strikes == 2 && edge <= 1.15f) chance = Math.Max(chance, 0.85);
            if (rng.NextDouble() >= chance) return null;
            float skill = Batter.Contact;
            float offSpeed = pitch.Type == PitchType.Fastball ? 1f : 1.25f;
            return new Swing
            {
                Type = Batter.Power >= 8 && Strikes < 2 && rng.NextDouble() < 0.4 ? SwingType.Power : SwingType.Normal,
                TimingError = Gauss((0.11f - skill * 0.006f) * offSpeed),
                AimX = pitch.X + Gauss(0.75f - skill * 0.035f),
                AimY = pitch.Y + Gauss(0.75f - skill * 0.035f)
            };
        }

        /// <summary>The base a runner can steal from: the lead runner with an open base ahead. 0 if none.</summary>
        public int StealBase
        {
            get
            {
                if (Bases[1] != null && Bases[2] == null) return 2;
                if (Bases[0] != null && Bases[1] == null) return 1;
                return 0;
            }
        }

        /// <summary>The chance of stealing: fast runners do better, and slow pitches help them.</summary>
        public double StealChance(int from, PitchType type)
        {
            double chance = 0.35 + Bases[from - 1].Speed * 0.055;
            if (type == PitchType.Fastball) chance -= 0.1;
            if (type == PitchType.Changeup) chance += 0.08;
            if (from == 2) chance -= 0.1;
            return Math.Max(0.1, Math.Min(0.95, chance));
        }

        public bool CpuSteals()
        {
            int from = StealBase;
            return from > 0 && Bases[from - 1].Speed >= 7 && rng.NextDouble() < (from == 1 ? 0.2 : 0.08);
        }

        void Steal(Play play, int from, PitchType type)
        {
            var runner = Bases[from - 1];
            bool safe = rng.NextDouble() < StealChance(from, type);
            Bases[from - 1] = null;
            if (safe) Bases[from] = runner;
            else Outs++;
            play.StealFrom = from;
            play.Stole = safe;
            play.Moves.Add(new Move { Runner = runner, From = from, To = from + 1, Out = !safe });
            // Everyone else holds their base.
            for (int other = 1; other <= 3; other++)
                if (other != from && other != from + 1 && Bases[other - 1] != null)
                    play.Moves.Add(new Move { Runner = Bases[other - 1], From = other, To = other });
            string bag = from == 1 ? "second" : "third";
            play.Text += safe ? ". " + runner.Name + " steals " + bag + "!" : ". " + runner.Name + " is caught stealing!";
        }

        public Play Resolve(Pitch pitch, Swing? swing, int stealFrom = 0)
        {
            if (Over) throw new InvalidOperationException("The game is over.");
            var play = new Play();
            var batter = Batter;
            var before = (Player[])Bases.Clone();
            if (swing == null)
            {
                if (pitch.IsStrike) Strike(play, PlayKind.CalledStrike);
                else Ball(play);
            }
            else Contact(play, pitch, swing.Value);
            RecordMoves(play, batter, before);
            // A steal only counts if the pitch was not hit, did not walk the batter and did not end the inning.
            if (stealFrom > 0 && stealFrom == StealBase && !play.InPlay && play.Kind != PlayKind.Walk && Outs < 3)
                Steal(play, stealFrom, pitch.Type);
            CheckHalfOver();
            return play;
        }

        void RecordMoves(Play play, Player batter, Player[] before)
        {
            var kind = play.Kind;
            bool hit = kind == PlayKind.Single || kind == PlayKind.Double || kind == PlayKind.Triple || kind == PlayKind.HomeRun;
            bool fielded = kind == PlayKind.FlyOut || kind == PlayKind.GroundOut || kind == PlayKind.DoublePlay;
            if (!hit && !fielded && kind != PlayKind.Walk) return;
            for (int from = 0; from <= 3; from++)
            {
                var runner = from == 0 ? batter : before[from - 1];
                if (runner == null) continue;
                var move = new Move { Runner = runner, From = from, To = from };
                int now = Array.IndexOf(Bases, runner);
                if (now >= 0) move.To = now + 1;
                else if (hit || kind == PlayKind.Walk) move.To = 4;
                else if (from == 0 || (kind == PlayKind.DoublePlay && from == 1)) { move.To = from + 1; move.Out = true; }
                else if (from == 3 && play.Runs > 0) move.To = 4;
                play.Moves.Add(move);
            }
        }

        void Ball(Play play)
        {
            if (++Balls < 4) { play.Kind = PlayKind.Ball; play.Text = "Ball " + Balls; return; }
            play.Kind = PlayKind.Walk;
            play.Text = Batter.Name + " walks";
            // Only forced runners move.
            if (Bases[0] != null)
            {
                if (Bases[1] != null)
                {
                    if (Bases[2] != null) Score(play);
                    Bases[2] = Bases[1];
                }
                Bases[1] = Bases[0];
            }
            Bases[0] = Batter;
            NextUp();
        }

        void Strike(Play play, PlayKind kind)
        {
            if (++Strikes < 3)
            {
                play.Kind = kind;
                play.Text = (kind == PlayKind.CalledStrike ? "Called strike " : "Swing and a miss, strike ") + Strikes;
                return;
            }
            play.Kind = PlayKind.Strikeout;
            play.Text = Batter.Name + (kind == PlayKind.CalledStrike ? " strikes out looking" : " strikes out swinging");
            Outs++;
            NextUp();
        }

        void Contact(Play play, Pitch pitch, Swing swing)
        {
            if (swing.Type == SwingType.Bunt) { Bunt(play, pitch, swing); return; }
            bool power = swing.Type == SwingType.Power;
            float window = 0.11f + Batter.Contact * 0.006f;
            float reach = 0.7f + Batter.Contact * 0.04f;
            if (power) { window *= 0.7f; reach *= 0.75f; }
            float dx = pitch.X - swing.AimX, dy = pitch.Y - swing.AimY;
            float miss = (float)Math.Sqrt(dx * dx + dy * dy);
            float late = Math.Abs(swing.TimingError);
            if (late > window || miss > reach) { Strike(play, PlayKind.SwingingStrike); return; }

            float quality = (1f - 0.7f * late / window) * (1f - 0.7f * miss / reach);
            float speed = 18f + quality * (20f + Batter.Power * 1.6f) + Range(-3f, 3f);
            if (power) speed += 2f + quality * 5f;
            // Swinging under the ball lifts it, over it drives it into the ground.
            float launch = 14f + dy * 40f + Gauss(11f);
            // Early swings pull a right-handed batter's ball to left field (negative X).
            float spray = swing.TimingError / window * 52f + Gauss(11f);
            BattedBall(play, speed, Math.Max(-20f, Math.Min(70f, launch)), spray);
        }

        static readonly float[,] Fielders =
        {
            { 0f, 17f }, { 19f, 25f }, { 9f, 38f }, { -9f, 38f }, { -19f, 25f },
            { -45f, 70f }, { 0f, 85f }, { 45f, 70f }
        };

        public static float FenceDistance(float sprayDegrees)
        {
            return 112f - Math.Abs(sprayDegrees) * 0.3f;
        }

        public void BattedBall(Play play, float speed, float launch, float spray)
        {
            double rad = launch * Math.PI / 180, dir = spray * Math.PI / 180;
            float distance, hang, apex;
            bool grounder = launch < 10f;
            if (grounder)
            {
                distance = Math.Max(8f, speed * 1.6f);
                hang = distance / Math.Max(12f, speed * 0.75f);
                apex = 0.4f;
            }
            else
            {
                float vy = speed * (float)Math.Sin(rad);
                hang = 2f * vy / 9.81f * 0.93f;
                distance = speed * speed * (float)Math.Sin(2 * rad) / 9.81f * 0.72f;
                apex = vy * vy / 19.62f * 0.85f;
            }
            play.InPlay = true;
            play.HangTime = hang;
            play.ApexHeight = apex;
            play.LandX = distance * (float)Math.Sin(dir);
            play.LandZ = distance * (float)Math.Cos(dir);

            if (Math.Abs(spray) > 45f)
            {
                play.Kind = PlayKind.Foul;
                play.Text = "Foul ball";
                if (Strikes < 2) Strikes++;
                return;
            }

            if (!grounder && distance >= FenceDistance(spray) && launch < 50f)
            {
                // A ball that only just clears the fence can be taken back.
                play.WallLeap = distance - FenceDistance(spray) < 18f;
                if (play.WallLeap && rng.NextDouble() < 0.45)
                {
                    play.Robbed = true;
                    play.Kind = PlayKind.FlyOut;
                    play.Text = Batter.Name + " is robbed of a home run!";
                    Outs++;
                    if (Outs < 3 && Bases[2] != null)
                    {
                        Score(play);
                        Bases[2] = null;
                        play.Text += " (sacrifice fly)";
                    }
                    NextUp();
                    return;
                }
                play.Kind = PlayKind.HomeRun;
                Batting.Hits++;
                for (int i = 0; i < 3; i++)
                    if (Bases[i] != null) { Score(play); Bases[i] = null; }
                Score(play);
                play.Text = play.Runs == 4 ? Batter.Name + " hits a GRAND SLAM!" : Batter.Name + " hits a HOME RUN!";
                NextUp();
                return;
            }

            if (grounder) Grounder(play, speed, spray);
            else FlyBall(play, distance, hang);
        }

        void Grounder(Play play, float speed, float spray)
        {
            // Angle from home to each infield spot; a ball close to one is fielded.
            float gap = 90f;
            foreach (float angle in new[] { 0f, 37f, 13f, -13f, -37f })
                gap = Math.Min(gap, Math.Abs(spray - angle));
            float reach = 14f - speed * 0.15f;
            float beatOut = Batter.Speed * 0.012f;
            if (gap <= reach && rng.NextDouble() > beatOut)
            {
                if (Bases[0] != null && Outs < 2 && rng.NextDouble() < 0.55)
                {
                    play.Kind = PlayKind.DoublePlay;
                    play.Text = "Ground ball... double play!";
                    Outs += 2;
                    Bases[0] = null;
                    if (Outs < 3)
                    {
                        if (Bases[2] != null) { Score(play); Bases[2] = null; }
                        if (Bases[1] != null) { Bases[2] = Bases[1]; Bases[1] = null; }
                    }
                }
                else
                {
                    play.Kind = PlayKind.GroundOut;
                    play.Text = Batter.Name + " grounds out";
                    Outs++;
                    if (Outs < 3)
                    {
                        if (Bases[2] != null) { Score(play); Bases[2] = null; }
                        if (Bases[1] != null) { Bases[2] = Bases[1]; Bases[1] = null; }
                        if (Bases[0] != null) { Bases[1] = Bases[0]; Bases[0] = null; }
                    }
                }
                NextUp();
                return;
            }
            Hit(play, 1);
        }

        void FlyBall(Play play, float distance, float hang)
        {
            float nearest = float.MaxValue;
            for (int i = 0; i < Fielders.GetLength(0); i++)
            {
                float x = Fielders[i, 0] - play.LandX, z = Fielders[i, 1] - play.LandZ;
                nearest = Math.Min(nearest, (float)Math.Sqrt(x * x + z * z));
            }
            float range = 2f + Math.Max(0f, hang - 0.6f) * 5.5f;
            if (nearest <= range)
            {
                play.Kind = PlayKind.FlyOut;
                play.Text = Batter.Name + (distance < 45f ? " pops out" : " flies out");
                Outs++;
                // Sacrifice fly.
                if (Outs < 3 && distance > 70f && Bases[2] != null)
                {
                    Score(play);
                    Bases[2] = null;
                    play.Text += " (sacrifice fly)";
                }
                NextUp();
                return;
            }
            int bases = distance > 92f ? (rng.NextDouble() < Batter.Speed * 0.035 ? 3 : 2)
                      : distance > 72f && rng.NextDouble() < 0.6 ? 2 : 1;
            Hit(play, bases);
        }

        void Hit(Play play, int count)
        {
            play.Kind = count == 1 ? PlayKind.Single : count == 2 ? PlayKind.Double : PlayKind.Triple;
            play.Text = Batter.Name + (count == 1 ? " singles" : count == 2 ? " doubles" : " triples");
            Batting.Hits++;
            for (int i = 2; i >= 0; i--)
            {
                Player runner = Bases[i];
                if (runner == null) continue;
                Bases[i] = null;
                int to = i + count;
                // A fast runner may take an extra base if it is free.
                if (count < 3 && rng.NextDouble() < runner.Speed * 0.05)
                {
                    int extra = to + 1;
                    if (extra >= 3 || Bases[extra] == null) to = extra;
                }
                if (to >= 3) Score(play);
                else Bases[to] = runner;
            }
            Bases[count - 1] = Batter;
            NextUp();
        }

        bool WalkOff { get { return !Top && Inning >= Innings && Home.Runs > Away.Runs; } }

        void Score(Play play)
        {
            // The game ends the moment the winning run scores.
            if (WalkOff) return;
            play.Runs++;
            Batting.Runs++;
            Batting.RunsByInning[Inning - 1]++;
        }

        void NextUp()
        {
            Batting.NextBatter++;
            Balls = Strikes = 0;
        }

        void CheckHalfOver()
        {
            if (WalkOff) { Over = true; return; }
            if (Outs < 3) return;
            Outs = Balls = Strikes = 0;
            Array.Clear(Bases, 0, 3);
            if (Top)
            {
                if (Inning >= Innings && Home.Runs > Away.Runs) { Over = true; return; }
                Top = false;
                Home.RunsByInning.Add(0);
            }
            else
            {
                if (Inning >= Innings && Home.Runs != Away.Runs) { Over = true; return; }
                Top = true;
                Inning++;
                Away.RunsByInning.Add(0);
            }
        }
    }
}
