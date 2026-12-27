using Stralau.Gameplay;
using UnityEngine;

namespace Stralau.UI
{
    /// <summary>Immediate-mode HUD: countdown, objective, prompts, notes, keypad, intro and end screens.</summary>
    public class Hud : MonoBehaviour
    {
        GUIStyle big, mid, small, note, prompt, title, center, button, choice, option;
        Texture2D white;
        bool init;
        float scale = 1f;

        void Init()
        {
            init = true;
            white = Texture2D.whiteTexture;
            big = new GUIStyle(GUI.skin.label) { fontSize = 44, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            mid = new GUIStyle(GUI.skin.label) { fontSize = 20, wordWrap = true };
            small = new GUIStyle(GUI.skin.label) { fontSize = 15, wordWrap = true };
            note = new GUIStyle(GUI.skin.label) { fontSize = 20, wordWrap = true, alignment = TextAnchor.UpperLeft };
            note.normal.textColor = new Color(0.12f, 0.1f, 0.08f);
            prompt = new GUIStyle(GUI.skin.label) { fontSize = 20, alignment = TextAnchor.MiddleCenter };
            title = new GUIStyle(GUI.skin.label) { fontSize = 54, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            center = new GUIStyle(GUI.skin.label) { fontSize = 19, alignment = TextAnchor.UpperCenter, wordWrap = true };
            button = new GUIStyle(GUI.skin.button) { fontSize = 26, fontStyle = FontStyle.Bold };
            choice = new GUIStyle(GUI.skin.button) { fontSize = 21, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            option = new GUIStyle(GUI.skin.button) { fontSize = 17, alignment = TextAnchor.MiddleLeft, wordWrap = true };
            option.padding = new RectOffset(14, 10, 4, 4);
        }

        void Box(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, white);
            GUI.color = old;
        }

        void Shadow(Rect r, string text, GUIStyle s, Color c)
        {
            var old = s.normal.textColor;
            s.normal.textColor = new Color(0, 0, 0, 0.8f);
            GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), text, s);
            s.normal.textColor = c;
            GUI.Label(r, text, s);
            s.normal.textColor = old;
        }

