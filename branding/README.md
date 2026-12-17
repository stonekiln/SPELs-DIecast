# branding

README・GitHub の Social preview・OpenUPM のサムネイルなど、公開用の画像。Unity のパッケージ（`Packages/com.stonekiln.spels-diecast`）には含まれない。

| ファイル | 大きさ | 用途 |
|---|---|---|
| `cover.png` | 1200x600 | README の先頭の画像。OpenUPM のサムネイルにも使える |
| `social-preview.png` | 1280x640 | GitHub の Social preview（Settings > General > Social preview で手動アップロード） |
| `icon.svg` / `icon-512.png` | 512x512 | 正方形のアイコン（角丸、暗背景に金型） |

`cover.png` はフォルノが採用した画像。`icon.svg` と `social-preview.png` は、同じ図柄（金型と溶けた鋳込み）から作った。
README の画像は、OpenUPM のページで相対パスが解決されないため、パッケージ側の README では絶対 URL（`raw.githubusercontent.com/.../main/branding/cover.png`）で参照している。
