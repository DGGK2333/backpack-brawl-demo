using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// 商店卡片的指针桥：把悬停 / 拖拽入包的事件转给 <see cref="ShopPanel"/>。
/// 拖拽路径复用玩家背包的落点校验，所以拖进包里的行为和拖动物品完全一致。
/// </summary>
public class ShopCardInput : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
    IBeginDragHandler, IDragHandler, IEndDragHandler
{
    private ShopPanel panel;
    private int index;
    private bool dragging;
    private bool rotated;
    private DragGhost ghost;
    private Vector2 grabOffset;

    public void Bind(ShopPanel owner, int cardIndex)
    {
        panel = owner;
        index = cardIndex;
    }

    public void OnPointerEnter(PointerEventData eventData) { if (panel != null) panel.SetHoverCard(index, true); }
    public void OnPointerExit(PointerEventData eventData) { if (panel != null) panel.SetHoverCard(index, false); }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (panel == null || !panel.CanDrag(index)) return;
        if (panel.PlayerGrid == null || panel.DragLayer == null) return;

        ItemData data = panel.CurrentData(index);
        if (data == null) return;

        dragging = true;
        rotated = false;
        grabOffset = panel.GrabLocal(index, eventData.position);
        ghost = DragGhost.Create(panel.DragLayer, data, panel.Cell);
        ghost.Apply(data, rotated, panel.Cell);
        waterSound();
    }

    private void waterSound() { GameAudio.Play(Sfx.Place, 0.45f); }

    public void OnDrag(PointerEventData eventData)
    {
        if (!dragging || ghost == null || panel.PlayerGrid == null) return;
        ghost.Follow(eventData.position, grabOffset);
        panel.PlayerGrid.PreviewDropPreview(eventData.position, rotated, panel.CurrentData(index));
    }

    private void Update()
    {
        // 指针停住时按 R 也要能转（OnDrag 只在移动的帧派发）
        if (!dragging || panel == null) return;
        if (Input.GetKeyDown(KeyCode.R) || Input.GetMouseButtonDown(1))
        {
            rotated = !rotated;
            ghost.Apply(panel.CurrentData(index), rotated, panel.Cell);
            GameAudio.Play(Sfx.Rotate, 0.7f);
            if (panel.PlayerGrid != null)
                panel.PlayerGrid.PreviewDropPreview(Input.mousePosition, rotated, panel.CurrentData(index));
        }
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (!dragging) return;
        dragging = false;
        if (ghost != null) { ghost.Dispose(); ghost = null; }
        if (panel == null || panel.PlayerGrid == null) return;

        BackpackGridView grid = panel.PlayerGrid;
        ItemData data = panel.CurrentData(index);
        if (data == null) { grid.ClearPreview(); return; }

        grid.PreviewDropPreview(eventData.position, rotated, data);
        bool inside = grid.HasValidDrop;
        int x = grid.PreviewX, y = grid.PreviewY;

        grid.ClearPreview();
        if (!inside) return;
        panel.PurchaseAt(index, x, y, rotated);
    }

    private void OnDisable()
    {
        if (dragging)
        {
            dragging = false;
            if (ghost != null) { ghost.Dispose(); ghost = null; }
            if (panel != null && panel.PlayerGrid != null) panel.PlayerGrid.ClearPreview();
        }
    }
}
