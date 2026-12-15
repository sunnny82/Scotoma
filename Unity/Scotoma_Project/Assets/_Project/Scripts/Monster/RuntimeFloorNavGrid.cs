using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Scotoma.Interaction;

namespace Scotoma.Monster
{
    /// <summary>
    /// 원본 씬(.unity)이나 패키지 매니페스트를 수정하지 않고 런타임에 현재 층의 물리 콜라이더로부터
    /// 보행 가능 영역을 샘플링해 0-GC 이진 힙 A* 최단 경로 및 시선 직선화(String-Pulling)를 수행하는
    /// 런타임 층별 내비게이션 그리드입니다.
    /// U자형 장애물, 좁은 문틀, 책상·병상 코너에서의 괴물 끼임 및 벽 관통을 원천 차단합니다.
    /// </summary>
    public sealed class RuntimeFloorNavGrid
    {
        private const int MaxExpandIterations = 8192;
        private const float DiagonalCost = 1.41421356f;

        private readonly float cellSize;
        private readonly float agentRadius;
        private readonly float floorY;
        private readonly float originX;
        private readonly float originZ;
        private readonly int width;
        private readonly int height;

        private readonly bool[] walkable;
        private readonly float[] gScore;
        private readonly float[] fScore;
        private readonly int[] cameFrom;
        private readonly int[] openedStamp;
        private readonly int[] closedStamp;
        private readonly int[] heapNodes;
        private readonly int[] heapPositions;
        private readonly List<int> rawCellPath = new List<int>(128);
        private readonly Collider[] overlapBuffer = new Collider[16];
        private readonly RaycastHit[] floorHitBuffer = new RaycastHit[8];
        private readonly Dictionary<Collider, bool> ignoredColliders = new Dictionary<Collider, bool>();

        private int currentStamp = 0;
        private int heapCount = 0;
        private int walkableCellCount = 0;
        private bool isBuilt = false;

        private static readonly int[] NeighborDx = { 1, -1, 0, 0, 1, 1, -1, -1 };
        private static readonly int[] NeighborDz = { 0, 0, 1, -1, 1, -1, 1, -1 };
        private static readonly float[] NeighborCost =
        {
            1.0f, 1.0f, 1.0f, 1.0f,
            DiagonalCost, DiagonalCost, DiagonalCost, DiagonalCost
        };

        public bool IsBuilt => isBuilt;
        public int WalkableCellCount => walkableCellCount;
        public int TotalCellCount => width * height;
        public float CellSize => cellSize;

        public RuntimeFloorNavGrid(Vector3 centerWorldPos, float halfExtentX = 28.0f, float halfExtentZ = 28.0f, float cellSizeMeters = 0.42f, float monsterRadius = 0.30f)
        {
            cellSize = Mathf.Max(0.25f, cellSizeMeters);
            agentRadius = Mathf.Clamp(monsterRadius, 0.20f, 0.45f);
            floorY = centerWorldPos.y;

            width = Mathf.Clamp(Mathf.CeilToInt((halfExtentX * 2.0f) / cellSize), 16, 160);
            height = Mathf.Clamp(Mathf.CeilToInt((halfExtentZ * 2.0f) / cellSize), 16, 160);

            originX = centerWorldPos.x - (width * cellSize * 0.5f);
            originZ = centerWorldPos.z - (height * cellSize * 0.5f);

            int total = width * height;
            walkable = new bool[total];
            gScore = new float[total];
            fScore = new float[total];
            cameFrom = new int[total];
            openedStamp = new int[total];
            closedStamp = new int[total];
            heapNodes = new int[total];
            heapPositions = new int[total];
        }

        /// <summary>
        /// 현재 씬의 물리 콜라이더를 기반으로 각 셀의 바닥 지지 및 캡슐 통과 가능 여부를 1회 샘플링합니다.
        /// </summary>
        public void BuildFromPhysics(Transform ignoreMonster, Transform ignorePlayer, Bounds? excludedArea = null)
        {
            walkableCellCount = 0;
            SampleRows(0, height, ignoreMonster, ignorePlayer, excludedArea);
            isBuilt = true;
        }

