using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>第一人称网格逐顶点裁剪距离、左右侧归属与封口主骨骼索引数据包（Data 层）。</summary>
internal readonly struct FirstPersonArmCutWeights
{
    public readonly float[] SignedDistances;
    public readonly bool[] IsLeftSide;
    public readonly int LeftCapBoneIndex;
    public readonly int RightCapBoneIndex;

    public FirstPersonArmCutWeights(
        float[] signedDistances, bool[] isLeftSide, int leftCapBoneIndex, int rightCapBoneIndex)
    {
        SignedDistances = signedDistances;
        IsLeftSide = isLeftSide;
        LeftCapBoneIndex = leftCapBoneIndex;
        RightCapBoneIndex = rightCapBoneIndex;
    }
}

/// <summary>第一人称裁剪与封口中间缓冲工作区，避免长参数列表传递。</summary>
internal sealed class FirstPersonCutWorkspace
{
    public readonly List<Vector3> Vertices = new List<Vector3>();
    public readonly List<Vector3> Normals = new List<Vector3>();
    public readonly List<Vector4> Tangents = new List<Vector4>();
    public readonly List<Color32> Colors = new List<Color32>();
    public readonly List<Vector2> Uv0 = new List<Vector2>();
    public readonly List<Vector2> Uv1 = new List<Vector2>();
    public readonly List<BoneWeight> BoneWeights = new List<BoneWeight>();
    public readonly Dictionary<long, int> EdgeLookup = new Dictionary<long, int>();
    public readonly List<Vector4IntSegment> Boundary = new List<Vector4IntSegment>();
    public readonly int[] Polygon = new int[4];
    public List<int>[] SubmeshTriangles;
    public float[] Distances;
    public bool[] IsLeft;
}

/// <summary>裁剪边界有向边记录（所属子网格、进入点、退出点、左/右侧标记）。</summary>
internal struct Vector4IntSegment
{
    public int Submesh;
    public int EnterIndex;
    public int ExitIndex;
    public bool IsLeft;
}

/// <summary>第一人称手臂与衣袖网格平滑边插值裁剪及穹顶无缝封口器。</summary>
internal static class FirstPersonArmMeshCutter
{
    private const float CAP_DOME_EXTRUDE_METERS = 0.014f;
    private const float MIN_NORMAL_SQR_MAGNITUDE = 0.000001f;

    /// <summary>按平滑骨骼权重场裁剪网格并在需要时生成半球封口，返回保持源顶点布局的精简网格。</summary>
    public static Mesh BuildClippedMesh(Mesh source, in FirstPersonArmCutWeights weights, bool sealCutRings)
    {
        if (source == null || !source.isReadable) return null;
        FirstPersonCutWorkspace ws = CreateWorkspace(source, in weights);
        int totalKeptIndices = ClipAllSubmeshes(source, ws);
        if (totalKeptIndices == 0) return null;

        if (sealCutRings && ws.Boundary.Count > 0)
        {
            AppendSideDomeCap(ws, true, weights.LeftCapBoneIndex);
            AppendSideDomeCap(ws, false, weights.RightCapBoneIndex);
        }
        return FirstPersonArmMeshAssembler.AssembleCompactedMesh(source, ws);
    }

    private static FirstPersonCutWorkspace CreateWorkspace(Mesh source, in FirstPersonArmCutWeights weights)
    {
        FirstPersonCutWorkspace ws = new FirstPersonCutWorkspace
        {
            Distances = weights.SignedDistances,
            IsLeft = weights.IsLeftSide,
        };
        ws.Vertices.AddRange(source.vertices);
        ws.Normals.AddRange(source.normals);
        ws.Tangents.AddRange(source.tangents);
        ws.Colors.AddRange(source.colors32);
        source.GetUVs(0, ws.Uv0);
        source.GetUVs(1, ws.Uv1);
        ws.BoneWeights.AddRange(source.boneWeights);
        ws.SubmeshTriangles = new List<int>[source.subMeshCount];
        for (int i = 0; i < ws.SubmeshTriangles.Length; i++)
            ws.SubmeshTriangles[i] = new List<int>();
        return ws;
    }

    private static int ClipAllSubmeshes(Mesh source, FirstPersonCutWorkspace ws)
    {
        int totalIndices = 0;
        for (int sub = 0; sub < ws.SubmeshTriangles.Length; sub++)
        {
            int[] triangles = source.GetTriangles(sub);
            for (int f = 0; f < triangles.Length; f += 3)
                totalIndices += ClipSingleTriangle(ws, sub, triangles, f);
        }
        return totalIndices;
    }

