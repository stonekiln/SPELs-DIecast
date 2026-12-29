using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine.SceneManagement;

namespace DIecast.Editor.Processing
{
    // 処理の内容を変えたら版を上げる。上げないと、差分ビルドが前回の処理結果を使い回すことがある。
    [BuildCallbackVersion(2)]
    public sealed class LifetimeSceneProcessor : IProcessSceneWithReport
    {
        public int callbackOrder => -10000;
        public void OnProcessScene(Scene scene, BuildReport report)
        {
            if (report != null) MoldBaker.ProcessScene(scene);
        }
    }
}