        internal IEnumerator BuildFromPhysicsOverFrames(Transform ignoreMonster, Transform ignorePlayer, Bounds? excludedArea = null)
        {
            const int rowsPerFrame = 12;
            walkableCellCount = 0;
            isBuilt = false;
            for (int row = 0; row < height; row += rowsPerFrame)
            {
                int end = Mathf.Min(row + rowsPerFrame, height);
                SampleRows(row, end, ignoreMonster, ignorePlayer, excludedArea);
                if (end < height) yield return null;
            }
            isBuilt = true;
        }

        private void SampleRows(int first, int end, Transform ignoreMonster, Transform ignorePlayer, Bounds? excludedArea)
        {
            const float capsuleBottomOffset = 0.44f;
            const float capsuleTopOffset = 1.62f;

            for (int z = first; z < end; z++)
            {
                float worldZ = originZ + (z + 0.5f) * cellSize;
                for (int x = 0; x < width; x++)
                {
                    float worldX = originX + (x + 0.5f) * cellSize;
                    int idx = z * width + x;

                    bool excluded = excludedArea is Bounds excl &&
                        worldX >= excl.min.x && worldX <= excl.max.x &&
                        worldZ >= excl.min.z && worldZ <= excl.max.z;
                    bool hasFloor = !excluded && HasFloorSupport(worldX, worldZ, ignoreMonster, ignorePlayer);
                    if (!hasFloor)
                    {
                        walkable[idx] = false;
                        continue;
                    }

                    Vector3 p0 = new Vector3(worldX, floorY + capsuleBottomOffset, worldZ);
                    Vector3 p1 = new Vector3(worldX, floorY + capsuleTopOffset, worldZ);
                    bool blocked = IsCapsuleBlocked(p0, p1, agentRadius, ignoreMonster, ignorePlayer);
                    walkable[idx] = !blocked;
                    if (!blocked)
                    {
                        walkableCellCount++;
                    }
                }
            }

            // A later batch may run after objects changed. Reuse decisions only within this batch.
            ignoredColliders.Clear();
        }

        public bool IsWorldPositionWalkable(Vector3 worldPos)
        {
            if (!isBuilt) return false;
            if (!TryWorldToCell(worldPos, out int cx, out int cz)) return false;
            return walkable[cz * width + cx];
        }

        /// <summary>
        /// 주어진 월드 좌표가 이미 보행 가능하면 그대로, 벽/가구에 겹치면 가장 가까운 보행 가능 셀 중심으로 스냅합니다.
        /// </summary>
        public bool TrySnapToNearestWalkable(Vector3 worldPos, out Vector3 snappedWorldPos, int maxRadiusCells = 10)
        {
            snappedWorldPos = worldPos;
            if (!isBuilt || walkableCellCount == 0) return false;
            if (!TryWorldToCellClamped(worldPos, out int cx, out int cz)) return false;
            if (walkable[cz * width + cx])
            {
                snappedWorldPos = CellToWorld(cx, cz);
                return true;
            }
            if (TryFindNearestWalkable(cx, cz, maxRadiusCells, out int nx, out int nz))
            {
                snappedWorldPos = CellToWorld(nx, nz);
                return true;
            }
            return false;
        }

