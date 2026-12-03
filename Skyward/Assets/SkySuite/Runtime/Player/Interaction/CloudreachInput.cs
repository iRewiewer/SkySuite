using System;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR;
using UnityEngine.XR.Management;

namespace Cloudreach
{
    /// <summary>
    /// One input boundary for tracked OpenXR play and explicitly labelled desktop simulation.
    /// Calibration is handled by the session: this component never recenters or rotates an XR origin.
    /// </summary>
    [DefaultExecutionOrder(-10000)]
    [DisallowMultipleComponent]
    public sealed class CloudreachInput : MonoBehaviour
    {
        [Header("Rig references")]
        public XROrigin Origin;
        public Camera Head;
        public TrackedPoseDriver HeadPoseDriver;
        public Transform TrackingSpace;
        public GameObject LeftController;
        public GameObject RightController;

        [Header("Input")]
        public bool UseLeftController;
        [Tooltip("Desktop simulation only. Also available through the --desktop launch argument.")]
        public bool ForceDesktop;
        [Range(0.02f, 1f)] public float MouseLookSensitivity = 0.14f;
        [Range(10f, 180f)] public float KeyboardLookSpeed = 50f;
        public CloudPosture DesktopPosture = CloudPosture.LyingDown;

        public Ray PointerRay { get; private set; }
        public bool TriggerDown { get; private set; }
        public bool TriggerHeld { get; private set; }
        public bool ControllerTracked { get; private set; }
        public bool ControllerConnected { get; private set; }
        public bool PointerTracked { get; private set; }
        public bool HeadTracked { get; private set; }
        public bool IsXR { get; private set; }
        public bool CalibrateRequested { get; private set; }
        public bool StartRequested { get; private set; }
        public bool EndRequested { get; private set; }
        public Vector3 ControllerPosition { get; private set; }
        public Quaternion ControllerRotation { get; private set; } = Quaternion.identity;
        public string ControllerSide => IsXR ? (UseLeftController ? "left" : "right") : "simulated";
        public string PointerPoseSource { get; private set; } = "desktop_mouse";
        public int HeadTrackingState { get; private set; }
        public int ControllerTrackingState { get; private set; }

        InputActionMap actions;
        InputAction headTrackedAction;
        InputAction headTrackingStateAction;
        HandActions left;
        HandActions right;
        float desktopPitch;
        float desktopYaw;

        sealed class HandActions
        {
            public InputAction Position, Rotation, Tracked, TrackingState;
            public InputAction AimPosition, AimRotation, AimTracked, AimTrackingState;
            public InputAction Trigger, Primary, Secondary, Grip;
        }

        void Awake()
        {
            if (!Head) Head = GetComponentInChildren<Camera>(true);
            if (!HeadPoseDriver && Head) HeadPoseDriver = Head.GetComponent<TrackedPoseDriver>();
            if (!TrackingSpace && Head) TrackingSpace = Head.transform.parent;
            if (!TrackingSpace) TrackingSpace = transform;
            ForceDesktop |= Array.Exists(Environment.GetCommandLineArgs(), arg => arg == "--desktop");

            // XR Plug-in Management makes its single startup attempt before scene Awake. A failed
            // loader stays in simulation; losing tracking later must never turn mouse-look on.
            IsXR = !ForceDesktop && XRGeneralSettings.Instance != null &&
                XRGeneralSettings.Instance.Manager != null &&
                XRGeneralSettings.Instance.Manager.activeLoader != null;
            if (HeadPoseDriver) HeadPoseDriver.enabled = IsXR;
            if (Head) Head.stereoTargetEye = IsXR ? StereoTargetEyeMask.Both : StereoTargetEyeMask.None;
            SetControllerObjects();
            if (!IsXR) SetDesktopPosture(DesktopPosture);
        }

        void OnEnable()
        {
            if (actions == null)
            {
                actions = new InputActionMap("Cloudreach runtime input");
                headTrackedAction = Add("Head tracked", "<XRHMD>/isTracked", "Button");
                headTrackingStateAction = Add("Head tracking state", "<XRHMD>/trackingState", "Integer");
                left = CreateHand("LeftHand");
                right = CreateHand("RightHand");
            }
            actions.Enable();
        }

