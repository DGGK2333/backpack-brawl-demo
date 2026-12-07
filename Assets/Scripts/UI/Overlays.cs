using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>玩法说明 / 新手引导弹层。正文支持 TMP 富文本。</summary>
public class HelpPanel : MonoBehaviour
{
    private RectTransform root, frameRt;
    private TextMeshProUGUI title, body, footer;
    private Button confirm;
    private TextMeshProUGUI confirmLabel;
    private CanvasGroup group;

    public event Action Closed;
    public bool Visible { get { return root != null && root.gameObject.activeSelf; } }

    public void Build(RectTransform host)
    {
        root = UIFactory.Node("Help", host);
        UIFactory.Stretch(root);
        group = root.gameObject.AddComponent<CanvasGroup>();

        Image dim = UIFactory.Solid(root, "Dim", UIFactory.Dim);
        UIFactory.Stretch(dim.rectTransform);
        dim.raycastTarget = true;

        Image frame = UIFactory.CardPanel(root, "Frame", UIFactory.PanelBg);
        frameRt = frame.rectTransform;
        frameRt.anchorMin = frameRt.anchorMax = new Vector2(0.5f, 0.5f);
        frameRt.pivot = new Vector2(0.5f, 0.5f);
        frameRt.sizeDelta = new Vector2(760f, 560f);

        UIFactory.AccentBar(frameRt, "Accent", UIFactory.Gold, UIFactory.S5, UIFactory.S4, 24f, 3f);
        title = UIFactory.Text(frameRt, "Title", "", 20f, UIFactory.TextMain, TextAlignmentOptions.Left,
            FontStyles.Bold);
        UIFactory.Place(title.rectTransform, UIFactory.S6 + UIFactory.S3, UIFactory.S4, 600f, 28f);
        title.verticalAlignment = VerticalAlignmentOptions.Middle;

        body = UIFactory.Paragraph(frameRt, "Body", "", 12.5f, UIFactory.TextSoft);
        RectTransform br = body.rectTransform;
        br.anchorMin = Vector2.zero;
        br.anchorMax = Vector2.one;
        br.offsetMin = new Vector2(UIFactory.S6, 108f);
        br.offsetMax = new Vector2(-UIFactory.S6, -64f);

        footer = UIFactory.Paragraph(frameRt, "Footer", "", 11.5f, UIFactory.TextFaint);
        RectTransform fr = footer.rectTransform;
        fr.anchorMin = new Vector2(0f, 0f);
        fr.anchorMax = new Vector2(1f, 0f);
        fr.pivot = new Vector2(0.5f, 0f);
        fr.offsetMin = new Vector2(UIFactory.S6, 62f);
        fr.offsetMax = new Vector2(-UIFactory.S6, 100f);

        confirm = UIFactory.Button(frameRt, "Confirm", Loc.T(Loc.L.Confirm), UIFactory.Gold,
            UIFactory.L(0.07f, 0.08f, 0.13f), 15, 20f);
        RectTransform cr = (RectTransform)confirm.transform;
        cr.anchorMin = new Vector2(0.5f, 0f);
        cr.anchorMax = new Vector2(0.5f, 0f);
        cr.pivot = new Vector2(0.5f, 0f);
        cr.anchoredPosition = new Vector2(0f, UIFactory.S4);
        cr.sizeDelta = new Vector2(220f, 44f);
        confirmLabel = confirm.GetComponentInChildren<TextMeshProUGUI>();
        confirm.onClick.AddListener(() =>
        {
            GameAudio.Play(Sfx.Click, 0.8f);
            Close();
        });

        root.gameObject.SetActive(false);
    }

    public void Show(string heading, string content, string buttonLabel, string foot)
    {
        if (root == null) return;
        title.text = heading;
        body.text = content;
        footer.text = foot;
        confirmLabel.text = string.IsNullOrEmpty(buttonLabel) ? Loc.T(Loc.L.Confirm) : buttonLabel;
        root.gameObject.SetActive(true);
        UIFactory.Anim.Enter(group, frameRt);
        FocusDefault();
    }

    public void FocusDefault() { UIFocus.Select(confirm); }

    public void Close()
    {
        if (root == null || !root.gameObject.activeSelf) return;
        root.gameObject.SetActive(false);
        if (Closed != null) Closed();
    }

    public void RebuildTexts()
    {
        if (confirmLabel != null) confirmLabel.text = Loc.T(Loc.L.Confirm);
    }
}

