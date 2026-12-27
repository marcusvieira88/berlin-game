using System.Collections.Generic;
using UnityEngine;
using Stralau.Characters;

namespace Stralau.World
{
    /// <summary>
    /// The TV in the care home's living room: a 24-hour news channel ("SPREE 24") in breaking-news mode, with
    /// moving pictures. A small hidden studio far outside the world (layer 31) is filmed by a disabled camera into
    /// a low-resolution render texture, and a second orthographic camera (layer 30) draws the channel graphics on
    /// top: the logo bug, the red BREAKING / LIVE labels, a clock, a lower third and the scrolling ticker.
    /// The picture cycles through four segments (about 10 s each, and in step with what the anchor is saying):
    ///   0  the northern hemisphere: the sea creeps over the land from the north, country labels turn red;
    ///   1  "aerial footage": a flooded city filmed from a helicopter, the water rising up the houses;
    ///   2  the anchor at the news desk, a video wall behind;
    ///   3  the map of northern Germany: the water comes down from the Baltic, a red arrow points at Berlin.
    /// Everything is generated here at runtime; the cameras only render while the player is within 25 m.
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
        /// <summary>The ticker headline that goes with each spoken line (it is pushed to the front of the ticker when the line starts).</summary>
        public static readonly string[] LineHeadlines =
        {
            "FINLAND, NORWAY AND DENMARK UNDER WATER",
            "WAVE CROSSES THE BALTIC SEA - ROSTOCK AND HAMBURG EVACUATED - BERLIN IS NEXT",
            "LIVE FROM COPENHAGEN: ONLY THE CHURCH TOWERS STILL ABOVE WATER",
            "BERLIN: GET TO HIGH GROUND OR ONTO A BOAT NOW - DO NOT GO BACK FOR YOUR THINGS",
            "STAY TOGETHER, STAY CALM - THANK YOU FOR WATCHING",
        };
        static readonly string[] MoreHeadlines =
        {
            "HAMBURG EVACUATED - A7 AND A24 CLOSED NORTHBOUND",
            "OSLO, HELSINKI, STOCKHOLM: NO CONTACT SINCE THIS MORNING",
            "THE WAVE IS EXPECTED IN BERLIN WITHIN 30 MINUTES",
            "S-BAHN SERVICE SUSPENDED - RING AND STADTBAHN CLOSED",
            "ICELAND AND SCOTLAND: SEA LEVEL STILL RISING",
            "ROSTOCK AND STRALSUND UNDER WATER",
            "TELTOW AND THE MUGGELBERGE: EMERGENCY SHELTERS OPEN",
            "DENMARK: THE LAST FERRIES HAVE LEFT ZEALAND",
        };
        /// <summary>Which picture goes with each spoken line: 0 map, 1 aerial, 2 anchor, 3 Berlin.</summary>
        static readonly int[] LineSegment = { 0, 3, 1, 2, 2 };
        static readonly string[] Caption =
        {
            "THE NORTHERN HEMISPHERE IS GOING UNDER", "LIVE: COPENHAGEN FROM THE AIR", "SPREE 24 NEWSROOM - SPECIAL REPORT", "THE WAVE IS HEADING FOR BERLIN",
        };
        static readonly string[] SubCaption =
        {
            "Finland, Norway and Denmark under water - the sea is moving south", "Helicopter pictures: only the church towers are left above the water",
            "Authorities: get to high ground or onto a boat immediately", "Rostock under water - Hamburg evacuated - Berlin is next",
        };

        public static TvNews I;
        public RenderTexture Picture { get; private set; }
        public int Frames { get; private set; }
        public int Segment => seg;

        const int SceneLayer = 31, OverlayLayer = 30;
        const int RW = 384, RH = 216;
        const float SegLen = 10f, MaxSeg = 12f, Range = 25f, Fps = 12f;
        static readonly Vector3 Studio = new Vector3(24000f, 400f, -24000f);   // far beyond every camera's far plane

        // the TV in the room
        Material screenMat;
        Light glow;
        AudioSource src;
        readonly Queue<AudioClip> clips = new Queue<AudioClip>();
        int line = -1, nextLine;
        float gap = 2f;

        // the studio
        bool built;
        Camera sceneCam, overCam;
        Material white;
        Shader shader;
        readonly Transform[] segRoot = new Transform[4];
        int seg;
        float t, segT, renderAcc, maskCheck, hold;

        // segment 0: the world map
        const float WLon0 = -55f, WLon1 = 60f, WLat0 = 34f, WLat1 = 72f;
        const int WW = 192, WH = 108;
        Texture2D worldTex; Color32[] worldPix; byte[] worldId; float[] worldKey;
        readonly List<(TextMesh tm, int id)> worldLabels = new List<(TextMesh, int)>();
        float[] countryMin;
        // segment 3: northern Germany
        const float BLon0 = 6f, BLon1 = 20.3f, BLat0 = 50.4f, BLat1 = 55.2f;
        const int BW = 192, BH = 108;
        Texture2D berlinTex; Color32[] berlinPix; byte[] berlinLand; float[] berlinKey; bool[] berlinRiver;
        TextMesh waveLabel, etaLabel;
        // segment 1: the flooded city
        Transform water; Material waterMat; Vector3 cityCenter;
        // segment 2: the anchor
        Humanoid anchor; Quaternion headRest; Material wallMat;
        // the overlay
        TextMesh clock, caption, sub;
        GameObject liveDot;
        GameObject recFrame;
        readonly List<(TextMesh tm, float x, float w)> ticker = new List<(TextMesh, float, float)>();
        readonly Queue<string> tickerNext = new Queue<string>();
        int tickerCursor;
        const float TickerEm = 0.085f, TickerSpeed = 0.42f;

        void Start()
        {
            I = this;
            shader = Resources.Load<Shader>("Shaders/TvUnlit");
            if (shader == null) shader = Shader.Find("Unlit/Texture");
            // the screen: until the first frame is rendered, a dark blue standby picture
            screenMat = new Material(shader) { color = new Color(0.04f, 0.07f, 0.16f) };
            var scr = Panel("Screen", transform, new Vector3(0, 0, -0.005f), new Vector2(2.4f, 1.35f), Color.white, screenMat, gameObject.layer);
            scr.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            glow = new GameObject("TV glow").AddComponent<Light>();
            glow.transform.SetParent(transform, false);
            glow.transform.localPosition = new Vector3(0, 0, -1.2f);
            glow.type = LightType.Point; glow.range = 7f; glow.intensity = 0.8f; glow.color = new Color(0.55f, 0.7f, 1f); glow.shadows = LightShadows.None;
            glow.cullingMask = ~((1 << SceneLayer) | (1 << OverlayLayer));

            src = gameObject.AddComponent<AudioSource>();
            src.spatialBlend = 1f; src.rolloffMode = AudioRolloffMode.Linear; src.minDistance = 2f; src.maxDistance = 16f; src.volume = 0.8f; src.dopplerLevel = 0;
        }

        void OnDestroy()
        {
            if (I == this) I = null;
            if (Picture != null) Picture.Release();
        }

        // ====================================================================================== per frame
        void Update()
        {
            float dt = Time.deltaTime;
            Speech(dt);
            if (glow) glow.intensity = 0.65f + 0.25f * Mathf.PerlinNoise(Time.time * 3f, 0.3f);

            if (!PlayerNear(Range)) return;
            renderAcc += dt;
            if (built && renderAcc < 1f / Fps) return;
            float step = built ? renderAcc : 0f;
            renderAcc = 0;
            RenderFrame(step);
        }

        bool PlayerNear(float r)
        {
            var gm = Gameplay.GameManager.I;
            Vector3 p;
            if (gm != null && gm.Player != null) p = gm.Player.transform.position;
            else if (Camera.main != null) p = Camera.main.transform.position;
            else return false;
            return (p - transform.position).sqrMagnitude < r * r;
        }

