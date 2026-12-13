using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace DIecast.Editor.Inspectors
{
    // シーンに置いた複数の Mold へ、まとめてプレビューを重ねる・外すためのメニュー。
    // 1つずつの切り替えは Mold の Inspector で行う。
    static class MoldScenePreviewMenu
    {
        const string ShowPath = "SPELs-DIecast/Preview/Show placed Molds in open scenes";
        const string HidePath = "SPELs-DIecast/Preview/Hide all previews";

        [MenuItem(ShowPath)]
        static void ShowPlaced()
        {
            var errors = new List<string>();
            MoldScenePreview.OpenAllPlaced(errors);
            foreach (string error in errors) Debug.LogError("SPELs-DIecast preview: " + error);
        }

        [MenuItem(ShowPath, true)]
        static bool CanShowPlaced() => !EditorApplication.isPlayingOrWillChangePlaymode;

        [MenuItem(HidePath)]
        static void HideAll() => MoldScenePreview.CloseAll();

        [MenuItem(HidePath, true)]
        static bool CanHideAll() => MoldScenePreview.PreviewCount != 0;
    }
}
