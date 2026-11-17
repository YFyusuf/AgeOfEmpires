using System.Collections.Generic;
using Fusion;
using UnityEngine;

public sealed class FogEntity : MonoBehaviour
{
    public static readonly HashSet<FogEntity> Instances = new();
    public static int StructureRevision { get; private set; }
    public static void NotifyStructureChanged() => StructureRevision++;
    private bool IsStructure => GetComponent<UnitSelection>() == null && GetComponent<ResourceNode>() == null;
    [SerializeField, Min(0)] private float sightRadius = 16f;
    private Renderer[] visuals;
    private Canvas[] canvases;
    private bool[] canvasEnabled;
    private bool hidden;
    private UnitHealth health;
    private Building building;
    private BaseExpansionController expansion;
    public NetworkObject NetworkObject { get; private set; }
    public float SightRadius
    {
        get
        {
            if (health != null && health.CurrentHealth <= 0 || building != null && !building.isBuilt) return 0f;
            return expansion != null && expansion.InnerBoundary != null ?
                Mathf.Max(sightRadius, expansion.InnerBoundary.HalfExtents.magnitude + 12f) : sightRadius;
        }
    }
    public bool IsValid => NetworkObject != null && NetworkObject.IsValid;
    public PlayerRef Owner => IsValid ? NetworkObject.InputAuthority : PlayerRef.None;
    public bool IsLocallyVisible => !hidden;
    private void Awake()
    {
        NetworkObject = GetComponent<NetworkObject>();
        health = GetComponent<UnitHealth>(); building = GetComponent<Building>();
        expansion = GetComponent<BaseExpansionController>();
        hidden = NetworkObject != null;
        RefreshVisuals();
    }
    private void OnEnable() { Instances.Add(this); if (IsStructure) NotifyStructureChanged(); }
    private void OnDisable() { Instances.Remove(this); if (IsStructure) NotifyStructureChanged(); SetVisible(true); }
    public void RefreshVisuals()
    {
        if (canvases != null) for (int i = 0; i < canvases.Length; i++)
            if (canvases[i] != null) canvases[i].enabled = canvasEnabled[i];
        visuals = GetComponentsInChildren<Renderer>(true);
        canvases = GetComponentsInChildren<Canvas>(true);
        canvasEnabled = new bool[canvases.Length];
        for (int i = 0; i < canvases.Length; i++) canvasEnabled[i] = canvases[i].enabled;
        ApplyVisibility();
    }
    public void SetVisible(bool visible) { hidden = !visible; ApplyVisibility(); }
    private void ApplyVisibility()
    {
        if (visuals != null) foreach (Renderer visual in visuals) if (visual != null) visual.forceRenderingOff = hidden;
        if (canvases != null) for (int i = 0; i < canvases.Length; i++)
            if (canvases[i] != null) canvases[i].enabled = !hidden && canvasEnabled[i];
    }
}
