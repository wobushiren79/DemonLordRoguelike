using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

/// <summary>单颗扭蛋的裂纹和碎壳。沿模型共边分片，复用原蛋的 UV、材质和着色参数。</summary>
internal sealed class GashaponShell : IDisposable
{
    private const int PieceCount = 30;
    private const float Gravity = 18f;
    private static readonly ConditionalWeakTable<Mesh, Pattern> Patterns = new();
    private readonly bool full;
    public const float Lifetime = 1.12f;
    private readonly float floorY;
    private Vector3 worldUp;
    private float elapsed;
    private Material shardMaterial;
    private Material rearMaterial;
    private Color32[] opacity;
    private readonly MeshRenderer source;
    private readonly Pattern pattern;
    private readonly GameObject view;
    private readonly MeshRenderer renderer;
    private readonly Mesh mesh;
    private readonly Material light;
    private int[] lineIndices;
    private Vector3[] positions;
    private Vector3[] normals;
    private Flight[] flights;
    private bool burst;
    private bool disposed;

    #region 演出控制
    /// <summary>在 Egg_1 下附加随原壳运动的裂纹网格。缺模型时不阻断出卡。</summary>
    public GashaponShell(Transform egg, bool full, Color spotColor)
    {
        this.full = full;
        if (egg == null) return;
        // 满值蛋会升空，地面高度只取根节点落点。
        floorY = (egg.parent ? egg.parent.position.y : egg.position.y) + 0.004f;
        var filter = egg.GetComponentInChildren<MeshFilter>(true);
        if (filter == null || filter.sharedMesh == null || !filter.sharedMesh.isReadable) return;
        source = filter.GetComponent<MeshRenderer>();
        if (source == null || source.sharedMaterial == null) return;

        pattern = Patterns.GetValue(filter.sharedMesh, model => new Pattern(model));
        view = new GameObject("GashaponShell") { layer = source.gameObject.layer };
        view.transform.SetParent(source.transform, false);
        mesh = new Mesh { name = "GashaponShell" };
        mesh.MarkDynamic();
        view.AddComponent<MeshFilter>().sharedMesh = mesh;
        renderer = view.AddComponent<MeshRenderer>();
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.enabled = false;
        var shader = Resources.Load<Shader>("GashaponLight");
        if (shader == null) return;
        light = new Material(shader);
        BuildCracks(spotColor);
    }

    /// <summary>按归一化进度点亮从蛋正面向四周延伸的裂纹，同步增强透光。</summary>
    public void SetCrack(float normalized)
    {
        if (disposed || burst || renderer == null || light == null) return;
        float t = Mathf.Clamp01(normalized);
        // 正面接缝先慢后快，避免中段起只剩背面裂纹在增长。
        int count = Mathf.CeilToInt(pattern.cuts.Count * t * (0.15f + 0.85f * t * t)) * 12;
        renderer.enabled = count > 0;
        if (!renderer.enabled) return;
        light.SetFloat("_Intensity", Mathf.Lerp(1.25f, full ? 5f : 3f, t));
        mesh.SetTriangles(lineIndices, 0, count, 0, false);
        mesh.SetTriangles(lineIndices, 0, count, 1, false);
    }

