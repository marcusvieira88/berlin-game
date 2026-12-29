using System.Collections.Generic;
using UnityEngine;

namespace Stralau.World
{
    /// <summary>
    /// All materials and textures are generated at runtime (no external art needed).
    /// Material templates in Resources/Materials make sure the Standard shader variants
    /// (opaque / cutout / fade / transparent / emission) survive into player builds.
    /// </summary>
    public static class Mats
    {
        static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();

        public static Material Facade(int variant) => Get("facade" + variant, () =>
        {
            Color[] tints =
            {
                new Color(0.93f, 0.90f, 0.82f), new Color(0.86f, 0.80f, 0.68f), new Color(0.80f, 0.78f, 0.75f),
                new Color(0.78f, 0.66f, 0.55f), new Color(0.92f, 0.92f, 0.90f), new Color(0.70f, 0.72f, 0.70f),
                new Color(0.86f, 0.74f, 0.58f), new Color(0.66f, 0.55f, 0.48f)
            };
            var m = Opaque(tints[variant % tints.Length], 0.15f);
            m.mainTexture = variant % 3 == 2 ? WindowTex(true) : WindowTex(false);
            return m;
        });

        /// <summary>Facade in a given plaster colour (OSM building:colour or a Berlin palette), with windows.</summary>
        public static Material FacadeTint(Color c, bool tall) => Get("facadeT" + c + tall, () =>
        {
            var m = Opaque(c, 0.15f);
            m.mainTexture = WindowTex(tall);
            return m;
        });

        /// <summary>Clay or concrete roof tiles in rows.</summary>
        public static Material RoofTiles(Color c) => Get("tiles" + c, () =>
        {
            var m = Opaque(Color.white, 0.12f);
            var t = NewTex(32, 32);
            var rng = new System.Random(c.GetHashCode());
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                {
                    float row = (y % 8) / 8f;
                    float k = 0.82f + 0.18f * row - ((x + (y / 8) * 4) % 8 == 0 ? 0.12f : 0f) + (float)rng.NextDouble() * 0.05f;
                    t.SetPixel(x, y, new Color(c.r * k, c.g * k, c.b * k, 1));
                }
            t.Apply();
            m.mainTexture = t;
            return m;
        });

        /// <summary>Packed earth / fine gravel of the paths along the Spree.</summary>
        public static Material Earth => Get("earth", () => { var m = Opaque(new Color(0.55f, 0.45f, 0.33f), 0.03f); m.mainTexture = NoiseTex(128, 0.3f); return m; });

