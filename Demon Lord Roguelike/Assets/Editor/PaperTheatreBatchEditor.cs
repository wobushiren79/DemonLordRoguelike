using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Unity.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

/// <summary>在战斗变体烘焙剧场网格，建筑源件和所有独立运动的挂点仍可编辑。</summary>
public static class PaperTheatreBatchEditor
{
    #region 资源与数据
    private const string Prefab = "Assets/LoadResources/FightScene/FightScene_PaperCastleTheatre_1.prefab";
    private const string Archive = "Assets/LoadResources/Fbx/Building/Theatre/PaperCastleTheatre_CombinedMeshes.asset";
    private const string Building = "Assets/LoadResources/Prefabs/Theatre/Building_Theatre_PaperCastle_1.prefab";
    private const string SourceModel = "Assets/LoadResources/Fbx/Building/Theatre/Building_Theatre_PaperCastle_1.fbx";
    private const string Container = "Battle combined theatre";
    private const string SurfaceShader = "Game/Scene/PaperTheatreBatchLit";

    [Serializable]
    private sealed class Manifest
    {
        public string[] disabled = Array.Empty<string>();
        public string[] sourceIds = Array.Empty<string>();
    }

    private sealed class Raw
    {
        public Vector3[] p, n;
        public Vector4[] t;
        public Color[] colors;
        public Vector4[][] uv = new Vector4[8][];
        public int[][] faces;
        public int columns, rows;
        public bool bench, backdrop;
        public readonly Dictionary<int, int[]> reduced = new Dictionary<int, int[]>();
    }

    private sealed class Batch
    {
        public string key;
        public Transform anchor;
        public Material material;
        public MeshRenderer source;
        public bool shadow;
        public bool doubleSided;
        public bool packed;
        public readonly List<Texture> maps = new List<Texture>();
        public readonly Dictionary<(Vector3, Vector3), int> shadowVertices = new Dictionary<(Vector3, Vector3), int>();
        public readonly List<Vector3> p = new List<Vector3>(), n = new List<Vector3>();
        public readonly List<Vector4> t = new List<Vector4>();
        public readonly List<Color> colors = new List<Color>();
        public readonly List<Vector4>[] uv = Enumerable.Range(0, 8).Select(_ => new List<Vector4>()).ToArray();
        public readonly List<int> faces = new List<int>();
    }
    #endregion

    #region 编辑和回读
    /// <summary>从已保存的建筑部件重建正式战斗网格，结果输出到 Unity 控制台。</summary>
    [MenuItem("游戏/场景工具/重建纸城堡剧场战斗网格")]
    private static void RebuildFromMenu()
    {
        Debug.Log(Apply());
    }

