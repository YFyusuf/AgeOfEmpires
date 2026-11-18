using System.Collections.Generic;
using System.Linq;
using Fusion;
using UnityEngine;

// Session-local detector; the terminal result itself is replicated on each existing player economy.
public sealed class MatchResultService : MonoBehaviour
{
    private readonly Dictionary<PlayerRef,int> observed=new();
    private float nextCheck;
    public static bool IsCoreDefeated(int observedTypes,int aliveTypes)=>observedTypes==7 && aliveTypes==0;
    public static bool IsFinished(NetworkRunner runner)=>runner!=null && runner.ActivePlayers.Any(player=>NetworkPlayerEconomy.Find(runner,player)?.MatchOutcome>0);
    private void Update()
    {
        NetworkRunner runner=GetComponent<NetworkRunner>();
        if(runner==null || !runner.IsRunning || !runner.IsServer || Time.unscaledTime<nextCheck || IsFinished(runner))return;
        nextCheck=Time.unscaledTime+.25f;
        PlayerRef[] players=runner.ActivePlayers.ToArray();if(players.Length!=2)return;
        Dictionary<PlayerRef,int> alive=players.ToDictionary(player=>player,_=>0);
        foreach(FogEntity entity in FogEntity.Instances)
        {
            if(!entity.IsValid || entity.NetworkObject.Runner!=runner || !alive.ContainsKey(entity.Owner))continue;
            int bit=entity.GetComponent<NetworkStrongholdUpgrade>()!=null?1:
                entity.GetComponent<NetworkBuildingProduction>()?.FindOption("Worker")!=null?2:
                entity.GetComponent<NetworkBuildingProduction>()?.FindOption("Soldier")!=null?4:0;
            if(bit==0)continue;
            observed.TryGetValue(entity.Owner,out int seen);observed[entity.Owner]=seen|bit;
            if((entity.GetComponent<UnitHealth>()?.CurrentHealth??0)>0)alive[entity.Owner]|=bit;
        }
        if(players.Any(player=>!observed.TryGetValue(player,out int flags) || flags!=7))return;
        PlayerRef[] defeated=players.Where(player=>IsCoreDefeated(observed[player],alive[player])).ToArray();if(defeated.Length==0)return;
        foreach(PlayerRef player in players)
            NetworkPlayerEconomy.Find(runner,player)?.SetMatchOutcome(defeated.Length==2?3:defeated.Contains(player)?2:1);
    }
    private void OnGUI()
    {
        NetworkPlayerEconomy local=NetworkPlayerEconomy.Local;int result=local!=null?local.MatchOutcome:0;if(result==0)return;
        GUI.Box(new Rect(Screen.width/2f-170,Screen.height/2f-60,340,120),result==1?"VICTORY":result==2?"DEFEAT":"DRAW");
        GUI.Label(new Rect(Screen.width/2f-150,Screen.height/2f-18,300,85),"All three core buildings of the defeated player were destroyed.\nRestart the session for a new match.");
    }
}
