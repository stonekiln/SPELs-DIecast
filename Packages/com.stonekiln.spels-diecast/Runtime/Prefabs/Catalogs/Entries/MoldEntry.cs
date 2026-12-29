using DIecast.Prefabs.Molds;
using System;
using UnityEngine;

namespace DIecast.Prefabs.Catalogs.Entries
{
    [Obsolete("Read ai/index.json (AI output) instead. MoldEntry becomes internal in 2.0.0.")]
    [Serializable]
    public sealed class MoldEntry
    {
        [SerializeField] string path;
        [SerializeField] MoldMetadata prefab;
        public string Path => path;
        public MoldMetadata Prefab => prefab;
        public MoldEntry(string path, MoldMetadata prefab) { this.path = path; this.prefab = prefab; }
    }

    [Obsolete("Read ai/index.json (AI output) instead. MoldDependency becomes internal in 2.0.0.")]
    [Serializable]
    public sealed class MoldDependency
    {
        [SerializeField] string source;
        [SerializeField] string member;
        [SerializeField] string target;
        public string Source => source;
        public string Member => member;
        public string Target => target;
        public MoldDependency(string source, string member, string target)
        { this.source = source; this.member = member; this.target = target; }
    }
}