    /// <summary>按正式变体的最终位置重新烘焙，保留既有网格子资产 ID，并恢复上次参与烘焙的源。</summary>
    public static string Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("请在编辑模式下重建剧场战斗网格。");
        var currentStage = PrefabStageUtility.GetCurrentPrefabStage();
        if (currentStage && currentStage.scene.isDirty && (currentStage.assetPath == Building || currentStage.assetPath == Prefab))
            throw new InvalidOperationException("请先保存正在编辑的剧场预制体，再重建战斗网格。");
        var original = AssetDatabase.LoadAssetAtPath<GameObject>(Prefab);
        if (!original || !AssetDatabase.LoadAssetAtPath<GameObject>(Building) || !AssetDatabase.LoadAssetAtPath<GameObject>(SourceModel))
            throw new InvalidOperationException("剧场战斗变体、建筑预制体或源 FBX 缺失，已停止重建。");
        var surfaceShader = Shader.Find(SurfaceShader);
        if (!surfaceShader || ShaderUtil.ShaderHasError(surfaceShader))
            throw new InvalidOperationException("剧场合批着色器缺失或存在编译错误。");
        var stage = PrefabUtility.LoadPrefabContents(Prefab);
        try
        {
            var library = AssetDatabase.LoadAssetAtPath<TextAsset>(Archive);
            if (library == null && AssetDatabase.LoadMainAssetAtPath(Archive) != null)
                throw new InvalidOperationException($"合批目标已有不同类型资产：{Archive}");
            var previous = library ? JsonUtility.FromJson<Manifest>(library.text) : new Manifest();
            var remove = stage.GetComponentsInChildren<Transform>(true).Where(t => t.name == Container).ToArray();
            if (previous?.disabled == null || (remove.Length > 0 && previous.disabled.Length == 0))
                throw new InvalidOperationException("已有合批节点的源清单缺失，已停止重建。");
            foreach (var item in remove)
                Object.DestroyImmediate(item.gameObject);
            var ids = new Dictionary<string,string>();
            var assetRenderers = original.GetComponentsInChildren<MeshRenderer>(true);
            var objectIds = new GlobalObjectId[assetRenderers.Length];
            GlobalObjectId.GetGlobalObjectIdsSlow(assetRenderers, objectIds);
            for (int i = 0; i < assetRenderers.Length; i++)
            {
                string id = objectIds[i].ToString();
                if (!ids.TryAdd(id, AnimationUtility.CalculateTransformPath(assetRenderers[i].transform, original.transform)))
                    ids[id] = null;
            }
            for (int i = 0; i < previous.disabled.Length; i++)
            {
                string path = previous.disabled[i];
                if (previous.sourceIds != null && i < previous.sourceIds.Length && !string.IsNullOrEmpty(previous.sourceIds[i])
                    && ids.TryGetValue(previous.sourceIds[i], out var moved) && !string.IsNullOrEmpty(moved))
                    path = moved;
                var old = stage.transform.Find(path);
                if (old && old.TryGetComponent<MeshRenderer>(out var source))
                    source.enabled = true;
            }

            ValidateSources(stage);
            var animated = CollectAnimated(stage);
            var cache = new Dictionary<Mesh, Raw>();
            var batches = new Dictionary<string, Batch>();
            var originals = new List<MeshRenderer>();
            foreach (var renderer in stage.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!renderer.enabled || !renderer.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh)
                    continue;
                if (!TryAnchor(stage.transform, renderer, animated, out Transform anchor))
                    continue;
                var mesh = filter.sharedMesh;
                var materials = renderer.sharedMaterials;
                if (materials.Length != mesh.subMeshCount || materials.Any(m => !m || m.renderQueue > 2500 || m.IsKeywordEnabled("_ALPHATEST_ON")))
                    continue;
                if (Enumerable.Range(0, mesh.subMeshCount).Any(i => mesh.GetTopology(i) != MeshTopology.Triangles))
                    continue;
                if (!cache.TryGetValue(mesh, out var raw))
                    cache[mesh] = raw = Read(mesh);
                for (int sub = 0; sub < materials.Length; sub++)
                {
                    var mat = materials[sub];
                    if (renderer.shadowCastingMode != ShadowCastingMode.ShadowsOnly)
                        Add(batches, stage.transform, anchor, renderer, raw, sub, mat, false);
                    if (renderer.shadowCastingMode != ShadowCastingMode.Off && !raw.backdrop && !EmbeddedLampDetail(renderer.transform))
                        Add(batches, stage.transform, anchor, renderer, raw, sub, mat, true);
                }
                originals.Add(renderer);
            }
            if (originals.Count < 20)
                throw new InvalidOperationException($"仅发现 {originals.Count} 个可合批源件。");
            string[] paths = originals.Select(r => AnimationUtility.CalculateTransformPath(r.transform, stage.transform)).ToArray();
            if (paths.Distinct().Count() != paths.Length || paths.Where((path, i) => stage.transform.Find(path) != originals[i].transform).Any())
                throw new InvalidOperationException("源路径重复，无法安全回读渲染器。");

