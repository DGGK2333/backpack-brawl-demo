using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>拖拽时跟着指针走的半透明物品幽灵。拿起来的瞬间由网格视图创建，松手即销毁。</summary>
public class DragGhost : MonoBehaviour
{
    private Image frame, icon;
    private TextMeshProUGUI stackLabel;
    private RectTransform rt;

    public static DragGhost Create(RectTransform dragLayer, ItemData data, float cellSize)
    {
        RectTransform node = UIFactory.Node("DragGhost", dragLayer);
        DragGhost ghost = node.gameObject.AddComponent<DragGhost>();
        ghost.Build(data, cellSize);
        return ghost;
    }

    private void Build(ItemData data, float cellSize)
    {
        rt = (RectTransform)transform;
        rt.pivot = new Vector2(0.5f, 0.5f);

        frame = gameObject.AddComponent<Image>();
        frame.sprite = UIFactory.PanelSmSprite;
        frame.type = Image.Type.Sliced;
        frame.raycastTarget = false;
        frame.color = UIFactory.A(UIFactory.Card, 0.92f);
        UIFactory.AddStroke(frame, UIFactory.A(UIFactory.Gold, 0.55f));
        UIFactory.AddShadow(frame, 0.55f);

        icon = UIFactory.Image(transform, "Icon", data != null ? ItemArt.Get(data) : null, Color.white, false);
        icon.type = Image.Type.Simple;
        icon.preserveAspect = true;
        icon.rectTransform.anchorMin = new Vector2(0.1f, 0.1f);
        icon.rectTransform.anchorMax = new Vector2(0.9f, 0.9f);
        icon.rectTransform.offsetMin = Vector2.zero;
        icon.rectTransform.offsetMax = Vector2.zero;

        stackLabel = UIFactory.Text(transform, "Stack", "", 11f, UIFactory.Green, TextAlignmentOptions.BottomRight,
            FontStyles.Bold);
        UIFactory.Stretch(stackLabel.rectTransform);
        stackLabel.margin = new Vector4(0f, 0f, 4f, 2f);

        Apply(data, false, cellSize);
    }

    /// <summary>按物品与旋转状态重算尺寸（占格数 × 格边长）。</summary>
    public void Apply(ItemData data, bool rotated, float cellSize)
    {
        if (data == null) return;
        int w = rotated ? data.gridHeight : data.gridWidth;
        int h = rotated ? data.gridWidth : data.gridHeight;
        rt.sizeDelta = new Vector2(w * cellSize, h * cellSize);
        icon.rectTransform.localRotation = Quaternion.Euler(0f, 0f, rotated ? -90f : 0f);
        icon.sprite = ItemArt.Get(data);
        icon.enabled = icon.sprite != null;
        frame.color = UIFactory.A(UIFactory.Card, 0.92f);
        UIFactory.AddStroke(frame, UIFactory.A(UIFactory.RarityColor(data.rarity), 0.75f));
        stackLabel.text = "";
    }

    public void SetStack(int count) { if (stackLabel != null) stackLabel.text = count > 1 ? "x" + count : ""; }

    /// <summary>跟随指针。屏幕坐标先转成拖拽层的局部坐标。</summary>
    public void Follow(Vector2 screenPos, Vector2 grabOffset)
    {
        if (rt == null || rt.parent == null) return;
        RectTransform layer = (RectTransform)rt.parent;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(layer, screenPos, null, out Vector2 local)) return;
        rt.anchoredPosition = local + grabOffset;
    }

    public void Dispose()
    {
        if (this != null && gameObject != null) Destroy(gameObject);
    }
}
