using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using mROA.Implementation;
using Unity.Collections;
using Unity.Entities;
using Unity.NetCode;
using Unity.Networking.Transport;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MroaDots.UnityTransport
{
    [WorldSystemFilter(WorldSystemFilterFlags.ClientSimulation | WorldSystemFilterFlags.ServerSimulation |
                       WorldSystemFilterFlags.ThinClientSimulation)]
    public partial class MessageSendSystem : SystemBase
    {
        public static List<(NetworkMessage, Entity)> OutcomingMessages = new(16);

        protected override void OnCreate()
        {
            RequireForUpdate<NetworkId>();
        }

        protected override void OnUpdate()
        {
            Debug.Log("Sending message");

            var commandBuffer = new EntityCommandBuffer(Allocator.Temp);

            foreach (var message in OutcomingMessages)
            {
                Debug.Log($"{message} : [{Convert.ToBase64String(message.Item1.Data)}]");


                var req = commandBuffer.CreateEntity();
                commandBuffer.AddComponent(req, new MroaMessageRPC(message.Item1));
                commandBuffer.AddComponent(req, new SendRpcCommandRequest { TargetConnection = message.Item2 });


                Debug.Log("Sent message");
            }

            commandBuffer.Playback(EntityManager);
        }
    }
}
