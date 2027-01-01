using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace FC2026.EditorTools
{
    internal static class GameViewCapture
    {
        private const string Command = "Soccer 27/Capture Game View...";

        // ScreenCapture needs the next rendered frame. The in-game pause menu still renders,
        // but pausing the Editor itself would defer the capture until play resumes.
        [MenuItem(Command, true)]
        private static bool CanCapture() =>
            EditorApplication.isPlaying && !EditorApplication.isPaused && !Application.isBatchMode;

        [MenuItem(Command, false, 60)]
        private static void Capture()
        {
            if (!CanCapture())
                return;

            string name = $"soccer-27-{DateTime.Now:yyyyMMdd-HHmmss}.png";
            string path = EditorUtility.SaveFilePanel("Capture Game View", DefaultFolder(), name, "png");
            if (string.IsNullOrEmpty(path) || !CanCapture())
                return;

            ScreenCapture.CaptureScreenshot(path);
            Debug.Log($"Soccer 27 queued a Game View capture at {path}");
        }

        private static string DefaultFolder()
        {
            // In the repository the project lives under unity/FC2026Unity. It can also be opened alone.
            var project = Directory.GetParent(Application.dataPath);
            var root = project.Parent?.Name == "unity" ? project.Parent.Parent : project;
            string previews = Path.Combine((root ?? project).FullName, "ui-previews", "unity");
            return Directory.Exists(previews) ? previews : project.FullName;
        }
    }
}
