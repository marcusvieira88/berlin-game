using System.Collections.Generic;
using UnityEngine;

namespace Stralau.World
{
    /// <summary>
    /// The TV in the care home's living room: a news channel in breaking-news mode. A map of northern Europe
    /// where Finland, Norway and Denmark blink red under the water, the headline, a scrolling ticker and the
    /// anchor's voice from the set, looping, with the screen light flickering on the residents.
    /// The screen is built in local space: x right, y up, the viewer on the local -z side.
    /// </summary>
    public class TvNews : MonoBehaviour
    {
        public static readonly string[] Lines =
        {
            "Breaking news. The northern hemisphere is going under. Finland, Norway and Denmark are already under water.",
            "The wall of water is moving south across the Baltic Sea. Rostock and Hamburg have been evacuated. Berlin is next.",
            "We are showing live pictures from Copenhagen. Nothing is left above the water but the church towers.",
            "The authorities ask everyone in Berlin to get to high ground or onto a boat immediately. Do not wait. Do not go back for your things.",
            "For those who cannot leave: stay together, stay calm. From all of us here at the studio, thank you for watching.",
        };
        public const string Headline = "NORDHALBKUGEL VERSINKT";
        public const string Sub = "Finnland · Norwegen · Dänemark unter Wasser — Flutwelle kommt nach Berlin";
        public const string Ticker = "+++ EILMELDUNG +++ Finnland, Norwegen und Dänemark überflutet +++ Welle erreicht Rostock und Hamburg +++ Berlin: sofort auf höher gelegenes Gelände oder Boote +++ Kopenhagen: nur noch Kirchtürme über Wasser +++ ";

        TextMesh ticker;
        readonly List<Renderer> blink = new List<Renderer>();
        Light glow;
        AudioSource src;
        int line;
        float gap = 2f, t;

        void Start()
        {
            const float W = 2.36f, H = 1.36f;
            Quad("Screen", new Vector3(0, 0, -0.005f), new Vector2(W, H), new Color(0.05f, 0.09f, 0.18f), true);
            // the map of the north on the left: sea, the land, the drowned countries
            Quad("Sea", new Vector3(-0.55f, 0.05f, -0.01f), new Vector2(1.1f, 0.95f), new Color(0.1f, 0.35f, 0.7f), true);
            Quad("Sweden", new Vector3(-0.58f, 0.25f, -0.015f), new Vector2(0.16f, 0.5f), new Color(0.85f, 0.85f, 0.8f), true);
            blink.Add(Quad("Norway", new Vector3(-0.74f, 0.3f, -0.015f), new Vector2(0.14f, 0.55f), new Color(0.9f, 0.15f, 0.12f), true));
            blink.Add(Quad("Finland", new Vector3(-0.38f, 0.33f, -0.015f), new Vector2(0.16f, 0.42f), new Color(0.9f, 0.15f, 0.12f), true));
            blink.Add(Quad("Denmark", new Vector3(-0.66f, -0.08f, -0.015f), new Vector2(0.1f, 0.12f), new Color(0.9f, 0.15f, 0.12f), true));
            Quad("Germany", new Vector3(-0.6f, -0.3f, -0.015f), new Vector2(0.3f, 0.26f), new Color(0.85f, 0.85f, 0.8f), true);
            Quad("Berlin", new Vector3(-0.5f, -0.24f, -0.02f), new Vector2(0.04f, 0.04f), new Color(1f, 0.85f, 0.1f), true);
            Text("BERLIN", new Vector3(-0.5f, -0.18f, -0.025f), 0.006f, new Color(1f, 0.9f, 0.3f), TextAnchor.LowerCenter);
            // the headline block on the right
            Quad("Banner", new Vector3(0.0f, -0.42f, -0.01f), new Vector2(W - 0.02f, 0.2f), new Color(0.8f, 0.05f, 0.05f), true);
            Text("EILMELDUNG", new Vector3(0.58f, 0.5f, -0.02f), 0.012f, new Color(1f, 0.25f, 0.2f), TextAnchor.MiddleCenter, true);
            Text("NORD-\nHALBKUGEL\nVERSINKT", new Vector3(0.58f, 0.15f, -0.02f), 0.011f, Color.white, TextAnchor.MiddleCenter, true);
            Text("Finnland · Norwegen · Dänemark\nunter Wasser", new Vector3(0.58f, -0.2f, -0.02f), 0.0055f, new Color(0.85f, 0.9f, 1f), TextAnchor.MiddleCenter);
            Text("LIVE  ●", new Vector3(-1.08f, 0.6f, -0.02f), 0.006f, new Color(1f, 0.3f, 0.3f), TextAnchor.MiddleLeft, true);
            ticker = Text("", new Vector3(-1.12f, -0.42f, -0.02f), 0.0062f, Color.white, TextAnchor.MiddleLeft, true);

            glow = new GameObject("TV glow").AddComponent<Light>();
            glow.transform.SetParent(transform, false);
            glow.transform.localPosition = new Vector3(0, 0, -1.2f);
            glow.type = LightType.Point; glow.range = 7f; glow.intensity = 0.8f; glow.color = new Color(0.55f, 0.7f, 1f); glow.shadows = LightShadows.None;

            src = gameObject.AddComponent<AudioSource>();
            src.spatialBlend = 1f; src.rolloffMode = AudioRolloffMode.Linear; src.minDistance = 2f; src.maxDistance = 16f; src.volume = 0.8f; src.dopplerLevel = 0;
        }

