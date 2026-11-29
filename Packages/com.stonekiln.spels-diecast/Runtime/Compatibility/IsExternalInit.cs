using System.ComponentModel;

// record と init は、この型が実行環境に無いとコンパイルできない（CS0518）。
// Unity 6 の C# は record と init を扱えるが、この型は持たないため、ここで定義する。
// Runtime を参照するアセンブリは、この型を自前で定義しなくても record と init を使える。
// 利用者のコードが同じ型を自前で定義していても、そちらが使われ警告が出るだけで、動作は変わらない。
namespace System.Runtime.CompilerServices
{
    [EditorBrowsable(EditorBrowsableState.Never)]
    public static class IsExternalInit { }
}
