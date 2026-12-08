using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System.Collections.Generic;
using PixelFarm.Player;

namespace PixelFarm.UI
{
    public class MobileInputUI : MonoBehaviour
    {
        public static MobileInputUI Instance { get; private set; }

        [Header("Joystick")]
        public RectTransform joystickBase;
        public RectTransform joystickKnob;
        public float joystickRadius = 60f;

        [Header("Action Buttons")]
        public Button jumpButton;
        public Button sprintButton;
        public Button breakButton;
        public Button placeButton;
        public Button inventoryButton;
        public Button craftButton;
        public Button mapButton;

        [Header("Camera Control Area")]
        public RectTransform cameraArea;

        [Header("Hotbar")]
        public GameObject hotbarPanel;
        public Button[] hotbarSlots;

        [Header("Mobile Settings")]
        public bool autoBreakOnHold = true;
        public float tapThreshold = 0.2f;
        public float holdThreshold = 0.4f;

        // State
        private int joystickTouchId = -1;
        private Vector2 joystickStartPos;
        private bool sprintActive;
        private bool breakHeld;
        private float breakHoldTime;
        private Camera mainCam;

        // Camera pan
        private int cameraTouchId = -1;
        private Vector2 lastCameraPos;
        private float cameraZoom = 5f;
        private float targetZoom = 5f;
        private const float MIN_ZOOM = 3f;
        private const float MAX_ZOOM = 10f;

        void Awake()
        {
            if (Instance == null) Instance = this;
            else { Destroy(gameObject); return; }
        }

        void Start()
        {
            mainCam = Camera.main;

            // Wire buttons
            if (jumpButton) jumpButton.onClick.AddListener(OnJump);
            if (inventoryButton) inventoryButton.onClick.AddListener(() => UIManager.Instance?.ToggleInventory());
            if (craftButton) craftButton.onClick.AddListener(() => UIManager.Instance?.ToggleCraft());
            if (mapButton) mapButton.onClick.AddListener(() => UIManager.Instance?.ToggleMap());

            // Break / Place hold
            if (breakButton)
            {
                var et = breakButton.gameObject.AddComponent<EventTrigger>();
                AddPointerEvent(et, EventTriggerType.PointerDown, _ => OnBreakDown());
                AddPointerEvent(et, EventTriggerType.PointerUp, _ => OnBreakUp());
            }

            if (placeButton)
            {
                var et = placeButton.gameObject.AddComponent<EventTrigger>();
                AddPointerEvent(et, EventTriggerType.PointerDown, _ => OnPlaceDown());
                AddPointerEvent(et, EventTriggerType.PointerUp, _ => OnPlaceUp());
            }

            if (sprintButton)
            {
                var et = sprintButton.gameObject.AddComponent<EventTrigger>();
                AddPointerEvent(et, EventTriggerType.PointerDown, _ => { sprintActive = true; PlayerController.Instance?.SetSprintHeld(true); });
                AddPointerEvent(et, EventTriggerType.PointerUp, _ => { sprintActive = false; PlayerController.Instance?.SetSprintHeld(false); });
            }

            // Hotbar slots
            for (int i = 0; i < hotbarSlots.Length; i++)
            {
                int idx = i;
                if (hotbarSlots[i]) hotbarSlots[i].onClick.AddListener(() => OnHotbarSlot(idx));
            }

            SetupJoystick();
        }

        void SetupJoystick()
        {
            if (joystickBase == null) return;
            var et = joystickBase.gameObject.AddComponent<EventTrigger>();
            AddPointerEvent(et, EventTriggerType.PointerDown, OnJoystickDown);
            AddPointerEvent(et, EventTriggerType.Drag, OnJoystickDrag);
            AddPointerEvent(et, EventTriggerType.PointerUp, OnJoystickUp);
        }

        void Update()
        {
            HandleMultiTouch();
            UpdateBreakHold();
            UpdateCameraZoom();
        }

        void HandleMultiTouch()
        {
            if (Input.touchCount == 2)
            {
                Touch t0 = Input.GetTouch(0);
                Touch t1 = Input.GetTouch(1);
                float prevDist = (t0.position - t0.deltaPosition - (t1.position - t1.deltaPosition)).magnitude;
                float currDist = (t0.position - t1.position).magnitude;
                float delta = currDist - prevDist;
                targetZoom -= delta * 0.02f;
                targetZoom = Mathf.Clamp(targetZoom, MIN_ZOOM, MAX_ZOOM);
            }
        }

        void UpdateCameraZoom()
        {
            cameraZoom = Mathf.Lerp(cameraZoom, targetZoom, Time.deltaTime * 8f);
            if (mainCam) mainCam.orthographicSize = cameraZoom;
        }

        void UpdateBreakHold()
        {
            if (!breakHeld) return;
            breakHoldTime += Time.deltaTime;

            if (autoBreakOnHold && breakHoldTime > holdThreshold)
            {
                Vector2 screenCenter = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
                Vector2 worldPos = mainCam.ScreenToWorldPoint(screenCenter);
                // Break towards aim direction
                Vector2 aim = GetAimWorldPos();
                PlayerController.Instance?.TryBreakBlock(aim);
            }
        }

        Vector2 GetAimWorldPos()
        {
            if (mainCam == null) return Vector2.zero;
            var player = PlayerController.Instance;
            if (player == null) return Vector2.zero;
            return (Vector2)player.GetPosition() + player.FacingDirection * 2f;
        }

        // ── Joystick ───────────────────────────────────────────────────────

        void OnJoystickDown(BaseEventData data)
        {
            var ped = (PointerEventData)data;
            joystickTouchId = ped.pointerId;
            joystickStartPos = ped.position;
            joystickBase.position = ped.position;
        }

        void OnJoystickDrag(BaseEventData data)
        {
            var ped = (PointerEventData)data;
            Vector2 delta = ped.position - joystickStartPos;
            Vector2 clamped = Vector2.ClampMagnitude(delta, joystickRadius);
            joystickKnob.anchoredPosition = clamped;

            Vector2 input = clamped / joystickRadius;
            PlayerController.Instance?.SetMoveInput(input);
        }

        void OnJoystickUp(BaseEventData data)
        {
            joystickTouchId = -1;
            joystickKnob.anchoredPosition = Vector2.zero;
            PlayerController.Instance?.SetMoveInput(Vector2.zero);
        }

        // ── Buttons ────────────────────────────────────────────────────────

        void OnJump() => PlayerController.Instance?.SetJumpPressed(true);

        void OnBreakDown()
        {
            breakHeld = true;
            breakHoldTime = 0;
            Vector2 aim = GetAimWorldPos();
            PlayerController.Instance?.TryBreakBlock(aim);
        }

        void OnBreakUp()
        {
            breakHeld = false;
            PlayerController.Instance?.StopBreaking();
        }

        bool placeHeld;
        void OnPlaceDown() { placeHeld = true; }
        void OnPlaceUp()
        {
            placeHeld = false;
            Vector2 aim = GetAimWorldPos();
            PlayerController.Instance?.TryPlaceBlock(aim);
        }

        void OnHotbarSlot(int idx) => InventoryManager.Instance?.SelectSlot(idx);

        // ── Helpers ────────────────────────────────────────────────────────

        void AddPointerEvent(EventTrigger et, EventTriggerType type, UnityEngine.Events.UnityAction<BaseEventData> action)
        {
            var entry = new EventTrigger.Entry { eventID = type };
            entry.callback.AddListener(action);
            et.triggers.Add(entry);
        }

        public void SetBreakTargetWorldPos(Vector2 pos) { }
    }
}