        public static Material Soffit => Get("soffit", () => Opaque(new Color(0.72f, 0.7f, 0.66f), 0.05f));   // the underside of a roof overhang
        public static Material Roof => Get("roof", () => { var m = Opaque(new Color(0.32f, 0.31f, 0.30f), 0.05f); m.mainTexture = NoiseTex(64, 0.25f); return m; });
        public static Material Plaster => Get("plaster", () => { var m = Opaque(new Color(0.94f, 0.94f, 0.92f), 0.1f); m.mainTexture = NoiseTex(128, 0.06f); return m; });
        public static Material PlasterInner => Get("plasterInner", () => { var m = Opaque(new Color(0.88f, 0.87f, 0.84f), 0.05f); m.mainTexture = NoiseTex(128, 0.05f); return m; });
        public static Material Anthracite => Get("anthracite", () => Opaque(new Color(0.16f, 0.17f, 0.18f), 0.45f, 0.4f));
        public static Material Glass => Get("glass", () => Transparent(new Color(0.55f, 0.68f, 0.75f, 0.28f), 0.95f));
        public static Material BalconyGlass => Get("balconyGlass", () => Transparent(new Color(0.75f, 0.85f, 0.88f, 0.22f), 0.9f));
        public static Material Parquet => Get("parquet", () => { var m = Opaque(Color.white, 0.35f); m.mainTexture = ParquetTex(); return m; });
        public static Material Tiles => Get("tiles", () => { var m = Opaque(Color.white, 0.5f); m.mainTexture = TileTex(new Color(0.72f, 0.72f, 0.70f), new Color(0.55f, 0.55f, 0.54f), 8); return m; });
        public static Material Concrete => Get("concrete", () => { var m = Opaque(new Color(0.62f, 0.62f, 0.60f), 0.08f); m.mainTexture = NoiseTex(128, 0.18f); return m; });
        public static Material ConcreteDark => Get("concreteDark", () => { var m = Opaque(new Color(0.42f, 0.42f, 0.41f), 0.12f); m.mainTexture = NoiseTex(128, 0.2f); return m; });
        public static Material GarageFloor => Get("garageFloor", () => { var m = Opaque(new Color(0.5f, 0.52f, 0.5f), 0.3f); m.mainTexture = NoiseTex(128, 0.15f); return m; });
        public static Material PaintWhite => Get("paintWhite", () => Opaque(new Color(0.9f, 0.9f, 0.85f), 0.2f));
        public static Material PaintYellow => Get("paintYellow", () => Opaque(new Color(0.95f, 0.78f, 0.1f), 0.2f));
        public static Material Wood => Get("wood", () => { var m = Opaque(new Color(0.55f, 0.38f, 0.24f), 0.3f); m.mainTexture = WoodTex(); return m; });
        public static Material DoorWood => Get("doorWood", () => { var m = Opaque(new Color(0.85f, 0.83f, 0.78f), 0.35f); return m; });
        public static Material Metal => Get("metal", () => Opaque(new Color(0.55f, 0.57f, 0.6f), 0.6f, 0.8f));
        public static Material Mesh => Get("mesh", () => { var m = Cutout(new Color(0.6f, 0.6f, 0.62f)); m.mainTexture = MeshTex(); m.mainTextureScale = new Vector2(6, 6); return m; });
        /// <summary>Anthracite double-bar mesh fence panel (Doppelstabmatte): one texture tile = 1 m wide, 1 m high.</summary>
        public static Material BarFence => Get("barFence", () => { var m = Cutout(new Color(0.2f, 0.21f, 0.23f)); m.mainTexture = BarFenceTex(); return m; });
        public static Material Fabric(Color c) => Get("fabric" + c, () => Opaque(c, 0.05f));
        public static Material Asphalt => Get("asphalt", () => { var m = Opaque(new Color(0.27f, 0.27f, 0.28f), 0.02f); m.mainTexture = NoiseTex(128, 0.18f); return m; });
        public static Material Sidewalk => Get("sidewalk", () => { var m = Opaque(Color.white, 0.05f); m.mainTexture = TileTex(new Color(0.62f, 0.60f, 0.57f), new Color(0.48f, 0.47f, 0.45f), 4); return m; });
        /// <summary>Berlin "Mosaikpflaster": small grey granite setts, the strip along the kerb and round tree pits.</summary>
        public static Material Mosaic => Get("mosaic", () => { var m = Opaque(Color.white, 0.08f); m.mainTexture = TileTex(new Color(0.50f, 0.49f, 0.48f), new Color(0.33f, 0.32f, 0.31f), 16); return m; });
        /// <summary>The red concrete pavers of a Berlin cycle track on the pavement (Hochbordradweg).</summary>
        public static Material BikeRed => Get("bikeRed", () => { var m = Opaque(Color.white, 0.06f); m.mainTexture = TileTex(new Color(0.62f, 0.27f, 0.22f), new Color(0.45f, 0.2f, 0.17f), 8); return m; });
        /// <summary>Granite kerb stones (Bordsteine).</summary>
        public static Material Tactile => Get("tactile", () => { var m = Opaque(Color.white, 0.1f); m.mainTexture = TileTex(new Color(0.86f, 0.86f, 0.83f), new Color(0.66f, 0.66f, 0.64f), 12); return m; });   // ribbed light slabs at lowered kerbs
        public static Material Kerb => Get("kerb", () => { var m = Opaque(new Color(0.70f, 0.70f, 0.69f), 0.12f); m.mainTexture = NoiseTex(128, 0.22f); return m; });
        public static Material Gravel => Get("gravel", () => { var m = Opaque(new Color(0.66f, 0.60f, 0.50f), 0.05f); m.mainTexture = NoiseTex(128, 0.3f); return m; });
        public static Material PierWood => Get("pierWood", () => { var m = Opaque(new Color(0.45f, 0.33f, 0.22f), 0.2f); m.mainTexture = WoodTex(); return m; });
        public static Material Trunk => Get("trunk", () => Opaque(new Color(0.30f, 0.24f, 0.18f), 0.05f));
        public static Material Leaves(int v) => Get("leaves" + v, () =>
        {
            Color[] c = { new Color(0.24f, 0.38f, 0.16f), new Color(0.30f, 0.42f, 0.18f), new Color(0.20f, 0.33f, 0.15f) };
            var m = Opaque(c[v % 3], 0.05f); m.mainTexture = NoiseTex(64, 0.35f); return m;
        });
        public static Material HullWhite => Get("hullWhite", () => Opaque(new Color(0.92f, 0.93f, 0.95f), 0.6f));
        public static Material HullBlue => Get("hullBlue", () => Opaque(new Color(0.10f, 0.22f, 0.45f), 0.6f));
        public static Material HullRed => Get("hullRed", () => Opaque(new Color(0.62f, 0.12f, 0.10f), 0.6f));
        public static Material Water => Get("water", () => { var m = Transparent(new Color(0.12f, 0.19f, 0.18f, 0.88f), 0.82f); m.mainTexture = NoiseTex(256, 0.25f); m.mainTextureScale = new Vector2(80, 80); return m; });
        public static Material InteriorWater => Get("interiorWater", () => { var m = Transparent(new Color(0.16f, 0.19f, 0.14f, 0.85f), 0.7f); m.mainTexture = NoiseTex(256, 0.25f); m.mainTextureScale = new Vector2(4, 4); return m; });
        public static Material Foam => Get("foam", () => { var m = Emissive(new Color(0.8f, 0.88f, 0.88f), 0.45f); m.mainTexture = NoiseTex(256, 0.45f); m.mainTextureScale = new Vector2(30, 3); return m; });
        public static Material WaveBody => Get("waveBody", () => { var m = Opaque(new Color(0.12f, 0.22f, 0.22f), 0.85f); m.mainTexture = NoiseTex(256, 0.3f); m.mainTextureScale = new Vector2(60, 6); return m; });
        public static Material ExitSign => Get("exit", () => Emissive(new Color(0.1f, 0.9f, 0.3f), 2.5f));
        public static Material LampOn => Get("lampOn", () => Emissive(new Color(1f, 0.85f, 0.6f), 1.8f));
        public static Material RedLight => Get("redLight", () => Emissive(new Color(1f, 0.1f, 0.05f), 3f));
        public static Material Highlight => Get("highlight", () => Emissive(new Color(1f, 0.75f, 0.2f), 1.2f));
        public static Material Paper => Get("paper", () => Opaque(new Color(0.96f, 0.95f, 0.88f), 0.05f));
        public static Material Black => Get("black", () => Opaque(new Color(0.05f, 0.05f, 0.05f), 0.6f));
        public static Material Brick => Get("brick", () => { var m = Opaque(Color.white, 0.05f); m.mainTexture = BrickTex(); return m; });
        /// <summary>The brick texture tinted (darker red-brown for the old factory, warmer for the Speicher).</summary>
        public static Material BrickTinted(Color tint) => Get("brickT" + tint, () => { var m = Opaque(tint, 0.05f); m.mainTexture = BrickTex(); return m; });
        public static Material Colored(Color c, float gloss = 0.3f) => Get("col" + c + gloss, () => Opaque(c, gloss));
        /// <summary>Cached metallic paint (cars, trains, steel).</summary>
        public static Material Metallic(Color c, float gloss, float metal) => Get("met" + c + gloss + "/" + metal, () => Opaque(c, gloss, metal));

