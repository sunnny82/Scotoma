using System.Collections.Generic;
using UnityEngine;

namespace Scotoma.Monster
{
    /// <summary>
    /// 양옆 돌출 안구(Scotoma 정면 맹점) 컨셉의 정식 SkinnedMeshRenderer 3D 괴물 메시와
    /// 17-본 골격(BoneWeight/Bindpose)을 Unity 공식 Mesh API로 구축·바인딩하는 컴포넌트(G2-02).
    /// 에디터 베이크(.asset)가 연결되어 있으면 베이크된 에셋을 사용하고,
    /// 미베이크 상태에서도 최초 1회 SkinnedMesh를 정확히 바인딩합니다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ScotomaMonsterRigBuilder : MonoBehaviour
    {
        public static readonly string[] CanonicalBoneNames =
        {
            "Pelvis",       // 0
            "Spine",        // 1
            "Chest",        // 2
            "Neck",         // 3
            "Head",         // 4
            "EyeStalk_L",   // 5
            "EyeStalk_R",   // 6
            "UpperArm_L",   // 7
            "Forearm_L",    // 8
            "UpperArm_R",   // 9
            "Forearm_R",    // 10
            "Thigh_L",      // 11
            "Calf_L",       // 12
            "Thigh_R",      // 13
            "Calf_R",       // 14
            "Jaw",          // 15
            "RigRoot"       // 16
        };

        [SerializeField] private SkinnedMeshRenderer skinnedMeshRenderer;
        [SerializeField] private Transform[] rigBones;

        private Mesh runtimeSkinnedMesh;

        public SkinnedMeshRenderer SkinnedRenderer => skinnedMeshRenderer;

        private void Awake()
        {
            EnsureSkinnedMeshBound();
        }

        private void OnDestroy()
        {
            if (runtimeSkinnedMesh != null)
            {
                Destroy(runtimeSkinnedMesh);
                runtimeSkinnedMesh = null;
            }
        }

        public void EnsureSkinnedMeshBound()
        {
            if (skinnedMeshRenderer == null)
            {
                skinnedMeshRenderer = GetComponentInChildren<SkinnedMeshRenderer>(true);
            }
            if (skinnedMeshRenderer == null) return;

            if (rigBones == null || rigBones.Length != CanonicalBoneNames.Length || rigBones[0] == null)
            {
                rigBones = ResolveCanonicalBones(transform);
            }
            if (rigBones == null || rigBones[0] == null) return;

            skinnedMeshRenderer.bones = rigBones;
            skinnedMeshRenderer.rootBone = rigBones[0];

            if (skinnedMeshRenderer.sharedMesh == null)
            {
                runtimeSkinnedMesh = BuildSkinnedMesh(skinnedMeshRenderer.transform, rigBones);
                skinnedMeshRenderer.sharedMesh = runtimeSkinnedMesh;
            }

            skinnedMeshRenderer.localBounds = new Bounds(new Vector3(0.0f, 1.05f, 0.05f), new Vector3(1.1f, 2.25f, 1.1f));
            skinnedMeshRenderer.updateWhenOffscreen = true;
        }

        public static Transform[] ResolveCanonicalBones(Transform root)
        {
            Transform[] result = new Transform[CanonicalBoneNames.Length];
            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int b = 0; b < CanonicalBoneNames.Length; b++)
            {
                string targetName = CanonicalBoneNames[b];
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i] != null && all[i].name == targetName)
                    {
                        result[b] = all[i];
                        break;
                    }
                }
            }
            return result;
        }

        /// <summary>
        /// 17개 골격 본에 정밀 스키닝(BoneWeight + Bindpose)된 3-서브메시(피부/정면 맹점 브리지/양옆 돌출 안구)
        /// 기형 변이체 SkinnedMesh를 생성합니다.
        /// </summary>
        public static Mesh BuildSkinnedMesh(Transform rendererTransform, Transform[] bones)
        {
            List<Vector3> verts = new List<Vector3>(3600);
            List<Vector3> norms = new List<Vector3>(3600);
            List<Vector2> uvs = new List<Vector2>(3600);
            List<BoneWeight> weights = new List<BoneWeight>(3600);
            List<int> subFlesh = new List<int>(8000);
            List<int> subBlind = new List<int>(600);
            List<int> subEyes = new List<int>(1600);

            Matrix4x4 worldToRenderer = rendererTransform != null
                ? rendererTransform.worldToLocalMatrix
                : Matrix4x4.identity;

            Matrix4x4[] bindposes = new Matrix4x4[bones.Length];
            Vector3[] bonePos = new Vector3[bones.Length];

            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i] != null)
                {
                    bindposes[i] = bones[i].worldToLocalMatrix * (rendererTransform != null ? rendererTransform.localToWorldMatrix : Matrix4x4.identity);
                    bonePos[i] = worldToRenderer.MultiplyPoint3x4(bones[i].position);
                }
                else
                {
                    bindposes[i] = Matrix4x4.identity;
                    bonePos[i] = Vector3.zero;
                }
            }

            // 1. 골반 -> 척추 -> 흉곽 -> 목 (기괴하게 마르고 구부정한 척추·갈비뼈 실루엣)
            AddOrganicTube(verts, norms, uvs, weights, subFlesh,
                bonePos[0] + new Vector3(0.0f, -0.06f, 0.0f), bonePos[1],
                0.17f, 0.14f, 0.13f, 0.11f, 16, 6, 0, 1, 0.015f);
            AddOrganicTube(verts, norms, uvs, weights, subFlesh,
                bonePos[1], bonePos[2] + new Vector3(0.0f, 0.08f, 0.02f),
                0.14f, 0.25f, 0.11f, 0.16f, 18, 8, 1, 2, 0.022f);
            AddOrganicTube(verts, norms, uvs, weights, subFlesh,
                bonePos[2] + new Vector3(0.0f, 0.06f, 0.02f), bonePos[3] + new Vector3(0.0f, 0.08f, 0.03f),
                0.11f, 0.075f, 0.10f, 0.075f, 14, 5, 2, 3, 0.008f);

            // 돌출된 등 척추 마디 (공포 실루엣 강조)
            for (int v = 0; v < 5; v++)
            {
                float frac = v / 4.0f;
                Vector3 sp = Vector3.Lerp(bonePos[1], bonePos[2] + new Vector3(0.0f, 0.06f, 0.0f), frac) + new Vector3(0.0f, 0.0f, -0.13f - 0.02f * Mathf.Sin(frac * Mathf.PI));
                AddDeformedSphere(verts, norms, uvs, weights, subFlesh, sp, new Vector3(0.042f, 0.036f, 0.055f), 10, 6, frac < 0.5f ? 1 : 2, 2, 0.5f);
            }

            // 구부정한 양어깨 융기
            AddDeformedSphere(verts, norms, uvs, weights, subFlesh,
                bonePos[7] + new Vector3(0.04f, 0.04f, 0.0f), new Vector3(0.11f, 0.095f, 0.11f), 12, 8, 2, 7, 0.55f);
            AddDeformedSphere(verts, norms, uvs, weights, subFlesh,
                bonePos[9] + new Vector3(-0.04f, 0.04f, 0.0f), new Vector3(0.11f, 0.095f, 0.11f), 12, 8, 2, 9, 0.55f);

            // 2. 두개골 + 턱 + 정면 맹점 함몰(Submesh 1) + 좌우 측두 돌출 안구경 및 안구(Submesh 2)
            Vector3 headCenter = bonePos[4];
            AddDeformedSphere(verts, norms, uvs, weights, subFlesh,
                headCenter + new Vector3(0.0f, 0.02f, 0.0f), new Vector3(0.145f, 0.175f, 0.165f), 18, 12, 4, 3, 0.88f);
            // 턱 (길게 벌어진 기괴한 하악)
            AddDeformedSphere(verts, norms, uvs, weights, subFlesh,
                bonePos[15], new Vector3(0.088f, 0.078f, 0.11f), 12, 8, 15, 4, 0.85f);

            // 정면 맹점(눈 없는 어두운 안면 중앙 흉터 브리지 -> Submesh 1)
            AddDeformedSphere(verts, norms, uvs, weights, subBlind,
                headCenter + new Vector3(0.0f, 0.015f, 0.148f), new Vector3(0.085f, 0.058f, 0.038f), 12, 8, 4, 4, 1.0f);

            // 양옆 돌출 안구경(EyeStalk_L / EyeStalk_R -> Submesh 0 육질)
            AddOrganicTube(verts, norms, uvs, weights, subFlesh,
                headCenter + new Vector3(-0.11f, 0.02f, 0.01f), bonePos[5],
                0.058f, 0.046f, 0.058f, 0.046f, 12, 4, 4, 5, 0.005f);
            AddOrganicTube(verts, norms, uvs, weights, subFlesh,
                headCenter + new Vector3(0.11f, 0.02f, 0.01f), bonePos[6],
                0.058f, 0.046f, 0.058f, 0.046f, 12, 4, 4, 6, 0.005f);

            // 양옆 돌출 안구 본체 (Submesh 2: UV 중앙이 측면 +-X를 향하도록 배치해 홍채·동공이 정확히 좌우를 주시)
            AddLateralEyeball(verts, norms, uvs, weights, subEyes, bonePos[5] + new Vector3(-0.028f, 0.0f, 0.0f), 0.062f, -1.0f, 5);
            AddLateralEyeball(verts, norms, uvs, weights, subEyes, bonePos[6] + new Vector3(0.028f, 0.0f, 0.0f), 0.062f, 1.0f, 6);

            // 3. 길고 기형적으로 늘어진 양팔 + 발톱 손
            Vector3 leftHand = bonePos[8] + new Vector3(-0.04f, -0.44f, 0.10f);
            Vector3 rightHand = bonePos[10] + new Vector3(0.04f, -0.44f, 0.10f);
            AddOrganicTube(verts, norms, uvs, weights, subFlesh, bonePos[7], bonePos[8], 0.064f, 0.048f, 0.062f, 0.046f, 12, 6, 7, 8, 0.006f);
            AddOrganicTube(verts, norms, uvs, weights, subFlesh, bonePos[8], leftHand, 0.048f, 0.036f, 0.046f, 0.035f, 12, 6, 8, 8, 0.005f);
            AddOrganicTube(verts, norms, uvs, weights, subFlesh, bonePos[9], bonePos[10], 0.064f, 0.048f, 0.062f, 0.046f, 12, 6, 9, 10, 0.006f);
            AddOrganicTube(verts, norms, uvs, weights, subFlesh, bonePos[10], rightHand, 0.048f, 0.036f, 0.046f, 0.035f, 12, 6, 10, 10, 0.005f);

            // 길고 뾰족한 손가락 발톱 3개씩
            for (int c = -1; c <= 1; c++)
            {
                Vector3 lStart = leftHand + new Vector3(c * 0.022f, -0.02f, 0.02f);
                AddOrganicTube(verts, norms, uvs, weights, subFlesh, lStart, lStart + new Vector3(c * 0.015f, -0.15f, 0.05f), 0.014f, 0.004f, 0.014f, 0.004f, 6, 3, 8, 8, 0.0f);
                Vector3 rStart = rightHand + new Vector3(c * 0.022f, -0.02f, 0.02f);
                AddOrganicTube(verts, norms, uvs, weights, subFlesh, rStart, rStart + new Vector3(c * 0.015f, -0.15f, 0.05f), 0.014f, 0.004f, 0.014f, 0.004f, 6, 3, 10, 10, 0.0f);
            }

            // 4. 접지된 양다리 + 발 (y = 0 접지)
            Vector3 leftAnkle = new Vector3(bonePos[12].x, 0.05f, bonePos[12].z);
            Vector3 rightAnkle = new Vector3(bonePos[14].x, 0.05f, bonePos[14].z);
            AddOrganicTube(verts, norms, uvs, weights, subFlesh, bonePos[11], bonePos[12], 0.088f, 0.062f, 0.092f, 0.064f, 12, 6, 11, 12, 0.007f);
            AddOrganicTube(verts, norms, uvs, weights, subFlesh, bonePos[12], leftAnkle, 0.062f, 0.044f, 0.066f, 0.046f, 12, 6, 12, 12, 0.006f);
            AddOrganicTube(verts, norms, uvs, weights, subFlesh, bonePos[13], bonePos[14], 0.088f, 0.062f, 0.092f, 0.064f, 12, 6, 13, 14, 0.007f);
            AddOrganicTube(verts, norms, uvs, weights, subFlesh, bonePos[14], rightAnkle, 0.062f, 0.044f, 0.066f, 0.046f, 12, 6, 14, 14, 0.006f);

            AddDeformedSphere(verts, norms, uvs, weights, subFlesh, leftAnkle + new Vector3(0.0f, -0.01f, 0.07f), new Vector3(0.065f, 0.042f, 0.145f), 10, 6, 12, 12, 1.0f);
            AddDeformedSphere(verts, norms, uvs, weights, subFlesh, rightAnkle + new Vector3(0.0f, -0.01f, 0.07f), new Vector3(0.065f, 0.042f, 0.145f), 10, 6, 14, 14, 1.0f);

            Mesh mesh = new Mesh
            {
                name = "ScotomaMonster_SkinnedMesh",
                indexFormat = UnityEngine.Rendering.IndexFormat.UInt16
            };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = 3;
            mesh.SetTriangles(subFlesh, 0);
            mesh.SetTriangles(subBlind, 1);
            mesh.SetTriangles(subEyes, 2);
            mesh.boneWeights = weights.ToArray();
            mesh.bindposes = bindposes;
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AddOrganicTube(
            List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<BoneWeight> weights, List<int> tris,
            Vector3 start, Vector3 end,
            float rx0, float rx1, float rz0, float rz1,
            int radialSegs, int heightSegs, int boneA, int boneB, float ribRipple)
        {
            Vector3 axis = end - start;
            float len = axis.magnitude;
            if (len < 0.0001f) return;
            Vector3 up = axis / len;
            Vector3 refVec = Mathf.Abs(Vector3.Dot(up, Vector3.forward)) > 0.92f ? Vector3.right : Vector3.forward;
            Vector3 tangent = Vector3.Normalize(Vector3.Cross(refVec, up));
            Vector3 bitangent = Vector3.Cross(up, tangent);

            int baseVert = verts.Count;
            for (int y = 0; y <= heightSegs; y++)
            {
                float v = y / (float)heightSegs;
                Vector3 center = Vector3.Lerp(start, end, v);
                float ripple = 1.0f + Mathf.Sin(v * Mathf.PI * 5.0f) * ribRipple * 4.0f;
                float rx = Mathf.Lerp(rx0, rx1, v) * ripple;
                float rz = Mathf.Lerp(rz0, rz1, v) * ripple;

                float wB = Mathf.SmoothStep(0.0f, 1.0f, v);
                BoneWeight bw = boneA == boneB
                    ? new BoneWeight { boneIndex0 = boneA, weight0 = 1.0f }
                    : new BoneWeight { boneIndex0 = boneA, weight0 = 1.0f - wB, boneIndex1 = boneB, weight1 = wB };

                for (int r = 0; r <= radialSegs; r++)
                {
                    float u = r / (float)radialSegs;
                    float ang = u * Mathf.PI * 2.0f;
                    float ca = Mathf.Cos(ang);
                    float sa = Mathf.Sin(ang);
                    Vector3 offset = tangent * (ca * rx) + bitangent * (sa * rz);
                    verts.Add(center + offset);
                    norms.Add(offset.normalized);
                    uvs.Add(new Vector2(u, v));
                    weights.Add(bw);
                }
            }

            int stride = radialSegs + 1;
            for (int y = 0; y < heightSegs; y++)
            {
                for (int r = 0; r < radialSegs; r++)
                {
                    int a = baseVert + y * stride + r;
                    int b = a + 1;
                    int c = a + stride;
                    int d = c + 1;
                    tris.Add(a); tris.Add(b); tris.Add(c);
                    tris.Add(b); tris.Add(d); tris.Add(c);
                }
            }
        }

        private static void AddDeformedSphere(
            List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<BoneWeight> weights, List<int> tris,
            Vector3 center, Vector3 radii, int lonSegs, int latSegs, int boneA, int boneB, float weightA)
        {
            int baseVert = verts.Count;
            BoneWeight bw = boneA == boneB || weightA >= 0.999f
                ? new BoneWeight { boneIndex0 = boneA, weight0 = 1.0f }
                : new BoneWeight { boneIndex0 = boneA, weight0 = weightA, boneIndex1 = boneB, weight1 = 1.0f - weightA };

            for (int lat = 0; lat <= latSegs; lat++)
            {
                float v = lat / (float)latSegs;
                float phi = v * Mathf.PI;
                float sp = Mathf.Sin(phi);
                float cp = Mathf.Cos(phi);

                for (int lon = 0; lon <= lonSegs; lon++)
                {
                    float u = lon / (float)lonSegs;
                    float theta = u * Mathf.PI * 2.0f;
                    Vector3 n = new Vector3(sp * Mathf.Cos(theta), cp, sp * Mathf.Sin(theta));
                    Vector3 pos = center + new Vector3(n.x * radii.x, n.y * radii.y, n.z * radii.z);
                    verts.Add(pos);
                    norms.Add(n.normalized);
                    uvs.Add(new Vector2(u, v));
                    weights.Add(bw);
                }
            }

            int stride = lonSegs + 1;
            for (int lat = 0; lat < latSegs; lat++)
            {
                for (int lon = 0; lon < lonSegs; lon++)
                {
                    int a = baseVert + lat * stride + lon;
                    int b = a + 1;
                    int c = a + stride;
                    int d = c + 1;
                    tris.Add(a); tris.Add(b); tris.Add(c);
                    tris.Add(b); tris.Add(d); tris.Add(c);
                }
            }
        }

        private static void AddLateralEyeball(
            List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<BoneWeight> weights, List<int> tris,
            Vector3 center, float radius, float sideSign, int boneIndex)
        {
            int lonSegs = 16;
            int latSegs = 10;
            int baseVert = verts.Count;
            BoneWeight bw = new BoneWeight { boneIndex0 = boneIndex, weight0 = 1.0f };

            // 로컬 극축을 +-X(좌우 측면)로 정렬하여 동공 텍스처(UV v=0 근처)가 정확히 양옆을 향하게 생성
            for (int lat = 0; lat <= latSegs; lat++)
            {
                float v = lat / (float)latSegs;
                float phi = v * Mathf.PI;
                float sp = Mathf.Sin(phi);
                float cp = Mathf.Cos(phi);

                for (int lon = 0; lon <= lonSegs; lon++)
                {
                    float u = lon / (float)lonSegs;
                    float theta = u * Mathf.PI * 2.0f;
                    Vector3 dir = new Vector3(cp * sideSign, sp * Mathf.Cos(theta), sp * Mathf.Sin(theta));
                    verts.Add(center + dir * radius);
                    norms.Add(dir.normalized);
                    // 평면 투영 UV로 동공이 (0.5, 0.5)에 정확히 위치하도록 매핑
                    float uvR = Mathf.Min(0.49f, (phi / Mathf.PI) * 0.85f);
                    uvs.Add(new Vector2(0.5f + Mathf.Cos(theta) * uvR, 0.5f + Mathf.Sin(theta) * uvR));
                    weights.Add(bw);
                }
            }

            int stride = lonSegs + 1;
            for (int lat = 0; lat < latSegs; lat++)
            {
                for (int lon = 0; lon < lonSegs; lon++)
                {
                    int a = baseVert + lat * stride + lon;
                    int b = a + 1;
                    int c = a + stride;
                    int d = c + 1;
                    if (sideSign > 0.0f)
                    {
                        tris.Add(a); tris.Add(c); tris.Add(b);
                        tris.Add(b); tris.Add(c); tris.Add(d);
                    }
                    else
                    {
                        tris.Add(a); tris.Add(b); tris.Add(c);
                        tris.Add(b); tris.Add(d); tris.Add(c);
                    }
                }
            }
        }
    }
}
