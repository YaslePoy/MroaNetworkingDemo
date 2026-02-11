using System;
using Example.Frontend;
using mROA.Abstract;
using mROA.Implementation;
using Unity.Entities;
using Unity.NetCode;

namespace MroaDots.UnityTransport
{
    [WorldSystemFilter(WorldSystemFilterFlags.ClientSimulation | WorldSystemFilterFlags.ThinClientSimulation)]
    public partial class FrontendBridgeSystem : SystemBase
    {
        public static IChannelInteractionModule InteractionModule;
        public static IContextualSerializationToolKit Serialization;
        public static IEndPointContext Context;

        private BridgeState _connectionState;

        protected override void OnCreate()
        {
            RequireForUpdate<NetworkStreamConnection>();
        }

        protected override void OnUpdate()
        {
            if (_connectionState == BridgeState.Connecting)
            {
                Connect();
            }
            ReadWriteMessages();
        }

        private void Connect()
        {
            InteractionModule.IsConnected = () => true;
            InteractionModule.OnDisconnected += _ => Reconnect();
            InteractionModule.PostMessageAsync(new NetworkMessage(Serialization, new ClientConnect(), Context));
            InteractionModule.GetNextMessageReceiving().AsTask().ContinueWith(r =>
            {
                var idMessage = r.Result;
                if (idMessage.MessageType != EMessageType.IdAssigning)
                {
                    throw new Exception(
                        $"Incorrect message type. Must be IdAssigning, current : {idMessage.MessageType.ToString()}");
                }

                var assignment = Serialization.Deserialize<IdAssignment>(idMessage.Data, Context);
                InteractionModule.ConnectionId = -assignment.Id;
                Context.HostId = assignment.Id;
                Context.OwnerId = assignment.Id;
            });
        }

        private void ReadWriteMessages()
        {
            
        }

        private void Reconnect()
        {
        }
    }
}