using System.Runtime.CompilerServices;

// 内部の検査用メンバー（EventHubLinkerProcessor.CreateDocument など）を、専用リポジトリのテストから呼ぶため。
// テストはパッケージに含めない。名前はテストのアセンブリ名と一致させる。
[assembly: InternalsVisibleTo("DIecast.Tests.Editor")]
[assembly: InternalsVisibleTo("DIecast.Tests.InputSupport.Editor")]
