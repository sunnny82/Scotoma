using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.InputSystem;
using Scotoma.Audio;
using Scotoma.Core;
using Scotoma.EditorScripts;
using Scotoma.Monster;

namespace Scotoma.Tests.EditMode
{
    public sealed class ScotomaAssetAndProjectEditModeTests
    {
        [Test]
        public void G1_01_AllSixStoryScenes_AreRegisteredInBuildSettings()
        {
            BuildSceneAuditResult audit = BuildSceneValidationGuard.AuditCurrentBuildSettings();
            Assert.IsFalse(audit.HasBlockingErrors, "Build scene audit has blocking errors");
            Assert.AreEqual(6, audit.VerifiedEnabledStoryScenes.Count, "All 6 story scenes must be enabled");
            Assert.AreEqual(0, audit.PendingNotYetCreatedScenes.Count, "No story scenes should remain pending");
        }

        [Test]
        public void G2_01_MedicalTrolleyPrefab_AndPbrTextures_AreIntact()
        {
            GameObject trolley = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Floor3/MedicalTrolley.prefab");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Floor3/M_MedicalTrolley.mat");
            Assert.IsNotNull(trolley);
            Assert.IsNotNull(mat);
            Assert.IsNotNull(mat.GetTexture("_BaseMap"));
            Assert.IsNotNull(mat.GetTexture("_BumpMap"));
            Assert.IsNotNull(mat.GetTexture("_MetallicGlossMap"));
            Assert.IsNotNull(mat.GetTexture("_OcclusionMap"));
            Assert.GreaterOrEqual(trolley.GetComponentsInChildren<MeshRenderer>(true).Length, 20);
        }

        [Test]
        public void G2_02_ScotomaMonsterPrefab_HasSkinnedMesh_17Bones_AndValidAnimator()
        {
            GameObject prefab = Resources.Load<GameObject>("Prefabs/ScotomaMonster");
            Assert.IsNotNull(prefab);

            SkinnedMeshRenderer smr = prefab.GetComponentInChildren<SkinnedMeshRenderer>(true);
            Animator anim = prefab.GetComponentInChildren<Animator>(true);
            MonsterAI ai = prefab.GetComponent<MonsterAI>();
            Assert.IsNotNull(smr);
            Assert.IsNotNull(smr.sharedMesh);
            Assert.AreEqual(17, smr.bones.Length);
            Assert.Greater(smr.sharedMesh.vertexCount, 2000);
            Assert.IsNotNull(anim);
            Assert.IsNotNull(ai);

            AnimatorController controller = anim.runtimeAnimatorController as AnimatorController;
            Assert.IsTrue(MonsterAssetBaker.ValidateAnimatorController(controller, out string err), err);
        }

        [Test]
        public void G2_03_AudioMixer_And_32_Mastered48kHzClips_AreReady()
        {
            AudioMixer mixer = Resources.Load<AudioMixer>("Audio/ScotomaAudioMixer");
            Assert.IsTrue(ScotomaAudioMixerTools.IsMixerFullyCompiled(mixer, out string failReason), failReason);

            string[] loops = { "AMB_Blackout_48k", "AMB_Powered_48k", "BIO_Heartbeat_48k", "BIO_Tinnitus_48k", "AMB_RooftopWindHeli_48k" };
            foreach (string name in loops)
            {
                AudioClip c = Resources.Load<AudioClip>("Audio/Loops/" + name);
                Assert.IsNotNull(c, $"Missing loop clip: {name}");
                Assert.AreEqual(48000, c.frequency, $"Loop clip not 48kHz: {name}");
            }

            foreach (string sfx in System.Enum.GetNames(typeof(ScotomaSfxId)))
            {
                AudioClip c = Resources.Load<AudioClip>("Audio/SFX/SFX_" + sfx);
                Assert.IsNotNull(c, $"Missing SFX clip: {sfx}");
                Assert.AreEqual(48000, c.frequency, $"SFX clip not 48kHz: {sfx}");
            }
        }

