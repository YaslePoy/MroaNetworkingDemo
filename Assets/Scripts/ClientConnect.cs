using System;
using System.Collections.Generic;
using System.Net;
using System.Threading.Tasks;
using Api;
using Example.Frontend;
using Example.Shared;
using JetBrains.Annotations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using mROA.Abstract;
using mROA.Cbor;
using mROA.Codegen;
using mROA.Implementation;
using mROA.Implementation.Backend;
using mROA.Implementation.Frontend;
using TMPro;
using Unity.Networking.Transport;
using UnityEngine;
using UnityEngine.UI;
using Random = UnityEngine.Random;

public class ClientConnect : MonoBehaviour
{
    // Start is called once before the first execution of Update after the MonoBehaviour is created

    public IChat GameChat { get; private set; }
    public static int Id = 0;
    public TMP_InputField InputField;
    public TMP_Text ChatView;
    private Queue<string> _buffer = new(8);
    [CanBeNull] private UTFrontendBridge _frontendBridge;
    private float _startTime;

    void Start()
    {
        var additionalTime = Random.Range(0, 200);
        _startTime = Time.time + 1 + additionalTime / 100.0f;
    }

    public void Send()
    {
        if (string.IsNullOrWhiteSpace(InputField.text))
            return;

        var text = InputField.text;
        InputField.text = "";
        GameChat.SendMessage(Id.ToString(), text);
    }

    // Update is called once per frame
    void Update()
    {
        if (Time.time >= _startTime && _startTime > 0)
        {
            _startTime = -1;
            Connect();
        }

        _frontendBridge?.Update();
        while (_buffer.TryDequeue(out var message))
        {
            ChatView.text += "\n" + message;
        }
    }

    private void Connect()
    {
        Debug.Log("Starting client");
        try
        {
            new RemoteTypeBinder();

            var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
                { DisableDefaults = true });

            builder.Services.AddSingleton<IContextualSerializationToolKit, CborSerializationToolkit>();
            builder.Services.AddSingleton<IEndPointContext, EndPointContext>();
            builder.Services.AddSingleton<IRealStoreInstanceRepository, InstanceRepository>(provider =>
            {
                var repo = new InstanceRepository(provider.GetService<IRepresentationModuleProducer>());
                repo.FillSingletons(typeof(IChat).Assembly);
                return repo;
            });


            builder.Services.AddSingleton<IInstanceRepository, RemoteInstanceRepository>();
            builder.Services.AddSingleton<IChannelInteractionModule, ChannelInteractionModule>();
            // builder.Services.AddSingleton<IUntrustedInteractionModule, UdpUntrustedInteraction>();
            builder.Services.AddSingleton<IRepresentationModule, RepresentationModule>();
            builder.Services.AddSingleton<IFrontendBridge, UTFrontendBridge>();

            builder.Services.AddOptions();
            builder.Services.Configure<UTGatwayOptions>(o => o.Endpoint = NetworkEndpoint.LoopbackIpv4.WithPort(4656));
            builder.Services.Configure<DistributionOptions>(o => o.DistributionType = EDistributionType.Channeled);

            builder.Services.AddSingleton<IRepresentationModuleProducer, StaticRepresentationModuleProducer>();
            builder.Services.AddSingleton<IRequestExtractor, RequestExtractor>();
            builder.Services.AddSingleton<IExecuteModule, BasicExecutionModule>();

            builder.Services.AddSingleton<IMethodRepository, CollectableMethodRepository>(p =>
            {
                var methodRepo = new CollectableMethodRepository();
                methodRepo.AppendInvokers(new GeneratedInvokersCollection());
                return methodRepo;
            });
            builder.Services.AddSingleton<ICallIndexProvider, GeneratedCallIndexProvider>();
            builder.Services.AddSingleton<ICancellationRepository, CancellationRepository>();

            var app = builder.Build();

            _frontendBridge = app.Services.GetService<IFrontendBridge>()! as UTFrontendBridge;
            Debug.Log("Connecting...");
            _frontendBridge.Connect();
            _frontendBridge.OnConnected += () =>
            {
                Debug.Log("Client connected");

                _ = app.Services.GetService<IRequestExtractor>()!.StartExtraction();
                // _ = app.Services.GetService<IUntrustedInteractionModule>().Start(serverEndPoint);
                var epContext = app.Services.GetService<IEndPointContext>();
                Id = epContext.OwnerId;
                var context = app.Services.GetService<IInstanceRepository>();
                Task.Run(async () =>
                {
                    GameChat = await context.GetSingletonObject<IChatHub>(epContext)
                        .GetChat();
                    Debug.Log("Sending chat...");
                    _ = GameChat.SendMessage(Id.ToString(), "I,m into chat");
                    Debug.Log("Chat initialized");
                    GameChat.OnMessageReceived += s => _buffer.Enqueue(s);
                });
            };
        }
        catch (Exception e)
        {
            Debug.Log(e.ToString());
            throw;
        }
    }

    private void OnDestroy()
    {
        _frontendBridge?.Dispose();
    }
}