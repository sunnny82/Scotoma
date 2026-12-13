using UnityEngine;

namespace Scotoma.Monster
{
    /// <summary>
    /// 포획 연출 전용 카메라. Patient207 머리뼈를 따라 실제 얼굴을 중앙에 고정하고
    /// 플레이어의 일반 카메라 설정은 연출이 끝나면 복원한다.
    /// </summary>
    public sealed class MonsterCaptureFraming
    {
        // Patient207 리그의 머리 로컬 좌표. 실제 머리 스킨 정점 범위를 샘플링해 측정했다.
        private const string HeadPath = "Armature/Hips/Spine/Chest/UpperChest/Neck/Head";
        private static readonly Vector3 HeadFaceCenter = new Vector3(-0.0148f, 0.0493f, -0.0134f);
        private static readonly Vector3 HeadFaceForward = new Vector3(-0.5301f, 0.5723f, -0.6257f);
        private const float ReferenceHeadScale = 2.08f;
        public const float CloseDistance = 0.33f;
        public const float CloseFieldOfView = 48f;

        private readonly Camera camera;
        private readonly Transform monster;
        private readonly Transform head;
        private readonly Vector3 originalLocalPosition;
        private readonly Quaternion originalLocalRotation;
        private readonly Vector3 startPosition;
        private readonly Quaternion startRotation;
        private readonly float originalFov;
        private readonly float originalNearClip;
        private readonly int originalCullingMask;
        private readonly float approachSeconds;
        private bool restored;

        internal float ApproachSeconds => approachSeconds;

        public MonsterCaptureFraming(Camera camera, Transform monster, float duration, bool reduceMotion)
        {
            this.camera = camera;
            this.monster = monster;
            Animator animator = monster != null ? monster.GetComponentInChildren<Animator>(true) : null;
            head = animator != null ? animator.transform.Find(HeadPath) : null;
            originalLocalPosition = camera.transform.localPosition;
            originalLocalRotation = camera.transform.localRotation;
            startPosition = camera.transform.position;
            startRotation = camera.transform.rotation;
            originalFov = camera.fieldOfView;
            originalNearClip = camera.nearClipPlane;
            originalCullingMask = camera.cullingMask;
            approachSeconds = Mathf.Max(0.1f, Mathf.Min(reduceMotion ? 0.48f : 0.34f, duration * 0.25f));
            camera.nearClipPlane = Mathf.Min(originalNearClip, 0.03f);
            int viewmodelLayer = LayerMask.NameToLayer("Viewmodel");
            if (viewmodelLayer >= 0) camera.cullingMask &= ~(1 << viewmodelLayer);
        }

        public bool TryGetFacePose(out Vector3 face, out Vector3 front, out float scale)
        {
            if (head != null)
            {
                face = head.TransformPoint(HeadFaceCenter);
                front = head.TransformDirection(HeadFaceForward).normalized;
                scale = Mathf.Max(0.1f, Mathf.Abs(head.lossyScale.y) / ReferenceHeadScale);
                return true;
            }

            if (monster != null)
            {
                // 다른 리그를 사용하더라도 포획 연출이 실패하지 않도록 몸통 기준 폴백.
                face = monster.position + Vector3.up * 1.78f + monster.forward * 0.10f;
                front = monster.forward;
                scale = 1f;
                return true;
            }

            face = Vector3.zero;
            front = Vector3.forward;
            scale = 1f;
            return false;
        }

        public void Apply(float elapsed)
        {
            if (restored || camera == null || !TryGetFacePose(out Vector3 face, out Vector3 front, out float scale)) return;

            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / approachSeconds));
            float aim = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / Mathf.Min(approachSeconds, 0.16f)));
            // 실제 머리 방향에서 고개 숙임까지 반영한다. 카메라 롤은 주지 않아 얼굴이 안정적으로 보인다.
            float aspectFactor = Mathf.Max(1f, 0.8f / Mathf.Max(0.1f, camera.aspect));
            Vector3 closePosition = face + front * (CloseDistance * scale * aspectFactor);
            Transform view = camera.transform;
            view.position = Vector3.Lerp(startPosition, closePosition, t);
            Vector3 toFace = face - view.position;
            if (toFace.sqrMagnitude > 0.0001f)
            {
                Quaternion faceRotation = Quaternion.LookRotation(toFace, Vector3.up);
                view.rotation = Quaternion.Slerp(startRotation, faceRotation, aim);
            }
            camera.fieldOfView = Mathf.Lerp(originalFov, CloseFieldOfView, t);
        }

        public void Restore()
        {
            if (restored) return;
            restored = true;
            if (camera == null) return;
            camera.transform.SetLocalPositionAndRotation(originalLocalPosition, originalLocalRotation);
            camera.fieldOfView = originalFov;
            camera.nearClipPlane = originalNearClip;
            camera.cullingMask = originalCullingMask;
        }
    }
}
