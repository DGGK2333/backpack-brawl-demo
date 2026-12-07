using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
// 键鼠 / 手柄焦点管理。
// 只做三件事：判断玩家是不是开始用导航键、给当前界面一个合理的默认焦点、弹层打开/关闭时
// 把焦点推过去再还回来。手柄（Steam Deck）与键盘共用同一套路径。
public static class UIFocus {
    private static EventSystem cached;
    // 打开弹层前的焦点，关掉弹层时还回去；没有它，每关一个面板焦点就变成 null。
    private static readonly Stack<GameObject> history = new Stack<GameObject>();
    private static float repeatAt;
    private static bool axisChecked, axisOk = true;
    public static EventSystem Events {
        get {
            // 必须用 == null（Unity 的伪空）判：场景重建后旧引用是「假 null」，is null 认不出来。
            if (cached == null) cached = Object.FindObjectOfType<EventSystem>(); return cached;
        }
    }
    public static bool HasSelection {
        get { return Events != null && Events.currentSelectedGameObject != null; }
    }
    // 选中一个控件；不可用或未激活时静默跳过。
    public static void Select(Selectable target) {
        if (target == null || Events == null) return; if (!target.gameObject.activeInHierarchy || !target.IsInteractable()) return;
        Events.SetSelectedGameObject(target.gameObject);
    }
    // 首选不可用（例如已通关时「开始战斗」灰着）就退到备用控件。
    public static void Select(Selectable preferred, Selectable fallback) {
        Select(preferred); if (!HasSelection) Select(fallback);
    }
    // 打开弹层：记下当前焦点。
    public static void Push() {
        GameObject current = Events != null ? Events.currentSelectedGameObject : null; history.Push(current);
    }
    // 关闭弹层：把焦点还给打开它的那个控件。
    public static void Pop() {
        while (history.Count > 0) {
            GameObject previous = history.Pop(); if (previous == null) continue; Events.SetSelectedGameObject(previous); return;
        }
    }
    public static void Clear() {
        if (Events != null) Events.SetSelectedGameObject(null);
    }
    // 玩家是否刚按下导航键（方向键 / WASD 之外的 Tab、或手柄摇杆与十字键）。
    // 只有这时才该抢焦点，否则鼠标玩家会看到多余的选中框。
    public static bool NavigationPressed() {
        if (Input.GetKeyDown(KeyCode.Tab) || Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.DownArrow)
            || Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.RightArrow)) return true;
        if (Time.unscaledTime < repeatAt) return false;
        // 手柄走 Input Manager 的 Horizontal/Vertical（StandaloneInputModule 用的也是这两条轴）。
        // 工程里没有定义这两条轴时只关掉手柄检测，不抛异常。
        if (!axisChecked) {
            axisChecked = true;
            try { Input.GetAxisRaw("Horizontal"); Input.GetAxisRaw("Vertical"); } catch (System.ArgumentException) { axisOk = false; }
        }
        if (!axisOk) return false;
        float h = Input.GetAxisRaw("Horizontal"), v = Input.GetAxisRaw("Vertical");
        if (Mathf.Abs(h) < 0.5f && Mathf.Abs(v) < 0.5f) return false; repeatAt = Time.unscaledTime + 0.22f; return true;
    }
}
