# セキュリティ / Security Policy

## 脆弱性の報告 / Reporting a vulnerability

**日本語**

脆弱性を見つけたときは、公開の Issue にせず、GitHub の「Report a vulnerability」（このリポジトリの Security タブ → Advisories → Report a vulnerability）から非公開で報告してください。再現手順、影響を受ける版、想定される影響を添えていただけると助かります。個人の開発のため、返信は数日かかることがあります。

**English**

Please do not open a public issue for a vulnerability. Report it privately through GitHub's "Report a vulnerability" (Security tab → Advisories → Report a vulnerability) on this repository. Steps to reproduce, the affected versions, and the expected impact are appreciated. This is a personal project, so replies may take a few days.

## 対象と前提 / Scope and assumptions

- 対象は最新の版です。公開済みのタグは動かさず、修正は新しい版で出します。 / Only the latest release is supported. Published tags are never moved; fixes ship in a new version.
- SPELs-DIecast は Unity のパッケージで、利用者のプロジェクトと同じ信頼の範囲で動きます。アクセス修飾子は誤用を防ぐ約束事であり、悪意のあるコードに対する境界ではありません。 / SPELs-DIecast runs inside the user's Unity project with the same trust. Access modifiers guard against misuse; they are not a boundary against malicious code.
- Editor の機能（Input System のイベント生成、Mold の事前生成）は、プロジェクトの `.inputactions` や Prefab を入力として読み、C# とアセットを書き出します。信頼できないプロジェクトや資産を開くときは、その内容を確認してください。 / Editor features (Input System event generation, Mold baking) read the project's `.inputactions` and prefabs and write C# and assets. Review untrusted projects and assets before opening them.