        void OnGUI()
        {
            if (!init) Init();
            var gm = GameManager.I;
            if (gm == null) return;
            // lay everything out on a virtual 1600×900 canvas and scale it to the real screen,
            // so text and panels keep their proportions in a window and in fullscreen / Retina
            scale = Mathf.Max(0.5f, Mathf.Min(Screen.width / 1600f, Screen.height / 900f));
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
            float W = Screen.width / scale, H = Screen.height / scale;
            var player = gm.Player;

            if (gm.Phase == Phase.Intro)
            {
                Box(new Rect(0, 0, W, H * 0.5f), new Color(0, 0, 0, 0.78f));
                Box(new Rect(0, H * 0.5f, W, H * 0.5f), new Color(0, 0, 0, 0.25f));
                Shadow(new Rect(0, H * 0.03f, W, 70), Story.Title, title, new Color(0.95f, 0.85f, 0.6f));
                Shadow(new Rect(W * 0.16f, H * 0.12f, W * 0.68f, H * 0.36f), Story.Intro, center, Color.white);
                Shadow(new Rect(0, H * 0.66f, W, 30), "Who are you playing? The other one stays at your side and helps.", prompt, new Color(1f, 0.85f, 0.4f));
                var bm = new Rect(W * 0.5f - 330, H * 0.72f, 310, 70);
                var ba = new Rect(W * 0.5f + 20, H * 0.72f, 310, 70);
                if (GUI.Button(bm, "[1]  MARCUS\n38 · from Brazil", choice)) gm.StartGame(true);
                if (GUI.Button(ba, "[2]  AVGU\n34 · from Israel", choice)) gm.StartGame(false);
                Shadow(new Rect(0, H * 0.86f, W, 30), "WASD move · Mouse look · Shift (hold) or Tab (toggle) run · Space jump/swim up · Ctrl dive · E use/talk · 1-9 answer · F flashlight · V first/third person · Esc pause / restart", small.Clone(TextAnchor.MiddleCenter), new Color(0.85f, 0.85f, 0.85f));
                return;
            }

            // underwater tint
            if (player != null && player.HeadUnderwater) Box(new Rect(0, 0, W, H), new Color(0.05f, 0.18f, 0.15f, 0.55f));
            if (player != null && player.Health < 60) Box(new Rect(0, 0, W, H), new Color(0.5f, 0f, 0f, (60 - player.Health) / 60f * 0.4f));

            // countdown
            float rem = gm.Remaining;
            int m = (int)(rem / 60), s = (int)(rem % 60);
            var timeCol = rem < 120 ? (Time.time % 1f < 0.5f ? new Color(1f, 0.2f, 0.15f) : Color.white) : rem < 300 ? new Color(1f, 0.6f, 0.2f) : Color.white;
            Box(new Rect(W / 2 - 110, 12, 220, 62), new Color(0, 0, 0, 0.45f));
            Shadow(new Rect(W / 2 - 110, 12, 220, 62), $"{m:00}:{s:00}", big, timeCol);
            Shadow(new Rect(W / 2 - 160, 72, 320, 22), gm.TimeScale > 1 ? "until the wave · FAST-FORWARD x15 (F9)" : "until the wave", small.Clone(TextAnchor.MiddleCenter), new Color(0.85f, 0.85f, 0.85f));
            // the football challenge on the Sportplatz: the scoreboard under the clock
            var fb = Gameplay.Football.I;
            if (fb != null && fb.Challenge)
            {
                GUI.color = new Color(0, 0, 0, 0.55f);
                GUI.DrawTexture(new Rect(W / 2 - 150, 98, 300, 46), Texture2D.whiteTexture);
                GUI.color = Color.white;
                Shadow(new Rect(W / 2 - 150, 98, 300, 28), $"YOU  {fb.Score[0]} : {fb.Score[1]}  KIDS", small.Clone(TextAnchor.MiddleCenter), new Color(1f, 0.95f, 0.6f));
                Shadow(new Rect(W / 2 - 150, 122, 300, 20), $"first to {Gameplay.Football.FirstTo} · [E] at the ball: shoot", small.Clone(TextAnchor.MiddleCenter), new Color(0.85f, 0.85f, 0.85f));
            }

            // objective
            if (!string.IsNullOrEmpty(gm.Objective))
            {
                Box(new Rect(14, 14, 430, 98), new Color(0, 0, 0, 0.4f));
                Shadow(new Rect(24, 18, 410, 24), "OBJECTIVE", small, new Color(1f, 0.8f, 0.35f));
                Shadow(new Rect(24, 40, 410, 70), gm.Objective, small, Color.white);
            }

            // inventory
            float iy = 122;
            foreach (var name in gm.ItemNames)
            {
                Shadow(new Rect(24, iy, 400, 22), "• " + name, small, new Color(0.8f, 0.95f, 0.8f));
                iy += 20;
            }
            // drinks and snacks from the EDEKA
            foreach (var line in Gameplay.Groceries.HudLines())
            {
                Shadow(new Rect(24, iy, 420, 22), "• " + line, small, new Color(1f, 0.88f, 0.45f));
                iy += 20;
            }
            if (Gameplay.Groceries.BagCount > 0) { Shadow(new Rect(24, iy, 420, 22), "[G] drink / eat · [X] next", small, new Color(0.75f, 0.75f, 0.75f)); iy += 20; }

            // location hint
            if (player != null)
            {
                string loc = LocationName(player.transform.position);
                Shadow(new Rect(W - 330, 18, 310, 24), loc, small.Clone(TextAnchor.UpperRight), new Color(0.9f, 0.9f, 0.9f));
                Shadow(new Rect(W - 330, 40, 310, 22), player.Flashlight.enabled ? "flashlight on (F)" : "flashlight off (F)", small.Clone(TextAnchor.UpperRight), new Color(0.7f, 0.7f, 0.7f));
                string ride = player.Riding ? "on the bike · [B] get off, it stays here" : player.DrivingBus != null ? "driving · [E] or [B] get out anywhere"
                    : player.InBoat ? "on the water · [B] get off at a shore or jetty" : player.Dancing ? "dancing · [N] or move to stop" : player.CanDance ? "[N] dance" : "";
                if (ride.Length > 0) Shadow(new Rect(W - 430, 84, 410, 22), ride, small.Clone(TextAnchor.UpperRight), new Color(1f, 0.85f, 0.4f));
                int neighbours = 0; bool partner = false;
                foreach (var f in gm.Followers) { if (f.Companion) partner = true; else neighbours++; }
                string with = (partner ? gm.CompanionName : "") + (neighbours > 0 ? (partner ? " + " : "") + $"{neighbours} neighbour{(neighbours > 1 ? "s" : "")}" : "");
                Shadow(new Rect(W - 380, 62, 360, 22), with.Length > 0 ? "With you: " + with : (gm.Companion != null && gm.Companion.State == Characters.NpcState.Wait ? gm.CompanionName + " is waiting for you" : "Alone"),
                       small.Clone(TextAnchor.UpperRight), new Color(0.75f, 0.95f, 0.8f));
            }

            // marker / compass for outdoor targets
            if (gm.Marker.HasValue && player != null && gm.Phase == Phase.Playing)
                DrawMarker(gm.Marker.Value, gm.MarkerLabel, player.Cam);

            // breath and stamina
            if (player != null && (player.HeadUnderwater || player.Oxygen < 100))
                Bar(new Rect(W / 2 - 150, H - 120, 300, 14), player.Oxygen / 100f, new Color(0.3f, 0.7f, 1f), "AIR");
            if (player != null && (player.Swimming || player.Stamina < 99))
                Bar(new Rect(W / 2 - 150, H - 96, 300, 10), player.Stamina / 100f, new Color(0.9f, 0.8f, 0.3f), "STAMINA");
            if (player != null && (player.Running || player.RunToggle))
                Shadow(new Rect(W / 2 - 150, H - 120, 300, 20), player.RunToggle ? "RUNNING (Tab to walk)" : "RUNNING", small.Clone(TextAnchor.MiddleCenter), new Color(1f, 0.85f, 0.4f));
            if (player != null && player.Health < 100)
                Bar(new Rect(W / 2 - 150, H - 78, 300, 10), player.Health / 100f, new Color(0.9f, 0.25f, 0.2f), "HEALTH");

            // radio subtitles
            if (!string.IsNullOrEmpty(gm.Subtitle))
            {
                var r = new Rect(W * 0.18f, H - 200, W * 0.64f, 70);
                Box(r, new Color(0, 0, 0, 0.5f));
                Shadow(new Rect(r.x + 12, r.y + 6, r.width - 24, r.height - 12), gm.Subtitle, mid, new Color(0.95f, 0.95f, 0.8f));
            }

            // toasts
            float ty = H * 0.3f;
            foreach (var t in gm.Toasts)
            {
                Shadow(new Rect(0, ty, W, 26), t.text, prompt, new Color(1f, 0.92f, 0.7f));
                ty += 28;
            }

            // crosshair + interaction prompt
            if (gm.Phase == Phase.Playing && !gm.Modal)
            {
                Box(new Rect(W / 2 - 2, H / 2 - 2, 4, 4), new Color(1, 1, 1, 0.7f));
                if (player != null && player.Focus != null)
                    Shadow(new Rect(0, H / 2 + 30, W, 30), "[E]  " + player.Focus.Prompt(), prompt, new Color(1f, 0.9f, 0.5f));
            }

            if (gm.Talking != null) DrawDialogue(gm, W, H);
            if (gm.NoteText != null) DrawNote(gm.NoteText, W, H);
            if (gm.KeypadOpen) DrawKeypad(gm, W, H);
            if (gm.Paused && gm.Phase == Phase.Playing && MapView.Open) MapView.Draw(gm, W, H);
            else if (gm.Paused && gm.Phase == Phase.Playing)
            {
                MapView.Open = false;
                Box(new Rect(0, 0, W, H), new Color(0, 0, 0, 0.6f));
                Shadow(new Rect(0, H * 0.34f, W, 60), "PAUSED", title, Color.white);
                if (GUI.Button(new Rect(W * 0.5f - 330, H * 0.47f, 310, 70), "RESUME\nEsc", choice)) gm.Paused = false;
                if (GUI.Button(new Rect(W * 0.5f + 20, H * 0.47f, 310, 70), "RESTART\nR · back to the start", choice)) gm.Restart();
                if (GUI.Button(new Rect(W * 0.5f - 200, H * 0.47f + 90, 400, 60), "GRAPHICS: " + Performance.Current.ToString().ToUpper() + "\nG · Low / Medium / High", choice))
                    Performance.Cycle();
                if (GUI.Button(new Rect(W * 0.5f - 200, H * 0.47f + 165, 400, 60), "MAP\nM · streets, buildings, shops", choice)) MapView.Open = true;
            }

            if (gm.Phase == Phase.Dead || gm.Phase == Phase.Won)
            {
                bool won = gm.Phase == Phase.Won;
                float textA = 1f;
                if (!won && gm.CaughtByWave) textA = WaveEnd.Draw(W, H, Time.unscaledTime - gm.DiedAt);
                else Box(new Rect(0, 0, W, H), won ? new Color(0.02f, 0.06f, 0.1f, 0.85f) : new Color(0.03f, 0.04f, 0.08f, 0.85f));
                if (textA <= 0f) return;
                if (textA < 1f) Box(new Rect(W * 0.15f, H * 0.12f, W * 0.7f, H * 0.76f), new Color(0.01f, 0.05f, 0.1f, 0.55f * textA));
                else if (!won && gm.CaughtByWave) Box(new Rect(W * 0.15f, H * 0.12f, W * 0.7f, H * 0.76f), new Color(0.01f, 0.05f, 0.1f, 0.55f));
                var oldC = GUI.color; GUI.color = new Color(1, 1, 1, textA);
                string head = won ? "YOU SURVIVED" : gm.CaughtByWave ? "WE LOST · THE FLOOD TOOK YOU" : "YOU DIDN'T MAKE IT";
                Shadow(new Rect(0, H * 0.18f, W, 70), head, title, won ? new Color(0.6f, 0.9f, 1f) : new Color(0.75f, 0.88f, 1f));
                var r = new Rect(W * 0.22f, H * 0.32f, W * 0.56f, H * 0.4f);
                Shadow(r, won ? Story.Win(gm.SavedNeighbours, gm.TotalNeighbours, gm.SavedDogs, gm.PartnerSaved, gm.CompanionName) : gm.DeathReason, center, Color.white);
                int sec = (int)gm.Elapsed;
                Shadow(new Rect(0, H * 0.74f, W, 30), $"Time: {sec / 60:00}:{sec % 60:00}", prompt, new Color(0.85f, 0.85f, 0.85f));
                if (GUI.Button(new Rect(W * 0.5f - 155, H * 0.8f, 310, 60), "TRY AGAIN  [R]", choice)) gm.Restart();
                GUI.color = oldC;
            }
        }

