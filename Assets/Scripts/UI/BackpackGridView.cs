using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 背包网格视图：格子底纹、物品块、拖放落点校验、合成判定、共鸣高亮、出售区。
/// 只读模型、只发事件，不改模型——所有写操作由 <see cref="CommitDrop"/> 提交后由外部重算。
/// </summary>
public class BackpackGridView : MonoBehaviour
{
    public event Action<Item> SellRequested;
    public event Action Changed;
    public event Action<string> Message;
    public event Action<Item, bool> HoverChanged;

    private static readonly Color CellColor = UIFactory.L(1f, 1f, 1f, 0.055f);
    private static readonly Color CellAltColor = UIFactory.L(1f, 1f, 1f, 0.075f);
    private static readonly Color Valid = UIFactory.A(UIFactory.Green, 0.32f);
    private static readonly Color Invalid = UIFactory.A(UIFactory.Red, 0.28f);
    private static readonly Color MergeTint = UIFactory.A(UIFactory.Gold, 0.36f);

    private InventoryGrid model;
    private int gridSize = 7;
    private float cellSize = 60f;
    private bool interactive = true;
    private bool preview;

    private RectTransform root, tileRoot, highlightRoot, dragLayer, sellZone;
    private readonly List<ItemTile> tiles = new List<ItemTile>();
    private readonly Dictionary<Item, ItemTile> tileMap = new Dictionary<Item, ItemTile>();
    private readonly List<Image> cellImages = new List<Image>();
    private readonly List<Image> highlightCells = new List<Image>();

    private ItemTile dragging;
    private DragGhost ghost;
    private Item dragItem;
    private bool dragRotated;
    private Vector2 grabOffset;
    private bool draggingActive;
    private bool overSell;
    private bool lastInside;
    private bool lastValid;
    private int lastX = int.MinValue, lastY = int.MinValue;
    private Item mergeTarget;
    private bool sellZoneLit;

    public InventoryGrid Model { get { return model; } }
    public int GridSize { get { return gridSize; } }
    public float CellSize { get { return cellSize; } }
    public RectTransform TileRoot { get { return tileRoot; } }
    public bool HasValidDrop { get { return lastInside && lastValid && lastX != int.MinValue; } }
    public int PreviewX { get { return lastX; } }
    public int PreviewY { get { return lastY; } }
    public Item PreviewMergeTarget { get { return HasValidDrop ? mergeTarget : null; } }
    public bool Interactive { get { return interactive; } set { SetInteractive(value); } }

    public void Configure(InventoryGrid grid, int size, float cell, bool canInteract, RectTransform dragRoot,
        RectTransform sellTarget)
    {
        model = grid;
        gridSize = size;
        cellSize = cell;
        interactive = canInteract;
        dragLayer = dragRoot;
        sellZone = sellTarget;
        if (isActiveAndEnabled) RefreshTiles();
    }

    public void SetSellZone(RectTransform target) { sellZone = target; }

    /// <summary>只建格线、不建物品块（对手预览用）。</summary>
    public void BuildPreview(int size, float cell)
    {
        preview = true;
        gridSize = size;
        cellSize = cell;
        Build();
    }

    public void Build()
    {
        root = (RectTransform)transform;
        root.sizeDelta = new Vector2(gridSize * cellSize, gridSize * cellSize);

        Image backdrop = UIFactory.Image(root, "Backdrop", UIFactory.PanelSmSprite, UIFactory.A(UIFactory.Void, 0.55f));
        UIFactory.Stretch(backdrop.rectTransform);
        backdrop.raycastTarget = true;

        RectTransform cells = UIFactory.Node("Cells", root);
        UIFactory.Stretch(cells);

        cellImages.Clear();
        for (int y = 0; y < gridSize; y++)
            for (int x = 0; x < gridSize; x++)
            {
                bool alt = ((x + y) & 1) == 1;
                Image c = UIFactory.PanelSm(cells, "Cell" + x + "_" + y, alt ? CellAltColor : CellColor);
                UIFactory.Place(c.rectTransform, x * cellSize, y * cellSize, cellSize - 1f, cellSize - 1f);
                cellImages.Add(c);
            }

        // 拖拽落点绿/金/红框铺在物品块下面，物品块仍然完整可见
        highlightRoot = UIFactory.Node("Highlight", root);
        UIFactory.Stretch(highlightRoot);

        tileRoot = UIFactory.Node("Tiles", root);
        UIFactory.Stretch(tileRoot);

        if (!preview) RefreshTiles();
    }

