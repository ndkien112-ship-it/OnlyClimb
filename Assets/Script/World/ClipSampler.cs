using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

[DisallowMultipleComponent]
public class ClipSampler : MonoBehaviour
{
    PlayableGraph graph;
    AnimationMixerPlayable mixer;
    readonly Dictionary<AnimationClip, AnimationClipPlayable> clips = new Dictionary<AnimationClip, AnimationClipPlayable>();
    AnimationClip slotA, slotB;

    public static ClipSampler For(GameObject root)
    {
        ClipSampler s = root.GetComponent<ClipSampler>();
        if (s == null) s = root.AddComponent<ClipSampler>();
        s.Init();
        return s;
    }

    void Init()
    {
        if (graph.IsValid()) return;
        Animator a = GetComponent<Animator>();
        if (a == null) a = gameObject.AddComponent<Animator>();
        a.runtimeAnimatorController = null;
        a.applyRootMotion = false;
        a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        a.enabled = true;

        graph = PlayableGraph.Create(name + "_Sampler");
        graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
        mixer = AnimationMixerPlayable.Create(graph, 2);
        AnimationPlayableOutput output = AnimationPlayableOutput.Create(graph, "Out", a);
        output.SetSourcePlayable(mixer);
        graph.Play();
    }

    AnimationClipPlayable Get(AnimationClip c)
    {
        AnimationClipPlayable p;
        if (!clips.TryGetValue(c, out p))
        {
            p = AnimationClipPlayable.Create(graph, c);
            p.SetApplyFootIK(false);
            p.Pause();
            clips[c] = p;
        }
        return p;
    }

    void Bind(int slot, AnimationClip c)
    {
        AnimationClip cur = slot == 0 ? slotA : slotB;
        if (cur == c) return;
        if (cur != null) graph.Disconnect(mixer, slot);
        if (c != null)
        {
            AnimationClipPlayable p = Get(c);
            for (int i = 0; i < 2; i++)
                if (i != slot && (i == 0 ? slotA : slotB) == c)
                {
                    graph.Disconnect(mixer, i);
                    if (i == 0) slotA = null;
                    else slotB = null;
                }
            graph.Connect(p, 0, mixer, slot);
        }
        if (slot == 0) slotA = c;
        else slotB = c;
    }

    public void Sample(AnimationClip clip, float time)
    {
        Blend(clip, time, null, 0f, 0f);
    }

    public void Blend(AnimationClip a, float timeA, AnimationClip b, float timeB, float weightB)
    {
        if (a == null || !graph.IsValid()) return;
        if (b == a) b = null;
        Bind(0, a);
        Bind(1, b);
        Get(a).SetTime(timeA);
        if (b != null) Get(b).SetTime(timeB);
        float w = b != null ? Mathf.Clamp01(weightB) : 0f;
        mixer.SetInputWeight(0, 1f - w);
        mixer.SetInputWeight(1, w);
        graph.Evaluate(0f);
    }

    void OnDestroy()
    {
        if (graph.IsValid()) graph.Destroy();
    }
}
