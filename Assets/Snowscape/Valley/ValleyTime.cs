using UnityEngine;
using UnityEngine.InputSystem;

namespace Snowscape
{
    // Session-local so an hour chosen in the menu follows the player into the
    // valley. Starting a new session always restores the original noon lighting.
    public sealed class ValleyTime : MonoBehaviour
    {
        [Range(0,24)] public float hour = 12f;
        [Range(0,2)] public float aurora = 1f;
        [Min(1)] public float minutesPerDay = 24f;
        public bool cycle;

        private static float selectedHour, selectedAurora, selectedDuration;
        private static bool running;
        private static readonly int Wind = Shader.PropertyToID("_ValleyWind");
        private static readonly int Night = Shader.PropertyToID("_ValleyNight");
        private static readonly int Sun = Shader.PropertyToID("_ValleySun");
        private static readonly int Moon = Shader.PropertyToID("_ValleyMoon");
        private Light key;
        private Quaternion orientation;
        private Color sunlight, sky, horizon, ground, fog;
        private float intensity, reflections, density;
        private float lastHour = -1f, lastAurora, pressedAt, blend, from, travel;
        private InputAction advance;
        private bool held, ready;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetClock()
        {
            selectedHour = 12f;
            selectedAurora = 1f;
            selectedDuration = 24f;
            running = false;
        }

        private void Awake()
        {
            hour = selectedHour;
            aurora = selectedAurora;
            minutesPerDay = selectedDuration;
            cycle = running;
            foreach (var light in FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (light.gameObject.scene != gameObject.scene || light.type != LightType.Directional ||
                    !light.enabled || (key && key.intensity >= light.intensity)) continue;
                key = light;
            }
            if (!key) { enabled = false; return; }
            orientation = key.transform.rotation;
            sunlight = key.color;
            intensity = key.intensity;
            sky = RenderSettings.ambientSkyColor;
            horizon = RenderSettings.ambientEquatorColor;
            ground = RenderSettings.ambientGroundColor;
            fog = RenderSettings.fogColor;
            density = RenderSettings.fogDensity;
            reflections = RenderSettings.reflectionIntensity;
            advance = new InputAction("Valley time", InputActionType.Button,
                "<XRController>{LeftHand}/secondaryButton");
            ready = true;
        }

        private void OnEnable()
        {
            if (!ready) return;
            advance.Enable();
            Apply();
        }

        // Exact hour for photo mode, automated checks and other gameplay scripts.
        public void SetHour(float value)
        {
            hour = Mathf.Repeat(value, 24f);
            cycle = false;
            blend = 0;
            if (ready && isActiveAndEnabled) Apply();
        }

        private void Update()
        {
            if (hour < 6.8f || hour > 17.2f) Shader.SetGlobalFloat(Wind, Time.unscaledTime);
            var keyboard = Keyboard.current;
            float dt = Mathf.Min(Time.unscaledDeltaTime, .1f);
            if (advance.WasPressedThisFrame())
            {
                held = true;
                pressedAt = Time.unscaledTime;
            }
            if (held && advance.IsPressed() && Time.unscaledTime - pressedAt >= .8f)
            {
                held = false;
                cycle = !cycle;
                blend = 0;
            }
            if (advance.WasReleasedThisFrame())
            {
                if (held)
                {
                    cycle = false;
                    float start = blend > 0 ? Mathf.Repeat(from + travel, 24) : hour;
                    float next = start < 6.95f ? 7 : start < 11.95f ? 12 : start < 17.2f ? 17.25f
                        : start < 21.95f ? 22 : 31;
                    from = hour;
                    travel = Mathf.Repeat(next - from, 24f);
                    blend = 1;
                }
                held = false;
            }
            if (keyboard != null)
            {
                int step = (keyboard.rightBracketKey.isPressed ? 1 : 0) -
                    (keyboard.leftBracketKey.isPressed ? 1 : 0);
                if (step != 0)
                {
                    cycle = false;
                    blend = 0;
                    hour = Mathf.Repeat(hour + step * 3f * dt, 24f);
                }
                if (keyboard.tKey.wasPressedThisFrame)
                {
                    blend = 0;
                    cycle = !cycle;
                }
            }
            if (blend > 0)
            {
                blend = Mathf.Max(0, blend - dt / 2.2f);
                hour = Mathf.Repeat(from + travel * Mathf.SmoothStep(1, 0, blend), 24);
            }
            else if (cycle)
                hour = Mathf.Repeat(hour + dt * .4f / Mathf.Max(1, minutesPerDay), 24);
            if (Mathf.Abs(lastHour-hour) >= .001f || lastAurora != aurora || cycle != running ||
                minutesPerDay != selectedDuration) Apply();
        }

