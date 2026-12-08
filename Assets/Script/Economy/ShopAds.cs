using TMPro;
using UnityEngine;
using UnityEngine.UI;

public partial class ShopUI
{
    private Button adGoldBtn;
    private Button adGemBtn;
    private TextMeshProUGUI adGoldText;
    private TextMeshProUGUI adGemText;
    private float adRefresh;

    private void BuildAdButtons(Transform panel)
    {
        adGoldBtn = Pill(panel, "WATCH AD +GOLD", new Color(0.85f, 0.55f, 0.05f), new Color(1f, 0.85f, 0.3f), 26, () => WatchAd(AdReward.Gold));
        Place((RectTransform)adGoldBtn.transform, new Vector2(0f, 0f), new Vector2(230f, 78f), new Vector2(360f, 80f), new Vector2(0.5f, 0.5f));
        adGoldText = adGoldBtn.GetComponentInChildren<TextMeshProUGUI>();

        adGemBtn = Pill(panel, "WATCH AD +GEMS", new Color(0.1f, 0.5f, 0.85f), new Color(0.5f, 0.9f, 1f), 26, () => WatchAd(AdReward.Gems));
        Place((RectTransform)adGemBtn.transform, new Vector2(1f, 0f), new Vector2(-230f, 78f), new Vector2(360f, 80f), new Vector2(0.5f, 0.5f));
        adGemText = adGemBtn.GetComponentInChildren<TextMeshProUGUI>();

        foreach (Button b in new[] { adGoldBtn, adGemBtn })
        {
            GameObject tag = SpriteImage(b.transform, "AdTag", Frame("adtag", 10, new Color(1f, 0.85f, 0.1f), new Color(0.4f, 0.25f, 0f), 2, 0, Color.clear));
            Place((RectTransform)tag.transform, new Vector2(0f, 1f), new Vector2(18f, 8f), new Vector2(58f, 30f), new Vector2(0f, 0.5f));
            tag.GetComponent<Image>().raycastTarget = false;
            TextMeshProUGUI tt = MakeText(tag.transform, "AD", 20, TextAlignmentOptions.Center, Color.black);
            tt.fontStyle = FontStyles.Bold;
            Stretch(tt.rectTransform);
        }

        AdsManager.Get().OnStateChanged += UpdateAdButtons;
        UpdateAdButtons();
    }

    private void WatchAd(AdReward reward)
    {
        AdsManager ads = AdsManager.Get();
        if (!ads.IsReady)
        {
            ShowMessage(ads.Status(reward), new Color(1f, 0.45f, 0.4f));
            return;
        }
        ads.ShowRewarded(reward, ok =>
        {
            if (ok) ShowMessage("+" + ads.RewardAmount(reward) + (reward == AdReward.Gold ? " GOLD" : " GEMS") + "  THANKS FOR WATCHING!", new Color(0.5f, 1f, 0.45f));
            else ShowMessage("AD SKIPPED - NO REWARD", new Color(1f, 0.45f, 0.4f));
            Refresh();
        });
    }

    private void ShowMessage(string text, Color c)
    {
        if (messageText == null) return;
        messageText.text = text;
        messageText.color = c;
        messageTimer = 2.5f;
    }

    private void TickAdButtons()
    {
        if (adGoldBtn == null || shopPanel == null || !shopPanel.activeSelf) return;
        adRefresh -= Time.unscaledDeltaTime;
        if (adRefresh > 0f) return;
        adRefresh = 0.25f;
        UpdateAdButtons();
    }

    private void UpdateAdButtons()
    {
        if (adGoldBtn == null) return;
        AdsManager ads = AdsManager.Get();
        bool ready = ads.IsReady;
        adGoldText.text = ads.Status(AdReward.Gold);
        adGemText.text = ads.Status(AdReward.Gems);
        float a = ready ? 1f : 0.55f;
        adGoldBtn.GetComponent<Image>().color = new Color(1f, 1f, 1f, a);
        adGemBtn.GetComponent<Image>().color = new Color(1f, 1f, 1f, a);
    }

    void OnDestroy()
    {
        if (AdsManager.Instance != null) AdsManager.Instance.OnStateChanged -= UpdateAdButtons;
    }
}
