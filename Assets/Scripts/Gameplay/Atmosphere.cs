using Stralau.World;
using UnityEngine;

namespace Stralau.Gameplay
{
    /// <summary>
    /// A late December afternoon turning into a storm: low sun, thickening haze and rain, lightning
    /// near the end. Also darkens ambient light indoors / underground and handles underwater fog.
    /// </summary>
    public class Atmosphere : MonoBehaviour
    {
        Light sun;
        Material sky;
        ParticleSystem rain;
        AudioSource rainAudio;
        float ambientInside = 1f;
        float flash;
        float nextFlash = 20f;

        public void Build()
        {
            var sunGo = new GameObject("Sun (afternoon)");
            sunGo.transform.SetParent(transform, false);
            sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.85f;
            // low winter sun from the south-west at about 3 pm in Berlin
            sun.transform.rotation = Quaternion.Euler(14f, 40f, 0f);
            sun.color = new Color(1f, 0.82f, 0.62f);
            sun.intensity = 1.1f;
            RenderSettings.sun = sun;

            var tmpl = Resources.Load<Material>("Materials/Sky");
            sky = tmpl != null ? new Material(tmpl) : new Material(Shader.Find("Skybox/Procedural"));
            sky.SetFloat("_SunSize", 0.05f);
            sky.SetFloat("_AtmosphereThickness", 1.2f);
            sky.SetColor("_GroundColor", new Color(0.33f, 0.33f, 0.32f));
            sky.SetFloat("_Exposure", 1.1f);
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;

            var rainGo = new GameObject("Rain");
            rainGo.transform.SetParent(transform, false);
            rain = rainGo.AddComponent<ParticleSystem>();
            var main = rain.main;
            main.loop = true;
            main.startLifetime = 1.2f;
            main.startSpeed = 18f;
            main.startSize = 0.012f;
            main.maxParticles = 6000;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new Color(0.75f, 0.8f, 0.85f, 0.3f);
            var shape = rain.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(40, 40, 1);   // rotated 90° about x → a flat 40×40 m emitter, drops fall down
            shape.rotation = new Vector3(90, 0, 0);
            var em = rain.emission;
            em.rateOverTime = 0;
            var r = rain.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.lengthScale = 6f;
            var rm = Resources.Load<Material>("Materials/Rain");
            r.sharedMaterial = rm != null ? new Material(rm) : new Material(Shader.Find("Sprites/Default"));
            rain.Play();
            rainAudio = Audio.Sfx.Loop(gameObject, Audio.Sfx.Rain, 0f, false);
        }

        void LateUpdate()
        {
            var gm = GameManager.I;
            if (gm == null) return;
            float storm = Mathf.Clamp01(gm.Elapsed / GameManager.Duration);
            var player = gm.Player;
            Vector3 pp = player ? player.Cam.transform.position : Vector3.zero;

            // lightning in the last third
            if (storm > 0.55f && gm.Phase == Phase.Playing && gm.Elapsed > nextFlash)
            {
                flash = 1f;
                nextFlash = gm.Elapsed + Random.Range(12f, 35f) * Mathf.Lerp(1f, 0.4f, storm);
                Audio.Sfx.Play(Audio.Sfx.Rumble, pp + Random.onUnitSphere * 30f, 0.8f);
            }
            flash = Mathf.MoveTowards(flash, 0, Time.deltaTime * 4f);

            sun.intensity = Mathf.Lerp(1.15f, 0.35f, storm) + flash * 2.5f;
            sun.color = Color.Lerp(new Color(1f, 0.82f, 0.62f), new Color(0.75f, 0.78f, 0.85f), storm);
            sky.SetFloat("_AtmosphereThickness", Mathf.Lerp(1.2f, 2.8f, storm));
            sky.SetFloat("_Exposure", Mathf.Lerp(1.1f, 0.45f, storm) + flash);
            sky.SetColor("_SkyTint", Color.Lerp(new Color(0.55f, 0.6f, 0.7f), new Color(0.35f, 0.37f, 0.4f), storm));

            // indoor / underground ambient
            bool underground = player && Site.InUnderground(pp) && pp.y < Site.GroundY - 0.3f;
            bool indoors = player && !underground && Site.HouseAt(pp, 0.3f) >= 0 && pp.y > Site.GroundY - 0.2f && pp.y < Site.LevelY(Site.Roof) - 0.2f;
            float target = underground ? 0.1f : indoors ? 0.45f : 1f;
            ambientInside = Mathf.MoveTowards(ambientInside, target, Time.deltaTime * 1.5f);
            float amb = Mathf.Lerp(1f, 0.55f, storm) * ambientInside + flash * 0.5f;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.6f, 0.68f) * amb;
            RenderSettings.ambientEquatorColor = new Color(0.5f, 0.5f, 0.5f) * amb;
            RenderSettings.ambientGroundColor = new Color(0.25f, 0.24f, 0.22f) * amb;

            bool underwater = player && player.HeadUnderwater;
            if (underwater)
            {
                RenderSettings.fogColor = new Color(0.08f, 0.16f, 0.13f);
                RenderSettings.fogDensity = 0.18f;
            }
            else
            {
                RenderSettings.fogColor = Color.Lerp(new Color(0.7f, 0.68f, 0.64f), new Color(0.32f, 0.34f, 0.37f), storm) * (underground ? 0.2f : 1f);
                RenderSettings.fogDensity = Mathf.Lerp(0.00045f, 0.001f, storm) * (underground ? 12f : 1f);
            }
            if (player) player.Cam.backgroundColor = RenderSettings.fogColor;
            // glossy surfaces reflect the sky; there is no sky in a basement
            RenderSettings.reflectionIntensity = Mathf.Lerp(0.08f, 1f, Mathf.InverseLerp(0.1f, 1f, ambientInside)) * Mathf.Lerp(1f, 0.6f, storm);

            // rain follows the camera and stops under a roof
            rain.transform.position = pp + Vector3.up * 14f;
            var em = rain.emission;
            // any roof over your head (factory halls, shops, the church, cellars, a boat cabin) keeps the rain off,
            // not only the flats of Alt-Stralau 13
            if (player && Time.frameCount % 4 == 0) roofOver = RoofAbove(pp, player.transform);
            bool sheltered = underground || indoors || roofOver;
            float rate = sheltered ? 0f : Mathf.Lerp(300f, 4500f, storm);
            em.rateOverTime = rate;
            if (sheltered && rain.particleCount > 0) rain.Clear();
            rainAudio.volume = Mathf.Lerp(0.06f, 0.3f, storm) * (underground ? 0.15f : indoors || roofOver ? 0.4f : 1f);
        }

        bool roofOver;
        static readonly RaycastHit[] roofHits = new RaycastHit[8];
        /// <summary>Is there something solid (not a tree, not you) between the camera and the sky?</summary>
        public static bool RoofAbove(Vector3 from, Transform self)
        {
            // cast down from the sky: roofs face up and mesh colliders are only hit from the front
            int n = Physics.RaycastNonAlloc(from + Vector3.up * 80f, Vector3.down, roofHits, 79.7f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = roofHits[i].collider;
                if (c == null || c.transform.IsChildOf(self)) continue;
                if (c is TerrainCollider) continue;
                return true;
            }
            return false;
        }
    }
}
