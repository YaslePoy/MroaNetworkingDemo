using System;
using System.Collections.Generic;
using mROA.Abstract;
using mROA.Implementation;
using Unity.Collections;
using Unity.Entities;
using Unity.NetCode;
using UnityEngine;

namespace MroaDots.UnityTransport
{
    public partial class MessageReceiveSystem : SystemBase
    {
        public static List<(NetworkMessage, Entity)> IncomingMessages = new(16);
        public static IContextualSerializationToolKit SerializationToolKit;
        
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
                IncomingMessages.Add((msg, entity));
                commandBuffer.DestroyEntity(entity);
                
                message.ValueRO.Free();
            }
            
            commandBuffer.Playback(EntityManager);
        }
    }
}