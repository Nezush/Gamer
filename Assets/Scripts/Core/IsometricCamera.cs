using UnityEngine;
using PixelFarm.Player;

namespace PixelFarm.Core
{
    [RequireComponent(typeof(Camera))]
    public class IsometricCamera : MonoBehaviour
    {
        public static IsometricCamera Instance { get; private set; }

        [Header("Follow")]
        public Transform target;
        public float smoothSpeed = 8f;
        public Vector3 offset = new Vector3(0, 1f, -10f);

        [Header("Bounds")]
        public bool useBounds = true;
        public float minX = 5f;
        public float maxXOffset = -5f; // from world width
        public float minY = 5f;
        public float maxYOffset = -5f;

        [Header("2.5D Isometric")]
        public float isometricAngle = 30f;    // degrees tilt
        public bool usePixelPerfect = true;
        public int pixelsPerUnit = 16;
        public float referenceHeight = 720f;

        [Header("Shake")]
        public float shakeDuration = 0;
        public float shakeMagnitude = 0.1f;

        private Camera cam;
        private Vector3 velocity;
        private float shakeTimer;
        private Vector3 shakeOffset;

        void Awake()
        {
            if (Instance == null) Instance = this;
            else { Destroy(gameObject); return; }
            cam = GetComponent<Camera>();
        }

        void Start()
        {
            if (target == null && PlayerController.Instance != null)
                target = PlayerController.Instance.transform;

            ApplyPixelPerfect();
        }

        void LateUpdate()
        {
            if (target == null) return;

            Vector3 desired = target.position + offset;

            // Clamp to world bounds
            if (useBounds && World.WorldGenerator.Instance != null)
            {
                float ww = World.WorldGenerator.Instance.worldWidth;
                float wh = World.WorldGenerator.Instance.worldHeight;
                float halfH = cam.orthographicSize;
                float halfW = halfH * cam.aspect;

                desired.x = Mathf.Clamp(desired.x, minX + halfW, ww + maxXOffset - halfW);
                desired.y = Mathf.Clamp(desired.y, minY + halfH, wh + maxYOffset - halfH);
            }

            // Smooth follow
            Vector3 smoothed = Vector3.SmoothDamp(transform.position, desired, ref velocity, 1f / smoothSpeed);

            // 2.5D isometric shear
            float shear = Mathf.Tan(isometricAngle * Mathf.Deg2Rad) * 0.5f;
            smoothed.y += (target.position.y - transform.position.y) * shear * Time.deltaTime;

            // Camera shake
            if (shakeTimer > 0)
            {
                shakeTimer -= Time.deltaTime;
                shakeOffset = Random.insideUnitSphere * shakeMagnitude;
            }
            else shakeOffset = Vector3.zero;

            transform.position = smoothed + shakeOffset;
        }

        public void Shake(float duration, float magnitude = 0.15f)
        {
            shakeDuration = duration;
            shakeTimer = duration;
            shakeMagnitude = magnitude;
        }

        void ApplyPixelPerfect()
        {
            if (!usePixelPerfect) return;
            // Snap orthographic size to pixel-perfect value
            float screenHeight = Screen.height > 0 ? Screen.height : referenceHeight;
            float rawSize = screenHeight / (2f * pixelsPerUnit);
            cam.orthographicSize = Mathf.Round(rawSize);
        }

        public void SetTarget(Transform t) => target = t;
    }
}