    private static int ClipSingleTriangle(FirstPersonCutWorkspace ws, int submesh, int[] triangles, int baseOffset)
    {
        int count = 0;
        int enterIndex = -1;
        int exitIndex = -1;
        for (int j = 0; j < 3; j++)
        {
            int a = triangles[baseOffset + j];
            int b = triangles[baseOffset + (j + 1) % 3];
            if (ws.Distances[a] >= 0f) ws.Polygon[count++] = a;
            if (ws.Distances[a] * ws.Distances[b] >= 0f) continue;

            int cutPoint = GetOrCreateIntersection(ws, a, b);
            ws.Polygon[count++] = cutPoint;
            if (ws.Distances[a] >= 0f) exitIndex = cutPoint;
            else enterIndex = cutPoint;
        }
        if (enterIndex >= 0 && exitIndex >= 0)
            RecordBoundary(ws, submesh, new Vector2Int(enterIndex, exitIndex), ws.IsLeft[triangles[baseOffset]]);
        return EmitClippedPolygon(ws.SubmeshTriangles[submesh], ws.Polygon, count);
    }

    private static void RecordBoundary(
        FirstPersonCutWorkspace ws, int submesh, Vector2Int enterAndExit, bool isLeftSide)
    {
        ws.Boundary.Add(new Vector4IntSegment
        {
            Submesh = submesh,
            EnterIndex = enterAndExit.x,
            ExitIndex = enterAndExit.y,
            IsLeft = isLeftSide,
        });
    }

    private static int EmitClippedPolygon(List<int> targetTriangles, int[] polygon, int vertexCount)
    {
        int added = 0;
        for (int j = 2; j < vertexCount; j++)
        {
            targetTriangles.Add(polygon[0]);
            targetTriangles.Add(polygon[j - 1]);
            targetTriangles.Add(polygon[j]);
            added += 3;
        }
        return added;
    }

    private static int GetOrCreateIntersection(FirstPersonCutWorkspace ws, int a, int b)
    {
        long edgeKey = ((long)Mathf.Min(a, b) << 32) | (uint)Mathf.Max(a, b);
        if (ws.EdgeLookup.TryGetValue(edgeKey, out int existing)) return existing;

        float t = ws.Distances[a] / (ws.Distances[a] - ws.Distances[b]);
        int index = ws.Vertices.Count;
        ws.EdgeLookup.Add(edgeKey, index);
        ws.Vertices.Add(Vector3.Lerp(ws.Vertices[a], ws.Vertices[b], t));
        if (ws.Normals.Count > 0) ws.Normals.Add(Vector3.Lerp(ws.Normals[a], ws.Normals[b], t).normalized);
        if (ws.Tangents.Count > 0) ws.Tangents.Add(Vector4.Lerp(ws.Tangents[a], ws.Tangents[b], t));
        if (ws.Colors.Count > 0) ws.Colors.Add(Color32.Lerp(ws.Colors[a], ws.Colors[b], t));
        if (ws.Uv0.Count > 0) ws.Uv0.Add(Vector2.Lerp(ws.Uv0[a], ws.Uv0[b], t));
        if (ws.Uv1.Count > 0) ws.Uv1.Add(Vector2.Lerp(ws.Uv1[a], ws.Uv1[b], t));
        ws.BoneWeights.Add(FirstPersonArmMeshAssembler.BlendBoneWeight(ws.BoneWeights[a], ws.BoneWeights[b], t));
        return index;
    }

    private static void AppendSideDomeCap(FirstPersonCutWorkspace ws, bool targetLeft, int capBoneIndex)
    {
        Vector3 centroid = Vector3.zero;
        int segmentCount = 0;
        for (int i = 0; i < ws.Boundary.Count; i++)
        {
            Vector4IntSegment seg = ws.Boundary[i];
            if (seg.IsLeft != targetLeft) continue;
            centroid += ws.Vertices[seg.EnterIndex] + ws.Vertices[seg.ExitIndex];
            segmentCount++;
        }
        if (segmentCount < 3) return;
        centroid /= segmentCount * 2f;

        Vector3 outwardNormal = ComputeCapOutwardNormal(ws, targetLeft, centroid);
        Vector3 domeApex = centroid + outwardNormal * CAP_DOME_EXTRUDE_METERS;
        EmitDomeCapTriangles(ws, targetLeft, capBoneIndex, new KeyValuePair<Vector3, Vector3>(domeApex, outwardNormal));
    }

    private static Vector3 ComputeCapOutwardNormal(FirstPersonCutWorkspace ws, bool targetLeft, Vector3 centroid)
    {
        Vector3 normalSum = Vector3.zero;
        for (int i = 0; i < ws.Boundary.Count; i++)
        {
            Vector4IntSegment seg = ws.Boundary[i];
            if (seg.IsLeft != targetLeft) continue;
            normalSum += Vector3.Cross(ws.Vertices[seg.EnterIndex] - centroid, ws.Vertices[seg.ExitIndex] - centroid);
        }
        return normalSum.sqrMagnitude > MIN_NORMAL_SQR_MAGNITUDE ? normalSum.normalized : Vector3.up;
    }

