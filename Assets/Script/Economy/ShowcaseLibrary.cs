using UnityEngine;

public class ShowcaseLibrary : ScriptableObject
{
    public GameObject defaultHero;
    public RuntimeAnimatorController controller;
    public string[] states = new string[0];
    public string[] labels = new string[0];
    public float[] lengths = new float[0];

    static ShowcaseLibrary cached;

    public static ShowcaseLibrary Get()
    {
        if (cached == null) cached = Resources.Load<ShowcaseLibrary>("Showcase/ShowcaseLibrary");
        return cached;
    }
}