        /// <summary>The anchor's voice: one line after the other, every clip of a line in turn, from the TV's own speaker.</summary>
        void Speech(float dt)
        {
            if (src == null || src.isPlaying) return;
            if (clips.Count > 0) { src.clip = clips.Dequeue(); src.Play(); return; }
            if (!PlayerNear(30f)) return;
            gap -= dt;
            if (gap > 0) return;
            gap = 1.6f;
            int l = nextLine;
            nextLine = (nextLine + 1) % Lines.Length;
            var cl = Audio.Voice.ClipsOf("tv_news", Lines[l]);
            if (cl.Count == 0) return;
            foreach (var c in cl) clips.Enqueue(c);
            src.clip = clips.Dequeue(); src.Play();
            OnLine(l);
        }

        /// <summary>A new spoken line: the picture and the ticker follow the anchor.</summary>
        void OnLine(int l)
        {
            line = l;
            tickerNext.Clear();
            tickerNext.Enqueue(LineHeadlines[l]);
            if (LineSegment[l] != seg && hold <= 0) SetSegment(LineSegment[l]);
        }

        void SetSegment(int s)
        {
            seg = s; segT = 0;
            for (int i = 0; i < segRoot.Length; i++) if (segRoot[i]) segRoot[i].gameObject.SetActive(i == s);
            if (caption) caption.text = Caption[s];
            if (sub) sub.text = SubCaption[s];
            if (recFrame) recFrame.SetActive(s == 1);
            if (glow) glow.color = s == 1 ? new Color(0.6f, 0.7f, 0.75f) : s == 2 ? new Color(0.65f, 0.7f, 0.95f) : new Color(0.5f, 0.65f, 1f);
        }

        /// <summary>Advances the picture by dt seconds and renders one frame into <see cref="Picture"/>.</summary>
        public void RenderFrame(float dt)
        {
            if (!built) Build();
            t += dt; segT += dt;
            if (hold > 0) hold -= dt;
            else if (segT > (src != null && src.isPlaying ? MaxSeg : SegLen)) SetSegment((seg + 1) % 4);
            float u = Mathf.Clamp01(segT / SegLen);

            // keep the studio layers out of every other camera (cheap, and the studio is far away anyway)
            maskCheck -= dt;
            if (maskCheck <= 0)
            {
                maskCheck = 1f;
                foreach (var c in Camera.allCameras)
                    if (c != sceneCam && c != overCam) c.cullingMask &= ~((1 << SceneLayer) | (1 << OverlayLayer));
            }

            switch (seg)
            {
                case 0: DrawWorld(u); PlaceCam(segRoot[0].position + new Vector3(0, 0, -5f), segRoot[0].position, true, 1.35f); break;
                case 1: AnimateCity(u); break;
                case 2: AnimateAnchor(); DrawWorld(Mathf.Repeat(t / 20f, 1f)); break;
                case 3: DrawBerlin(u); PlaceCam(segRoot[3].position + new Vector3(0, 0, -5f), segRoot[3].position, true, 1.35f); break;
            }
            AnimateOverlay(dt);

            sceneCam.Render();
            overCam.Render();
            Frames++;
            if (screenMat.mainTexture != Picture) { screenMat.mainTexture = Picture; screenMat.color = Color.white; }
        }

        void PlaceCam(Vector3 pos, Vector3 look, bool ortho, float sizeOrFov, float far = 50f)
        {
            sceneCam.transform.position = pos;
            sceneCam.transform.rotation = Quaternion.LookRotation(look - pos);
            sceneCam.orthographic = ortho;
            if (ortho) sceneCam.orthographicSize = sizeOrFov; else sceneCam.fieldOfView = sizeOrFov;
            sceneCam.nearClipPlane = 0.1f; sceneCam.farClipPlane = far;
        }

        /// <summary>For the screenshots: shows segment s, `into` seconds in, and keeps it for a few seconds.</summary>
        public void Hold(int s, float into, float seconds)
        {
            if (!built) Build();
            SetSegment(s);
            segT = into; t += into;
            hold = seconds;
        }

        /// <summary>For the move test: renders two frames a few seconds apart and tells whether the picture changed.</summary>
        public bool PictureUpdates()
        {
            RenderFrame(0.1f);
            long a = PictureHash();
            int f0 = Frames;
            RenderFrame(2.5f);
            long b = PictureHash();
            return Frames > f0 && a != b;
        }

