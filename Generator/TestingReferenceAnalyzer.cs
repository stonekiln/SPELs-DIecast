using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace DIecast.Compat.Generator
{
    /// <summary>
    /// ゲーム本体（asmdef のないアセンブリ）がテストの補助を使っていたら、Editor のコンパイルで止める。
    /// DIecast.Testing は、Editor フォルダのテストから使えるように autoReferenced を on にしているので、本体からも参照できてしまう。
    /// 本体の参照は Player のビルドで初めて失敗するため、ここで先に知らせる。
    /// </summary>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class TestingReferenceAnalyzer : DiagnosticAnalyzer
    {
        const string TestingAssembly = "DIecast.Testing";
        const string HelpUrl = "https://stonekiln.github.io/SPELs-DIecast_Reference/errors#spels0127";

#pragma warning disable RS2008, RS1032 // 解析の版ごとの一覧は置かない。文末の URL は、ほかの SPELS のメッセージに合わせる。
        static readonly DiagnosticDescriptor Rule = new DiagnosticDescriptor(
            "SPELS0127",
            "Game code uses DIecast.Testing",
            "{0} belongs to DIecast.Testing, which is only for tests and is not included in Player builds. Move this code to an Editor folder or to a test assembly (asmdef). (" + HelpUrl + ")",
            "SPELs-DIecast",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            helpLinkUri: HelpUrl);
#pragma warning restore RS2008, RS1032

        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

        public override void Initialize(AnalysisContext context)
        {
            context.EnableConcurrentExecution();
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.RegisterCompilationStartAction(start =>
            {
                // asmdef は参照を自分で書くので、何も書かずに参照できるこの2つだけを見る。Editor フォルダは Assembly-CSharp-Editor になる。
                string name = start.Compilation.AssemblyName;
                if (name != "Assembly-CSharp" && name != "Assembly-CSharp-firstpass") return;
                IAssemblySymbol testing = start.Compilation.SourceModule.ReferencedAssemblySymbols
                    .FirstOrDefault(assembly => assembly.Name == TestingAssembly);
                if (testing == null) return;
                start.RegisterSyntaxNodeAction(node => Check(node, testing), SyntaxKind.IdentifierName, SyntaxKind.GenericName);
            });
        }

        static void Check(SyntaxNodeAnalysisContext context, IAssemblySymbol testing)
        {
            // 型の名前が合う所だけ、意味を調べる。
            string text = ((SimpleNameSyntax)context.Node).Identifier.ValueText;
            if (!testing.TypeNames.Contains(text)) return;
            ISymbol symbol = context.SemanticModel.GetSymbolInfo(context.Node, context.CancellationToken).Symbol;
            if (symbol is ITypeSymbol && SymbolEqualityComparer.Default.Equals(symbol.ContainingAssembly, testing))
                context.ReportDiagnostic(Diagnostic.Create(Rule, context.Node.GetLocation(), symbol.Name));
        }
    }
}