    /// <summary>在隐藏 Egg_1 前调用。固定世界姿态后独立播放碎片，结束或中止时释放。</summary>
    public void Burst(Transform actor)
    {
        if (disposed || burst || renderer == null || source == null) return;
        burst = true;
        view.transform.SetParent(null, true);
        if (light != null) renderer.SetPropertyBlock(null, 0);
        mesh.Clear(false);
        // 同一网格的第二个子网格复用裂纹材质，在透明角色之前画近地软影。
        positions = new Vector3[pattern.uv.Length];
        normals = new Vector3[positions.Length];
        mesh.vertices = positions;
        mesh.uv = pattern.uv;
        // 原蛋是实心材质，飞散时单独读取同一张调色板并支持逐片透明度。
        var shader = Resources.Load<Shader>("GashaponShard");
        if (shader)
        {
            var original = source.sharedMaterial;
            shardMaterial = new Material(shader);
            shardMaterial.SetTexture("_MainTex", original.GetTexture("_MainTex"));
            shardMaterial.SetColor("_Color_1", original.GetColor("_Color_1"));
            shardMaterial.SetColor("_Color_2", original.GetColor("_Color_2"));
            // 魔物只在原位缩放。以其骨架平面分开前后两层，避免按整批碎片的包围盒排序。
            Vector3 n = actor.forward;
            shardMaterial.SetVector("_ActorPlane", new Vector4(n.x, n.y, n.z, -Vector3.Dot(n, actor.position)));
            rearMaterial = new Material(shardMaterial) { renderQueue = (int)RenderQueue.Transparent - 1 };
            rearMaterial.SetFloat("_BehindActor", 1f);
            // 主材质的投影通道已经包含完整壳片。
            rearMaterial.SetShaderPassEnabled("ShadowCaster", false);
        }
        opacity = new Color32[positions.Length];
        var materials = new Material[1 + (light ? 1 : 0) + (rearMaterial ? 1 : 0)];
        mesh.subMeshCount = materials.Length;
        materials[0] = shardMaterial ? shardMaterial : source.sharedMaterial;
        mesh.SetTriangles(pattern.indices, 0, false);
        if (light)
        {
            light.SetFloat("_ContactShadow", 1f);
            light.renderQueue = (int)RenderQueue.Transparent - 10;
            materials[1] = light;
            mesh.SetTriangles(pattern.contactIndices, 1, false);
        }
        if (rearMaterial)
        {
            int rearIndex = materials.Length - 1;
            materials[rearIndex] = rearMaterial;
            mesh.SetTriangles(pattern.indices, rearIndex, false);
        }
        renderer.sharedMaterials = materials;
        var properties = new MaterialPropertyBlock();
        source.GetPropertyBlock(properties);
        renderer.SetPropertyBlock(properties);
        // 裂纹只发光，切换到实体碎片后才参与主光阴影。
        renderer.shadowCastingMode = ShadowCastingMode.On;
        renderer.receiveShadows = true;
        renderer.enabled = true;
        BuildFlights();
        Fly(0);
    }

