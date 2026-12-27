using UnityEngine;

namespace Stralau.UI
{
    /// <summary>
    /// The end screen when the wave catches you: the screen fills with murky blue water and the current
    /// carries fish, people, cars, bikes and benches past, tumbling, with bubbles rising. Drawn with IMGUI
    /// on the HUD's virtual 1600×900 canvas; the sprites are painted in code.
    /// </summary>
    public static class WaveEnd
    {
        enum Kind { Fish, Person, Car, Bike, Bench, Bubble }

        struct Item
        {
            public Kind kind; public Texture2D tex; public Color tint;
            public float y, speed, size, spin, phase, delay, wobble;
        }

        static Texture2D fish, person, car, bike, bench, bubble, gradient, hero;
        static Item[] items;

        static void Init()
        {
            fish = Paint(64, 32, FishShape);
            person = Paint(32, 64, PersonShape);
            car = Paint(96, 48, CarShape);
            bike = Paint(64, 40, BikeShape);
            bench = Paint(64, 32, BenchShape);
            bubble = Paint(32, 32, BubbleShape);
            hero = PaintHero(160, 240);
            gradient = new Texture2D(1, 64) { wrapMode = TextureWrapMode.Clamp };
            for (int i = 0; i < 64; i++)
            {
                float t = i / 63f;   // bottom (0) is deep and dark, top lighter where the surface is
                gradient.SetPixel(0, i, Color.Lerp(new Color(0.01f, 0.07f, 0.16f), new Color(0.12f, 0.38f, 0.55f), t * t));
            }
            gradient.Apply();

            var rng = new System.Random(9);
            float R() => (float)rng.NextDouble();
            var list = new System.Collections.Generic.List<Item>();
            void Add(Kind k, Texture2D t, int n, float size, Color c, bool varyTint)
            {
                for (int i = 0; i < n; i++)
                    list.Add(new Item
                    {
                        kind = k, tex = t, size = size * (0.7f + R() * 0.6f),
                        tint = varyTint ? Color.Lerp(c, new Color(R(), R(), R()), 0.55f) : c,
                        y = 0.08f + R() * 0.84f, speed = 0.08f + R() * 0.12f, spin = (R() - 0.5f) * (k == Kind.Fish ? 25f : 140f),
                        phase = R(), delay = R() * 3.5f, wobble = 10f + R() * 30f,
                    });
            }
            Add(Kind.Fish, fish, 22, 70, new Color(0.65f, 0.72f, 0.7f), false);
            Add(Kind.Person, person, 9, 90, new Color(0.5f, 0.4f, 0.35f), true);
            Add(Kind.Car, car, 6, 190, new Color(0.6f, 0.6f, 0.65f), true);
            Add(Kind.Bike, bike, 3, 110, new Color(0.3f, 0.3f, 0.3f), false);
            Add(Kind.Bench, bench, 3, 120, new Color(0.45f, 0.32f, 0.2f), false);
            Add(Kind.Bubble, bubble, 40, 22, new Color(0.8f, 0.95f, 1f, 0.6f), false);
            items = list.ToArray();
        }