        private static float Fade(float a, float b, float value) =>
            Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, value));

        private void Apply()
        {
            lastHour = selectedHour = hour;
            lastAurora = selectedAurora = aurora;
            selectedDuration = minutesPerDay;
            running = cycle;
            float angle = (hour - 12f) * 15f;
            float altitude = Mathf.Cos(angle * Mathf.Deg2Rad) * 38f;
            float dusk = 1f - Fade(4f, 25f, altitude);
            float night = 1f - Fade(-12f, 7.5f, altitude);
            float moonlight = 1f - Fade(-8f, .5f, altitude);
            Quaternion solar = Quaternion.Euler(altitude, orientation.eulerAngles.y + angle, 0);
            Quaternion lunar = Quaternion.Euler(12f - altitude * .59f, orientation.eulerAngles.y + angle + 150f, 0);
            Vector3 sunRay = solar * Vector3.back;
            Vector3 moonRay = lunar * Vector3.back;
            Shader.SetGlobalFloat(Night, night);
            Shader.SetGlobalVector(Sun, new Vector4(sunRay.x, sunRay.y, sunRay.z, dusk));
            Shader.SetGlobalVector(Moon, new Vector4(moonRay.x, moonRay.y, moonRay.z, aurora));

            // Retain a single shadow caster. Rotate below the horizon while its
            // intensity is near zero, so shadows never jump when the moon rises.
            if (key)
            {
                var daylight = Quaternion.Euler(Mathf.Max(3, altitude), orientation.eulerAngles.y + angle, 0);
                key.transform.rotation = Quaternion.Slerp(daylight, lunar, moonlight);
                key.color = Color.Lerp(Color.Lerp(sunlight, new Color(1,.61f,.32f), dusk),
                    new Color(.59f,.76f,1f), moonlight);
                key.intensity = intensity * Fade(-.5f, 6f, altitude) + .147f * Fade(.6f, 1, moonlight);
            }
            Color Tint(Color noon, Color sunset, Color midnight) =>
                Color.Lerp(Color.Lerp(noon, sunset, dusk), midnight, night);
            RenderSettings.ambientSkyColor = Tint(sky, new Color(.47f,.46f,.57f), new Color(.205f,.295f,.405f));
            RenderSettings.ambientEquatorColor = Tint(horizon, new Color(.53f,.43f,.46f), new Color(.168f,.235f,.325f));
            RenderSettings.ambientGroundColor = Tint(ground, new Color(.37f,.31f,.34f), new Color(.125f,.17f,.24f));
            RenderSettings.fogColor = Tint(fog, new Color(.904f,.626f,.53f), new Color(.10f,.187f,.30f));
            RenderSettings.fogDensity = density * (1 + .105f * dusk + .03f * night);
            RenderSettings.reflectionIntensity = reflections * (1 - .34f * dusk - .58f * night);
        }

        private void OnDisable()
        {
            if (!ready) return;
            advance.Disable();
            held = false;
            if (gameObject.scene != UnityEngine.SceneManagement.SceneManager.GetActiveScene()) return;
            if (key)
            {
                key.transform.rotation = orientation;
                key.color = sunlight;
                key.intensity = intensity;
            }
            RenderSettings.ambientSkyColor = sky;
            RenderSettings.ambientEquatorColor = horizon;
            RenderSettings.ambientGroundColor = ground;
            RenderSettings.fogColor = fog;
            RenderSettings.fogDensity = density;
            RenderSettings.reflectionIntensity = reflections;
            Shader.SetGlobalFloat(Night, 0);
            Shader.SetGlobalVector(Sun, Vector4.zero);
            Shader.SetGlobalVector(Moon, Vector4.zero);
        }

        private void OnDestroy() => advance?.Dispose();
    }
}
