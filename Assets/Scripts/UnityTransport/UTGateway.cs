using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Options;
using mROA.Abstract;
using mROA.Implementation;
using mROA.Implementation.Backend;
using Unity.Collections;
using Unity.Networking.Transport;
using UnityEngine;

// ReSharper disable MethodSupportsCancellation

namespace Example.Shared
{
    public class UTGateway : IGatewayModule
    {
        private NetworkPipeline _trustedPipeline;

        private readonly NetworkEndpoint _endpoint;

        public NetworkDriver _driver;

        // private NativeList<NetworkConnection> m_Connections;
        private IIdentityGenerator _identityGenerator;
        private Memory<byte> _messagesBuffer;
        private IContextualSerializationToolKit _serialization;
        private IConnectionHub _hub;
        private HubRequestExtractor _hre;
        private Dictionary<int, CancellationTokenSource> _extractorsCTS = new();
        private Dictionary<IChannelInteractionModule, NetworkConnection> _connections = new();
        private readonly ICallIndexProvider _callIndexProvider;

        public UTGateway(IOptions<UTGatwayOptions> endpoint, IConnectionHub hub,
            IContextualSerializationToolKit serialization, IIdentityGenerator identityGenerator,
            HubRequestExtractor hre, ICallIndexProvider callIndexProvider)
        {
            _endpoint = endpoint.Value.Endpoint;
            _hub = hub;
            _serialization = serialization;
            _identityGenerator = identityGenerator;
            _hre = hre;
            _callIndexProvider = callIndexProvider;
            _messagesBuffer = new Memory<byte>(new byte[ushort.MaxValue]);
        }

        public void Dispose()
        {
            _driver.Dispose();
        }

        public void Run()
        {
            _driver = NetworkDriver.Create();
            var bindResult = _driver.Bind(_endpoint);
            if (bindResult != 0)
                Debug.Log("Failed to bind to port 9000");
            else
                _driver.Listen();
            _trustedPipeline = _driver.CreatePipeline(typeof(FragmentationPipelineStage),
                typeof(ReliableSequencedPipelineStage));
        }

        public void Update()
        {
            try
            {
                _driver.ScheduleUpdate().Complete();
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
                throw;
            }

            var buffer = _messagesBuffer.Span;

            NetworkConnection c;
            while ((c = _driver.Accept()) != default)
            {
                Debug.Log("Accepted a connection");
                var interaction = new ChannelInteractionModule(_serialization, _identityGenerator);

                var cts = new CancellationTokenSource();

                _connections.Add(interaction, c);

                interaction.IsConnected = () =>
                    _connections.ContainsKey(interaction);

                _ = Task.Run(() => InitConnection(interaction, c, cts));
            }

            foreach (var interaction in _connections.Keys.ToList())
            {
                var connection = _connections[interaction];

                InsertIncomingData(connection, buffer, interaction);

                if (!_connections.ContainsKey(interaction))
                    continue;

                SendOutcoming(interaction, connection);
            }
        }

        private void SendOutcoming(IChannelInteractionModule interaction, NetworkConnection connection)
        {
            while (interaction.TrustedPostChanel.TryRead(out var trustedSend))
            {
                var data = _serialization.Serialize(trustedSend, null);
                _driver.BeginSend(_trustedPipeline, connection, out var writer);
                writer.WriteBytes(data);
                _driver.EndSend(writer);
                Debug.Log($"->> {trustedSend.MessageType}");
            }

            while (interaction.UntrustedPostChanel.TryRead(out var untrustedSend))
            {
                var data = _serialization.Serialize(untrustedSend, null);
                _driver.BeginSend(connection, out var writer);
                writer.WriteBytes(data);
                _driver.EndSend(writer);
            }
        }

        private void InsertIncomingData(NetworkConnection connection, Span<byte> buffer,
            IChannelInteractionModule interaction)
        {
            NetworkEvent.Type command;
            while (true)
            {
                command = _driver.PopEventForConnection(connection, out var reader);
                if (command == NetworkEvent.Type.Empty)
                {
                    break;
                }

                if (command == NetworkEvent.Type.Data)
                {
                    var slice = buffer[..reader.Length];
                    reader.ReadBytes(slice);
                    var incomingMessage =
                        _serialization.Deserialize<NetworkMessage>(_messagesBuffer[..reader.Length], null);
                    Debug.Log($"<<- {incomingMessage.MessageType}");
                    interaction.ReceiveChanel.Writer.WriteAsync(incomingMessage);
                }
                else if (command == NetworkEvent.Type.Disconnect)
                {
                    _connections.Remove(interaction);
                }
            }
        }

        private async Task InitConnection(ChannelInteractionModule interaction, NetworkConnection connection,
            CancellationTokenSource tokenSource)
        {
            try
            {
                var context = new EndPointContext
                {
                    CallIndexProvider = _callIndexProvider
                };
                var connectionRequest = await interaction.ReceiveChanel.Reader.ReadAsync();

                switch (connectionRequest.MessageType)
                {
                    case EMessageType.ClientConnect:
                        context.HostId = 0;
                        context.OwnerId = -interaction.ConnectionId;
                        interaction.Context = context;
                        await interaction.PostMessageAsync(new NetworkMessage(_serialization!,
                            new IdAssignment { Id = interaction.ConnectionId }, null));
                        _extractorsCTS[interaction.ConnectionId] = tokenSource;
                        _hub!.RegisterInteraction(interaction);
                        _hre.HubOnOnConnected(new RepresentationModule(interaction, _serialization));
                        Debug.Log("Client registered");
                        break;
                    case EMessageType.ClientRecovery:
                    {
                        var recoveryRequest = _serialization!.Deserialize<ClientRecovery>(connectionRequest.Data, null);
                        var recoveryInteraction = _hub.GetInteraction(recoveryRequest.Id);

                        _extractorsCTS[-recoveryRequest.Id].Cancel();

                        _connections.Remove(interaction);
                        _connections[recoveryInteraction] = connection;

                        recoveryInteraction.IsConnected = () =>
                            _driver.GetConnectionState(connection) == NetworkConnection.State.Connected;

                        recoveryInteraction.Restart(false);
                        break;
                    }
                    default:
                        Debug.Log(connectionRequest.MessageType);
                        connection.Disconnect(_driver);
                        break;
                }
            }
            catch (Exception e)
            {
                Debug.LogError(e.ToString());
            }
        }
    }

    public class UTGatwayOptions
    {
        public NetworkEndpoint Endpoint { get; set; }
    }
}