        /// <summary>Draws the scene; t = seconds since the wave hit. Returns how far the text should be faded in (0..1).</summary>
        public static float Draw(float W, float H, float t)
        {
            if (items == null) Init();
            var old = GUI.color;
            float flood = Mathf.Clamp01(t / 0.55f);
            // the water rises up the screen from the bottom, then covers it
            float top = H * (1f - flood);
            GUI.color = new Color(1, 1, 1, Mathf.Lerp(0.6f, 1f, flood));
            GUI.DrawTexture(new Rect(0, top, W, H - top + 1), gradient);
            // light rays from the surface
            for (int i = 0; i < 6; i++)
            {
                float x = W * (0.1f + i * 0.17f) + Mathf.Sin(t * 0.4f + i) * 40f;
                GUI.color = new Color(0.6f, 0.85f, 1f, 0.05f * flood);
                var m = GUI.matrix;
                GUIUtility.RotateAroundPivot(18f, new Vector2(x, 0));
                GUI.DrawTexture(new Rect(x - 30, -50, 60 + i * 8, H * 1.4f), Texture2D.whiteTexture);
                GUI.matrix = m;
            }

            foreach (var it in items)
            {
                float lt = t - 0.4f - it.delay;
                if (lt < 0) continue;
                float x, y;
                if (it.kind == Kind.Bubble)
                {
                    x = W * ((it.phase + 0.03f * Mathf.Sin(lt * 2f + it.wobble)) % 1f);
                    y = H * (1.05f - ((lt * it.speed * 1.6f + it.phase) % 1.15f));
                }
                else
                {
                    // the current sweeps everything from left to right, round and round
                    float p = (lt * it.speed + it.phase * 0.3f) % 1.35f;
                    x = -it.size * 1.5f + p * (W + it.size * 3f);
                    y = H * it.y + Mathf.Sin(lt * 0.9f + it.wobble) * it.wobble;
                }
                float w = it.size, h = it.size * it.tex.height / it.tex.width;
                var m = GUI.matrix;
                float ang = it.kind == Kind.Fish ? Mathf.Sin(lt * 3f + it.wobble) * 12f + it.spin * 0.2f : lt * it.spin;
                GUIUtility.RotateAroundPivot(ang, new Vector2(x, y));
                var c = it.tint;
                GUI.color = new Color(c.r, c.g, c.b, c.a * Mathf.Clamp01(lt * 1.5f) * 0.92f);
                GUI.DrawTexture(new Rect(x - w / 2, y - h / 2, w, h), it.tex);
                GUI.matrix = m;
            }
            // you: floating in the middle of it all, arms spread, turning slowly, hair and clothes drifting
            {
                float s = Mathf.Clamp01(t / 1.4f);
                float hx = W * 0.5f + Mathf.Sin(t * 0.37f) * 26f, hy = H * 0.5f + Mathf.Sin(t * 0.61f) * 18f - (1f - s) * 120f;
                float hw = 230f, hh = hw * 1.5f;
                var m0 = GUI.matrix;
                GUIUtility.RotateAroundPivot(Mathf.Sin(t * 0.23f) * 24f + t * 4f, new Vector2(hx, hy));
                GUI.color = new Color(0f, 0f, 0f, 0.3f * s);
                GUI.DrawTexture(new Rect(hx - hw / 2 + 10, hy - hh / 2 + 14, hw, hh), hero);
                GUI.color = new Color(0.72f, 0.82f, 0.9f, 0.97f * s);   // tinted by the water
                GUI.DrawTexture(new Rect(hx - hw / 2, hy - hh / 2, hw, hh), hero);
                GUI.matrix = m0;
                // a trail of air from the mouth
                for (int i = 0; i < 7; i++)
                {
                    float bt = (t * 0.5f + i / 7f) % 1f;
                    float bs = 10f + i % 3 * 6f;
                    GUI.color = new Color(0.85f, 0.95f, 1f, 0.65f * (1f - bt) * s);
                    GUI.DrawTexture(new Rect(hx + Mathf.Sin(bt * 9f + i) * 14f - bs / 2, hy - hh * 0.38f - bt * H * 0.45f, bs, bs), bubble);
                }
            }
            // murk over everything, darker at the edges
            GUI.color = new Color(0.0f, 0.05f, 0.12f, 0.25f * flood);
            GUI.DrawTexture(new Rect(0, 0, W, H), Texture2D.whiteTexture);
            GUI.color = old;
            return Mathf.Clamp01((t - 5f) / 1.5f);
        }

        // ------------------------------------------------------------------ painted sprites (white, tinted when drawn)
        delegate float Shape(float x, float y);   // x, y in 0..1, returns alpha

