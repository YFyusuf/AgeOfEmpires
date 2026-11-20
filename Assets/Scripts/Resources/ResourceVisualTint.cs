using UnityEngine;

// Tints all child renderers so Gold/Food nodes that reuse rock/tree meshes are readable.
// Purely visual: uses a MaterialPropertyBlock, never touches shared materials or gameplay.
public sealed class ResourceVisualTint : MonoBehaviour
{
    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly int LegacyColor = Shader.PropertyToID("_Color");

    [SerializeField] private Color tint = Color.white;

    private void Awake()
    {
        MaterialPropertyBlock block = new MaterialPropertyBlock();
        foreach (Renderer visual in GetComponentsInChildren<Renderer>(true))
        {
            visual.GetPropertyBlock(block);
            block.SetColor(BaseColor, tint);
            block.SetColor(LegacyColor, tint);
            visual.SetPropertyBlock(block);
        }
    }
}
