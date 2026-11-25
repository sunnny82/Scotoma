using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

namespace Scotoma.EditorScripts
{
    /// <summary>
    /// ScotomaAudioMixer.mixer의 내부 DSP 테이블(m_MixerConstant)이 미컴파일 상태일 때
    /// Unity 공식 AudioMixerController API로 5버스(Master/Ambience/SFX/UI/Bio) 및
    /// 5개 노출 파라미터(MasterVol/AmbienceVol/SfxVol/UiVol/BioVol)를 자동 빌드·컴파일하는 에디터 도구(G2-03).
    /// </summary>
    [InitializeOnLoad]
    public static class ScotomaAudioMixerTools
    {
        public const string MixerAssetPath = "Assets/_Project/Resources/Audio/ScotomaAudioMixer.mixer";

        private static readonly string[] ExpectedGroups = { "Master", "Ambience", "SFX", "UI", "Bio" };
        private static readonly string[] ExpectedParams = { "MasterVol", "AmbienceVol", "SfxVol", "UiVol", "BioVol" };

        private const BindingFlags InstanceAny = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        private const BindingFlags StaticAny = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;

        static ScotomaAudioMixerTools()
        {
            EditorApplication.delayCall += EnsureAudioMixerCompiledOnce;
        }

        private static void EnsureAudioMixerCompiledOnce()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || Application.isBatchMode)
            {
                return;
            }