        static Texture2D Paint(int w, int h, Shape s)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    // 2×2 supersampling for soft edges
                    float a = 0;
                    for (int k = 0; k < 4; k++) a += s((x + 0.25f + 0.5f * (k & 1)) / w, 1f - (y + 0.25f + 0.5f * (k >> 1)) / h);
                    a /= 4f;
                    float shade = s == BubbleShape ? 1f : Mathf.Lerp(0.75f, 1f, 1f - (float)y / h * 0.3f);
                    px[y * w + x] = new Color(shade, shade, shade, a);
                }
            tex.SetPixels(px); tex.Apply();
            return tex;
        }

        static bool Ellipse(float x, float y, float cx, float cy, float rx, float ry) { float dx = (x - cx) / rx, dy = (y - cy) / ry; return dx * dx + dy * dy <= 1f; }
        static bool Rect(float x, float y, float x0, float y0, float x1, float y1) => x >= x0 && x <= x1 && y >= y0 && y <= y1;
        static bool Line(float x, float y, float ax, float ay, float bx, float by, float r)
        {
            var p = new Vector2(x, y); var a = new Vector2(ax, ay); var b = new Vector2(bx, by);
            float t = Mathf.Clamp01(Vector2.Dot(p - a, b - a) / (b - a).sqrMagnitude);
            return (a + t * (b - a) - p).sqrMagnitude <= r * r;
        }

        // y = 0 at the top of the sprite
        static float FishShape(float x, float y)
        {
            if (Ellipse(x, y, 0.78f, 0.42f, 0.045f, 0.08f)) return 0.25f;   // eye
            bool body = Ellipse(x, y, 0.58f, 0.5f, 0.38f, 0.3f);
            bool tail = x < 0.26f && x > 0.02f && Mathf.Abs(y - 0.5f) < (0.26f - x) * 1.4f + 0.04f;
            bool fin = Line(x, y, 0.5f, 0.22f, 0.62f, 0.12f, 0.05f);
            return body || tail || fin ? 1f : 0f;
        }

        static float PersonShape(float x, float y)
        {
            bool head = Ellipse(x, y, 0.5f, 0.12f, 0.16f, 0.09f);
            bool torso = Rect(x, y, 0.3f, 0.22f, 0.7f, 0.56f);
            bool arms = Line(x, y, 0.32f, 0.26f, 0.08f, 0.08f, 0.07f) || Line(x, y, 0.68f, 0.26f, 0.92f, 0.12f, 0.07f);
            bool legs = Line(x, y, 0.4f, 0.55f, 0.24f, 0.94f, 0.09f) || Line(x, y, 0.6f, 0.55f, 0.8f, 0.9f, 0.09f);
            return head || torso || arms || legs ? 1f : 0f;
        }

        static float CarShape(float x, float y)
        {
            bool wheel = Ellipse(x, y, 0.22f, 0.8f, 0.1f, 0.18f) || Ellipse(x, y, 0.78f, 0.8f, 0.1f, 0.18f);
            if (Ellipse(x, y, 0.22f, 0.8f, 0.045f, 0.08f) || Ellipse(x, y, 0.78f, 0.8f, 0.045f, 0.08f)) return 0.6f;
            bool window = (Rect(x, y, 0.32f, 0.2f, 0.49f, 0.42f) || Rect(x, y, 0.52f, 0.2f, 0.68f, 0.42f));
            if (window) return 0.35f;
            bool cabin = Rect(x, y, 0.28f, 0.12f, 0.72f, 0.5f) && !(x < 0.34f && y < 0.12f + (0.34f - x) * 6f) && !(x > 0.66f && y < 0.12f + (x - 0.66f) * 6f);
            bool body = Rect(x, y, 0.03f, 0.45f, 0.97f, 0.78f);
            return cabin || body || wheel ? 1f : 0f;
        }

        static float BikeShape(float x, float y)
        {
            float d1 = new Vector2((x - 0.22f) / 0.2f, (y - 0.68f) / 0.31f).magnitude, d2 = new Vector2((x - 0.78f) / 0.2f, (y - 0.68f) / 0.31f).magnitude;
            bool rims = Mathf.Abs(d1 - 1f) < 0.12f || Mathf.Abs(d2 - 1f) < 0.12f;
            bool frame = Line(x, y, 0.22f, 0.68f, 0.45f, 0.35f, 0.035f) || Line(x, y, 0.45f, 0.35f, 0.72f, 0.35f, 0.035f) ||
                         Line(x, y, 0.72f, 0.35f, 0.78f, 0.68f, 0.035f) || Line(x, y, 0.22f, 0.68f, 0.5f, 0.68f, 0.035f) ||
                         Line(x, y, 0.5f, 0.68f, 0.45f, 0.35f, 0.035f) || Line(x, y, 0.5f, 0.68f, 0.72f, 0.35f, 0.035f) ||
                         Line(x, y, 0.45f, 0.35f, 0.42f, 0.2f, 0.035f) || Line(x, y, 0.36f, 0.18f, 0.5f, 0.18f, 0.05f) ||
                         Line(x, y, 0.72f, 0.35f, 0.7f, 0.15f, 0.035f) || Line(x, y, 0.64f, 0.12f, 0.78f, 0.15f, 0.035f);
            return rims || frame ? 1f : 0f;
        }

        // the player, seen from the front, arms and legs spread as the water carries them (y = 0 at the top)
        static Texture2D PaintHero(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    Color acc = Color.clear;
                    for (int k = 0; k < 4; k++)
                    {
                        var c = HeroColor((x + 0.25f + 0.5f * (k & 1)) / w, 1f - (y + 0.25f + 0.5f * (k >> 1)) / h);
                        acc += new Color(c.r * c.a, c.g * c.a, c.b * c.a, c.a);
                    }
                    px[y * w + x] = acc.a > 0 ? new Color(acc.r / acc.a, acc.g / acc.a, acc.b / acc.a, acc.a / 4f) : Color.clear;
                }
            tex.SetPixels(px); tex.Apply();
            return tex;
        }

        // the player, seen from the front, arms and legs spread as the water carries them (y = 0 at the top)
        static Color HeroColor(float x, float y)
        {
            var skin = new Color(0.86f, 0.68f, 0.56f); var hairC = new Color(0.22f, 0.15f, 0.1f);
            var jacket = new Color(0.78f, 0.22f, 0.16f); var jeans = new Color(0.2f, 0.27f, 0.42f); var shoe = new Color(0.12f, 0.12f, 0.13f);
            if (Ellipse(x, y, 0.45f, 0.1f, 0.024f, 0.008f) || Ellipse(x, y, 0.55f, 0.1f, 0.024f, 0.008f)) return new Color(0.25f, 0.15f, 0.12f);   // closed eyes
            if (Ellipse(x, y, 0.5f, 0.138f, 0.03f, 0.012f)) return new Color(0.45f, 0.2f, 0.2f);                                              // mouth
            bool hair = Ellipse(x, y, 0.5f, 0.065f, 0.12f, 0.055f) || Line(x, y, 0.41f, 0.05f, 0.33f, 0.0f, 0.03f) || Line(x, y, 0.59f, 0.05f, 0.69f, 0.01f, 0.03f);
            if (hair && y < 0.08f) return hairC;
            if (Ellipse(x, y, 0.5f, 0.105f, 0.095f, 0.065f) || Rect(x, y, 0.46f, 0.16f, 0.54f, 0.2f)) return skin;
            if (Ellipse(x, y, 0.04f, 0.065f, 0.035f, 0.025f) || Ellipse(x, y, 0.96f, 0.1f, 0.035f, 0.025f)) return skin;   // hands
            bool torso = Ellipse(x, y, 0.5f, 0.33f, 0.15f, 0.15f) && y > 0.19f || Rect(x, y, 0.37f, 0.3f, 0.63f, 0.52f);
            if (torso) return Mathf.Abs(x - 0.5f) < 0.01f && y < 0.5f ? new Color(0.85f, 0.85f, 0.8f) : jacket;
            bool arms = Line(x, y, 0.38f, 0.24f, 0.18f, 0.2f, 0.045f) || Line(x, y, 0.18f, 0.2f, 0.05f, 0.08f, 0.04f) ||
                        Line(x, y, 0.62f, 0.24f, 0.82f, 0.22f, 0.045f) || Line(x, y, 0.82f, 0.22f, 0.95f, 0.12f, 0.04f);
            if (arms) return jacket * 0.9f + new Color(0, 0, 0, 0.1f);
            if (Ellipse(x, y, 0.24f, 0.95f, 0.05f, 0.025f) || Ellipse(x, y, 0.79f, 0.93f, 0.05f, 0.025f)) return shoe;
            bool legs = Line(x, y, 0.44f, 0.52f, 0.33f, 0.76f, 0.06f) || Line(x, y, 0.33f, 0.76f, 0.26f, 0.92f, 0.05f) ||
                        Line(x, y, 0.56f, 0.52f, 0.66f, 0.74f, 0.06f) || Line(x, y, 0.66f, 0.74f, 0.76f, 0.9f, 0.05f);
            if (legs) return jeans;
            return Color.clear;
        }

        static float BenchShape(float x, float y)
        {
            bool slats = Rect(x, y, 0.02f, 0.1f, 0.98f, 0.22f) || Rect(x, y, 0.02f, 0.3f, 0.98f, 0.42f) || Rect(x, y, 0.02f, 0.52f, 0.98f, 0.64f);
            bool legs = Rect(x, y, 0.1f, 0.1f, 0.18f, 0.98f) || Rect(x, y, 0.82f, 0.1f, 0.9f, 0.98f);
            return slats || legs ? 1f : 0f;
        }

        static float BubbleShape(float x, float y)
        {
            float d = new Vector2(x - 0.5f, y - 0.5f).magnitude;
            if (d > 0.46f) return 0f;
            float rim = Mathf.Clamp01((d - 0.3f) / 0.16f);
            bool glint = Ellipse(x, y, 0.38f, 0.36f, 0.08f, 0.06f);
            return glint ? 1f : 0.15f + 0.75f * rim;
        }
    }
}
