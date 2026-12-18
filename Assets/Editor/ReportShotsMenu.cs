using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class ReportShotsMenu
{
    const string Key = "OnlyClimb_ReportShots";
    const string RewardKey = "OnlyClimb_RewardShots";
    const string UIKey = "OnlyClimb_UIShots";
    const string MediaKey = "OnlyClimb_MediaShots";

    static ReportShotsMenu()
    {
        EditorApplication.playModeStateChanged -= OnPlay;
        EditorApplication.playModeStateChanged += OnPlay;
    }

    [MenuItem("Tools/Report/Capture Report Shots")]
    static void Capture()
    {
        if (EditorApplication.isPlaying)
        {
            ReportPhotographer.Begin();
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene("Assets/Scenes/Main menu.unity");
        SessionState.SetBool(Key, true);
        EditorApplication.isPlaying = true;
    }

    [MenuItem("Tools/Report/Capture Reward Shots")]
    static void CaptureRewards()
    {
        if (EditorApplication.isPlaying)
        {
            ReportPhotographer.BeginRewards();
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene("Assets/Scenes/Main menu.unity");
        SessionState.SetBool(RewardKey, true);
        EditorApplication.isPlaying = true;
    }

    [MenuItem("Tools/Report/Capture UI Shots")]
    static void CaptureUI()
    {
        if (EditorApplication.isPlaying)
        {
            ReportUIPhotographer.Begin();
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene("Assets/Scenes/Main menu.unity");
        SessionState.SetBool(UIKey, true);
        EditorApplication.isPlaying = true;
    }

    [MenuItem("Tools/Report/Capture Videos And Scenery")]
    static void CaptureMedia()
    {
        if (EditorApplication.isPlaying)
        {
            ReportMediaCapture.Begin();
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene("Assets/Scenes/Main menu.unity");
        SessionState.SetBool(MediaKey, true);
        EditorApplication.isPlaying = true;
    }

    [MenuItem("Tools/Report/Open Shots Folder")]
    static void OpenFolder()
    {
        Directory.CreateDirectory(ReportPhotographer.Folder);
        EditorUtility.RevealInFinder(ReportPhotographer.Folder);
    }

    static void OnPlay(PlayModeStateChange s)
    {
        if (s != PlayModeStateChange.EnteredPlayMode) return;
        if (SessionState.GetBool(MediaKey, false))
        {
            SessionState.SetBool(MediaKey, false);
            ReportMediaCapture.Begin();
            return;
        }
        if (SessionState.GetBool(UIKey, false))
        {
            SessionState.SetBool(UIKey, false);
            ReportUIPhotographer.Begin();
            return;
        }
        if (SessionState.GetBool(RewardKey, false))
        {
            SessionState.SetBool(RewardKey, false);
            ReportPhotographer.BeginRewards();
            return;
        }
        if (!SessionState.GetBool(Key, false)) return;
        SessionState.SetBool(Key, false);
        ReportPhotographer.Begin();
    }
}
