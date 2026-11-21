using System;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features.Interactions;

namespace Cloudreach.Editor
{
    public static class CloudreachXRSetup
    {
        const string SettingsFolder = "Assets/Cloudreach/Settings";

        [MenuItem("Cloudreach/Configure Windows OpenXR")]
        public static void Configure()
        {
            if (!AssetDatabase.IsValidFolder(SettingsFolder))
                AssetDatabase.CreateFolder("Assets/Cloudreach", "Settings");
            EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey,
                out XRGeneralSettingsPerBuildTarget perTarget);
            if (!perTarget)
            {
                const string path = SettingsFolder + "/XRGeneralSettingsPerBuildTarget.asset";
                perTarget = AssetDatabase.LoadAssetAtPath<XRGeneralSettingsPerBuildTarget>(path);
                if (!perTarget)
                {
                    perTarget = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                    AssetDatabase.CreateAsset(perTarget, path);
                }
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, perTarget, true);
            }
            const BuildTargetGroup target = BuildTargetGroup.Standalone;
            if (!perTarget.HasSettingsForBuildTarget(target)) perTarget.CreateDefaultSettingsForBuildTarget(target);
            if (!perTarget.HasManagerSettingsForBuildTarget(target)) perTarget.CreateDefaultManagerSettingsForBuildTarget(target);
            XRGeneralSettings general = perTarget.SettingsForBuildTarget(target);
            general.InitManagerOnStart = true;
            general.Manager.automaticLoading = true;
            general.Manager.automaticRunning = true;
            if (!XRPackageMetadataStore.AssignLoader(general.Manager, typeof(OpenXRLoader).FullName, target))
                throw new InvalidOperationException("Could not assign the Windows OpenXR loader.");

            FeatureHelpers.RefreshFeatures(target);
            OpenXRSettings settings = OpenXRSettings.GetSettingsForBuildTargetGroup(target);
            if (!settings) throw new InvalidOperationException("OpenXR settings were not generated.");
            EnableProfile<OculusTouchControllerProfile>(settings);
            EnableProfile<KHRSimpleControllerProfile>(settings);
            EnableProfile<ValveIndexControllerProfile>(settings);
            EnableProfile<HTCViveControllerProfile>(settings);
            settings.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced;
            EditorUtility.SetDirty(settings);
            EditorUtility.SetDirty(general);
            EditorUtility.SetDirty(general.Manager);
            EditorUtility.SetDirty(perTarget);
            AssetDatabase.SaveAssets();
        }

        static void EnableProfile<T>(OpenXRSettings settings) where T : UnityEngine.XR.OpenXR.Features.OpenXRFeature
        {
            var profile = settings.GetFeature<T>();
            if (!profile) throw new InvalidOperationException("Missing OpenXR interaction profile: " + typeof(T).Name);
            profile.enabled = true;
            EditorUtility.SetDirty(profile);
        }

        /// <summary>Creates a floor-space origin; lying/seated calibration never modifies the tracked pose.</summary>
        public static CloudreachInput CreateRig()
        {
            var rig = new GameObject("Cloudreach XR Origin");
            rig.SetActive(false);
            var origin = rig.AddComponent<XROrigin>();
            var interactionManager = rig.AddComponent<XRInteractionManager>();
            var offset = new GameObject("Tracking Space");
            offset.transform.SetParent(rig.transform, false);
            var cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            cameraObject.transform.SetParent(offset.transform, false);
            var camera = cameraObject.AddComponent<Camera>();
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 150f;
            camera.fieldOfView = 72f;
            camera.allowHDR = false;
            cameraObject.AddComponent<AudioListener>();
            var headDriver = AddPoseDriver(cameraObject, "<XRHMD>/centerEyePosition", "<XRHMD>/centerEyeRotation", "<XRHMD>/trackingState");
            origin.Camera = camera;
            origin.CameraFloorOffsetObject = offset;
            origin.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Floor;
            origin.CameraYOffset = 0f;

            var input = rig.AddComponent<CloudreachInput>();
            input.Origin = origin;
            input.Head = camera;
            input.HeadPoseDriver = headDriver;
            input.TrackingSpace = offset.transform;
            input.LeftController = CreateController(offset.transform, interactionManager, "LeftHand");
            input.RightController = CreateController(offset.transform, interactionManager, "RightHand");
            input.SetDesktopPosture(CloudPosture.LyingDown);
            rig.SetActive(true);
            return input;
        }

        static TrackedPoseDriver AddPoseDriver(GameObject owner, string position, string rotation, string state)
        {
            var driver = owner.AddComponent<TrackedPoseDriver>();
            driver.positionInput = new InputActionProperty(new InputAction("Position", binding: position, expectedControlType: "Vector3"));
            driver.rotationInput = new InputActionProperty(new InputAction("Rotation", binding: rotation, expectedControlType: "Quaternion"));
            driver.trackingStateInput = new InputActionProperty(new InputAction("Tracking State", binding: state, expectedControlType: "Integer"));
            driver.ignoreTrackingState = false;
            driver.trackingType = TrackedPoseDriver.TrackingType.RotationAndPosition;
            driver.updateType = TrackedPoseDriver.UpdateType.UpdateAndBeforeRender;
            return driver;
        }

        static GameObject CreateController(Transform space, XRInteractionManager manager, string hand)
        {
            string path = "<XRController>{" + hand + "}/";
            var controller = new GameObject(hand + " Aim Controller");
            controller.transform.SetParent(space, false);
            AddPoseDriver(controller, path + "pointerPosition", path + "pointerRotation", path + "pointer/trackingState");
            var ray = controller.AddComponent<XRRayInteractor>();
            ray.interactionManager = manager;
            ray.rayOriginTransform = controller.transform;
            ray.maxRaycastDistance = 12f;
            ray.enableUIInteraction = false; // Cloudreach's session UI/target selection owns its raycast.
            var select = new InputAction(hand + " XRI Select", InputActionType.Button, path + "triggerPressed");
            select.AddBinding(path + "select");
            ray.selectInput = new XRInputButtonReader
            {
                inputSourceMode = XRInputButtonReader.InputSourceMode.InputAction,
                inputActionPerformed = select
            };
            return controller;
        }
    }
}