        Renderer Quad(string name, Vector3 pos, Vector2 size, Color c, bool emissive)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(q.GetComponent<Collider>());
            q.name = name;
            q.transform.SetParent(transform, false);
            q.transform.localPosition = pos;
            q.transform.localRotation = Quaternion.identity;          // a quad faces -z: towards the viewer
            q.transform.localScale = new Vector3(size.x, size.y, 1);
            var r = q.GetComponent<Renderer>();
            r.sharedMaterial = emissive ? Mats.Emissive(c, 1f) : Mats.Colored(c, 0.1f);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return r;
        }

        TextMesh Text(string text, Vector3 pos, float size, Color c, TextAnchor anchor, bool bold = false)
        {
            var go = new GameObject("TV text");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.identity;
            var tm = go.AddComponent<TextMesh>();
            tm.text = text; tm.characterSize = size; tm.fontSize = 64; tm.anchor = anchor;
            tm.alignment = anchor == TextAnchor.MiddleLeft ? TextAlignment.Left : TextAlignment.Center;
            tm.color = c; tm.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            return tm;
        }

        void Update()
        {
            t += Time.deltaTime;
            // ticker: a window of the text that moves on one letter at a time (a TextMesh cannot be clipped to the screen)
            if (ticker != null)
            {
                const int span = 62;
                int start = (int)(t * 9f) % Ticker.Length;
                string loop = Ticker + Ticker;
                ticker.text = loop.Substring(start, span);
            }
            bool on = Mathf.Repeat(t, 1f) < 0.6f;
            foreach (var r in blink) r.enabled = on;
            if (glow) glow.intensity = 0.65f + 0.25f * Mathf.PerlinNoise(t * 3f, 0.3f);

            // the anchor: one line after the other, from the TV's own speaker
            if (src == null || src.isPlaying) return;
            var gm = Gameplay.GameManager.I;
            if (gm == null || gm.Player == null || (gm.Player.transform.position - transform.position).sqrMagnitude > 30f * 30f) return;
            gap -= Time.deltaTime;
            if (gap > 0) return;
            var clips = Audio.Voice.ClipsOf("tv_news", Lines[line]);
            line = (line + 1) % Lines.Length;
            gap = 1.6f;
            if (clips.Count > 0) { src.clip = clips[0]; src.Play(); }
        }
    }
}