    private void Kill(Transform t)
    {
        if (t == null) return;
        t.SetParent(null, false);
        if (Application.isPlaying) Destroy(t.gameObject); else DestroyImmediate(t.gameObject);
    }

    public void RefreshTiles()
    {
        if (tileRoot == null) return;
        for (int i = 0; i < tiles.Count; i++) Kill(tiles[i] != null ? tiles[i].transform : null);
        tiles.Clear();
        tileMap.Clear();
        if (model == null) return;

        List<Item> items = model.GetAllItems();
        for (int i = 0; i < items.Count; i++)
        {
            int ox, oy;
            if (!model.TryGetOrigin(items[i], out ox, out oy)) continue;
            CreateTile(items[i], ox, oy);
        }
        RefreshCellTints();
    }

    private void CreateTile(Item item, int x, int y)
    {
        RectTransform rt = UIFactory.Node("Tile", tileRoot);
        ItemTile tile = rt.gameObject.AddComponent<ItemTile>();
        float w = item.GetGridWidth() * cellSize, h = item.GetGridHeight() * cellSize;
        UIFactory.Place(rt, x * cellSize + 1f, (gridSize - y - item.GetGridHeight()) * cellSize + 1f, w - 2f, h - 2f);
        tile.Bind(item, this, cellSize, CountAdjacentSame(item));
        tiles.Add(tile);
        tileMap[item] = tile;
    }

    /// <summary>相邻同类数量，用于角标。</summary>
    private int CountAdjacentSame(Item item)
    {
        if (model == null) return 0;
        return model.GetSynergy(item).Total;
    }

    private void RefreshCellTints()
    {
        // 格子底纹只区分奇偶，物品块自带底色，这里不需要额外处理
    }

    public void HideHighlight()
    {
        if (highlightRoot == null) return;
        for (int i = highlightRoot.childCount - 1; i >= 0; i--) Kill(highlightRoot.GetChild(i));
        highlightCells.Clear();
    }

    private void PaintHighlight(int gx, int gyTop, int w, int h, Color color)
    {
        for (int x = gx; x < gx + w; x++)
            for (int y = gyTop; y < gyTop + h; y++)
            {
                if (x < 0 || y < 0 || x >= gridSize || y >= gridSize) continue;
                Image img = UIFactory.PanelSm(highlightRoot, "H", color);
                UIFactory.Place(img.rectTransform, x * cellSize, (gridSize - y - 1) * cellSize, cellSize - 1f, cellSize - 1f);
                UIFactory.AddStroke(img, UIFactory.A(color, 1f));
                highlightCells.Add(img);
            }
    }

