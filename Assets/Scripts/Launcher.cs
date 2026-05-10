//using System.Collections;
//using System.Collections.Generic;
//using UnityEngine;
//using Photon.Pun;

//public class Launcher : MonoBehaviourPunCallbacks
//{
//    void Start()
//    {
//        PhotonNetwork.ConnectUsingSettings();
//    }

//    public override void OnConnectedToMaster()
//    {
//        base.OnConnectedToMaster();
//        Debug.Log("Welcome Michael");

//        PhotonNetwork.JoinOrCreateRoom("Room", new Photon.Realtime.RoomOptions() { MaxPlayers = 6 }, default);
//    }


//}
