using Unity.NetCode;

namespace DefaultNamespace
{
    public class CustomBootstrap : ClientServerBootstrap
    {
        public override bool Initialize(string defaultWorldName)
        {
            AutoConnectPort = 6789;
            CreateDefaultClientServerWorlds();
            return true;
        }
    }
}