using System;
using InfiniteRoad.Core;
using UnityEngine;

namespace InfiniteRoad.World
{
    // DayNightCycle slowly turns day into evening, night and dawn while the runner travels, then starts again.
    //  - It follows the run's clock (it stops when the game is paused) and always starts in the day
    //  - Sun colour and brightness, the sky, the haze (fog) and the ambient light all change together
    //  - At night house and vehicle windows glow warm yellow, and stars and a moon come out
    //  - It is never pitch dark: children must still see the road and the scenery
    // The look of "day" is whatever the scene was built with (GameBuilder's golden-hour light).
    public class DayNightCycle : MonoBehaviour
    {
        // The theme, for the window glass that glows at night (set by GameBuilder)
        [SerializeField] private WorldTheme theme;

        // ---------- One "look" of the world at a time of day ----------
        private struct Look
        {
            public Color sunColor;       // colour of the sunlight (moonlight at night)
            public float sunIntensity;   // brightness of that light
            public Color ambientSky;     // light from above
            public Color ambientEquator; // light from the sides
            public Color ambientGround;  // light bounced up from the ground
            public Color fog;            // colour of the haze in the distance
            public Color skyTint;        // tint of the painted sky (0.5 grey = unchanged)
            public float skyExposure;    // brightness of the painted sky
            public float night;          // 0 = full day, 1 = full night (windows, stars, moon)
        }

        // ---------- The cycle (seconds of running) ----------
        // Each step: how long a look stays, then how long it takes to blend into the next one.
        // Mostly day: a short night (about 35 s of darkness in a 188 s cycle) so the trip stays bright and fun.
        private const float DayHold = 90f;
        private const float EveningHold = 10f;
        private const float NightHold = 20f;
        private const float DawnHold = 8f;
        private const float BlendSeconds = 15f;

        // How warm and bright the windows glow at full night
        private static readonly Color WindowGlow = new Color(1f, 0.78f, 0.45f) * 1.6f;

        // Night counts as reached (for the "Night Runner" badge) at this much darkness
        private const float NightReachedLevel = 0.95f;

        // ---------- Stars and moon ----------
        private const int StarCount = 260;
        private const float SkyRadius = 230f;           // inside the camera's far plane (260 m)
        private const float StarMinSize = 0.5f;
        private const float StarMaxSize = 1.3f;
        private const float StarMinElevation = 8f;      // degrees above the horizon
        private const float StarMaxElevation = 80f;
        private const float MoonRadius = 7f;
        private static readonly Vector3 MoonDirection = new Vector3(0.45f, 0.4f, 0.8f); // ahead, up and to the right
        private static readonly Color MoonColor = new Color(1f, 0.97f, 0.88f);
        private const int MoonSegments = 24;
        private const int StarSeed = 7;                  // the same sky every run

        // Raised once per run when the night is reached
        public static event Action NightReached;

        private Look[] looks;                // day, evening, night, dawn
        private float[] holds;               // how long each look stays
        private float cycleLength;           // seconds for the whole day-night-day cycle
        private Light sun;                   // the scene's sun
        private Material skyMaterial;        // our own copy of the sky material (the original asset is never changed)
        private Material originalSky;        // the sky material the scene had
        private Color originalGlassGlow;     // the window glass's glow before we changed it
        private GameObject nightSky;         // stars and moon, hanging from the camera
        private Material nightSkyMaterial;   // their material (its transparency fades them in and out)
        private bool initialized;
        private bool nightCountedThisRun;
        private float lastNight = -1f;       // the darkness last applied (skip work when it has not changed)

        // Start: remember the scene's day look and build the night sky
        private void Start()
        {
            Initialize();
            if (GameManager.Instance != null) GameManager.Instance.StateChanged += OnStateChanged;
        }

        // OnDestroy: give back everything that was changed (in the editor the glass material is a saved file)
        private void OnDestroy()
        {
            if (GameManager.Instance != null) GameManager.Instance.StateChanged -= OnStateChanged;
            Restore();
        }

