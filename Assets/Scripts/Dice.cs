using UnityEngine;
using System.Collections;
using Photon.Pun;
public class Dice : MonoBehaviourPun
{
    [Header("骰子组件")]
    public Rigidbody rb;
    public Transform diceTransform;
    [Header("参数")]
    public float throwForce = 10f;
    public float torqueForce = 5f;
    public float checkDelay = 2f;
    private bool isRolling = false;
    public static Dice Instance { get; private set; }
    // 防重复请求标记
    private bool isRequestingRoll = false;
    private float rollRequestTime = 0f;
    private const float ROLL_REQUEST_TIMEOUT = 5f; // RPC请求超时时间

    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    /// <summary>
    /// 重置骰子状态，在回合切换时调用，防止状态残留导致无法掷骰子
    /// </summary>
    public void ResetDiceState()
    {
        if (isRolling || isRequestingRoll)
        {
            Debug.Log("[Dice] 回合切换，重置骰子状态 isRolling=" + isRolling +
                      " isRequestingRoll=" + isRequestingRoll);
        }
        isRolling = false;
        isRequestingRoll = false;
        rollRequestTime = 0f;
        // 确保刚体停止运动
        if (rb != null)
        {
            rb.isKinematic = true;
            rb.velocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }
        // 重置骰子位置
        if (diceTransform != null)
        {
            diceTransform.localPosition = new Vector3(0, 2, 0);
        }
    }

    public void RollDice()
    {
        // 检查是否正在滚动或请求中，带超时保护
        if (isRolling) return;
        if (isRequestingRoll)
        {
            // 超时自动重置，防止网络延迟导致永远卡死
            if (Time.time - rollRequestTime > ROLL_REQUEST_TIMEOUT)
            {
                Debug.LogWarning("[Dice] 掷骰子请求超时，自动重置状态");
                isRequestingRoll = false;
            }
            else
            {
                return;
            }
        }
        PlayerData localPlayer = PlayerData.GetLocalPlayer();
        if (localPlayer == null)
        {
            return;
        }

        if (!localPlayer.IsRoll || !NetworkManager.Instance.IsCurrentTurnPlayer(PhotonNetwork.LocalPlayer.ActorNumber))
        {
            return;
        }
        // 切换摄像机
        PlayerMovement movement = localPlayer.GetComponent<PlayerMovement>();
        if (movement != null)
        {
            movement.SwitchToDiceCamera();
        }

        isRequestingRoll = true; rollRequestTime = Time.time; //防止重复点击+记录请求时间
        photonView.RPC("RPC_RequestRollDice", RpcTarget.MasterClient);
    }
    [PunRPC]
    private void RPC_RequestRollDice(PhotonMessageInfo info)
    {
        if (!PhotonNetwork.IsMasterClient) return;
        int requesterActor = info.Sender.ActorNumber;
        if (!NetworkManager.Instance.IsCurrentTurnPlayer(requesterActor))
        {
            return;
        }
        int randomSeed = Random.Range(int.MinValue, int.MaxValue);
        photonView.RPC("RPC_RollDice", RpcTarget.All, randomSeed, requesterActor);
    }
    // 所有客户端用主机给的种子执行动画，保证完全同步
    [PunRPC]
    private void RPC_RollDice(int randomSeed, int requesterActor)
    {
        Random.InitState(randomSeed);
        isRequestingRoll = false;
        isRolling = true;
        rb.isKinematic = false;
        diceTransform.localPosition = new Vector3(0, 2, 0);
        diceTransform.localRotation = Random.rotation;
        Vector3 force = new Vector3(
            Random.Range(-1f, 1f),
            1f,
            Random.Range(-1f, 1f)
        ).normalized * throwForce;
        rb.AddForce(force);
        Vector3 torque = new Vector3(
            Random.Range(-1f, 1f),
            Random.Range(-1f, 1f),
            Random.Range(-1f, 1f)
        ).normalized * torqueForce;
        rb.AddTorque(torque);
        StartCoroutine(WaitForDiceStop(requesterActor));
    }
    private IEnumerator WaitForDiceStop(int requesterActor)
    {
        yield return new WaitForSeconds(checkDelay);
        while (rb.velocity.magnitude > 0.01f || rb.angularVelocity.magnitude > 0.01f)
        {
            yield return null;
        }
        int dicePoint = GetDicePoint();
        isRolling = false;
        OnDicePointReady(dicePoint, requesterActor);
    }
    private int GetDicePoint()
    {
        (Vector3 localNormal, int point)[] faces = new (Vector3, int)[]
        {
            (Vector3.up, 2),
            (Vector3.down, 5),
            (Vector3.right, 4),
            (Vector3.left, 3),
            (Vector3.forward, 1),
            (Vector3.back, 6)
        };
        float maxDot = -Mathf.Infinity;
        int result = 1;
        foreach (var face in faces)
        {
            Vector3 worldNormal = transform.TransformDirection(face.localNormal);
            float dot = Vector3.Dot(worldNormal, Vector3.up);
            if (dot > maxDot)
            {
                maxDot = dot;
                result = face.point;
            }
        }
        return result;
    }

    private void OnDicePointReady(int point, int requesterActor)
    {

        if (PhotonNetwork.LocalPlayer.ActorNumber != requesterActor)
        {
            return;
        }

        PlayerData localPlayer = PlayerData.GetLocalPlayer();
        if (localPlayer == null)
        {
            return;
        }

        // 记录掷骰子
        ActionLogManager.Log(localPlayer.playerName, ActionType.RollDice,
            $"掷出了 {point} 点", point, localPlayer.photonView.Owner.ActorNumber);

        // 黑金卡效果，由主机校验后同步
        if (PhotonNetwork.IsMasterClient && localPlayer.buffs.Contains(BuffType.BlackGoldAddStep))
        {
            if (localPlayer.blackGoldFreeRentRemainingTimes > 1)
            {
                point += 1;
                localPlayer.blackGoldFreeRentRemainingTimes--;
            }
            else
            {
                localPlayer.blackGoldFreeRentRemainingTimes = 0;
                point += 1;
                localPlayer.photonView.RPC("RPC_RemoveBuff", RpcTarget.All, (int)BuffType.BlackGoldAddStep);
            }
        }
        //修复：移除PhotonNetwork.IsMasterClient检查，当前回合玩家执行即可
        //RPC_SetNextStepDouble会通过RPC同步给所有客户端
        if (localPlayer.nextStepDouble)
        {
            point *= 2;
            // 翻倍后取消效果，只生效一次
            localPlayer.photonView.RPC("RPC_SetNextStepDouble", RpcTarget.All, false);
        }
        PlayerMovement movement = localPlayer.GetComponent<PlayerMovement>();
        if (movement == null)
        {
            return;
        }
        movement.SwitchBackToPlayerCamera();
        movement.StartMoveByDicePoint(point);
    }
}