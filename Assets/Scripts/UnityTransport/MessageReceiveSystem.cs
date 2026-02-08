using System;
using Unity.Collections;
using Unity.Entities;
using Unity.NetCode;
using UnityEngine;

namespace MroaDots.UnityTransport
{
    public partial class MessageReceiveSystem : SystemBase
    {
        protected override void OnCreate()
        {
            RequireForUpdate<MroaMessageRPC>();
        }

        protected override void OnUpdate()
        {
            var commandBuffer = new EntityCommandBuffer(Allocator.Temp);
            foreach (var (message, entity) in SystemAPI
                         .Query<RefRO<MroaMessageRPC>>().WithEntityAccess())
            {
                var msg = message.ValueRO.ToNetworkMessage();
                Debug.Log($"{msg} : [{Convert.ToBase64String(msg.Data)}]");
                commandBuffer.DestroyEntity(entity);
            }
            
            commandBuffer.Playback(EntityManager);
        }
    }
}