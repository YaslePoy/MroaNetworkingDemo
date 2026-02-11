using Unity.Entities;
using Unity.NetCode;

namespace MroaDots.UnityTransport
{
    [WorldSystemFilter(WorldSystemFilterFlags.ServerSimulation)]
    public partial class BackendGatewaySystem : SystemBase
    {
        protected override void OnCreate()
        {
            RequireForUpdate<NetworkStreamConnection>();
        }

        protected override void OnUpdate()
        {
            
        }
    }
}