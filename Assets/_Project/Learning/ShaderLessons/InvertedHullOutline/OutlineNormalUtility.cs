using System;
using System.Collections.Generic;
using UnityEngine;

public static class OutlineNormalUtility
{
    public static Vector3[] GenerateSmoothNormals(Mesh mesh, float epsilon = 0.00001f)
    {
        if (mesh == null)
            throw new ArgumentNullException(nameof(mesh));

        if (epsilon <= 0f || float.IsNaN(epsilon) || float.IsInfinity(epsilon))
            throw new ArgumentOutOfRangeException(nameof(epsilon));

        Vector3[] vertices = mesh.vertices;
        Vector3[] normals = mesh.normals;

        if (normals.Length != vertices.Length)
            throw new InvalidOperationException("Mesh 缺少完整的顶点法线数据。");

        var normalSums = new Dictionary<Vector3Int, Vector3>();
        var positionKeys = new Vector3Int[vertices.Length];

        // 先按位置归组。位于同一个量化格子的顶点共用一份法线总和。
        for (int i = 0; i < vertices.Length; i++)
        {
            Vector3 position = vertices[i];
            var key = new Vector3Int(
                Mathf.RoundToInt(position.x / epsilon),
                Mathf.RoundToInt(position.y / epsilon),
                Mathf.RoundToInt(position.z / epsilon)
            );

            positionKeys[i] = key;
            normalSums.TryGetValue(key, out Vector3 sum);
            normalSums[key] = sum + normals[i];
        }

        // 同一组内的每个顶点都写入同一个单位方向。
        var smoothNormals = new Vector3[vertices.Length];
        for (int i = 0; i < vertices.Length; i++)
        {
            smoothNormals[i] = normalSums[positionKeys[i]].normalized;
        }

        return smoothNormals;
    }
}
