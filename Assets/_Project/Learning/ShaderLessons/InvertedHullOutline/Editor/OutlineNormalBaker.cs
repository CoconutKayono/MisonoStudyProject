using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static class OutlineNormalBaker
{
    private const string MenuPath = "Tools/Outline/Bake Smooth Outline Normals";
    private const int OutlineUvChannel = 3;
    private const float BakedNormalMarker = 2f;

    [MenuItem(MenuPath, true)]
    private static bool CanBakeSelectedMesh()
    {
        GameObject selectedObject = Selection.activeGameObject;
        return !EditorApplication.isPlayingOrWillChangePlaymode
            && selectedObject != null
            && !EditorUtility.IsPersistent(selectedObject)
            && selectedObject.TryGetComponent(out MeshFilter filter)
            && filter.sharedMesh != null;
    }

    [MenuItem(MenuPath)]
    private static void BakeSelectedMesh()
    {
        MeshFilter filter = Selection.activeGameObject.GetComponent<MeshFilter>();
        Mesh source = filter.sharedMesh;

        if (source.HasVertexAttribute(VertexAttribute.TexCoord3))
        {
            Debug.LogWarning("这个 Mesh 的 UV3（TEXCOORD3）已占用。请从 UV3 空闲的原始 Mesh 烘焙。", filter);
            return;
        }

        if (source.vertexCount == 0 || !source.HasVertexAttribute(VertexAttribute.Normal))
        {
            Debug.LogWarning("烘焙需要一个带顶点法线的非空 Mesh。", filter);
            return;
        }

        Vector3[] smoothNormals = OutlineNormalUtility.GenerateSmoothNormals(source);
        var outlineData = new Vector4[smoothNormals.Length];

        for (int i = 0; i < smoothNormals.Length; i++)
        {
            Vector3 direction = smoothNormals[i];
            // XYZ 存物体空间的描边方向，W 标明这个通道由烘焙工具生成。
            outlineData[i] = new Vector4(direction.x, direction.y, direction.z, BakedNormalMarker);
        }

        Mesh bakedMesh = Object.Instantiate(source);
        bakedMesh.name = source.name + "_SmoothOutline";
        bakedMesh.hideFlags = HideFlags.None;
        bakedMesh.SetUVs(OutlineUvChannel, outlineData);

        string fileName = string.Join("_", bakedMesh.name.Split(Path.GetInvalidFileNameChars()));
        string assetPath = AssetDatabase.GenerateUniqueAssetPath("Assets/" + fileName + ".asset");
        AssetDatabase.CreateAsset(bakedMesh, assetPath);

        if (!AssetDatabase.Contains(bakedMesh))
        {
            Object.DestroyImmediate(bakedMesh);
            Debug.LogError("描边 Mesh 创建失败，请检查 Assets 目录和 Console。", filter);
            return;
        }

        Undo.RecordObject(filter, "Assign Smooth Outline Mesh");
        filter.sharedMesh = bakedMesh;
        PrefabUtility.RecordPrefabInstancePropertyModifications(filter);
        EditorGUIUtility.PingObject(bakedMesh);
    }
}