        // A new run starts in the day again, and may count a new night
        private void OnStateChanged(GameState oldState, GameState newState)
        {
            if (newState == GameState.Running && oldState == GameState.Ready) nightCountedThisRun = false;
        }

        // Update: works out the time of day from the run's clock and applies its look
        private void Update()
        {
            if (!initialized) return;
            GameManager game = GameManager.Instance;
            float runTime = game != null ? game.RunTime : 0f;
            Apply(LookAt(runTime));
        }

        // Captures the day look and creates the night sky (safe to call more than once)
        public void Initialize()
        {
            if (initialized) return;
            initialized = true;

            sun = RenderSettings.sun;
            originalSky = RenderSettings.skybox;
            if (originalSky != null)
            {
                skyMaterial = new Material(originalSky); // a copy: the saved sky asset never changes
                RenderSettings.skybox = skyMaterial;
            }
            if (theme != null && theme.glass != null)
            {
                originalGlassGlow = theme.glass.GetColor("_EmissionColor");
                // The editor switches the glow off on materials whose glow colour is black (the glass by day),
                // so switch it back on here: the colour alone then decides how bright the windows are
                theme.glass.EnableKeyword("_EMISSION");
                theme.glass.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            if (theme != null && theme.tailLight != null) theme.tailLight.EnableKeyword("_EMISSION"); // red rear lights shine at night too

            Look day = new Look
            {
                sunColor = sun != null ? sun.color : Color.white,
                sunIntensity = sun != null ? sun.intensity : 1f,
                ambientSky = RenderSettings.ambientSkyColor,
                ambientEquator = RenderSettings.ambientEquatorColor,
                ambientGround = RenderSettings.ambientGroundColor,
                fog = RenderSettings.fogColor,
                skyTint = skyMaterial != null && skyMaterial.HasProperty("_Tint") ? skyMaterial.GetColor("_Tint") : new Color(0.5f, 0.5f, 0.5f),
                skyExposure = skyMaterial != null && skyMaterial.HasProperty("_Exposure") ? skyMaterial.GetFloat("_Exposure") : 1f,
                night = 0f
            };
            Look evening = new Look
            {
                sunColor = new Color(1f, 0.52f, 0.32f), sunIntensity = day.sunIntensity * 0.7f,
                ambientSky = day.ambientSky * 0.7f, ambientEquator = new Color(0.72f, 0.48f, 0.4f), ambientGround = day.ambientGround * 0.7f,
                fog = new Color(0.82f, 0.56f, 0.46f), skyTint = new Color(0.6f, 0.44f, 0.4f), skyExposure = day.skyExposure * 0.8f, night = 0.2f
            };
            // Night: a deep blue sky (never black) and soft moonlight, so the road and the scenery are always easy to see
            Look night = new Look
            {
                sunColor = new Color(0.55f, 0.65f, 1f), sunIntensity = day.sunIntensity * 0.3f,
                ambientSky = new Color(0.24f, 0.29f, 0.48f), ambientEquator = new Color(0.17f, 0.2f, 0.34f), ambientGround = new Color(0.08f, 0.08f, 0.12f),
                fog = new Color(0.13f, 0.17f, 0.3f), skyTint = new Color(0.2f, 0.27f, 0.55f), skyExposure = day.skyExposure * 0.55f, night = 1f
            };
            Look dawn = new Look
            {
                sunColor = new Color(1f, 0.72f, 0.66f), sunIntensity = day.sunIntensity * 0.6f,
                ambientSky = day.ambientSky * 0.65f, ambientEquator = new Color(0.7f, 0.55f, 0.58f), ambientGround = day.ambientGround * 0.65f,
                fog = new Color(0.82f, 0.68f, 0.7f), skyTint = new Color(0.56f, 0.46f, 0.52f), skyExposure = day.skyExposure * 0.75f, night = 0.25f
            };

            looks = new[] { day, evening, night, dawn };
            holds = new[] { DayHold, EveningHold, NightHold, DawnHold };
            cycleLength = 0f;
            foreach (float hold in holds) cycleLength += hold + BlendSeconds;

            BuildNightSky();
        }

        // The look at a moment of the run: a held look, or a smooth blend between two
        private Look LookAt(float runTime)
        {
            float t = Mathf.Repeat(runTime, cycleLength);
            for (int i = 0; i < looks.Length; i++)
            {
                if (t < holds[i]) return looks[i];
                t -= holds[i];
                if (t < BlendSeconds) return Blend(looks[i], looks[(i + 1) % looks.Length], Mathf.SmoothStep(0f, 1f, t / BlendSeconds));
                t -= BlendSeconds;
            }
            return looks[0];
        }

        // A look part-way between two others (amount 0 = a, 1 = b)
        private static Look Blend(Look a, Look b, float amount)
        {
            return new Look
            {
                sunColor = Color.Lerp(a.sunColor, b.sunColor, amount),
                sunIntensity = Mathf.Lerp(a.sunIntensity, b.sunIntensity, amount),
                ambientSky = Color.Lerp(a.ambientSky, b.ambientSky, amount),
                ambientEquator = Color.Lerp(a.ambientEquator, b.ambientEquator, amount),
                ambientGround = Color.Lerp(a.ambientGround, b.ambientGround, amount),
                fog = Color.Lerp(a.fog, b.fog, amount),
                skyTint = Color.Lerp(a.skyTint, b.skyTint, amount),
                skyExposure = Mathf.Lerp(a.skyExposure, b.skyExposure, amount),
                night = Mathf.Lerp(a.night, b.night, amount)
            };
        }

        // Puts a look on the world: light, sky, haze, windows, stars
        private void Apply(Look look)
        {
            if (sun != null)
            {
                sun.color = look.sunColor;
                sun.intensity = look.sunIntensity;
            }
            RenderSettings.ambientSkyColor = look.ambientSky;
            RenderSettings.ambientEquatorColor = look.ambientEquator;
            RenderSettings.ambientGroundColor = look.ambientGround;
            RenderSettings.fogColor = look.fog;
            if (skyMaterial != null)
            {
                if (skyMaterial.HasProperty("_Tint")) skyMaterial.SetColor("_Tint", look.skyTint);
                if (skyMaterial.HasProperty("_Exposure")) skyMaterial.SetFloat("_Exposure", look.skyExposure);
            }

            // The rest only changes with the darkness: skip it while the darkness stays the same
            if (Mathf.Abs(look.night - lastNight) < 0.002f) return;
            lastNight = look.night;

            if (theme != null && theme.glass != null) theme.glass.SetColor("_EmissionColor", WindowGlow * look.night);

            // Stars and moon fade in during the second half of the evening
            float starAlpha = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.4f, 1f, look.night));
            if (nightSky != null)
            {
                nightSky.SetActive(starAlpha > 0.01f);
                nightSkyMaterial.color = new Color(1f, 1f, 1f, starAlpha);
            }