        /// <summary>
        /// 출발지(fromWorld)에서 목적지(toWorld)까지의 최단 보행 경로를 계산하고
        /// 그리드 시선 직선화(String-Pulling)를 적용해 outPath에 기록합니다 (0-GC).
        /// </summary>
        public bool ComputePath(Vector3 fromWorld, Vector3 toWorld, List<Vector3> outPath)
        {
            outPath.Clear();
            if (!isBuilt || walkableCellCount == 0) return false;

            if (!TryWorldToCellClamped(fromWorld, out int startX, out int startZ)) return false;
            if (!TryWorldToCellClamped(toWorld, out int goalX, out int goalZ)) return false;

            if (!walkable[startZ * width + startX])
            {
                if (!TryFindNearestWalkable(startX, startZ, 8, out startX, out startZ))
                {
                    return false;
                }
            }

            if (!walkable[goalZ * width + goalX])
            {
                if (!TryFindNearestWalkable(goalX, goalZ, 10, out goalX, out goalZ))
                {
                    return false;
                }
            }

            int startIdx = startZ * width + startX;
            int goalIdx = goalZ * width + goalX;

            if (startIdx == goalIdx)
            {
                Vector3 goalPos = CellToWorld(goalX, goalZ);
                outPath.Add(goalPos);
                return true;
            }

            // 출발-목적지 간 그리드 직선 통로가 완전히 열려 있으면 A* 탐색 없이 즉시 직행
            if (HasGridLineOfSight(startX, startZ, goalX, goalZ))
            {
                outPath.Add(CellToWorld(goalX, goalZ));
                return true;
            }

            currentStamp++;
            if (currentStamp >= int.MaxValue - 2)
            {
                Array.Clear(openedStamp, 0, openedStamp.Length);
                Array.Clear(closedStamp, 0, closedStamp.Length);
                currentStamp = 1;
            }

            heapCount = 0;
            gScore[startIdx] = 0.0f;
            fScore[startIdx] = OctileHeuristic(startX, startZ, goalX, goalZ);
            cameFrom[startIdx] = -1;
            openedStamp[startIdx] = currentStamp;
            HeapPush(startIdx);

            int bestReachedIdx = startIdx;
            float bestHeuristic = fScore[startIdx];
            int iterations = 0;
            bool foundGoal = false;

            while (heapCount > 0 && iterations < MaxExpandIterations)
            {
                iterations++;
                int current = HeapPop();
                if (current == goalIdx)
                {
                    foundGoal = true;
                    bestReachedIdx = goalIdx;
                    break;
                }

                closedStamp[current] = currentStamp;
                int cx = current % width;
                int cz = current / width;

                float curH = OctileHeuristic(cx, cz, goalX, goalZ);
                if (curH < bestHeuristic)
                {
                    bestHeuristic = curH;
                    bestReachedIdx = current;
                }

                float currentG = gScore[current];

                for (int dir = 0; dir < 8; dir++)
                {
                    int dx = NeighborDx[dir];
                    int dz = NeighborDz[dir];
                    int nx = cx + dx;
                    int nz = cz + dz;

                    if (nx < 0 || nx >= width || nz < 0 || nz >= height) continue;

                    int nextIdx = nz * width + nx;
                    if (!walkable[nextIdx] || closedStamp[nextIdx] == currentStamp) continue;

                    // 대각선 이동 시 인접 직교 두 셀이 모두 통과 가능해야 코너 벽 끼임 원천 차단
                    if (dx != 0 && dz != 0)
                    {
                        if (!walkable[cz * width + nx] || !walkable[nz * width + cx])
                        {
                            continue;
                        }
                    }

                    float tentativeG = currentG + NeighborCost[dir];
                    if (openedStamp[nextIdx] != currentStamp)
                    {
                        cameFrom[nextIdx] = current;
                        gScore[nextIdx] = tentativeG;
                        fScore[nextIdx] = tentativeG + OctileHeuristic(nx, nz, goalX, goalZ);
                        openedStamp[nextIdx] = currentStamp;
                        HeapPush(nextIdx);
                    }
                    else if (tentativeG < gScore[nextIdx])
                    {
                        cameFrom[nextIdx] = current;
                        gScore[nextIdx] = tentativeG;
                        fScore[nextIdx] = tentativeG + OctileHeuristic(nx, nz, goalX, goalZ);
                        HeapSiftUp(heapPositions[nextIdx]);
                    }
                }
            }

            int endIdx = foundGoal ? goalIdx : bestReachedIdx;
            if (endIdx == startIdx)
            {
                return false;
            }

            rawCellPath.Clear();
            int cursor = endIdx;
            int guard = 0;
            while (cursor >= 0 && cursor != startIdx && guard < 512)
            {
                rawCellPath.Add(cursor);
                cursor = cameFrom[cursor];
                guard++;
            }
            rawCellPath.Add(startIdx);
            rawCellPath.Reverse();

            // 시선 직선화(String-Pulling): 불필요한 중간 격자 지그재그 제거
            int anchor = 0;
            int count = rawCellPath.Count;
            while (anchor < count - 1)
            {
                int ax = rawCellPath[anchor] % width;
                int az = rawCellPath[anchor] / width;
                int furthest = anchor + 1;

                for (int probe = count - 1; probe > anchor + 1; probe--)
                {
                    int px = rawCellPath[probe] % width;
                    int pz = rawCellPath[probe] / width;
                    if (HasGridLineOfSight(ax, az, px, pz))
                    {
                        furthest = probe;
                        break;
                    }
                }

                int fx = rawCellPath[furthest] % width;
                int fz = rawCellPath[furthest] / width;
                outPath.Add(CellToWorld(fx, fz));
                anchor = furthest;
            }

            return outPath.Count > 0;
        }