        [Test]
        public void G3_02_And_G6_03_Branding_And_SixQualityUrpTiers_AreConfigured()
        {
            Assert.AreEqual("Scotoma Studio", PlayerSettings.companyName);
            Assert.AreEqual("SCOTOMA", PlayerSettings.productName);
            Assert.AreEqual("1.0.0", PlayerSettings.bundleVersion);
            Assert.IsTrue(PlayerSettings.resizableWindow);
            Assert.Greater(PlayerSettings.SplashScreen.logos.Length, 0);

            Assert.GreaterOrEqual(QualitySettings.names.Length, 6);
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                Assert.IsNotNull(QualitySettings.GetRenderPipelineAssetAt(i), $"Quality tier {i} missing URP asset");
            }
        }

        [Test]
        public void G4_02_NewInputSystemOnly_Registry_MainSceneModule_AndZeroLegacyInputCalls()
        {
            // 1. ProjectSettings activeInputHandler == 1 (Input System Only)
            string projectSettingsPath = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "ProjectSettings", "ProjectSettings.asset");
            string settingsText = File.ReadAllText(projectSettingsPath);
            Assert.IsTrue(Regex.IsMatch(settingsText, @"activeInputHandler:\s*1\b"), "ProjectSettings.asset must use activeInputHandler: 1 (Input System Only)");

            // 2. ScotomaInputRegistry loads real ScotomaControls.inputactions
            ScotomaInputAssetRegistry registry = Resources.Load<ScotomaInputAssetRegistry>("Input/ScotomaInputRegistry");
            Assert.IsNotNull(registry, "Resources/Input/ScotomaInputRegistry.asset must exist");
            Assert.IsNotNull(registry.ControlsAsset, "ScotomaInputRegistry must reference ScotomaControls.inputactions");

            // 3. Main.unity serialized with InputSystemUIInputModule and zero StandaloneInputModule
            string mainScenePath = Path.Combine(Application.dataPath, "_Project", "Scenes", "Main.unity");
            string mainSceneYaml = File.ReadAllText(mainScenePath);
            Assert.IsFalse(mainSceneYaml.Contains("StandaloneInputModule"), "Main.unity must not serialize legacy StandaloneInputModule");
            Assert.IsTrue(mainSceneYaml.Contains("InputSystemUIInputModule"), "Main.unity must serialize InputSystemUIInputModule");

            // 4. Zero legacy UnityEngine.Input.* calls in runtime scripts
            string scriptsRoot = Path.Combine(Application.dataPath, "_Project", "Scripts");
            Regex legacyInputRegex = new Regex(@"\bUnityEngine\.Input\.|\bInput\.(GetKey|GetKeyDown|GetKeyUp|GetAxis|GetAxisRaw|GetButton|GetMouseButton|anyKey)");
            foreach (string csFile in Directory.GetFiles(scriptsRoot, "*.cs", SearchOption.AllDirectories))
            {
                if (csFile.Contains(Path.DirectorySeparatorChar + "Editor" + Path.DirectorySeparatorChar)) continue;
                string code = File.ReadAllText(csFile);
                Assert.IsFalse(legacyInputRegex.IsMatch(code), $"Legacy UnityEngine.Input call found in {csFile}");
            }
        }

        [Test]
        public void G5_01_ExternalAssetsManifest_IsPresent_AndAllReferencedAssetsExist()
        {
            ExternalAssetIntegrityGuard.AuditResult audit = ExternalAssetIntegrityGuard.AuditExternalAssets();
            Assert.IsTrue(audit.ManifestFound, "Tools/external_assets_manifest.json must exist");
            Assert.Greater(audit.CheckedReferencedCount, 0);
            Assert.AreEqual(0, audit.MissingReferencedPaths.Count,
                "Missing external referenced assets: " + string.Join(", ", audit.MissingReferencedPaths));
        }
    }
}
