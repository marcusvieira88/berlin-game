using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Stralau.Audio
{
    /// <summary>
    /// Spoken lines. Every line of dialogue and every radio message has a pre-generated clip in
    /// Resources/Voices, named by the speaker's voice profile and a hash of the text (see Tools/voices.py).
    /// A line without its own clip is assembled from per-sentence clips where those exist.
    /// Two channels: "talk" (people) and "radio"; the radio ducks while someone talks.
    /// </summary>
    public class Voice : MonoBehaviour
    {
        class Channel
        {
            public AudioSource Src;
            public readonly Queue<AudioClip> Queue = new Queue<AudioClip>();
            public float Gap;

            public bool Busy => Src.isPlaying || Queue.Count > 0;

            public void Tick()
            {
                if (Src.isPlaying) return;
                if (Gap > 0) { Gap -= Time.unscaledDeltaTime; return; }
                if (Queue.Count == 0) return;
                Src.clip = Queue.Dequeue();
                Src.Play();
                Gap = 0.12f;
            }

            public void Stop() { Queue.Clear(); Src.Stop(); Gap = 0; }
        }

        static Voice inst;
        Channel talk, radio;
        Transform speaker;
        float radioVolume = 0.85f;

        /// <summary>Set by the -voicelines capture mode: every line that is asked for is collected here.</summary>
        public static bool Collect;
        public static readonly SortedDictionary<string, (string profile, string text)> Lines = new SortedDictionary<string, (string, string)>();

        static Voice I
        {
            get
            {
                if (inst == null)
                {
                    var go = new GameObject("Voice");
                    DontDestroyOnLoad(go);
                    inst = go.AddComponent<Voice>();
                    inst.talk = new Channel { Src = inst.Source(0.9f) };
                    inst.radio = new Channel { Src = inst.Source(0f) };
                }
                return inst;
            }
        }

        AudioSource Source(float spatial)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = spatial;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = 3f;
            s.maxDistance = 30f;
            s.dopplerLevel = 0;
            return s;
        }

        void Update()
        {
            talk.Tick();
            radio.Tick();
            if (speaker != null) talk.Src.transform.position = speaker.position + Vector3.up * 1.6f;
            float duck = talk.Busy ? 0.25f : 1f;
            radio.Src.volume = Mathf.MoveTowards(radio.Src.volume, radioVolume * duck, Time.unscaledDeltaTime * 2f);
        }

        // ------------------------------------------------------------------ text → clip names
        static readonly Regex Stage = new Regex(@"\*[^*]*\*");
        static readonly Regex Space = new Regex(@"\s+");
        static readonly Regex Sentence = new Regex(@"(?<=[.!?…])\s+");

        /// <summary>The text as it is spoken: no stage directions, no "RADIO:" prefix, no quotes.</summary>
        public static string Clean(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            string t = Stage.Replace(text, " ");
            if (t.StartsWith("RADIO:")) t = t.Substring(6);
            t = t.Replace("\"", " ").Replace("“", " ").Replace("”", " ").Replace("\n", " ");
            return Space.Replace(t, " ").Trim();
        }

        public static string Key(string profile, string clean)
        {
            uint h = 2166136261;
            foreach (byte b in Encoding.UTF8.GetBytes(clean)) { h ^= b; h *= 16777619; }
            return profile + "_" + h.ToString("x8");
        }

        static IEnumerable<string> Sentences(string clean) => Sentence.Split(clean);

        /// <summary>Records a line for the generator (capture mode only).</summary>
        public static void Want(string profile, string text, bool sentencesToo = false)
        {
            string c = Clean(text);
            if (c.Length == 0 || string.IsNullOrEmpty(profile)) return;
            Lines[Key(profile, c)] = (profile, c);
            if (sentencesToo)
                foreach (var s in Sentences(c)) if (s.Length > 0) Lines[Key(profile, s)] = (profile, s);
        }

        static readonly Dictionary<string, AudioClip> cache = new Dictionary<string, AudioClip>();
        static readonly HashSet<string> missing = new HashSet<string>();

        static AudioClip Load(string key)
        {
            if (cache.TryGetValue(key, out var c)) return c;
            c = Resources.Load<AudioClip>("Voices/" + key);
            cache[key] = c;
            return c;
        }

        /// <summary>Clips for a line: the whole line if it has a clip, otherwise its sentences.</summary>
        static List<AudioClip> Clips(string profile, string text)
        {
            var list = new List<AudioClip>();
            string c = Clean(text);
            if (c.Length == 0 || string.IsNullOrEmpty(profile)) return list;
            if (Collect) Want(profile, text);
            var whole = Load(Key(profile, c));
            if (whole != null) { list.Add(whole); return list; }
            foreach (var s in Sentences(c))
            {
                var clip = Load(Key(profile, s));
                if (clip != null) list.Add(clip);
            }
            if (list.Count == 0 && missing.Add(profile + ": " + c)) Debug.Log($"[voice] no clip for {profile}: {c}");
            return list;
        }

        public static IEnumerable<string> Missing => missing;

        /// <summary>The clips of a line, for things that play it through their own speaker (the S-Bahn).</summary>
        public static List<AudioClip> ClipsOf(string profile, string text) => Clips(profile, text);

        // ------------------------------------------------------------------ playback
        /// <summary>A person says a line (interrupting whatever they said before). Returns its length in seconds, 0 if silent.</summary>
        public static float Say(string profile, string text, Transform who)
        {
            var v = I;
            v.talk.Stop();
            v.speaker = who;
            float len = 0;
            foreach (var clip in Clips(profile, text)) { v.talk.Queue.Enqueue(clip); len += clip.length + 0.12f; }
            v.talk.Tick();
            return len;
        }

        public static void StopTalking() { if (inst != null) inst.talk.Stop(); }

        /// <summary>A radio message, queued after the one that is playing.</summary>
        public static float Radio(string text, string profile = "radio")
        {
            var v = I;
            float len = 0;
            foreach (var clip in Clips(profile, text)) { v.radio.Queue.Enqueue(clip); len += clip.length + 0.12f; }
            return len;
        }

        public static void RadioClip(AudioClip clip) => I.radio.Queue.Enqueue(clip);
        public static void StopRadio() { if (inst != null) inst.radio.Stop(); }
        public static bool RadioBusy => inst != null && inst.radio.Busy;
        public static float RadioVolume { set => I.radioVolume = value; }
    }
}
