// Bunting: the bat is held out rather than swung, so only the aim matters.
using System;

namespace Baseball
{
    public sealed partial class Match
    {
        /// <summary>The CPU bunts to move a runner over, mostly with batters who lack power.</summary>
        bool CpuWantsToBunt()
        {
            return (Bases[0] != null || Bases[1] != null) && Outs < 2 && Strikes < 2
                   && Batter.Power <= 6 && rng.NextDouble() < 0.25;
        }

        void Bunt(Play play, Pitch pitch, Swing swing)
        {
            float dx = pitch.X - swing.AimX, dy = pitch.Y - swing.AimY;
            float miss = (float)Math.Sqrt(dx * dx + dy * dy);
            if (miss > 0.8f + Batter.Contact * 0.04f) { Strike(play, PlayKind.SwingingStrike); return; }

            play.Bunt = true;
            play.InPlay = true;
            float distance = Range(8.5f, 14f);
            // A badly met bunt tends to roll foul.
            bool foul = rng.NextDouble() < 0.12 + miss * 0.25;
            float spray = foul ? (rng.Next(2) == 0 ? -1 : 1) * Range(50f, 70f) : Range(-38f, 38f);
            double direction = spray * Math.PI / 180;
            play.LandX = distance * (float)Math.Sin(direction);
            play.LandZ = distance * (float)Math.Cos(direction);
            play.HangTime = 1f;
            play.ApexHeight = 0.3f;

            if (foul)
            {
                // Unlike a swing, a foul bunt with two strikes is a strikeout.
                if (Strikes < 2)
                {
                    Strikes++;
                    play.Kind = PlayKind.Foul;
                    play.Text = "Bunted foul";
                }
                else
                {
                    play.Kind = PlayKind.Strikeout;
                    play.Text = Batter.Name + " bunts foul for strike three";
                    Outs++;
                    NextUp();
                }
                return;
            }

            // Speed is what turns a bunt into a hit.
            if (rng.NextDouble() < Batter.Speed * 0.035 - 0.08)
            {
                Hit(play, 1);
                play.Text = Batter.Name + " beats out a bunt!";
                return;
            }

            play.Kind = PlayKind.GroundOut;
            bool moved = Bases[0] != null || Bases[1] != null || Bases[2] != null;
            Outs++;
            if (Outs < 3)
            {
                if (Bases[2] != null) { Score(play); Bases[2] = null; }
                if (Bases[1] != null) { Bases[2] = Bases[1]; Bases[1] = null; }
                if (Bases[0] != null) { Bases[1] = Bases[0]; Bases[0] = null; }
            }
            play.Text = Batter.Name + (moved && Outs < 3 ? " lays down a sacrifice bunt" : " bunts out");
            NextUp();
        }
    }
}
