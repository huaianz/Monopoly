using UnityEngine;
using Photon.Pun;
[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviourPun
{
    // 移动速度
    public float moveSpeed = 5f;
    // 旋转速度
    public float rotateSpeed = 10f;
    private CharacterController cc;
    private Transform camTransform;

    private void Awake()
    {
        cc = GetComponent<CharacterController>();
        // 先尝试获取一次摄像机
        if (Camera.main != null)
        {
            camTransform = Camera.main.transform;
        }
        // 远程玩家禁用自己的控制器
        if (!photonView.IsMine)
        {
            enabled = false;
        }
    }

    //private void Update()
    //{
    //    if (photonView.IsMine)
    //    {
    //        Move();
    //        Rotate();
    //    }
    //}

    //// 移动逻辑：WSAD控制
    //void Move()
    //{
    //    // 【修复】如果camTransform还没获取到，重新尝试获取
    //    if (camTransform == null)
    //    {
    //        if (Camera.main != null)
    //        {
    //            camTransform = Camera.main.transform;
    //            Debug.Log("[PlayerController] 重新获取到摄像机");
    //        }
    //        else
    //        {
    //            // 如果还是没找到摄像机，先不执行移动，避免崩溃
    //            return;
    //        }
    //    }

    //    float horizontal = Input.GetAxis("Horizontal");
    //    float vertical = Input.GetAxis("Vertical");

    //    // 根据摄像机的朝向计算移动方向
    //    Vector3 forward = camTransform.forward;
    //    Vector3 right = camTransform.right;
    //    forward.y = 0;
    //    right.y = 0;
    //    forward.Normalize();
    //    right.Normalize();

    //    Vector3 moveDir = forward * vertical + right * horizontal;
    //    cc.Move(moveDir * moveSpeed * Time.deltaTime);
    //}

    //// 旋转逻辑：鼠标控制
    //void Rotate()
    //{
    //    float mouseX = Input.GetAxis("Mouse X") * rotateSpeed * Time.deltaTime;
    //    transform.Rotate(0, mouseX, 0);
    //}
}