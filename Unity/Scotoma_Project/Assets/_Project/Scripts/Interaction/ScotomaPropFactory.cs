using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Scotoma.Core;

namespace Scotoma.Interaction
{
    /// <summary>
    /// 공포 게임 톤에 맞지 않는 네온 프리미티브(큐브/캡슐)를 대체해
    /// 실제 인쇄 텍스처·마모 질감·다중 파트 PBR 지오메트리를 갖춘 현실적 호러 소품을 생성하는 팩토리.
    /// (보안 키카드·마스터 패스, 물리 열쇠, 임상 괴사 주사기, 1F 정문 생체 출입 패드, 산업용 차단바, 지하실 철문)
    /// </summary>
    public static class ScotomaPropFactory
    {
        private static Shader cachedLitShader;

        /// <summary>
        /// 직렬화 레지스트리(ScotomaShaderRegistry)에서 URP Lit 셰이더를 해석해 런타임 Shader.Find 의존을 제거합니다(G4-07).
        /// </summary>
        public static Shader ResolveLitShader()
        {
            if (cachedLitShader == null)
            {
                cachedLitShader = ScotomaShaderRegistry.ResolveLitShader();
            }
            return cachedLitShader;
        }

        private static Material CreateLitMaterial(
            string name,
            Color baseColor,
            float metallic,
            float smoothness,
            Color emission,
            Texture2D baseMap,
            List<UnityEngine.Object> disposables)
        {
            bool useEmission = emission.maxColorComponent > 0.001f;
            Material mat = ScotomaShaderRegistry.CreateLitMaterialInstance(name, useEmission);
            mat.SetColor("_BaseColor", baseColor);
            if (baseMap != null && mat.HasProperty("_BaseMap"))
            {
                mat.SetTexture("_BaseMap", baseMap);
            }
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (useEmission)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission);
            }
            disposables?.Add(mat);
            return mat;
        }

        private static GameObject AddVisualPart(
            Transform parent,
            PrimitiveType primitive,
            string name,
            Vector3 localPos,
            Vector3 localScale,
            Quaternion localRot,
            Material mat,
            bool removeCollider = true)
        {
            GameObject go = GameObject.CreatePrimitive(primitive);
            go.name = name;
            if (removeCollider)
            {
                Collider col = go.GetComponent<Collider>();
                if (col != null) UnityEngine.Object.Destroy(col);
            }

            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;

            if (mat != null && go.TryGetComponent<Renderer>(out Renderer r))
            {
                r.sharedMaterial = mat;
            }
            return go;
        }

        /// <summary>
        /// 실제 연구소 출입증 스타일(인쇄 전면 텍스처·보안 등급 띠·사진 실루엣·바코드·클립)의 키카드/마스터 패스를 생성합니다.
        /// </summary>
        public static GameObject CreateSecurityKeycardObject(
            string objectName,
            Vector3 worldPos,
            KeycardRole role,
            List<UnityEngine.Object> disposables)
        {
            GameObject root = new GameObject(objectName);
            root.transform.position = worldPos;
            root.transform.rotation = Quaternion.Euler(0.0f, 18.0f, 0.0f);

            BoxCollider pickCol = root.AddComponent<BoxCollider>();
            pickCol.isTrigger = true;
            pickCol.center = new Vector3(0.0f, 0.025f, 0.0f);
            pickCol.size = new Vector3(0.24f, 0.09f, 0.18f);

            Color stripeColor;
            int tierBars;
            switch (role)
            {
                case KeycardRole.Floor2_ToElevator3F:
                    stripeColor = new Color(0.20f, 0.44f, 0.34f);
                    tierBars = 2;
                    break;
                case KeycardRole.Floor3_ToElevator4F:
                    stripeColor = new Color(0.18f, 0.42f, 0.50f);
                    tierBars = 3;
                    break;
                case KeycardRole.Floor4_MainEntrancePass:
                    stripeColor = new Color(0.62f, 0.14f, 0.12f);
                    tierBars = 4;
                    break;
                default:
                    stripeColor = new Color(0.22f, 0.48f, 0.52f);
                    tierBars = 1;
                    break;
            }

            Texture2D cardTex = CreatePrintedKeycardTexture(stripeColor, tierBars);
            disposables?.Add(cardTex);

            Material cardMat = CreateLitMaterial("Runtime_M_IDCard_" + role, Color.white, 0.08f, 0.48f, Color.black, cardTex, disposables);
            Material clipMat = CreateLitMaterial("Runtime_M_IDClip", new Color(0.16f, 0.17f, 0.18f), 0.78f, 0.45f, Color.black, null, disposables);
            Material lanyardMat = CreateLitMaterial("Runtime_M_Lanyard", new Color(0.12f, 0.14f, 0.15f), 0.05f, 0.12f, Color.black, null, disposables);

            // 라미네이팅 PVC 카드 본체 (11.6cm x 7.6cm x 0.35cm)
            AddVisualPart(root.transform, PrimitiveType.Cube, "PVC_CardBody", new Vector3(0.0f, 0.004f, 0.0f), new Vector3(0.125f, 0.004f, 0.082f), Quaternion.identity, cardMat);
            // 상단 메탈 클립 & 링
            AddVisualPart(root.transform, PrimitiveType.Cube, "Clip_Clamp", new Vector3(0.0f, 0.007f, 0.045f), new Vector3(0.022f, 0.006f, 0.014f), Quaternion.identity, clipMat);
            AddVisualPart(root.transform, PrimitiveType.Cylinder, "Clip_Ring", new Vector3(0.0f, 0.006f, 0.056f), new Vector3(0.014f, 0.002f, 0.014f), Quaternion.identity, clipMat);
            // 접힌 패브릭 목걸이 줄 끝단
            AddVisualPart(root.transform, PrimitiveType.Cube, "Lanyard_Tail", new Vector3(0.026f, 0.004f, 0.084f), new Vector3(0.016f, 0.003f, 0.055f), Quaternion.Euler(0.0f, 24.0f, 0.0f), lanyardMat);

            // 어둠 속 손전등/미세 시인성용 극미세 반사등 (네온 발광 아님)
            AddSubtleGlintLight(root.transform, new Color(0.95f, 0.92f, 0.84f), 0.30f, 0.55f);
            return root;
        }

        /// <summary>
        /// 지하실 입구(강철/적갈 태그) 및 옥상 헬기장(황동/금빛 태그)용 실제 물리 열쇠 소품을 생성합니다.
        /// </summary>
        public static GameObject CreateMechanicalKeyObject(
            string objectName,
            Vector3 worldPos,
            bool isBrassRooftopKey,
            List<UnityEngine.Object> disposables)
        {
            GameObject root = new GameObject(objectName);
            root.transform.position = worldPos;
            root.transform.rotation = Quaternion.Euler(0.0f, -26.0f, 0.0f);

            BoxCollider pickCol = root.AddComponent<BoxCollider>();
            pickCol.isTrigger = true;
            pickCol.center = new Vector3(0.0f, 0.03f, 0.0f);
            pickCol.size = new Vector3(0.24f, 0.10f, 0.18f);

            Color metalBase = isBrassRooftopKey ? new Color(0.68f, 0.56f, 0.28f) : new Color(0.56f, 0.59f, 0.61f);
            Color tagBase = isBrassRooftopKey ? new Color(0.72f, 0.52f, 0.16f) : new Color(0.56f, 0.18f, 0.14f);

            Material metalMat = CreateLitMaterial("Runtime_M_KeyMetal", metalBase, 0.86f, 0.52f, Color.black, null, disposables);
            Material tagMat = CreateLitMaterial("Runtime_M_KeyTag", tagBase, 0.08f, 0.26f, Color.black, null, disposables);

            // 열쇠 손잡이(Bow) + 목(Collar) + 축(Shaft) + 톱니(Bitting Teeth)
            AddVisualPart(root.transform, PrimitiveType.Cylinder, "Key_Bow", new Vector3(-0.042f, 0.008f, 0.0f), new Vector3(0.036f, 0.004f, 0.032f), Quaternion.identity, metalMat);
            AddVisualPart(root.transform, PrimitiveType.Cube, "Key_Collar", new Vector3(-0.020f, 0.008f, 0.0f), new Vector3(0.012f, 0.007f, 0.014f), Quaternion.identity, metalMat);
            AddVisualPart(root.transform, PrimitiveType.Cube, "Key_Shaft", new Vector3(0.020f, 0.008f, 0.0f), new Vector3(0.072f, 0.005f, 0.009f), Quaternion.identity, metalMat);
            AddVisualPart(root.transform, PrimitiveType.Cube, "Key_Tooth_1", new Vector3(0.030f, 0.008f, -0.010f), new Vector3(0.008f, 0.005f, 0.014f), Quaternion.identity, metalMat);
            AddVisualPart(root.transform, PrimitiveType.Cube, "Key_Tooth_2", new Vector3(0.042f, 0.008f, -0.012f), new Vector3(0.007f, 0.005f, 0.018f), Quaternion.identity, metalMat);
            AddVisualPart(root.transform, PrimitiveType.Cube, "Key_Tooth_3", new Vector3(0.052f, 0.008f, -0.009f), new Vector3(0.008f, 0.005f, 0.012f), Quaternion.identity, metalMat);

            // 시설 관리용 라벨 태그
            AddVisualPart(root.transform, PrimitiveType.Cylinder, "Key_Ring", new Vector3(-0.064f, 0.007f, 0.006f), new Vector3(0.018f, 0.002f, 0.018f), Quaternion.identity, metalMat);
            AddVisualPart(root.transform, PrimitiveType.Cube, "Key_FacilityTag", new Vector3(-0.098f, 0.006f, 0.018f), new Vector3(0.054f, 0.005f, 0.028f), Quaternion.Euler(0.0f, -18.0f, 0.0f), tagMat);

            AddSubtleGlintLight(root.transform, isBrassRooftopKey ? new Color(1.0f, 0.88f, 0.56f) : new Color(0.96f, 0.78f, 0.62f), 0.42f, 0.72f);
            return root;
        }

        /// <summary>
        /// 형광 초록 캡슐을 대체하는 임상 유리·스테인리스 NC-7 괴사 약물 주사기 소품을 생성합니다.
        /// 씬에 기존 CC BY 3D 주사기(Prepared_Syringe_01)가 있으면 원본 메시를 그대로 활용합니다.
        /// </summary>
        public static GameObject CreateClinicalSyringeObject(
            string objectName,
            Vector3 worldPos,
            GameObject existingSceneSyringe,
            List<UnityEngine.Object> disposables,
            out Light subtleGlintLight)
        {
            GameObject root = new GameObject(objectName);
            root.transform.position = worldPos + Vector3.up * 0.015f;
            root.transform.rotation = Quaternion.Euler(0.0f, 32.0f, 0.0f);

            BoxCollider pickCol = root.AddComponent<BoxCollider>();
            pickCol.isTrigger = true;
            pickCol.center = new Vector3(0.0f, 0.03f, 0.0f);
            pickCol.size = new Vector3(0.26f, 0.10f, 0.14f);

            if (existingSceneSyringe != null)
            {
                // 3F에 배치된 실제 3D Syringe.prefab 인스턴스를 픽업 루트 하위로 편입하고 실물 Bounds에 콜라이더를 정합
                existingSceneSyringe.transform.SetParent(root.transform, true);
                FitBoxColliderToVisualBounds(root.transform, pickCol, new Vector3(0.22f, 0.10f, 0.14f));
            }
            else
            {
                Material glassMat = CreateLitMaterial("Runtime_M_SyringeGlass", new Color(0.76f, 0.82f, 0.80f), 0.10f, 0.86f, Color.black, null, disposables);
                Material serumMat = CreateLitMaterial("Runtime_M_SyringeNC7Serum", new Color(0.14f, 0.44f, 0.28f), 0.05f, 0.65f, new Color(0.04f, 0.18f, 0.10f), null, disposables);
                Material steelMat = CreateLitMaterial("Runtime_M_SyringeSteel", new Color(0.74f, 0.77f, 0.79f), 0.90f, 0.72f, Color.black, null, disposables);
                Material rubberMat = CreateLitMaterial("Runtime_M_SyringeRubber", new Color(0.10f, 0.11f, 0.12f), 0.05f, 0.18f, Color.black, null, disposables);

                Quaternion horiz = Quaternion.Euler(0.0f, 0.0f, 90.0f);
                // 외측 실린더 배럴 & 내부 NC-7 괴사 용액
                AddVisualPart(root.transform, PrimitiveType.Cylinder, "Syringe_Barrel", new Vector3(0.0f, 0.016f, 0.0f), new Vector3(0.022f, 0.058f, 0.022f), horiz, glassMat);
                AddVisualPart(root.transform, PrimitiveType.Cylinder, "Syringe_Serum", new Vector3(0.012f, 0.016f, 0.0f), new Vector3(0.016f, 0.040f, 0.016f), horiz, serumMat);
                AddVisualPart(root.transform, PrimitiveType.Cylinder, "Syringe_Stopper", new Vector3(-0.026f, 0.016f, 0.0f), new Vector3(0.018f, 0.008f, 0.018f), horiz, rubberMat);
                // 손잡이 플랜지 & 플런저 로드
                AddVisualPart(root.transform, PrimitiveType.Cube, "Syringe_Flange", new Vector3(-0.058f, 0.016f, 0.0f), new Vector3(0.005f, 0.036f, 0.032f), Quaternion.identity, steelMat);
                AddVisualPart(root.transform, PrimitiveType.Cylinder, "Syringe_PlungerRod", new Vector3(-0.082f, 0.016f, 0.0f), new Vector3(0.007f, 0.028f, 0.007f), horiz, steelMat);
                AddVisualPart(root.transform, PrimitiveType.Cylinder, "Syringe_ThumbCap", new Vector3(-0.110f, 0.016f, 0.0f), new Vector3(0.022f, 0.004f, 0.022f), horiz, steelMat);
                // 스테인리스 허브 & 바늘
                AddVisualPart(root.transform, PrimitiveType.Cylinder, "Syringe_Hub", new Vector3(0.064f, 0.016f, 0.0f), new Vector3(0.012f, 0.010f, 0.012f), horiz, steelMat);
                AddVisualPart(root.transform, PrimitiveType.Cylinder, "Syringe_Needle", new Vector3(0.095f, 0.016f, 0.0f), new Vector3(0.003f, 0.024f, 0.003f), horiz, steelMat);
            }

            subtleGlintLight = AddSubtleGlintLight(root.transform, new Color(0.55f, 0.92f, 0.68f), 0.45f, 0.85f);
            return root;
        }

        private static void FitBoxColliderToVisualBounds(Transform root, BoxCollider col, Vector3 minSize)
        {
            if (root == null || col == null) return;
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(false);
            bool hasBounds = false;
            Bounds worldBounds = default;
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null || !renderers[i].enabled) continue;
                if (!hasBounds)
                {
                    worldBounds = renderers[i].bounds;
                    hasBounds = true;
                }
                else
                {
                    worldBounds.Encapsulate(renderers[i].bounds);
                }
            }
            if (!hasBounds) return;

            Vector3 localCenter = root.InverseTransformPoint(worldBounds.center);
            Vector3 worldSize = worldBounds.size;
            Vector3 lossy = root.lossyScale;
            Vector3 localSize = new Vector3(
                Mathf.Max(minSize.x, worldSize.x / Mathf.Max(0.001f, Mathf.Abs(lossy.x)) + 0.06f),
                Mathf.Max(minSize.y, worldSize.y / Mathf.Max(0.001f, Mathf.Abs(lossy.y)) + 0.06f),
                Mathf.Max(minSize.z, worldSize.z / Mathf.Max(0.001f, Mathf.Abs(lossy.z)) + 0.06f));
            col.center = localCenter;
            col.size = localSize;
        }

        /// <summary>
        /// 1층 정문 우측 바닥 고정형 생체·카드 출입 패드(스탠드형 보안 리더기 단말)를 생성합니다 (#5).
        /// </summary>
        public static GameObject CreateMainEntranceReaderPad(
            Transform parent,
            Vector3 floorWorldPos,
            Quaternion worldRot,
            List<UnityEngine.Object> disposables,
            out Light statusLed,
            out Material screenMat)
        {
            GameObject root = new GameObject("Runtime_MainEntrance_CardReaderPad");
            if (parent != null) root.transform.SetParent(parent, false);
            root.transform.position = floorWorldPos;
            root.transform.rotation = worldRot;

            BoxCollider col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0.0f, 0.72f, 0.0f);
            col.size = new Vector3(0.32f, 1.44f, 0.24f);

            Texture2D screenTex = CreateReaderScreenTexture();
            disposables?.Add(screenTex);

            Material steelMat = CreateLitMaterial("Runtime_M_ReaderSteel", new Color(0.14f, 0.16f, 0.17f), 0.78f, 0.38f, Color.black, null, disposables);
            Material darkFaceMat = CreateLitMaterial("Runtime_M_ReaderFace", new Color(0.06f, 0.07f, 0.08f), 0.25f, 0.55f, Color.black, null, disposables);
            screenMat = CreateLitMaterial("Runtime_M_ReaderScreen", new Color(0.95f, 0.95f, 0.95f), 0.05f, 0.75f, new Color(0.55f, 0.12f, 0.10f), screenTex, disposables);
            Material slotMat = CreateLitMaterial("Runtime_M_ReaderSlot", new Color(0.03f, 0.03f, 0.035f), 0.4f, 0.2f, Color.black, null, disposables);

            // 바닥 앵커 플레이트 + 기둥 + 상단 경사 리더기 헤드
            AddVisualPart(root.transform, PrimitiveType.Cube, "BasePlate", new Vector3(0.0f, 0.02f, 0.0f), new Vector3(0.30f, 0.04f, 0.26f), Quaternion.identity, steelMat);
            AddVisualPart(root.transform, PrimitiveType.Cube, "PedestalPost", new Vector3(0.0f, 0.58f, -0.02f), new Vector3(0.11f, 1.12f, 0.10f), Quaternion.identity, steelMat);
            AddVisualPart(root.transform, PrimitiveType.Cube, "ReaderHousing", new Vector3(0.0f, 1.24f, 0.01f), new Vector3(0.24f, 0.34f, 0.10f), Quaternion.Euler(-10.0f, 0.0f, 0.0f), steelMat);
            AddVisualPart(root.transform, PrimitiveType.Cube, "ReaderBezel", new Vector3(0.0f, 1.24f, 0.056f), new Vector3(0.20f, 0.30f, 0.018f), Quaternion.Euler(-10.0f, 0.0f, 0.0f), darkFaceMat);
            // 생체 스캔 디스플레이 + RFID 카드 터치 패드 + 상태 LED 바
            AddVisualPart(root.transform, PrimitiveType.Cube, "BiometricScreen", new Vector3(0.0f, 1.30f, 0.068f), new Vector3(0.16f, 0.11f, 0.006f), Quaternion.Euler(-10.0f, 0.0f, 0.0f), screenMat);
            AddVisualPart(root.transform, PrimitiveType.Cube, "CardTapZone", new Vector3(0.0f, 1.17f, 0.046f), new Vector3(0.15f, 0.08f, 0.010f), Quaternion.Euler(-10.0f, 0.0f, 0.0f), slotMat);
            AddVisualPart(root.transform, PrimitiveType.Cube, "StatusLedBar", new Vector3(0.0f, 1.375f, 0.080f), new Vector3(0.14f, 0.014f, 0.008f), Quaternion.Euler(-10.0f, 0.0f, 0.0f), screenMat);

            GameObject ledObj = new GameObject("MainEntrance_Reader_LED");
            ledObj.transform.SetParent(root.transform, false);
            ledObj.transform.localPosition = new Vector3(0.0f, 1.36f, 0.16f);
            statusLed = ledObj.AddComponent<Light>();
            statusLed.type = LightType.Point;
            statusLed.range = 1.65f;
            statusLed.intensity = 1.15f;
            statusLed.color = new Color(0.95f, 0.16f, 0.12f);
            statusLed.shadows = LightShadows.None;

            return root;
        }

        /// <summary>
        /// 빨간 네온 큐브를 대체하는 산업용 경고 스트라이프 보안 차단바를 생성합니다 (#3).
        /// </summary>
        public static Transform CreateIndustrialGateBarrier(
            Transform parent,
            Vector3 worldPos,
            List<UnityEngine.Object> disposables,
            out Material statusStripMat)
        {
            GameObject root = new GameObject("Runtime_StaffGate_SecurityBarrier");
            if (parent != null) root.transform.SetParent(parent, false);
            root.transform.position = worldPos;

            Texture2D hazardTex = CreateHazardStripeTexture();
            disposables?.Add(hazardTex);

            Material barMat = CreateLitMaterial("Runtime_M_GateBarrierMetal", Color.white, 0.55f, 0.36f, Color.black, hazardTex, disposables);
            statusStripMat = CreateLitMaterial("Runtime_M_GateStatusStrip", new Color(0.18f, 0.18f, 0.18f), 0.2f, 0.5f, new Color(0.75f, 0.10f, 0.08f), null, disposables);

            AddVisualPart(root.transform, PrimitiveType.Cube, "HazardArm", Vector3.zero, new Vector3(1.0f, 0.095f, 0.065f), Quaternion.identity, barMat);
            AddVisualPart(root.transform, PrimitiveType.Cube, "LedStripTop", new Vector3(0.0f, 0.052f, 0.0f), new Vector3(0.94f, 0.014f, 0.025f), Quaternion.identity, statusStripMat);

            root.transform.localScale = new Vector3(0.01f, 1.0f, 1.0f);
            root.SetActive(false);
            return root.transform;
        }

        /// <summary>
        /// 1층 로비 서쪽 지하실 입구에 배치되는 물리 자물쇠 잠금 강철 문 및 문 앞 안내 메모를 생성합니다 (#10).
        /// </summary>
        public static GameObject CreateBasementLockedDoor(
            Transform parent,
            Vector3 hingeWorldPos,
            List<UnityEngine.Object> disposables,
            out Transform doorPivot,
            out BoxCollider doorCollider)
        {
            GameObject root = new GameObject("Runtime_BasementEntrance_Door");
            if (parent != null) root.transform.SetParent(parent, false);
            root.transform.position = hingeWorldPos;
            doorPivot = root.transform;

            Material steelDoorMat = CreateLitMaterial("Runtime_M_BasementDoorSteel", new Color(0.20f, 0.23f, 0.24f), 0.72f, 0.30f, Color.black, null, disposables);
            Material trimMat = CreateLitMaterial("Runtime_M_BasementDoorTrim", new Color(0.11f, 0.13f, 0.14f), 0.80f, 0.35f, Color.black, null, disposables);
            Material brassLockMat = CreateLitMaterial("Runtime_M_BasementDoorLock", new Color(0.68f, 0.56f, 0.28f), 0.88f, 0.55f, Color.black, null, disposables);
            Material memoPaperMat = CreateLitMaterial("Runtime_M_BasementDoorMemo", new Color(0.84f, 0.78f, 0.58f), 0.0f, 0.12f, Color.black, null, disposables);

            // 경첩(Z=13.32)에서 북쪽(+Z, 폭 1.16m)으로 닫힌 강철 문짝
            GameObject leaf = AddVisualPart(doorPivot, PrimitiveType.Cube, "SteelDoorLeaf", new Vector3(0.0f, 1.11f, 0.58f), new Vector3(0.055f, 2.22f, 1.16f), Quaternion.identity, steelDoorMat, false);
            doorCollider = leaf.GetComponent<BoxCollider>();

            // 하단 보강 킥플레이트 & 중앙 보강 띠
            AddVisualPart(doorPivot, PrimitiveType.Cube, "KickPlate", new Vector3(0.0f, 0.18f, 0.58f), new Vector3(0.068f, 0.32f, 1.12f), Quaternion.identity, trimMat);
            AddVisualPart(doorPivot, PrimitiveType.Cube, "CenterBar", new Vector3(0.0f, 1.08f, 0.58f), new Vector3(0.066f, 0.07f, 1.12f), Quaternion.identity, trimMat);
            // 황동 자물쇠 플레이트 & 레버 손잡이 (로비 쪽 +X 면)
            AddVisualPart(doorPivot, PrimitiveType.Cube, "LockEscutcheon", new Vector3(0.036f, 1.02f, 1.00f), new Vector3(0.018f, 0.20f, 0.065f), Quaternion.identity, brassLockMat);
            AddVisualPart(doorPivot, PrimitiveType.Cube, "DoorHandle", new Vector3(0.066f, 1.05f, 0.94f), new Vector3(0.030f, 0.032f, 0.14f), Quaternion.identity, brassLockMat);
            // 문 앞 눈높이 노란 관리인 메모지 (상점 열쇠 위치 시각적 힌트)
            AddVisualPart(doorPivot, PrimitiveType.Cube, "TapedNote_ShopHint", new Vector3(0.034f, 1.48f, 0.62f), new Vector3(0.004f, 0.18f, 0.14f), Quaternion.Euler(4.0f, 0.0f, 0.0f), memoPaperMat);

            return root;
        }

        private static Light AddSubtleGlintLight(Transform parent, Color color, float intensity, float range)
        {
            GameObject go = new GameObject("Prop_SubtleGlint");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0.0f, 0.14f, 0.0f);
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            return l;
        }

        private static Texture2D CreatePrintedKeycardTexture(Color stripeColor, int tierBars)
        {
            const int w = 256;
            const int h = 160;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "Runtime_IDCard_Tex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            Color32[] px = new Color32[w * h];
            Color32 stripe32 = stripeColor;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float wear = (((x * 37 + y * 91) ^ (x * y)) & 255) / 255.0f * 0.05f;
                    float r = 0.78f - wear;
                    float g = 0.76f - wear;
                    float b = 0.71f - wear;

                    // 상단 보안 등급 헤더 띠
                    if (y >= h - 36)
                    {
                        r = stripe32.r / 255.0f - wear * 0.6f;
                        g = stripe32.g / 255.0f - wear * 0.6f;
                        b = stripe32.b / 255.0f - wear * 0.6f;
                    }
                    // 좌측 신원 사진 프레임 + 인물 실루엣
                    else if (x >= 18 && x <= 84 && y >= 42 && y <= 112)
                    {
                        r = 0.24f; g = 0.27f; b = 0.29f;
                        float dx = x - 51.0f;
                        float dyHead = y - 88.0f;
                        float dyBody = y - 50.0f;
                        if (dx * dx + dyHead * dyHead < 180.0f || (Mathf.Abs(dx) < 22.0f && dyBody < 18.0f && dyBody > -10.0f))
                        {
                            r = 0.11f; g = 0.13f; b = 0.14f;
                        }
                    }
                    // 우측 텍스트 라인 모사
                    else if (x >= 100 && x <= 232 && (y == 104 || y == 103 || y == 88 || y == 87 || y == 72 || y == 71))
                    {
                        r = 0.18f; g = 0.19f; b = 0.19f;
                    }
                    // 우측 보안 등급 마커 블록
                    else if (y >= 46 && y <= 58 && x >= 100 && x < 100 + tierBars * 24 && ((x - 100) % 24) < 18)
                    {
                        r = stripe32.r / 255.0f;
                        g = stripe32.g / 255.0f;
                        b = stripe32.b / 255.0f;
                    }
                    // 하단 바코드
                    else if (y >= 12 && y <= 30 && x >= 18 && x <= 236)
                    {
                        bool bar = (((x * 13) ^ (x / 3)) % 5) < 2;
                        if (bar) { r = 0.10f; g = 0.10f; b = 0.10f; }
                    }

                    // 외곽 미세 테두리
                    if (x <= 2 || x >= w - 3 || y <= 2 || y >= h - 3)
                    {
                        r *= 0.45f; g *= 0.45f; b *= 0.45f;
                    }

                    px[y * w + x] = new Color32(
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(r) * 255.0f),
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(g) * 255.0f),
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(b) * 255.0f),
                        255);
                }
            }

            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D CreateReaderScreenTexture()
        {
            const int w = 128;
            const int h = 96;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "Runtime_ReaderScreen_Tex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            Color32[] px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                bool scan = (y % 4) == 0;
                for (int x = 0; x < w; x++)
                {
                    float r = 0.14f, g = 0.18f, b = 0.19f;
                    if (scan) { r *= 0.72f; g *= 0.72f; b *= 0.72f; }
                    if (x < 4 || x >= w - 4 || y < 4 || y >= h - 4) { r = 0.55f; g = 0.58f; b = 0.58f; }
                    // 중앙 생체 스캔 십자/원형 아이콘
                    float dx = x - w * 0.5f;
                    float dy = y - h * 0.5f;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    if (Mathf.Abs(dist - 22.0f) < 1.6f || (dist < 14.0f && (Mathf.Abs(dx) < 1.2f || Mathf.Abs(dy) < 1.2f)))
                    {
                        r = 0.90f; g = 0.92f; b = 0.90f;
                    }
                    px[y * w + x] = new Color32((byte)(r * 255), (byte)(g * 255), (byte)(b * 255), 255);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D CreateHazardStripeTexture()
        {
            const int w = 256;
            const int h = 64;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "Runtime_GateHazard_Tex",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };
            Color32[] px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    bool stripe = (((x + y) / 18) % 2) == 0;
                    float grime = (((x * 19 + y * 53) & 127) / 127.0f) * 0.08f;
                    Color c = stripe
                        ? new Color(0.68f - grime, 0.50f - grime, 0.12f - grime * 0.5f)
                        : new Color(0.11f + grime * 0.3f, 0.12f + grime * 0.3f, 0.13f + grime * 0.3f);
                    px[y * w + x] = c;
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }
    }
}
