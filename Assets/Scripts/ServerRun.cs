using System;
using System.Net;
using Api;
using Example.Shared;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using mROA.Abstract;
using mROA.Cbor;
using mROA.Codegen;
using mROA.Implementation;
using mROA.Implementation.Backend;
using Unity.Networking.Transport;
using UnityEngine;

public class ServerRun : MonoBehaviour
{
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    private UTGateway _gateway;
    void Start()
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Services.AddSingleton<IContextualSerializationToolKit, CborSerializationToolkit>();
        builder.Services.AddSingleton<IIdentityGenerator, BackendIdentityGenerator>();
        builder.Services.AddSingleton<IGatewayModule, UTGateway>();
        // builder.Services.AddSingleton<IUntrustedGateway, UdpGateway>();
        builder.Services.AddSingleton<IConnectionHub, ConnectionHub>();
        
        builder.Services.AddOptions();
        builder.Services.Configure<UTGatwayOptions>(o => o.Endpoint = NetworkEndpoint.AnyIpv4.WithPort(4656));
        
        builder.Services.AddSingleton<IDistributionModule, ChannelDistributionModule>();
        
        builder.Services.AddSingleton<HubRequestExtractor>();
        builder.Services.AddSingleton<IExecuteModule, BasicExecutionModule>();
        builder.Services.AddSingleton<IRepresentationModuleProducer, CreativeRepresentationModuleProducer>();
        builder.Services.AddSingleton<IInstanceRepository, RemoteInstanceRepository>();
        builder.Services.AddSingleton<IRealStoreInstanceRepository>(provider => new MultiClientInstanceRepository(i =>
        {
            var producer = provider.GetService<IRepresentationModuleProducer>();
            var repo = new InstanceRepository(producer);
            repo.FillSingletons(typeof(IChat).Assembly);

            return repo;
        }));

        builder.Services.AddSingleton<IMethodRepository>(p =>
        {
            var methodRepo = new CollectableMethodRepository();
            methodRepo.AppendInvokers(new GeneratedInvokersCollection());
            return methodRepo;
        });
        builder.Services.AddSingleton<ICallIndexProvider, GeneratedCallIndexProvider>();

        builder.Services.AddSingleton<ICancellationRepository, CancellationRepository>();

        var host = builder.Build();
//
        new RemoteTypeBinder();
//
        // _ = host.Services.GetService<IUntrustedGateway>()!.Start();
        var gateway = host.Services.GetService<IGatewayModule>();
        _gateway = (UTGateway)gateway;
        gateway.Run();
        Debug.Log("Server start finished");
        
    }

    // Update is called once per frame
    void Update()
    {
        _gateway?.Update();
    }

    private void OnDestroy()
    {
        _gateway?.Dispose();
    }
}
