#if UNITY_EDITOR
using System;

using UnityEditor;
using UnityEditor.SceneManagement;

using UnityEngine;
using UnityEngine.Rendering.Universal;

// Temporary tool of the agent. Lives outside the repository and is never committed.
public static partial class AgentSceneTool {
    /// <summary>
    /// STYLE.md section 9, decision 1: Pixel Perfect Camera on the main camera of Level1,
    /// assets 32 PPU, reference 960x540, no crop, pixel snapping. Integer zoom per screen height:
    /// 1080p 2x (30 x 16.9 tiles), 1440p 2x (40 x 22.5), 4K 4x (30 x 16.9). Updates the component when it exists.
    /// </summary>
    public static void AddPixelPerfectCamera() {
        var scene = EditorSceneManager.OpenScene(ScenePath);
        var camera = Camera.main;
        if (camera == null) throw new Exception("Main camera not found");
        Debug.Log("[TOOL] Camera before: orthographic=" + camera.orthographic + " size=" + camera.orthographicSize + " position=" + camera.transform.position);

        var ppc = camera.GetComponent<PixelPerfectCamera>() ?? camera.gameObject.AddComponent<PixelPerfectCamera>();
        ppc.assetsPPU = 32;
        ppc.refResolutionX = 960;
        ppc.refResolutionY = 540;
        ppc.cropFrame = PixelPerfectCamera.CropFrame.None;
        ppc.gridSnapping = PixelPerfectCamera.GridSnapping.PixelSnapping;

        // The component upgrades legacy bool fields into the enums when its version is unserialized;
        // mark it current so the enums above are what runs.
        var so = new SerializedObject(ppc);
        var version = so.FindProperty("m_ComponentVersion");
        if (version == null) throw new Exception("m_ComponentVersion not found");
        version.intValue = 1;
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new Exception("Save failed");
        Debug.Log("[TOOL] PixelPerfectCamera added: ppu=" + ppc.assetsPPU + " ref=" + ppc.refResolutionX + "x" + ppc.refResolutionY + " crop=" + ppc.cropFrame + " snapping=" + ppc.gridSnapping);
    }
}
#endif