/// <summary>三选一祝福弹层。选中即回调，随后自关。</summary>
public class ChoiceOverlay : MonoBehaviour
{
    private RectTransform root, frameRt;
    private TextMeshProUGUI heading, body;
    private CanvasGroup group;
    private readonly List<Button> buttons = new List<Button>(3);
    private readonly List<TextMeshProUGUI> titles = new List<TextMeshProUGUI>(3);
    private readonly List<TextMeshProUGUI> descs = new List<TextMeshProUGUI>(3);
    private readonly List<Image> accents = new List<Image>(3);
    private IList<int> ids;

    public event Action<int> Chosen;
    public bool Visible { get { return root != null && root.gameObject.activeSelf; } }

    public void Build(RectTransform host)
    {
        root = UIFactory.Node("Choices", host);
        UIFactory.Stretch(root);
        group = root.gameObject.AddComponent<CanvasGroup>();

        Image dim = UIFactory.Solid(root, "Dim", UIFactory.Dim);
        UIFactory.Stretch(dim.rectTransform);
        dim.raycastTarget = true;

        Image frame = UIFactory.CardPanel(root, "Frame", UIFactory.PanelBg);
        frameRt = frame.rectTransform;
        frameRt.anchorMin = frameRt.anchorMax = new Vector2(0.5f, 0.5f);
        frameRt.pivot = new Vector2(0.5f, 0.5f);
        frameRt.sizeDelta = new Vector2(560f, 460f);

        heading = UIFactory.Text(frameRt, "Heading", "", 20f, UIFactory.Gold, TextAlignmentOptions.Center,
            FontStyles.Bold);
        RectTransform hr = heading.rectTransform;
        hr.anchorMin = new Vector2(0f, 1f);
        hr.anchorMax = new Vector2(1f, 1f);
        hr.pivot = new Vector2(0.5f, 1f);
        hr.offsetMin = new Vector2(UIFactory.S5, -52f);
        hr.offsetMax = new Vector2(-UIFactory.S5, -20f);

        body = UIFactory.Paragraph(frameRt, "Body", "", 11.5f, UIFactory.TextMuted, TextAlignmentOptions.Center);
        RectTransform br = body.rectTransform;
        br.anchorMin = new Vector2(0f, 1f);
        br.anchorMax = new Vector2(1f, 1f);
        br.pivot = new Vector2(0.5f, 1f);
        br.offsetMin = new Vector2(UIFactory.S5, -84f);
        br.offsetMax = new Vector2(-UIFactory.S5, -56f);

        for (int i = 0; i < 3; i++)
        {
            int index = i;
            Button b = UIFactory.ChoiceButton(frameRt, "Choice" + i, "", "", UIFactory.Gold, 0f, 0f, 0f, 0f);
            RectTransform rt = (RectTransform)b.transform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(UIFactory.S5, 0f);
            rt.offsetMax = new Vector2(-UIFactory.S5, 0f);
            rt.sizeDelta = new Vector2(rt.sizeDelta.x, 84f);
            rt.anchoredPosition = new Vector2(0f, -96f - i * 92f);
            b.onClick.AddListener(() =>
            {
                GameAudio.Play(Sfx.Upgrade, 0.8f);
                Pick(index);
            });
            buttons.Add(b);
            titles.Add(b.transform.Find("Heading").GetComponent<TextMeshProUGUI>());
            descs.Add(b.transform.Find("Desc").GetComponent<TextMeshProUGUI>());
            accents.Add(b.transform.Find("Accent").GetComponent<Image>());
        }

        root.gameObject.SetActive(false);
    }

    public void Show(string title, string content, IList<int> blessingIds)
    {
        if (root == null) return;
        ids = blessingIds;
        heading.text = title;
        body.text = content;

        for (int i = 0; i < buttons.Count; i++)
        {
            bool has = blessingIds != null && i < blessingIds.Count;
            buttons[i].gameObject.SetActive(has);
            if (!has) continue;
            int id = blessingIds[i];
            titles[i].text = Blessings.NameOf(id);
            descs[i].text = Blessings.DescOf(id);
            Color accent = Blessings.ColorOf(id);
            accents[i].color = accent;
            titles[i].color = accent;
        }

        root.gameObject.SetActive(true);
        UIFactory.Anim.Enter(group, frameRt);
        FocusDefault();
    }

    public void FocusDefault()
    {
        for (int i = 0; i < buttons.Count; i++)
            if (buttons[i].gameObject.activeSelf) { UIFocus.Select(buttons[i]); return; }
    }

    public void Hide() { if (root != null) root.gameObject.SetActive(false); }

    private void Pick(int index)
    {
        if (ids == null || index >= ids.Count) return;
        Hide();
        if (Chosen != null) Chosen(index);
    }
}
