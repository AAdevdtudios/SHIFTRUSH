using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace ShiftRush.Cinematics
{
    /// <summary>A subject-only silhouette cuts holes in the cinematic matte without changing the scene lighting.</summary>
    public sealed class StoryIntroFrame : MonoBehaviour
    {
        [SerializeField] Camera output;
        [SerializeField] RawImage matte;
        [SerializeField] Shader shader;
        [SerializeField, Range(0f, .25f)] float thickness = .125f;
        [SerializeField, Range(0f, .45f)] float diagonalRise = .34f;
        [SerializeField] Color diagonalAccent = new(.95f, .13f, .065f, 1f);
        [SerializeField, Range(1f, 450f)] float frameChangeSpeed = 3.5f;

        RenderTexture silhouette;
        Material material;
        Material maskMaterial;
        CommandBuffer mask;
        StoryIntroDemo.Frame framing;
        Renderer[] foreground;
        float incline, coverage, shotThickness;

        void OnEnable()
        {
            var maskShader = Resources.Load<Shader>("SR_StoryIntroMask");
            if (output == null || matte == null || shader == null || maskShader == null) return;
            material = new Material(shader);
            maskMaterial = new Material(maskShader);
            matte.material = material;
            matte.enabled = false;
            mask = new CommandBuffer { name = "Story intro foreground silhouette" };
            RenderPipelineManager.beginCameraRendering += RenderMask;
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= RenderMask;
            if (matte != null) matte.enabled = false;
            mask?.Release();
            mask = null;
            if (silhouette != null) Destroy(silhouette);
            if (material != null) Destroy(material);
            if (maskMaterial != null) Destroy(maskMaterial);
        }

        internal void SetShot(StoryIntroDemo.Frame newFrame, Renderer[] subjects, float overrideThickness)
        {
            framing = newFrame;
            foreground = subjects;
            shotThickness = overrideThickness > 0f ? overrideThickness : thickness;
        }

        void LateUpdate()
        {
            if (material == null) return;
            float step = frameChangeSpeed * Time.unscaledDeltaTime;
            coverage = Mathf.MoveTowards(coverage, framing == StoryIntroDemo.Frame.Full ? 0f : 1f, step);
            incline = Mathf.MoveTowards(incline, framing == StoryIntroDemo.Frame.Diagonal ? 1f : 0f, step);
            matte.enabled = coverage > 0f;
            material.SetFloat("_Thickness", shotThickness * coverage);
            material.SetFloat("_Slope", diagonalRise * incline * coverage);
            material.SetColor("_Accent", new Color(diagonalAccent.r, diagonalAccent.g, diagonalAccent.b, diagonalAccent.a * incline));
        }

        void RenderMask(ScriptableRenderContext context, Camera camera)
        {
            if (camera != output || mask == null || !matte.enabled) return;
            int width = Mathf.Max(1, camera.pixelWidth);
            int height = Mathf.Max(1, camera.pixelHeight);
            if (silhouette == null || silhouette.width != width || silhouette.height != height)
            {
                if (silhouette != null) Destroy(silhouette);
                silhouette = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
                {
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    name = "Story intro subject mask"
                };
                matte.texture = silhouette;
            }
            mask.Clear();
            mask.SetRenderTarget(silhouette);
            mask.ClearRenderTarget(false, true, Color.clear);
            mask.SetViewProjectionMatrices(camera.worldToCameraMatrix, GL.GetGPUProjectionMatrix(camera.projectionMatrix, true));
            if (foreground != null)
                foreach (var subject in foreground)
                {
                    if (subject == null || !subject.enabled || !subject.gameObject.activeInHierarchy) continue;
                    var mesh = subject is SkinnedMeshRenderer skinned ? skinned.sharedMesh : subject.GetComponent<MeshFilter>()?.sharedMesh;
                    if (mesh == null) continue;
                    for (int i = 0; i < mesh.subMeshCount; i++) mask.DrawRenderer(subject, maskMaterial, i, 0);
                }
            context.ExecuteCommandBuffer(mask);
        }
    }
}