        /// <summary>
        /// 두 격자 셀 사이를 Supercover Bresenham으로 스캔하여 모서리 스침 없이 직선 통행이 가능한지 판정합니다.
        /// </summary>
        private bool HasGridLineOfSight(int x0, int z0, int x1, int z1)
        {
            int dx = Mathf.Abs(x1 - x0);
            int dz = Mathf.Abs(z1 - z0);
            int sx = x0 < x1 ? 1 : -1;
            int sz = z0 < z1 ? 1 : -1;
            int err = dx - dz;
            int x = x0;
            int z = z0;

            while (true)
            {
                if (!walkable[z * width + x]) return false;
                if (x == x1 && z == z1) return true;

                int e2 = err * 2;
                int prevX = x;
                int prevZ = z;
                bool stepX = e2 > -dz;
                bool stepZ = e2 < dx;

                if (stepX)
                {
                    err -= dz;
                    x += sx;
                }
                if (stepZ)
                {
                    err += dx;
                    z += sz;
                }

                // 대각선 스텝 시 직교 두 셀도 함께 검사해 코너 클리핑 차단
                if (stepX && stepZ)
                {
                    if (!walkable[prevZ * width + x] || !walkable[z * width + prevX])
                    {
                        return false;
                    }
                }
            }
        }

        private bool HasFloorSupport(float worldX, float worldZ, Transform ignoreMonster, Transform ignorePlayer)
        {
            Vector3 rayOrigin = new Vector3(worldX, floorY + 0.65f, worldZ);
            int hitCount = Physics.RaycastNonAlloc(rayOrigin, Vector3.down, floorHitBuffer, 1.30f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hitCount; i++)
            {
                RaycastHit hit = floorHitBuffer[i];
                float hitY = hit.point.y;
                if (hitY >= floorY - 0.35f && hitY <= floorY + 0.32f &&
                    !IsIgnoredCollider(hit.collider, ignoreMonster, ignorePlayer))
                {
                    return true;
                }
            }
            return false;
        }

        private bool IsCapsuleBlocked(Vector3 p0, Vector3 p1, float radius, Transform ignoreMonster, Transform ignorePlayer)
        {
            int count = Physics.OverlapCapsuleNonAlloc(p0, p1, radius, overlapBuffer, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider c = overlapBuffer[i];
                if (IsIgnoredCollider(c, ignoreMonster, ignorePlayer)) continue;
                return true;
            }
            return false;
        }

        private bool IsIgnoredCollider(Collider collider, Transform ignoreMonster, Transform ignorePlayer)
        {
            if (collider == null) return true;
            if (ignoredColliders.TryGetValue(collider, out bool ignored)) return ignored;

            ignored = ShouldIgnoreCollider(collider.transform, ignoreMonster, ignorePlayer);
            ignoredColliders.Add(collider, ignored);
            return ignored;
        }

        private static bool ShouldIgnoreCollider(Transform t, Transform ignoreMonster, Transform ignorePlayer)
        {
            if (t == null) return true;
            if (ignoreMonster != null && (t == ignoreMonster || t.IsChildOf(ignoreMonster))) return true;
            if (ignorePlayer != null && (t == ignorePlayer || t.IsChildOf(ignorePlayer))) return true;
            if (t.TryGetComponent<Keycard>(out _) || t.TryGetComponent<NecrosisSyringePickup>(out _)) return true;
            return false;
        }

