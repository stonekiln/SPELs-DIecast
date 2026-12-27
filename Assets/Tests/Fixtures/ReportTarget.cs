using UnityEngine;

namespace DIecast.Tests.Fixtures
{
    /// <summary>検査と書き出しのテスト用。Prefab に保存できるよう、クラス名とファイル名を揃えて独立したファイルに置く。</summary>
    public sealed class ReportTarget : MonoBehaviour
    {
        [SerializeField] GameObject target;
        [SerializeField] string note;

        public void Assign(GameObject value, string text)
        {
            target = value;
            note = text;
        }
    }
}