        static string LocationName(Vector3 p)
        {
            int house = World.Site.HouseAt(p, 0.5f);
            int level = World.Site.LevelAt(p.y);
            if (World.Site.InUnderground(p) && p.y < World.Site.GroundY - 0.6f)
            {
                if (level <= -2 || house < 0) return "Tiefgarage (-2) · Alt-Stralau 13–15";
                return $"Alt-Stralau {World.Site.Houses[house].number} · Keller (-1)";
            }
            if (house >= 0 && p.y > World.Site.GroundY - 0.5f && p.y < World.Site.LevelY(World.Site.Roof) + 3.5f)
            {
                string n = $"Alt-Stralau {World.Site.Houses[house].number}";
                if (level >= World.Site.Roof) return n + " · roof";
                return n + " · " + World.Site.FloorName(level);
            }
            return "Stralau peninsula, Berlin-Friedrichshain";
        }

        void Bar(Rect r, float v, Color c, string label)
        {
            Box(r, new Color(0, 0, 0, 0.5f));
            Box(new Rect(r.x, r.y, r.width * Mathf.Clamp01(v), r.height), c);
            Shadow(new Rect(r.x - 90, r.y - 5, 84, 22), label, small.Clone(TextAnchor.MiddleRight), Color.white);
        }

        void DrawMarker(Vector3 target, string label, Camera cam)
        {
            Vector3 sp = cam.WorldToScreenPoint(target + Vector3.up * 3f) / scale;
            float W = Screen.width / scale, H = Screen.height / scale;
            float dist = Vector3.Distance(cam.transform.position, target);
            bool behind = sp.z < 0;
            float x = behind ? (sp.x < W / 2 ? W - 40 : 40) : Mathf.Clamp(sp.x, 40, W - 40);
            float y = behind ? H / 2 : Mathf.Clamp(H - sp.y, 110, H - 140);
            Box(new Rect(x - 7, y - 7, 14, 14), new Color(1f, 0.75f, 0.2f, 0.9f));
            Shadow(new Rect(x - 120, y + 10, 240, 22), $"{label} · {dist:0} m", small.Clone(TextAnchor.UpperCenter), new Color(1f, 0.85f, 0.5f));
        }

