using System.ComponentModel;

// record と init は、この型が実行環境に無いとコンパイルできない（CS0518）。
// Unity 6 の C# は record と init を扱えるが、この型は持たないため、ここで定義する。
// Runtime を参照するアセンブリは、この型を自前で定義しなくても record と init を使える。
// 同じアセンブリに自前の定義があれば、コンパイラはそちらを使う（問題ない）。
// 別の参照先も公開の定義を持つと、両方を参照するアセンブリは、どちらも選べずに CS0518 で止まる。
// そのような構成では、同梱のソース生成器（Analyzers/DIecast.Compat.Generator.dll）が、
// そのアセンブリにだけ internal の定義を足すので、利用者は何もしなくてよい。元のソースはリポジトリの Generator/ にある。
// 生成器を外した場合は、止まったアセンブリに internal の定義を1つ足すと直る（名前空間とクラスの宣言だけでよい）。
namespace System.Runtime.CompilerServices
{
    [EditorBrowsable(EditorBrowsableState.Never)]
    public static class IsExternalInit { }
}
