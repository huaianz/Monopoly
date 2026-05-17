using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public static class EventHandler//定义了一个静态类，不能被实例化，只能通过类名直接访问其成员
{
    //刷新玩家信息
    public static event Action UpdatePlayerUI;

    public static void CallUpdatePlayerUIEvent()
    {
        UpdatePlayerUI?.Invoke();
    }
    public static event Action<int> UpdateTipsUI;

    public static void CallUpdateTipsUI(int textIndex)
    {
        UpdateTipsUI?.Invoke(textIndex);
    }
}