    private static void EmitDomeCapTriangles(
        FirstPersonCutWorkspace ws, bool targetLeft, int capBoneIndex, KeyValuePair<Vector3, Vector3> apexAndNormal)
    {
        for (int i = 0; i < ws.Boundary.Count; i++)
        {
            Vector4IntSegment seg = ws.Boundary[i];
            if (seg.IsLeft != targetLeft) continue;
            int apexIndex = ws.Vertices.Count;
            ws.Vertices.Add(apexAndNormal.Key);
            if (ws.Normals.Count > 0) ws.Normals.Add(apexAndNormal.Value);
            if (ws.Tangents.Count > 0) ws.Tangents.Add(ws.Tangents[seg.EnterIndex]);
            if (ws.Colors.Count > 0) ws.Colors.Add(ws.Colors[seg.EnterIndex]);
            if (ws.Uv0.Count > 0) ws.Uv0.Add((ws.Uv0[seg.EnterIndex] + ws.Uv0[seg.ExitIndex]) * 0.5f);
            if (ws.Uv1.Count > 0) ws.Uv1.Add((ws.Uv1[seg.EnterIndex] + ws.Uv1[seg.ExitIndex]) * 0.5f);
            ws.BoneWeights.Add(capBoneIndex >= 0
                ? new BoneWeight { boneIndex0 = capBoneIndex, weight0 = 1f }
                : ws.BoneWeights[seg.EnterIndex]);

            List<int> subTris = ws.SubmeshTriangles[seg.Submesh];
            subTris.Add(apexIndex); subTris.Add(seg.EnterIndex); subTris.Add(seg.ExitIndex);
        }
    }
}

/// <summary>第一人称裁剪网格紧凑化与骨骼权重混合组装器（严格保持原始 Vector2 UV 属性步幅）。</summary>
internal static class FirstPersonArmMeshAssembler
{
    public static Mesh AssembleCompactedMesh(Mesh source, FirstPersonCutWorkspace ws)
    {
        int totalVerts = ws.Vertices.Count;
        int[] remap = new int[totalVerts];
        for (int i = 0; i < totalVerts; i++) remap[i] = -1;
        List<int> usedIndices = new List<int>(1024);
        for (int sub = 0; sub < ws.SubmeshTriangles.Length; sub++)
        {
            List<int> tris = ws.SubmeshTriangles[sub];
            for (int i = 0; i < tris.Count; i++)
            {
                int oldIdx = tris[i];
                if (remap[oldIdx] < 0) { remap[oldIdx] = usedIndices.Count; usedIndices.Add(oldIdx); }
                tris[i] = remap[oldIdx];
            }
        }
        return BuildMeshFromUsedVertices(source, ws, usedIndices);
    }

    public static BoneWeight BlendBoneWeight(BoneWeight first, BoneWeight second, float blend)
    {
        BoneWeight picked = blend < 0.5f ? first : second;
        if (first.boneIndex0 != second.boneIndex0) return picked;

        picked.weight0 = Mathf.Clamp01(first.weight0 * (1f - blend) + second.weight0 * blend);
        float otherSum = picked.weight1 + picked.weight2 + picked.weight3;
        if (otherSum <= 0.0001f) return picked;

        float scale = (1f - picked.weight0) / otherSum;
        picked.weight1 *= scale; picked.weight2 *= scale; picked.weight3 *= scale;
        return picked;
    }

    private static Mesh BuildMeshFromUsedVertices(Mesh source, FirstPersonCutWorkspace ws, List<int> used)
    {
        Mesh result = new Mesh
        {
            name = source.name + "_FirstPersonSealed",
            indexFormat = used.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16,
            hideFlags = HideFlags.DontSave,
        };
        result.SetVertices(GatherList(ws.Vertices, used));
        if (ws.Normals.Count > 0) result.SetNormals(GatherList(ws.Normals, used));
        if (ws.Tangents.Count > 0) result.SetTangents(GatherList(ws.Tangents, used));
        if (ws.Colors.Count > 0) result.colors32 = GatherList(ws.Colors, used).ToArray();
        if (ws.Uv0.Count > 0) result.SetUVs(0, GatherList(ws.Uv0, used));
        if (ws.Uv1.Count > 0) result.SetUVs(1, GatherList(ws.Uv1, used));
        result.boneWeights = GatherList(ws.BoneWeights, used).ToArray();
        result.bindposes = source.bindposes;
        result.subMeshCount = ws.SubmeshTriangles.Length;
        for (int sub = 0; sub < ws.SubmeshTriangles.Length; sub++)
            result.SetTriangles(ws.SubmeshTriangles[sub], sub, false);
        result.bounds = source.bounds;
        return result;
    }

    private static List<T> GatherList<T>(List<T> values, List<int> indices)
    {
        List<T> output = new List<T>(indices.Count);
        for (int i = 0; i < indices.Count; i++) output.Add(values[indices[i]]);
        return output;
    }
}
