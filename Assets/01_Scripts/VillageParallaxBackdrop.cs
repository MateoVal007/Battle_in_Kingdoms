using System;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 3-layer seamless horizontal parallax backdrop for Level 1 (Pueblo_01_Blockout & Pueblo_Online).
/// Follows the active camera horizontally while scrolling each layer's UV at its parallax speed
/// with exact 16:9 art aspect ratio and URP/Unlit compatibility in both Play Mode and Edit Mode.
/// </summary>
[ExecuteAlways]
public class VillageParallaxBackdrop : MonoBehaviour
{
    [Serializable]
    public class LayerConfig
    {
        public string name = "Capa";
        public Material material;
        public float depthZ = 55f;
        [Range(0f, 1f)] public float parallaxX = 0.05f;
        [Range(0f, 1f)] public float followY = 0.15f;
        public float baseY = 6.5f;
        public float height = 56f;
        public float horizontalTiles = 2.6f;
        public float aspect = 16f / 9f;
        public Color tint = Color.white;
        [HideInInspector] public MeshRenderer renderer;
        [NonSerialized] public Material runtimeMaterial;
    }

    public Camera targetCamera;
    public float referenceCameraY = 5.8f;
    public LayerConfig[] layers = new LayerConfig[0];

    static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
    static readonly int MainTexId = Shader.PropertyToID("_MainTex");
    static readonly int BaseMapStId = Shader.PropertyToID("_BaseMap_ST");
    static readonly int MainTexStId = Shader.PropertyToID("_MainTex_ST");
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    static readonly int ColorId = Shader.PropertyToID("_Color");

    MaterialPropertyBlock mpb;

    void OnEnable()
    {
        EnsureQuads();
        UpdateBackdrop();
    }

    void OnDestroy()
    {
        if (layers == null) return;
        for (int i = 0; i < layers.Length; i++)
        {
            if (layers[i] != null && layers[i].runtimeMaterial)
            {
                if (Application.isPlaying) Destroy(layers[i].runtimeMaterial);
                else DestroyImmediate(layers[i].runtimeMaterial);
                layers[i].runtimeMaterial = null;
            }
        }
    }

    void LateUpdate()
    {
        UpdateBackdrop();
    }

    public void RebuildLayers()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            var child = transform.GetChild(i).gameObject;
            if (Application.isPlaying) Destroy(child);
            else DestroyImmediate(child);
        }
        if (layers != null)
        {
            for (int i = 0; i < layers.Length; i++)
            {
                if (layers[i] == null) continue;
                layers[i].renderer = null;
                layers[i].runtimeMaterial = null;
            }
        }
        EnsureQuads();
        UpdateBackdrop();
    }

    void EnsureQuads()
    {
        if (layers == null) return;
        for (int i = 0; i < layers.Length; i++)
        {
            var layer = layers[i];
            if (layer == null) continue;

            if (!layer.renderer)
            {
                var existing = transform.Find(layer.name);
                if (existing) layer.renderer = existing.GetComponent<MeshRenderer>();
            }

            if (!layer.renderer)
            {
                var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                quad.name = layer.name;
                quad.transform.SetParent(transform, false);
                var col = quad.GetComponent<Collider>();
                if (col)
                {
                    if (Application.isPlaying) Destroy(col);
                    else DestroyImmediate(col);
                }
                layer.renderer = quad.GetComponent<MeshRenderer>();
            }

            var r = layer.renderer;
            if (layer.material)
            {
                if (Application.isPlaying)
                {
                    if (!layer.runtimeMaterial)
                        layer.runtimeMaterial = new Material(layer.material);
                    r.sharedMaterial = layer.runtimeMaterial;
                }
                else
                {
                    r.sharedMaterial = layer.material;
                }
            }
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }
    }

    Camera ResolveCamera()
    {
        if (targetCamera && targetCamera.isActiveAndEnabled) return targetCamera;
        var main = Camera.main;
        if (main)
        {
            targetCamera = main;
            return main;
        }
        var game = FindAnyObjectByType<VillageGame>();
        if (game && game.view)
        {
            targetCamera = game.view;
            return game.view;
        }
        return null;
    }

    void UpdateBackdrop()
    {
        if (layers == null || layers.Length == 0) return;
        var cam = ResolveCamera();
        float camX = cam ? cam.transform.position.x : 8f;
        float camY = cam ? cam.transform.position.y : referenceCameraY;
        float deltaY = camY - referenceCameraY;

        if (mpb == null) mpb = new MaterialPropertyBlock();

        for (int i = 0; i < layers.Length; i++)
        {
            var layer = layers[i];
            if (layer == null || !layer.renderer) continue;

            float aspect = layer.aspect > 0.01f ? layer.aspect : (16f / 9f);
            float tileWorldWidth = Mathf.Max(1f, layer.height * aspect);
            float tiles = Mathf.Max(1f, layer.horizontalTiles);
            float quadWidth = tileWorldWidth * tiles;

            var tr = layer.renderer.transform;
            tr.position = new Vector3(camX, layer.baseY + deltaY * layer.followY, layer.depthZ);
            tr.rotation = Quaternion.identity;
            tr.localScale = new Vector3(quadWidth, layer.height, 1f);

            // Repeat cleanly in U (WrapModeU = Repeat), clamp in V (WrapModeV = Clamp).
            float offsetX = (camX * layer.parallaxX) / tileWorldWidth;
            offsetX -= Mathf.Floor(offsetX);

            if (Application.isPlaying && layer.runtimeMaterial)
            {
                var scaleVec = new Vector2(tiles, 1f);
                var offsetVec = new Vector2(offsetX, 0f);
                if (layer.runtimeMaterial.HasProperty(BaseMapId))
                {
                    layer.runtimeMaterial.SetTextureScale(BaseMapId, scaleVec);
                    layer.runtimeMaterial.SetTextureOffset(BaseMapId, offsetVec);
                }
                if (layer.runtimeMaterial.HasProperty(MainTexId))
                {
                    layer.runtimeMaterial.SetTextureScale(MainTexId, scaleVec);
                    layer.runtimeMaterial.SetTextureOffset(MainTexId, offsetVec);
                }
                if (layer.runtimeMaterial.HasProperty(BaseColorId))
                    layer.runtimeMaterial.SetColor(BaseColorId, layer.tint);
                if (layer.runtimeMaterial.HasProperty(ColorId))
                    layer.runtimeMaterial.SetColor(ColorId, layer.tint);
            }
            else
            {
                var st = new Vector4(tiles, 1f, offsetX, 0f);
                layer.renderer.GetPropertyBlock(mpb);
                mpb.SetVector(BaseMapStId, st);
                mpb.SetVector(MainTexStId, st);
                mpb.SetColor(BaseColorId, layer.tint);
                mpb.SetColor(ColorId, layer.tint);
                layer.renderer.SetPropertyBlock(mpb);
            }
        }
    }
}
