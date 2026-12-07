using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
public class ChoiceOverlay : MonoBehaviour {
    private RectTransform root, frameRt;
    private TextMeshProUGUI heading, body;
    private CanvasGroup group;
    private readonly List<Button> buttons = new List<Button>(3);
    private readonly List<TextMeshProUGUI> titles = new List<TextMeshProUGUI>(3);
    private readonly List<TextMeshProUGUI> descs = new List<TextMeshProUGUI>(3);
    private readonly List<Image> accents = new List<Image>(3);
    private IList<int> ids;
    public event Action<int> Chosen;
    public bool Visible => root != null && root.gameObject.activeSelf;
    public RectTransform Layer => root;
    public void Build(RectTransform host) {
        // BuildUI 会重跑这里（切语言时），旧的三个按钮已经被销毁：
        // 不清表的话 Show() 遍历到已销毁的 Button 直接 MissingReferenceException，三选一就再也弹不出来。
        buttons.Clear(); titles.Clear(); descs.Clear(); accents.Clear();
        root = UIFactory.Node("Choices", host);
        UIFactory.Stretch(root); group = root.gameObject.AddComponent<CanvasGroup>();
        Image dim = UIFactory.DimLayer(root, "Dim");
        Image frame = UIFactory.Modal(root, "Frame", 560f, 460f); frameRt = frame.rectTransform;
        heading = UIFactory.Text(frameRt, "Heading", "", 20f, UIFactory.Gold, TextAlignmentOptions.Center, FontStyles.Bold);
        RectTransform hr = heading.rectTransform; hr.TopStretch(UIFactory.S5, UIFactory.S5, 20f, 52f);
        body = UIFactory.Paragraph(frameRt, "Body", "", 11.5f, UIFactory.TextMuted, TextAlignmentOptions.Center);
        RectTransform br = body.rectTransform; br.TopStretch(UIFactory.S5, UIFactory.S5, 76f, 60f);
        for (int i = 0; i < 3; i++) {
            int index = i;
            Button b = UIFactory.ChoiceButton(frameRt, "Choice" + i, UIFactory.Gold);
            RectTransform rt = (RectTransform)b.transform; rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f); rt.offsetMin = new Vector2(UIFactory.S5, 0f); rt.offsetMax = new Vector2(-UIFactory.S5, 0f);
            rt.sizeDelta = new Vector2(rt.sizeDelta.x, 84f); rt.anchoredPosition = new Vector2(0f, -146f - i * 92f);
            b.onClick.AddListener(() => {
                GameAudio.Play(Sfx.Upgrade, 0.8f); Pick(index);
            });
            buttons.Add(b);
            titles.Add(b.transform.Find("Heading").GetComponent<TextMeshProUGUI>());
            descs.Add(b.transform.Find("Desc").GetComponent<TextMeshProUGUI>());
            accents.Add(b.transform.Find("Accent").GetComponent<Image>());
        }
        root.gameObject.SetActive(false);
    }
    public void Show(string title, string content, IList<int> blessingIds) {
        if (root == null) return; ids = blessingIds; heading.text = title; body.text = content;
        for (int i = 0; i < buttons.Count; i++) {
            bool has = blessingIds != null && i < blessingIds.Count; buttons[i].gameObject.SetActive(has); if (!has) continue;
            int id = blessingIds[i]; titles[i].text = Blessings.NameOf(id); descs[i].text = Blessings.DescOf(id);
            Color accent = Blessings.ColorOf(id); accents[i].color = accent; titles[i].color = accent;
        }
        root.gameObject.SetActive(true); UIFactory.Anim.Enter(group, frameRt); FocusDefault();
    }
    public void FocusDefault() {
        for (int i = 0; i < buttons.Count; i++)
            if (buttons[i].gameObject.activeSelf) { UIFocus.Select(buttons[i]); return; }
    }
    public void Hide() { if (root != null) root.gameObject.SetActive(false); }
    private void Pick(int index) {
        // 先派发选择，再收起：选择回调里走 MainUIManager.HideChoices() 才能配平焦点栈
        if (ids == null || index >= ids.Count) return; if (Chosen != null) Chosen(index); Hide();
    }
}
