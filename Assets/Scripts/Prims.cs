using UnityEngine;

/// <summary>Helpers for building greybox geometry from primitives in code.</summary>
public static class Prims
{
    static Material litBase;
    static Shader unlitShader;

    public static Material Lit(Color c)
    {
        if (litBase == null)
        {
            // Grab the render pipeline's default material so this works in Built-in, URP or HDRP.
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            litBase = tmp.GetComponent<Renderer>().sharedMaterial;
            Object.DestroyImmediate(tmp);
        }
        return new Material(litBase) { color = c, mainTexture = RE4Surfaces.Grime() };   // smudged, not bare plastic
    }

    public static Material Unlit(Color c)
    {
        if (unlitShader == null) unlitShader = Shader.Find("Sprites/Default");
        return new Material(unlitShader) { color = c };
    }

    public static GameObject Make(PrimitiveType type, Transform parent, Vector3 localPos, Vector3 localScale,
                                  Material mat, bool keepCollider = true, Quaternion? localRot = null)
    {
        var go = GameObject.CreatePrimitive(type);
        if (!keepCollider) Object.DestroyImmediate(go.GetComponent<Collider>());
        if (parent) go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = localRot ?? Quaternion.identity;
        go.transform.localScale = localScale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }
}