        public static Material Skin(Color c) => Get("skin" + c, () => Opaque(c, 0.25f));
        public static Material Plaid(Color a, Color b) => Get("plaid" + a + b, () =>
        {
            var m = Opaque(Color.white, 0.05f);
            var t = NewTex(32, 32);
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                {
                    bool bx = (x / 4) % 2 == 0, by = (y / 4) % 2 == 0;
                    Color c = bx && by ? a : (bx || by ? Color.Lerp(a, b, 0.5f) : b);
                    if (x % 8 == 0 || y % 8 == 0) c = Color.Lerp(c, Color.white, 0.5f);
                    t.SetPixel(x, y, c);
                }
            t.Apply();
            t.filterMode = FilterMode.Point;
            m.mainTexture = t;
            m.mainTextureScale = new Vector2(3, 3);
            return m;
        });

        // ------------------------------------------------------------------ material factories
        static Material Get(string key, System.Func<Material> make)
        {
            if (!cache.TryGetValue(key, out var m) || m == null)
            {
                m = make();
                m.name = key;
                cache[key] = m;
            }
            return m;
        }

        static Material Template(string name, string fallbackShader = "Standard")
        {
            var t = Resources.Load<Material>("Materials/" + name);
            if (t != null) return new Material(t);
            return new Material(Shader.Find(fallbackShader));
        }