        void OnDisable()
        {
            actions?.Disable();
            TriggerDown = TriggerHeld = CalibrateRequested = StartRequested = EndRequested = false;
        }

        void OnDestroy() => actions?.Dispose();

        InputAction Add(string name, string binding, string expectedType, bool button = false)
        {
            var action = actions.AddAction(name, button ? InputActionType.Button : InputActionType.Value);
            action.expectedControlType = expectedType;
            action.AddBinding(binding);
            return action;
        }

        HandActions CreateHand(string hand)
        {
            string path = "<XRController>{" + hand + "}/";
            var value = new HandActions
            {
                Position = Add(hand + " grip position", path + "devicePosition", "Vector3"),
                Rotation = Add(hand + " grip rotation", path + "deviceRotation", "Quaternion"),
                Tracked = Add(hand + " tracked", path + "isTracked", "Button"),
                TrackingState = Add(hand + " tracking state", path + "trackingState", "Integer"),
                AimPosition = Add(hand + " aim position", path + "pointerPosition", "Vector3"),
                AimRotation = Add(hand + " aim rotation", path + "pointerRotation", "Quaternion"),
                AimTracked = Add(hand + " aim tracked", path + "pointer/isTracked", "Button"),
                AimTrackingState = Add(hand + " aim state", path + "pointer/trackingState", "Integer"),
                Trigger = Add(hand + " select", path + "triggerPressed", "Button", true),
                Primary = Add(hand + " start", path + "primaryButton", "Button", true),
                Secondary = Add(hand + " calibrate", path + "secondaryButton", "Button", true),
                Grip = Add(hand + " end modifier", path + "gripPressed", "Button", true)
            };
            value.Trigger.AddBinding(path + "select"); // KHR simple controller's dedicated select.
            value.Trigger.AddBinding(path + "trigger");
            return value;
        }

        void Update()
        {
            var keyboard = Keyboard.current;
            CalibrateRequested = keyboard != null && keyboard.cKey.wasPressedThisFrame;
            StartRequested = keyboard != null && keyboard.spaceKey.wasPressedThisFrame;
            EndRequested = keyboard != null && keyboard.escapeKey.wasPressedThisFrame;
            TriggerDown = TriggerHeld = false;
            if (!Head) return;
            if (IsXR) UpdateXR();
            else UpdateDesktop();
        }

        void UpdateXR()
        {
            SetControllerObjects();
            HeadTrackingState = headTrackingStateAction.ReadValue<int>();
            HeadTracked = headTrackedAction.ReadValue<float>() > 0.5f && HasFullPose(HeadTrackingState);
            var hand = UseLeftController ? left : right;
            ControllerConnected = hand.Position.controls.Count > 0 && hand.Position.controls[0].device.added;
            ControllerTrackingState = hand.TrackingState.ReadValue<int>();
            ControllerTracked = ControllerConnected && hand.Tracked.ReadValue<float>() > 0.5f &&
                HasFullPose(ControllerTrackingState);
            if (ControllerTracked)
            {
                ControllerPosition = TrackingSpace.TransformPoint(hand.Position.ReadValue<Vector3>());
                ControllerRotation = TrackingSpace.rotation * hand.Rotation.ReadValue<Quaternion>();
            }

            // Aim and grip are separate OpenXR poses. Use grip only for devices with no aim controls,
            // never to hide a temporarily invalid aim pose from an otherwise supported controller.
            bool hasAim = hand.AimPosition.controls.Count > 0 && hand.AimRotation.controls.Count > 0;
            PointerPoseSource = hasAim ? "openxr_aim" : "controller_grip_fallback";
            PointerTracked = ControllerTracked && (!hasAim ||
                (hand.AimTracked.ReadValue<float>() > 0.5f && HasFullPose(hand.AimTrackingState.ReadValue<int>())));
            if (PointerTracked)
            {
                Vector3 origin = hasAim ? TrackingSpace.TransformPoint(hand.AimPosition.ReadValue<Vector3>()) : ControllerPosition;
                Quaternion rotation = hasAim ? TrackingSpace.rotation * hand.AimRotation.ReadValue<Quaternion>() : ControllerRotation;
                PointerRay = new Ray(origin, rotation * Vector3.forward);
            }

            TriggerDown = PointerTracked && HeadTracked && hand.Trigger.WasPressedThisFrame();
            TriggerHeld = PointerTracked && HeadTracked && hand.Trigger.IsPressed();
            if (ControllerTracked)
            {
                StartRequested |= hand.Primary.WasPressedThisFrame();
                if (hand.Secondary.WasPressedThisFrame())
                {
                    if (hand.Grip.IsPressed()) EndRequested = true;
                    else CalibrateRequested = true;
                }
            }
        }

