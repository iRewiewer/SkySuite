using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.XR.Management;
using UnityEditor.XR.OpenXR;
using UnityEngine;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;

namespace Cloudreach.Editor
{
    /// <summary>Records Unity OpenXR's actual project validation results before the Windows build.</summary>
    public static class CloudreachOpenXRValidation
    {
        [MenuItem("Cloudreach/Validate Windows OpenXR configuration")]
        public static void ValidateWindows()
        {
            const BuildTargetGroup target = BuildTargetGroup.Standalone;
            var general = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(target);
            var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(target);
            var report = new ValidationEvidence
            {
                CheckedAtUtc = DateTime.UtcNow.ToString("O"),
                UnityVersion = Application.unityVersion,
                BuildTarget = "StandaloneWindows64",
                Scope = "Editor OpenXR project configuration. Does not establish headset, controller, runtime routing, comfort, or performance validation.",
                Settings = new ConfigurationEvidence
                {
                    OpenXRSettingsPresent = settings != null,
                    InitializeXROnStartup = general != null && general.InitManagerOnStart,
                    AssignedLoaders = general != null && general.Manager != null
                        ? general.Manager.activeLoaders.Where(loader => loader != null).Select(loader => loader.GetType().FullName).ToArray()
                        : Array.Empty<string>(),
                    EnabledFeatures = settings != null
                        ? settings.GetFeatures<OpenXRFeature>().Where(feature => feature != null && feature.enabled).Select(feature => feature.GetType().FullName).ToArray()
                        : Array.Empty<string>(),
                    StereoRenderMode = settings != null ? settings.renderMode.ToString() : "Unavailable",
                    ColorSpace = PlayerSettings.colorSpace.ToString(),
                    GraphicsAPIs = PlayerSettings.GetGraphicsAPIs(BuildTarget.StandaloneWindows64).Select(api => api.ToString()).ToArray(),
                    ScriptingBackend = PlayerSettings.GetScriptingBackend(NamedBuildTarget.Standalone).ToString(),
                    MultisampleAntiAliasing = QualitySettings.antiAliasing,
                    InputHandler = ReadInputHandler()
                }
            };

            // Unity skips its validation when no OpenXR loader is assigned. Treat that as a missing
            // configuration rather than recording a misleading pass with an empty issues list.
            bool loaderAssigned = general != null && general.Manager != null &&
                general.Manager.activeLoaders.Any(loader => loader is OpenXRLoader);
            if (!loaderAssigned)
                report.Issues.Add(Error("Cloudreach", "The Standalone build target has no assigned OpenXR loader."));
            if (!settings)
                report.Issues.Add(Error("Cloudreach", "The Standalone OpenXR settings asset is missing."));
            if (general != null && !general.InitManagerOnStart)
                report.Issues.Add(Error("Cloudreach", "Cloudreach requires Initialize XR on Startup because the rig uses XR Management's startup attempt."));

            if (loaderAssigned && settings)
            {
                var issues = new List<OpenXRFeature.ValidationRule>();
                try
                {
                    OpenXRProjectValidation.GetCurrentValidationIssues(issues, target);
                    foreach (var issue in issues)
                        report.Issues.Add(new IssueEvidence
                        {
                            Source = "Unity OpenXRProjectValidation",
                            Severity = issue.error ? "Error" : "Warning",
                            Message = issue.message,
                            BlocksEnteringPlayMode = issue.errorEnteringPlaymode,
                            FixDescription = issue.fixItMessage,
                            AutomaticFixAvailable = issue.fixIt != null && issue.fixItAutomatic,
                            HelpLink = issue.helpLink
                        });
                }
                catch (Exception exception)
                {
                    report.Issues.Add(Error("Unity OpenXRProjectValidation", "Validation could not complete: " + exception.GetType().Name + ": " + exception.Message));
                }
            }
            report.ErrorCount = report.Issues.Count(issue => issue.Severity == "Error");
            report.WarningCount = report.Issues.Count(issue => issue.Severity == "Warning");
            report.Result = report.ErrorCount > 0 ? "Failed" : report.WarningCount > 0 ? "PassedWithWarnings" : "Passed";
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/openxr-validation.json", JsonUtility.ToJson(report, true));
            foreach (var issue in report.Issues)
                if (issue.Severity == "Warning") Debug.LogWarning("[Cloudreach OpenXR validation] " + issue.Message);
            if (report.ErrorCount > 0)
                throw new BuildFailedException("Windows OpenXR project validation failed with " + report.ErrorCount + " error(s). See Logs/openxr-validation.json.");
            Debug.Log("CLOUDREACH_OPENXR_VALIDATION " + report.Result + " | " + Path.GetFullPath("Logs/openxr-validation.json"));
        }

        static string ReadInputHandler()
        {
            var player = Resources.FindObjectsOfTypeAll<PlayerSettings>().FirstOrDefault();
            if (!player) return "Unavailable";
            var property = new SerializedObject(player).FindProperty("activeInputHandler");
            if (property == null) return "Unavailable";
            return property.intValue == 1 ? "Input System" : property.intValue == 2 ? "Both" : "Legacy Input Manager";
        }

        static IssueEvidence Error(string source, string message) =>
            new IssueEvidence { Source = source, Severity = "Error", Message = message };

        [Serializable]
        sealed class ValidationEvidence
        {
            public string Result, CheckedAtUtc, UnityVersion, BuildTarget, Scope;
            public int ErrorCount, WarningCount;
            public ConfigurationEvidence Settings;
            public List<IssueEvidence> Issues = new List<IssueEvidence>();
        }

        [Serializable]
        sealed class ConfigurationEvidence
        {
            public bool OpenXRSettingsPresent, InitializeXROnStartup;
            public string[] AssignedLoaders, EnabledFeatures, GraphicsAPIs;
            public string StereoRenderMode, ColorSpace, ScriptingBackend, InputHandler;
            public int MultisampleAntiAliasing;
        }

        [Serializable]
        sealed class IssueEvidence
        {
            public string Source, Severity, Message, FixDescription, HelpLink;
            public bool BlocksEnteringPlayMode, AutomaticFixAvailable;
        }
    }
}