        void DrawDialogue(GameManager gm, float W, float H)
        {
            var npc = gm.Talking;
            var opts = gm.DialogueOptions;
            float h = 150 + (opts.Count + 1) * 40;
            var r = new Rect(W * 0.17f, H - h - 20, W * 0.66f, h);
            Box(r, new Color(0.04f, 0.05f, 0.07f, 0.88f));
            Shadow(new Rect(r.x + 20, r.y + 10, r.width - 40, 26), npc.Title, small, new Color(1f, 0.8f, 0.35f));
            Shadow(new Rect(r.x + 20, r.y + 34, r.width - 40, 110), gm.DialogueText, mid, Color.white);
            for (int i = 0; i <= opts.Count; i++)
            {
                string t = i < opts.Count ? opts[i].Text : "Bye.";
                if (GUI.Button(new Rect(r.x + 20, r.y + 146 + i * 40, r.width - 40, 36), $"{i + 1}.  {t}", option)) gm.ChooseOption(i);
            }
        }

        void DrawNote(string text, float W, float H)
        {
            var r = new Rect(W / 2 - 330, H / 2 - 230, 660, 460);
            Box(new Rect(0, 0, W, H), new Color(0, 0, 0, 0.5f));
            Box(r, new Color(0.95f, 0.93f, 0.86f, 0.98f));
            GUI.Label(new Rect(r.x + 32, r.y + 28, r.width - 64, r.height - 70), text, note);
            var hint = small.Clone(TextAnchor.MiddleCenter);
            hint.normal.textColor = new Color(0.3f, 0.3f, 0.3f);
            GUI.Label(new Rect(r.x, r.yMax - 36, r.width, 26), "[E] / [Esc] close", hint);
        }

