using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 键鼠 / 手柄焦点管理。
///
/// 整个项目以前没有一处 <c>SetSelectedGameObject</c>：<see cref="UIFactory.Button"/> 里
/// 专门为键盘导航调过 <c>selectedColor</c>，可没有任何对象会被选中，于是方向键摸过去
/// 全是盲选、手柄完全没法用。这里只做三件事：判断玩家是不是开始用导航键、
/// 给当前界面一个合理的默认焦点、弹层打开时把焦点推到主按钮。
/// </summary>
public static class UIFocus
{
    private static EventSystem cached;

    public static EventSystem Events
    {
        get
        {
            if (cached == null) cached = UnityEngine.Object.FindObjectOfType<EventSystem>();
            return cached;
        }
    }

    public static bool HasSelection
    {
        get { return Events != null && Events.currentSelectedGameObject != null; }
    }

    /// <summary>选中一个控件；不可用或未激活时静默跳过。</summary>
    public static void Select(Selectable target)
    {
        if (target == null || Events == null) return;
        if (!target.gameObject.activeInHierarchy || !target.IsInteractable()) return;
        Events.SetSelectedGameObject(target.gameObject);
    }

    /// <summary>首选不可用（例如已通关时「开始战斗」灰着）就退到备用控件。</summary>
    public static void Select(Selectable preferred, Selectable fallback)
    {
        Select(preferred);
        if (!HasSelection) Select(fallback);
    }

    public static void Clear()
    {
        if (Events != null) Events.SetSelectedGameObject(null);
    }

    /// <summary>玩家是否刚按下方向键 / Tab：只有这时才该抢焦点，否则鼠标玩家会看到多余的选中框。</summary>
    public static bool NavigationPressed()
    {
        return Input.GetKeyDown(KeyCode.Tab)
            || Input.GetKeyDown(KeyCode.UpArrow)
            || Input.GetKeyDown(KeyCode.DownArrow)
            || Input.GetKeyDown(KeyCode.LeftArrow)
            || Input.GetKeyDown(KeyCode.RightArrow);
    }
}