            AudioMixer existing = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerAssetPath);
            if (IsMixerFullyCompiled(existing))
            {
                return;
            }

            RebuildAndCompileAudioMixerInternal(false);
        }

        [MenuItem("Scotoma/Audio/Compile & Verify AudioMixer (G2-03)", priority = 45)]
        public static void CompileAndVerifyFromMenu()
        {
            CompileOrCreateMixer(true);
        }

        public static bool CompileOrCreateMixer(bool logOnSuccess = true)
        {
            return RebuildAndCompileAudioMixerInternal(logOnSuccess);
        }

        public static bool IsMixerFullyCompiled(AudioMixer mixer)
        {
            return IsMixerFullyCompiled(mixer, out _);
        }

        /// <summary>
        /// AudioMixer가 5버스·5개 노출 파라미터로 정상 컴파일되었는지 검증합니다.
        /// Unity Edit Mode(EditingTargetSnapshot == true)에서는 AudioMixer.SetFloat가 엔진 스냅샷 보호로
        /// 항상 false를 반환하므로, GetFloat(m_MixerConstant 검증) + AudioMixerController 내부 노출 GUID/View 바인딩을
        /// 함께 검증하며, Play Mode(!EditingTargetSnapshot)에서는 GetFloat과 SetFloat 양쪽 모두 true임을 검증합니다.
        /// </summary>
        public static bool IsMixerFullyCompiled(AudioMixer mixer, out string failureReason)
        {
            failureReason = string.Empty;
            if (mixer == null)
            {
                failureReason = "AudioMixer is null.";
                return false;
            }

            AudioMixerGroup[] resolvedGroups = new AudioMixerGroup[ExpectedGroups.Length];
            for (int i = 0; i < ExpectedGroups.Length; i++)
            {
                string expectedName = ExpectedGroups[i];
                AudioMixerGroup[] matched = mixer.FindMatchingGroups(expectedName);
                if (matched == null || matched.Length == 0)
                {
                    failureReason = $"Missing AudioMixerGroup '{expectedName}'.";
                    return false;
                }

                AudioMixerGroup exactGroup = null;
                for (int j = 0; j < matched.Length; j++)
                {
                    if (matched[j] != null && matched[j].name == expectedName)
                    {
                        exactGroup = matched[j];
                        break;
                    }
                }
                if (exactGroup == null)
                {
                    failureReason = $"Exact AudioMixerGroup '{expectedName}' not found.";
                    return false;
                }
                resolvedGroups[i] = exactGroup;
            }

            bool editingSnapshot = IsEditingTargetSnapshot();
            for (int i = 0; i < ExpectedParams.Length; i++)
            {
                string paramName = ExpectedParams[i];
                if (!mixer.GetFloat(paramName, out float currentVal))
                {
                    failureReason = $"AudioMixer.GetFloat('{paramName}') returned false (m_MixerConstant not compiled or parameter missing).";
                    return false;
                }

                if (!editingSnapshot)
                {
                    if (!mixer.SetFloat(paramName, currentVal))
                    {
                        failureReason = $"AudioMixer.SetFloat('{paramName}') returned false outside snapshot-editing mode.";
                        return false;
                    }
                }
            }

            if (editingSnapshot && !VerifyControllerInternalState(mixer, resolvedGroups, out failureReason))
            {
                return false;
            }

            return true;
        }

        private static bool IsEditingTargetSnapshot()
        {
            try
            {
                Type controllerType = typeof(Editor).Assembly.GetType("UnityEditor.Audio.AudioMixerController");
                MethodInfo editingMethod = controllerType?.GetMethod("EditingTargetSnapshot", StaticAny);
                if (editingMethod != null && editingMethod.GetParameters().Length == 0)
                {
                    object result = editingMethod.Invoke(null, null);
                    if (result is bool b)
                    {
                        return b;
                    }
                }
            }
            catch
            {
                // Fallback to Play Mode state below
            }

            return !EditorApplication.isPlaying;
        }

        private static bool VerifyControllerInternalState(AudioMixer mixer, AudioMixerGroup[] resolvedGroups, out string failureReason)
        {
            failureReason = string.Empty;
            Assembly editorAsm = typeof(Editor).Assembly;
            Type controllerType = editorAsm.GetType("UnityEditor.Audio.AudioMixerController");
            Type groupType = editorAsm.GetType("UnityEditor.Audio.AudioMixerGroupController");
            Type exposedType = editorAsm.GetType("UnityEditor.Audio.ExposedAudioParameter");
            Type viewType = editorAsm.GetType("UnityEditor.Audio.MixerGroupView");

            if (controllerType == null || !controllerType.IsInstanceOfType(mixer) || groupType == null || exposedType == null)
            {
                return true;
            }

            PropertyInfo exposedProp = controllerType.GetProperty("exposedParameters", InstanceAny);
            FieldInfo expGuidField = exposedType.GetField("guid", InstanceAny);
            FieldInfo expNameField = exposedType.GetField("name", InstanceAny);
            MethodInfo getVolGuidMethod = groupType.GetMethod("GetGUIDForVolume", InstanceAny);

            if (exposedProp != null && expGuidField != null && expNameField != null && getVolGuidMethod != null)
            {
                Array exposedArr = exposedProp.GetValue(mixer) as Array;
                if (exposedArr == null || exposedArr.Length < ExpectedParams.Length)
                {
                    failureReason = $"AudioMixerController.exposedParameters count invalid ({exposedArr?.Length ?? 0}/{ExpectedParams.Length}).";
                    return false;
                }

                for (int i = 0; i < ExpectedParams.Length; i++)
                {
                    if (!groupType.IsInstanceOfType(resolvedGroups[i]))
                    {
                        continue;
                    }

                    object expectedGuid = getVolGuidMethod.Invoke(resolvedGroups[i], null);
                    bool found = false;
                    for (int j = 0; j < exposedArr.Length; j++)
                    {
                        object entry = exposedArr.GetValue(j);
                        string entryName = expNameField.GetValue(entry) as string;
                        object entryGuid = expGuidField.GetValue(entry);
                        if (entryName == ExpectedParams[i] && Equals(entryGuid, expectedGuid))
                        {
                            found = true;
                            break;
                        }
                    }

                    if (!found)
                    {
                        failureReason = $"Exposed parameter '{ExpectedParams[i]}' is not bound to '{ExpectedGroups[i]}' volume GUID.";
                        return false;
                    }
                }
            }

            PropertyInfo viewsProp = controllerType.GetProperty("views", InstanceAny);
            PropertyInfo currentViewIndexProp = controllerType.GetProperty("currentViewIndex", InstanceAny);
            FieldInfo viewGuidsField = viewType?.GetField("guids", InstanceAny);
            if (viewsProp != null && currentViewIndexProp != null)
            {
                Array views = viewsProp.GetValue(mixer) as Array;
                int viewIdx = (int)currentViewIndexProp.GetValue(mixer);
                if (views == null || views.Length == 0 || viewIdx < 0 || viewIdx >= views.Length)
                {
                    failureReason = $"AudioMixerController views invalid (length={views?.Length ?? 0}, currentViewIndex={viewIdx}).";
                    return false;
                }
                if (viewGuidsField != null)
                {
                    Array guids = viewGuidsField.GetValue(views.GetValue(viewIdx)) as Array;
                    if (guids == null || guids.Length < ExpectedGroups.Length)
                    {
                        failureReason = $"AudioMixerController current view missing group GUIDs ({guids?.Length ?? 0}/{ExpectedGroups.Length}).";
                        return false;
                    }
                }
            }

            return true;
        }

        public static bool RebuildAndCompileAudioMixerInternal(bool logOnSuccess)
        {
            AudioMixer existingMixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerAssetPath);
            if (IsMixerFullyCompiled(existingMixer))
            {
                if (logOnSuccess)
                {
                    Debug.Log("[ScotomaAudioMixerTools] ScotomaAudioMixer.mixer가 이미 5버스·5파라미터 컴파일 완료 상태입니다.");
                }
                return true;
            }

            string projectRoot = Path.GetDirectoryName(Application.dataPath) ?? string.Empty;
            string fullMixerPath = Path.Combine(projectRoot, MixerAssetPath);
            string fullMetaPath = fullMixerPath + ".meta";
            byte[] backupMixerBytes = File.Exists(fullMixerPath) ? File.ReadAllBytes(fullMixerPath) : null;
            byte[] backupMetaBytes = File.Exists(fullMetaPath) ? File.ReadAllBytes(fullMetaPath) : null;

            try
            {
                Assembly editorAsm = typeof(Editor).Assembly;
                Type controllerType = editorAsm.GetType("UnityEditor.Audio.AudioMixerController");
                Type groupType = editorAsm.GetType("UnityEditor.Audio.AudioMixerGroupController");
                Type exposedType = editorAsm.GetType("UnityEditor.Audio.ExposedAudioParameter");
                Type viewType = editorAsm.GetType("UnityEditor.Audio.MixerGroupView");
                Type groupParamPathType = editorAsm.GetType("UnityEditor.Audio.AudioGroupParameterPath");

                if (controllerType == null || groupType == null || exposedType == null)
                {
                    Debug.LogWarning("[ScotomaAudioMixerTools] UnityEditor.Audio internal types not found; skipping auto-compile.");
                    return false;
                }

                string dir = Path.GetDirectoryName(fullMixerPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                MethodInfo createMethod = controllerType.GetMethod("CreateMixerControllerAtPath", StaticAny);
                PropertyInfo masterProp = controllerType.GetProperty("masterGroup", InstanceAny);
                PropertyInfo startSnapshotProp = controllerType.GetProperty("startSnapshot", InstanceAny);
                PropertyInfo targetSnapshotProp = controllerType.GetProperty("TargetSnapshot", InstanceAny);
                PropertyInfo viewsProp = controllerType.GetProperty("views", InstanceAny);
                PropertyInfo currentViewIndexProp = controllerType.GetProperty("currentViewIndex", InstanceAny);
                MethodInfo createGroupMethod = controllerType.GetMethod("CreateNewGroup", InstanceAny);
                MethodInfo addChildMethod = controllerType.GetMethod("AddChildToParent", InstanceAny);
                MethodInfo addViewMethod = controllerType.GetMethod("AddGroupToCurrentView", InstanceAny);
                MethodInfo sanitizeViewsMethod = controllerType.GetMethod("SanitizeGroupViews", InstanceAny);
                MethodInfo addExposedMethod = controllerType.GetMethod("AddExposedParameter", InstanceAny);
                MethodInfo onChangedExposedMethod = controllerType.GetMethod("OnChangedExposedParameter", InstanceAny);
                PropertyInfo exposedProp = controllerType.GetProperty("exposedParameters", InstanceAny);
                MethodInfo onSubAssetChanged = controllerType.GetMethod("OnSubAssetChanged", InstanceAny);

                PropertyInfo groupIdProp = groupType.GetProperty("groupID", InstanceAny);
                MethodInfo getVolGuidMethod = groupType.GetMethod("GetGUIDForVolume", InstanceAny);
                MethodInfo setVolMethod = groupType.GetMethod("SetValueForVolume", InstanceAny);

                FieldInfo expGuidField = exposedType.GetField("guid", InstanceAny);
                FieldInfo expNameField = exposedType.GetField("name", InstanceAny);

                if (createMethod == null || masterProp == null || createGroupMethod == null ||
                    addChildMethod == null || exposedProp == null || getVolGuidMethod == null ||
                    expGuidField == null || expNameField == null)
                {
                    Debug.LogWarning("[ScotomaAudioMixerTools] Required AudioMixerController reflection members unavailable.");
                    return false;
                }

                // 기존 미컴파일 에셋을 교체 생성 (실패 시 백업 바이트로 즉시 복구)
                if (AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerAssetPath) != null)
                {
                    AssetDatabase.DeleteAsset(MixerAssetPath);
                }

                object controller = createMethod.Invoke(null, new object[] { MixerAssetPath });
                if (controller == null)
                {
                    Debug.LogError("[ScotomaAudioMixerTools] CreateMixerControllerAtPath returned null.");
                    RestoreOrCleanupOnFailure(fullMixerPath, fullMetaPath, backupMixerBytes, backupMetaBytes);
                    return false;
                }

                object masterGroup = masterProp.GetValue(controller);
                if (masterGroup == null)
                {
                    Debug.LogError("[ScotomaAudioMixerTools] masterGroup is null.");
                    RestoreOrCleanupOnFailure(fullMixerPath, fullMetaPath, backupMixerBytes, backupMetaBytes);
                    return false;
                }

                object[] groupObjects = new object[ExpectedGroups.Length];
                groupObjects[0] = masterGroup;

                for (int i = 1; i < ExpectedGroups.Length; i++)
                {
                    object child = createGroupMethod.Invoke(controller, new object[] { ExpectedGroups[i], false });
                    addChildMethod.Invoke(controller, new object[] { child, masterGroup });
                    groupObjects[i] = child;
                }

                // Unity 6000.6 CreateMixerControllerAtPath는 초기 views 배열이 비어 있어
                // AddGroupToCurrentView 호출 시 IndexOutOfRangeException이 발생하므로
                // 기본 MixerGroupView를 5버스 GUID로 안전하게 구성한 뒤 SanitizeGroupViews()를 호출한다.
                EnsureGroupViewsSafe(controller, groupObjects, viewsProp, currentViewIndexProp, viewType, groupIdProp, addViewMethod, sanitizeViewsMethod);

                // 초기 스냅샷(Snapshot)에 5버스 기본 볼륨(0 dB)을 명시 등록
                object startSnapshot = startSnapshotProp?.GetValue(controller);
                if (startSnapshot != null)
                {
                    if (targetSnapshotProp != null && targetSnapshotProp.CanWrite && targetSnapshotProp.GetValue(controller) == null)
                    {
                        targetSnapshotProp.SetValue(controller, startSnapshot);
                    }
                    if (setVolMethod != null)
                    {
                        for (int i = 0; i < groupObjects.Length; i++)
                        {
                            setVolMethod.Invoke(groupObjects[i], new object[] { controller, startSnapshot, 0.0f });
                        }
                    }
                }

                // 5개 볼륨 GUID 추출 및 공식 AddExposedParameter + GUID 매칭 인플레이스 이름 바인딩
                object[] volGuids = new object[ExpectedParams.Length];
                for (int i = 0; i < ExpectedParams.Length; i++)
                {
                    volGuids[i] = getVolGuidMethod.Invoke(groupObjects[i], null);
                }

                ConstructorInfo groupParamPathCtor = (groupParamPathType != null && volGuids[0] != null)
                    ? groupParamPathType.GetConstructor(new[] { groupType, volGuids[0].GetType() })
                    : null;

                if (addExposedMethod != null && groupParamPathCtor != null)
                {
                    for (int i = 0; i < ExpectedParams.Length; i++)
                    {
                        object paramPath = groupParamPathCtor.Invoke(new[] { groupObjects[i], volGuids[i] });
                        addExposedMethod.Invoke(controller, new[] { paramPath });
                    }
                }

                Array exposedArray = BuildNamedExposedParametersArray(controller, exposedProp, exposedType, expGuidField, expNameField, volGuids);
                exposedProp.SetValue(controller, exposedArray);
                onChangedExposedMethod?.Invoke(controller, null);

                if (controller is UnityEngine.Object unityObj)
                {
                    EditorUtility.SetDirty(unityObj);
                }
                if (startSnapshot is UnityEngine.Object snapObj)
                {
                    EditorUtility.SetDirty(snapObj);
                }
                for (int i = 0; i < groupObjects.Length; i++)
                {
                    if (groupObjects[i] is UnityEngine.Object grpObj)
                    {
                        EditorUtility.SetDirty(grpObj);
                    }
                }

                onSubAssetChanged?.Invoke(controller, null);
                AssetDatabase.SaveAssets();
                AssetDatabase.ImportAsset(MixerAssetPath, ImportAssetOptions.ForceSynchronousImport);

                AudioMixer verified = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerAssetPath);
                bool ok = IsMixerFullyCompiled(verified, out string failReason);
                if (ok && logOnSuccess)
                {
                    string modeNote = IsEditingTargetSnapshot()
                        ? "Edit Mode(GetFloat + Controller GUID/View 바인딩)"
                        : "Play Mode(GetFloat + SetFloat)";
                    Debug.Log($"[ScotomaAudioMixerTools] ScotomaAudioMixer.mixer 5버스(Master/Ambience/SFX/UI/Bio) 및 5개 노출 파라미터 컴파일 검증 완료 [{modeNote}].");
                }
                else if (!ok)
                {
                    Debug.LogError($"[ScotomaAudioMixerTools] ScotomaAudioMixer.mixer 컴파일 후 검증 실패: {failReason}");
                    RestoreOrCleanupOnFailure(fullMixerPath, fullMetaPath, backupMixerBytes, backupMetaBytes);
                }
                return ok;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[ScotomaAudioMixerTools] AudioMixer 컴파일 중 예외 발생: {ex}");
                RestoreOrCleanupOnFailure(fullMixerPath, fullMetaPath, backupMixerBytes, backupMetaBytes);
                return false;
            }
        }

        private static Array BuildNamedExposedParametersArray(
            object controller,
            PropertyInfo exposedProp,
            Type exposedType,
            FieldInfo expGuidField,
            FieldInfo expNameField,
            object[] volGuids)
        {
            Array currentExposed = exposedProp.GetValue(controller) as Array;
            if (currentExposed != null && currentExposed.Length == ExpectedParams.Length)
            {
                int renamedCount = 0;
                for (int idx = 0; idx < currentExposed.Length; idx++)
                {
                    object entry = currentExposed.GetValue(idx);
                    object entryGuid = expGuidField.GetValue(entry);
                    for (int i = 0; i < ExpectedParams.Length; i++)
                    {
                        if (Equals(entryGuid, volGuids[i]))
                        {
                            expNameField.SetValue(entry, ExpectedParams[i]);
                            currentExposed.SetValue(entry, idx);
                            renamedCount++;
                            break;
                        }
                    }
                }

                if (renamedCount == ExpectedParams.Length)
                {
                    return currentExposed;
                }
            }

            Array fallbackArray = Array.CreateInstance(exposedType, ExpectedParams.Length);
            for (int i = 0; i < ExpectedParams.Length; i++)
            {
                object entry = Activator.CreateInstance(exposedType);
                expGuidField.SetValue(entry, volGuids[i]);
                expNameField.SetValue(entry, ExpectedParams[i]);
                fallbackArray.SetValue(entry, i);
            }
            return fallbackArray;
        }

        private static void EnsureGroupViewsSafe(
            object controller,
            object[] groupObjects,
            PropertyInfo viewsProp,
            PropertyInfo currentViewIndexProp,
            Type viewType,
            PropertyInfo groupIdProp,
            MethodInfo addViewMethod,
            MethodInfo sanitizeViewsMethod)
        {
            if (viewsProp != null && currentViewIndexProp != null && viewType != null && groupIdProp != null)
            {
                FieldInfo viewGuidsField = viewType.GetField("guids", InstanceAny);
                FieldInfo viewNameField = viewType.GetField("name", InstanceAny);
                if (viewGuidsField != null && viewNameField != null)
                {
                    Array currentViews = viewsProp.GetValue(controller) as Array;
                    if (currentViews == null || currentViews.Length == 0)
                    {
                        Array guidArray = BuildAllGroupGuidsArray(groupObjects, groupIdProp);
                        object defaultView = Activator.CreateInstance(viewType);
                        viewNameField.SetValue(defaultView, "View");
                        viewGuidsField.SetValue(defaultView, guidArray);

                        Array newViews = Array.CreateInstance(viewType, 1);
                        newViews.SetValue(defaultView, 0);
                        viewsProp.SetValue(controller, newViews);
                        currentViewIndexProp.SetValue(controller, 0);
                    }
                    else
                    {
                        int viewIdx = (int)currentViewIndexProp.GetValue(controller);
                        if (viewIdx < 0 || viewIdx >= currentViews.Length)
                        {
                            viewIdx = 0;
                            currentViewIndexProp.SetValue(controller, viewIdx);
                        }

                        object activeView = currentViews.GetValue(viewIdx);
                        Array existingGuids = viewGuidsField.GetValue(activeView) as Array;
                        if (existingGuids == null)
                        {
                            viewGuidsField.SetValue(activeView, BuildAllGroupGuidsArray(groupObjects, groupIdProp));
                            currentViews.SetValue(activeView, viewIdx);
                            viewsProp.SetValue(controller, currentViews);
                        }
                        else if (addViewMethod != null && viewIdx >= 0 && viewIdx < currentViews.Length)
                        {
                            for (int i = 1; i < groupObjects.Length; i++)
                            {
                                object childGuid = groupIdProp.GetValue(groupObjects[i]);
                                bool alreadyPresent = false;
                                for (int k = 0; k < existingGuids.Length; k++)
                                {
                                    if (Equals(existingGuids.GetValue(k), childGuid))
                                    {
                                        alreadyPresent = true;
                                        break;
                                    }
                                }

                                if (!alreadyPresent)
                                {
                                    addViewMethod.Invoke(controller, new object[] { groupObjects[i] });
                                }
                            }
                        }
                    }
                }
            }

            sanitizeViewsMethod?.Invoke(controller, null);
        }

        private static Array BuildAllGroupGuidsArray(object[] groupObjects, PropertyInfo groupIdProp)
        {
            Array guidArray = Array.CreateInstance(groupIdProp.PropertyType, groupObjects.Length);
            for (int i = 0; i < groupObjects.Length; i++)
            {
                guidArray.SetValue(groupIdProp.GetValue(groupObjects[i]), i);
            }
            return guidArray;
        }

        private static void RestoreOrCleanupOnFailure(string fullMixerPath, string fullMetaPath, byte[] backupMixerBytes, byte[] backupMetaBytes)
        {
            try
            {
                if (backupMixerBytes != null)
                {
                    File.WriteAllBytes(fullMixerPath, backupMixerBytes);
                    if (backupMetaBytes != null)
                    {
                        File.WriteAllBytes(fullMetaPath, backupMetaBytes);
                    }
                    AssetDatabase.ImportAsset(MixerAssetPath, ImportAssetOptions.ForceSynchronousImport);
                }
                else if (AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerAssetPath) != null)
                {
                    AssetDatabase.DeleteAsset(MixerAssetPath);
                }
            }
            catch (Exception restoreEx)
            {
                Debug.LogWarning($"[ScotomaAudioMixerTools] 실패 후 AudioMixer 복구/정리 실패: {restoreEx.Message}");
            }
        }
    }
}