            if (look.night >= NightReachedLevel && !nightCountedThisRun && Application.isPlaying)
            {
                GameManager game = GameManager.Instance;
                if (game != null && game.State == GameState.Running)
                {
                    nightCountedThisRun = true;
                    NightReached?.Invoke();
                }
            }
        }

        // ------------------------------------------------------------------
        // Night sky
        // ------------------------------------------------------------------

        // Builds the stars and the moon as one mesh on a big dome that moves with the camera (so it looks infinitely far).
        // Its shader ignores the haze, so the stars shine through it. Skipped if that shader is missing from the build.
        private void BuildNightSky()
        {
            Camera viewCamera = Camera.main;
            Shader shader = Shader.Find("Sprites/Default");
            if (viewCamera == null || shader == null) return;

            System.Random random = new System.Random(StarSeed);
            Vector3[] vertices = new Vector3[StarCount * 4 + MoonSegments + 1];
            Color[] colors = new Color[vertices.Length];
            int[] triangles = new int[StarCount * 6 + MoonSegments * 3];

            // Stars: small squares facing the camera, scattered over the sky above the horizon
            for (int i = 0; i < StarCount; i++)
            {
                float yaw = (float)random.NextDouble() * 360f;
                float elevation = Mathf.Lerp(StarMinElevation, StarMaxElevation, Mathf.Sqrt((float)random.NextDouble()));
                Vector3 direction = Quaternion.Euler(-elevation, yaw, 0f) * Vector3.forward;
                float size = Mathf.Lerp(StarMinSize, StarMaxSize, (float)random.NextDouble());
                float brightness = Mathf.Lerp(0.55f, 1f, (float)random.NextDouble());
                AddFacingQuad(vertices, colors, triangles, i, direction * SkyRadius, size, new Color(brightness, brightness, brightness * 1.05f, 1f));
            }

            // The moon: a flat disc facing the camera
            int centerIndex = StarCount * 4;
            Vector3 moonCenter = MoonDirection.normalized * (SkyRadius - 1f);
            Quaternion facing = Quaternion.LookRotation(-moonCenter.normalized);
            vertices[centerIndex] = moonCenter;
            colors[centerIndex] = MoonColor;
            for (int s = 0; s < MoonSegments; s++)
            {
                float angle = s * Mathf.PI * 2f / MoonSegments;
                vertices[centerIndex + 1 + s] = moonCenter + facing * new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * MoonRadius;
                colors[centerIndex + 1 + s] = MoonColor;
                int t = StarCount * 6 + s * 3;
                triangles[t] = centerIndex;
                triangles[t + 1] = centerIndex + 1 + (s + 1) % MoonSegments;
                triangles[t + 2] = centerIndex + 1 + s;
            }

            Mesh mesh = new Mesh { name = "Night Sky" };
            mesh.vertices = vertices;
            mesh.colors = colors;
            mesh.triangles = triangles;
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * SkyRadius * 2.5f); // never culled

