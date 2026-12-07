using System.Collections.Generic;
using UnityEngine;

/// <summary>物品图标资源访问器。</summary>
public static class ItemArt
{
    private static readonly Dictionary<int, Sprite> cache = new Dictionary<int, Sprite>();

    public static Sprite Get(int id)
    {
        Sprite s;
        if (cache.TryGetValue(id, out s) && s != null) return s;

        s = Resources.Load<Sprite>("Art/Items/item_" + id);
        cache[id] = s;
        if (s == null) Debug.LogWarning("[ItemArt] 缺少物品图标: " + id);
        return s;
    }

    public static Sprite Get(ItemData data)
    {
        if (data == null) return null;
        return Get(data.id);
    }
}
