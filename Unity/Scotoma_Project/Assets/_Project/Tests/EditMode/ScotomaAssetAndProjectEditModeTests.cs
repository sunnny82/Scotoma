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
        public void G2_02_ScotomaMonsterPrefab_HasPatient207Rig_AndValidAnimator()
        {
            GameObject prefab = Resources.Load<GameObject>("Prefabs/ScotomaMonster");
            Assert.IsNotNull(prefab);

            SkinnedMeshRenderer smr = prefab.GetComponentInChildren<SkinnedMeshRenderer>(true);
            Animator anim = prefab.GetComponentInChildren<Animator>(true);
            MonsterAI ai = prefab.GetComponent<MonsterAI>();
            Assert.IsNotNull(smr);
            Assert.IsNotNull(smr.sharedMesh);
            Assert.AreEqual(67, smr.bones.Length);
            Assert.Greater(smr.sharedMesh.vertexCount, 2000);
            Assert.IsNotNull(anim);
            Assert.IsNotNull(ai);

            AnimatorController controller = anim.runtimeAnimatorController as AnimatorController;
            Assert.IsTrue(MonsterAssetBaker.ValidateAnimatorController(controller, out string err), err);
        }

        [Test]
        public void MonsterLocomotion_LoopClips_HaveNoHipDiscontinuity_AndKeepSpecialClips()
        {
            var prefab = Resources.Load<GameObject>("Prefabs/ScotomaMonster");
            Animator animator = prefab.GetComponentInChildren<Animator>(true);
            Assert.IsFalse(animator.applyRootMotion);
            Transform hips = animator.transform.Find("Armature/Hips");
            Assert.IsNotNull(hips);
            var controller = (AnimatorController)animator.runtimeAnimatorController;
            int fixedLoops = 0, sourceSpecials = 0;
            foreach (var child in controller.layers[0].stateMachine.states)
            {
                AnimatorState state = child.state;
                var clip = state.motion as AnimationClip;
                Assert.IsNotNull(clip, state.name);
                if (state.name == "Idle" || state.name == "Patrol" || state.name == "Chase" || state.name == "Search")
                {
                    Assert.AreEqual(state.name + "_InPlace", clip.name);
                    Assert.IsTrue(clip.isLooping);
                    Vector3 first = Vector3.zero, last = Vector3.zero;
                    int count = 0;
                    foreach (var binding in AnimationUtility.GetCurveBindings(clip))
                    {
                        if (binding.path != "Armature/Hips" || !binding.propertyName.StartsWith("m_LocalPosition.")) continue;
                        int axis = binding.propertyName.EndsWith(".x") ? 0 : binding.propertyName.EndsWith(".y") ? 1 : 2;
                        var curve = AnimationUtility.GetEditorCurve(clip, binding);
                        first[axis] = curve.Evaluate(0f);
                        last[axis] = curve.Evaluate(clip.length);
                        count++;
                    }
                    Assert.AreEqual(3, count);
                    Assert.Less(hips.parent.TransformVector(last - first).magnitude, 0.005f, state.name + " loop seam");
                    if (state.name == "Patrol" || state.name == "Chase")
                    {
                        Assert.IsTrue(state.speedParameterActive);
                        string expectedParam = state.name == "Patrol" ? "PatrolSpeed" : "Speed";
                        Assert.AreEqual(expectedParam, state.speedParameter);
                    }
                    fixedLoops++;
                }
                else if (state.name == "FirstEncounter" || state.name == "PlayerCaught" || state.name == "Death" || state.name == "SyringeHit")
                {
                    Assert.AreEqual(state.name, clip.name);
                    StringAssert.EndsWith(".fbx", AssetDatabase.GetAssetPath(clip));
                    Assert.IsFalse(state.speedParameterActive);
                    sourceSpecials++;
                }
            }
            Assert.AreEqual(4, fixedLoops);
            Assert.AreEqual(4, sourceSpecials);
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
                AudioClip c = Resources.Load<AudioClip>("Audio/SFX/SFX_" + sfx) ??
                              Resources.Load<AudioClip>("Audio/SFX/Monster/SFX_" + sfx);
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
