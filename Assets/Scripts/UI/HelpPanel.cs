using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
// 玩法说明 / 新手引导弹层。正文支持 TMP 富文本。
public class HelpPanel : MonoBehaviour {
    private RectTransform root, frameRt;
    private TextMeshProUGUI title, body, footer;
    private Button confirm;
    private TextMeshProUGUI confirmLabel;
    private CanvasGroup group;
    public event Action Closed;
    // 「确定」交回 MainUIManager，保证 UIFocus.Push/Pop 配对。
    public event Action CloseRequested;
    public bool Visible => root != null && root.gameObject.activeSelf;
    public RectTransform Layer => root;
    public void Build(RectTransform host) {
        root = UIFactory.Node("Help", host);
        UIFactory.Stretch(root); group = root.gameObject.AddComponent<CanvasGroup>();
        Image dim = UIFactory.DimLayer(root, "Dim");
        Image frame = UIFactory.Modal(root, "Frame", 760f, 560f); frameRt = frame.rectTransform;
        UIFactory.AccentBar(frameRt, "Accent", UIFactory.Gold, UIFactory.S5, UIFactory.S4, 24f, 3f);
        title = UIFactory.Text(frameRt, "Title", "", 20f, UIFactory.TextMain, TextAlignmentOptions.Left, FontStyles.Bold);
        UIFactory.Place(title.rectTransform, UIFactory.S6 + UIFactory.S3, UIFactory.S4, 600f, 28f);
        title.verticalAlignment = VerticalAlignmentOptions.Middle;
        // 正文放进滚动区：本地化的帮助文案长度不可控，写死一块框迟早会压到页脚和确认按钮上。
        RectTransform viewport = UIFactory.Node("BodyView", frameRt);
        UIFactory.FillRegion(viewport, UIFactory.S6, 64f, UIFactory.S6, 108f);
        viewport.gameObject.AddComponent<RectMask2D>(); UIFactory.AddHitPlate(viewport);
        body = UIFactory.Paragraph(viewport, "Body", "", 12.5f, UIFactory.TextSoft);
        RectTransform br = body.rectTransform; br.anchorMin = new Vector2(0f, 1f); br.anchorMax = new Vector2(1f, 1f);
        br.pivot = new Vector2(0.5f, 1f); br.offsetMin = Vector2.zero; br.offsetMax = Vector2.zero;
        ScrollRect scroll = viewport.gameObject.AddComponent<ScrollRect>(); scroll.content = br; scroll.viewport = viewport;
        scroll.horizontal = false; scroll.vertical = true; scroll.scrollSensitivity = 30f; scroll.movementType = ScrollRect.MovementType.Clamped;
        footer = UIFactory.Paragraph(frameRt, "Footer", "", 11.5f, UIFactory.TextFaint);
        RectTransform fr = footer.rectTransform; fr.anchorMin = new Vector2(0f, 0f); fr.anchorMax = new Vector2(1f, 0f);
        fr.pivot = new Vector2(0.5f, 0f); fr.offsetMin = new Vector2(UIFactory.S6, 62f); fr.offsetMax = new Vector2(-UIFactory.S6, 100f);
        confirm = UIFactory.Button(frameRt, "Confirm", Loc.T(Loc.L.Confirm), UIFactory.Gold, UIFactory.L(0.07f, 0.08f, 0.13f), 15, 20f);
        RectTransform cr = (RectTransform)confirm.transform; cr.anchorMin = new Vector2(0.5f, 0f); cr.anchorMax = new Vector2(0.5f, 0f);
        cr.pivot = new Vector2(0.5f, 0f); cr.anchoredPosition = new Vector2(0f, UIFactory.S4); cr.sizeDelta = new Vector2(220f, 44f);
        confirmLabel = confirm.GetComponentInChildren<TextMeshProUGUI>();
        confirm.onClick.AddListener(() => {
            GameAudio.Play(Sfx.Click, 0.8f); if (CloseRequested != null) CloseRequested(); else Close();
        });
        root.gameObject.SetActive(false);
    }
    public void Show(string heading, string content, string buttonLabel, string foot) {
        if (root == null) return; title.text = heading; body.text = content; footer.text = foot;
        // 滚动内容高度要跟着文本走，否则滚动区高度为 0，长文案直接看不见。
        body.rectTransform.sizeDelta = new Vector2(body.rectTransform.sizeDelta.x, Mathf.Max(1f, body.preferredHeight + 4f));
        confirmLabel.text = string.IsNullOrEmpty(buttonLabel) ? Loc.T(Loc.L.Confirm) : buttonLabel; root.gameObject.SetActive(true);
        UIFactory.Anim.Enter(group, frameRt); FocusDefault();
    }
    public void FocusDefault() { UIFocus.Select(confirm); }
    public void Close() {
        if (root == null || !root.gameObject.activeSelf) return; root.gameObject.SetActive(false); if (Closed != null) Closed();
    }
    public void RebuildTexts() {
        if (confirmLabel != null) confirmLabel.text = Loc.T(Loc.L.Confirm);
    }
}