        public static Material Opaque(Color c, float smooth, float metal = 0f)
        {
            var m = Template("Opaque");
            m.color = c;
            m.SetFloat("_Glossiness", smooth);
            m.SetFloat("_Metallic", metal);
            m.enableInstancing = true;
            return m;
        }

        public static Material Transparent(Color c, float smooth)
        {
            var m = Template("Transparent");
            m.SetFloat("_Mode", 3);
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.DisableKeyword("_ALPHATEST_ON");
            m.DisableKeyword("_ALPHABLEND_ON");
            m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            m.renderQueue = 3000;
            m.color = c;
            m.SetFloat("_Glossiness", smooth);
            return m;
        }

        public static Material Cutout(Color c)
        {
            var m = Template("Cutout");
            m.SetFloat("_Mode", 1);
            m.SetFloat("_Cutoff", 0.5f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.renderQueue = 2450;
            m.color = c;
            return m;
        }

        public static Material Emissive(Color c, float intensity)
        {
            var m = Template("Emissive");
            m.color = c * 0.5f;
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c * intensity);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            return m;
        }

        // ------------------------------------------------------------------ procedural textures
        static Texture2D NewTex(int w, int h, bool repeat = true)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true);
            t.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Trilinear;
            t.anisoLevel = 4;
            return t;
        }

        public static Texture2D NoiseTex(int size, float amount)
        {
            var t = NewTex(size, size);
            var px = new Color32[size * size];
            var rng = new System.Random(size * 31 + (int)(amount * 1000));
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float n = Mathf.PerlinNoise(x * 0.08f, y * 0.08f) * 0.6f + (float)rng.NextDouble() * 0.4f;
                    byte v = (byte)(255 * Mathf.Clamp01(1f - amount + n * amount));
                    px[y * size + x] = new Color32(v, v, v, 255);
                }
            t.SetPixels32(px); t.Apply(true);
            return t;
        }

        /// <summary>One window bay (u: 0..1 per 3.4 m bay, v: 0..1 per floor).</summary>
        static Texture2D WindowTex(bool altbau)
        {
            const int W = 128, H = 128;
            var t = NewTex(W, H);
            var px = new Color32[W * H];
            var rng = new System.Random(altbau ? 3 : 7);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float u = x / (float)W, v = y / (float)H;
                    Color c = Color.white * (0.92f + (float)rng.NextDouble() * 0.08f);
                    float wx0 = altbau ? 0.3f : 0.22f, wx1 = altbau ? 0.7f : 0.78f;
                    float wy0 = altbau ? 0.22f : 0.28f, wy1 = altbau ? 0.86f : 0.82f;
                    bool frame = u > wx0 - 0.03f && u < wx1 + 0.03f && v > wy0 - 0.03f && v < wy1 + 0.03f;
                    bool glass = u > wx0 && u < wx1 && v > wy0 && v < wy1;
                    if (frame) c = altbau ? new Color(0.85f, 0.84f, 0.8f) : new Color(0.25f, 0.26f, 0.27f);
                    if (glass)
                    {
                        float refl = 0.18f + 0.25f * v + 0.05f * Mathf.PerlinNoise(u * 4, v * 4);
                        c = new Color(refl * 0.7f, refl * 0.85f, refl, 1);
                        if (Mathf.Abs(u - 0.5f) < 0.012f || (altbau && Mathf.Abs(v - 0.68f) < 0.012f)) c = new Color(0.8f, 0.8f, 0.78f);
                    }
                    if (altbau && v > 0.02f && v < 0.06f) c *= 0.85f; // cornice line
                    px[y * W + x] = c;
                }
            t.SetPixels32(px); t.Apply(true);
            return t;
        }

        static Texture2D ParquetTex()
        {
            const int S = 256;
            var t = NewTex(S, S);
            var px = new Color32[S * S];
            var rng = new System.Random(11);
            float[] plank = new float[16];
            for (int i = 0; i < 16; i++) plank[i] = (float)rng.NextDouble();
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    int row = x / 16;
                    float off = plank[row] * S;
                    bool seam = x % 16 == 0 || ((int)(y + off) % 128) == 0;
                    float grain = Mathf.PerlinNoise(x * 0.5f, (y + off) * 0.03f);
                    Color c = Color.Lerp(new Color(0.55f, 0.40f, 0.26f), new Color(0.72f, 0.55f, 0.36f), grain * 0.6f + plank[row] * 0.4f);
                    if (seam) c *= 0.6f;
                    px[y * S + x] = c;
                }
            t.SetPixels32(px); t.Apply(true);
            return t;
        }

        static Texture2D WoodTex()
        {
            const int S = 128;
            var t = NewTex(S, S);
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float g = Mathf.PerlinNoise(x * 0.04f, y * 0.6f);
                    float c = 0.75f + 0.25f * g;
                    if (y % 32 == 0) c *= 0.55f;
                    px[y * S + x] = new Color(c, c, c);
                }
            t.SetPixels32(px); t.Apply(true);
            return t;
        }

        static Texture2D TileTex(Color a, Color grout, int tiles)
        {
            const int S = 128;
            var t = NewTex(S, S);
            var px = new Color32[S * S];
            var rng = new System.Random(5);
            int step = S / tiles;
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    bool g = x % step == 0 || y % step == 0;
                    float n = 0.93f + 0.07f * (float)rng.NextDouble();
                    px[y * S + x] = g ? grout : a * n;
                }
            t.SetPixels32(px); t.Apply(true);
            return t;
        }

        static Texture2D BrickTex()
        {
            const int S = 128;
            var t = NewTex(S, S);
            var px = new Color32[S * S];
            var rng = new System.Random(9);
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    int row = y / 8;
                    int xo = (x + (row % 2) * 16) % 32;
                    bool mortar = y % 8 == 0 || xo == 0;
                    float n = 0.85f + 0.15f * Mathf.PerlinNoise(x * 0.3f + row * 7, row * 3.1f);
                    px[y * S + x] = mortar ? new Color(0.75f, 0.72f, 0.66f) : new Color(0.62f * n, 0.30f * n, 0.22f * n);
                    _ = rng;
                }
            t.SetPixels32(px); t.Apply(true);
            return t;
        }

        static Texture2D BarFenceTex()
        {
            const int S = 64;
            var t = NewTex(S, S);
            t.wrapMode = TextureWrapMode.Clamp;
            t.wrapModeU = TextureWrapMode.Repeat;
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    bool vert = x % 4 == 0;                                  // vertical wires every ~6 cm
                    int yy = y % 13;                                          // pairs of horizontal wires every 20 cm
                    bool hor = yy == 2 || yy == 4 || y < 2 || y > S - 3;
                    px[y * S + x] = vert || hor ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 0);
                }
            t.SetPixels32(px); t.Apply(true);
            return t;
        }

        static Texture2D MeshTex()
        {
            const int S = 32;
            var t = NewTex(S, S);
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    bool wire = (x + y) % 16 < 2 || (x - y + 64) % 16 < 2;
                    px[y * S + x] = wire ? new Color32(200, 200, 200, 255) : new Color32(0, 0, 0, 0);
                }
            t.SetPixels32(px); t.Apply(true);
            return t;
        }

        /// <summary>Texture with printed text-like lines, used for notes/signs.</summary>
        public static Texture2D SignTex(Color bg, Color fg)
        {
            const int S = 64;
            var t = NewTex(S, S, false);
            var px = new Color32[S * S];
            for (int i = 0; i < px.Length; i++) px[i] = bg;
            t.SetPixels32(px); t.Apply(true);
            _ = fg;
            return t;
        }
    }
}