    /// <summary>屏幕坐标 → 模型坐标。指针取整到格子左下角（物品左上角落在指针所在格）。</summary>
    public bool TryGetCellAt(Vector2 screenPos, int w, int h, out int modelX, out int modelY)
    {
        modelX = int.MinValue;
        modelY = int.MinValue;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screenPos, null, out Vector2 local)) return false;

        // 局部坐标原点在 pivot（中心）；先折算成「左上角为原点」的像素，再取整，
        // 否则指针指哪都偏半格，只有中间一小片能放下。
        float px = local.x + root.rect.width * 0.5f;
        float py = -local.y + root.rect.height * 0.5f;

        int gx = Mathf.FloorToInt(px / cellSize);
        int gyTop = Mathf.FloorToInt(py / cellSize);

        // 抓到的是物品中段时，让物品左上角仍然落在指针格，避免整体偏出边界
        gx = Mathf.Clamp(gx, 0, Mathf.Max(0, gridSize - 1));
        gyTop = Mathf.Clamp(gyTop, 0, Mathf.Max(0, gridSize - 1));

        modelX = gx;
        modelY = gridSize - gyTop - h;
        return true;
    }

    /// <summary>拖拽预览：算出落点、是否合法、是否可合成。</summary>
    public bool PreviewDrop(Item item, Vector2 screenPos, bool rotated)
    {
        lastInside = false;
        lastValid = false;
        mergeTarget = null;
        HideHighlight();
        SetSellZoneActive(false);

        if (model == null || item == null) return false;

        overSell = IsOverSellZone(screenPos);
        SetSellZoneActive(overSell);

        int w = rotated ? item.data.gridHeight : item.data.gridWidth;
        int h = rotated ? item.data.gridWidth : item.data.gridHeight;
        int gx, gy;
        if (!TryGetCellAt(screenPos, w, h, out gx, out gy)) return false;

        lastInside = true;
        lastX = gx;
        lastY = gy;

        // 落在同名物品上优先判合成
        Item under = model.GetItem(gx, gridSize - gy - 1);
        if (under != null && under != item && under.CanMergeWith(item))
        {
            mergeTarget = under;
            lastValid = true;
            int ox, oy;
            model.TryGetOrigin(under, out ox, out oy);
            PaintHighlight(ox, gridSize - oy - under.GetGridHeight(), under.GetGridWidth(), under.GetGridHeight(), MergeTint);
            if (tileMap.ContainsKey(under)) tileMap[under].SetMergeState(true);
            return true;
        }

        bool ok = model.CanPlace(item, gx, gy, rotated, item);
        if (overSell) { lastValid = true; return true; }
        lastValid = ok;
        PaintHighlight(gx, gridSize - gy - h, w, h, ok ? Valid : Invalid);
        return ok;
    }

    /// <summary>提交落点。返回是否消耗了一次拖拽（true 表示已处理，调用方不必再回滚）。</summary>
    public bool CommitDrop(Item item, bool rotated)
    {
        if (model == null || item == null) return false;

        if (overSell && SellRequested != null)
        {
            int x, y;
            if (model.TryGetOrigin(item, out x, out y))
            {
                model.RemoveItem(item);
                SellRequested(item);
                Changed?.Invoke();
                return true;
            }
        }

        if (!lastInside || lastX == int.MinValue) return false;

        if (mergeTarget != null)
        {
            Item target = mergeTarget;
            mergeTarget = null;
            int ox, oy;
            if (!model.TryGetOrigin(target, out ox, out oy)) return false;
            if (!target.CanMergeWith(item)) return false;

            target.Absorb(item);
            if (model.TryGetOrigin(item, out ox, out oy)) { }
            model.RemoveItem(item);
            Changed?.Invoke();
            if (Message != null) Message(Loc.T(Loc.L.ToastBoughtUpgraded, item.data.itemName));
            return true;
        }

        if (!lastValid) return false;
        if (!model.Move(item, lastX, lastY, rotated)) return false;
        Changed?.Invoke();
        return true;
    }

    /// <summary>商店拖拽用：按 ItemData 预览落点（还没有物品实例）。</summary>
    public bool PreviewDropPreview(Vector2 screenPos, bool rotated, ItemData data)
    {
        if (data == null) return false;
        Item probe = new Item(data);
        return PreviewDrop(probe, screenPos, rotated);
    }

    /// <summary>清掉预览高亮与落点状态（商店拖拽结束时调用）。</summary>
    public void ClearPreview()
    {
        HideHighlight();
        SetSellZoneActive(false);
        lastInside = false;
        lastValid = false;
        lastX = lastY = int.MinValue;
        mergeTarget = null;
        overSell = false;
    }

    public bool IsOverSellZone(Vector2 screenPos)
    {
        return sellZone != null &&
               RectTransformUtility.RectangleContainsScreenPoint(sellZone, screenPos, null);
    }

    private void SetSellZoneActive(bool active)
    {
        if (sellZone == null) return;
        if (sellZoneLit == active) return;
        sellZoneLit = active;
        Image img = sellZone.GetComponent<Image>();
        if (img != null)
            img.color = active ? UIFactory.A(UIFactory.Red, 0.30f) : UIFactory.L(0.96f, 0.42f, 0.34f, 0.13f);
        sellZone.localScale = Vector3.one * (active ? 1.02f : 1f);
    }

    // ------------------------------------------------------------ 拖拽

    public void BeginDrag(ItemTile tile, PointerEventData eventData)
    {
        if (!interactive || tile == null || tile.Item == null || draggingActive) return;

        dragging = tile;
        dragItem = tile.Item;
        dragRotated = dragItem.isRotated;
        draggingActive = true;
        tile.IsDragging = true;

        // 记录按下时的抓取偏移并全程保持，物品不会「跳」到指针下面
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(tile.Rect, eventData.position, null,
                out Vector2 local))
        {
            Vector2 center = tile.Rect.rect.center;
            grabOffset = new Vector2(center.x - local.x, center.y - local.y);
        }
        else
        {
            grabOffset = Vector2.zero;
        }

        ClearHover();
        ghost = DragGhost.Create(dragLayer, dragItem.data, cellSize);
        ghost.SetStack(dragItem.stackCount);
        ghost.Apply(dragItem.data, dragRotated, cellSize);
        tile.gameObject.SetActive(false);
        GameAudio.Play(Sfx.Place, 0.5f);
    }

    public void UpdateDrag(PointerEventData eventData)
    {
        if (!draggingActive || ghost == null) return;
        ghost.Follow(eventData.position, grabOffset);
        PreviewDrop(dragItem, eventData.position, dragRotated);
    }

    private void Update()
    {
        // StandaloneInputModule 只在指针真的移动的帧发 OnDrag，
        // 停住再按 R（正是提示里教的用法）会完全没反应，所以在这里采样
        if (!draggingActive || dragItem == null) return;
        if (Input.GetKeyDown(KeyCode.R) || Input.GetMouseButtonDown(1))
        {
            dragRotated = !dragRotated;
            ghost.Apply(dragItem.data, dragRotated, cellSize);
            GameAudio.Play(Sfx.Rotate, 0.7f);
            PreviewDrop(dragItem, Input.mousePosition, dragRotated);
        }
    }

    public void EndDrag(ItemTile tile, PointerEventData eventData)
    {
        if (!draggingActive || dragItem == null) { CancelDrag(); return; }

        Item moving = dragItem;
        bool rotated = dragRotated;
        PreviewDrop(moving, eventData.position, rotated);

        bool handled = CommitDrop(moving, rotated);
        if (!handled && lastInside && !overSell) ReportDropFailure(moving);

        FinishDrag();
        RefreshTiles();
        if (Changed != null) Changed();
    }

    private void ReportDropFailure(Item item)
    {
        if (Message == null) return;
        if (mergeTarget != null) { Message(Loc.T(Loc.L.ToastStackFull, item.MaxStack)); return; }
        Message(Loc.T(Loc.L.ToastRotateToFit));
        GameAudio.Play(Sfx.Error, 0.7f);
    }

    private void FinishDrag()
    {
        if (ghost != null) { ghost.Dispose(); ghost = null; }
        if (dragging != null && dragging.gameObject != null) dragging.gameObject.SetActive(true);
        if (dragging != null) dragging.IsDragging = false;
        dragging = null;
        dragItem = null;
        draggingActive = false;
        overSell = false;
        mergeTarget = null;
        lastInside = false;
        lastValid = false;
        lastX = lastY = int.MinValue;
        HideHighlight();
        SetSellZoneActive(false);
    }

    public void CancelDrag(bool rebuild = true)
    {
        if (!draggingActive) return;
        FinishDrag();
        if (rebuild) RefreshTiles();
    }

    public void SetInteractive(bool value)
    {
        interactive = value;
        for (int i = 0; i < tiles.Count; i++) tiles[i].enabled = value;
    }

    private void OnDisable() { CancelDrag(false); }

    public void ClearHover()
    {
        for (int i = 0; i < tiles.Count; i++) tiles[i].SetVisualState(false);
        ClearSynergyHighlight();
    }

    public void NotifyHover(Item item, bool enter)
    {
        if (enter) ApplySynergyHighlight(item); else ClearSynergyHighlight();
        if (HoverChanged != null) HoverChanged(item, enter);
    }

    private void ApplySynergyHighlight(Item item)
    {
        ClearSynergyHighlight();
        for (int i = 0; i < tiles.Count; i++) tiles[i].SetSynergyState(false);
        if (model == null || item == null) return;

        SynergyInfo info = model.GetSynergy(item);
        if (info.Total == 0) return;

        // 点亮所有能共鸣的邻居：玩家一眼就能看出「还能往哪贴」
        int ox, oy;
        if (!model.TryGetOrigin(item, out ox, out oy)) return;
        int w = item.GetGridWidth(), h = item.GetGridHeight();
        for (int px = ox; px < ox + w; px++) LightNeighbour(px, oy - 1, item);
        for (int px = ox; px < ox + w; px++) LightNeighbour(px, oy + h, item);
        for (int py = oy; py < oy + h; py++) LightNeighbour(ox - 1, py, item);
        for (int py = oy; py < oy + h; py++) LightNeighbour(ox + w, py, item);
    }

    private void LightNeighbour(int x, int y, Item self)
    {
        Item other = model.GetItem(x, y);
        if (other == null || other == self) return;
        if (other.data.itemType != self.data.itemType) return;
        ItemTile tile;
        if (tileMap.TryGetValue(other, out tile)) tile.SetSynergyState(true);
    }

    private void ClearSynergyHighlight()
    {
        for (int i = 0; i < tiles.Count; i++) tiles[i].SetSynergyState(false);
    }

    /// <summary>右键旋转：先原地转，转不下就找最近的位置；都不行就提示。</summary>
    public void RequestRotate(Item item)
    {
        if (!interactive || model == null || item == null) return;
        if (!item.data.canRotate) { if (Message != null) Message(Loc.T(Loc.L.ToastRotateToFit)); return; }

        int ox, oy;
        if (!model.TryGetOrigin(item, out ox, out oy)) return;
        bool target = !item.isRotated;

        if (model.CanPlace(item, ox, oy, target, item))
        {
            model.Place(item, ox, oy, target);
        }
        else
        {
            int nx, ny;
            if (!FindRotationSpot(item, ox, oy, target, out nx, out ny))
            {
                if (Message != null) Message(Loc.T(Loc.L.ToastRotateToFit));
                GameAudio.Play(Sfx.Error, 0.6f);
                return;
            }
            model.Move(item, nx, ny, target);
        }

        ClearHover();
        RefreshTiles();
        if (Changed != null) Changed();
    }

    private bool FindRotationSpot(Item item, int ox, int oy, bool rotated, out int x, out int y)
    {
        for (int radius = 1; radius <= gridSize; radius++)
            for (int dx = -radius; dx <= radius; dx++)
                for (int dy = -radius; dy <= radius; dy++)
                {
                    if (Mathf.Abs(dx) != radius && Mathf.Abs(dy) != radius) continue;
                    int nx = ox + dx, ny = oy + dy;
                    if (nx < 0 || ny < 0 || nx >= gridSize || ny >= gridSize) continue;
                    if (!model.CanPlace(item, nx, ny, rotated, item)) continue;
                    x = nx;
                    y = ny;
                    return true;
                }
        x = y = -1;
        return false;
    }

    public bool SellItem(Item item)
    {
        if (item == null || !interactive) return false;
        if (SellRequested == null) return false;
        if (!model.RemoveItem(item)) return false;
        SellRequested(item);
        RefreshTiles();
        if (Changed != null) Changed();
        return true;
    }
}
