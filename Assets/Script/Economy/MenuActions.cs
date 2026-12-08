using UnityEngine;

public static class MenuActions
{
    public static void Quit()
    {
        QuitDialog.Show();
    }

    public static void QuitNow()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
