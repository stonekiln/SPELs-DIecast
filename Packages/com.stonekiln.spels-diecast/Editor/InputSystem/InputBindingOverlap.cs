using DIecast.Events;
using System;
using System.Collections.Generic;
using UnityEngine.InputSystem;

namespace DIecast.Editor.InputSystem
{
    /// <summary>2つの Map が同じコントロールを bind している箇所。同時に有効になると、優先順位がないと両方に届く。</summary>
    public readonly struct InputBindingOverlap
    {
        public string HigherMap { get; }
        public string LowerMap { get; }
        public string Path { get; }
        /// <summary>true なら、順位が同じ（どちらも一覧にない）ので上下が決まらない。</summary>
        public bool IsTied { get; }

        public InputBindingOverlap(string higherMap, string lowerMap, string path, bool isTied)
        {
            HigherMap = higherMap;
            LowerMap = lowerMap;
            Path = path;
            IsTied = isTied;
        }

        /// <summary>資産の全 Map の組について、同じパスを bind している箇所を数える。パスの文字列の比較なので、別名で同じキーを指す場合は見つからない。</summary>
        public static List<InputBindingOverlap> Find(InputActionAsset asset, InputMapPriority priority)
        {
            var overlaps = new List<InputBindingOverlap>();
            if (!asset) return overlaps;
            var pathsByMap = new List<(string map, HashSet<string> paths)>();
            foreach (InputActionMap map in asset.actionMaps)
            {
                var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (InputBinding binding in map.bindings)
                {
                    if (binding.isComposite || string.IsNullOrEmpty(binding.effectivePath)) continue;
                    paths.Add(binding.effectivePath);
                }
                pathsByMap.Add((map.name, paths));
            }
            for (int first = 0; first < pathsByMap.Count; first++)
            {
                for (int second = first + 1; second < pathsByMap.Count; second++)
                {
                    int firstRank = priority ? priority.RankOf(pathsByMap[first].map) : 0;
                    int secondRank = priority ? priority.RankOf(pathsByMap[second].map) : 0;
                    bool firstIsHigher = firstRank >= secondRank;
                    (string map, HashSet<string> paths) higher = firstIsHigher ? pathsByMap[first] : pathsByMap[second];
                    (string map, HashSet<string> paths) lower = firstIsHigher ? pathsByMap[second] : pathsByMap[first];
                    foreach (string path in higher.paths)
                    {
                        if (lower.paths.Contains(path)) overlaps.Add(new InputBindingOverlap(higher.map, lower.map, path, firstRank == secondRank));
                    }
                }
            }
            return overlaps;
        }
    }
}
