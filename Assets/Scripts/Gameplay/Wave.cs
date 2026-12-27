using Stralau.World;
using UnityEngine;

namespace Stralau.Gameplay
{
    /// <summary>
    /// The big wave. It sweeps west → east along the Spree valley and hits Alt-Stralau 13 at 30:00.
    /// Starts 90 s before that from far west, so the last minute and a half you can see it coming.
    /// </summary>
    public class Wave : MonoBehaviour
    {
        public const float Speed = 24f;            // m/s
        public const float LeadTime = 90f;         // seconds visible before impact
        public float Height = 30f;
        public bool Active { get; private set; }
        public float FrontX { get; private set; } = -99999f;
        AudioSource roar, siren;
        GameObject body;

        public void Build()
        {
            var mb = new MeshBuilder();
            const float halfZ = 6000f, back = 9000f;
            float h = Height;
            // profile in x (front at x=0): curling face, crest, long flat plateau behind
            Vector2[] prof =
            {
                new Vector2(18, -8), new Vector2(10, 0.3f * h), new Vector2(4, 0.62f * h), new Vector2(3, 0.86f * h),
                new Vector2(-2, 1.0f * h), new Vector2(-10, 0.97f * h), new Vector2(-30, 0.9f * h), new Vector2(-back, 0.9f * h)
            };
            for (int i = 0; i + 1 < prof.Length; i++)
            {
                var a = prof[i]; var b = prof[i + 1];
                Material m = i >= 2 && i <= 4 ? Mats.Foam : Mats.WaveBody;
                // quad facing +x/up (towards the viewer in front of the wave)
                var p0 = new Vector3(a.x, a.y, -halfZ); var p1 = new Vector3(b.x, b.y, -halfZ);
                var p2 = new Vector3(b.x, b.y, halfZ); var p3 = new Vector3(a.x, a.y, halfZ);
                Vector3 n = Vector3.Cross(p1 - p0, p2 - p0);
                if (n.x + n.y < 0) mb.Quad(m, p0, p3, p2, p1, new Vector2(0, a.y * 0.05f), new Vector2(halfZ * 0.01f, a.y * 0.05f), new Vector2(halfZ * 0.01f, b.y * 0.05f), new Vector2(0, b.y * 0.05f));
                else mb.Quad(m, p0, p1, p2, p3, new Vector2(0, a.y * 0.05f), new Vector2(0, b.y * 0.05f), new Vector2(halfZ * 0.01f, b.y * 0.05f), new Vector2(halfZ * 0.01f, a.y * 0.05f));
            }
            body = mb.Build("Wave mesh", transform, false);
            body.isStatic = false;
            body.SetActive(false);

            roar = Audio.Sfx.Loop(gameObject, Audio.Sfx.WaveRoar, 0f, false);
            var sirenHost = new GameObject("Sirens");
            sirenHost.transform.SetParent(transform, false);
            siren = Audio.Sfx.Loop(sirenHost, Audio.Sfx.Siren, 0f, false);
        }

        void Update()
        {
            var gm = GameManager.I;
            if (gm == null || gm.Phase == Phase.Intro) return;
            float tToImpact = GameManager.Duration - gm.Elapsed;      // seconds until it reaches x=0
            float x = -tToImpact * Speed;
            Active = tToImpact < LeadTime || gm.Phase == Phase.Dead && Active;
            FrontX = Active ? x : -99999f;
            body.SetActive(Active);
            transform.position = new Vector3(x, 0, 0);

            var player = gm.Player;
            float dist = player ? Mathf.Abs(player.transform.position.x - x) : 9999f;
            roar.volume = Active ? Mathf.Clamp01(1.2f - dist / 1400f) : 0f;
            // civil-defence sirens from 5 minutes before impact
            siren.volume = tToImpact < 300f && gm.Phase == Phase.Playing ? 0.18f : Mathf.MoveTowards(siren.volume, 0, Time.deltaTime);

            // the last seconds: the player turns to see the wall of water coming down the valley
            if (player != null)
            {
                float ahead = player.transform.position.x - x;
                player.WaveDread = gm.Phase == Phase.Playing && Active && !player.Rescued && !player.InBoat && ahead < 170f
                    ? Mathf.Clamp01(1f - (ahead - 2f) / 168f) : 0f;
            }
            if (gm.Phase == Phase.Playing && Active && player != null && player.transform.position.x < x + 2f && !player.Rescued)
                gm.Die(Story.WaveEnd, true);
        }
    }
}