        static bool HasFullPose(int state) =>
            (state & (int)(InputTrackingState.Position | InputTrackingState.Rotation)) ==
            (int)(InputTrackingState.Position | InputTrackingState.Rotation);

        void SetControllerObjects()
        {
            if (LeftController && LeftController.activeSelf != (IsXR && UseLeftController))
                LeftController.SetActive(IsXR && UseLeftController);
            if (RightController && RightController.activeSelf != (IsXR && !UseLeftController))
                RightController.SetActive(IsXR && !UseLeftController);
        }

        void UpdateDesktop()
        {
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            float horizontal = 0f, vertical = 0f;
            if (keyboard != null)
            {
                horizontal = (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed ? 1f : 0f) -
                    (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed ? 1f : 0f);
                vertical = (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed ? 1f : 0f) -
                    (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed ? 1f : 0f);
            }
            desktopYaw += horizontal * KeyboardLookSpeed * Time.unscaledDeltaTime;
            desktopPitch -= vertical * KeyboardLookSpeed * Time.unscaledDeltaTime;
            if (mouse != null && mouse.rightButton.isPressed)
            {
                Vector2 delta = mouse.delta.ReadValue();
                desktopYaw += delta.x * MouseLookSensitivity;
                desktopPitch -= delta.y * MouseLookSensitivity;
            }
            desktopPitch = Mathf.Clamp(desktopPitch, -89f, 89f);
            Head.transform.localRotation = Quaternion.Euler(desktopPitch, desktopYaw, 0f);
            PointerRay = mouse != null ? Head.ScreenPointToRay(mouse.position.ReadValue()) :
                new Ray(Head.transform.position, Head.transform.forward);
            TriggerDown = mouse != null && mouse.leftButton.wasPressedThisFrame;
            TriggerHeld = mouse != null && mouse.leftButton.isPressed;
            // These flags mean the synthetic pose is usable; reports must retain IsXR=false.
            HeadTracked = ControllerTracked = ControllerConnected = PointerTracked = true;
            HeadTrackingState = ControllerTrackingState = 3;
            ControllerPosition = PointerRay.origin;
            ControllerRotation = Quaternion.LookRotation(PointerRay.direction, Head.transform.up);
            PointerPoseSource = "desktop_mouse";
        }

        public void SetDesktopPosture(CloudPosture posture)
        {
            DesktopPosture = posture;
            if (IsXR || !Head) return;
            float height = posture == CloudPosture.LyingDown ? 0.8f : posture == CloudPosture.Seated ? 1.2f : 1.65f;
            desktopPitch = posture == CloudPosture.LyingDown ? -70f : posture == CloudPosture.Seated ? -10f : -5f;
            desktopYaw = 0f;
            Head.transform.localPosition = new Vector3(0f, height, 0f);
            Head.transform.localRotation = Quaternion.Euler(desktopPitch, desktopYaw, 0f);
            PointerRay = new Ray(Head.transform.position, Head.transform.forward);
        }

        public void SetDesktopLookDirection(Vector3 worldDirection)
        {
            if(IsXR || !Head || worldDirection.sqrMagnitude<0.0001f)return;
            var local=Head.transform.parent?Head.transform.parent.InverseTransformDirection(worldDirection):worldDirection;
            var angles=Quaternion.LookRotation(local,Vector3.up).eulerAngles;
            desktopPitch=Mathf.Clamp(Mathf.DeltaAngle(0,angles.x),-89,89);desktopYaw=angles.y;
        }
    }
}
