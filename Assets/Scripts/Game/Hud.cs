// Menu, scoreboard and player cards, drawn with Unity's immediate mode GUI.
using System.Collections.Generic;
using UnityEngine;

namespace Baseball
{
    public partial class BaseballGame
    {
        readonly Dictionary<string, Texture2D> portraits = new Dictionary<string, Texture2D>();
        GUIStyle label, big, button;
        const float Height = 720f;

        Texture2D Portrait(Player p)
        {
            Texture2D tex;
            if (!portraits.TryGetValue(p.Name, out tex))
                portraits[p.Name] = tex = Resources.Load<Texture2D>("Portraits/" + p.Name);
            return tex;
        }

        static void Panel(Rect r, float alpha = 0.72f)
        {
            var old = GUI.color;
            GUI.color = new Color(0.03f, 0.05f, 0.09f, alpha);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        void Text(Rect r, string s, int size, TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            label.fontSize = size;
            label.alignment = anchor;
            GUI.Label(r, s, label);
        }

        void OnGUI()
        {
            if (label == null)
            {
                label = new GUIStyle(GUI.skin.label) { richText = true, wordWrap = false };
                label.normal.textColor = Color.white;
                big = new GUIStyle(label) { alignment = TextAnchor.MiddleCenter, fontSize = 34, fontStyle = FontStyle.Bold };
                button = new GUIStyle(GUI.skin.button) { fontSize = 22 };
            }

            float scale = Screen.height / Height;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float width = Screen.width / scale;

            if (phase == Phase.Menu) { DrawMenu(width); return; }

            DrawScoreboard(width);
            DrawCard(new Rect(16, Height - 236, 190, 220), match.Batter, "AT BAT - " + match.Batting.Name,
                     "CON " + match.Batter.Contact + "  POW " + match.Batter.Power + "  SPD " + match.Batter.Speed);
            DrawCard(new Rect(width - 206, Height - 236, 190, 220), match.Pitcher, "PITCHING - " + match.Fielding.Name,
                     "PIT " + match.Pitcher.Pitching);

            if (phase == Phase.WalkUp)
            {
                Panel(new Rect(width / 2 - 250, Height - 130, 500, 60));
                GUI.Label(new Rect(width / 2 - 250, Height - 126, 500, 52), message, big);
            }
            else if (message.Length > 0 && phase != Phase.GameOver)
            {
                Panel(new Rect(width / 2 - 360, 140, 720, 80));
                GUI.Label(new Rect(width / 2 - 360, 142, 720, 50), message, big);
                Text(new Rect(width / 2 - 360, 186, 720, 30), detail, 18, TextAnchor.MiddleCenter);
            }

            if (HumanBats && match.StealBase > 0 && (phase == Phase.Ready || phase == Phase.Pitching))
            {
                var tip = new Rect(width / 2 - 200, Height - 94, 400, 34);
                Panel(tip);
                string bag = match.StealBase == 1 ? "second" : "third";
                Text(tip, stealSent ? "Runner will steal " + bag + "  (R: cancel)" : "R: steal " + bag, 17, TextAnchor.MiddleCenter);
            }

            var help = new Rect(width / 2 - 390, Height - 52, 780, 36);
            Panel(help);
            string hint = mode == Mode.Watch ? "CPU vs CPU  -  Esc: menu"
                : HumanBats ? (bunting ? "BUNTING: aim the bat at the ball    B: pull back    Esc: menu"
                    : "Swing: Space / click    Power: E / right click    Bunt: B    Esc: menu")
                : "1 Fastball  2 Curve  3 Changeup [" + pitchType + "]    Aim: mouse / arrows    Throw: Space or click";
            Text(help, hint + (sound.Muted ? "    M: sound on" : "    M: mute"), 15, TextAnchor.MiddleCenter);

            if (phase == Phase.GameOver) DrawGameOver(width);
        }

        void DrawCard(Rect r, Player p, string heading, string ratings)
        {
            Panel(r);
            Text(new Rect(r.x + 8, r.y + 4, r.width - 16, 22), heading, 14);
            var tex = Portrait(p);
            if (tex != null) GUI.DrawTexture(new Rect(r.x + 35, r.y + 30, 120, 138), tex, ScaleMode.ScaleToFit);
            Text(new Rect(r.x, r.y + 170, r.width, 26), "<b>" + p.Name + "</b>", 20, TextAnchor.MiddleCenter);
            Text(new Rect(r.x, r.y + 194, r.width, 22), ratings, 14, TextAnchor.MiddleCenter);
        }

        void DrawScoreboard(float width)
        {
            int columns = Mathf.Max(match.Innings, match.Inning);
            float w = 130 + columns * 30 + 90;
            float x = width / 2 - (w + 210) / 2, y = 12;
            Panel(new Rect(x, y, w + 210, 100));

            for (int i = 0; i < columns; i++)
                Text(new Rect(x + 130 + i * 30, y + 6, 30, 24), (i + 1).ToString(), 15, TextAnchor.MiddleCenter);
            Text(new Rect(x + 130 + columns * 30 + 8, y + 6, 36, 24), "R", 15, TextAnchor.MiddleCenter);
            Text(new Rect(x + 130 + columns * 30 + 46, y + 6, 36, 24), "H", 15, TextAnchor.MiddleCenter);

            Team[] teams = { match.Away, match.Home };
            for (int t = 0; t < 2; t++)
            {
                float row = y + 34 + t * 30;
                bool up = teams[t] == match.Batting;
                Text(new Rect(x + 10, row, 120, 26), (up ? "> " : "   ") + teams[t].Name, 18);
                for (int i = 0; i < teams[t].RunsByInning.Count && i < columns; i++)
                    Text(new Rect(x + 130 + i * 30, row, 30, 26), teams[t].RunsByInning[i].ToString(), 17, TextAnchor.MiddleCenter);
                Text(new Rect(x + 130 + columns * 30 + 8, row, 36, 26), "<b>" + teams[t].Runs + "</b>", 19, TextAnchor.MiddleCenter);
                Text(new Rect(x + 130 + columns * 30 + 46, row, 36, 26), teams[t].Hits.ToString(), 17, TextAnchor.MiddleCenter);
            }

            float s = x + w + 14;
            Text(new Rect(s, y + 8, 190, 24), (match.Top ? "Top " : "Bottom ") + match.Inning, 18);
            Text(new Rect(s, y + 38, 190, 24), "Balls " + match.Balls + "   Strikes " + match.Strikes, 18);
            Text(new Rect(s, y + 68, 190, 24), "Outs " + match.Outs, 18);
        }

        void DrawMenu(float width)
        {
            float x = width / 2 - 250;
            Panel(new Rect(x, 90, 500, 540), 0.85f);
            GUI.Label(new Rect(x, 105, 500, 60), "SANDLOT BASEBALL", big);
            Text(new Rect(x, 165, 500, 26), "Comets (away)  vs  Otters (home)", 18, TextAnchor.MiddleCenter);

            Text(new Rect(x, 215, 500, 26), "Innings", 18, TextAnchor.MiddleCenter);
            int[] choices = { 3, 6, 9 };
            for (int i = 0; i < 3; i++)
                if (GUI.Button(new Rect(x + 90 + i * 110, 245, 100, 40),
                               innings == choices[i] ? "[ " + choices[i] + " ]" : choices[i].ToString(), button))
                    innings = choices[i];

            if (GUI.Button(new Rect(x + 90, 320, 320, 52), "Play as Otters (home)", button)) { mode = Mode.PlayHome; StartMatch(); }
            if (GUI.Button(new Rect(x + 90, 385, 320, 52), "Play as Comets (away)", button)) { mode = Mode.PlayAway; StartMatch(); }
            if (GUI.Button(new Rect(x + 90, 450, 320, 52), "Watch CPU vs CPU", button)) { mode = Mode.Watch; StartMatch(); }
            if (GUI.Button(new Rect(x + 90, 540, 320, 44), "Quit", button)) Application.Quit();
        }

        void DrawGameOver(float width)
        {
            float x = width / 2 - 240;
            Panel(new Rect(x, 240, 480, 220), 0.92f);
            var winner = match.Away.Runs > match.Home.Runs ? match.Away : match.Home;
            GUI.Label(new Rect(x, 255, 480, 60), winner.Name + " win!", big);
            Text(new Rect(x, 318, 480, 30), match.Away.Name + " " + match.Away.Runs + "  -  " + match.Home.Runs + " " + match.Home.Name,
                 22, TextAnchor.MiddleCenter);
            if (GUI.Button(new Rect(x + 40, 380, 190, 50), "Play again", button)) StartMatch();
            if (GUI.Button(new Rect(x + 250, 380, 190, 50), "Menu", button)) phase = Phase.Menu;
        }
    }
}
