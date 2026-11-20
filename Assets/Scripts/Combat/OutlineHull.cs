using UnityEngine;

/// Draws a coloured line round a model: every mesh under it is drawn once
/// more, a little fatter and inside out, in one flat colour (the
/// TaintedSurge/Outline shader, through the StageOutline material in
/// Resources). The line keeps its thickness on screen whatever the size
/// of the model.
public static class OutlineHull
{
    /// 'width' is a share of the screen's height (0.004 = a thin line).
    /// Returns the material, so the colour can be changed later.
    public static Material Add(GameObject model, Color color, float width)
    {
        Material look = model != null && width > 0f ? Resources.Load<Material>("StageOutline") : null;
        if (look == null) return null;
        var material = new Material(look);
        material.SetColor("_Color", color);
        material.SetFloat("_Width", width);

        foreach (MeshFilter filter in model.GetComponentsInChildren<MeshFilter>(true))
        {
            if (filter.sharedMesh == null || filter.GetComponent<MeshRenderer>() == null || filter.name == "Outline") continue;
            var go = new GameObject("Outline");
            go.transform.SetParent(filter.transform, false);
            go.layer = filter.gameObject.layer;
            go.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
            var r = go.AddComponent<MeshRenderer>();
            var all = new Material[filter.sharedMesh.subMeshCount];
            for (int i = 0; i < all.Length; i++) all[i] = material;
            r.sharedMaterials = all;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
        return material;
    }
}
