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
    //private Vector3[] diceVertices;
    public static Dice Instance { get; private set; }

    // 防重复请求标记
    private bool isRequestingRoll = false;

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

    void Start()
    {
        //MeshFilter mf = diceTransform.GetComponent<MeshFilter>();
        //diceVertices = mf.mesh.vertices;
    }

    public void RollDice()
    {
        if (isRolling || isRequestingRoll)
        {
            Debug.LogWarning("骰子正在滚动中或已发送请求");
            return;
        }
        PlayerData localPlayer = PlayerData.GetLocalPlayer();
        if (localPlayer == null)
        {
            Debug.LogError("无法获取本地玩家！");
            return;
        }
        if (!localPlayer.IsRoll)
        {
            Debug.LogWarning($"不是你的回合，不能掷骰子！");
            return;
        }

        // 切换摄像机
        PlayerMovement movement = localPlayer.GetComponent<PlayerMovement>();
        if (movement != null)
        {
            movement.SwitchToDiceCamera();
        }

        // ✅ 修复：客户端向主机请求掷骰子，由主机生成随机种子
        isRequestingRoll = true;
        photonView.RPC("RPC_RequestRollDice", RpcTarget.MasterClient);
    }

    // ✅ 主机处理掷骰子请求，生成权威的随机种子
    [PunRPC]
    private void RPC_RequestRollDice(PhotonMessageInfo info)
    {
        if (!PhotonNetwork.IsMasterClient) return;

        // 校验：只有当前回合玩家才能请求掷骰子
        int requesterActor = info.Sender.ActorNumber;
        if (!NetworkManager.Instance.IsCurrentTurnPlayer(requesterActor))
        {
            Debug.LogWarning($"非当前回合玩家请求掷骰子，拒绝：{info.Sender.NickName}");
            return;
        }

        // 主机生成统一的随机种子，客户端无法篡改
        int randomSeed = Random.Range(int.MinValue, int.MaxValue);
        photonView.RPC("RPC_RollDice", RpcTarget.All, randomSeed);
    }

    // 所有客户端用主机给的种子执行动画，保证完全同步
    [PunRPC]
    private void RPC_RollDice(int randomSeed)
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

        StartCoroutine(WaitForDiceStop());
    }

    private IEnumerator WaitForDiceStop()
    {
        yield return new WaitForSeconds(checkDelay);
        while (rb.velocity.magnitude > 0.01f || rb.angularVelocity.magnitude > 0.01f)
        {
            yield return null;
        }

        int dicePoint = GetDicePoint();
        Debug.Log($"骰子停了！点数是: {dicePoint}");
        isRolling = false;

        OnDicePointReady(dicePoint);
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

    private void OnDicePointReady(int point)
    {
        PlayerData localPlayer = PlayerData.GetLocalPlayer();
        if (localPlayer == null)
        {
            Debug.LogError("[OnDicePointReady] 无法获取本地玩家！");
            return;
        }

        // ========== 修改：仅本地玩家记录掷骰子 ==========
        if (localPlayer.photonView.IsMine)
        {
            HistoryManager.RecordRollDice(
                localPlayer.playerName,
                localPlayer.photonView.Owner.ActorNumber,
                point
            );
        }

        // 黑金卡效果，由主机校验后同步
        if (localPlayer.buffs.Contains(BuffType.BlackGoldAddStep))
        {
            point += 1;
            localPlayer.photonView.RPC("RPC_RemoveBuff", RpcTarget.All, (int)BuffType.BlackGoldAddStep);
            Debug.Log("黑金卡：骰子+1步！");
        }

        if (!localPlayer.IsRoll)
        {
            Debug.LogError($"不是当前回合，不能移动！");
            return;
        }

        PlayerMovement movement = localPlayer.GetComponent<PlayerMovement>();
        if (movement == null)
        {
            Debug.LogError($"玩家没有PlayerMovement组件！");
            return;
        }

        movement.SwitchBackToPlayerCamera();
        movement.StartMoveByDicePoint(point);
    }
}