        private bool TryFindNearestWalkable(int cx, int cz, int maxRadius, out int foundX, out int foundZ)
        {
            foundX = cx;
            foundZ = cz;
            for (int r = 1; r <= maxRadius; r++)
            {
                int bestDistSq = int.MaxValue;
                bool foundInRing = false;

                for (int dz = -r; dz <= r; dz++)
                {
                    int nz = cz + dz;
                    if (nz < 0 || nz >= height) continue;

                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Mathf.Abs(dx) != r && Mathf.Abs(dz) != r) continue;
                        int nx = cx + dx;
                        if (nx < 0 || nx >= width) continue;

                        if (walkable[nz * width + nx])
                        {
                            int dSq = dx * dx + dz * dz;
                            if (dSq < bestDistSq)
                            {
                                bestDistSq = dSq;
                                foundX = nx;
                                foundZ = nz;
                                foundInRing = true;
                            }
                        }
                    }
                }

                if (foundInRing) return true;
            }

            return false;
        }

        private bool TryWorldToCell(Vector3 worldPos, out int cx, out int cz)
        {
            cx = Mathf.FloorToInt((worldPos.x - originX) / cellSize);
            cz = Mathf.FloorToInt((worldPos.z - originZ) / cellSize);
            return cx >= 0 && cx < width && cz >= 0 && cz < height;
        }

        private bool TryWorldToCellClamped(Vector3 worldPos, out int cx, out int cz)
        {
            cx = Mathf.Clamp(Mathf.FloorToInt((worldPos.x - originX) / cellSize), 0, width - 1);
            cz = Mathf.Clamp(Mathf.FloorToInt((worldPos.z - originZ) / cellSize), 0, height - 1);
            return true;
        }

        private Vector3 CellToWorld(int cx, int cz)
        {
            return new Vector3(
                originX + (cx + 0.5f) * cellSize,
                floorY,
                originZ + (cz + 0.5f) * cellSize);
        }

        private static float OctileHeuristic(int x0, int z0, int x1, int z1)
        {
            int dx = Mathf.Abs(x1 - x0);
            int dz = Mathf.Abs(z1 - z0);
            int min = dx < dz ? dx : dz;
            int max = dx > dz ? dx : dz;
            return (max - min) + DiagonalCost * min;
        }

        private void HeapPush(int nodeIdx)
        {
            int pos = heapCount++;
            heapNodes[pos] = nodeIdx;
            heapPositions[nodeIdx] = pos;
            HeapSiftUp(pos);
        }

        private int HeapPop()
        {
            int root = heapNodes[0];
            heapCount--;
            if (heapCount > 0)
            {
                int last = heapNodes[heapCount];
                heapNodes[0] = last;
                heapPositions[last] = 0;
                HeapSiftDown(0);
            }
            return root;
        }

        private void HeapSiftUp(int pos)
        {
            int node = heapNodes[pos];
            float nodeF = fScore[node];

            while (pos > 0)
            {
                int parentPos = (pos - 1) >> 1;
                int parentNode = heapNodes[parentPos];
                if (nodeF >= fScore[parentNode]) break;

                heapNodes[pos] = parentNode;
                heapPositions[parentNode] = pos;
                pos = parentPos;
            }

            heapNodes[pos] = node;
            heapPositions[node] = pos;
        }

        private void HeapSiftDown(int pos)
        {
            int node = heapNodes[pos];
            float nodeF = fScore[node];
            int half = heapCount >> 1;

            while (pos < half)
            {
                int left = (pos << 1) + 1;
                int right = left + 1;
                int smallest = left;

                if (right < heapCount && fScore[heapNodes[right]] < fScore[heapNodes[left]])
                {
                    smallest = right;
                }

                int smallestNode = heapNodes[smallest];
                if (nodeF <= fScore[smallestNode]) break;

                heapNodes[pos] = smallestNode;
                heapPositions[smallestNode] = pos;
                pos = smallest;
            }

            heapNodes[pos] = node;
            heapPositions[node] = pos;
        }
    }
}
