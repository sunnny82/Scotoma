using UnityEngine;

namespace Scotoma.Core
{
    /// <summary>
    /// IL2CPP/릴리즈 빌드에서 런타임 Shader.Find 의존 및 _EMISSION 배리언트 스트리핑을 차단하기 위한
    /// 직렬화 셰이더·머티리얼·ShaderVariantCollection 레지스트리(G4-07).
    /// Resources/Materials/ScotomaShaderRegistry.asset로 영구 직렬화됩니다.
    /// </summary>
    [CreateAssetMenu(fileName = "ScotomaShaderRegistry", menuName = "Scotoma/Shader Registry")]
    public sealed class ScotomaShaderRegistry : ScriptableObject
    {
        public const string ResourcesPath = "Materials/ScotomaShaderRegistry";

        [Header("Serialized Shader & Material References (Zero Runtime Shader.Find)")]
        [SerializeField] private Shader urpLitShader;
        [SerializeField] private Shader urpUnlitShader;
        [SerializeField] private Shader urpParticlesUnlitShader;
        [SerializeField] private Material litTemplateMaterial;
        [SerializeField] private Material litEmissionTemplateMaterial;
        [SerializeField] private Material particlesUnlitTemplateMaterial;
        [SerializeField] private ShaderVariantCollection preloadVariantCollection;

        private static ScotomaShaderRegistry cachedInstance;
        private static bool warmedUp;

        public Shader UrpLitShader => urpLitShader;
        public Shader UrpUnlitShader => urpUnlitShader;
        public Shader UrpParticlesUnlitShader => urpParticlesUnlitShader;
        public Material LitTemplateMaterial => litTemplateMaterial;
        public Material LitEmissionTemplateMaterial => litEmissionTemplateMaterial;
        public Material ParticlesUnlitTemplateMaterial => particlesUnlitTemplateMaterial;
        public ShaderVariantCollection PreloadVariantCollection => preloadVariantCollection;
        public static bool HasWarmedUp => warmedUp;

        public static ScotomaShaderRegistry Instance
        {
            get
            {
                if (cachedInstance == null)
                {
                    cachedInstance = Resources.Load<ScotomaShaderRegistry>(ResourcesPath);
                }
                return cachedInstance;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void WarmupPreloadedVariantsOnStartup()
        {
            WarmupVariants();
        }

        public static void WarmupVariants()
        {
            if (warmedUp) return;
            warmedUp = true;

            ScotomaShaderRegistry reg = Instance;
            if (reg != null && reg.preloadVariantCollection != null && !reg.preloadVariantCollection.isWarmedUp)
            {
                reg.preloadVariantCollection.WarmUp();
            }
        }

        public static Shader ResolveLitShader()
        {
            ScotomaShaderRegistry reg = Instance;
            if (reg != null)
            {
                if (reg.urpLitShader != null) return reg.urpLitShader;
                if (reg.litTemplateMaterial != null && reg.litTemplateMaterial.shader != null) return reg.litTemplateMaterial.shader;
            }
            return Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        }

        public static Shader ResolveUnlitShader()
        {
            ScotomaShaderRegistry reg = Instance;
            if (reg != null && reg.urpUnlitShader != null) return reg.urpUnlitShader;
            return Shader.Find("Universal Render Pipeline/Unlit") ?? ResolveLitShader();
        }

        public static Shader ResolveParticlesUnlitShader()
        {
            ScotomaShaderRegistry reg = Instance;
            if (reg != null)
            {
                if (reg.urpParticlesUnlitShader != null) return reg.urpParticlesUnlitShader;
                if (reg.particlesUnlitTemplateMaterial != null && reg.particlesUnlitTemplateMaterial.shader != null) return reg.particlesUnlitTemplateMaterial.shader;
            }
            return Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? ResolveUnlitShader();
        }

        public static Material CreateLitMaterialInstance(string name, bool withEmission)
        {
            ScotomaShaderRegistry reg = Instance;
            Material template = reg != null
                ? (withEmission ? (reg.litEmissionTemplateMaterial ?? reg.litTemplateMaterial) : reg.litTemplateMaterial)
                : null;
            Material mat = template != null ? new Material(template) : new Material(ResolveLitShader());
            mat.name = name;
            return mat;
        }
    }
}