        long PictureHash()
        {
            var prev = RenderTexture.active;
            RenderTexture.active = Picture;
            var tex = new Texture2D(RW, RH, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, RW, RH), 0, 0);
            RenderTexture.active = prev;
            long h = 17;
            var px = tex.GetPixels32();
            for (int i = 0; i < px.Length; i += 7) h = h * 31 + px[i].r + (px[i].g << 8) + (px[i].b << 16);
            Destroy(tex);
            return h;
        }

        // ====================================================================================== the studio
        void Build()
        {
            built = true;
            white = new Material(shader) { mainTexture = Texture2D.whiteTexture };
            Picture = new RenderTexture(RW, RH, 16, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "TV news", antiAliasing = 1 };
            Picture.Create();

            var root = new GameObject("TV news studio").transform;
            root.position = Studio;
            sceneCam = NewCam("TV scene camera", root, 1 << SceneLayer);
            sceneCam.clearFlags = CameraClearFlags.SolidColor;
            sceneCam.backgroundColor = new Color(0.03f, 0.06f, 0.14f);
            overCam = NewCam("TV overlay camera", root, 1 << OverlayLayer);
            overCam.clearFlags = CameraClearFlags.Depth;
            overCam.orthographic = true; overCam.orthographicSize = 0.9f;
            overCam.nearClipPlane = 0.1f; overCam.farClipPlane = 5f;

            segRoot[0] = Seg(root, "Map: northern hemisphere", new Vector3(0, 0, 0));
            segRoot[1] = Seg(root, "Aerial: flooded city", new Vector3(0, -300, 1500));
            segRoot[2] = Seg(root, "Anchor desk", new Vector3(40, 0, 0));
            segRoot[3] = Seg(root, "Map: Berlin", new Vector3(80, 0, 0));
            BuildWorld(segRoot[0]);
            BuildCity(segRoot[1]);
            BuildAnchor(segRoot[2]);
            BuildBerlin(segRoot[3]);
            BuildOverlay(root, new Vector3(0, 500, 0));
            SetSegment(0);
        }

        Camera NewCam(string name, Transform parent, int mask)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var c = go.AddComponent<Camera>();
            c.enabled = false;
            c.cullingMask = mask;
            c.targetTexture = Picture;
            c.allowHDR = false; c.allowMSAA = false; c.useOcclusionCulling = false;
            return c;
        }

        static Transform Seg(Transform root, string name, Vector3 at)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.localPosition = at;
            return go.transform;
        }

        // ---------------------------------------------------------------- segment 0: the sea creeps over the north
        static readonly (string name, float delay, float lon, float lat, float[] poly)[] Countries =
        {
            ("", 0, 0, 0, null),
            ("NORWAY", 7f, 9.5f, 61.2f, new float[] { 5.0f,58.0f, 7.0f,57.9f, 10.5f,59.0f, 11.5f,59.0f, 12.5f,61.0f, 12.0f,63.5f, 14.5f,65.0f, 16.0f,68.0f, 19.0f,69.0f, 21.0f,69.0f, 25.0f,68.5f, 29.0f,69.5f, 31.0f,70.3f, 28.0f,71.1f, 23.0f,70.8f, 18.0f,70.0f, 14.0f,68.5f, 12.0f,66.5f, 9.0f,63.8f, 5.0f,62.5f, 4.8f,60.0f }),
            ("SWEDEN", 2f, 15.5f, 62.5f, new float[] { 11.0f,58.8f, 12.5f,56.0f, 14.2f,55.4f, 16.0f,56.2f, 16.6f,57.8f, 18.5f,59.4f, 17.5f,61.0f, 17.3f,62.5f, 21.0f,64.5f, 23.8f,65.8f, 23.5f,67.5f, 21.0f,69.0f, 19.0f,69.0f, 16.0f,68.0f, 14.5f,65.0f, 12.0f,63.5f, 12.5f,61.0f, 11.5f,59.0f }),
            ("FINLAND", 7f, 26.0f, 63.0f, new float[] { 21.5f,60.5f, 25.0f,60.2f, 27.5f,60.5f, 29.5f,61.5f, 31.5f,63.0f, 30.0f,64.5f, 30.0f,66.0f, 29.0f,68.0f, 28.5f,69.0f, 26.0f,70.0f, 25.0f,68.5f, 21.0f,69.0f, 23.5f,67.5f, 23.8f,65.8f, 25.0f,64.8f, 22.0f,63.5f, 21.3f,62.0f }),
            ("DENMARK", 9f, 9.0f, 56.4f, new float[] { 8.1f,55.5f, 8.6f,57.1f, 10.6f,57.7f, 10.5f,56.2f, 12.6f,56.0f, 12.4f,55.0f, 11.0f,54.8f, 9.6f,54.8f, 8.6f,54.9f }),
            ("GERMANY", 0f, 9.6f, 49.6f, new float[] { 6.0f,51.9f, 7.0f,53.3f, 8.6f,53.9f, 8.6f,54.9f, 9.6f,54.8f, 11.0f,54.0f, 13.0f,54.5f, 14.2f,53.9f, 14.6f,52.5f, 15.0f,51.0f, 12.2f,50.3f, 13.8f,48.7f, 13.0f,47.5f, 10.0f,47.4f, 7.6f,47.6f, 8.2f,49.0f, 6.4f,49.5f, 6.0f,50.7f }),
            ("POLAND", 0f, 19.2f, 52.0f, new float[] { 14.2f,53.9f, 18.5f,54.8f, 23.5f,54.2f, 24.0f,52.0f, 23.5f,50.5f, 22.6f,49.1f, 19.0f,49.4f, 15.0f,51.0f, 14.6f,52.5f }),
            ("", 4f, 0, 0, new float[] { 21.0f,55.5f, 21.0f,57.5f, 23.5f,59.3f, 28.0f,59.5f, 27.5f,57.5f, 28.2f,56.0f, 26.5f,55.0f, 23.5f,54.2f, 21.0f,55.0f }),
            ("RUSSIA", -1f, 42.0f, 58.0f, new float[] { 28.0f,59.5f, 30.0f,60.2f, 29.5f,61.5f, 31.5f,63.0f, 30.0f,64.5f, 30.0f,66.0f, 29.0f,68.0f, 28.5f,69.0f, 31.0f,70.3f, 41.0f,67.5f, 44.0f,68.5f, 54.0f,68.6f, 60.0f,69.5f, 60.0f,44.0f, 50.0f,45.0f, 40.0f,47.0f, 38.0f,47.0f, 33.0f,45.5f, 30.0f,46.5f, 28.0f,48.0f, 22.6f,49.1f, 23.5f,50.5f, 24.0f,52.0f, 23.5f,54.2f, 26.5f,55.0f, 28.2f,56.0f, 27.5f,57.5f }),
            ("FRANCE", -6f, 2.3f, 46.8f, new float[] { 6.0f,51.9f, 6.0f,50.7f, 6.4f,49.5f, 8.2f,49.0f, 7.6f,47.6f, 6.5f,46.4f, 7.5f,44.0f, 3.0f,43.3f, 3.2f,42.4f, -1.8f,43.4f, -1.2f,46.0f, -2.5f,47.3f, -4.7f,48.4f, -1.5f,48.7f, 1.5f,50.8f, 4.0f,51.4f, 4.7f,53.0f }),
            ("", -20f, 0, 0, new float[] { -1.8f,43.4f, 3.2f,42.4f, 0.5f,40.5f, -0.5f,38.5f, -2.2f,36.7f, -5.5f,36.0f, -6.5f,37.0f, -8.9f,37.0f, -8.8f,42.0f, -9.3f,43.2f, -7.5f,43.8f }),
            ("", -15f, 0, 0, new float[] { 7.6f,47.6f, 10.0f,47.4f, 13.0f,47.5f, 13.8f,48.7f, 12.2f,50.3f, 15.0f,51.0f, 19.0f,49.4f, 22.6f,49.1f, 28.0f,48.0f, 30.0f,46.5f, 28.6f,44.2f, 28.0f,41.5f, 26.0f,40.8f, 24.0f,38.0f, 21.5f,37.5f, 19.5f,41.5f, 13.6f,45.6f, 12.3f,45.4f, 13.6f,43.6f, 16.1f,41.4f, 18.5f,40.2f, 16.6f,38.4f, 15.6f,38.0f, 15.7f,40.0f, 12.2f,41.8f, 10.5f,43.0f, 8.7f,44.4f, 7.5f,44.0f, 6.5f,46.4f }),
            ("", -30f, 0, 0, new float[] { 26.0f,40.8f, 29.0f,41.2f, 41.0f,41.5f, 44.5f,40.0f, 44.0f,37.0f, 36.0f,36.0f, 30.0f,36.5f, 26.5f,38.5f }),
            ("UK", 1f, -1.8f, 53.2f, new float[] { -5.7f,50.0f, 1.4f,51.2f, 1.7f,52.7f, 0.2f,53.5f, -1.5f,55.0f, -2.0f,56.0f, -1.8f,57.6f, -3.0f,58.6f, -5.0f,58.6f, -6.2f,57.0f, -5.6f,55.3f, -3.0f,54.6f, -3.0f,53.3f, -4.6f,52.8f, -5.2f,51.7f, -3.2f,51.4f }),
            ("", -2f, 0, 0, new float[] { -6.0f,52.2f, -6.0f,54.0f, -5.5f,55.3f, -7.5f,55.3f, -10.0f,54.0f, -10.0f,51.6f, -8.0f,51.6f }),
            ("ICELAND", 6f, -19.0f, 64.9f, new float[] { -22.5f,63.8f, -18.0f,63.4f, -13.5f,64.8f, -14.5f,66.2f, -18.0f,66.2f, -22.5f,66.4f, -24.0f,65.5f }),
            ("", 10f, 0, 0, new float[] { -44.0f,59.8f, -40.0f,63.0f, -38.0f,65.5f, -30.0f,68.0f, -22.0f,70.5f, -21.0f,73.0f, -56.0f,73.0f, -54.0f,68.0f, -51.0f,64.0f, -48.0f,61.0f }),
            ("", -40f, 0, 0, new float[] { -10.0f,35.8f, -5.5f,35.9f, 10.0f,37.3f, 11.0f,33.0f, 20.0f,31.0f, 32.0f,31.5f, 35.0f,33.0f, 36.0f,36.0f, 45.0f,36.0f, 60.0f,30.0f, 60.0f,20.0f, -20.0f,20.0f }),
            ("CANADA", 3f, -50.0f, 55.0f, new float[] { -60.0f,45.0f, -53.0f,46.6f, -52.6f,47.6f, -55.5f,51.8f, -57.0f,54.0f, -61.0f,56.5f, -64.0f,60.3f, -60.0f,62.0f }),
        };

        static bool Inside(float[] p, float x, float y)
        {
            bool c = false;
            int n = p.Length / 2;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                float xi = p[2 * i], yi = p[2 * i + 1], xj = p[2 * j], yj = p[2 * j + 1];
                if ((yi > y) != (yj > y) && x < (xj - xi) * (y - yi) / (yj - yi) + xi) c = !c;
            }
            return c;
        }

        void BuildWorld(Transform root)
        {
            worldTex = new Texture2D(WW, WH, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "TV world map" };
            worldPix = new Color32[WW * WH]; worldId = new byte[WW * WH]; worldKey = new float[WW * WH];
            countryMin = new float[Countries.Length];
            for (int i = 0; i < countryMin.Length; i++) countryMin[i] = 999f;
            for (int y = 0; y < WH; y++)
                for (int x = 0; x < WW; x++)
                {
                    float lon = Mathf.Lerp(WLon0, WLon1, (x + 0.5f) / WW), lat = Mathf.Lerp(WLat0, WLat1, (y + 0.5f) / WH);
                    int k = y * WW + x;
                    for (int c = 1; c < Countries.Length; c++)
                        if (Inside(Countries[c].poly, lon, lat)) { worldId[k] = (byte)c; break; }
                    float key = lat + Countries[worldId[k]].delay + (Mathf.PerlinNoise(lon * 0.35f, lat * 0.35f) - 0.5f) * 2.4f;
                    worldKey[k] = key;
                    if (worldId[k] > 0) countryMin[worldId[k]] = Mathf.Min(countryMin[worldId[k]], key);
                }
            DrawWorld(0);
            var mat = new Material(shader) { mainTexture = worldTex };
            Panel("World map", root, Vector3.zero, new Vector2(4.8f, 2.7f), Color.white, mat, SceneLayer);
            for (int c = 1; c < Countries.Length; c++)
                if (Countries[c].name != "" && Countries[c].name != "CANADA")
                    worldLabels.Add((Txt(root, Countries[c].name, MapPos(Countries[c].lon, Countries[c].lat, WLon0, WLon1, WLat0, WLat1), 0.085f, Color.white, TextAnchor.MiddleCenter, true, SceneLayer), c));
            Txt(root, "BERLIN", MapPos(13.4f, 52.5f, WLon0, WLon1, WLat0, WLat1) + new Vector3(0.03f, -0.06f, 0), 0.07f, new Color(1f, 0.9f, 0.3f), TextAnchor.UpperLeft, true, SceneLayer);
            Txt(root, "SEA LEVEL - NORTHERN HEMISPHERE - LIVE", new Vector3(0.4f, 1.2f, -0.02f), 0.08f, new Color(0.8f, 0.9f, 1f), TextAnchor.MiddleCenter, true, SceneLayer);
        }

        static Vector3 MapPos(float lon, float lat, float lon0, float lon1, float lat0, float lat1) =>
            new Vector3(((lon - lon0) / (lon1 - lon0) - 0.5f) * 4.8f, ((lat - lat0) / (lat1 - lat0) - 0.5f) * 2.7f, -0.02f);

        void DrawWorld(float u)
        {
            float front = 71.5f - 18.5f * u;                      // the flood line, moving south over the segment
            bool blink = Mathf.Repeat(t, 1f) < 0.6f;
            var sea = new Color32(18, 52, 110, 255);
            for (int y = 0; y < WH; y++)
                for (int x = 0; x < WW; x++)
                {
                    int k = y * WW + x, id = worldId[k];
                    Color32 c;
                    if (id == 0) c = (x + y * 3) % 23 == 0 ? new Color32(24, 60, 122, 255) : sea;
                    else
                    {
                        float d = worldKey[k] - front;
                        if (d > 0.45f)                      // under water: sea with a hatch, the drowned land still faintly there
                            c = (x + y) % 4 == 0 ? new Color32(70, 120, 185, 255) : new Color32(30, 75, 150, 255);
                        else if (d > -0.15f)                // the front: foam
                            c = new Color32(225, 240, 255, 255);
                        else
                        {
                            byte g = (byte)(150 + (id * 37) % 40);
                            c = new Color32((byte)(g + 30), (byte)(g + 25), (byte)(g - 10), 255);
                            if (Mathf.Abs(13.4f - Mathf.Lerp(WLon0, WLon1, (x + 0.5f) / WW)) < 0.7f && Mathf.Abs(52.5f - Mathf.Lerp(WLat0, WLat1, (y + 0.5f) / WH)) < 0.5f)
                                c = blink ? new Color32(255, 220, 40, 255) : new Color32(255, 80, 40, 255);
                        }
                    }
                    worldPix[k] = c;
                }
            worldTex.SetPixels32(worldPix);
            worldTex.Apply(false);
            foreach (var (tm, id) in worldLabels)
            {
                bool drowned = countryMin[id] > front + 0.45f;
                tm.color = drowned ? (blink ? new Color(1f, 0.25f, 0.2f) : new Color(1f, 0.6f, 0.55f)) : new Color(0.12f, 0.14f, 0.2f);
                tm.text = drowned ? Countries[id].name + "\nUNDER WATER" : Countries[id].name;
            }
        }

        // ---------------------------------------------------------------- segment 3: the wave comes to Berlin
        static readonly float[][] BerlinLand =
        {
            new float[] { 6.0f,50.4f, 20.3f,50.4f, 20.3f,54.45f, 19.6f,54.45f, 18.8f,54.35f, 18.6f,54.45f, 18.5f,54.72f, 17.9f,54.82f, 16.9f,54.6f, 16.0f,54.3f, 15.0f,54.05f, 14.25f,53.92f, 13.8f,54.05f, 13.4f,54.12f, 12.9f,54.42f, 12.4f,54.38f, 12.0f,54.18f, 11.5f,54.02f, 11.0f,53.97f, 10.85f,54.12f, 11.1f,54.38f, 10.7f,54.3f, 10.2f,54.42f, 9.95f,54.78f, 9.75f,55.3f, 8.6f,55.3f, 8.65f,54.9f, 8.85f,54.45f, 8.6f,54.3f, 8.9f,54.05f, 8.6f,53.88f, 8.2f,53.55f, 7.0f,53.68f, 6.0f,53.45f },
            new float[] { 13.15f,54.25f, 13.7f,54.15f, 13.85f,54.45f, 13.6f,54.68f, 13.25f,54.6f },               // Rügen
            new float[] { 11.0f,54.85f, 11.4f,54.65f, 11.9f,54.55f, 12.15f,54.8f, 11.8f,54.95f, 11.2f,54.95f },    // Lolland, Falster
            new float[] { 11.0f,54.4f, 11.3f,54.4f, 11.3f,54.55f, 11.0f,54.5f },                                    // Fehmarn
            new float[] { 9.7f,55.3f, 9.9f,55.05f, 10.6f,55.0f, 10.85f,55.3f },                                    // Fyn
            new float[] { 11.15f,55.3f, 11.3f,55.15f, 11.75f,55.15f, 12.1f,55.05f, 12.5f,55.3f },                  // Zealand
            new float[] { 14.7f,55.1f, 14.9f,55.0f, 15.15f,55.05f, 15.1f,55.25f, 14.75f,55.25f },                  // Bornholm
            new float[] { 12.8f,55.3f, 14.2f,55.4f, 14.3f,55.6f, 12.8f,55.6f },                                    // Skåne
        };
        static readonly float[][] Rivers =
        {
            new float[] { 12.65f,51.87f, 12.25f,51.85f, 11.63f,52.13f, 11.85f,52.6f, 11.75f,53.0f, 10.57f,53.37f, 9.99f,53.55f, 9.3f,53.65f, 8.7f,53.87f },   // Elbe
            new float[] { 14.6f,51.75f, 14.1f,52.1f, 13.7f,52.4f, 13.4f,52.52f, 13.2f,52.53f, 12.95f,52.45f, 12.6f,52.6f, 12.3f,52.75f, 12.07f,52.83f },        // Spree, Havel
            new float[] { 15.0f,51.2f, 14.6f,52.0f, 14.55f,52.35f, 14.3f,53.05f, 14.55f,53.43f, 14.3f,53.7f },                                                    // Oder
        };
        static readonly (string name, float lon, float lat)[] Cities =
        {
            ("HAMBURG", 9.99f, 53.55f), ("ROSTOCK", 12.10f, 54.09f), ("KIEL", 10.13f, 54.32f), ("LUBECK", 10.69f, 53.87f),
            ("SZCZECIN", 14.55f, 53.43f), ("HANNOVER", 9.73f, 52.37f), ("MAGDEBURG", 11.63f, 52.13f), ("LEIPZIG", 12.37f, 51.34f),
            ("GDANSK", 18.65f, 54.35f),
        };

        void BuildBerlin(Transform root)
        {
            berlinTex = new Texture2D(BW, BH, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "TV Berlin map" };
            berlinPix = new Color32[BW * BH]; berlinLand = new byte[BW * BH]; berlinKey = new float[BW * BH]; berlinRiver = new bool[BW * BH];
            for (int y = 0; y < BH; y++)
                for (int x = 0; x < BW; x++)
                {
                    float lon = Mathf.Lerp(BLon0, BLon1, (x + 0.5f) / BW), lat = Mathf.Lerp(BLat0, BLat1, (y + 0.5f) / BH);
                    int k = y * BW + x;
                    foreach (var p in BerlinLand) if (Inside(p, lon, lat)) { berlinLand[k] = 1; break; }
                    berlinKey[k] = lat + (Mathf.PerlinNoise(lon * 2.2f, lat * 2.2f) - 0.5f) * 0.45f;
                }
            foreach (var r in Rivers)
                for (int i = 0; i + 3 < r.Length; i += 2)
                    for (float s = 0; s <= 1f; s += 0.02f)
                    {
                        float lon = Mathf.Lerp(r[i], r[i + 2], s), lat = Mathf.Lerp(r[i + 1], r[i + 3], s);
                        int x = (int)((lon - BLon0) / (BLon1 - BLon0) * BW), y = (int)((lat - BLat0) / (BLat1 - BLat0) * BH);
                        if (x >= 0 && x < BW && y >= 0 && y < BH) berlinRiver[y * BW + x] = true;
                    }
            DrawBerlin(0);
            var mat = new Material(shader) { mainTexture = berlinTex };
            Panel("Berlin map", root, Vector3.zero, new Vector2(4.8f, 2.7f), Color.white, mat, SceneLayer);
            foreach (var c in Cities)
                Txt(root, c.name, MapPos(c.lon, c.lat, BLon0, BLon1, BLat0, BLat1) + new Vector3(0.05f, 0, 0), 0.095f, new Color(0.08f, 0.09f, 0.14f), TextAnchor.MiddleLeft, false, SceneLayer);
            Txt(root, "BERLIN", MapPos(13.4f, 52.52f, BLon0, BLon1, BLat0, BLat1) + new Vector3(0.09f, 0.02f, 0), 0.12f, new Color(0.75f, 0.05f, 0.05f), TextAnchor.MiddleLeft, true, SceneLayer);
            Txt(root, "Stralau", MapPos(13.47f, 52.49f, BLon0, BLon1, BLat0, BLat1) + new Vector3(0.09f, -0.1f, 0), 0.065f, new Color(0.2f, 0.2f, 0.3f), TextAnchor.MiddleLeft, false, SceneLayer);
            Txt(root, "BALTIC SEA", MapPos(16.2f, 54.5f, BLon0, BLon1, BLat0, BLat1), 0.09f, new Color(0.75f, 0.85f, 1f), TextAnchor.MiddleCenter, true, SceneLayer);
            Txt(root, "NORTH SEA", MapPos(7.0f, 54.15f, BLon0, BLon1, BLat0, BLat1), 0.08f, new Color(0.75f, 0.85f, 1f), TextAnchor.MiddleCenter, true, SceneLayer);
            waveLabel = Txt(root, "THE WAVE", Vector3.zero, 0.1f, Color.white, TextAnchor.MiddleLeft, true, SceneLayer);
            etaLabel = Txt(root, "", new Vector3(0.4f, 1.2f, -0.02f), 0.095f, new Color(1f, 0.85f, 0.3f), TextAnchor.MiddleCenter, true, SceneLayer);
        }

        void DrawBerlin(float u)
        {
            float front = 55.45f - 2.7f * u;                      // from the open Baltic down to just north of Berlin
            bool blink = Mathf.Repeat(t, 0.8f) < 0.45f;
            int bx = (int)((13.4f - BLon0) / (BLon1 - BLon0) * BW), by = (int)((52.52f - BLat0) / (BLat1 - BLat0) * BH);
            // the arrow: from north of the flood line down towards Berlin
            float headLat = Mathf.Max(front - 0.25f, 52.9f), tailLat = headLat + 1.1f;
            int ax = bx, ay0 = (int)((tailLat - BLat0) / (BLat1 - BLat0) * BH), ay1 = (int)((headLat - BLat0) / (BLat1 - BLat0) * BH);
            float pulse = 0.5f + 0.5f * Mathf.Sin(t * 6f);
            var red = new Color32(230, (byte)(30 + 60 * pulse), 30, 255);
            for (int y = 0; y < BH; y++)
                for (int x = 0; x < BW; x++)
                {
                    int k = y * BW + x;
                    Color32 c;
                    bool flooded = berlinKey[k] > front;
                    if (berlinLand[k] == 0) c = flooded && (x + y * 3) % 17 == 0 ? new Color32(40, 90, 160, 255) : new Color32(22, 62, 130, 255);
                    else if (flooded) c = (x + y) % 4 == 0 ? new Color32(80, 130, 195, 255) : new Color32(35, 85, 160, 255);
                    else if (berlinKey[k] > front - 0.08f) c = new Color32(230, 245, 255, 255);
                    else if (berlinRiver[k]) c = new Color32(60, 110, 190, 255);
                    else
                    {
                        float n = Mathf.PerlinNoise(x * 0.15f, y * 0.15f);
                        byte g = (byte)(170 + 25 * n);
                        c = new Color32((byte)(g + 15), (byte)(g + 18), (byte)(g - 20), 255);
                    }
                    // Berlin: a blinking red ring
                    int dx = x - bx, dy = y - by, d2 = dx * dx + dy * dy;
                    if (d2 <= 4) c = new Color32(200, 20, 20, 255);
                    else if (d2 >= 20 && d2 <= 34 && blink) c = new Color32(255, 40, 30, 255);
                    // the arrow shaft and head
                    if (y <= ay0 && y >= ay1 + 6 && Mathf.Abs(x - ax) <= 2) c = red;
                    if (y < ay1 + 7 && y >= ay1 && Mathf.Abs(x - ax) <= (y - ay1)) c = red;
                    berlinPix[k] = c;
                }
            berlinTex.SetPixels32(berlinPix);
            berlinTex.Apply(false);
            if (waveLabel) waveLabel.transform.localPosition = MapPos(13.4f, tailLat - 0.15f, BLon0, BLon1, BLat0, BLat1) + new Vector3(0.12f, 0, -0.01f);
            var gm = Gameplay.GameManager.I;
            float rem = gm != null ? gm.Remaining : Mathf.Max(0, 1800f - t);
            if (etaLabel) etaLabel.text = $"WAVE EXPECTED IN BERLIN IN  {(int)(rem / 60):00}:{(int)(rem % 60):00}";
        }

        // ---------------------------------------------------------------- segment 1: aerial pictures of a flooded city
        void BuildCity(Transform root)
        {
            var v = new List<Vector3>(); var col = new List<Color>(); var uv = new List<Vector2>(); var tri = new List<int>();
            var rng = new System.Random(2030);
            Color[] walls = { new Color(0.85f, 0.78f, 0.62f), new Color(0.78f, 0.55f, 0.42f), new Color(0.88f, 0.86f, 0.8f), new Color(0.65f, 0.62f, 0.58f), new Color(0.82f, 0.7f, 0.5f) };
            Color[] roofs = { new Color(0.62f, 0.28f, 0.2f), new Color(0.35f, 0.36f, 0.38f), new Color(0.5f, 0.52f, 0.45f), new Color(0.7f, 0.35f, 0.25f) };
            const int N = 12; const float pitch = 26f;
            for (int i = 0; i < N; i++)
                for (int j = 0; j < N; j++)
                {
                    float bx = (i - N / 2f) * pitch, bz = (j - N / 2f) * pitch;
                    if (Mathf.Abs(bx) < 20 && Mathf.Abs(bz) < 20) continue;        // the church square
                    if ((i * 7 + j * 3) % 11 == 0) continue;                       // a park, a square
                    // a perimeter block: four rows of houses round a courtyard
                    float s = 9f;
                    foreach (var (ox, oz, wx, wz) in new[] { (0f, -s, 2 * s, 6f), (0f, s, 2 * s, 6f), (-s, 0f, 6f, 2 * s - 6f), (s, 0f, 6f, 2 * s - 6f) })
                    {
                        float h = 10f + (float)rng.NextDouble() * 12f;
                        if (rng.Next(9) == 0) h += 14f;
                        Vector3 a = new Vector3(bx + ox - wx / 2, 0, bz + oz - wz / 2), b = new Vector3(bx + ox + wx / 2, h, bz + oz + wz / 2);
                        Box(v, col, uv, tri, a, b, walls[rng.Next(walls.Length)], roofs[rng.Next(roofs.Length)], true);
                    }
                }
            // the church: nave, a big tower with a green spire, and a second slim tower across the square
            var brick = new Color(0.66f, 0.38f, 0.3f); var copper = new Color(0.35f, 0.62f, 0.5f);
            Box(v, col, uv, tri, new Vector3(-6, 0, -16), new Vector3(6, 18, 10), brick, brick * 0.8f, false);
            Box(v, col, uv, tri, new Vector3(-4, 0, 10), new Vector3(4, 42, 18), brick, brick, false);
            Spire(v, col, uv, tri, new Vector3(0, 42, 14), 4.2f, 24f, copper);
            Box(v, col, uv, tri, new Vector3(26, 0, -30), new Vector3(31, 36, -25), new Color(0.75f, 0.72f, 0.65f), new Color(0.7f, 0.68f, 0.6f), false);
            Spire(v, col, uv, tri, new Vector3(28.5f, 36, -27.5f), 2.8f, 18f, copper);
            Box(v, col, uv, tri, new Vector3(-70, 0, 54), new Vector3(-65, 30, 59), brick, brick, false);
            Spire(v, col, uv, tri, new Vector3(-67.5f, 30, 56.5f), 2.8f, 14f, copper);

            var mesh = new Mesh { name = "TV city", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(v); mesh.SetColors(col); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0);
            mesh.RecalculateBounds();
            var go = new GameObject("City");
            go.layer = SceneLayer;
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = new Material(shader) { mainTexture = WindowTex() };
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;

            waterMat = new Material(shader) { mainTexture = WaterTex(), color = new Color(0.55f, 0.75f, 0.8f), mainTextureScale = new Vector2(60, 60) };
            water = Panel("Flood water", root, Vector3.zero, new Vector2(1800, 1800), Color.white, waterMat, SceneLayer).transform;
            water.localRotation = Quaternion.Euler(90, 0, 0);
            cityCenter = root.position;
        }

        void AnimateCity(float u)
        {
            float level = Mathf.Lerp(4f, 19f, Mathf.SmoothStep(0, 1, u)) + Mathf.Sin(t * 1.3f) * 0.15f;
            water.localPosition = new Vector3(0, level, 0);
            waterMat.mainTextureOffset = new Vector2(t * 0.02f, t * 0.013f);
            // the helicopter circles slowly, the camera shakes a little
            float ang = 0.6f + t * 0.045f;
            Vector3 pos = cityCenter + new Vector3(Mathf.Cos(ang) * 150f, 95f + Mathf.Sin(t * 0.4f) * 4f, Mathf.Sin(ang) * 150f);
            Vector3 look = cityCenter + new Vector3(Mathf.Sin(t * 0.2f) * 10f, 12f, 0);
            PlaceCam(pos, look, false, 38f - 6f * u, 1500f);
            sceneCam.transform.rotation *= Quaternion.Euler((Mathf.PerlinNoise(t * 1.7f, 1f) - 0.5f) * 2.4f, (Mathf.PerlinNoise(t * 1.3f, 5f) - 0.5f) * 2.4f, (Mathf.PerlinNoise(t * 0.9f, 9f) - 0.5f) * 3f);
            sceneCam.backgroundColor = new Color(0.55f, 0.6f, 0.65f);
        }

        static void Face(List<Vector3> v, List<Color> col, List<Vector2> uv, List<int> tri, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color k, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
        {
            int n = v.Count;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            col.Add(k); col.Add(k); col.Add(k); col.Add(k);
            uv.Add(ua); uv.Add(ub); uv.Add(uc); uv.Add(ud);
            tri.Add(n); tri.Add(n + 1); tri.Add(n + 2); tri.Add(n); tri.Add(n + 2); tri.Add(n + 3);
        }

        /// <summary>A box with baked light: the top brightest, each side its own shade; windows on the sides.</summary>
        static void Box(List<Vector3> v, List<Color> col, List<Vector2> uv, List<int> tri, Vector3 a, Vector3 b, Color wall, Color roof, bool windows)
        {
            Vector2 z0 = new Vector2(0.02f, 0.02f);
            Vector2 W(float s, float y) => windows ? new Vector2(s / 4f, y / 3.2f) : z0;
            float dx = b.x - a.x, dz = b.z - a.z, h = b.y - a.y;
            Face(v, col, uv, tri, new Vector3(a.x, b.y, a.z), new Vector3(b.x, b.y, a.z), new Vector3(b.x, b.y, b.z), new Vector3(a.x, b.y, b.z), roof, z0, z0, z0, z0);
            Face(v, col, uv, tri, new Vector3(a.x, a.y, a.z), new Vector3(b.x, a.y, a.z), new Vector3(b.x, b.y, a.z), new Vector3(a.x, b.y, a.z), wall * 0.72f, W(0, 0), W(dx, 0), W(dx, h), W(0, h));
            Face(v, col, uv, tri, new Vector3(a.x, a.y, b.z), new Vector3(b.x, a.y, b.z), new Vector3(b.x, b.y, b.z), new Vector3(a.x, b.y, b.z), wall * 0.92f, W(0, 0), W(dx, 0), W(dx, h), W(0, h));
            Face(v, col, uv, tri, new Vector3(a.x, a.y, a.z), new Vector3(a.x, a.y, b.z), new Vector3(a.x, b.y, b.z), new Vector3(a.x, b.y, a.z), wall * 0.6f, W(0, 0), W(dz, 0), W(dz, h), W(0, h));
            Face(v, col, uv, tri, new Vector3(b.x, a.y, a.z), new Vector3(b.x, a.y, b.z), new Vector3(b.x, b.y, b.z), new Vector3(b.x, b.y, a.z), wall * 0.82f, W(0, 0), W(dz, 0), W(dz, h), W(0, h));
        }

        static void Spire(List<Vector3> v, List<Color> col, List<Vector2> uv, List<int> tri, Vector3 c, float r, float h, Color k)
        {
            Vector3 top = c + Vector3.up * h;
            Vector3[] q = { c + new Vector3(-r, 0, -r), c + new Vector3(r, 0, -r), c + new Vector3(r, 0, r), c + new Vector3(-r, 0, r) };
            float[] shade = { 0.75f, 0.95f, 0.85f, 0.65f };
            for (int i = 0; i < 4; i++)
            {
                int n = v.Count;
                v.Add(q[i]); v.Add(q[(i + 1) % 4]); v.Add(top);
                var kk = k * shade[i]; kk.a = 1;
                col.Add(kk); col.Add(kk); col.Add(kk);
                uv.Add(new Vector2(0.02f, 0.02f)); uv.Add(new Vector2(0.02f, 0.02f)); uv.Add(new Vector2(0.02f, 0.02f));
                tri.Add(n); tri.Add(n + 1); tri.Add(n + 2);
            }
        }

        static Texture2D WindowTex()
        {
            var tex = new Texture2D(8, 8, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, name = "TV windows" };
            for (int y = 0; y < 8; y++)
                for (int x = 0; x < 8; x++)
                    tex.SetPixel(x, y, x >= 3 && x <= 5 && y >= 3 && y <= 6 ? new Color(0.22f, 0.26f, 0.32f) : Color.white);
            tex.Apply(true);
            return tex;
        }

        static Texture2D WaterTex()
        {
            var tex = new Texture2D(32, 32, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, name = "TV water" };
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                {
                    float n = Mathf.PerlinNoise(x * 0.25f, y * 0.25f) * 0.6f + Mathf.PerlinNoise(x * 0.6f + 7, y * 0.6f) * 0.4f;
                    tex.SetPixel(x, y, Color.Lerp(new Color(0.16f, 0.24f, 0.24f), new Color(0.42f, 0.5f, 0.46f), n));
                }
            tex.Apply(true);
            return tex;
        }

        // ---------------------------------------------------------------- segment 2: the anchor at the desk
        void BuildAnchor(Transform root)
        {
            // the backdrop: dark blue, lighter at the bottom, a glowing stripe; a video wall with the live map
            var back = Panel("Backdrop", root, new Vector3(0, 1.6f, 2.4f), new Vector2(9f, 5f), Color.white, white, SceneLayer);
            var bm = back.GetComponent<MeshFilter>().sharedMesh;
            bm.colors = new[] { new Color(0.1f, 0.2f, 0.45f), new Color(0.1f, 0.2f, 0.45f), new Color(0.02f, 0.05f, 0.14f), new Color(0.02f, 0.05f, 0.14f) };
            Panel("Stripe", root, new Vector3(0, 0.95f, 2.35f), new Vector2(9f, 0.06f), new Color(0.3f, 0.65f, 1f), white, SceneLayer);
            Panel("Video wall frame", root, new Vector3(0.95f, 1.55f, 1.21f), new Vector2(1.66f, 0.96f), new Color(0.05f, 0.05f, 0.07f), white, SceneLayer);
            wallMat = new Material(shader) { mainTexture = worldTex };
            Panel("Video wall", root, new Vector3(0.95f, 1.55f, 1.2f), new Vector2(1.56f, 0.88f), Color.white, wallMat, SceneLayer);
            Txt(root, "NORTHERN HEMISPHERE", new Vector3(0.95f, 2.08f, 1.19f), 0.07f, new Color(0.85f, 0.92f, 1f), TextAnchor.MiddleCenter, true, SceneLayer);
            // the desk
            var v = new List<Vector3>(); var col = new List<Color>(); var uv = new List<Vector2>(); var tri = new List<int>();
            Box(v, col, uv, tri, new Vector3(-1.4f, 0, -0.75f), new Vector3(0.55f, 0.98f, -0.25f), new Color(0.12f, 0.16f, 0.3f), new Color(0.85f, 0.88f, 0.92f), false);
            Box(v, col, uv, tri, new Vector3(-1.42f, 0.55f, -0.77f), new Vector3(0.57f, 0.62f, -0.76f), new Color(0.85f, 0.1f, 0.1f), new Color(0.85f, 0.1f, 0.1f), false);
            var desk = new GameObject("Desk") { layer = SceneLayer };
            desk.transform.SetParent(root, false);
            var mesh = new Mesh { name = "TV desk" };
            mesh.SetVertices(v); mesh.SetColors(col); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0);
            desk.AddComponent<MeshFilter>().sharedMesh = mesh;
            desk.AddComponent<MeshRenderer>().sharedMaterial = white;
            Txt(root, "SPREE 24", new Vector3(-0.42f, 0.78f, -0.78f), 0.13f, Color.white, TextAnchor.MiddleCenter, true, SceneLayer);
            // the anchor: one of the game's people, posed by hand (the studio is too far away for the walk cycle)
            anchor = Humanoid.Create("TV anchor", new Look
            {
                Height = 1.78f, Skin = new Color(0.8f, 0.63f, 0.52f), Hair = Hair.Short, HairColor = new Color(0.3f, 0.28f, 0.27f), Woman = false,
                Top = new Color(0.12f, 0.14f, 0.24f), Collar = new Color(0.95f, 0.95f, 0.97f), Pants = new Color(0.12f, 0.14f, 0.2f), Glasses = true,
            }, root);
            anchor.enabled = false;
            anchor.transform.localPosition = new Vector3(-0.42f, 0, 0.05f);
            anchor.transform.localRotation = Quaternion.Euler(0, 180f, 0);       // the model faces +z; the camera is on -z
            foreach (var tr in anchor.GetComponentsInChildren<Transform>(true)) tr.gameObject.layer = SceneLayer;
            foreach (var r in anchor.GetComponentsInChildren<Renderer>(true)) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; }
            if (anchor.Head) headRest = anchor.Head.localRotation;
            // studio lights, only for the studio layer
            foreach (var (p, k) in new[] { (new Vector3(-0.2f, 2.2f, -1.8f), 1.6f), (new Vector3(-1.8f, 1.6f, -0.6f), 0.7f) })
            {
                var l = new GameObject("Studio light").AddComponent<Light>();
                l.transform.SetParent(root, false);
                l.transform.localPosition = p;
                l.type = LightType.Point; l.range = 6f; l.intensity = k; l.color = new Color(1f, 0.96f, 0.9f); l.shadows = LightShadows.None;
                l.cullingMask = 1 << SceneLayer;
            }
        }

        void AnimateAnchor()
        {
            var root = segRoot[2];
            PlaceCam(root.position + new Vector3(0.12f + Mathf.Sin(t * 0.15f) * 0.05f, 1.35f, -3.1f), root.position + new Vector3(0.12f, 1.12f, 0), false, 35f);
            sceneCam.backgroundColor = new Color(0.02f, 0.04f, 0.1f);
            if (anchor == null) return;
            bool talking = src != null && src.isPlaying;
            float a = talking ? 1f : 0.35f;
            if (anchor.Head)
                anchor.Head.localRotation = headRest * Quaternion.Euler(Mathf.Sin(t * 5.3f) * 3f * a + Mathf.Sin(t * 1.1f) * 2f, Mathf.Sin(t * 0.7f) * 7f, Mathf.Sin(t * 0.9f) * 2f * a);
            if (anchor.Body)
                anchor.Body.localRotation = Quaternion.Euler(Mathf.Sin(t * 0.8f) * 1.5f, Mathf.Sin(t * 0.5f) * 3f, 0);
        }

        // ---------------------------------------------------------------- the channel graphics
        void BuildOverlay(Transform studio, Vector3 at)
        {
            var root = Seg(studio, "Overlay", at);
            overCam.transform.localPosition = at + new Vector3(0, 0, -1f);
            overCam.transform.localRotation = Quaternion.identity;
            const int L = OverlayLayer;
            // logo bug, LIVE, clock
            Panel("Logo", root, new Vector3(-1.29f, 0.74f, 0.5f), new Vector2(0.44f, 0.2f), new Color(0.08f, 0.2f, 0.55f), white, L);
            Panel("Logo 24", root, new Vector3(-1.13f, 0.74f, 0.45f), new Vector2(0.12f, 0.2f), new Color(0.85f, 0.08f, 0.08f), white, L);
            Txt(root, "SPREE", new Vector3(-1.37f, 0.74f, 0.4f), 0.095f, Color.white, TextAnchor.MiddleCenter, true, L);
            Txt(root, "24", new Vector3(-1.13f, 0.74f, 0.4f), 0.11f, Color.white, TextAnchor.MiddleCenter, true, L);
            Panel("Live", root, new Vector3(-0.92f, 0.74f, 0.5f), new Vector2(0.22f, 0.12f), new Color(0.85f, 0.05f, 0.05f), white, L);
            Txt(root, "LIVE", new Vector3(-0.92f, 0.74f, 0.4f), 0.075f, Color.white, TextAnchor.MiddleCenter, true, L);
            liveDot = Panel("Live dot", root, new Vector3(-0.77f, 0.74f, 0.45f), new Vector2(0.04f, 0.04f), new Color(1f, 0.15f, 0.15f), white, L);
            Panel("Clock", root, new Vector3(1.37f, 0.74f, 0.5f), new Vector2(0.4f, 0.14f), new Color(0.03f, 0.05f, 0.12f), white, L);
            clock = Txt(root, "", new Vector3(1.37f, 0.74f, 0.4f), 0.08f, Color.white, TextAnchor.MiddleCenter, true, L);
            // the helicopter camera's frame (aerial segment only)
            recFrame = new GameObject("REC frame");
            recFrame.transform.SetParent(root, false);
            foreach (var (x, y) in new[] { (-1f, 1f), (1f, 1f), (-1f, -1f), (1f, -1f) })
            {
                Panel("Corner", recFrame.transform, new Vector3(x * 1.42f, y * 0.42f + 0.12f, 0.5f), new Vector2(0.16f, 0.015f), Color.white, white, L);
                Panel("Corner", recFrame.transform, new Vector3(x * 1.49f, y * 0.35f + 0.12f, 0.5f), new Vector2(0.015f, 0.16f), Color.white, white, L);
            }
            Txt(recFrame.transform, "HELI CAM 2  -  COPENHAGEN", new Vector3(1.48f, 0.6f, 0.4f), 0.06f, Color.white, TextAnchor.MiddleRight, true, L);
            // lower third: BREAKING + the headline, the sub line
            Panel("Breaking", root, new Vector3(-1.3f, -0.46f, 0.5f), new Vector2(0.6f, 0.17f), new Color(0.82f, 0.04f, 0.04f), white, L);
            Txt(root, "BREAKING", new Vector3(-1.3f, -0.46f, 0.4f), 0.085f, Color.white, TextAnchor.MiddleCenter, true, L);
            Panel("Headline bar", root, new Vector3(0.3f, -0.46f, 0.5f), new Vector2(2.6f, 0.17f), new Color(0.97f, 0.97f, 0.97f), white, L);
            caption = Txt(root, "", new Vector3(-0.96f, -0.46f, 0.4f), 0.085f, new Color(0.08f, 0.08f, 0.12f), TextAnchor.MiddleLeft, true, L);
            Panel("Sub bar", root, new Vector3(0, -0.62f, 0.5f), new Vector2(3.2f, 0.15f), new Color(0.06f, 0.14f, 0.38f), white, L);
            sub = Txt(root, "", new Vector3(-1.56f, -0.62f, 0.4f), 0.065f, new Color(0.9f, 0.94f, 1f), TextAnchor.MiddleLeft, false, L);
            // the ticker: a yellow band with the headlines running through, a red tag on the left in front of it
            Panel("Ticker band", root, new Vector3(0, -0.81f, 0.5f), new Vector2(3.2f, 0.18f), new Color(0.98f, 0.82f, 0.15f), white, L);
            Panel("Ticker tag", root, new Vector3(-1.43f, -0.81f, 0.2f), new Vector2(0.34f, 0.18f), new Color(0.82f, 0.04f, 0.04f), white, L);
            Txt(root, "+++ NEWS", new Vector3(-1.43f, -0.81f, 0.15f), 0.065f, Color.white, TextAnchor.MiddleCenter, true, L);
            for (int i = 0; i < 6; i++)
            {
                var tm = Txt(root, "", new Vector3(5f, -0.81f, 0.4f), TickerEm, new Color(0.08f, 0.06f, 0.04f), TextAnchor.MiddleLeft, true, L);
                tm.gameObject.SetActive(false);
                ticker.Add((tm, 99f, 0f));
            }
            tickerNext.Enqueue(LineHeadlines[0]);
        }

        void AnimateOverlay(float dt)
        {
            var gm = Gameplay.GameManager.I;
            float el = gm != null ? gm.Elapsed : t;
            int secs = 14 * 3600 + 2 * 60 + (int)el;
            if (clock) clock.text = $"{secs / 3600 % 24:00}:{secs / 60 % 60:00}:{secs % 60:00}";
            if (liveDot) liveDot.SetActive(Mathf.Repeat(t, 1f) < 0.6f);
            if (wallMat) wallMat.mainTexture = worldTex;

            // the ticker: items run from right to left; a new one starts when the last has fully come in
            float right = 1.6f, left = -1.6f, rightmost = -99f;
            for (int i = 0; i < ticker.Count; i++)
            {
                var (tm, x, w) = ticker[i];
                if (!tm.gameObject.activeSelf) continue;
                x -= TickerSpeed * dt;
                if (x + w < left) { tm.gameObject.SetActive(false); ticker[i] = (tm, 99f, 0f); continue; }
                tm.transform.localPosition = new Vector3(x, -0.81f, 0.4f);
                ticker[i] = (tm, x, w);
                rightmost = Mathf.Max(rightmost, x + w);
            }
            if (rightmost < right)
                for (int i = 0; i < ticker.Count; i++)
                {
                    if (ticker[i].tm.gameObject.activeSelf) continue;
                    string h = tickerNext.Count > 0 ? tickerNext.Dequeue() : MoreHeadlines[tickerCursor++ % MoreHeadlines.Length];
                    if (tickerCursor % 3 == 2 && tickerNext.Count == 0 && line >= 0) tickerNext.Enqueue(LineHeadlines[line]);
                    var tm = ticker[i].tm;
                    tm.text = h + "   +++   ";
                    float w = tm.text.Length * TickerEm * 0.66f;
                    float x = Mathf.Max(right, rightmost);
                    tm.transform.localPosition = new Vector3(x, -0.81f, 0.4f);
                    tm.gameObject.SetActive(true);
                    ticker[i] = (tm, x, w);
                    break;
                }
        }

        // ---------------------------------------------------------------- helpers
        /// <summary>A flat rectangle in the parent's xy plane (seen from -z), with vertex colours.</summary>
        static GameObject Panel(string name, Transform parent, Vector3 pos, Vector2 size, Color c, Material m, int layer)
        {
            var go = new GameObject(name) { layer = layer };
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            float w = size.x / 2, h = size.y / 2;
            var mesh = new Mesh { name = name };
            mesh.vertices = new[] { new Vector3(-w, -h, 0), new Vector3(w, -h, 0), new Vector3(w, h, 0), new Vector3(-w, h, 0) };
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            mesh.colors = new[] { c, c, c, c };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = m;
            return go;
        }

        /// <summary>A TextMesh; em = the font's height in world units.</summary>
        static TextMesh Txt(Transform parent, string text, Vector3 pos, float em, Color c, TextAnchor anchor, bool bold, int layer)
        {
            var go = new GameObject("TV text") { layer = layer };
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.identity;
            var tm = go.AddComponent<TextMesh>();
            tm.text = text; tm.fontSize = 64; tm.characterSize = em * 10f / 64f; tm.anchor = anchor;
            tm.alignment = anchor == TextAnchor.MiddleLeft || anchor == TextAnchor.UpperLeft ? TextAlignment.Left : anchor == TextAnchor.MiddleRight ? TextAlignment.Right : TextAlignment.Center;
            tm.color = c; tm.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            return tm;
        }
    }
}
