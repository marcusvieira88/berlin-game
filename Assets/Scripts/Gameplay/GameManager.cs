using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Stralau.Gameplay
{
    public enum Phase { Intro, Playing, Won, Dead }

    /// <summary>Clock, story state, objectives and modal UI state.</summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager I { get; private set; }

        public const float Duration = 30f * 60f;     // the wave hits Alt-Stralau 13 at 30:00
        public Phase Phase { get; private set; } = Phase.Intro;
        public float Elapsed { get; private set; }
        public float Remaining => Mathf.Max(0, Duration - Elapsed);
        public bool Paused { get; set; }
        public float TimeScale { get; private set; } = 1f;   // F9 debug fast-forward

        public string Objective { get; private set; } = "";
        public Vector3? Marker { get; private set; }
        public string MarkerLabel { get; private set; }
        public string DeathReason { get; private set; }

        public string NoteText { get; private set; }
        public bool KeypadOpen { get; private set; }
        public string KeypadEntry { get; set; } = "";
        Action<string> keypadSubmit;

        public string Subtitle { get; private set; }
        float subtitleUntil;
        readonly List<(string text, float until)> toasts = new List<(string, float)>();
        public IReadOnlyList<(string text, float until)> Toasts => toasts;

        readonly HashSet<string> items = new HashSet<string>();
        readonly Dictionary<string, string> itemNames = new Dictionary<string, string>();
        readonly HashSet<string> flags = new HashSet<string>();
        public IEnumerable<string> ItemNames => itemNames.Values;
        int radioIndex;

        public Player.PlayerController Player;
        public FloodController Flood;
        public Wave Wave;
        public Vector3 RescuePoint;
        public Vector3 BoatPoint;

        void Awake()
        {
            I = this;
        }

        public bool Modal => NoteText != null || KeypadOpen || Paused || Phase != Phase.Playing;

        void Update()
        {
            Cursor.lockState = Modal ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = Modal;

            if (Phase == Phase.Intro)
            {
                if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space))
                    StartGame();
                return;
            }
            if (Phase != Phase.Playing)
            {
                if (Input.GetKeyDown(KeyCode.R)) SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
                return;
            }

            if (NoteText != null && (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Return)))
            {
                NoteText = null;
                return;
            }
            if (KeypadOpen) { KeypadInput(); return; }
            if (Input.GetKeyDown(KeyCode.Escape)) Paused = !Paused;
            if (Input.GetKeyDown(KeyCode.F9)) TimeScale = TimeScale > 1f ? 1f : 15f;
            if (Paused) return;

            Elapsed += Time.deltaTime * TimeScale;

            while (radioIndex < Story.Radio.Length && Elapsed >= Story.Radio[radioIndex].time)
            {
                Say(Story.Radio[radioIndex].text, 11f);
                radioIndex++;
            }
            if (Time.time > subtitleUntil) Subtitle = null;
            toasts.RemoveAll(t => Time.time > t.until);
        }

        /// <summary>Only for automated captures/tests.</summary>
        public void DebugSetElapsed(float t) => Elapsed = t;

        public void StartGame()
        {
            Phase = Phase.Playing;
            Elapsed = 0;
            SetObjective("Listen to the radio. Then check the phone on the kitchen counter.");
        }

        // ------------------------------------------------------------------ helpers used by the world
        public void Toast(string text, float seconds = 3.5f)
        {
            toasts.Add((text, Time.time + seconds));
            if (toasts.Count > 4) toasts.RemoveAt(0);
        }

        public void Say(string text, float seconds) { Subtitle = text; subtitleUntil = Time.time + seconds; }
        public void ShowNote(string text) { NoteText = text; }
        public void CloseNote() { NoteText = null; }

        public void SetObjective(string text, Vector3? marker = null, string markerLabel = null)
        {
            if (Objective != text && Phase == Phase.Playing && !string.IsNullOrEmpty(Objective)) Toast("New objective");
            Objective = text;
            Marker = marker;
            MarkerLabel = markerLabel;
        }

        public void Give(string id, string displayName)
        {
            if (items.Add(id))
            {
                itemNames[id] = displayName;
                Toast("Picked up: " + displayName);
                Audio.Sfx.Play(Audio.Sfx.Pickup, Player ? Player.transform.position : Vector3.zero, 0.7f);
            }
        }

        public bool Has(string id) => items.Contains(id);
        public void Flag(string f) => flags.Add(f);
        public bool Is(string f) => flags.Contains(f);

        public void OpenKeypad(Action<string> onSubmit)
        {
            KeypadOpen = true;
            KeypadEntry = "";
            keypadSubmit = onSubmit;
        }

        public void CloseKeypad() { KeypadOpen = false; keypadSubmit = null; }

        void KeypadInput()
        {
            if (Input.GetKeyDown(KeyCode.Escape)) { CloseKeypad(); return; }
            foreach (char c in Input.inputString)
            {
                if (char.IsDigit(c) && KeypadEntry.Length < 4) { KeypadEntry += c; Audio.Sfx.Play(Audio.Sfx.Beep, Player.transform.position, 0.5f); }
                else if (c == '\b' && KeypadEntry.Length > 0) KeypadEntry = KeypadEntry.Substring(0, KeypadEntry.Length - 1);
                else if ((c == '\n' || c == '\r') && KeypadEntry.Length == 4) SubmitKeypad();
            }
        }

        public void KeypadPress(string s)
        {
            if (s == "<") { if (KeypadEntry.Length > 0) KeypadEntry = KeypadEntry.Substring(0, KeypadEntry.Length - 1); }
            else if (s == "OK") { if (KeypadEntry.Length == 4) SubmitKeypad(); }
            else if (KeypadEntry.Length < 4) KeypadEntry += s;
            Audio.Sfx.Play(Audio.Sfx.Beep, Player.transform.position, 0.5f);
        }

        void SubmitKeypad()
        {
            var cb = keypadSubmit;
            string entry = KeypadEntry;
            KeypadEntry = "";
            cb?.Invoke(entry);
        }

        // ------------------------------------------------------------------ story progression
        public void UpdateCodeObjective()
        {
            if (Has("boatkey")) return;
            string a = Is("space") ? "14" : "??";
            string b = Is("year") ? "87" : "??";
            SetObjective($"Find the padlock code for cellar compartment 9 (level -1).\n" +
                         $"Parking space no. (garage, level -2) + boat's build year → code: {a}{b}");
        }

        public void Die(string reason)
        {
            if (Phase != Phase.Playing) return;
            Phase = Phase.Dead;
            DeathReason = reason;
            NoteText = null;
            KeypadOpen = false;
        }

        public void Win()
        {
            if (Phase != Phase.Playing) return;
            Phase = Phase.Won;
            NoteText = null;
        }
    }
}
