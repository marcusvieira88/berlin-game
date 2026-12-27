using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Stralau.Characters;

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
        /// <summary>True when the wave ended the game (the end screen then shows the flood), and when it happened (unscaled time).</summary>
        public bool CaughtByWave { get; private set; }
        public float DiedAt { get; private set; }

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

        // protagonists
        public bool PlayingMarcus { get; private set; } = true;
        public string PlayerName => PlayingMarcus ? "Marcus" : "Avgu";
        public string CompanionName => PlayingMarcus ? "Avgu" : "Marcus";
        public Npc Companion;
        public event Action<bool> OnChoose;     // true = Marcus

        // dialogue
        public Npc Talking { get; private set; }
        public string DialogueText { get; private set; }
        public bool NpcSpeaking => Talking != null && Time.time < speakUntil;
        float speakUntil;
        readonly List<DialogueOption> visibleOptions = new List<DialogueOption>();
        public IReadOnlyList<DialogueOption> DialogueOptions => visibleOptions;

        // people with you / saved
        readonly List<Npc> followers = new List<Npc>();
        public int FollowerCount => followers.Count;
        public IReadOnlyList<Npc> Followers => followers;
        public int TotalNeighbours;
        public int SavedNeighbours, SavedDogs;
        public bool PartnerSaved;

        void Awake()
        {
            I = this;
        }

        void Start()
        {
            // the radio in flat 407 is already on: alert tone and the emergency broadcast over the intro screen
            Audio.Voice.RadioClip(Audio.Sfx.Alert);
            foreach (var (voice, text) in Story.IntroBroadcast) Audio.Voice.Radio(text, voice);
        }

        /// <summary>Set by the automated capture: keyboard pause is ignored.</summary>
        public static bool Unattended;
        public bool Modal => NoteText != null || KeypadOpen || Talking != null || Paused || Phase != Phase.Playing;

        void Update()
        {
            Cursor.lockState = Modal ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = Modal;

            if (Phase == Phase.Intro)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1)) StartGame(true);
                else if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2)) StartGame(false);
                return;
            }
            if (Phase != Phase.Playing)
            {
                if (Input.GetKeyDown(KeyCode.R)) Restart();
                return;
            }

            if (NoteText != null && (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Return)))
            {
                NoteText = null;
                return;
            }
            if (Talking != null && Talking.Body != null && Player != null && Vector3.Distance(Talking.transform.position, Player.transform.position) > 6f) EndDialogue();
            if (KeypadOpen) { KeypadInput(); return; }
            if (Talking != null) DialogueInput();
            else if (Input.GetKeyDown(KeyCode.Escape) && !Unattended) { if (UI.MapView.Open) UI.MapView.Toggle(this); else Paused = !Paused; }
            else if (Input.GetKeyDown(KeyCode.M) && !Unattended) { if (Paused && !UI.MapView.Open) UI.MapView.Open = true; else UI.MapView.Toggle(this); }
            if (Input.GetKeyDown(KeyCode.F9)) TimeScale = TimeScale > 1f ? 1f : 15f;
            if (Paused) { if (Input.GetKeyDown(KeyCode.R)) Restart(); if (Input.GetKeyDown(KeyCode.G)) Performance.Cycle(); return; }

            Elapsed += Time.deltaTime * TimeScale;

            while (radioIndex < Story.Radio.Length && Elapsed >= Story.Radio[radioIndex].time)
            {
                Say(Story.Radio[radioIndex].text, 11f);
                Audio.Voice.Radio(Story.Radio[radioIndex].text);
                radioIndex++;
            }
            if (Time.time > subtitleUntil) Subtitle = null;
            toasts.RemoveAll(t => Time.time > t.until);
        }

        /// <summary>Back to the character choice with a fresh world.</summary>
        public void Restart()
        {
            Audio.Voice.StopTalking();
            Audio.Voice.StopRadio();
            Characters.Trail.Clear();
            Paused = false;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        /// <summary>Only for automated captures/tests.</summary>
        public void DebugSetElapsed(float t) => Elapsed = t;

        public void StartGame() => StartGame(true);

        public void StartGame(bool marcus)
        {
            if (Phase != Phase.Intro) return;
            PlayingMarcus = marcus;
            OnChoose?.Invoke(marcus);
            Phase = Phase.Playing;
            Elapsed = 0;
            SetObjective(string.Format(Story.ObjectiveStart, CompanionName));
        }

        // ------------------------------------------------------------------ dialogue
        public void StartDialogue(Npc npc)
        {
            if (Phase != Phase.Playing) return;
            Talking = npc;
            DialogueText = npc.Greeting();
            Speak(DialogueText);
            RefreshOptions();
        }

        void RefreshOptions()
        {
            visibleOptions.Clear();
            if (Talking == null) return;
            foreach (var o in Talking.Options)
                if (!(o.Once && o.Used) && o.Show()) visibleOptions.Add(o);
            if (visibleOptions.Count > 8) visibleOptions.RemoveRange(8, visibleOptions.Count - 8);
        }

        public void ChooseOption(int i)
        {
            if (Talking == null) return;
            if (i < 0 || i > visibleOptions.Count) return;
            if (i == visibleOptions.Count) { EndDialogue(); return; }   // "Bye"
            var o = visibleOptions[i];
            o.Used = true;
            o.Do?.Invoke();
            string reply = o.Reply?.Invoke();
            if (!string.IsNullOrEmpty(reply)) { DialogueText = reply; Speak(reply); }
            if (o.End) EndDialogue(); else RefreshOptions();
        }

        /// <summary>For automated tests: choose the first visible option starting with the given text.</summary>
        public bool ChooseOption(string startsWith)
        {
            for (int i = 0; i < visibleOptions.Count; i++)
                if (visibleOptions[i].Text.StartsWith(startsWith)) { ChooseOption(i); return true; }
            return false;
        }

        public void EndDialogue() { Talking = null; visibleOptions.Clear(); }

        /// <summary>The person you are talking to says the line out loud; the head nods for as long as the clip lasts.</summary>
        void Speak(string line)
        {
            float len = Talking != null ? Audio.Voice.Say(Talking.Voice, line, Talking.transform) : 0f;
            speakUntil = Time.time + (len > 0 ? len : Mathf.Clamp(line.Length * 0.03f, 1.5f, 5f));
        }

        void DialogueInput()
        {
            if (Input.GetKeyDown(KeyCode.Escape)) { EndDialogue(); return; }
            for (int k = 0; k <= 9; k++)
                if (Input.GetKeyDown(KeyCode.Alpha1 + k) || Input.GetKeyDown(KeyCode.Keypad1 + k)) { ChooseOption(k); return; }
        }

        // ------------------------------------------------------------------ followers and rescue
        public void AddFollower(Npc n)
        {
            if (followers.Contains(n)) return;
            followers.Add(n);
            if (!n.Companion) Toast($"{n.Name} is coming with you ({followers.Count} with you)");
        }

        public void RemoveFollower(Npc n) => followers.Remove(n);
        public int FollowerIndex(Npc n) => Mathf.Max(0, followers.IndexOf(n));

        /// <summary>Everyone following you and close to the boat climbs in.</summary>
        public void BoardFollowers(Boat boat, float radius = 25f)
        {
            var seats = boat.PassengerSeats();
            int s = 0;
            foreach (var n in new List<Npc>(followers))
            {
                if (Vector3.Distance(n.transform.position, boat.transform.position) > radius) continue;
                n.Board(boat.transform, seats[Mathf.Min(s++, seats.Count - 1)]);
                followers.Remove(n);
                if (n.Companion) PartnerSaved = true;
                else SavedNeighbours++;
                if (n.Pet != null) SavedDogs++;
            }
        }

        /// <summary>
        /// You got off the boat at a shore or jetty: everyone you brought on board climbs out after you and follows
        /// again (they are no longer counted as saved until a boat or a rescue really takes them).
        /// </summary>
        public void UnboardFollowers(Boat boat, Vector3 at, float yaw)
        {
            int k = 0;
            foreach (var n in boat.GetComponentsInChildren<Npc>())
            {
                if (n.State != NpcState.Boarded) continue;
                var off = Quaternion.Euler(0, yaw, 0) * new Vector3(((k % 3) - 1) * 0.8f, 0, -1.2f - (k / 3) * 0.9f);
                k++;
                n.transform.SetParent(null, true);
                n.transform.position = at + off;
                n.transform.rotation = Quaternion.Euler(0, yaw, 0);
                n.Body.Sitting = false;
                n.Saved = false;
                n.State = NpcState.Idle;
                if (n.Companion) PartnerSaved = false;
                else SavedNeighbours = Mathf.Max(0, SavedNeighbours - 1);
                if (n.Pet != null)
                {
                    SavedDogs = Mathf.Max(0, SavedDogs - 1);
                    n.Pet.Boarded = false;
                    n.Pet.transform.SetParent(null, true);
                    n.Pet.transform.position = at + off + new Vector3(0.5f, 0, 0);
                }
                n.Follow();
            }
        }

        /// <summary>Knowledge needed for the padlock code (parking space / build year), from any source.</summary>
        public void Learn(string what)
        {
            if (Is(what)) return;
            Flag(what);
            Toast(what == "space" ? "Noted: Jonas parks on space 171" : "Noted: the SPREEPERLE was built in 1987", 4.5f);
            UpdateCodeObjective();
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
        public void Unflag(string f) => flags.Remove(f);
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
            if (Has("boatkey") || !Is("letter")) return;
            string a = Is("space") ? "71" : "??";
            string b = Is("year") ? "87" : "??";
            string hints = (Is("space") ? "" : "\nParking space: Doppelparker in the Tiefgarage (-2), or ask around.") +
                           (Is("year") ? "" : "\nBuild year: photo in flat 128, or ask around.");
            SetObjective($"Open Krüger's cage 128 in the Keller (-1) of no. 13.\nCode = parking space + build year → {a}{b}{hints}");
        }

        public void Die(string reason, bool byWave = false)
        {
            if (Phase != Phase.Playing) return;
            Phase = Phase.Dead;
            DeathReason = reason;
            DiedAt = Time.unscaledTime;
            CaughtByWave = byWave;
            NoteText = null;
            Talking = null;
            KeypadOpen = false;
        }

        public void Win()
        {
            if (Phase != Phase.Playing) return;
            Phase = Phase.Won;
            NoteText = null;
            Talking = null;
        }
    }
}
