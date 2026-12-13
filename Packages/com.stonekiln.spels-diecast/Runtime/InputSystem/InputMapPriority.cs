using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DIecast.Events
{
    /// <summary>
    /// Map の優先順位の一覧。上にあるほど優先する。
    /// 優先度を数値で持つと、他の Map との相対がわからなくなるので、並び順だけで表す（Sorting Layer と同じ考え方）。
    /// 同じコントロールを bind した2つの Map が同時に有効なとき、上位の Map がある間、下位の Map にはその押下を通さない。
    /// 一覧にない Map は、一番下（同順位）として扱う。
    /// </summary>
    [CreateAssetMenu(fileName = "InputMapPriority", menuName = "SPELs-DIecast/Input Map Priority")]
    public sealed class InputMapPriority : ScriptableObject
    {
        [SerializeField] List<string> maps = new();
        // 読み取り専用の窓は、リストごとに1回だけ作る（List を IReadOnlyList のまま返すと、キャストで書き換えられる）。
        [System.NonSerialized] List<string> viewedMaps;
        [System.NonSerialized] IReadOnlyList<string> mapsView;
        [Tooltip("An asset used to pick Map names and to check overlapping keys (not used at run time).")]
        [SerializeField] InputActionAsset reference;

        /// <summary>優先順位に並べた Map 名。先頭が最優先。</summary>
        public IReadOnlyList<string> Maps => mapsView != null && ReferenceEquals(viewedMaps, maps) ? mapsView : mapsView = (viewedMaps = maps).AsReadOnly();

        /// <summary>Inspector での補助用。実行時の判定には使わない。</summary>
        public InputActionAsset Reference => reference;

        /// <summary>大きいほど優先する。一覧にない Map は 0。</summary>
        public int RankOf(string mapName)
        {
            int index = maps.IndexOf(mapName);
            return index < 0 ? 0 : maps.Count - index;
        }

        /// <summary>試験や、コードから組み立てるとき用。</summary>
        public static InputMapPriority Create(params string[] topToBottom)
        {
            InputMapPriority priority = CreateInstance<InputMapPriority>();
            priority.maps = new List<string>(topToBottom);
            return priority;
        }
    }
}