            nightSky = new GameObject("Night Sky");
            nightSky.transform.SetParent(viewCamera.transform, false);
            nightSky.transform.localPosition = Vector3.zero;
            nightSky.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer meshRenderer = nightSky.AddComponent<MeshRenderer>();
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
            nightSkyMaterial = new Material(shader) { name = "Night Sky" };
            meshRenderer.sharedMaterial = nightSkyMaterial;
            nightSky.SetActive(false);
        }

        // Adds one small square facing the middle of the dome (the camera)
        private static void AddFacingQuad(Vector3[] vertices, Color[] colors, int[] triangles, int index, Vector3 center, float size, Color color)
        {
            Quaternion facing = Quaternion.LookRotation(-center.normalized);
            Vector3 right = facing * Vector3.right * (size * 0.5f);
            Vector3 up = facing * Vector3.up * (size * 0.5f);
            int v = index * 4;
            vertices[v] = center - right - up;
            vertices[v + 1] = center - right + up;
            vertices[v + 2] = center + right + up;
            vertices[v + 3] = center + right - up;
            for (int i = 0; i < 4; i++) colors[v + i] = color;
            int t = index * 6;
            triangles[t] = v; triangles[t + 1] = v + 1; triangles[t + 2] = v + 2;
            triangles[t + 3] = v; triangles[t + 4] = v + 2; triangles[t + 5] = v + 3;
        }

        // ------------------------------------------------------------------
        // Editor screenshots and clean-up
        // ------------------------------------------------------------------

        // Editor screenshots: shows a time of day (0 = day, 1 = evening, 2 = night, 3 = dawn)
        public void PreviewLook(int lookIndex)
        {
            Initialize();
            lastNight = -1f;
            Apply(looks[Mathf.Clamp(lookIndex, 0, looks.Length - 1)]);
        }

        // Puts everything back as the scene had it (and removes the night sky)
        public void Restore()
        {
            if (!initialized) return;
            initialized = false;
            if (looks != null)
            {
                lastNight = -1f;
                Apply(looks[0]);
            }
            if (theme != null && theme.glass != null) theme.glass.SetColor("_EmissionColor", originalGlassGlow);
            if (originalSky != null) RenderSettings.skybox = originalSky;
            if (nightSky != null)
            {
                if (Application.isPlaying) Destroy(nightSky);
                else DestroyImmediate(nightSky);
            }
            nightSky = null;
        }
    }
}