        void DrawKeypad(GameManager gm, float W, float H)
        {
            var r = new Rect(W / 2 - 150, H / 2 - 210, 300, 420);
            Box(new Rect(0, 0, W, H), new Color(0, 0, 0, 0.5f));
            Box(r, new Color(0.15f, 0.15f, 0.16f, 0.97f));
            Shadow(new Rect(r.x, r.y + 12, r.width, 26), "COMBINATION PADLOCK", small.Clone(TextAnchor.MiddleCenter), new Color(1f, 0.85f, 0.2f));
            string shown = gm.KeypadEntry.PadRight(4, '_');
            Shadow(new Rect(r.x, r.y + 40, r.width, 60), string.Join(" ", shown.ToCharArray()), big, Color.white);
            string[] keys = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "<", "0", "OK" };
            for (int i = 0; i < keys.Length; i++)
            {
                int cx = i % 3, cy = i / 3;
                var b = new Rect(r.x + 30 + cx * 82, r.y + 115 + cy * 66, 74, 58);
                if (GUI.Button(b, keys[i], button)) gm.KeypadPress(keys[i]);
            }
            Shadow(new Rect(r.x, r.yMax - 32, r.width, 24), "type digits · Enter · Esc to cancel", small.Clone(TextAnchor.MiddleCenter), new Color(0.7f, 0.7f, 0.7f));
        }
    }

    static class GuiStyleExt
    {
        public static GUIStyle Clone(this GUIStyle s, TextAnchor a) => new GUIStyle(s) { alignment = a };
    }
}
