using System;
using System.Security.Cryptography;
using mROA.Implementation;
using Unity.Collections;
using Unity.Entities;
using Unity.NetCode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MroaDots.UnityTransport
{
    [WorldSystemFilter(WorldSystemFilterFlags.ClientSimulation | WorldSystemFilterFlags.ServerSimulation |
                       WorldSystemFilterFlags.ThinClientSimulation)]
    public partial class MessageSendSystem : SystemBase
    {
        private InputAction _action;

        protected override void OnCreate()
        {
            _action = InputSystem.actions.FindAction("Jump");
            RequireForUpdate<NetworkId>();
        }

        protected override void OnUpdate()
        {
            if (_action.WasPressedThisFrame())
            {
                Debug.Log("Sending message");
                var message = new NetworkMessage()
                {
                    Data = new byte[64],
                    Id = RequestId.Generate(),
                    MessageType = EMessageType.CallRequest
                };
                RandomNumberGenerator.Fill(message.Data);

                Debug.Log($"{message} : [{Convert.ToBase64String(message.Data)}]");

                var commandBuffer = new EntityCommandBuffer(Allocator.Temp);
                foreach (var (id, entity) in SystemAPI.Query<RefRO<NetworkId>>().WithEntityAccess())
                {
                    var req = commandBuffer.CreateEntity();
                    commandBuffer.AddComponent(req, new MroaMessageRPC(message));
                    commandBuffer.AddComponent(req, new SendRpcCommandRequest { TargetConnection = entity });
                }

                commandBuffer.Playback(EntityManager);
                Debug.Log("Sent message");
            }
        }
    }
}