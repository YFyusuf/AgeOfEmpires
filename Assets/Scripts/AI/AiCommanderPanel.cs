using System;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

public sealed class AiCommanderPanel : MonoBehaviour
{
    private RTSPlayerHUD hud;
    private AiCommanderService service;
    private GameObject panel;
    private InputField question;
    private Text output,status;
    private RectTransform content;
    private Button ask,approve,reject,why,cancel;
    private AiGatewayReply latest;
    private bool busy,details;
    private float deadline;
    public void ClosePanel(){if(panel!=null)panel.SetActive(false);}
    public void Initialize(RTSPlayerHUD owner,RectTransform root,AiCommanderService backend)
    {
        hud=owner;service=backend;
        // Modal commander: closing conflicting transient panels preserves the permanent right sidebar.
        panel=hud.Panel(root,"AI Commander",new Vector2(0.5f,0.5f),new Vector2(0,0),new Vector2(700,740),new Vector2(0.5f,0.5f));
        hud.Label(panel.transform,"AI STRATEGIC COMMANDER",new Vector2(20,-15),new Vector2(660,30),22,Color.white);
        status=hud.Label(panel.transform,"Host gateway · Ollama qwen2.5:7b · Approval required",new Vector2(20,-50),new Vector2(660,34),14,new Color(.65f,.8f,.95f));
        GameObject box=hud.Panel(panel.transform,"AI question",new Vector2(0,1),new Vector2(20,-91),new Vector2(660,90),new Vector2(0,1));
        question=box.AddComponent<InputField>();
        Text text=hud.Label(box.transform,"",new Vector2(10,-6),new Vector2(640,78),17,Color.white);
        question.textComponent=text;question.targetGraphic=box.GetComponent<Image>();question.lineType=InputField.LineType.MultiLineNewline;question.characterLimit=1200;
        question.text="Kaynaklarımı, ordumu ve görünür düşmanları incele. Savunma için asker üretmek mi Stronghold yükseltmek mi daha uygun? Oyun kurallarına dayanarak bir plan öner.";
        ask=Button("Ask AI / Analyze",20,-196,220,()=>Ask());
        cancel=Button("Cancel",250,-196,130,()=>{service.Send("Cancel");busy=false;status.text="Cancelling…";});
        Button("Close",550,-196,130,()=>panel.SetActive(false));
        GameObject viewport=hud.Panel(panel.transform,"AI response viewport",new Vector2(0,1),new Vector2(20,-244),new Vector2(660,408),new Vector2(0,1));
        viewport.AddComponent<RectMask2D>();
        ScrollRect scroll=viewport.AddComponent<ScrollRect>();scroll.horizontal=false;scroll.movementType=ScrollRect.MovementType.Clamped;
        GameObject body=new GameObject("AI response",typeof(RectTransform));body.transform.SetParent(viewport.transform,false);content=body.GetComponent<RectTransform>();
        content.anchorMin=new Vector2(0,1);content.anchorMax=new Vector2(1,1);content.pivot=new Vector2(.5f,1);content.sizeDelta=new Vector2(-20,408);
        output=body.AddComponent<Text>();output.font=UnityEngine.Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");output.fontSize=17;output.color=Color.white;output.supportRichText=false;output.raycastTarget=false;
        scroll.viewport=viewport.GetComponent<RectTransform>();scroll.content=content;
        approve=Button("APPROVE PLAN",20,-678,210,()=>Decide("Approve"));
        reject=Button("REJECT",245,-678,160,()=>Decide("Reject"));
        why=Button("ASK WHY / JSON",420,-678,260,()=>{details=!details;Render();});
        Button toggle=Button("AI COMMANDER",20,-245,180,()=>
        {
            panel.SetActive(!panel.activeSelf);
            if(panel.activeSelf)
            {
                GetComponent<RTSDemoPanel>()?.ClosePanel();
                UnitSelection.ClearSelection();
                BuildingSelection.SelectedBuilding?.Deselect();
            }
        },root);
        toggle.GetComponent<RectTransform>().anchorMin=toggle.GetComponent<RectTransform>().anchorMax=new Vector2(0,1);
        service.Response+=OnResponse;BuildingSelection.OnSelectionChanged+=OnBuildingSelected;
        panel.SetActive(false);SetOutput("Ask a strategy question. No game action occurs before you approve a plan.");
    }
    private Button Button(string label,float x,float y,float width,UnityEngine.Events.UnityAction action,Transform parent=null)
    {
        GameObject obj=hud.Panel(parent!=null?parent:panel.transform,label,new Vector2(0,1),new Vector2(x,y),new Vector2(width,34),new Vector2(0,1));
        Button button=obj.AddComponent<Button>();button.targetGraphic=obj.GetComponent<Image>();button.onClick.AddListener(action);
        Text text=hud.Label(obj.transform,label,Vector2.zero,new Vector2(width,34),15,Color.white);text.alignment=TextAnchor.MiddleCenter;return button;
    }
    private void Ask()
    {
        if(busy || string.IsNullOrWhiteSpace(question.text))return;
        latest=null;details=false;
        if(!service.Send("Ask",question.text)){status.text="Join a running match first.";return;}
        busy=true;deadline=Time.realtimeSinceStartup+255;status.text="Analyzing… dynamic MCP tools / RAG / Ollama";
        SetOutput("Waiting for AI. You can continue playing or cancel.");
    }
    private void Decide(string decision)
    {
        if(latest?.plan==null || busy)return;
        string id=latest.plan.plan_id;
        if(service.Send(decision,planId:id)){busy=true;deadline=Time.realtimeSinceStartup+15;latest=null;status.text=decision+" submitted; waiting for Host validation.";}
    }
    private void OnResponse(string json)
    {
        busy=false;
        try
        {
            AiGatewayReply reply=JsonUtility.FromJson<AiGatewayReply>(json);
            if(!string.IsNullOrEmpty(reply.error)){latest=null;status.text=reply.error;return;}
            latest=reply;status.text=$"Ready · {reply.duration_ms/1000f:0.0}s · tools: {string.Join(", ",reply.tool_calls??Array.Empty<string>())}";Render();
        }
        catch(Exception){latest=null;status.text="Invalid AI response; no action executed.";}
    }
    private void Render()
    {
        AiActionPlan plan=latest?.plan;if(plan==null)return;
        StringBuilder text=new();text.AppendLine(plan.summary);text.AppendLine($"\nConfidence: {plan.confidence:P0}\nEstimated cost (proposal): {plan.estimated_cost}");
        foreach(AiAction action in plan.actions)text.AppendLine($"\n• {action.action_type} {action.unit_type} x{action.count} / target {action.target_id}\n{action.reason}");
        text.AppendLine("\nActual game-data cost: "+latest.actual_cost);text.AppendLine("Host preflight: "+latest.validation_status);
        text.AppendLine("\nReason: "+plan.reason);text.AppendLine("\nEvidence: "+plan.evidence);text.AppendLine("\nSources: "+string.Join(", ",plan.source_ids));
        text.AppendLine("\nMCP tools: "+string.Join(", ",latest.tool_calls??Array.Empty<string>()));
        text.AppendLine("\nHost rechecks actual costs, population, ownership and visibility. Plans expire after 120 seconds. Partial execution stops at the first failure.");
        if(details)text.AppendLine("\nSchema-valid JSON\n"+JsonUtility.ToJson(plan,true));
        SetOutput(text.ToString());
    }
    private void SetOutput(string text){output.text=text;content.sizeDelta=new Vector2(-20,Mathf.Max(408,output.preferredHeight+24));content.anchoredPosition=Vector2.zero;}
    private void Update()
    {
        if(ask==null)return;
        if(busy && Time.realtimeSinceStartup>deadline){busy=false;latest=null;status.text="Request timed out; no automatic action performed.";}
        ask.interactable=!busy;cancel.interactable=busy;approve.interactable=reject.interactable=!busy && latest?.plan!=null;why.interactable=latest?.plan!=null;
    }
    private void OnBuildingSelected(BuildingSelection selected){if(selected!=null)ClosePanel();}
    private void OnDestroy(){if(service!=null)service.Response-=OnResponse;BuildingSelection.OnSelectionChanged-=OnBuildingSelected;}
}
