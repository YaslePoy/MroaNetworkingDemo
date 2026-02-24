using System;
using Example.Frontend;
using mROA.Abstract;
using mROA.Implementation;
using Unity.Entities;
using Unity.NetCode;
using UnityEngine;

namespace MroaDots.UnityTransport
{
    [WorldSystemFilter(WorldSystemFilterFlags.ClientSimulation | WorldSystemFilterFlags.ThinClientSimulation)]
    public partial class FrontendBridgeSystem : SystemBase
    {
        public static IChannelInteractionModule InteractionModule;
        public static IContextualSerializationToolKit Serialization;
        public static IEndPointContext Context;
        public BridgeState State { get; private set; }
        private bool _reconnectionSend;

        private BridgeState _connectionState;

        protected override void OnCreate()
        {
            RequireForUpdate<NetworkStreamConnection>();
        }

        protected override void OnUpdate()
        {
            if (State == BridgeState.Reconnecting && _reconnectionSend == false)
            {
                _reconnectionSend = true;
                Debug.Log("Reconnect");
                Connect();
            }

            if (_connectionState == BridgeState.Connecting)
                Connect();
            else if (_connectionState == BridgeState.Reconnecting)
                Reconnect();
            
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
            ReadIncoming();
            WriteOutcoming();
        }

        private void WriteOutcoming()
        {
            var host = SystemAPI.GetSingletonEntity<NetworkStreamConnection>();
            while (InteractionModule.TrustedPostChanel.TryRead(out var message))
            {
                Debug.Log($"->> {message.MessageType}");
                MessageSendSystem.OutcomingMessages.Add((message, host));
            }

            while (InteractionModule.UntrustedPostChanel.TryRead(out var message))
            {
                Debug.Log($"->> {message.MessageType}");
                MessageSendSystem.OutcomingMessages.Add((message, host));
            }
        }

        private static void ReadIncoming()
        {
            for (int i = 0; i <  MessageReceiveSystem.IncomingMessages.Count; i++)
            {
                var incomingMessage = MessageReceiveSystem.IncomingMessages[i].Item1;
                InteractionModule.ReceiveChanel.Writer.WriteAsync(incomingMessage);
                
            }

            MessageReceiveSystem.IncomingMessages.Clear();
        }

        private void Reconnect()
        {
            State = BridgeState.Online;
            Debug.Log("Connection repaired");
            InteractionModule.Restart(true);
        }
    }
}