            var pathIds = ids.Where(pair => pair.Value != null).GroupBy(pair => pair.Value)
                .Where(group => group.Count() == 1).ToDictionary(group => group.Key, group => group.First().Key);
            var manifestData = new Manifest { disabled = paths, sourceIds = paths.Select(path => pathIds.TryGetValue(path, out var id) ? id : "").ToArray() };
            var manifest = new TextAsset(JsonUtility.ToJson(manifestData, true)) { name = "PaperCastleTheatre_CombinedMeshes" };
            if (!library)
            {
                library = manifest;
                AssetDatabase.CreateAsset(library, Archive);
            }
            else
            {
                EditorUtility.CopySerialized(manifest, library);
                EditorUtility.SetDirty(library);
                Object.DestroyImmediate(manifest);
            }
            var oldMeshes = AssetDatabase.LoadAllAssetsAtPath(Archive).OfType<Mesh>().ToDictionary(m => m.name);
            var oldMaterials = AssetDatabase.LoadAllAssetsAtPath(Archive).OfType<Material>().ToDictionary(m => m.name);
            var surfaces = new List<Material>();
            foreach (var batch in batches.Values.OrderBy(b => b.key, StringComparer.Ordinal))
            {
                if (batch.packed)
                    AssignSurface(batch, surfaceShader, library, oldMaterials, surfaces);
                if (!oldMeshes.TryGetValue(batch.key, out var baked))
                {
                    baked = new Mesh { name = batch.key };
                    AssetDatabase.AddObjectToAsset(baked, library);
                }
                else
                    oldMeshes.Remove(batch.key);
                Bake(batch, baked);
                EditorUtility.SetDirty(baked);
                MakeRenderer(batch, baked);
            }
            foreach (var r in originals)
                r.enabled = false;
            AssetDatabase.SaveAssets();
            PrefabUtility.SaveAsPrefabAsset(stage, Prefab, out bool saved);
            if (!saved)
                throw new InvalidOperationException("保存剧场战斗变体失败。");
            foreach (Mesh stale in oldMeshes.Values)
                Object.DestroyImmediate(stale, true);
            foreach (Material stale in oldMaterials.Values)
                Object.DestroyImmediate(stale, true);
            AssetDatabase.SaveAssets();
            return $"源渲染器 {originals.Count}，生成 {batches.Count} 份网格。\n{Report(stage)}";
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(stage);
        }
    }

    /// <summary>重新加载正式 prefab，分别检查昼夜活动渲染器、材质槽和单面或双面投影。</summary>
    public static string Verify()
    {
        var stage = PrefabUtility.LoadPrefabContents(Prefab);
        try { return Report(stage); }
        finally { PrefabUtility.UnloadPrefabContents(stage); }
    }

    /// <summary>在改写任何资产前检查昼夜根、嵌套预制体、源网格和首次遇到的每个材质着色器。</summary>
    private static void ValidateSources(GameObject stage)
    {
        foreach (string branch in new[] { "Shared", "Details/Day", "Details/Night" })
            if (!stage.transform.Find(branch))
                throw new InvalidOperationException($"缺少剧场分支 {branch}，已停止重建。");
        if (stage.GetComponentsInChildren<Transform>(true).Any(t => PrefabUtility.GetPrefabInstanceStatus(t.gameObject) == PrefabInstanceStatus.MissingAsset))
            throw new InvalidOperationException("剧场含有丢失的嵌套预制体。");
        var shaders = new HashSet<Shader>();
        foreach (var renderer in stage.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (!renderer.enabled)
                continue;
            string path = AnimationUtility.CalculateTransformPath(renderer.transform, stage.transform);
            if (!renderer.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh || filter.sharedMesh.vertexCount == 0)
                throw new InvalidOperationException($"剧场源件 {path} 的网格缺失或为空。");
            var materials = renderer.sharedMaterials;
            if (materials.Length == 0 || materials.Any(m => !m || !m.shader || m.shader.name == "Hidden/InternalErrorShader"))
                throw new InvalidOperationException($"剧场源件 {path} 的材质或着色器缺失。");
            foreach (var material in materials)
                if (shaders.Add(material.shader) && ShaderUtil.ShaderHasError(material.shader))
                    throw new InvalidOperationException($"剧场源件 {path} 使用的着色器 {material.shader.name} 编译失败。");
        }
    }

    /// <summary>统计各分支的显示和阴影槽，报告独立运动的云、线和灯光。</summary>
    private static string Report(GameObject stage)
    {
        var report = new StringBuilder();
        var branches = stage.transform.Find("Details");
        var active = branches.Cast<Transform>().Select(t => t.gameObject.activeSelf).ToArray();
        foreach (string name in new[] { "Day", "Night" })
        {
            foreach (Transform b in branches)
                b.gameObject.SetActive(b.name == name);
            var renderers = stage.GetComponentsInChildren<MeshRenderer>().Where(r => r.enabled).ToArray();
            int forward = renderers.Where(r => r.shadowCastingMode != ShadowCastingMode.ShadowsOnly).Sum(r => r.sharedMaterials.Length);
            int shadows = renderers.Where(r => r.shadowCastingMode != ShadowCastingMode.Off).Sum(r => r.sharedMaterials.Length);
            report.AppendLine($"{name}：可见材质槽 {forward}，投影槽 {shadows}，活动渲染器 {renderers.Length}，真实灯 {stage.GetComponentsInChildren<Light>().Length}。");
        }
        for (int i = 0; i < branches.childCount; i++)
            branches.GetChild(i).gameObject.SetActive(active[i]);
        return report.ToString();
    }
    #endregion

    #region 变换与渲染分组
    /// <summary>检索原生场景动画的所有运动通道，让云板、吊线及其投影保持独立。</summary>
    private static HashSet<Transform> CollectAnimated(GameObject root)
    {
        var animated = new HashSet<Transform>();
        foreach (var animation in root.GetComponentsInChildren<Animation>(true))
        {
            if (!animation.clip)
                continue;
            foreach (var binding in AnimationUtility.GetCurveBindings(animation.clip))
            {
                Transform target = string.IsNullOrEmpty(binding.path) ? animation.transform : animation.transform.Find(binding.path);
                if (target)
                    animated.Add(target);
            }
        }
        return animated;
    }

    /// <summary>共享静物、昼夜布景、左右古灯挂钩、俯仰轴和各自油碗分别保留变换空间。</summary>
    private static bool TryAnchor(Transform root, MeshRenderer renderer, HashSet<Transform> animated, out Transform anchor)
    {
        anchor = null;
        if (renderer.HasPropertyBlock() || renderer.lightmapIndex < 0xFFFE && renderer.lightmapIndex >= 0)
            return false;
        for (Transform t = renderer.transform; t && t != root; t = t.parent)
        {
            if (animated.Contains(t) || t.GetComponents<Component>().Any(c => c is IConstraint)
                || t.name.Contains("Wick_flame") || t.name == Container)
                return false;
            if (!t.gameObject.activeSelf && !(t.parent && t.parent.name == "Details"))
                return false;
            if (anchor)
                continue;
            if (t.name.EndsWith("_Oil_bowl_gimbal", StringComparison.Ordinal)
                || t.name.EndsWith("_Pitch_paired_trunnions", StringComparison.Ordinal)
                || t.name.EndsWith("_Reflector_beam_pin", StringComparison.Ordinal)
                || (t.parent && t.parent.name == "Details"))
                anchor = t;
        }
        if (!anchor)
            anchor = root;
        return true;
    }

    /// <summary>朝内的油碗、凸点和细包边被灯罩包住，仅使用灯壳、吊架和销轴投影。</summary>
    private static bool EmbeddedLampDetail(Transform part)
    {
        string name = part.name;
        if (name.IndexOf("Raised_bell_seam", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Hand_set_stud", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("chased_rim_fillet", StringComparison.OrdinalIgnoreCase) >= 0)
            return true;
        for (Transform t = part; t; t = t.parent)
            if (t.name.EndsWith("_Oil_bowl_gimbal", StringComparison.Ordinal))
                return true;
        return false;
    }

    /// <summary>仅将项目中基本的金属度工作流 Lit 材质装入同组。其它特效仍由原材质绘制。</summary>
    private static bool CanPack(Material material)
    {
        if (material.shader.name != "Universal Render Pipeline/Lit" || material.renderQueue != 2000
            || material.GetFloat("_Surface") != 0 || material.GetFloat("_WorkflowMode") != 1
            || material.shaderKeywords.Any(k => k != "_SPECULARHIGHLIGHTS_OFF" && k != "_ENVIRONMENTREFLECTIONS_OFF"))
            return false;
        Texture map = material.GetTexture("_BaseMap");
        return !map || (map.filterMode == FilterMode.Bilinear && map.wrapModeU == TextureWrapMode.Repeat
            && map.wrapModeV == TextureWrapMode.Repeat && map.anisoLevel <= 1 && map.mipMapBias == 0);
    }

    /// <summary>一份多贴图 Lit 材质直接引用原贴图，保留尺寸、平铺和 mip，子资产可以独立回读。</summary>
    private static void AssignSurface(Batch batch, Shader shader, TextAsset library, Dictionary<string,Material> previous, List<Material> surfaces)
    {
        var source = batch.material;
        bool SameSettings(Material surface)
        {
            if (surface.GetFloat("_Cull") != source.GetFloat("_Cull")
                || surface.IsKeywordEnabled("_SPECULARHIGHLIGHTS_OFF") != source.IsKeywordEnabled("_SPECULARHIGHLIGHTS_OFF")
                || surface.IsKeywordEnabled("_ENVIRONMENTREFLECTIONS_OFF") != source.IsKeywordEnabled("_ENVIRONMENTREFLECTIONS_OFF"))
                return false;
            for (int i = 0; i < 8; i++)
                if (surface.GetTexture($"_Map{i}") != (i < batch.maps.Count ? batch.maps[i] : null))
                    return false;
            return true;
        }
        var shared = surfaces.Find(SameSettings);
        if (shared)
        {
            batch.material = shared;
            return;
        }
        string name = $"Surface.{batch.key}";
        if (!previous.TryGetValue(name, out var packed))
        {
            packed = new Material(shader) { name = name };
            AssetDatabase.AddObjectToAsset(packed, library);
        }
        else
            previous.Remove(name);
        packed.shader = shader;
        packed.SetFloat("_Cull", source.GetFloat("_Cull"));
        foreach (string keyword in new[] { "_SPECULARHIGHLIGHTS_OFF", "_ENVIRONMENTREFLECTIONS_OFF" })
        {
            if (source.IsKeywordEnabled(keyword))
                packed.EnableKeyword(keyword);
            else
                packed.DisableKeyword(keyword);
        }
        for (int i = 0; i < 8; i++)
            packed.SetTexture($"_Map{i}", i < batch.maps.Count ? batch.maps[i] : null);
        batch.material = packed;
        surfaces.Add(packed);
        EditorUtility.SetDirty(packed);
    }

    /// <summary>合并同一空间和状态的颜色网格，另按剔面模式集中完全不透明的阴影三角面。</summary>
    private static void Add(Dictionary<string,Batch> batches, Transform root, Transform anchor, MeshRenderer source,
        Raw raw, int sub, Material material, bool shadow)
    {
        bool twoSided = source.shadowCastingMode == ShadowCastingMode.TwoSided
            || (material.HasProperty("_Cull") && Mathf.RoundToInt(material.GetFloat("_Cull")) == 0);
        bool pack = !shadow && CanPack(material);
        string matKey = shadow ? $"casters-{(twoSided ? "two" : "one")}" : material.name;
        if (pack)
            matKey = $"Paint-C{material.GetFloat("_Cull")}-S{material.IsKeywordEnabled("_SPECULARHIGHLIGHTS_OFF")}-E{material.IsKeywordEnabled("_ENVIRONMENTREFLECTIONS_OFF")}";
        string anchorPath = AnimationUtility.CalculateTransformPath(anchor, root);
        string key = $"{anchorPath.Replace('/','~')}#{matKey}#{source.gameObject.layer}.{source.renderingLayerMask}";
        if (!shadow)
            key = $"{key}.{source.receiveShadows}.{source.lightProbeUsage}.{source.reflectionProbeUsage}.{source.sortingLayerID}.{source.sortingOrder}";
        Texture texture = pack ? material.GetTexture("_BaseMap") : null;
        if (pack)
        {
            string bankKey = key;
            int bank = 0;
            do
            {
                key = $"{bankKey}-B{bank++}";
            } while (batches.TryGetValue(key, out var existing) && texture && existing.maps.Count == 8 && !existing.maps.Contains(texture));
        }
        if (!batches.TryGetValue(key, out var batch))
        {
            batch = new Batch { key = key, anchor = anchor, material = material, source = source, shadow = shadow, doubleSided = twoSided, packed = pack };
            batches.Add(key, batch);
        }
        if (texture && !batch.maps.Contains(texture))
            batch.maps.Add(texture);
        Color tint = pack ? material.GetColor("_BaseColor") : Color.white;
        if (pack && QualitySettings.activeColorSpace == ColorSpace.Linear)
            tint = tint.linear;
        var tintSlot = new Vector4(tint.r, tint.g, tint.b, texture ? batch.maps.IndexOf(texture) : -1);
        var finish = pack ? new Vector4(material.GetFloat("_Metallic"), material.GetFloat("_Smoothness"), 0, 0) : Vector4.zero;
        var scale = pack ? material.GetTextureScale("_BaseMap") : Vector2.one;
        var shift = pack ? material.GetTextureOffset("_BaseMap") : Vector2.zero;
        var m = anchor.worldToLocalMatrix * source.localToWorldMatrix;
        var normalMatrix = m.inverse.transpose;
        var map = new Dictionary<int,int>();
        var indices = FacesForPass(raw, sub, shadow);
        bool flipped = m.determinant < 0;
        for (int offset = 0; offset < indices.Length; offset++)
        {
            int corner = offset % 3;
            int at = flipped && corner != 0 ? offset + (corner == 1 ? 1 : -1) : offset;
            int old = indices[at];
            if (!map.TryGetValue(old, out int id))
            {
                Vector3 position = m.MultiplyPoint3x4(raw.p[old]);
                Vector3 normal = raw.n == null ? Vector3.up : normalMatrix.MultiplyVector(raw.n[old]).normalized;
                if (shadow && batch.shadowVertices.TryGetValue((position, normal), out id))
                {
                    map[old] = id;
                    batch.faces.Add(id);
                    continue;
                }
                id = batch.p.Count;
                map[old] = id;
                batch.p.Add(position);
                batch.n.Add(normal);
                if (shadow)
                    batch.shadowVertices[(position, normal)] = id;
                else if (pack)
                {
                    Vector4 uv = raw.uv[0] == null ? Vector4.zero : raw.uv[0][old];
                    batch.uv[0].Add(new Vector4(uv.x * scale.x + shift.x, uv.y * scale.y + shift.y, 0, 0));
                    batch.uv[6].Add(tintSlot);
                    batch.uv[7].Add(finish);
                }
                else
                {
                    Vector4 tangent = raw.t == null ? new Vector4(1,0,0,1) : raw.t[old];
                    Vector3 dir = m.MultiplyVector(new Vector3(tangent.x,tangent.y,tangent.z)).normalized;
                    batch.t.Add(new Vector4(dir.x, dir.y, dir.z, flipped ? -tangent.w : tangent.w));
                    AppendOptional(batch.colors, raw.colors, id, old, Color.white);
                    for (int channel = 0; channel < raw.uv.Length; channel++)
                        AppendOptional(batch.uv[channel], raw.uv[channel], id, old, Vector4.zero);
                }
            }
            batch.faces.Add(id);
        }
    }

    /// <summary>保留源的可选通道，为同批次中缺失该通道的部件补标准缺省值。</summary>
    private static void AppendOptional<T>(List<T> output, T[] input, int index, int sourceIndex, T fallback)
    {
        if (input == null && output.Count == 0)
            return;
        while (output.Count < index)
            output.Add(fallback);
        output.Add(input == null ? fallback : input[sourceIndex]);
    }
    #endregion

    #region 网格烘焙
    /// <summary>通过编辑器只读网格接口取出导入网格，不改变 FBX 的 Read/Write 配置。</summary>
    private static Raw Read(Mesh mesh)
    {
        var raw = new Raw();
        if (mesh.name.IndexOf("Tied_velvet_curtain_house", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            raw.columns = 83;
            raw.rows = 79;
        }
        else if (mesh.name.IndexOf("Painted_sky_cloth_common_linen_backdrop", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            raw.backdrop = true;
            raw.columns = 191;
            raw.rows = 41;
        }
        raw.bench = mesh.name.IndexOf("Backless_trestle_row", StringComparison.OrdinalIgnoreCase) >= 0;
        int count = mesh.vertexCount;
        using (var snapshot = UnityEditor.MeshUtility.AcquireReadOnlyMeshData(mesh))
        {
            Mesh.MeshData data = snapshot[0];
            using (var tmp = new NativeArray<Vector3>(count, Allocator.Temp))
            {
                data.GetVertices(tmp);
                raw.p = tmp.ToArray();
                if (data.HasVertexAttribute(VertexAttribute.Normal))
                {
                    data.GetNormals(tmp);
                    raw.n = tmp.ToArray();
                }
            }
            using (var tmp = new NativeArray<Vector4>(count, Allocator.Temp))
            {
                if (data.HasVertexAttribute(VertexAttribute.Tangent))
                {
                    data.GetTangents(tmp);
                    raw.t = tmp.ToArray();
                }
                for (int c = 0; c < 8; c++)
                    if (data.HasVertexAttribute((VertexAttribute)((int)VertexAttribute.TexCoord0+c)))
                    {
                        data.GetUVs(c, tmp);
                        raw.uv[c] = tmp.ToArray();
                    }
            }
            if (data.HasVertexAttribute(VertexAttribute.Color))
                using (var tmp = new NativeArray<Color>(count, Allocator.Temp))
                {
                    data.GetColors(tmp);
                    raw.colors = tmp.ToArray();
                }
            raw.faces = new int[data.subMeshCount][];
            for (int sub = 0; sub < data.subMeshCount; sub++)
                using (var tmp = new NativeArray<int>(data.GetSubMesh(sub).indexCount, Allocator.Temp))
                {
                    data.GetIndices(tmp, sub);
                    raw.faces[sub] = tmp.ToArray();
                }
        }
        return raw;
    }

    /// <summary>幕布使用生成源既有的规则 UV 参数网格；双层法线、封边、折线轮廓和原始 UV 均取自源件。</summary>
    private static int[] FacesForPass(Raw raw, int sub, bool shadow)
    {
        if ((raw.columns == 0 || raw.uv[0] == null) && !(shadow && raw.bench))
            return raw.faces[sub];
        int key = sub * 2 + (shadow ? 1 : 0);
        if (raw.reduced.TryGetValue(key, out var cached))
            return cached;
        var original = raw.faces[sub];
        if (raw.bench && shadow)
            return raw.reduced[key] = BenchShadow(raw, original);
        int columns = raw.columns, rows = raw.rows;
        var sheets = new[] { Enumerable.Repeat(-1, columns * rows).ToArray(), Enumerable.Repeat(-1, columns * rows).ToArray() };
        var faces = new List<int>();
        Vector4[] uv = raw.uv[0];
        for (int i = 0; i < original.Length; i += 3)
        {
            int a = original[i], b = original[i + 1], c = original[i + 2];
            Vector4 u = uv[b] - uv[a], v = uv[c] - uv[a];
            float area = u.x * v.y - u.y * v.x;
            if (Mathf.Abs(area) < 0.0000001f)
            {
                faces.Add(a);
                faces.Add(b);
                faces.Add(c);
                continue;
            }
            int[] sheet = sheets[area > 0 ? 1 : 0];
            for (int j = 0; j < 3; j++)
            {
                int id = original[i + j];
                float x = uv[id].x * (columns - 1), y = uv[id].y * (rows - 1);
                int ix = Mathf.RoundToInt(x), iy = Mathf.RoundToInt(y);
                if (ix < 0 || ix >= columns || iy < 0 || iy >= rows || Mathf.Abs(x - ix) > 0.1f || Mathf.Abs(y - iy) > 0.1f)
                    return raw.reduced[key] = original;
                sheet[ix + iy * columns] = id;
            }
        }
        if (sheets.Any(s => s.Contains(-1)))
            return raw.reduced[key] = original;
        int strideX = shadow ? 3 : (columns == 191 ? 2 : 1);
        int strideY = shadow ? 5 : 3;
        for (int side = 0; side < sheets.Length; side++)
        {
            var sheet = sheets[side];
            for (int y = 0; y < rows - 1; y += strideY)
                for (int x = 0; x < columns - 1; x += strideX)
                {
                    int xe = Mathf.Min(columns - 1, x + strideX), ye = Mathf.Min(rows - 1, y + strideY);
                    int a = sheet[y * columns + x], b = sheet[y * columns + xe];
                    int c = sheet[ye * columns + xe], d = sheet[ye * columns + x];
                    faces.Add(a); faces.Add(side == 1 ? b : c); faces.Add(side == 1 ? c : b);
                    faces.Add(a); faces.Add(side == 1 ? c : d); faces.Add(side == 1 ? d : c);
                }
        }
        return raw.reduced[key] = faces.ToArray();
    }

    /// <summary>合并凳子木部件倒角处的密集影面，以原顶点和法线保留挡光轮廓。</summary>
    private static int[] BenchShadow(Raw raw, int[] original)
    {
        var bounds = new Bounds(raw.p[original[0]], Vector3.zero);
        foreach (int index in original)
            bounds.Encapsulate(raw.p[index]);
        float cell = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z) / 72f;
        if (cell <= 0)
            return original;
        var cells = new Dictionary<Vector3Int,int>();
        var remap = new Dictionary<int,int>();
        foreach (int index in original)
        {
            if (remap.ContainsKey(index))
                continue;
            Vector3Int key = Vector3Int.RoundToInt((raw.p[index] - bounds.min) / cell);
            if (!cells.TryGetValue(key, out int representative))
                cells[key] = representative = index;
            remap[index] = representative;
        }
        var result = new List<int>();
        for (int i = 0; i < original.Length; i += 3)
        {
            int a = remap[original[i]], b = remap[original[i + 1]], c = remap[original[i + 2]];
            if (a == b || b == c || a == c)
                continue;
            result.Add(a); result.Add(b); result.Add(c);
        }
        return result.ToArray();
    }

    /// <summary>烘焙一个单材质网格；所有子资产可重复覆盖且维持既有序列化引用。</summary>
    private static void Bake(Batch batch, Mesh mesh)
    {
        mesh.Clear(false);
        mesh.indexFormat = batch.p.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
        mesh.SetVertices(batch.p);
        mesh.SetNormals(batch.n);
        if (!batch.shadow)
        {
            if (batch.t.Count > 0)
                mesh.SetTangents(batch.t);
            if (batch.colors.Count > 0)
                mesh.SetColors(batch.colors);
            for (int c = 0; c < batch.uv.Length; c++)
            {
                var uvs = batch.uv[c];
                if (uvs.Count == 0)
                    continue;
                if (uvs.All(v => v.z == 0 && v.w == 0))
                    mesh.SetUVs(c, uvs.Select(v => new Vector2(v.x, v.y)).ToList());
                else
                    mesh.SetUVs(c, uvs);
            }
        }
        mesh.SetTriangles(batch.faces, 0, true);
    }

    /// <summary>仅在战斗变体中添加单材质绘制节点；源组件状态在清单中可回溯。</summary>
    private static void MakeRenderer(Batch batch, Mesh mesh)
    {
        Transform group = batch.anchor.Find(Container);
        if (!group)
        {
            group = new GameObject(Container).transform;
            group.SetParent(batch.anchor, false);
        }
        var go = new GameObject(batch.shadow ? (batch.doubleSided ? "Shadow · two-sided" : "Shadow · face") : batch.material.name);
        go.layer = batch.source.gameObject.layer;
        go.transform.SetParent(group, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = batch.material;
        r.shadowCastingMode = batch.shadow ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.Off;
        r.receiveShadows = !batch.shadow && batch.source.receiveShadows;
        r.lightProbeUsage = batch.source.lightProbeUsage;
        r.reflectionProbeUsage = batch.source.reflectionProbeUsage;
        r.renderingLayerMask = batch.source.renderingLayerMask;
        r.sortingLayerID = batch.source.sortingLayerID;
        r.sortingOrder = batch.source.sortingOrder;
        r.motionVectorGenerationMode = batch.source.motionVectorGenerationMode;
        r.allowOcclusionWhenDynamic = batch.source.allowOcclusionWhenDynamic;
    }
    #endregion
}
