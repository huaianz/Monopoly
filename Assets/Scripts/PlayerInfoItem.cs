using Photon.Pun;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

public class PlayerInfoItem : MonoBehaviour
{
    public Text text_Name;
    public Text text_HP;
    public Text text_Money;
    public Text text_Property;
    public PlayerData targetPlayer;//声明一个palyerdata，表示这个UI要显示那个玩家的数据

    // 初始化条目，绑定对应的玩家数据
    public void Init(PlayerData player)
    {
        targetPlayer = player;
        RefreshInfo();
    }

    void Update()
    {

    }

    private void OnEnable()
    {
        EventHandler.UpdatePlayerUI += RefreshInfo;
    }
    private void OnDisable()
    {
        EventHandler.UpdatePlayerUI -= RefreshInfo;
    }

    // 刷新玩家的所有信息（如果每帧都进行更新的话会导致产生大量GC）
    public void RefreshInfo()
    {
        //先取一个默认名字作为玩家名，后续获取到再更改
        string displayName = "玩家";

        // 先判断photonView.Owner是不是已经初始化好了
        if (targetPlayer.photonView != null && targetPlayer.photonView.Owner != null)
        {
            // 初始化好了就用lobby里的昵称
            displayName = targetPlayer.photonView.Owner.NickName;
        }
        // 如果还没初始化好，就先用PlayerData里的playerName
        else if (!string.IsNullOrEmpty(targetPlayer.playerName))
        {
            displayName = targetPlayer.playerName;
        }

        text_Name.text = $"玩家{displayName}";
        text_HP.text = $"生命值:{targetPlayer.hp}";
        text_Money.text = $"金钱:{targetPlayer.money}";

        // 地产的部分不用改
        StringBuilder propertyStr = new StringBuilder();
        propertyStr.Append("地产");
        if (targetPlayer.ownedPropertyIds.Count > 0)
        {
            propertyStr.AppendLine($"（共{targetPlayer.ownedPropertyIds.Count}个）");
            foreach (int propertyId in targetPlayer.ownedPropertyIds)
            {
                if (MapManager.Instance != null && MapManager.Instance.gridList != null)
                {
                    //所有地产都在普通地图，强制从普通地图获取数据
                    GridData grid = MapManager.Instance.GetGridData(MapType.Normal, propertyId);
                    if (grid != null)
                    {
                        propertyStr.AppendLine($"  • {grid.gridName}");
                    }
                }
            }
        }
        else
        {
            propertyStr.Append("：无");
        }
        text_Property.text = propertyStr.ToString();
    }
}