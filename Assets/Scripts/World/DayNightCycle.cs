using UnityEngine;
using UnityEngine.Rendering.Universal;
using System.Collections.Generic;

namespace PixelFarm.World
{
    public class DayNightCycle : MonoBehaviour
    {
        public static DayNightCycle Instance { get; private set; }

        [Header("Time Settings")]
        [Range(0, 1)] public float timeOfDay = 0.25f; // 0=midnight, 0.25=dawn, 0.5=noon, 0.75=dusk
        public float dayDurationSeconds = 600f; // 10 real minutes = 1 game day
        public int currentDay = 1;

        [Header("Sky Colors")]
        public Gradient skyColorCurve;
        public Camera mainCamera;

        [Header("Lighting")]
        public Light2D globalLight;
        public AnimationCurve lightIntensityCurve;
        public Gradient lightColorCurve;

        [Header("Stars & Moon")]
        public GameObject starsLayer;
        public SpriteRenderer moonSprite;
        public SpriteRenderer sunSprite;

        [Header("Fog")]
        public bool useFog = true;
        public AnimationCurve fogDensityCurve;

        // Events
        public event System.Action OnDawn;
        public event System.Action OnNoon;
        public event System.Action OnDusk;
        public event System.Action OnMidnight;
        public event System.Action<int> OnNewDay;

        private float prevTime;
        private bool[] eventsFired = new bool[4]; // dawn, noon, dusk, midnight

        public float TimeOfDay => timeOfDay;
        public bool IsDay => timeOfDay > 0.2f && timeOfDay < 0.8f;
        public bool IsNight => !IsDay;
        public string TimeString
        {
            get
            {
                float hours = timeOfDay * 24f;
                int h = (int)hours;
                int m = (int)((hours - h) * 60);
                return $"{h:00}:{m:00}";
            }
        }

        void Awake()
        {
            if (Instance == null) Instance = this;
            else Destroy(gameObject);
        }

        void Update()
        {
            prevTime = timeOfDay;
            timeOfDay += Time.deltaTime / dayDurationSeconds;
            if (timeOfDay >= 1f)
            {
                timeOfDay -= 1f;
                currentDay++;
                for (int i = 0; i < eventsFired.Length; i++) eventsFired[i] = false;
                OnNewDay?.Invoke(currentDay);
            }

            UpdateSky();
            UpdateLighting();
            UpdateCelestials();
            CheckTimeEvents();
        }

        void UpdateSky()
        {
            if (mainCamera && skyColorCurve != null)
                mainCamera.backgroundColor = skyColorCurve.Evaluate(timeOfDay);
        }

        void UpdateLighting()
        {
            if (globalLight == null) return;
            globalLight.intensity = lightIntensityCurve?.Evaluate(timeOfDay) ?? 1f;
            if (lightColorCurve != null)
                globalLight.color = lightColorCurve.Evaluate(timeOfDay);
        }

        void UpdateCelestials()
        {
            // Sun arc
            if (sunSprite)
            {
                float sunAngle = (timeOfDay - 0.25f) * 360f;
                float sunRad = sunAngle * Mathf.Deg2Rad;
                sunSprite.transform.localPosition = new Vector3(Mathf.Cos(sunRad) * 15f, Mathf.Sin(sunRad) * 8f, -5f);
                sunSprite.gameObject.SetActive(IsDay);
            }

            // Moon arc
            if (moonSprite)
            {
                float moonAngle = (timeOfDay + 0.25f) * 360f;
                float moonRad = moonAngle * Mathf.Deg2Rad;
                moonSprite.transform.localPosition = new Vector3(Mathf.Cos(moonRad) * 15f, Mathf.Sin(moonRad) * 8f, -5f);
                moonSprite.gameObject.SetActive(IsNight);
            }

            // Stars
            if (starsLayer)
            {
                float starAlpha = IsNight ? Mathf.Clamp01((timeOfDay < 0.25f ? timeOfDay * 4f : (1f - timeOfDay) * 4f)) : 0f;
                var group = starsLayer.GetComponent<CanvasGroup>();
                if (group) group.alpha = starAlpha;
                else starsLayer.SetActive(IsNight);
            }
        }

        void CheckTimeEvents()
        {
            // Dawn ~6am
            if (!eventsFired[0] && timeOfDay >= 0.25f) { eventsFired[0] = true; OnDawn?.Invoke(); }
            // Noon ~12pm
            if (!eventsFired[1] && timeOfDay >= 0.5f) { eventsFired[1] = true; OnNoon?.Invoke(); }
            // Dusk ~6pm
            if (!eventsFired[2] && timeOfDay >= 0.75f) { eventsFired[2] = true; OnDusk?.Invoke(); }
            // Midnight ~midnight
            if (!eventsFired[3] && timeOfDay >= 0.99f) { eventsFired[3] = true; OnMidnight?.Invoke(); }
        }

        public void SetTime(float t) => timeOfDay = Mathf.Clamp01(t);
    }
}
