using Stralau.Gameplay;
using UnityEngine;

namespace Stralau.UI
{
    /// <summary>Immediate-mode HUD: countdown, objective, prompts, notes, keypad, intro and end screens.</summary>
    public class Hud : MonoBehaviour
    {
        GUIStyle big, mid, small, note, prompt, title, center, button;
        Texture2D white;
        bool init;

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
            float W = Screen.width, H = Screen.height;
            var player = gm.Player;

            if (gm.Phase == Phase.Intro)
            {
                Box(new Rect(0, 0, W, H), new Color(0, 0, 0, 0.82f));
                Shadow(new Rect(0, H * 0.08f, W, 80), Story.Title, title, new Color(0.95f, 0.85f, 0.6f));
                var r = new Rect(W * 0.2f, H * 0.22f, W * 0.6f, H * 0.5f);
                Shadow(r, Story.Intro, center, Color.white);
                Shadow(new Rect(0, H * 0.74f, W, 30), "WASD move · Mouse look · Shift sprint · Space jump/swim up · Ctrl dive · E use · F flashlight · Esc pause", small.Clone(TextAnchor.MiddleCenter), new Color(0.8f, 0.8f, 0.8f));
                Shadow(new Rect(0, H * 0.82f, W, 40), "Press ENTER to begin", prompt, new Color(1f, 0.85f, 0.4f));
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

            // location hint
            if (player != null)
            {
                string loc = LocationName(player.transform.position);
                Shadow(new Rect(W - 330, 18, 310, 24), loc, small.Clone(TextAnchor.UpperRight), new Color(0.9f, 0.9f, 0.9f));
                Shadow(new Rect(W - 330, 40, 310, 22), player.Flashlight.enabled ? "flashlight on (F)" : "flashlight off (F)", small.Clone(TextAnchor.UpperRight), new Color(0.7f, 0.7f, 0.7f));
            }

            // marker / compass for outdoor targets
            if (gm.Marker.HasValue && player != null && gm.Phase == Phase.Playing)
                DrawMarker(gm.Marker.Value, gm.MarkerLabel, player.Cam);

            // breath and stamina
            if (player != null && (player.HeadUnderwater || player.Oxygen < 100))
                Bar(new Rect(W / 2 - 150, H - 120, 300, 14), player.Oxygen / 100f, new Color(0.3f, 0.7f, 1f), "AIR");
            if (player != null && (player.Swimming || player.Stamina < 99))
                Bar(new Rect(W / 2 - 150, H - 96, 300, 10), player.Stamina / 100f, new Color(0.9f, 0.8f, 0.3f), "STAMINA");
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

            if (gm.NoteText != null) DrawNote(gm.NoteText, W, H);
            if (gm.KeypadOpen) DrawKeypad(gm, W, H);
            if (gm.Paused && gm.Phase == Phase.Playing)
            {
                Box(new Rect(0, 0, W, H), new Color(0, 0, 0, 0.6f));
                Shadow(new Rect(0, H * 0.4f, W, 60), "PAUSED", title, Color.white);
                Shadow(new Rect(0, H * 0.52f, W, 30), "Esc to resume", prompt, Color.white);
            }

            if (gm.Phase == Phase.Dead || gm.Phase == Phase.Won)
            {
                bool won = gm.Phase == Phase.Won;
                Box(new Rect(0, 0, W, H), won ? new Color(0.02f, 0.06f, 0.1f, 0.85f) : new Color(0.05f, 0f, 0f, 0.85f));
                Shadow(new Rect(0, H * 0.18f, W, 70), won ? "YOU SURVIVED" : "YOU DIED", title, won ? new Color(0.6f, 0.9f, 1f) : new Color(1f, 0.3f, 0.25f));
                var r = new Rect(W * 0.22f, H * 0.32f, W * 0.56f, H * 0.4f);
                Shadow(r, won ? Story.Win : gm.DeathReason, center, Color.white);
                int sec = (int)gm.Elapsed;
                Shadow(new Rect(0, H * 0.74f, W, 30), $"Time: {sec / 60:00}:{sec % 60:00}", prompt, new Color(0.85f, 0.85f, 0.85f));
                Shadow(new Rect(0, H * 0.8f, W, 30), "Press R to try again", prompt, new Color(1f, 0.85f, 0.4f));
            }
        }

        static string LocationName(Vector3 p)
        {
            if (World.Site.InUnderground(p))
            {
                if (p.y < World.Site.LevelY(-1) - 0.5f) return "Alt-Stralau 13 · underground car park (-2)";
                if (p.y < World.Site.GroundY - 0.5f) return "Alt-Stralau 13 · cellar (-1)";
            }
            if (World.Site.InRect(p, World.Site.Hall, 11f) && p.y > World.Site.GroundY - 0.5f)
            {
                int level = Mathf.FloorToInt((p.y - World.Site.GroundY + 0.5f) / World.Site.FloorH);
                if (level <= 0) return "Alt-Stralau 13 · ground floor";
                return $"Alt-Stralau 13 · {level}. floor";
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
            Vector3 sp = cam.WorldToScreenPoint(target + Vector3.up * 3f);
            float W = Screen.width, H = Screen.height;
            float dist = Vector3.Distance(cam.transform.position, target);
            bool behind = sp.z < 0;
            float x = behind ? (sp.x < W / 2 ? W - 40 : 40) : Mathf.Clamp(sp.x, 40, W - 40);
            float y = behind ? H / 2 : Mathf.Clamp(H - sp.y, 110, H - 140);
            Box(new Rect(x - 7, y - 7, 14, 14), new Color(1f, 0.75f, 0.2f, 0.9f));
            Shadow(new Rect(x - 120, y + 10, 240, 22), $"{label} · {dist:0} m", small.Clone(TextAnchor.UpperCenter), new Color(1f, 0.85f, 0.5f));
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
