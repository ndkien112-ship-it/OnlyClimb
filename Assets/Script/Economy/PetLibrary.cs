using System.Collections.Generic;
using UnityEngine;

public class PetLibrary : ScriptableObject
{
    [System.Serializable]
    public class Entry
    {
        public string id;
        public GameObject model;
        public AnimationClip idle;
        public AnimationClip walk;
        public AnimationClip run;
        public AnimationClip jump;
        public AnimationClip happy;
    }

    public List<Entry> entries = new List<Entry>();

    static PetLibrary cached;

    public static PetLibrary Load()
    {
        if (cached == null) cached = Resources.Load<PetLibrary>("PetLibrary");
        return cached;
    }

    public Entry Get(string id)
    {
        foreach (Entry e in entries)
            if (e != null && e.id == id) return e;
        return null;
    }
}
