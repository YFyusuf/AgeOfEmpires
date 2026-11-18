using Fusion;

// Static Fusion RPCs need no new network prefab/Inspector behaviour attachment.
public sealed class AiNetworkBridge : SimulationBehaviour
{
    [Rpc(RpcSources.All,RpcTargets.All,HostMode=RpcHostMode.SourceIsHostPlayer)]
    public static void RPC_Request(NetworkRunner runner,[RpcTarget]PlayerRef server,int request,int part,int total,string chunk,RpcInfo info=default)
    {
        AiCommanderService service=runner.GetComponent<AiCommanderService>();
        if(runner.IsServer && service!=null && service.Runner==runner)service.ReceiveRequest(info.Source,request,part,total,chunk);
    }
    [Rpc(RpcSources.All,RpcTargets.All,HostMode=RpcHostMode.SourceIsServer)]
    public static void RPC_Reply(NetworkRunner runner,[RpcTarget]PlayerRef player,int request,int part,int total,string chunk,RpcInfo info=default)
    {
        // Host Mode's default SourceIsServer encodes Host as None. Clients cannot select RpcInfo.Source.
        // RpcTarget routing is enforced by Fusion; that routing argument is not an identity claim.
        if(info.Source==PlayerRef.None || runner.GameMode==GameMode.Single && info.Source==runner.LocalPlayer)
        {
            AiCommanderService service=runner.GetComponent<AiCommanderService>();
            if(service!=null && service.Runner==runner)service.ReceiveReply(request,part,total,chunk);
        }
    }
}
