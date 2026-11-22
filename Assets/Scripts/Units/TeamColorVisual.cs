using System.Collections.Generic;
using Fusion;
using UnityEngine;
using UnityEngine.Rendering;

// Purely visual: tints an owned network unit/building with its team colour and gives units an
// always-visible team disc under their feet. Uses MaterialPropertyBlocks; shared materials are never changed.
// Renderers are re-scanned periodically because buildings swap visuals (construction, Stronghold levels).
[DisallowMultipleComponent]
public sealed class TeamColorVisual : MonoBehaviour
{
    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly int LegacyColor = Shader.PropertyToID("_Color");
    private const float UnitTint = 0.45f;
    private const float BuildingTint = 0.3f;
    private const float RescanInterval = 1f;

    private readonly HashSet<Renderer> tinted = new();
    private readonly List<Renderer> buffer = new();
    private MaterialPropertyBlock block;
    private NetworkObject networkObject;
    private UnitSelection unit;
    private Material selectionMaterial; // the selection ring keeps its own colour
    private Color team;
    private bool hasTeam;
    private float nextScan;

    private void Awake()
    {
        networkObject = GetComponent<NetworkObject>();
        unit = GetComponent<UnitSelection>();
        block = new MaterialPropertyBlock();
        if (unit != null && unit.ringPrefab != null)
            selectionMaterial = unit.ringPrefab.GetComponentInChildren<Renderer>(true)?.sharedMaterial;
    }

    private void Update()
    {
        if (Time.unscaledTime < nextScan) return;
        nextScan = Time.unscaledTime + RescanInterval;
        if (!hasTeam)
        {
            if (!TeamColors.TryGet(networkObject, out team)) return;
            hasTeam = true;
            CreateTeamDisc();
        }
        TintNewRenderers();
    }

    private void CreateTeamDisc()
    {
        if (unit == null || unit.ringPrefab == null) return;
        GameObject disc = Instantiate(unit.ringPrefab, transform);
        disc.name = "TeamDisc";
        foreach (Collider collider in disc.GetComponentsInChildren<Collider>(true))
            DestroyImmediate(collider); // must never block selection/command raycasts
        Vector3 scale = unit.ringPrefab.transform.localScale;
        disc.transform.localPosition = new Vector3(0f, 0.03f, 0f);
        disc.transform.localRotation = Quaternion.identity;
        // Wider and flatter than the selection ring, so the team colour shows as a rim around it.
        disc.transform.localScale = new Vector3(scale.x * 1.3f, scale.y * 0.6f, scale.z * 1.3f);
        disc.SetActive(true);
        foreach (Renderer visual in disc.GetComponentsInChildren<Renderer>(true))
        {
            visual.shadowCastingMode = ShadowCastingMode.Off;
            visual.GetPropertyBlock(block);
            block.SetColor(BaseColor, team);
            block.SetColor(LegacyColor, team);
            visual.SetPropertyBlock(block);
            tinted.Add(visual);
        }
        GetComponent<FogEntity>()?.RefreshVisuals(); // the disc must follow fog/garrison hiding
    }

    private void TintNewRenderers()
    {
        GetComponentsInChildren(true, buffer);
        Color multiplier = Color.Lerp(Color.white, team, unit != null ? UnitTint : BuildingTint);
        foreach (Renderer visual in buffer)
        {
            if (visual == null || tinted.Contains(visual) ||
                visual is ParticleSystemRenderer || visual is LineRenderer || visual is TrailRenderer)
                continue;
            Material[] materials = visual.sharedMaterials;
            bool isSelectionRing = false;
            for (int i = 0; i < materials.Length; i++)
            {
                Material material = materials[i];
                if (material == null) continue;
                if (material == selectionMaterial) { isSelectionRing = true; continue; }
                visual.GetPropertyBlock(block, i);
                if (material.HasProperty(BaseColor)) block.SetColor(BaseColor, material.GetColor(BaseColor) * multiplier);
                if (material.HasProperty(LegacyColor)) block.SetColor(LegacyColor, material.GetColor(LegacyColor) * multiplier);
                visual.SetPropertyBlock(block, i);
            }
            if (!isSelectionRing) tinted.Add(visual);
        }
    }
}
