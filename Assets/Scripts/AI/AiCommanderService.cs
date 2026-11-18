using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using Fusion;
using UnityEngine;

[Serializable] public sealed class AiRequest {public string kind,question,plan_id;}
[Serializable] internal sealed class AiHttpRequest {public string request_id,question,match_id;public int player_ref;public long created_unix;public AiSafeSnapshot snapshot;}

public sealed class AiCommanderService : MonoBehaviour
{
    private sealed class Assembly
    {
        public int request,total,next;
        public float expires;
        public StringBuilder text=new();
    }
    private sealed class Pending {public AiActionPlan plan;public float expires;}
    private readonly Dictionary<PlayerRef,Assembly> requests=new();
    private readonly Dictionary<PlayerRef,int> lastRequest=new();
    private readonly Dictionary<PlayerRef,float> nextAsk=new();
    private readonly Dictionary<PlayerRef,Pending> pending=new();
    private readonly Dictionary<PlayerRef,CancellationTokenSource> running=new();
    private Assembly reply;
    private int sequence;
    private NetworkRunner boundRunner;
    private string matchSession;
    public int CurrentRequest {get;private set;}
    public event Action<string> Response;
    public NetworkRunner Runner=>GetComponent<NetworkRunner>();
    private static string Encode(string payload)=>Convert.ToBase64String(Encoding.UTF8.GetBytes(payload));
    public bool Send(string kind,string question="",string planId="")
    {
        NetworkRunner runner=Runner;
        if(runner==null || !runner.IsRunning || runner.LocalPlayer==PlayerRef.None)return false;
        BindSession(runner);
        if(question.Length>1200)return false;
        CurrentRequest=++sequence;
        string payload=Encode(JsonUtility.ToJson(new AiRequest{kind=kind,question=question,plan_id=planId}));
        int total=(payload.Length+99)/100;
        for(int i=0;i<total;i++)
        {
            string chunk=payload.Substring(i*100,Math.Min(100,payload.Length-i*100));
            if(runner.IsServer)ReceiveRequest(runner.LocalPlayer,CurrentRequest,i,total,chunk);
            else AiNetworkBridge.RPC_Request(runner,PlayerRef.None,CurrentRequest,i,total,chunk);
        }
        return true;
    }
    private static bool Append(ref Assembly assembly,int request,int part,int total,string chunk,out string complete)
    {
        complete=null;
        if(request<1 || total<1 || total>512 || part<0 || part>=total || chunk==null || chunk.Length>100)return false;
        if(part==0)assembly=new Assembly{request=request,total=total,expires=Time.realtimeSinceStartup+8};
        if(assembly==null || assembly.request!=request || assembly.total!=total || assembly.next!=part || Time.realtimeSinceStartup>assembly.expires)return false;
        assembly.text.Append(chunk);assembly.next++;
        if(assembly.next!=total)return true;
        try{complete=Encoding.UTF8.GetString(Convert.FromBase64String(assembly.text.ToString()));}catch(FormatException){return false;}
        return true;
    }
    public void ReceiveRequest(PlayerRef source,int request,int part,int total,string chunk)
    {
        NetworkRunner runner=Runner;
        if(runner==null || !runner.IsServer || !runner.ActivePlayers.Contains(source))return;
        BindSession(runner);
        lastRequest.TryGetValue(source,out int previous);
        if(request<=previous)return;
        requests.TryGetValue(source,out Assembly assembly);
        if(!Append(ref assembly,request,part,total,chunk,out string text))return;
        requests[source]=assembly;
        if(text==null)return;
        requests.Remove(source);lastRequest[source]=request;
        try
        {
            AiRequest message=JsonUtility.FromJson<AiRequest>(text);
            if(message==null || message.kind==null || (message.question?.Length??0)>1200 || (message.plan_id?.Length??0)>64)throw new FormatException();
            if(message.kind=="Cancel")
            { if(running.TryGetValue(source,out CancellationTokenSource active))active.Cancel();pending.Remove(source);ReplyError(source,request,"Cancelled; no new action executed.");return; }
            if(message.kind=="Approve" || message.kind=="Reject")
            {
                if(!pending.TryGetValue(source,out Pending item) || item.plan.plan_id!=message.plan_id || Time.realtimeSinceStartup>item.expires)
                {ReplyError(source,request,"Unknown, expired, foreign or already consumed plan.");return;}
                pending.Remove(source); // Consume before any effect; rejection also cannot be replayed.
                string result=message.kind=="Reject"?"Rejected by player; no gameplay changes.":GameActionValidator.Execute(runner,source,AiPlanSchema.Parse(JsonUtility.ToJson(item.plan)));
                Debug.Log($"AI decision owner={source} plan={item.plan.plan_id} decision={message.kind} result={result}");
                ReplyError(source,request,result);return;
            }
            if(message.kind!="Ask" || string.IsNullOrWhiteSpace(message.question))throw new FormatException();
            if(running.ContainsKey(source)){ReplyError(source,request,"A request is already running; cancel or wait.");return;}
            nextAsk.TryGetValue(source,out float next);
            if(Time.realtimeSinceStartup<next){ReplyError(source,request,"Please wait before asking again.");return;}
            nextAsk[source]=Time.realtimeSinceStartup+3;pending.Remove(source);
            AiSafeSnapshot snapshot=AiSafeSnapshot.Capture(runner,source);
            StartCoroutine(Analyze(source,request,message.question,snapshot));
        }
        catch(Exception exception){Debug.LogWarning("AI request rejected: "+exception.GetType().Name);ReplyError(source,request,"Invalid request or game context not ready.");}
    }
    private IEnumerator Analyze(PlayerRef owner,int request,string question,AiSafeSnapshot snapshot)
    {
        NetworkRunner requestRunner=Runner;string requestSession=matchSession;
        string path=Environment.GetEnvironmentVariable("RTS_AI_TOKEN_FILE");
        if(string.IsNullOrEmpty(path))path=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"ai/.local/gateway-token.txt");
        string token=null;
        try{if(File.Exists(path))token=File.ReadAllText(path).Trim();}catch(IOException){}
        if(string.IsNullOrEmpty(token)){ReplyError(owner,request,"Start ai/start.ps1 on the Host; local gateway credentials are missing.");yield break;}
        using CancellationTokenSource cancellation=new();running[owner]=cancellation;
        var task=AiGatewayClient.Analyze(JsonUtility.ToJson(new AiHttpRequest{question=question,snapshot=snapshot,request_id=Guid.NewGuid().ToString("N"),match_id=requestSession,player_ref=owner.PlayerId,created_unix=DateTimeOffset.UtcNow.ToUnixTimeSeconds()}),token,cancellation.Token);
        while(!task.IsCompleted)yield return null;
        if(running.TryGetValue(owner,out CancellationTokenSource active) && active==cancellation)running.Remove(owner);
        if(Runner==null || Runner!=requestRunner || matchSession!=requestSession || !Runner.IsRunning || !Runner.ActivePlayers.Contains(owner))yield break;
        AiHttpResult http=task.Result;
        if(http.error!=null){ReplyError(owner,request,http.error);yield break;}
        try
        {
            AiGatewayReply result=JsonUtility.FromJson<AiGatewayReply>(http.json);
            if(result.plan==null)throw new FormatException("No plan.");
            AiActionPlan plan=AiPlanSchema.Parse(JsonUtility.ToJson(result.plan));
            // Parse ORIGINAL plan JSON too: JsonUtility must not erase unknown/duplicate fields before validation.
            using(var document=System.Text.Json.JsonDocument.Parse(http.json))
                plan=AiPlanSchema.Parse(document.RootElement.GetProperty("plan").GetRawText());
            if(plan.snapshot_version!=snapshot.snapshot_version || string.IsNullOrEmpty(plan.plan_id))throw new FormatException("Snapshot binding failed.");
            StagePlan(owner,plan);
            result.validation_status=GameActionValidator.Validate(Runner,owner,plan)??"Currently valid; Host rechecks again on approval.";
            result.actual_cost=GameActionValidator.PreviewCost(Runner,owner,plan);
            result.plan=plan;SendReply(owner,request,JsonUtility.ToJson(result));
        }
        catch(Exception exception){Debug.LogWarning("AI plan rejected: "+exception.GetType().Name);ReplyError(owner,request,"Invalid ActionPlan response; no game action executed.");}
    }
    private void StagePlan(PlayerRef owner,AiActionPlan plan) => pending[owner]=new Pending{plan=plan,expires=Time.realtimeSinceStartup+120};
    private void ReplyError(PlayerRef owner,int request,string message)=>SendReply(owner,request,JsonUtility.ToJson(new AiGatewayReply{error=message}));
    private void SendReply(PlayerRef owner,int request,string text)
    {
        if(text.Length>24000){text=JsonUtility.ToJson(new AiGatewayReply{error="AI response exceeded size limit."});}
        string payload=Encode(text);int total=(payload.Length+99)/100;
        for(int i=0;i<total;i++)
        {
            string chunk=payload.Substring(i*100,Math.Min(100,payload.Length-i*100));
            if(owner==Runner.LocalPlayer)ReceiveReply(request,i,total,chunk);
            else AiNetworkBridge.RPC_Reply(Runner,owner,request,i,total,chunk);
        }
    }
    public void ReceiveReply(int request,int part,int total,string chunk)
    {
        if(request!=CurrentRequest || !Append(ref reply,request,part,total,chunk,out string text) || text==null)return;
        Response?.Invoke(text);reply=null;
    }
    private void Update()
    {
        NetworkRunner runner=Runner;
        BindSession(runner);
        if(runner==null || !runner.IsServer)return;
        foreach(PlayerRef player in running.Keys.ToArray())
            if(!runner.IsRunning || !runner.ActivePlayers.Contains(player))running[player].Cancel();
        foreach(PlayerRef player in pending.Keys.ToArray())
            if(!runner.IsRunning || !runner.ActivePlayers.Contains(player) || Time.realtimeSinceStartup>pending[player].expires)pending.Remove(player);
    }
    private void BindSession(NetworkRunner runner)
    {
        if(boundRunner==runner)return;
        foreach(CancellationTokenSource cancellation in running.Values)cancellation.Cancel();
        running.Clear();pending.Clear();requests.Clear();lastRequest.Clear();nextAsk.Clear();reply=null;
        boundRunner=runner;matchSession=Guid.NewGuid().ToString("N");
    }
    private void OnDisable(){foreach(CancellationTokenSource request in running.Values)request.Cancel();StopAllCoroutines();running.Clear();pending.Clear();requests.Clear();}
}
