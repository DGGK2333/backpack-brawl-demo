using UnityEngine;
// 弹层尺寸夹取：屏幕比设计稿矮或窄时按比例收，永远留 7% 边距。
// 固定尺寸的模态框在 1280×720 与 32:9 下都会掉出屏幕，底部的确认按钮随之点不到。
[RequireComponent(typeof(RectTransform))]
public class ModalFit : MonoBehaviour {
    // 设计稿尺寸。
    public Vector2 Want = new Vector2(600f, 400f);
    private Vector2 applied = new Vector2(-1f, -1f);
    private RectTransform rt;
    private void Awake() { rt = (RectTransform)transform; Apply(); }
    private void OnRectTransformDimensionsChange() { Apply(); }
    public void Apply() {
        if (rt == null) rt = (RectTransform)transform; Transform parent = rt.parent; if (parent == null) return;
        Rect area = (parent as RectTransform) != null ? ((RectTransform)parent).rect : new Rect(0f, 0f, 1920f, 1080f);
        float maxW = Mathf.Max(240f, area.width * 0.93f), maxH = Mathf.Max(200f, area.height * 0.93f);
        Vector2 size = new Vector2(Mathf.Min(Want.x, maxW), Mathf.Min(Want.y, maxH));
        if (size == applied) return; applied = size; rt.sizeDelta = size;
    }
}
