using UnityEngine;

namespace Stralau.Gameplay
{
    /// <summary>
    /// Keeps the game from running the laptop hot: a 60 fps cap, 30 fps in the pause menu, 10 fps and an
    /// automatic pause while the window is in the background, and a Low / Medium / High graphics setting
    /// (shadows, lights, anti-aliasing) chosen in the pause menu and remembered between runs.
    /// </summary>
    public class Performance : MonoBehaviour
    {
        public enum Level { Low, Medium, High }

        const string Pref = "graphics";
        public static Level Current { get; private set; } = Level.Medium;

        /// <summary>Camera position this frame; characters farther than <see cref="AnimDistance"/> skip their animation.</summary>
        public static Vector3 Eye;
        public static float AnimDistance = 90f;

        bool focused = true;

        void Awake()
        {
            QualitySettings.vSyncCount = 0;   // the frame cap below does the pacing
            Apply((Level)Mathf.Clamp(PlayerPrefs.GetInt(Pref, (int)Level.Medium), 0, 2));
        }

        public static void Cycle()
        {
            Apply((Level)(((int)Current + 1) % 3));
            PlayerPrefs.SetInt(Pref, (int)Current);
            PlayerPrefs.Save();
        }

        public static void Apply(Level level)
        {
            Current = level;
            switch (level)
            {
                case Level.Low:
                    QualitySettings.shadowDistance = 45f;
                    QualitySettings.shadowCascades = 1;
                    QualitySettings.shadowResolution = ShadowResolution.Low;
                    QualitySettings.pixelLightCount = 2;
                    QualitySettings.antiAliasing = 0;
                    QualitySettings.lodBias = 0.6f;
                    AnimDistance = 50f;
                    break;
                case Level.Medium:
                    QualitySettings.shadowDistance = 80f;
                    QualitySettings.shadowCascades = 2;
                    QualitySettings.shadowResolution = ShadowResolution.Medium;
                    QualitySettings.pixelLightCount = 4;
                    QualitySettings.antiAliasing = 0;
                    QualitySettings.lodBias = 1f;
                    AnimDistance = 90f;
                    break;
                default:
                    QualitySettings.shadowDistance = 140f;
                    QualitySettings.shadowCascades = 4;
                    QualitySettings.shadowResolution = ShadowResolution.High;
                    QualitySettings.pixelLightCount = 6;
                    QualitySettings.antiAliasing = 2;
                    QualitySettings.lodBias = 1.5f;
                    AnimDistance = 150f;
                    break;
            }
        }

        void OnApplicationFocus(bool hasFocus)
        {
            focused = hasFocus;
            var gm = GameManager.I;
            // switching to another window pauses the game, so the clock doesn't run on without you
            if (!hasFocus && gm != null && !GameManager.Unattended && gm.Phase == Phase.Playing) gm.Paused = true;
        }

        void Update()
        {
            var gm = GameManager.I;
            bool unattended = GameManager.Unattended;
            int fps = 60;
            if (!unattended)
            {
                if (!focused) fps = 10;
                else if (gm != null && (gm.Paused || gm.Phase == Phase.Dead || gm.Phase == Phase.Won) && !(gm.Phase == Phase.Dead && gm.CaughtByWave)) fps = 30;
            }
            if (Application.targetFrameRate != fps) Application.targetFrameRate = fps;

            var cam = gm != null && gm.Player != null ? gm.Player.Cam : Camera.main;
            if (cam != null) Eye = cam.transform.position;
        }
    }
}
