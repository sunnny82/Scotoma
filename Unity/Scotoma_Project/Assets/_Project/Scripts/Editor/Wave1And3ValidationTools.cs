using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Rendering;
using Scotoma.Audio;
using Scotoma.Monster;

namespace Scotoma.EditorScripts
{
    /// <summary>
    /// Wave 1(G2-01, G6-01, G6-03, G3-02) 및 Wave 3(G2-03, G2-02, G1-01) 완료 상태를
    /// Unity 에디터에서 원클릭으로 전수 검증하는 진단 유틸리티.
    /// </summary>
    public static class Wave1And3ValidationTools
    {
        [MenuItem("Scotoma/Validation/Verify Wave 1 & Wave 3 Readiness", priority = 50)]
        public static void VerifyAll()
        {
            StringBuilder sb = new StringBuilder();
            int failures = 0;
            sb.AppendLine("=== SCOTOMA Wave 1 & Wave 3 상용화 준비도 전수 검증 ===");

            // 1. G2-01: MedicalTrolley Prefab & Material
            GameObject trolley = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Floor3/MedicalTrolley.prefab");
            Material trolleyMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Floor3/M_MedicalTrolley.mat");
            bool trolleyOk = trolley != null && trolleyMat != null &&
                             trolleyMat.GetTexture("_BaseMap") != null &&
                             trolleyMat.GetTexture("_BumpMap") != null &&
                             trolleyMat.GetTexture("_MetallicGlossMap") != null &&
                             trolleyMat.GetTexture("_OcclusionMap") != null &&
                             trolley.GetComponentsInChildren<MeshRenderer>(true).Length >= 20;
            if (!trolleyOk) failures++;
            sb.AppendLine(trolleyOk
                ? "[PASS] G2-01 MedicalTrolley.prefab 및 M_MedicalTrolley.mat 4종 PBR 텍스처 참조 정상"
                : "[FAIL] G2-01 MedicalTrolley 프리팹 또는 머티리얼 텍스처 누락");

            // 2. G6-03: ProjectSettings Branding
            bool brandOk = PlayerSettings.companyName == "Scotoma Studio" &&
                           PlayerSettings.productName == "SCOTOMA" &&
                           PlayerSettings.bundleVersion == "1.0.0" &&
                           PlayerSettings.resizableWindow &&
                           PlayerSettings.SplashScreen.logos != null &&
                           PlayerSettings.SplashScreen.logos.Length > 0;
            if (!brandOk) failures++;
            sb.AppendLine(brandOk
                ? $"[PASS] G6-03 브랜딩 정상 ({PlayerSettings.companyName} / {PlayerSettings.productName} v{PlayerSettings.bundleVersion}, resizableWindow=true, splashLogos={PlayerSettings.SplashScreen.logos.Length})"
                : $"[FAIL] G6-03 브랜딩 불일치 ({PlayerSettings.companyName} / {PlayerSettings.productName})");

            // 3. G3-02: QualitySettings 0..5 URP Assets
            int qualCount = QualitySettings.names.Length;
            int mappedUrp = 0;
            for (int i = 0; i < qualCount; i++)
            {
                RenderPipelineAsset rp = QualitySettings.GetRenderPipelineAssetAt(i);
                if (rp != null) mappedUrp++;
            }
            bool qualOk = qualCount >= 6 && mappedUrp == qualCount;
            if (!qualOk) failures++;
            sb.AppendLine(qualOk
                ? $"[PASS] G3-02 QualitySettings {mappedUrp}/{qualCount} 전 등급 URP Asset 매핑 완료"
                : $"[FAIL] G3-02 QualitySettings URP 매핑 누락 ({mappedUrp}/{qualCount})");

            // 4. G2-03: AudioMixer + 5 Buses + 5 Exposed Params + 48kHz Audio Library
            AudioMixer mixer = Resources.Load<AudioMixer>("Audio/ScotomaAudioMixer");
            bool mixerCompiled = ScotomaAudioMixerTools.IsMixerFullyCompiled(mixer, out string mixerFailReason);
            if (!mixerCompiled)
            {
                mixerCompiled = ScotomaAudioMixerTools.RebuildAndCompileAudioMixerInternal(false);
                mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(ScotomaAudioMixerTools.MixerAssetPath)
                        ?? Resources.Load<AudioMixer>("Audio/ScotomaAudioMixer");
                mixerCompiled = ScotomaAudioMixerTools.IsMixerFullyCompiled(mixer, out mixerFailReason);
            }
            int loaded48k = 0;
            string[] loopNames = { "AMB_Blackout_48k", "AMB_Powered_48k", "BIO_Heartbeat_48k", "BIO_Tinnitus_48k", "AMB_RooftopWindHeli_48k" };
            for (int i = 0; i < loopNames.Length; i++)
            {
                AudioClip c = Resources.Load<AudioClip>("Audio/Loops/" + loopNames[i]);
                if (c != null && c.frequency == 48000) loaded48k++;
            }
            string[] sfxNames = System.Enum.GetNames(typeof(ScotomaSfxId));
            int sfx48k = 0;
            for (int i = 0; i < sfxNames.Length; i++)
            {
                AudioClip c = Resources.Load<AudioClip>("Audio/SFX/SFX_" + sfxNames[i]);
                if (c != null && c.frequency == 48000) sfx48k++;
            }
            bool audioOk = mixerCompiled && loaded48k == loopNames.Length && sfx48k == sfxNames.Length;
            if (!audioOk) failures++;
            sb.AppendLine(audioOk
                ? $"[PASS] G2-03 AudioMixer 5버스·5파라미터 컴파일 및 48kHz 마스터링 음원 정상 (Loops {loaded48k}/{loopNames.Length}, SFX {sfx48k}/{sfxNames.Length})"
                : $"[FAIL] G2-03 AudioMixerCompiled={mixerCompiled} [{mixerFailReason}], Loops={loaded48k}/{loopNames.Length}, SFX={sfx48k}/{sfxNames.Length}");

            // 5. G2-02: Skinned Monster Prefab + Animator + 8 Non-Empty AnimationClips
            GameObject monsterPrefab = Resources.Load<GameObject>("Prefabs/ScotomaMonster");
            SkinnedMeshRenderer smr = monsterPrefab != null ? monsterPrefab.GetComponentInChildren<SkinnedMeshRenderer>(true) : null;
            Animator anim = monsterPrefab != null ? monsterPrefab.GetComponentInChildren<Animator>(true) : null;
            MonsterAI ai = monsterPrefab != null ? monsterPrefab.GetComponent<MonsterAI>() : null;
            AnimatorController monsterController = anim != null ? anim.runtimeAnimatorController as AnimatorController : null;
            string[] clipNames = { "Idle", "Patrol", "Chase", "Search", "FirstEncounter", "SyringeHit", "Death", "PlayerCaught" };
            int validClips = 0;
            if (monsterController != null)
            {
                foreach (string name in clipNames)
                {
                    var state = System.Array.Find(monsterController.layers[0].stateMachine.states, s => s.state.name == name);
                    if (state.state != null && state.state.motion is AnimationClip clip &&
                        clip.name == name && AnimationUtility.GetCurveBindings(clip).Length > 0)
                        validClips++;
                }
            }
            string animatorError = string.Empty;
            bool controllerValid = MonsterAssetBaker.ValidateAnimatorController(monsterController, out animatorError);

            bool monsterOk = monsterPrefab != null && smr != null && smr.bones != null && smr.bones.Length == 67 &&
                             smr.sharedMesh != null && anim != null && controllerValid && ai != null && validClips == clipNames.Length;
            if (!monsterOk) failures++;
            sb.AppendLine(monsterOk
                ? $"[PASS] G2-02 ScotomaMonster.prefab 정상 (SkinnedMeshRenderer bones={smr.bones.Length}, verts={smr.sharedMesh.vertexCount}, Animator={monsterController.name}, ConditionsValid=true, ValidClips={validClips}/{clipNames.Length})"
                : $"[FAIL] G2-02 ScotomaMonster.prefab 검증 실패 (SMR={smr != null}, Mesh={smr != null && smr.sharedMesh != null}, Anim={anim != null}, ControllerValid={controllerValid} [{animatorError}], ValidClips={validClips}/{clipNames.Length})");

            // 6. G1-01: 6 Story Scenes in Build Settings
            BuildSceneAuditResult buildAudit = BuildSceneValidationGuard.AuditCurrentBuildSettings();
            bool scenesOk = !buildAudit.HasBlockingErrors &&
                            buildAudit.VerifiedEnabledStoryScenes.Count == 6 &&
                            buildAudit.PendingNotYetCreatedScenes.Count == 0;
            if (!scenesOk) failures++;
            sb.AppendLine(scenesOk
                ? "[PASS] G1-01 6개 스토리 씬(Main -> 1F -> 2F -> 3F -> 4F -> Rooftop_Helipad) 빌드 완결 등록 확인"
                : $"[FAIL] G1-01 씬 검증 실패 (Verified={buildAudit.VerifiedEnabledStoryScenes.Count}, Pending={buildAudit.PendingNotYetCreatedScenes.Count})");

            sb.AppendLine(failures == 0
                ? ">>> 결과: Wave 1 & Wave 3 전 항목 PASS (오류 0건)"
                : $">>> 결과: 실패 항목 {failures}건 확인 필요");

            if (failures == 0) Debug.Log(sb.ToString());
            else Debug.LogError(sb.ToString());
        }
    }
}
