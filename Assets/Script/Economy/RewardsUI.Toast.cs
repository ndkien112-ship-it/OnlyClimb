using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public partial class RewardsUI
{
    RectTransform toast;
    CanvasGroup toastGroup;
    Image toastIcon;
    TextMeshProUGUI toastHead, toastTitle;
    RectTransform toastReward;
    readonly Queue<QuestDef> toastQueue = new Queue<QuestDef>();
    float toastTime = -1f;
    const float ToastLength = 3.4f;

    void BuildToast()
    {
        GameObject go = GameUIKit.Sliced(toastCanvas.transform, "QuestToast", GameUIKit.Frame(28, new Color(0.07f, 0.1f, 0.3f, 0.96f), Gold, 4, 16, Gold));
        toast = (RectTransform)go.transform;
        GameUIKit.Place(toast, new Vector2(0.5f, 1f), new Vector2(0f, 200f), new Vector2(760f, 128f), new Vector2(0.5f, 1f));
        toastGroup = go.AddComponent<CanvasGroup>();
        toastGroup.blocksRaycasts = false;
        go.GetComponent<Image>().raycastTarget = false;

        GameObject sheen = GameUIKit.MakeImage(go.transform, "Shine", new Color(1f, 1f, 1f, 0.06f));
        RectTransform sr = (RectTransform)sheen.transform;
        sr.anchorMin = new Vector2(0f, 0.5f);
        sr.anchorMax = Vector2.one;
        sr.offsetMin = new Vector2(12f, 0f);
        sr.offsetMax = new Vector2(-12f, -8f);
        sheen.GetComponent<Image>().raycastTarget = false;

        GameObject disc = GameUIKit.Sliced(go.transform, "Disc", GameUIKit.Frame(40, GameUIKit.Ink, Gold, 3, 8, Gold));
        GameUIKit.Place((RectTransform)disc.transform, new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(100f, 100f), new Vector2(0f, 0.5f));
        disc.GetComponent<Image>().raycastTarget = false;
        toastIcon = IconImage(disc.transform, "trophy", 76f);

        toastHead = GameUIKit.Text(go.transform, "", 26, TextAlignmentOptions.BottomLeft, Gold, true);
        GameUIKit.Glow(toastHead, GameUIKit.Ink);
        GameUIKit.Place(toastHead.rectTransform, new Vector2(0f, 0.5f), new Vector2(136f, 6f), new Vector2(420f, 36f), new Vector2(0f, 0f));
        toastTitle = GameUIKit.Text(go.transform, "", 40, TextAlignmentOptions.TopLeft, Color.white, true);
        GameUIKit.Glow(toastTitle, GameUIKit.Ink);
        GameUIKit.Place(toastTitle.rectTransform, new Vector2(0f, 0.5f), new Vector2(136f, 6f), new Vector2(420f, 50f), new Vector2(0f, 1f));
        go.SetActive(false);
    }

    void OnQuestDone(QuestDef q)
    {
        toastQueue.Enqueue(q);
    }

    public void PreviewToast(QuestDef q)
    {
        toastQueue.Enqueue(q);
    }

    void TickToast()
    {
        if (toastTime < 0f)
        {
            if (toastQueue.Count == 0) return;
            ShowToast(toastQueue.Dequeue());
        }
        toastTime += Time.unscaledDeltaTime;
        float inK = Mathf.Clamp01(toastTime / 0.35f);
        float outK = Mathf.Clamp01((toastTime - (ToastLength - 0.35f)) / 0.35f);
        float e = 1f - Mathf.Pow(1f - inK, 3f);
        float y = Mathf.Lerp(200f, -36f, e) + Mathf.Lerp(0f, 236f, outK * outK);
        toast.anchoredPosition = new Vector2(0f, y);
        toastGroup.alpha = 1f - outK;
        float pop = toastTime < 0.6f ? 1f + 0.08f * Mathf.Sin(Mathf.Clamp01(toastTime / 0.6f) * Mathf.PI) : 1f;
        toastIcon.rectTransform.localScale = Vector3.one * pop * (1f + 0.04f * Mathf.Sin(Time.unscaledTime * 6f));
        if (toastTime >= ToastLength)
        {
            toastTime = -1f;
            toast.gameObject.SetActive(false);
        }
    }

    void ShowToast(QuestDef q)
    {
        toastTime = 0f;
        toast.gameObject.SetActive(true);
        toastHead.text = q.daily ? "QUEST COMPLETE!" : "ACHIEVEMENT UNLOCKED!";
        toastTitle.text = q.title;
        toastIcon.sprite = Icon(q.icon);
        if (toastReward != null) Destroy(toastReward.gameObject);
        toastReward = RewardChip(toast, q.gold, q.gems, 46f);
        GameUIKit.Place(toastReward, new Vector2(1f, 0.5f), new Vector2(-110f, 0f), new Vector2(180f, 52f), new Vector2(0.5f, 0.5f));
        if (GameUIKit.Font != null) GameUIKit.ApplyFont(toast.gameObject);
        AudioManager.Get().Play("quest_complete", 0.85f);
    }
}
