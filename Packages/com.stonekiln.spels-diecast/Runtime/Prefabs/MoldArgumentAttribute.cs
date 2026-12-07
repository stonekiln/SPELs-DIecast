using System;

namespace DIecast.Prefabs
{
    /// <summary>ファクトリーやシーン配置からスコープが受け取る引数の型を宣言する。</summary>
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
    public sealed class MoldArgumentAttribute : Attribute
    {
        public Type Type { get; }

        public MoldArgumentAttribute(Type type) => Type = type;
    }
}