    /// <summary>幂等清理，原壳的材质、激活态和缩放始终交给扭蛋流程管理。</summary>
    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        if (view != null)
        {
            view.SetActive(false);
            Object.Destroy(view);
        }
        if (mesh != null) Object.Destroy(mesh);
        if (light != null) Object.Destroy(light);
        if (shardMaterial != null) Object.Destroy(shardMaterial);
        if (rearMaterial != null) Object.Destroy(rearMaterial);
        opacity = null;
        positions = normals = null;
        flights = null;
        lineIndices = null;
    }
    #endregion

    #region 裂纹和飞散
    /// <summary>沿碎片接缝铺带状网格，深色底线保证白壳上可见，叠加层中央最亮。</summary>
    private void BuildCracks(Color spotColor)
    {
        var cuts = pattern.cuts.ToArray();
        Vector3 start = pattern.center + source.transform.InverseTransformDirection(new Vector3(0f, 0.2f, -1f)) * pattern.radius;
        Array.Sort(cuts, (a, b) => (a.mid - start).sqrMagnitude.CompareTo((b.mid - start).sqrMagnitude));
        var points = new Vector3[cuts.Length * 6];
        var directions = new Vector3[points.Length];
        var colors = new Color[cuts.Length * 6];
        lineIndices = new int[cuts.Length * 12];
        Color tint = full ? new Color(1f, 0.57f, 0.085f) : Color.Lerp(spotColor, Color.white, 0.38f);
        tint.a = 1f;
        for (int i = 0; i < cuts.Length; i++)
        {
            var cut = cuts[i];
            Vector3 along = (cut.b - cut.a).normalized;
            Vector3 midNormal = (cut.normal + cut.oppositeNormal).normalized;
            Vector3 lift = midNormal * (pattern.radius * 0.007f);
            for (int j = 0; j < 3; j++)
            {
                int v = i * 6 + j * 2;
                // 体素直角两侧分别贴住相邻三角面，避免用一张平面穿过凹角。
                Vector3 normal = j == 1 ? midNormal : j == 0 ? cut.oppositeNormal : cut.normal;
                Vector3 offset = lift + Vector3.Cross(normal, along) * (pattern.radius * 0.03f * (j - 1));
                points[v] = cut.a + offset - along * 0.01f;
                points[v + 1] = cut.b + offset + along * 0.01f;
                directions[v] = directions[v + 1] = normal;
                colors[v] = colors[v + 1] = j == 1 ? tint : Color.clear;
                if (j == 2) continue;
                int n = i * 12 + j * 6;
                lineIndices[n] = v;
                lineIndices[n + 1] = lineIndices[n + 4] = v + 1;
                lineIndices[n + 2] = lineIndices[n + 3] = v + 2;
                lineIndices[n + 5] = v + 3;
            }
        }
        mesh.vertices = points;
        mesh.normals = directions;
        mesh.colors = colors;
        mesh.subMeshCount = 2;
        mesh.RecalculateBounds();
        renderer.sharedMaterials = new[] { source.sharedMaterial, light };
        var border = new MaterialPropertyBlock();
        border.SetColor("_Color_1", new Color(0.12f, 0.045f, 0.025f));
        border.SetColor("_Color_2", new Color(0.12f, 0.045f, 0.025f));
        renderer.SetPropertyBlock(border, 0);
    }

    /// <summary>以世界坐标积分每片的质心，绕本片局部轴翻转。第二次触地后停稳。</summary>
    private struct Flight
    {
        public Vector3 center, velocity, axis;
        public Quaternion rotation, impact, restingPose;
        public float spin, restTime, impactTime, bounceTime, clearance, radius;
        public int hits;
    }

    /// <summary>以爆开时的姿态发射，随机流与抽取结果隔离。</summary>
    private void BuildFlights()
    {
        var random = new System.Random(source.GetHashCode());
        var space = view.transform;
        var basis = space.localToWorldMatrix;
        worldUp = new Vector3(basis.m10, basis.m11, basis.m12);
        flights = new Flight[PieceCount];
        for (int i = 0; i < flights.Length; i++)
        {
            Vector3 dir = space.TransformDirection((pattern.pivots[i] - pattern.center).normalized);
            float speed = (full ? 1.95f : 1.6f) + (float)random.NextDouble() * 1.35f;
            flights[i] = new Flight
            {
                center = space.TransformPoint(pattern.pivots[i]),
                velocity = new Vector3(dir.x * speed, 1.98f + dir.y * 0.96f, dir.z * speed * 0.47f),
                axis = space.InverseTransformDirection(new Vector3(dir.z, (float)random.NextDouble() - 0.5f, -dir.x).normalized),
                rotation = Quaternion.identity,
                spin = 390f + (float)random.NextDouble() * 490f
            };
            float radius = 0;
            foreach (var corner in pattern.corners[i])
                radius = Mathf.Max(radius, basis.MultiplyVector(corner).sqrMagnitude);
            flights[i].radius = Mathf.Sqrt(radius);
            ResolveGround(i, ref flights[i], 0);
        }
    }

    /// <summary>用旋转后最低的真实壳角接触地面。第一跳耗散切向速度和自旋，落稳后才开始淡出。</summary>
    private void ResolveGround(int i, ref Flight flight, float time)
    {
        Vector3 up = Quaternion.Inverse(flight.rotation) * worldUp;
        float bottom = 0;
        foreach (var corner in pattern.corners[i])
            bottom = Mathf.Min(bottom, Vector3.Dot(corner, up));
        float support = floorY - bottom;
        flight.clearance = Mathf.Max(0, flight.center.y - support);
        if (flight.clearance > 0) return;
        flight.center.y = support;
        if (flight.velocity.y >= 0) return;
        if (++flight.hits == 1)
        {
            flight.velocity = new Vector3(flight.velocity.x * 0.46f,
                Mathf.Max(0.67f, -flight.velocity.y * 0.29f), flight.velocity.z * 0.46f);
            // 弧形壳片在回弹时翻向最近的平放姿态，避免最后停在竖直的薄边上。
            flight.impactTime = time;
            flight.bounceTime = 2f * flight.velocity.y / Gravity;
            flight.impact = flight.rotation;
            Vector3 face = flight.rotation * (pattern.pivots[i] - pattern.center).normalized;
            Vector3 normal = worldUp.normalized;
            if (Vector3.Dot(face, normal) < 0) normal = -normal;
            flight.restingPose = Quaternion.FromToRotation(face, normal) * flight.rotation;
        }
        else
        {
            flight.restTime = time;
            flight.velocity = Vector3.zero;
        }
    }

    /// <summary>限制长帧的物理步长，在原位置附近只更新接触高度，不创建刚体或修改场景碰撞层。</summary>
    private void Advance(float time)
    {
        while (elapsed < time)
        {
            float next = Mathf.Min(time, elapsed + 1f / 60f);
            float dt = next - elapsed;
            for (int i = 0; i < flights.Length; i++)
            {
                ref Flight f = ref flights[i];
                if (f.hits >= 2) continue;
                f.center += f.velocity * dt + Vector3.down * (0.5f * Gravity * dt * dt);
                f.velocity.y -= Gravity * dt;
                f.rotation = f.hits == 0
                    ? Quaternion.AngleAxis(f.spin * next, f.axis)
                    : Quaternion.Slerp(f.impact, f.restingPose, (next - f.impactTime) / f.bounceTime);
                ResolveGround(i, ref f, next);
            }
            elapsed = next;
        }
    }

    /// <summary>按最低壳角的离地距离收紧软影，接触时最深。顶点透明度和对应壳片一起消退。</summary>
    private void SetContact(int i, in Matrix4x4 toLocal, float alpha)
    {
        ref Flight f = ref flights[i];
        int start = pattern.vertices.Length + i * 4;
        float height = Mathf.Clamp01(f.clearance / 0.15f);
        float radius = f.radius * Mathf.Lerp(1.45f, 2.1f, height);
        Vector3 foot = toLocal.MultiplyPoint3x4(new Vector3(f.center.x, floorY, f.center.z));
        Vector3 x = toLocal.MultiplyVector(Vector3.right * radius);
        Vector3 z = toLocal.MultiplyVector(Vector3.forward * radius);
        positions[start] = foot - x - z;
        positions[start + 1] = foot + x - z;
        positions[start + 2] = foot + x + z;
        positions[start + 3] = foot - x + z;
        byte strength = (byte)Mathf.RoundToInt(176f * alpha * (1f - height));
        var shadow = new Color32(0, 0, 0, strength);
        for (int j = 0; j < 4; j++) opacity[start + j] = shadow;
    }

    /// <summary>独立计算各片触地后的透明度，碎片保持原尺寸，全部淡完即回收网格。</summary>
    public void Fly(float time)
    {
        if (disposed || !burst || view == null) return;
        Advance(Mathf.Min(time, Lifetime));
        Matrix4x4 toLocal = view.transform.worldToLocalMatrix;
        bool visible = false;
        for (int i = 0; i < PieceCount; i++)
        {
            ref Flight f = ref flights[i];
            float fade = f.hits < 2 ? 0 : Mathf.InverseLerp(0.035f, 0.31f, time - f.restTime);
            float alpha = 1f - Mathf.SmoothStep(0, 1, fade);
            visible |= alpha > 0;
            SetContact(i, toLocal, alpha);
            byte brightness = (byte)Mathf.RoundToInt(255f * Mathf.Lerp(0.66f, 1f, (f.center.y - floorY) / 0.17f));
            var tint = new Color32(brightness, brightness, brightness, (byte)Mathf.RoundToInt(255f * alpha));
            Vector3 center = toLocal.MultiplyPoint3x4(f.center);
            var transform = Matrix4x4.TRS(center, f.rotation, Vector3.one) * Matrix4x4.Translate(-pattern.pivots[i]);
            for (int j = pattern.offsets[i]; j < pattern.offsets[i + 1]; j += 3)
            {
                positions[j] = transform.MultiplyPoint3x4(pattern.vertices[j]);
                positions[j + 1] = transform.MultiplyPoint3x4(pattern.vertices[j + 1]);
                positions[j + 2] = transform.MultiplyPoint3x4(pattern.vertices[j + 2]);
                normals[j] = normals[j + 1] = normals[j + 2] = f.rotation * pattern.normals[j];
                opacity[j] = opacity[j + 1] = opacity[j + 2] = tint;
            }
        }
        if (!visible || time >= Lifetime)
        {
            Dispose();
            return;
        }
        mesh.vertices = positions;
        mesh.normals = normals;
        mesh.colors32 = opacity;
        mesh.RecalculateBounds();
    }
    #endregion

    #region 原蛋网格分片
    /// <summary>两片的共边及其相邻表面的向外法线。</summary>
    private struct Cut
    {
        public Vector3 a, b, mid, normal, oppositeNormal;
    }

    /// <summary>按源网格缓存纯几何数据，弱引用防止阻碍场景卸载。</summary>
    private sealed class Pattern
    {
        public readonly Vector3 center;
        public readonly float radius;
        public readonly List<Cut> cuts = new();
        public readonly Vector3[][] corners = new Vector3[PieceCount][];
        public readonly Vector3[] pivots = new Vector3[PieceCount];
        public readonly int[] offsets = new int[PieceCount + 1];
        public readonly Vector3[] vertices, normals;
        public readonly Vector2[] uv;
        public readonly int[] indices;
        public readonly int[] contactIndices = new int[PieceCount * 6];

        /// <summary>先按原壳共边分区，再反向生成内壳并封闭断面，保持体素外形和斑纹。</summary>
        public Pattern(Mesh model)
        {
            var points = model.vertices;
            var tex = model.uv;
            var tris = model.triangles;
            center = model.bounds.center;
            radius = model.bounds.extents.y;
            int[] adjacent = FindNeighbours(points, tris);
            var groups = Partition(points, tris, adjacent);
            var faceNormals = new Vector3[tris.Length / 3];
            var borders = new bool[tris.Length];
            int count = tris.Length * 2;
            for (int k = 0; k < tris.Length; k++)
            {
                if (k % 3 == 0)
                {
                    var a = points[tris[k]];
                    faceNormals[k / 3] = Vector3.Cross(points[tris[k + 1]] - a, points[tris[k + 2]] - a).normalized;
                }
                borders[k] = adjacent[k] < 0 || groups[adjacent[k] / 3] != groups[k / 3];
                if (borders[k]) count += 6;
            }
            vertices = new Vector3[count];
            normals = new Vector3[count];
            // UV 尾部为每片的软影预留四个顶点，和实体部分的索引互不相交。
            uv = new Vector2[count + PieceCount * 4];
            indices = new int[count];
            int cursor = 0;
            for (int piece = 0; piece < PieceCount; piece++)
            {
                for (int k = 0; k < tris.Length; k++)
                {
                    if (groups[k / 3] != piece) continue;
                    if (k % 3 != 0 && !borders[k]) continue;
                    int next = k % 3 == 2 ? k - 2 : k + 1;
                    Vector3 a = points[tris[k]], b = points[tris[next]];
                    Vector3 normal = faceNormals[k / 3];
                    Vector2 palette = tex.Length == 0 ? Vector2.zero : tex[tris[k]];
                    Vector3 innerA = Vector3.Lerp(a, center, 0.12f);
                    Vector3 innerB = Vector3.Lerp(b, center, 0.12f);
                    if (k % 3 == 0)
                    {
                        Vector3 c = points[tris[k + 2]];
                        Vector3 innerC = Vector3.Lerp(c, center, 0.12f);
                        AddTriangle(ref cursor, a, b, c, normal, palette);
                        AddTriangle(ref cursor, innerA, innerC, innerB, -normal, palette);
                    }
                    if (!borders[k]) continue;
                    Vector3 side = Vector3.Cross(a - b, innerB - b).normalized;
                    AddTriangle(ref cursor, b, a, innerB, side, palette);
                    AddTriangle(ref cursor, innerB, a, innerA, side, palette);
                    if (adjacent[k] < 0 || groups[adjacent[k] / 3] < piece)
                    {
                        cuts.Add(new Cut
                        {
                            a = a, b = b, mid = (a + b) * 0.5f, normal = normal,
                            oppositeNormal = adjacent[k] < 0 ? normal : faceNormals[adjacent[k] / 3]
                        });
                    }
                }
                offsets[piece + 1] = cursor;
                for (int k = offsets[piece]; k < cursor; k++) pivots[piece] += vertices[k];
                pivots[piece] /= Mathf.Max(1, cursor - offsets[piece]);
                // 硬边和封边产生大量重复顶点，仅缓存去重后相对于本片中心的位置。
                var unique = new HashSet<Vector3>();
                for (int k = offsets[piece]; k < cursor; k++) unique.Add(vertices[k] - pivots[piece]);
                corners[piece] = new Vector3[unique.Count];
                unique.CopyTo(corners[piece]);

                int v = count + piece * 4;
                uv[v] = new Vector2(-1, -1);
                uv[v + 1] = new Vector2(1, -1);
                uv[v + 2] = new Vector2(1, 1);
                uv[v + 3] = new Vector2(-1, 1);
                int t = piece * 6;
                contactIndices[t] = contactIndices[t + 3] = v;
                contactIndices[t + 1] = v + 1;
                contactIndices[t + 2] = contactIndices[t + 4] = v + 2;
                contactIndices[t + 5] = v + 3;
            }
        }

        /// <summary>原蛋每个面的三个顶点均采样同一调色板位置，断面也继承该采样点。</summary>
        private void AddTriangle(ref int cursor, Vector3 a, Vector3 b, Vector3 c, Vector3 normal, Vector2 palette)
        {
            vertices[cursor] = a;
            vertices[cursor + 1] = b;
            vertices[cursor + 2] = c;
            for (int i = 0; i < 3; i++, cursor++)
            {
                indices[cursor] = cursor;
                normals[cursor] = normal;
                uv[cursor] = palette;
            }
        }

        /// <summary>按位置配对有向边，跨越模型因硬边法线或 UV 分离而重复的顶点。</summary>
        private static int[] FindNeighbours(Vector3[] points, int[] tris)
        {
            var edges = new Dictionary<(Vector3, Vector3), int>();
            var adjacent = new int[tris.Length];
            Array.Fill(adjacent, -1);
            for (int k = 0; k < tris.Length; k++)
            {
                Vector3 a = points[tris[k]], b = points[tris[k % 3 == 2 ? k - 2 : k + 1]];
                if (edges.TryGetValue((b, a), out int opposite))
                {
                    adjacent[k] = opposite;
                    adjacent[opposite] = k;
                }
                else edges[(a, b)] = k;
            }
            return adjacent;
        }

        /// <summary>在球面均匀选种，沿三角面邻接关系同时扩展，令每片保持连通。</summary>
        private int[] Partition(Vector3[] points, int[] tris, int[] adjacent)
        {
            var directions = new Vector3[tris.Length / 3];
            var groups = new int[directions.Length];
            Array.Fill(groups, -1);
            var queue = new Queue<int>();
            for (int i = 0; i < directions.Length; i++)
            {
                int k = i * 3;
                directions[i] = ((points[tris[k]] + points[tris[k + 1]] + points[tris[k + 2]]) / 3f - center).normalized;
            }
            for (int i = 0; i < PieceCount; i++)
            {
                float y = 1f - (2f * i + 1f) / PieceCount;
                float r = Mathf.Sqrt(1f - y * y);
                float angle = i * 2.399963f;
                var dir = new Vector3(r * Mathf.Cos(angle), y, r * Mathf.Sin(angle));
                int seed = -1;
                float best = -2f;
                for (int j = 0; j < directions.Length; j++)
                {
                    float score = Vector3.Dot(dir, directions[j]);
                    if (groups[j] >= 0 || score <= best) continue;
                    seed = j;
                    best = score;
                }
                if (seed < 0) break;
                groups[seed] = i;
                queue.Enqueue(seed);
            }
            while (queue.Count > 0)
            {
                int face = queue.Dequeue();
                for (int i = 0; i < 3; i++)
                {
                    int edge = adjacent[face * 3 + i];
                    if (edge < 0 || groups[edge / 3] >= 0) continue;
                    groups[edge / 3] = groups[face];
                    queue.Enqueue(edge / 3);
                }
            }
            return groups;
        }
    }
    #endregion
}
