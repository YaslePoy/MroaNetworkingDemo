using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Example.Shared;
using Microsoft.Extensions.Options;
using mROA.Abstract;
using mROA.Implementation;
using Unity.Collections;
using Unity.Networking.Transport;
using UnityEngine;

namespace Example.Frontend
{
    public class UTFrontendBridge : IFrontendBridge
    {
        private readonly NetworkEndpoint _endPoint;
        private NetworkConnection _server;
        private NetworkDriver _driver;
        private Memory<byte> _messagesBuffer;
        private IContextualSerializationToolKit _serialization;
        public BridgeState State { get; private set; }
        private IChannelInteractionModule _interactionModule;
        private NetworkPipeline _trustedPipeline;
        private List<NetworkMessage> _outcomingBuffer = new();
        private IEndPointContext _context;
        private bool _reconnectionSend = false;

        public UTFrontendBridge(IOptions<UTGatwayOptions> endPoint, IContextualSerializationToolKit serialization, IChannelInteractionModule interactionModule, IEndPointContext context)
        {
            _serialization = serialization;
            _interactionModule = interactionModule;
            _context = context;
            _endPoint = endPoint.Value.Endpoint;
            State = BridgeState.Offline;
            _messagesBuffer = new Memory<byte>(new byte[byte.MaxValue]);
            _driver = NetworkDriver.Create();
            _trustedPipeline = _driver.CreatePipeline(typeof(FragmentationPipelineStage),
                typeof(ReliableSequencedPipelineStage));
        }

        public void Dispose()
        {
            _driver.Disconnect(_server);
            State = BridgeState.Offline;
        }
        
        public Task Connect()
        {
            if (State == BridgeState.Offline)
            {
                State = BridgeState.Connecting;
            }
            else if (State == BridgeState.Disconnected)
            {
                State = BridgeState.Reconnecting;
            }


            _server = _driver.Connect(_endPoint);
            return Task.CompletedTask;
        }

        public void Obstacle()
        {
            Debug.Log("Obstacle");
            _driver.Disconnect(_server);
        }

        public void Disconnect()
        {
            State = BridgeState.Offline;
        }

        public bool IsConnected => State == BridgeState.Online;

        public void Update()
        {
            if (State == BridgeState.Reconnecting && _reconnectionSend == false)
            {
                _reconnectionSend = true;
                Debug.Log("Reconnect");
                Connect();
            }

            if (_driver.GetEventQueueSizeForConnection(_server) == 0)
                _driver.ScheduleUpdate().Complete();

            var buffer = _messagesBuffer.Span;
            while (true)
            {
                var current = _server.PopEvent(_driver, out var reader);

                if (current == NetworkEvent.Type.Empty)
                    break;

                switch (current)
                {
                    case NetworkEvent.Type.Connect:

                        if (State == BridgeState.Connecting)
                        {
                            State = BridgeState.Online;
                            _interactionModule.IsConnected = () =>
                            {
                                var state = _driver.GetConnectionState(_server);
                                Debug.Log(state);
                                return state == NetworkConnection.State.Connected;
                            };
                            _interactionModule.OnDisconnected += _ => { Reconnect(); };
                            _interactionModule.PostMessageAsync(new NetworkMessage(_serialization,
                                new mROA.Implementation.ClientConnect(), _context));

                            _interactionModule.GetNextMessageReceiving().AsTask().ContinueWith(r =>
                            {
                                var idMessage = r.Result;
                                if (idMessage.MessageType != EMessageType.IdAssigning)
                                {
                                    throw new Exception(
                                        $"Incorrect message type. Must be IdAssigning, current : {idMessage.MessageType.ToString()}");
                                }

                                var assignment = _serialization.Deserialize<IdAssignment>(idMessage.Data, _context);
                                _interactionModule.ConnectionId = -assignment.Id;
                                _context.HostId = assignment.Id;
                                _context.OwnerId = assignment.Id;
                            }).ContinueWith((t) => OnConnected?.Invoke());
                        }
                        else if (State == BridgeState.Reconnecting)
                        {
                            State = BridgeState.Online;
                            Debug.Log("Connection repaired");
                            _interactionModule.Restart(true);
                        }

                        break;
                    case NetworkEvent.Type.Data:
                        var slice = buffer[..reader.Length];
                        reader.ReadBytes(slice);
                        var incomingMessage =
                            _serialization.Deserialize<NetworkMessage>(_messagesBuffer[..reader.Length], null);
                        Debug.Log($"<<- {incomingMessage.MessageType}");
                        _interactionModule.ReceiveChanel.Writer.WriteAsync(incomingMessage);
                        break;
                }
            }

            var connectivity = _driver.GetConnectionState(_server);

            if (connectivity == NetworkConnection.State.Connected)
            {
                _outcomingBuffer.Clear();
                while (_interactionModule.TrustedPostChanel.TryRead(out var message))
                {
                    if (message.MessageType == EMessageType.ClientRecovery)
                        _outcomingBuffer.Insert(0, message);
                    else
                        _outcomingBuffer.Add(message);
                }


                try
                {
                    foreach (var message in _outcomingBuffer)
                    {
                        Debug.Log($"->> {message.MessageType}");
                        var parced = _serialization.Serialize(message, buffer, null);
                        _driver.BeginSend(_trustedPipeline, _server, out var writer);
                        writer.WriteBytes(buffer[..parced]);
                        _driver.EndSend(writer);
                    }

                    while (_interactionModule.UntrustedPostChanel.TryRead(out var message))
                    {
                        var parced = _serialization.Serialize(message, buffer, null);
                        _driver.BeginSend(_server, out var writer);
                        writer.WriteBytes(buffer[..parced]);
                        _driver.EndSend(writer);
                    }
                }
                catch (Exception e)
                {
                    Debug.LogError($"Bad send: {e}");
                }
            }
            else
            {
                if (State == BridgeState.Online)
                {
                    State = BridgeState.Disconnected;
                }
            }
        }

        private async Task Reconnect()
        {
            if (State == BridgeState.Reconnecting)
                return;

            State = BridgeState.Reconnecting;
            _reconnectionSend = false;
        }

        public event Action OnConnected;
    }

    public enum BridgeState
    {
        Offline,
        Connecting,
        Online,
        Disconnected,
        Reconnecting
    }
}