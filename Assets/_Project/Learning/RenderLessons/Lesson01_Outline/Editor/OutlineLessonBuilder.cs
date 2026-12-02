using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace RenderingLab.Outline
{
    public static class OutlineLessonBuilder
    {
        const string Root = "Assets/_Project/Learning/RenderLessons/Lesson01_Outline";
        const string PCSource = "Assets/_Project/Settings/PC_Renderer.asset";
        internal static readonly string[] Scenes = { "Outline2D", "Outline3D", "OutlineBenchmark" };

        [MenuItem("Learning/Outline/Rebake test textures")]
        public static void RebakeTextures()
        {
            BakeAll();
            Debug.Log("Outline test textures rebaked.");
        }

        internal static Texture2D[][] BakeAll()
        {
            Directory.CreateDirectory(Root + "/Textures");
            AssetDatabase.Refresh();
            var textures = new Texture2D[3][];
            for (int output = 0; output < textures.Length; output++)
            {
                textures[output] = new Texture2D[OutlineTextureBaker.Shapes.Length];
                for (int i = 0; i < textures[output].Length; i++)
                {
                    string suffix = output == 1 ? "_SDF" : output == 2 ? "_Baked" : "";
                    textures[output][i] = OutlineTextureBaker.Bake(
                        $"{Root}/Textures/{OutlineTextureBaker.Shapes[i]}{suffix}.asset", i, output);
                }
            }
            return textures;
        }

        [MenuItem("Learning/Outline/Create missing lesson scenes")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new System.InvalidOperationException("Exit Play mode before generating scene assets.");

            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (string.IsNullOrEmpty(SceneManager.GetSceneAt(i).path))
                    throw new System.InvalidOperationException("Open a saved scene before creating the lesson scenes additively.");

            Directory.CreateDirectory(Root + "/Scenes");
            Directory.CreateDirectory(Root + "/Settings");
            AssetDatabase.Refresh();
            var textures = BakeAll();
            UniversalRenderPipelineAsset pipeline = MakePipeline();
            var original = SceneManager.GetActiveScene();
            for (int i = 0; i < Scenes.Length; i++)
            {
                string path = $"{Root}/Scenes/{Scenes[i]}.unity";
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null)
                    continue;
                // Additive 临时创建，单独保存和卸载，不保存或关闭用户打开的场景。
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                var root = new GameObject("Outline Lab - press Play");
                SceneManager.MoveGameObjectToScene(root, scene);
                var lab = root.AddComponent<OutlineLab>();
                lab.stage = (OutlineLab.Stage)i;
                lab.lessonPipeline = pipeline;
                lab.alphaShaders = new[]
                {
                    ShaderAt("AlphaBaseline"), ShaderAt("AlphaFourDirections"), ShaderAt("AlphaEightDirections"),
                    ShaderAt("AlphaMultiRadius"), ShaderAt("AlphaSdf"), ShaderAt("AlphaBaked")
                };
                lab.hullShader = ShaderAt("InvertedHull");
                lab.occludedHullShader = ShaderAt("InvertedHullOccluded");
                lab.stencilShader = ShaderAt("HullStencil");
                lab.depthEdgeShader = ShaderAt("ScreenDepthOutline");
                lab.normalEdgeShader = ShaderAt("ScreenNormalOutline");
                lab.depthNormalEdgeShader = ShaderAt("ScreenDepthNormalOutline");
                lab.litShader = Shader.Find("Universal Render Pipeline/Lit");
                lab.sourceTextures = textures[0];
                lab.distanceTextures = textures[1];
                lab.bakedTextures = textures[2];
                EditorSceneManager.SaveScene(scene, path);
                EditorSceneManager.CloseScene(scene, true);
            }
            if (original.IsValid() && original.isLoaded)
                SceneManager.SetActiveScene(original);
            Debug.Log("Outline lesson scenes present.");
        }

        static Shader ShaderAt(string name)
        {
            return AssetDatabase.LoadAssetAtPath<Shader>($"{Root}/Shaders/{name}.shader");
        }

        static UniversalRenderPipelineAsset MakePipeline()
        {
            string pipelinePath = Root + "/Settings/OutlinePipeline.asset";
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(pipelinePath);
            if (pipeline != null) return pipeline;

            string rendererPath = Root + "/Settings/OutlineRenderer.asset";
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
            if (renderer == null)
            {
                // 从 PC Renderer 借用 URP 的后处理资源，保持 Forward+。只给实验 Renderer 加 Feature。
                var source = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(PCSource);
                renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                renderer.renderingMode = RenderingMode.ForwardPlus;
                renderer.postProcessData = source.postProcessData;
                AssetDatabase.CreateAsset(renderer, rendererPath);

                var feature = ScriptableObject.CreateInstance<OutlineScreenFeature>();
                feature.name = "Outline Screen Feature";
                AssetDatabase.AddObjectToAsset(feature, renderer);
                renderer.rendererFeatures.Add(feature);
                var serialized = new SerializedObject(renderer);
                var featureMap = serialized.FindProperty("m_RendererFeatureMap");
                featureMap.arraySize = 1;
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out string _, out long identifier);
                featureMap.GetArrayElementAtIndex(0).longValue = identifier;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(renderer);
                AssetDatabase.SaveAssetIfDirty(renderer);
            }

            pipeline = UniversalRenderPipelineAsset.Create(renderer);
            pipeline.supportsCameraDepthTexture = false;
            pipeline.supportsCameraOpaqueTexture = false;
            pipeline.supportsHDR = true;
            pipeline.msaaSampleCount = 1;
            pipeline.renderScale = 1;
            AssetDatabase.CreateAsset(pipeline, pipelinePath);
            return pipeline;
        }
    }
}
